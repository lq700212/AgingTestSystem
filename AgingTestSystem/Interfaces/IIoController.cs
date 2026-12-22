
using System;
using AgingTestSystem.Models;

namespace AgingTestSystem.Interfaces
{
    /// <summary>
    /// IO控制器接口
    /// 定义了对IO输入/输出进行控制的标准方法
    /// 现场IO配置已明确，依据"IO分配表":
    /// - 输入: 72 个 NPN 型输入点, 三菱PLC X 地址(八进制编址)
    /// - 输出: 144 个 PNP 型输出点, 三菱PLC Y 地址(八进制编址)
    /// 【内部编号 vs 物理地址】
    /// 本接口的方法参数(inputId/outputId)使用"内部十进制连续编号":
    ///   输入: 1 ~ TotalInputs (1 ~ 72)
    ///   输出: TotalInputs+1 ~ TotalInputs+TotalOutputs (73 ~ 216)
    /// 与硬件通信时，需通过 <see cref="Services.IoMapBuilder"/> 转换为物理地址。
    /// 【IO点编号规则】(依据IO分配表)
    /// 输入点(1~72, NPN, X地址):
    ///   内部编号 n → 物理地址 X + octal(n-1)
    ///   1→X000, 8→X007, 9→X010, 72→X107
    ///   设备名: 真空负压表-1 ~ 真空负压表-72
    /// 输出点(73~216, PNP, Y地址):
    ///   真空电磁阀(内部 73~144): n→Y + octal(n-1), 1→Y000, 72→Y107
    ///   载台上电(内部 145~216): n→Y + octal(72+n-1), 1→Y110, 72→Y217
    /// 每个气压表对应: 1输入(真空负压表) + 2输出(真空电磁阀 + 载台上电)
    /// 【电气特性说明】
    /// - 输入 NPN(漏型): 传感器导通时拉低信号到 0V, IO模块内部上拉后识别为"导通"。
    ///   适合 NPN 型接近开关、光电传感器。
    /// - 输出 PNP(源型): 输出导通时输出 +24V 高电平, 向外提供电流。
    ///   适合直接驱动中间继电器线圈(继电器另一端接 0V),
    ///   再由继电器触点控制大功率负载(电磁阀、载台电源)。
    /// 【预留说明】
    /// 当前接口为抽象定义，IO通信协议尚未确定。
    /// 当前使用 <see cref="Services.MockIoController"/> 作为模拟实现。
    /// 实际使用时需要根据现场PLC/IO模块的通信协议(如三菱MC协议、Modbus TCP等)
    /// 实现具体的控制类(如 PlcIoController)。
    /// 接入方式:
    /// 1. 创建新类实现此接口, 如 PlcIoController
    /// 2. 在 DeviceManager 中替换 MockIoController 为实际实现
    /// 3. 根据协议实现 Connect、ReadInput、WriteOutput、Disconnect 方法
    /// 4. 使用 IoMapBuilder.GetDeviceMapping(deviceId, totalBarometers) 获取物理地址进行通信
    /// </summary>
    public interface IIoController
    {
        /// <summary>
        /// 连接状态
        /// true表示已连接，false表示未连接
        /// </summary>
        bool IsConnected { get; }

        /// <summary>
        /// 连接IO设备
        /// </summary>
        /// <param name="config">设备配置参数</param>
        /// <returns>是否连接成功</returns>
        bool Connect(DeviceConfig config);

        /// <summary>
        /// 断开连接
        /// </summary>
        void Disconnect();

        /// <summary>
        /// 读取单个输入点状态
        /// </summary>
        /// <param name="inputId">输入点内部编号（1 ~ TotalInputs，默认 1 ~ 72）
        /// 对应物理地址 X000 ~ X107(八进制), 详见 IoMapBuilder</param>
        /// <returns>输入点状态，true为导通(NPN传感器拉低电平)，false为断开</returns>
        bool ReadInput(int inputId);

        /// <summary>
        /// 批量读取所有输入点状态
        /// </summary>
        /// <returns>输入点状态数组，索引0对应输入点1(X000)</returns>
        bool[] ReadAllInputs();

