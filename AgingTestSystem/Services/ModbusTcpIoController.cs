using System;
using System.Collections.Generic;
using System.Net.Sockets;
using AgingTestSystem.Interfaces;
using AgingTestSystem.Models;
using NModbus;

namespace AgingTestSystem.Services
{
    /// <summary>
    /// IO 控制器通讯实现（Modbus TCP）
    /// 适用场景：
    /// - GX-CL140 或类似的 Modbus TCP IO 耦合器
    /// - 上位机作为 Modbus TCP Client（主站），周期性读取 DI/DO，并按业务写 DO
    /// 对新手的关键说明：
    /// 1) Modbus TCP 是“请求-响应”模型：设备不会主动推送变化，上位机必须轮询读取。
    /// 2) 这里把 DI/DO 视为“16 点打包成 1 个寄存器”的常见实现：
    ///    - 第 1~16 点 → 第 1 个寄存器的 bit0~bit15
    ///    - 第 17~32 点 → 第 2 个寄存器的 bit0~bit15
    /// 3) 本项目的寄存器区与位序，已依据现场 ModbusTCPTest 实测结果固化（GX-CL140）：
    ///    - DI（输入）：
    ///      - 起始地址：0x1000
    ///      - 读取方式：ReadInputRegisters（功能码 0x04）
    ///      - 位序：从右往左第 1 位为第 1 路（也就是 bit0=第1路，bit15=第16路）
    ///    - DO（输出）：
    ///      - 起始地址：0x2000
    ///      - 读取方式：ReadHoldingRegisters（功能码 0x03）
    ///      - 写入方式：WriteSingleRegister（功能码 0x06）
    ///      - 位序：同 DI（bit0=第1路）
    ///    - 现场 5 个 DQ50P-S（每个 32 路）对应 10 个寄存器：
    ///      - 模块1：0x2000(1~16) + 0x2001(17~32)
    ///      - 模块2：0x2002(33~48) + 0x2003(49~64)
    ///      - 模块3：0x2004(65~80) + 0x2005(81~96)
    ///      - 模块4：0x2006(97~112) + 0x2007(113~128)
    ///      - 模块5：0x2008(129~144) + 0x2009(145~160)
    /// 4) 为了简单直观，这里对单点输出采用“读-改-写”方式修改某一 bit。
    ///    后续如果发现写入频繁导致闪烁，可以优化成“按寄存器批量写”。
    /// </summary>
    public class ModbusTcpIoController : IIoController, IDisposable
    {
        /// <summary>
        /// TCP/主站对象的互斥锁
        /// 为什么需要锁：
        /// - 采集线程会同时读取 DI/DO
        /// - 后续如果 UI 上增加“手动开阀/关阀”按钮，很可能会在 UI 线程触发写 DO
        /// - 这样就会出现多线程同时访问 _master 的风险
        /// 因此这里统一用 _syncRoot 保证对 _master 的访问串行化。
        /// </summary>
        private readonly object _syncRoot = new object();

        /// <summary>
        /// 全局配置（来自 App.config / 通讯设置界面）
        /// </summary>
        private DeviceConfig _config;

        /// <summary>
        /// TCP 客户端（负责网络连接）
        /// </summary>
        private TcpClient _client;

        /// <summary>
        /// Modbus 主站（负责组包/解包、发起请求）
        /// </summary>
        private IModbusMaster _master;

        /// <summary>
        /// 连接状态
        /// </summary>
        private bool _isConnected;

        public bool IsConnected => _isConnected;

        public event EventHandler<string> OnError;