        /// <summary>
        /// 写入单个输出点状态
        /// </summary>
        /// <param name="outputId">输出点内部编号（TotalInputs+1 ~ TotalInputs+TotalOutputs，默认 73 ~ 216）
        /// 73~144 对应 Y000~Y107(真空电磁阀), 145~216 对应 Y110~Y217(载台上电)</param>
        /// <param name="state">输出状态，true为导通(PNP输出+24V驱动继电器)，false为断开</param>
        /// <returns>true=写入成功；false=写失败（未连接/点号非法/读写超时或异常，此时该点保持原状）</returns>
        /// <remarks>
        /// 【为什么必须返回成功标志（V2.1.3 血泪）】
        /// 本接口以前返回 void，而生产实现（ModbusTcpIoController）在未连接/读写异常时
        /// 只"标记断开 + 抛 OnError 事件"，**并不向上抛异常**。于是上层所有
        /// "try { WriteOutput(...) } catch { 回滚状态机 / 记失败事件 }" 的写法
        /// **永远进不了 catch**：写失败被当成写成功。
        /// 后果是安全事故级的"假完成"——耦合器掉线时，到时工位照记 PASS 完成、
        /// 清状态机、上报 MES，而硬件其实还带电、阀还开着，且现场没有任何失败日志。
        /// 改为返回 bool 后，调用方可以真正区分"写成功"与"写失败"，
        /// 写失败一律走"保持在测 + 记失败事件"的口径。
        /// 【兼容性】返回类型从 void 改为 bool 不影响既有调用点（忽略返回值是合法的），
        /// 所以不需要改任何调用方也能编译；但**新增调用点请务必检查返回值**。
        /// </remarks>
        bool WriteOutput(int outputId, bool state);

        /// <summary>
        /// 批量写入输出点状态
        /// </summary>
        /// <param name="outputIds">输出点编号数组</param>
        /// <param name="states">输出状态数组，与outputIds一一对应</param>
        /// <returns>true=全部写入成功；false=至少一个点写失败（失败的点保持原状）</returns>
        bool WriteOutputs(int[] outputIds, bool[] states);

        /// <summary>
        /// 按寄存器分组批量写输出点（一次读-改-写覆盖同一寄存器里的多个点）
        /// </summary>
        /// <param name="outputIds">输出点编号数组（内部连续编号）</param>
        /// <param name="states">各点目标状态</param>
        /// <returns>逐点成功标志：true=该点已写入；false=该点所在寄存器读写失败（该点保持原状）</returns>
        /// <remarks>
        /// 【为什么要有这个口，而不是直接用 WriteOutputs】
        /// WriteOutputs 只是循环调 WriteOutput，每次都是"读一次寄存器 → 改 1 个 bit → 写一次"，
        /// 一次要花 2 个 Modbus 往返。72 台同时到时完成 = 72 台 × 2 点 × 2 往返 = 288 个串行请求，
        /// 而采集周期只有 1 秒，那一轮采集会被拖长（界面刷新滞后）。
        /// 本方法按物理寄存器分组（每寄存器 16 路）：同一寄存器只读一次、改完所有目标 bit、写一次，
        /// 72 台同时到点降到 10 个寄存器 = 20 个请求。
        /// 【安全性不变】仍然是读-改-写（不会误伤同寄存器的其它通道），
        /// 且整个读-改-写在同一把锁内完成（与 WriteOutput 同口径，不会和并发写互相丢位）。
        /// 【失败粒度】按寄存器：某寄存器读写失败 → 该寄存器内的点全部判失败（保持原状，调用方下轮重试）。
        /// </remarks>
        bool[] WriteOutputsGrouped(int[] outputIds, bool[] states);

        /// <summary>
        /// 读取单个输出点状态（用于回读确认）
        /// </summary>
        /// <param name="outputId">输出点内部编号（73 ~ 216）</param>
        /// <returns>输出点状态</returns>
        bool ReadOutput(int outputId);

        /// <summary>
        /// 批量读取所有输出点状态
        /// </summary>
        /// <returns>输出点状态数组</returns>
        bool[] ReadAllOutputs();

        /// <summary>
        /// 读取失败时的事件通知
        /// </summary>
        event EventHandler<string> OnError;
    }
}