        /// <summary>
        /// 连接层错误判定（）
        /// 读/写请求抛出"连接层异常"（Socket 异常 / IO 异常 / 超时）说明耦合器已断开
        /// （Modbus 异常响应不算断开——那说明设备在线、只是报功能码错误）。
        /// 一旦判定断开就把 _isConnected 置 false，让上层（DeviceManager.TryReconnectIo）
        /// 能感知并自动重连，顶部"通讯模块状态"标签也能如实显示"未连接"，
        /// 而不是网络断了还一直显示"已连接"。
        /// </summary>
        /// <param name="ex">读/写时捕获到的异常</param>
        private void MarkDisconnectedOnFailure(Exception ex)
        {
            if (ex is SocketException || ex is System.IO.IOException || ex is TimeoutException)
            {
                _isConnected = false;
            }
        }

        public bool Connect(DeviceConfig config)
        {
            _config = config;
            // 用 _syncRoot 串行化"连接/断开/读写"，防止后台自动重连与采集线程
            // 并发访问 _client/_master 导致空引用（C# lock 可重入，内部再调 Disconnect 不冲突）
            lock (_syncRoot)
            {
                return ConnectInternal();
            }
        }

        /// <summary>
        /// 连接的实际执行部分（必须在 _syncRoot 锁内调用）
        /// </summary>
        private bool ConnectInternal()
        {
            try
            {
                // 0) 先断开旧连接（如果之前连接过）
                Disconnect();

                // 1) 建立 TCP 连接（带手动超时）
                //    【修复】TcpClient.Connect 是同步阻塞的，且不受 SendTimeout/ReceiveTimeout
                //    约束，IP 填错时系统默认要等约 20 秒才超时——这会让启动画面卡住。
                //    这里改用 BeginConnect + WaitOne 实现"手动超时"：TcpReceiveTimeoutMs
                //    内连不上立即放弃并给出明确提示。
                _client = new TcpClient();
                _client.SendTimeout = _config.TcpSendTimeoutMs;
                _client.ReceiveTimeout = _config.TcpReceiveTimeoutMs;

                IAsyncResult connectResult = _client.BeginConnect(_config.PlcAddress, _config.PlcPort, null, null);
                if (!connectResult.AsyncWaitHandle.WaitOne(_config.TcpReceiveTimeoutMs))
                {
                    _client.Close();
                    _client.Dispose();
                    _client = null;
                    OnError?.Invoke(this,
                        $"耦合器 {_config.PlcAddress}:{_config.PlcPort} 连接超时（{_config.TcpReceiveTimeoutMs}ms），请检查 IP/网线");
                    return false;
                }
                _client.EndConnect(connectResult);

                // 2) 创建 Modbus 主站（Master）
                var factory = new ModbusFactory();
                _master = factory.CreateMaster(_client);
                _master.Transport.ReadTimeout = _config.TcpReceiveTimeoutMs;
                _master.Transport.WriteTimeout = _config.TcpSendTimeoutMs;

                // 3) 标记连接成功
                _isConnected = true;
                return true;
            }
            catch (Exception ex)
            {
                // Connect 的设计约定：不向外抛异常，统一用 OnError 通知上层
                OnError?.Invoke(this, ex.Message);
                Disconnect();
                return false;
            }
        }

        public void Disconnect()
        {
            // 用 _syncRoot 串行化（与 Connect/读写一致），防止后台重连与采集线程并发访问
            lock (_syncRoot)
            {
                // 断开连接时，先把状态置为 false
                _isConnected = false;
                try
                {
                    if (_client != null)
                    {
                        // Close 会关闭网络连接并释放 Socket 资源
                        _client.Close();
                    }
                }
                catch
                {
                }
                finally
                {
                    _client = null;
                    _master = null;
                }
            }
        }

        public bool ReadInput(int inputId)
        {
            if (!_isConnected || _config == null || _master == null)
            {
                OnError?.Invoke(this, "设备未连接");
                return false;
            }

            if (inputId < 1 || inputId > _config.TotalInputs)
            {
                OnError?.Invoke(this, $"无效的输入点编号: {inputId}");
                return false;
            }

            try
            {
                // inputId 是“内部连续编号”（1~TotalInputs）
                // 先换算为 0 基下标 bitIndex，然后再计算寄存器地址与位序
                int bitIndex = inputId - 1;
                ushort regAddress = (ushort)(_config.IoInputRegisterStartAddress + (bitIndex / 16));
                int bit = bitIndex % 16;

                ushort value;
                lock (_syncRoot)
                {
                    // 读取 1 个输入寄存器（Input Register，功能码 0x04）
                    ushort[] regs = _master.ReadInputRegisters(_config.IoUnitId, regAddress, 1);
                    if (regs == null || regs.Length < 1) return false;
                    value = regs[0];
                }

                // 用位运算取某一位：
                // - (1 << bit) 生成掩码，例如 bit=0 => 0x0001，bit=15 => 0x8000
                // - value & mask != 0 表示该 bit 为 1
                // 【已现场确认（来自 ModbusTCPTest 实测）】
                // - bit0 对应“第 1 路输入”，bit15 对应“第 16 路输入”
                // - 因此 inputId=1 对应 reg=0x1000, bit=0
                // InvertInputs 用于兼容少数现场“低有效/高有效”逻辑与寄存器 bit 值不一致的情况：
                // - false：bit=1 认为输入 ON（默认）
                // - true：逻辑取反（把 bit=0 当成 ON）
                bool rawState = (value & (1 << bit)) != 0;
                return _config.InvertInputs ? !rawState : rawState;
            }
            catch (Exception ex)
            {
                // 连接层异常（超时/断网）→ 标记断开，让上层感知并自动重连
                MarkDisconnectedOnFailure(ex);
                OnError?.Invoke(this, ex.Message);
                return false;
            }
        }

        public bool[] ReadAllInputs()
        {
            if (!_isConnected || _config == null || _master == null)
            {
                OnError?.Invoke(this, "设备未连接");
                return new bool[0];
            }

            try
            {
                // 例如：72 路输入 → 需要 5 个寄存器（(72+15)/16 = 5）
                int regCount = (_config.TotalInputs + 15) / 16;
                ushort[] regs;
                lock (_syncRoot)
                {
                    // 一次性批量读取多个寄存器，减少网络往返次数
                    regs = _master.ReadInputRegisters(_config.IoUnitId, _config.IoInputRegisterStartAddress, (ushort)regCount);
                }

                if (regs == null) return new bool[0];

                var result = new bool[_config.TotalInputs];
                for (int i = 0; i < _config.TotalInputs; i++)
                {
                    // i 是 0 基通道下标：
                    // - regIndex：落在哪个寄存器（每 16 路一个寄存器）
                    // - bit：寄存器内的 bit 位
                    int regIndex = i / 16;
                    int bit = i % 16;
                    if (regIndex >= regs.Length) break;
                    bool rawState = (regs[regIndex] & (1 << bit)) != 0;
                    result[i] = _config.InvertInputs ? !rawState : rawState;
                }

                return result;
            }
            catch (Exception ex)
            {
                // 连接层异常（超时/断网）→ 标记断开，让上层感知并自动重连
                MarkDisconnectedOnFailure(ex);
                OnError?.Invoke(this, ex.Message);
                return new bool[0];
            }
        }

        /// <summary>
        /// 【备用通道映射】把物理通道 (regAddress, bit) 重定向到备用通道。
        /// 现场某个 DQ 通道烧毁 / 电压不足后，把该通道信号改写到备用通道。
        /// 业务侧输出点编号（outputId）完全不变，只是这里把"物理寄存器 + bit"换了位置。
        /// 总开关 IoBackupChannelMappingEnabled 关闭时，原样返回（多数工作台行为不变）。
        /// </summary>
        /// <param name="regAddress">输入源寄存器地址；输出映射后的寄存器地址（可能被改写）</param>
        /// <param name="bit">输入源通道号（0~15）；输出映射后的通道号（可能被改写）</param>
        private void MapOutputChannel(ref ushort regAddress, ref int bit)
        {
            if (!_config.IoBackupChannelMappingEnabled || _config.IoBackupChannelMappings == null)
                return;

            foreach (var remap in _config.IoBackupChannelMappings)
            {
                if (remap == null) continue;
                if (remap.SourceRegister == regAddress && remap.SourceChannel == bit)
                {
                    // 目标通道必须是寄存器内合法 bit（0~15）。
                    // 解析层已拒绝 0x10+，这里兜底手写/旧配置残留的非法目标：
                    // 直接放弃本次映射（保持原通道读写，读回与写入一致），
                    // 绝不能把 bit 改成 16+（位掩码归零会导致读写恒错且静默）。
                    if (remap.TargetChannel < 0 || remap.TargetChannel > 15) return;
                    regAddress = remap.TargetRegister;
                    bit = remap.TargetChannel;
                    return; // 一个源通道只会被映射一次
                }
            }
        }

        public bool WriteOutput(int outputId, bool state)
        {
            if (!_isConnected || _config == null || _master == null)
            {
                OnError?.Invoke(this, "设备未连接");
                return false;
            }

            // outputId 是“内部连续编号”（默认 73~216）
            // outputStart = TotalInputs + 1，便于换算成 0 基下标
            int outputStart = _config.TotalInputs + 1;
            int outputEnd = _config.TotalInputs + _config.TotalOutputs;

            if (outputId < outputStart || outputId > outputEnd)
            {
                OnError?.Invoke(this, $"无效的输出点编号: {outputId}（合法范围 {outputStart}-{outputEnd}）");
                return false;
            }

            try
            {
                bool outputState = _config.InvertOutputs ? !state : state;
                int bitIndex = outputId - outputStart;
                ushort regAddress = (ushort)(_config.IoOutputRegisterStartAddress + (bitIndex / 16));
                int bit = bitIndex % 16;

                // 【备用通道映射】烧毁通道 → 备用通道（开关关闭时原样不动）
                MapOutputChannel(ref regAddress, ref bit);

                lock (_syncRoot)
                {
                    // 读-改-写：先把所在寄存器的 16bit 状态读出来，再只修改其中 1 个 bit
                    // 这样就不会误伤同一个寄存器里其它通道的状态。
                    ushort[] currentRegs = _master.ReadHoldingRegisters(_config.IoUnitId, regAddress, 1);
                    ushort current = (currentRegs != null && currentRegs.Length > 0) ? currentRegs[0] : (ushort)0;

                    ushort mask = (ushort)(1 << bit);
                    ushort newValue = outputState ? (ushort)(current | mask) : (ushort)(current & ~mask);

                    // 写单寄存器（功能码 0x06）
                    // - 写入的是 16bit 的 newValue，其中只有一个 bit 被改变
                    // - 其它 bit 保持原状
                    // 【已现场确认（来自 ModbusTCPTest 实测）】
                    // - GX-CL140 + DQ50P-S 输出模块：DO 区域可用 Holding Register 写入（0x06）控制指示灯/通道
                    // - 起始地址默认 0x2000，每个寄存器 16 路，bit0=第1路
                    _master.WriteSingleRegister(_config.IoUnitId, regAddress, newValue);
                }
                return true;
            }
            catch (Exception ex)
            {
                // 连接层异常（超时/断网）→ 标记断开，让上层感知并自动重连
                MarkDisconnectedOnFailure(ex);
                OnError?.Invoke(this, ex.Message);
                // 【V2.1.3】如实返回失败：以前这里不抛异常也不返回标志，
                // 上层"写失败就回滚/记事件"的 catch 永远进不去 → 假完成（记 PASS、硬件还带电）。
                return false;
            }
        }

        public bool WriteOutputs(int[] outputIds, bool[] states)
        {
            if (!_isConnected)
            {
                OnError?.Invoke(this, "设备未连接");
                return false;
            }

            if (outputIds == null || states == null)
            {
                OnError?.Invoke(this, "参数不能为空");
                return false;
            }

            if (outputIds.Length != states.Length)
            {
                OnError?.Invoke(this, "输出点编号和状态数量不一致");
                return false;
            }

            bool allOk = true;
            for (int i = 0; i < outputIds.Length; i++)
            {
                // 任一点写失败即整批判失败（失败点保持原状，调用方据此决定是否记失败事件）
                if (!WriteOutput(outputIds[i], states[i])) allOk = false;
            }
            return allOk;
        }

        /// <summary>
        /// 按寄存器分组批量写输出点（一次读-改-写覆盖同一寄存器里的多个点）。
        /// </summary>
        /// <remarks>
        /// 【为什么这样写】WriteOutputs 是循环调 WriteOutput，每次"读一次寄存器→改 1 bit→写一次"
        /// = 2 个 Modbus 往返。72 台同时到时完成 = 72×2 点×2 往返 = 288 个串行请求，
        /// 而采集周期只有 1 秒 → 那一轮采集被拖长、界面刷新滞后。
        /// 这里按物理寄存器分组（每寄存器 16 路）：同寄存器只读一次 → 改完所有目标 bit → 写一次，
        /// 72 台同时到点 = 10 个寄存器 = 20 个请求。
        /// 【安全口径不变】
        /// ① 仍是读-改-写：只动本次指定的那几个 bit，同寄存器的其它通道原样保留（不误伤）。
        /// ② 整个读-改-写在同一把 _syncRoot 锁内完成：和并发写（停止/急停/报警）不会互相丢位。
        /// ③ 备用通道映射照旧跟随（MapOutputChannel），映射后落在同一 bit 的点以最后一个为准
        ///    （与逐点写口径相同）。
        /// 【失败粒度】按寄存器：某寄存器读写失败 → 该寄存器内的点全部判失败（保持原状，调用方下轮重试）。
        /// </remarks>
        /// <param name="outputIds">输出点编号数组（TotalInputs+1 ~ TotalInputs+TotalOutputs）</param>
        /// <param name="states">各点目标状态</param>
        /// <returns>逐点成功标志（长度与 outputIds 相同）</returns>
        public bool[] WriteOutputsGrouped(int[] outputIds, bool[] states)
        {
            int count = outputIds == null ? 0 : outputIds.Length;
            var result = new bool[count];
            if (outputIds == null || states == null || outputIds.Length != states.Length)
            {
                OnError?.Invoke(this, "输出点编号和状态数量不一致");
                return result;
            }
            if (count == 0) return result;
            if (!_isConnected || _config == null || _master == null)
            {
                OnError?.Invoke(this, "设备未连接");
                return result;
            }

            int outputStart = _config.TotalInputs + 1;
            int outputEnd = _config.TotalInputs + _config.TotalOutputs;

            // ---- 1) 逐点算物理位置（寄存器地址 + bit），并按寄存器分组 ----
            var regOf = new ushort[count];
            var bitOf = new int[count];
            var groups = new Dictionary<ushort, List<int>>();
            for (int i = 0; i < count; i++)
            {
                int id = outputIds[i];
                if (id < outputStart || id > outputEnd)
                {
                    OnError?.Invoke(this, $"无效的输出点编号: {id}（合法范围 {outputStart}-{outputEnd}）");
                    continue;   // 非法点不参与分组，结果保持 false（调用方按失败处理）
                }
                int bitIndex = id - outputStart;
                ushort regAddress = (ushort)(_config.IoOutputRegisterStartAddress + (bitIndex / 16));
                int bit = bitIndex % 16;

                // 【备用通道映射】烧毁通道 → 备用通道（分组必须按映射后的物理位置，
                // 否则同一物理寄存器会被拆成两组、读两次写两次）。
                MapOutputChannel(ref regAddress, ref bit);

                regOf[i] = regAddress;
                bitOf[i] = bit;
                if (!groups.TryGetValue(regAddress, out List<int> list))
                {
                    list = new List<int>();
                    groups[regAddress] = list;
                }
                list.Add(i);
            }

            // ---- 2) 每个寄存器：读一次 → 改所有目标 bit → 写一次 ----
            lock (_syncRoot)
            {
                foreach (var kv in groups)
                {
                    ushort regAddress = kv.Key;
                    List<int> idxList = kv.Value;
                    try
                    {
                        ushort[] currentRegs = _master.ReadHoldingRegisters(_config.IoUnitId, regAddress, 1);
                        ushort current = (currentRegs != null && currentRegs.Length > 0) ? currentRegs[0] : (ushort)0;
                        ushort newValue = current;
                        foreach (int i in idxList)
                        {
                            bool outputState = _config.InvertOutputs ? !states[i] : states[i];
                            ushort mask = (ushort)(1 << bitOf[i]);
                            newValue = outputState ? (ushort)(newValue | mask) : (ushort)(newValue & ~mask);
                        }
                        _master.WriteSingleRegister(_config.IoUnitId, regAddress, newValue);
                        foreach (int i in idxList) result[i] = true;
                    }
                    catch (Exception ex)
                    {
                        // 连接层异常（超时/断网）→ 标记断开，让上层感知并自动重连；
                        // 该寄存器内的点保持原状（result 仍为 false），调用方下轮重试。
                        MarkDisconnectedOnFailure(ex);
                        OnError?.Invoke(this, ex.Message);
                    }
                }
            }
            return result;
        }

        public bool ReadOutput(int outputId)
        {
            if (!_isConnected || _config == null || _master == null)
            {
                OnError?.Invoke(this, "设备未连接");
                return false;
            }

            int outputStart = _config.TotalInputs + 1;
            int outputEnd = _config.TotalInputs + _config.TotalOutputs;

            if (outputId < outputStart || outputId > outputEnd)
            {
                OnError?.Invoke(this, $"无效的输出点编号: {outputId}（合法范围 {outputStart}-{outputEnd}）");
                return false;
            }

            try
            {
                int bitIndex = outputId - outputStart;
                ushort regAddress = (ushort)(_config.IoOutputRegisterStartAddress + (bitIndex / 16));
                int bit = bitIndex % 16;

                // 【备用通道映射】烧毁通道 → 备用通道（开关关闭时原样不动），
                // 读取也要跟随映射后的物理位置，否则读回来的是烧毁通道的旧值/空值。
                MapOutputChannel(ref regAddress, ref bit);

                ushort value;
                lock (_syncRoot)
                {
                    // 读取保持寄存器（Holding Register，功能码 0x03）
                    ushort[] regs = _master.ReadHoldingRegisters(_config.IoUnitId, regAddress, 1);
                    if (regs == null || regs.Length < 1) return false;
                    value = regs[0];
                }

                bool rawState = (value & (1 << bit)) != 0;
                return _config.InvertOutputs ? !rawState : rawState;
            }
            catch (Exception ex)
            {
                // 连接层异常（超时/断网）→ 标记断开，让上层感知并自动重连
                MarkDisconnectedOnFailure(ex);
                OnError?.Invoke(this, ex.Message);
                return false;
            }
        }

        public bool[] ReadAllOutputs()
        {
            if (!_isConnected || _config == null || _master == null)
            {
                OnError?.Invoke(this, "设备未连接");
                return new bool[0];
            }

            try
            {
                // 例如：144 路输出 → 需要 9 个寄存器（(144+15)/16 = 9）
                int regCount = (_config.TotalOutputs + 15) / 16;

                // 【备用通道映射】映射目标可能落在业务输出范围之外（如 0x2009 只用于备用），
                // 把批量读取范围扩到能覆盖所有映射目标，保证一次读到全部物理通道的真实状态。
                if (_config.IoBackupChannelMappingEnabled && _config.IoBackupChannelMappings != null)
                {
                    foreach (var remap in _config.IoBackupChannelMappings)
                    {
                        int need = (remap.TargetRegister - _config.IoOutputRegisterStartAddress) + 1;
                        if (need > regCount) regCount = need;
                    }
                }

                ushort[] regs;
                lock (_syncRoot)
                {
                    // 一次性批量读取多个寄存器
                    regs = _master.ReadHoldingRegisters(_config.IoUnitId, _config.IoOutputRegisterStartAddress, (ushort)regCount);
                }

                if (regs == null) return new bool[0];

                var result = new bool[_config.TotalOutputs];
                for (int i = 0; i < _config.TotalOutputs; i++)
                {
                    int regIndex = i / 16;
                    int bit = i % 16;
                    ushort regAddress = (ushort)(_config.IoOutputRegisterStartAddress + regIndex);

                    // 【备用通道映射】按通道重定向后，从已读到的块里取目标寄存器的对应位
                    MapOutputChannel(ref regAddress, ref bit);
                    int mappedRegIndex = regAddress - _config.IoOutputRegisterStartAddress;
                    if (mappedRegIndex < 0 || mappedRegIndex >= regs.Length) break;

                    bool rawState = (regs[mappedRegIndex] & (1 << bit)) != 0;
                    result[i] = _config.InvertOutputs ? !rawState : rawState;
                }

                return result;
            }
            catch (Exception ex)
            {
                // 连接层异常（超时/断网）→ 标记断开，让上层感知并自动重连
                MarkDisconnectedOnFailure(ex);
                OnError?.Invoke(this, ex.Message);
                return new bool[0];
            }
        }

        /// <summary>
        /// 读取连续多个保持寄存器（功能码 0x03）—— 共享连接上的"原始寄存器读"
        /// 【用途】供通讯测试窗体（CommunicationTestForm）复用主程序**同一条** Modbus TCP 连接
        /// 读写 DO 原始寄存器（0x2000~0x2009），不再自建第二条连接。
        /// 本方法内部用 <see cref="_syncRoot"/> 串行化，与采集线程（ReadAllInputs/ReadAllOutputs）、
        /// 心跳、自动重连共用一把锁，多线程并发安全。
        /// </summary>
        /// <param name="startAddress">起始寄存器地址</param>
        /// <param name="count">寄存器数量（1~125）</param>
        /// <returns>寄存器值数组；未连接/异常返回 null</returns>
        public ushort[] ReadHoldingRegisters(ushort startAddress, ushort count)
        {
            if (!_isConnected || _config == null || _master == null)
            {
                OnError?.Invoke(this, "设备未连接");
                return null;
            }

            try
            {
                lock (_syncRoot)
                {
                    return _master.ReadHoldingRegisters(_config.IoUnitId, startAddress, count);
                }
            }
            catch (Exception ex)
            {
                MarkDisconnectedOnFailure(ex);
                OnError?.Invoke(this, ex.Message);
                return null;
            }
        }

        /// <summary>
        /// 写单个保持寄存器（功能码 0x06）—— 共享连接上的"原始寄存器写"
        /// 【用途】同 <see cref="ReadHoldingRegisters"/>，供通讯测试窗体复用主程序同一条连接
        /// 写 DO 原始寄存器（含读-改-写的最终结果），不再自建第二条连接。
        /// 内部用 <see cref="_syncRoot"/> 串行化，多线程并发安全。
        /// </summary>
        /// <param name="address">寄存器地址</param>
        /// <param name="value">要写入的值</param>
        /// <returns>true=写成功；false=未连接/异常</returns>
        public bool WriteSingleRegister(ushort address, ushort value)
        {
            if (!_isConnected || _config == null || _master == null)
            {
                OnError?.Invoke(this, "设备未连接");
                return false;
            }

            try
            {
                lock (_syncRoot)
                {
                    _master.WriteSingleRegister(_config.IoUnitId, address, value);
                }
                return true;
            }
            catch (Exception ex)
            {
                MarkDisconnectedOnFailure(ex);
                OnError?.Invoke(this, ex.Message);
                return false;
            }
        }

        public void Dispose()
        {
            Disconnect();
        }
    }
}
