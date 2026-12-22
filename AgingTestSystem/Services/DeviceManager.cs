using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Timers;
using AgingTestSystem.Interfaces;
using AgingTestSystem.Models;

namespace AgingTestSystem.Services
{
    /// <summary>
    /// 设备管理器
    /// 负责管理所有气压表、IO 设备、冷却送风机的连接、数据采集和业务状态更新。
    /// 是整个系统的核心服务类。
    /// 1) 时序安全改造：启动只开真空阀，载台上电由采集循环在「真空到位 + 延时时间到」
    ///    时补发——落实"未吸附固定不通电"（旧版开阀+上电同时下发，与安全意图矛盾）；
    ///    延时=0 的台例外：启动时阀+电同时开、直接进 Aging 计时并保持常开
    ///    （与客户确认：延时段就是"电源断电只吸附"的等待，不要等待=同时开；
    ///    真空保护不丢：确认宽限保留+超时/失压照常报警断电）；
    /// 2) 配方参数接入编排：老化时长 = 工位配方"烧屏时间(BurnInTime)"（回退全局
    ///    MaxTestDurationSeconds）；上电前置等待 = 配方"延时时间(DelayTime)"；
    ///    到位/报警阈值 = 配方负压值（回退全局 AlarmPressureThresholdKPa）。
    ///    参数在启动瞬间定格，中途改配置不影响进行中的测试；
    /// 3) 完成语义：到时自动下电关阀 → Completed·待取料(PASS)；报警按责任分类
    ///    （压力类=产品 FAIL / 通讯失联=设备异常）；手动停止=中止回空闲；
    /// 4) 断电恢复：在测任务快照持久化（TestSession.json），重启后询问
    ///    恢复（整台重测，参数用快照定格值）/ 放弃（安全关闭阀与电源）。
    /// （历史记录：以下3)/5)两条已被V1.59覆盖，看现行逻辑请看上面V1.59小节）
    /// 在原有"采集 + 报警联动"基础上，把老化测试业务流程串起来：
    /// 1) 冷却送风机接入（接口化：真实 / Mock），独立定时器轮询，不阻塞 72 台气压表采集
    /// 2) 送风机生命周期全局化：送风机是 72 台共用的环境设备，
    ///    "首台开始测试时启动送风机，最后一台停止时才停止送风机"
    /// 3) 测试状态机（V1.59前旧行为：启动同时开阀+上电；现行V1.59启动只开阀，上电由真空到位+延时时间到补发）：
    ///    启动运行 = 开真空 + 载台上电 + 标测试中；
    ///    真空建立确认（开阀后 N 毫秒内压力必须进入正常区间，否则按真空失败报警）
    /// 4) 通讯故障报警：某台气压表连续读失败 N 次 → 视为失联报警（关阀+断电+标故障），
    ///    避免"断线后停留在旧压力值上假正常"
    /// 5) 老化计时（V1.59前旧行为：只看全局MaxTestDurationSeconds做自动停止；
    ///    现行V1.59配方BurnInTime优先、全局兜底，到时自动完成标Completed·待取料PASS，不限时长=0时永不自动完成）：
    ///    到达 MaxTestDurationSeconds 自动停止该台（关阀+断电+记日志）
    /// 6) 人工复位：报警/故障台复位回到空闲，可重新启动（V1.59扩展：已完成·待取料同样走复位确认取件）
    /// 7) 事件落盘：启动/停止/报警/复位/急停等写入 CSV 日志，供历史记录与追溯
    /// 1) 启动门禁解耦：只要"气压表串口"连通就启动采集；IO 耦合器 / 送风机是可选设备，
    ///    断开不再拖垮整机（原实现要求气压表 + 耦合器全部成功，耦合器连不上会把
    ///    气压表和送风机一起回滚 → 整个界面无数据）。
    /// 2) 气压表串口 CH340 自动识别：配置端口不存在时自动识别 CH340，现场免改配置。
    /// 3) IO 耦合器自动重连：每 5 秒后台尝试，重启耦合器后自动恢复阀/载台电控制。
    /// 4) 批量写阈值暂停采集：SetAllBarometerThresholds 期间停掉采集定时器，
    ///    避免与批量写争抢串口总线导致写超时。
    /// 5) 启动诊断：每一步连接结果经 OnDiagnostic 上报，UI 写 LOG，现场一眼看到
    ///    "哪一步连不上"（含实际使用的串口/耦合器/送风机 IP）。
    /// 现场需求：连接后做心跳，中途断连状态能及时更新、及时提醒"哪个设备断了"；
    /// 同时希望自动重连，但"不要一直重试连接"（怕刷日志/占资源）——两者看似矛盾。
    /// 本版本的统一解法（三个原则）：
    /// 1) 心跳 = 后台轮询（耦合器/气压表随 1s 采集、送风机 2s 轮询、扫码枪串口事件），
    ///    断连在 1~3 秒内被感知，状态标签即时更新；
    /// 2) 日志只记"边沿"：连上 / 断开 各提示一次（带设备名，明确"哪里断了"），
    ///    连续失败的中间过程【静默】，不再刷日志；
    /// 3) 后台【静默持续重连】：不再"重试几次就放弃"，而是按节流一直重试，
    ///    设备插上/恢复后自动连回，全程不打扰操作员；用户操作需要某设备时
    ///    按需重连一次，仍连不上才弹窗"xxx未连接，请先连接"（兜底）。
    /// 所有重连都跑在后台线程，互不阻塞、不影响 72 台采集主链路（性能安全）。
    /// 【线程安全说明】
    /// - System.Timers.Timer 的 Elapsed 在后台线程触发
    /// - _barometerDataCache / _fanDataCache 用 _cacheLock 保护
    /// - 测试状态数组（_testingStates/_lastAlarmStates/...）用 _stateLock 保护
    ///   （采集线程与 UI 线程的按钮操作会并发访问）
    /// - 送风机轮询独立定时器用 _fanPollLock 防重入
    /// </summary>
    /// <summary>
    /// 气压表轮询进度事件参数（V1.103 离线加速）
    /// 慢轮询（离线台多、一轮几十秒）时每 ~400ms 广播一次，状态栏在线数实时往上爬；
    /// 快轮询（全在线、毫秒级）基本不广播，整轮结束仍走 OnBatchDataUpdated 全量刷新。
    /// </summary>
    public class BarometerScanProgressEventArgs : EventArgs
    {
        /// <summary>本轮已确认在线台数（与 GetOnlineCount 同口径）</summary>
        public int OnlineCount;

        /// <summary>气压表总数（_config.TotalBarometers）</summary>
        public int Total;

        /// <summary>是否首轮（首轮完成前 UI 显示"扫描中"，之后显示"在线"）</summary>
        public bool IsFirstPoll;

        /// <summary>本轮已耗时（毫秒，排障用）</summary>
        public long ElapsedMs;
    }

    /// <summary>
    /// 真空异常事件参数（蜂鸣提醒用；只报"真空类"报警，DI/失联/自定义规则不走本事件）。
    /// </summary>
    public class VacuumAlarmEventArgs : EventArgs
    {
        /// <summary>报警工位号（1~TotalBarometers）</summary>
        public int DeviceId;

        /// <summary>人话原因（压力越限/真空建立超时/失压保持运行）</summary>
        public string Reason;

        /// <summary>
        /// true=老化中失压但策略=只记不停（工位仍在老化，压力恢复后自动解除）；
        /// false=已停机报警（必须人工复位才解除）。
        /// </summary>
        public bool KeepRunning;
    }

    public class DeviceManager : IDisposable
    {
        /// <summary>
        /// 气压表数据读取器（接口）
        /// 真实实现 ModbusRtuBarometerReader 或 Mock 实现 MockBarometerReader
        /// </summary>
        private readonly IBarometerReader _barometerReader;

        /// <summary>
        /// IO控制器（接口）
        /// 真实实现 ModbusTcpIoController 或 Mock 实现 MockIoController
        /// </summary>
        private readonly IIoController _ioController;

        /// <summary>
        /// 冷却送风机控制器（接口）
        /// - FanEnabled=true：真实实现 FanControllerClient 或 Mock 实现 MockFanController
        /// - FanEnabled=false：null（不启用送风机，所有送风机方法做 null 判空）
        /// </summary>
        private readonly IFanController _fanController;

        /// <summary>
        /// 载台电流表（接口，Q2 通用骨架）。
        /// - UsePowerMeter=true：Mock 实现 MockPowerMeter 或真实桩 PowerMeterClient
        ///   （电表到货后把桩换成真驱动，上层不动）；
        /// - UsePowerMeter=false：null（不接电表，所有读数方法做 null 判空，电流恒 NaN）。
        /// </summary>
        private readonly IPowerMeter _powerMeter;

        /// <summary>
        /// 设备配置
        /// </summary>
        private readonly DeviceConfig _config;

        /// <summary>
        /// 数据采集定时器（72 台气压表 + IO，主采集链路）
        /// </summary>
        private readonly System.Timers.Timer _collectTimer;

        /// <summary>
        /// 送风机独立轮询定时器
        /// 【设计说明】送风机只有 1 台，把它放进 72 台气压表的采集循环里，
        /// 一旦送风机通讯超时会拖慢整个采集、延迟报警判定。
        /// 所以用独立定时器 + 独立锁，送风机出问题只影响它自己。
        /// </summary>
        private readonly System.Timers.Timer _fanTimer;

        /// <summary>
        /// 送风机轮询防重入锁（参照 _collectLock 的模式）
        /// </summary>
        private readonly object _fanPollLock = new object();

        /// <summary>
        /// 送风机轮询间隔（毫秒）
        /// Demo 文档建议读取间隔 &gt;= 500ms，这里用 2000ms 减少无谓通讯
        /// </summary>
        private const int FanPollIntervalMs = 2000;

        /// <summary>
        /// IO 耦合器自动重连节流间隔（毫秒）
        /// 门禁解耦后，耦合器断开不影响压力采集；但它每 5 秒尝试重连一次，
        /// 现场重启耦合器 / 插拔网线后，几秒内自动恢复"阀 / 载台电"控制，不用重启程序。
        /// </summary>
        private const int IoReconnectIntervalMs = 5000;

        /// <summary>
        /// 上次尝试重连 IO 耦合器的时间（用于节流，防止对已断开的设备频繁发起连接）
        /// </summary>
        private DateTime _lastIoConnectAttempt = DateTime.MinValue;

        /// <summary>
        /// 上一次上报的 IO 耦合器连接状态（边沿检测）
        /// 每次采集周期比对当前状态与上次上报值，只在"连上/断开"边沿
        /// 触发一次 OnConnectionStatusChanged，避免每个周期重复刷 UI。
        /// 初始值为 false（构造函数里耦合器还没连接）。
        /// </summary>
        private bool _lastIoConnected;

        /// <summary>
        /// 气压表串口自动重连节流间隔（毫秒，）
        /// 串口断开后至少间隔 5 秒重试一次，避免对已拔出的适配器频繁重连。
        /// </summary>
        private const int BarometerReconnectIntervalMs = 5000;

        /// <summary>
        /// 上次尝试重连气压表串口的时间（，用于节流）
        /// </summary>
        private DateTime _lastBarometerReconnectAttempt = DateTime.MinValue;

        /// <summary>
        /// 上一次气压表串口连接状态（，边沿检测）
        /// 由"已连接 → 未连接"时提示一次"气压表串口已断开"，避免每个采集周期刷日志。
        /// </summary>
        private bool _barometerWasConnected;

        /// <summary>
        /// "在线"新鲜窗口（秒，V1.103 自适应，替代常量 OnlineFreshnessSeconds）
        /// 含义不变：N 秒内成功读到过数据 = 在线。以前恒为 10，轮询一轮要 D 秒时
        /// （24 台离线零重试后≈24 秒）两轮间隙计数会掉零再弹回；现按上轮实测耗时
        /// 自适应（ComputeOnlineFreshnessSeconds），Mock/全在线时恒为 10，老行为不变。
        /// 读写持 _stateLock（与 _lastGoodTimes 同锁）。
        /// </summary>
        private int _onlineFreshnessSeconds = 10;

        /// <summary>上轮气压表轮询实测耗时（毫秒，Stopwatch 实测，供窗口自适应；持 _stateLock）</summary>
        private long _lastPollDurationMs;

        /// <summary>本轮轮询开始时刻（Utc，进度事件 ElapsedMs 用；只采集线程读写）</summary>
        private DateTime _pollStartUtc = DateTime.MinValue;

        /// <summary>上次广播扫描进度的时刻（Utc，节流 400ms 用；只采集线程读写）</summary>
        private DateTime _lastProgressFireUtc = DateTime.MinValue;

        /// <summary>首轮是否已完成（首轮内进度事件带 IsFirstPoll，UI 显示"扫描中"；持 _stateLock）</summary>
        private bool _firstPollDone;

        /// <summary>首轮首个成功是否已即时广播（首屏秒出数用；只采集线程读写）</summary>
        private bool _firstProgressFired;

        /// <summary>扫描进度广播节流间隔（毫秒）：慢轮询约 2.5Hz 刷状态栏，不刷屏）</summary>
        private const int ScanProgressIntervalMs = 400;

        /// <summary>
        /// 上一次送风机连接状态（，边沿检测）
        /// 由"已连接 → 未连接"时提示一次"送风机已断开"，避免每个轮询周期刷日志。
        /// </summary>
        private bool _lastFanConnected;

        /// <summary>
        /// 存储所有气压表的最新数据
        /// Key: 设备编号，Value: 气压表数据
        /// 【线程安全】使用 _cacheLock 保护
        /// </summary>
        private readonly Dictionary<int, BarometerData> _barometerDataCache = new Dictionary<int, BarometerData>();

        /// <summary>
        /// 工位静态信息存储（）
        /// Key: 工位编号，Value: 该工位的 SN / 配方 / 延时配置。
        /// 【用途】真实气压表只上报压力，SN / 配方 / 延时无法从设备读取，
        /// 需由上位机维护（ID 绑定扫码/手动录入 SN、工位设置窗口录入配方/延时），
        /// 再在每次采集时叠加到 BarometerData 上，让工位面板同步展示。
        /// 【线程安全】使用 _stationInfoLock 保护
        /// </summary>
        private readonly Dictionary<int, StationInfo> _stationInfo = new Dictionary<int, StationInfo>();

        /// <summary>
        /// 工位静态信息锁（保护 _stationInfo）
        /// 与 _cacheLock 分开：采集线程（读叠加）与 UI 线程（写绑定/设置）并发访问
        /// </summary>
        private readonly object _stationInfoLock = new object();

        /// <summary>
        /// 送风机最新数据
        /// 【线程安全】使用 _cacheLock 保护
        /// </summary>
        private FanData _fanDataCache;

        /// <summary>
        /// 数据缓存锁对象（保护 _barometerDataCache / _fanDataCache）
        /// </summary>
        private readonly object _cacheLock = new object();

        /// <summary>
        /// 采集锁对象（防止主采集定时器重入）
        /// </summary>
        private readonly object _collectLock = new object();

        /// <summary>
        /// 测试状态锁对象
        /// 保护所有"测试状态数组"的并发访问。
        /// 为什么需要独立的锁：
        /// - 采集线程（定时器）会在 CollectData 里读写这些状态
        /// - UI 线程（启动运行/停止运行/复位按钮）也会写这些状态
        /// - 不加锁会导致 bool[] 元素读写错乱
        /// </summary>
        private readonly object _stateLock = new object();

        /// <summary>
        /// 记录上一次采集周期的"报警状态"（边沿检测）
        /// 只在该路"从未报警 → 进入报警"的边沿触发一次联动输出，避免每 1s 重复下发
        /// </summary>
        private bool[] _lastAlarmStates;

        /// <summary>
        /// 每台"失压保持运行"是否已记过事件（AgingPressureLossPolicy=KeepRunning 时用）。
        /// 只在"正常 → 失压"的边沿记一条日志，不每轮刷屏；回到正常/报警/复位/启动时清零。
        /// </summary>
        private bool[] _lossNoted;

        /// <summary>
        /// MES 上报器（构造时建、Dispose 时释放；开关关闭时零开销）。
        /// </summary>
        private readonly MesReporter _mes;

        /// <summary>
        /// 规则执行器（三期；自定义报警 + 完成表达式；规则空=零开销）。
        /// </summary>
        private readonly RuleEngine _rules;

        /// <summary>
        /// 上次已记日志的规则求值错误（边沿去重：同一错误只记一次，不刷屏；
        /// 错误变化/消失重现时再记）。
        /// </summary>
        private string _lastRuleErrorLogged = "";

        /// <summary>
        /// 每台是否正在老化测试
        /// 由"启动运行/停止运行/报警/复位"控制
        /// </summary>
        private bool[] _testingStates;

        /// <summary>
        /// 每台本次测试的开始时间（真空确认完成时刻）
        /// 用于老化计时（到时自动停止）。DateTime.MinValue = 尚未开始计时
        /// 【别和烧屏时间搞混】这是"时刻"（DateTime，上电那一刻），
        /// 烧屏时间是"时长"（TimeSpan，RecipeConfig.BurnInTime），两者一个点一个段。
        /// </summary>
        private DateTime[] _testStartTimes;

        // 【大扫荡已删】_testDurations 写而不读的死数组（真正判定读 _sessionDurationSecs）：
        // 留着只会误导后人，声明与 5 处读写同步删除。

        /// <summary>
        /// 每台"真空确认"的开始时间（开阀时刻）
        /// DateTime.MinValue = 已确认完成（真空已建立）或未在测试
        /// 非 MinValue = 仍在"真空确认宽限窗口"内（等待压力进入正常区间）
        /// </summary>
        private DateTime[] _vacuumConfirmTimes;

        // =====================================================================
        // 三阶段老化状态机 + 任务定格参数 + 断电恢复持久化
        // 时序：启动(只开阀) → Vacuuming(等真空到位+延时时间) → 上电 → Aging(配方时长)
        //       → 到时自动完成(PASS·待取料)。报警按责任分产品 FAIL / 设备异常。
        // =====================================================================

        /// <summary>
        /// 每台当前所处的老化子阶段（None/Vacuuming/Aging）
        /// 【为什么需要子阶段】原来"测试中"一个 bool 无法表达"阀开了但还没上电"，
        /// 而安全规则恰恰要求这个区分：Vacuuming 阶段载台必须断电，
        /// 真空建立失败就永远不该带电。
        /// </summary>
        private AgingPhase[] _testPhases;

        /// <summary>
        /// 每台本次测试的开阀时刻（延时时间与真空确认超时的计时起点 t0）
        /// </summary>
        private DateTime[] _valveOpenTimes;

        /// <summary>
        /// 每台本次任务的"定格参数"——启动测试瞬间从工位配方/全局配置抄写一份：
        /// 老化时长（秒，0=不限）、延时时间（秒）、报警阈值（kPa）。
        /// 【为什么要定格】测试跑几小时的中途操作员可能改配置/换配方，
        /// 进行中的任务必须用启动那一刻的参数跑完，否则同一批产品工艺不一致，
        /// 质量数据没法追溯。
        /// 无任务时三者恒为"清零态"（时长/延时=0、阈值=全局值）：
        /// 所有清理点（停止/复位/急停/完成/报警）清时长延时的同时必须把阈值同步回全局，
        /// 否则残留的旧阈值会让后人误以为"退出测试还有定格生效"。
        /// SN/配方快照同数组家族：启动采、五清理点同步清（空=无快照，
        /// ResolveEventIdentity 自动回退现值，复位/下料判定行天然走现值）。
        /// </summary>
        private int[] _sessionDurationSecs;
        private int[] _sessionDelaySecs;
        private decimal[] _sessionThresholdKPa;
        private string[] _sessionSn;
        private string[] _sessionRecipe;
        /// <summary>
        /// 每台本次任务的 SkipVacuum 定格（【大扫荡】启动时抄 _config.SkipVacuum：
        /// 以前采集每轮活读配置，运行中翻开关/切项目，在跑 Aging 台的真空保护
        /// 当场加/卸；定格后进行中的任务不受影响，新启动的才用新值）。
        /// </summary>
        private bool[] _sessionSkipVacuum;

        /// <summary>
        /// 每台连续读取失败次数
        /// 用于通讯故障报警（连续失败 CommunicationLossAlarmCount 次 → 报警）
        /// </summary>
        private int[] _readFailCounts;

        /// <summary>
        /// 每台是否处于"勾选联动已通上电、但还没开始老化计时"的已上电标记
        /// <para>做什么：勾选联动（客户 2026-12 需求）给工位开了真空+电源，
        /// 但那只是"上料后的产品测试"，还没进老化流程。点【开始作业】时，
        /// 已上电的台**直接开始烧屏倒计时**（计时起点=点开始那一刻，真空阀保持开、电不重启），
        /// 这个标记就是告诉启动流程"这台已经通着电了，不用再等延时"。</para>
        /// <para>为什么不用读硬件输出反推：启动时逐台回读 IO 会多出 72 次网络往返，
        /// 且回读的是"当前物理状态"而非"本软件是否开的"（手工操作也会改变物理状态），
        /// 记软件自己的意图更准。</para>
        /// <para>清理点：启动时消费一次、停止/复位/急停/完成/报警时清零，
        /// 少清一处就会留下"幽灵标记"，导致下次启动把这台当成已上电（跳过早该有的延时等待）。</para>
        /// </summary>
        private bool[] _prePoweredStates;

        /// <summary>
        /// 每台最近一次成功读数的时间
        /// 用于统计"在线台数"（旧数据视为离线）
        /// </summary>
        private DateTime[] _lastGoodTimes;

        /// <summary>
        /// 系统认为送风机当前应处于的运行状态
        /// 【用途】让"首台启动/末台停止"的联动只在下发一次命令，
        /// 避免每个采集周期都重复写 0x0003/0x0002 造成无谓通讯。
        /// </summary>
        private bool _fanRunning;

        /// <summary>
        /// 上次送风机启动失败时刻（【大扫荡】失败重试节流：30s 内不再下发启动，
        /// 免得离线期间每采集轮打一次 TCP；UpdateFanLifecycle 每轮调）。
        /// </summary>
        private DateTime _lastFanStartFailTime = DateTime.MinValue;

        /// <summary>
        /// 送风机停止失败是否已记过事件（边沿标记：末台退出后停风机若下发失败，
        /// _fanRunning 保持 true 下轮继续补停；事件只记一次，不刷屏，停成功后清标记）。
        /// </summary>
        private bool _fanStopNoted = false;

        /// <summary>
        /// 当前批号（由 UI 录入批号后设置，用于日志追溯）
        /// </summary>
        private string _currentLotNumber = "";

        /// <summary>
        /// 标记是否已释放资源（volatile 保证跨线程可见）
        /// </summary>
        private volatile bool _disposed = false;

        // =====================================================================
        // IO 触发后快速跟踪刷新（）
        // 触发 IO（开/关真空阀、上/断电、启动/停止测试）后，对目标工位启动
        // 独立高频补读定时器（250ms/次），压力变化 ≤0.5 秒可见，
        // 不拖慢 72 台全量轮询链路；跟踪窗口到期自动退出恢复正常轮询。
        // =====================================================================

        /// <summary>快速跟踪补读间隔（毫秒）</summary>
        private const int QuickTrackIntervalMs = 250;

        /// <summary>单次快速跟踪最长窗口（毫秒，覆盖真空建立 15s 内从常压抽到目标负压）</summary>
        private const int QuickTrackWindowMs = 12000;

        /// <summary>正在快速跟踪的工位集合（受 <see cref="_quickTrackLock"/> 保护）</summary>
        private readonly HashSet<int> _quickTrackSet = new HashSet<int>();

        /// <summary>保护快速跟踪集合的锁</summary>
        private readonly object _quickTrackLock = new object();

        /// <summary>快速跟踪高频补读定时器（AutoReset=true，仅在集合非空时运行）</summary>
        private readonly System.Timers.Timer _quickTrackTimer;

        /// <summary>本批快速跟踪开始时间（用于窗口到期自动退出）</summary>
        private DateTime _quickTrackStart;

        /// <summary>
        /// 批量数据更新事件（一次采集周期触发一次，参数为本次采集的所有数据）
        /// 【注意】在后台线程触发，UI 层需用 BeginInvoke 切到 UI 线程
        /// </summary>
        public event EventHandler<BarometerData[]> OnBatchDataUpdated;

        /// <summary>
        /// 单台快速跟踪增量更新事件（）
        /// IO 触发后高频补读指定工位，每读到一次触发一次（参数为该工位最新数据）。
        /// 【注意】在后台线程触发，UI 层需用 BeginInvoke 切到 UI 线程更新对应面板。
        /// </summary>
        public event EventHandler<BarometerData> OnQuickTrackDataUpdated;

        /// <summary>
        /// 连接状态变更事件（语义 = IO 耦合器是否连接）
        /// 顶部"通讯模块状态"只判断耦合器（阀 / 载台电控制）是否连通：
        /// - true = 耦合器已连上；false = 耦合器未连上（气压表 / 送风机状态不并入本事件）。
        /// 送风机是可选设备，其连接状态见 <see cref="OnFanDataUpdated"/>。
        /// </summary>
        public event EventHandler<bool> OnConnectionStatusChanged;

        /// <summary>
        /// 送风机数据更新事件
        /// 送风机独立定时器轮询后触发，参数为最新 FanData（失败时为 null）
        /// 【注意】在后台线程触发，UI 层需用 BeginInvoke 切到 UI 线程
        /// </summary>
        public event EventHandler<FanData> OnFanDataUpdated;

        /// <summary>
        /// 启动/连接诊断事件（）
        /// 启动时逐步上报：实际使用的气压表串口、IO 耦合器连接结果、送风机连接结果、
        /// 耦合器自动重连成功等，UI 层把内容写进 LOG，让现场一眼看到"到底哪一步连不上"。
        /// 【注意】在后台线程触发，UI 层需用 BeginInvoke 切到 UI 线程写日志。
        /// </summary>
        public event EventHandler<string> OnDiagnostic;

        /// <summary>
        /// 气压表轮询进度事件（V1.103 离线加速：慢轮询时节流广播，状态栏在线数实时爬）
        /// 【注意】在后台线程触发，UI 层需用 BeginInvoke 切到 UI 线程。
        /// </summary>
        public event EventHandler<BarometerScanProgressEventArgs> OnScanProgress;

        /// <summary>
        /// 真空异常事件（蜂鸣提醒用；只在"真空类"报警边沿触发一次）。
        /// 触发源：老化中压力越限、真空建立超时（停机报警）；
        /// 以及 AgingPressureLossPolicy=KeepRunning 时的失压边沿（只记不停，压力恢复会再发清除事件）。
        /// 【注意】在后台线程触发，UI 层需用 BeginInvoke 切到 UI 线程。
        /// </summary>
        public event EventHandler<VacuumAlarmEventArgs> OnVacuumAlarm;

        /// <summary>
        /// 报警解除事件（参数=已恢复空闲/已复位的工位号；null=全部解除，急停用）。
        /// 复位/停止/急停/重新启动时触发，供蜂鸣器等提醒设施收尾。
        /// 【注意】可能在 UI 线程（按钮）或后台线程（采集）触发，订阅方自行判 InvokeRequired。
        /// </summary>
        public event EventHandler<int[]> OnAlarmCleared;

        /// <summary>
        /// 逐个订阅者隔离地广播真空异常（一个订阅者抛异常不能拖累其它订阅者/采集线程）。
        /// </summary>
        private void RaiseVacuumAlarm(int deviceId, string reason, bool keepRunning)
        {
            var handler = OnVacuumAlarm;
            if (handler == null) return;
            var args = new VacuumAlarmEventArgs
            {
                DeviceId = deviceId,
                Reason = reason ?? "",
                KeepRunning = keepRunning
            };
            foreach (EventHandler<VacuumAlarmEventArgs> single in handler.GetInvocationList())
            {
                try { single(this, args); }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[真空报警事件] 订阅者异常: {ex.Message}"); }
            }
        }

        /// <summary>
        /// 广播报警解除（null=全部；逐个订阅者隔离）。
        /// </summary>
        private void RaiseAlarmCleared(int[] deviceIds)
        {
            var handler = OnAlarmCleared;
            if (handler == null) return;
            foreach (EventHandler<int[]> single in handler.GetInvocationList())
            {
                try { single(this, deviceIds); }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[报警解除事件] 订阅者异常: {ex.Message}"); }
            }
        }

        /// <summary>
        /// 上次启动失败的诊断信息（）
        /// 供 MainForm 启动失败时把原因写到 LOG/提示，避免"只显示未连接却不知道原因"。
        /// </summary>
        public string LastStartupError { get; private set; } = "";

        /// <summary>
        /// 当前批号（用于日志追溯）
        /// </summary>
        public string CurrentLotNumber
        {
            get { return _currentLotNumber; }
            set { _currentLotNumber = value ?? ""; }
        }

        /// <summary>
        /// 是否启用了送风机
        /// </summary>
        public bool IsFanEnabled => _config.FanEnabled;

        /// <summary>
        /// 设备配置（只读引用）。
        /// 【用途】各窗体（通讯测试 / 送风机测试 / 系统设置）读取连接参数与备用映射配置时，
        /// 统一通过本属性拿配置，与主窗体共用同一实例，保证"一台设备一条连接"口径一致。
        /// </summary>
        public DeviceConfig Config => _config;

        /// <summary>
        /// IO 耦合器当前是否已连接（）
        /// 顶部"通讯模块状态"标签的数据源：只反映耦合器（阀 / 载台电控制）是否连通。
        /// 后台读/写失败时会自动置 false，TryReconnectIo 自动重连成功后置 true。
        /// </summary>
        public bool IsIoConnected => _ioController.IsConnected;

        /// <summary>
        /// 按当前 _config.TotalBarometers 重建全部工位状态数组。
        /// 【大扫荡】构造与项目热更共用：以前数组只在构造定长，切项目改工位数后
        /// CopyFrom 只换血不换数组——调大→采集越界（整轮被吞）+ 规则静默失效；
        /// 调小→尾部在测台快照丢、停机循环够不到它们的阀/电（硬件保持上电无人关）。
        /// 调用方（ReloadActiveProject）必须已暂停采集且确认无在测（热更前置约束），
        /// 重建即清空全部状态（新项目旧状态无意义）。
        /// </summary>
        public void RebuildStationArrays()
        {
            lock (_stateLock)
            {
                int n = _config.TotalBarometers;
                _lastAlarmStates = new bool[n];
                _lossNoted = new bool[n];
                _testingStates = new bool[n];
                _testStartTimes = new DateTime[n];
                _vacuumConfirmTimes = new DateTime[n];
                _readFailCounts = new int[n];
                _lastGoodTimes = new DateTime[n];
                // 勾选联动的"已上电"标记：重建即全清（换项目/改工位数后旧标记无意义）
                _prePoweredStates = new bool[n];

                // 三阶段状态机数组（None=全部未在测试；定格参数先清零）
                _testPhases = new AgingPhase[n];
                _valveOpenTimes = new DateTime[n];
                _sessionDurationSecs = new int[n];
                _sessionDelaySecs = new int[n];
                _sessionThresholdKPa = new decimal[n];
                _sessionSn = new string[n];
                _sessionRecipe = new string[n];
                _sessionSkipVacuum = new bool[n];
            }
            // 【复查补齐】工位静态信息（SN/配方/延时绑定）同步清：新项目旧绑定无意义，
            // 以前缩工位数后 GetStationInfo(50) 还吐旧项目的残留，回显串项目。
            // 单独持 _stationInfoLock（不与 _stateLock 嵌套，锁顺序零风险）。
            lock (_stationInfoLock)
            {
                _stationInfo.Clear();
            }
            lock (_cacheLock)
            {
                _barometerDataCache.Clear();
            }
            // 规则引擎的 TrueSince 数组同尺寸，一起重建（旧计时作废，下轮自动重编）。
            // 构造期 _rules 还没 new（Init 先于构造尾的赋值），跳过即可，
            // 构造尾会按总数正式 new；热更时 _rules 已存在，走 Resize。
            if (_rules != null)
            {
                _rules.Resize(_config.TotalBarometers);
            }
            // 采集间隔跟新配置走（以前构造定死，热更改间隔不生效）。
            if (_collectTimer != null && _config.CollectInterval > 0)
            {
                _collectTimer.Interval = _config.CollectInterval;
            }
        }

        private void InitStationArrays()
        {
            RebuildStationArrays();
        }

        /// <summary>
        /// 初始化设备管理器（生产路径：按配置自动创建真实/Mock 实现）。
        /// </summary>
        public DeviceManager(DeviceConfig config) : this(config, null, null, null)
        {
        }

        /// <summary>
        /// 初始化设备管理器（依赖注入构造——回归集成测试专用）
        /// 【为什么开放注入】三阶段老化状态机的行为验证需要"可控的压力序列 +
        /// 可记录的输出调用"（Fake 设备），而本类原来在构造函数里硬编码 new
        /// Mock/Real 实现，外部无法替身。开放此重载后：
        /// - 生产路径走无参设备版本（行为完全不变）；
        /// - 测试 harness 传入 Fake 实现即可端到端驱动状态机
        ///   （启动→抽真空→上电→计时→完成/报警/恢复）。
        /// 任一参数传 null 时按原逻辑自动创建（config 决定 Mock 或真实实现）。
        /// </summary>
        public DeviceManager(DeviceConfig config,
            IBarometerReader barometerReaderOverride,
            IIoController ioControllerOverride,
            IFanController fanControllerOverride)
        {
            // 【大扫荡】构造守卫：以前 config=null 直接 NRE、CollectInterval≤0 建 Timer 即抛、
            // TotalBarometers≤0 建零长数组（后面全越界）。非法配置尽早炸，不带病跑。
            if (config == null) throw new ArgumentNullException("config");
            if (config.TotalBarometers <= 0)
                throw new ArgumentOutOfRangeException("config", "TotalBarometers 必须 > 0");
            if (config.CollectInterval <= 0) config.CollectInterval = 1000;
            _config = config;

            // 初始化硬件接口实现（真实 / Mock 二选一，由 App.config 的 UseMockCommunication 决定；
            // 测试可通过 override 参数注入 Fake 实现）
            if (barometerReaderOverride != null)
            {
                _barometerReader = barometerReaderOverride;
            }
            else if (_config.UseMockCommunication)
            {
                _barometerReader = new MockBarometerReader();
            }
            else
            {
                _barometerReader = new ModbusRtuBarometerReader();
            }

            if (ioControllerOverride != null)
            {
                _ioController = ioControllerOverride;
            }
            else if (_config.UseMockCommunication)
            {
                _ioController = new MockIoController();
            }
            else
            {
                _ioController = new ModbusTcpIoController();
            }

            if (fanControllerOverride != null)
            {
                _fanController = fanControllerOverride;
            }
            else if (_config.UseMockCommunication)
            {
                // 送风机 Mock：只有启用送风机时才创建
                _fanController = _config.FanEnabled ? new MockFanController() : null;
            }
            else
            {
                // 送风机真实实现：只有启用送风机时才创建
                _fanController = _config.FanEnabled ? new FanControllerClient() : null;
            }

            // 载台电流表（Q2 通用骨架）：只有启用回采时才创建；
            // Mock 有数 / 真实端是占位桩（连不上、读 NaN，绝不拖垮采集）。
            // 测试注入：本构造不设 override（现状回归用 Mock 即可覆盖骨架；真驱动到货再补注入口）。
            if (_config.UsePowerMeter)
            {
                _powerMeter = _config.UseMockCommunication
                    ? (IPowerMeter)new MockPowerMeter()
                    : (IPowerMeter)new PowerMeterClient();
            }
            else
            {
                _powerMeter = null;
            }

            // 初始化状态数组（按气压表总数）
            InitStationArrays();

            // 订阅错误事件（使用命名方法，便于 Dispose 时取消订阅）
            _barometerReader.OnError += BarometerReader_OnError;
            _ioController.OnError += IoController_OnError;
            if (_fanController != null)
            {
                _fanController.OnError += FanController_OnError;
            }
            if (_powerMeter != null)
            {
                _powerMeter.OnError += PowerMeter_OnError;
            }

            // 主采集定时器（72 台气压表 + IO）
            _collectTimer = new System.Timers.Timer(_config.CollectInterval);
            _collectTimer.Elapsed += CollectTimer_Elapsed;
            _collectTimer.AutoReset = true;

            // IO 触发后快速跟踪定时器（）
            // 初始不启动，仅在 StartQuickTracking 加入工位后运行；集合空时自动停止。
            _quickTrackTimer = new System.Timers.Timer(QuickTrackIntervalMs);
            _quickTrackTimer.Elapsed += QuickTrackTimer_Elapsed;
            _quickTrackTimer.AutoReset = true;

            // 送风机独立轮询定时器（只有启用时才创建）
            if (_config.FanEnabled)
            {
                _fanTimer = new System.Timers.Timer(FanPollIntervalMs);
                _fanTimer.Elapsed += FanTimer_Elapsed;
                _fanTimer.AutoReset = true;
            }

            // MES 上报器（持 _config 引用读最新配置；MesEnabled=false 时
            // Report 直接返回、worker 懒建，零开销；Dispose 时释放后台线程）
            _mes = new MesReporter(_config);

            // 规则执行器（编译缓存 + 持续计时；规则全空时 Eval 直接返回，零开销）
            _rules = new RuleEngine(_config.TotalBarometers);
        }

        /// <summary>
        /// 气压表读取器错误回调
        /// </summary>
        private void BarometerReader_OnError(object sender, string message)
        {
            System.Diagnostics.Debug.WriteLine($"气压表读取错误: {message}");
        }

        /// <summary>
        /// IO控制器错误回调
        /// </summary>
        private void IoController_OnError(object sender, string message)
        {
            System.Diagnostics.Debug.WriteLine($"IO控制错误: {message}");
        }

        /// <summary>
        /// 送风机错误回调（）
        /// </summary>
        private void FanController_OnError(object sender, string message)
        {
            System.Diagnostics.Debug.WriteLine($"送风机错误: {message}");
        }

        /// <summary>
        /// 电表错误回调（Q2 骨架：只记 Debug，不弹框不记 CSV，
        /// 电表是记录型外设，报错不能干扰老化主流程）。
        /// </summary>
        private void PowerMeter_OnError(object sender, string message)
        {
            System.Diagnostics.Debug.WriteLine($"电表错误: {message}");
        }

        /// <summary>
        /// 启动设备管理器
        /// 连接设备并开始数据采集
        /// 送风机是可选设备：连接失败不影响整机启动，
        /// 只记日志（送风机独立定时器会周期尝试自动重连）。
        /// 只要求"气压表串口"连通；IO 耦合器/送风机是可选设备，
        /// 断开不影响压力采集。返回值 = 气压表是否连通。
        /// </summary>
        /// <returns>是否启动成功（成功 = 气压表串口已连接）</returns>
        public bool Start()
        {
            try
            {
                // 收集启动失败原因，最后汇总进 LastStartupError（供 MainForm 提示）
                var startupErrors = new List<string>();

                // ===== 连接各设备（气压表=主设备；耦合器/送风机=可选设备） =====

                // 连接气压表读取器（主设备：串口连不上则无法采集压力数据）
                bool barometerConnected = _barometerReader.Connect(_config);
                if (barometerConnected)
                {
                    Diagnostic($"气压表串口已连接：{(_barometerReader.CurrentPortName ?? _config.PortName)}");
                }
                else
                {
                    string msg =
                        $"气压表串口连接失败（配置端口 {_config.PortName} 不存在且未识别到 CH340，请检查 RS485 适配器/驱动）";
                    startupErrors.Add(msg);
                    Diagnostic(msg);
                }

                // 连接IO耦合器（可选：断开不影响压力采集，仅阀/载台电控制不可用，会自动重连）
                bool ioConnected = _ioController.Connect(_config);
                if (ioConnected)
                {
                    Diagnostic($"IO耦合器已连接：{_config.PlcAddress}:{_config.PlcPort}");
                }
                else
                {
                    string msg =
                        $"IO耦合器 {_config.PlcAddress}:{_config.PlcPort} 连接失败（不影响气压表采集，控制阀/载台电暂不可用，将自动重连）";
                    startupErrors.Add(msg);
                    Diagnostic(msg);
                }

                // 尝试连接送风机（独立 try/catch 隔离，失败只记诊断）
                TryConnectFan();

                // 尝试连接电表（可选外设，与送风机同口径：失败只记诊断；
                // Mock 秒连，真桩连不上——两种都不影响整机启动）
                TryConnectPowerMeter();

                // 汇总启动失败原因（若都成功则保持空字符串）
                LastStartupError = string.Join("；", startupErrors);

                // ===== 门禁解耦（V1.16 核心修复 + 大扫荡补完） =====
                // 原来要求"气压表 + 耦合器全部成功"才启动采集；耦合器连不上时会把
                // 气压表和送风机一起回滚、定时器也不启动 → 整个界面无数据。
                // V1.16：只要气压表连通就开始采集（压力数据优先）；耦合器/送风机断开
                // 不影响主链路，各自在后台自动重连。
                // 【大扫荡】气压表没连上也启动定时器：CollectData 本来就能处理全 null
                //（失败计数+安全兜底），重连心跳寄生在采集循环里；以前定时器不起，
                // 开机没插 RS485 则之后插上也永不自愈，只能重启。
                // 先启动定时器、再上报连接状态、最后后台首轮采集：
                // 现场 72 台首轮轮询可达分钟级（离线台逐台超时），原来同步采集会拖住
                // Start 返回，扫码枪连接与顶部状态刷新被迫排队等它，界面长时间无数据。
                // 新顺序：连接结果立即可见，首轮数据随后经正常广播补上。
                // 启动数据采集定时器
                _collectTimer.Start();

                // 送风机独立轮询定时器：无论主设备是否连通都启动
                //（送风机是独立 TCP 设备，可以单独工作）
                if (_fanTimer != null) _fanTimer.Start();

                // 触发连接状态变更事件（语义：IO 耦合器是否连接）
                // 顶部"通讯模块状态"只判断耦合器（阀 / 载台电控制）是否连通，
                // 不再用气压表串口状态冒充耦合器状态。
                _lastIoConnected = ioConnected;
                OnConnectionStatusChanged?.Invoke(this, ioConnected);

                // 初始化边沿检测的"上一次"状态：
                // 之后某个设备中途断开时，能正确识别"已连接 → 未连接"边沿并提示一次。
                _barometerWasConnected = barometerConnected;
                _lastFanConnected = _fanController != null && _fanController.IsConnected;

                // 首轮采集放后台（与 Start 调用方并行）：计时 + 防重入（与定时器同锁），
                // 完成后记一条"在线 X/Y、离线台号、耗时"诊断，现场一眼定位是哪些表没回。
                System.Threading.Tasks.Task.Run(() =>
                {
                    if (_disposed) return;
                    if (!Monitor.TryEnter(_collectLock)) return;
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    try
                    {
                        try { CollectData(); }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine($"[启动] 首轮采集失败: {ex.Message}");
                        }
                        sw.Stop();
                        try
                        {
                            int online = GetOnlineCount();
                            int total = _config.TotalBarometers;
                            var offline = GetOfflineIds();
                            Diagnostic(BuildFirstPollSummary(online, total, offline, sw.ElapsedMilliseconds));
                        }
                        catch { /* 诊断行失败不影响采集 */ }
                    }
                    finally
                    {
                        Monitor.Exit(_collectLock);
                    }
                });

                return barometerConnected;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"设备管理器启动失败: {ex.Message}");
                LastStartupError = $"设备管理器启动异常：{ex.Message}";
                return false;
            }
        }

        /// <summary>
        /// 尝试连接送风机（可选设备）
        /// 独立 try/catch：连接失败只记诊断，不影响整机启动。
        /// 送风机连接失败后，其独立定时器的 EnsureConnected 会按节流自动重连。
        /// </summary>
        private void TryConnectFan()
        {
            try
            {
                if (_fanController != null && !_fanController.IsConnected)
                {
                    bool ok = _fanController.Connect(_config);
                    Diagnostic(ok
                        ? $"冷却送风机已连接：{(_fanController.ActiveIp ?? _config.FanIpAddress)}:{_config.FanPort}"
                        : "冷却送风机连接失败（已尝试候选 IP），将按节流自动重连，请检查送风机 IP/网线");
                }
            }
            catch (Exception ex)
            {
                Diagnostic($"冷却送风机连接异常：{ex.Message}");
            }
        }

        /// <summary>
        /// 尝试连接电表（可选外设，与 TryConnectFan 同口径）。
        /// 独立 try/catch：连接失败只记诊断，不影响整机启动；采集循环里读数前
        /// 同样判 IsConnected（见 CollectData 3.6），中途掉线自动按 NaN 处理。
        /// </summary>
        private void TryConnectPowerMeter()
        {
            try
            {
                if (_powerMeter != null && !_powerMeter.IsConnected)
                {
                    bool ok = _powerMeter.Connect(_config);
                    Diagnostic(ok
                        ? "载台电表已连接，电流回采开始"
                        : "载台电表未连接（Mock 关或真实桩待电表选型），电流按无数据处理");
                }
            }
            catch (Exception ex)
            {
                Diagnostic($"载台电表连接异常：{ex.Message}");
            }
        }

        /// <summary>
        /// 上报诊断信息（）
        /// 触发 OnDiagnostic 事件 + 写 Debug 输出。
        /// 【注意】可能在后台线程调用，UI 层订阅后需用 BeginInvoke 切回 UI 线程。
        /// </summary>
        /// <param name="message">诊断文本</param>
        private void Diagnostic(string message)
        {
            System.Diagnostics.Debug.WriteLine($"[诊断] {message}");
            OnDiagnostic?.Invoke(this, message);
        }

        /// <summary>
        /// IO 耦合器心跳 + 自动重连（）
        /// 门禁解耦后，耦合器断开只影响"阀 / 载台电"控制，不影响压力采集。
        /// 本方法在每个采集周期调用：
        /// - 状态边沿检测：连上/断开各上报一次 OnConnectionStatusChanged（顶部标签实时更新），
        ///   并在"已连接 → 断开"边沿记一次日志，明确提醒"哪个设备断了"；
        /// - 未连接时按节流（5 秒）在后台线程静默重连，连上后提示一次；失败过程不刷日志。
        /// 现场重启耦合器 / 插拔网线后，几秒内自动恢复控制，不用重启程序。
        /// </summary>
        private void TryReconnectIo()
        {
            // ===== 状态边沿检测 =====
            // 每个采集周期比对一次"当前耦合器连接状态"与"上次上报的状态"：
            // 连上 → 上报 true，断开（读/写失败自动置 false）→ 上报 false，
            // 顶部"通讯模块状态"标签据此实时显示耦合器是否连接。
            bool ioConnectedNow = _ioController.IsConnected;
            if (ioConnectedNow != _lastIoConnected)
            {
                _lastIoConnected = ioConnectedNow;
                OnConnectionStatusChanged?.Invoke(this, ioConnectedNow);

                // 只在"已连接 → 断开"边沿提示一次"哪里断了"；
                // 重连成功由下面 Connect 成功分支提示（避免每个采集周期刷日志）。
                if (!ioConnectedNow)
                {
                    Diagnostic("IO耦合器已断开（通讯异常），正在后台自动重连...");
                }
            }

            // 已连接则无需处理
            if (ioConnectedNow) return;

            // 节流：两次重连尝试至少间隔 5 秒，避免对已断开的设备频繁发起连接。
            // 【大扫荡】负跨度钳零：时钟拨慢时 (Now-last) 为负，负数恒 < 间隔=重连饿死
            // 到时钟追上为止；拨慢=已超时，直接允许重连。
            double idleMs = (DateTime.Now - _lastIoConnectAttempt).TotalMilliseconds;
            if (idleMs >= 0 && idleMs < IoReconnectIntervalMs) return;
            _lastIoConnectAttempt = DateTime.Now;

            // 在后台线程执行连接（耦合器 TCP 超时最长约 3 秒），不阻塞采集循环
            System.Threading.Tasks.Task.Run(() =>
            {
                bool ok = _ioController.Connect(_config);
                if (ok)
                {
                    Diagnostic($"IO耦合器已自动重连：{_config.PlcAddress}:{_config.PlcPort}");
                    // 重连成功 → 上报"已连接"（边沿检测会在下一采集周期覆盖，这里立即上报更及时）
                    _lastIoConnected = true;
                    OnConnectionStatusChanged?.Invoke(this, true);
                }
                // 连接失败：静默（V1.16.2 心跳机制下后台继续按节流重试，不再报"自动重连已停止"）
            });
        }

        /// <summary>
        /// IO 耦合器按需连接（）
        /// 用户操作需要耦合器时（上电/开阀/启动停止测试等）调用：
        /// 已连接直接返回 true；未连接则立即重连一次（即使自动重连已放弃），
        /// 连上则复位自动重连状态，连不上返回 false（由调用方弹窗提示"耦合器未连接，请先连接"）。
        /// 【注意】在调用线程同步执行，耦合器 TCP 超时最长约 3 秒。
        /// </summary>
        /// <returns>当前是否可用（已连接）</returns>
        public bool EnsureIoConnected()
        {
            if (_ioController.IsConnected) return true;

            bool ok = _ioController.Connect(_config);
            if (ok)
            {
                // 按需连上：更新状态并上报（心跳机制下后台会持续静默重连，无需复位计数）
                _lastIoConnected = true;
                OnConnectionStatusChanged?.Invoke(this, true);
                Diagnostic($"IO耦合器已连接：{_config.PlcAddress}:{_config.PlcPort}");
            }
            return ok;
        }

        /// <summary>
        /// 按最新配置重连气压表串口（系统设置保存后热生效）
        /// Connect 内部会先断开旧串口，再按新参数（端口 / 波特率 / 超时等）重新连接。
        /// 【注意】应在后台线程调用（打开串口 + 建 Modbus 主站耗时）。
        /// </summary>
        public void ReconnectBarometerReader()
        {
            try
            {
                bool ok = _barometerReader.Connect(_config);
                if (ok)
                {
                    _barometerWasConnected = true;
                    Diagnostic($"气压表串口已按新配置重连：{(_barometerReader.CurrentPortName ?? _config.PortName)}");
                }
                else
                {
                    Diagnostic("气压表串口重连失败（新配置端口不可用），请检查串口参数");
                }
            }
            catch (Exception ex)
            {
                Diagnostic($"气压表串口重连异常：{ex.Message}");
            }
        }

        /// <summary>
        /// 按最新配置强制重连 IO 耦合器（系统设置保存后热生效）
        /// 与 <see cref="EnsureIoConnected"/> 不同：即使当前已连接也先断开，
        /// 用新 IP / 端口 / 超时重新连接。
        /// 【注意】应在后台线程调用（TCP 连接超时最长约 3 秒）。
        /// </summary>
        public void ReconnectIo()
        {
            try
            {
                _ioController.Disconnect();
                bool ok = _ioController.Connect(_config);
                _lastIoConnected = ok;
                OnConnectionStatusChanged?.Invoke(this, ok);
                Diagnostic(ok
                    ? $"IO耦合器已按新配置重连：{_config.PlcAddress}:{_config.PlcPort}"
                    : $"IO耦合器重连失败：{_config.PlcAddress}:{_config.PlcPort}，后台将自动重试");
            }
            catch (Exception ex)
            {
                Diagnostic($"IO耦合器重连异常：{ex.Message}");
            }
        }

        /// <summary>
        /// 按最新配置强制重连送风机（系统设置保存后热生效）
        /// 与 <see cref="ReconnectFan"/> 不同：即使已连接也先断开，
        /// 用新 IP / 端口 / 候选列表重新连接。
        /// 【注意】应在后台线程调用。
        /// </summary>
        public void ForceReconnectFan()
        {
            if (_fanController == null) return;
            try
            {
                _fanController.Disconnect();
                bool ok = _fanController.ReconnectNow();
                Diagnostic(ok
                    ? $"冷却送风机已按新配置重连：{(_fanController.ActiveIp ?? _config.FanIpAddress)}:{_config.FanPort}"
                    : "冷却送风机重连失败（新配置 IP 不可用），请检查 IP/网线");
            }
            catch (Exception ex)
            {
                Diagnostic($"冷却送风机重连异常：{ex.Message}");
            }
        }

        /// <summary>
        /// 更新主采集定时器间隔（系统设置保存 CollectInterval 后热生效）
        /// </summary>
        public void UpdateCollectInterval(int intervalMs)
        {
            _collectTimer.Interval = intervalMs;
        }

        /// <summary>
        /// 暂停主采集（项目切换时调用；不碰连接不断硬件）。
        /// 只停 _collectTimer（压力/IO 主链路），送风机独立定时器与重连节流不动——
        /// 它们读的是跟机器的配置，与项目无关，停了反而丢温度曲线。
        /// </summary>
        /// <returns>暂停前采集是否在跑（调用方原样传给 ResumeCollection 恢复）</returns>
        public bool PauseCollection()
        {
            bool wasRunning = _collectTimer.Enabled;
            _collectTimer.Stop();
            return wasRunning;
        }

        /// <summary>
        /// 恢复主采集（PauseCollection 的另一半；wasRunning=false 时不启动，
        /// 保持"原来就没跑"的状态，不擅自开采集）。
        /// </summary>
        /// <param name="wasRunning">PauseCollection 的返回值</param>
        public void ResumeCollection(bool wasRunning)
        {
            if (wasRunning && !_collectTimer.Enabled) _collectTimer.Start();
        }

        /// <summary>
        /// 清掉跟项目走的内存状态（项目切换时调用，切前必须无在测）。
        /// 【清什么、为什么】
        /// - _stationInfo（SN/配方/延时指派）：工位设置是跟项目的，旧项目的指派
        ///   带到新项目 = 张冠李戴（面板上挂着别家的 SN 跑新工艺）。必须清零，
        ///   新项目按自己的 StationSettings.json 重新指派；
        /// - 规则持续计时（_rules.ResetStation）：自定义报警规则是跟项目的，
        ///   旧规则攒了一半的"持续秒"不能带到新规则上（V1.69 家规：状态变迁调 Reset）。
        /// 【不清什么、为什么】
        /// - 压力/IO 实时缓存：下个采集周期（1 秒）自然刷新， Pain 无需清；
        ///   清了反而闪一下空面板；
        /// - 测试状态数组/快照：调用方已保证 TestingCount==0，idle 台无状态可清；
        ///   且 StopAll 会写 IO 全 OFF + 停风机，那是急停动作，切换项目不该动硬件。
        /// 线程安全：_stationInfo 持 _stationInfoLock，规则计时持 _stateLock，
        /// 与采集线程同锁；调用方还停了主采集，双保险。
        /// </summary>
        public void ClearProjectScopedState()
        {
            lock (_stationInfoLock)
            {
                _stationInfo.Clear();
            }
            lock (_stateLock)
            {
                for (int i = 0; i < _config.TotalBarometers; i++)
                {
                    _rules.ResetStation(i + 1);
                }
            }
        }

        /// <summary>
        /// 气压表串口心跳 + 后台自动重连（）
        /// 每个采集周期调用一次：
        /// - 状态边沿：气压表由"已连接 → 未连接"时，记一次"气压表串口已断开"日志，
        ///   明确提醒操作员哪个设备断了（ModbusRtuBarometerReader 检测到端口级故障
        ///   会自动把 IsConnected 置 false，本方法据此感知）；
        /// - 未连接时按节流（5 秒）在后台线程重连，连上后提示一次；失败过程静默不刷日志。
        /// 【性能】重连在 Task.Run 后台执行，不阻塞 72 台采集主链路；串口未连接时
        /// ReadAllData 几乎零开销，不影响其它设备（耦合器/送风机各自独立重连）。
        /// </summary>
        private void TryReconnectBarometer()
        {
            bool baroConnected = _barometerReader.IsConnected;

            // 边沿：已连接 → 未连接，提示一次"哪里断了"
            if (_barometerWasConnected && !baroConnected)
            {
                _barometerWasConnected = false;
                Diagnostic("气压表串口已断开（RS485 适配器被拔出/掉线），正在后台自动重连...");
            }
            if (baroConnected)
            {
                _barometerWasConnected = true;
                return;
            }

            // 节流：至少间隔 5 秒，避免对已断开的串口频繁重连
            // 【大扫荡】负跨度钳零（同 TryReconnectIo：时钟拨慢不饿死重连）。
            double baroIdleMs = (DateTime.Now - _lastBarometerReconnectAttempt).TotalMilliseconds;
            if (baroIdleMs >= 0 && baroIdleMs < BarometerReconnectIntervalMs) return;
            _lastBarometerReconnectAttempt = DateTime.Now;

            // 后台线程重连（打开串口 + 建 Modbus 主站，约几十毫秒），不阻塞采集循环
            System.Threading.Tasks.Task.Run(() =>
            {
                bool ok = _barometerReader.Connect(_config);
                if (ok)
                {
                    _barometerWasConnected = true;
                    Diagnostic($"气压表串口已重连：{(_barometerReader.CurrentPortName ?? _config.PortName)}");
                }
                // 重连失败：静默（后台继续按节流重试）
            });
        }

        /// <summary>
        /// 停止设备管理器
        /// 停止数据采集并断开设备连接
        /// </summary>
        public void Stop()
        {
            // 先停止定时器，防止新的采集任务进入
            _collectTimer.Stop();
            if (_fanTimer != null) _fanTimer.Stop();

            // 断开硬件连接
            _barometerReader.Disconnect();
            _ioController.Disconnect();
            if (_fanController != null) _fanController.Disconnect();

            // 仅在非 Dispose 期间触发事件
            if (!_disposed)
            {
                OnConnectionStatusChanged?.Invoke(this, false);
            }
        }

        /// <summary>
        /// 获取指定设备的最新数据（返回副本，避免外部修改污染缓存）
        /// </summary>
        public BarometerData GetBarometerData(int deviceId)
        {
            lock (_cacheLock)
            {
                _barometerDataCache.TryGetValue(deviceId, out BarometerData data);
                return data?.Clone();
            }
        }

        /// <summary>
        /// 获取所有设备的最新数据（返回副本）
        /// </summary>
        public BarometerData[] GetAllBarometerData()
        {
            lock (_cacheLock)
            {
                var data = new BarometerData[_config.TotalBarometers];
                for (int i = 0; i < _config.TotalBarometers; i++)
                {
                    _barometerDataCache.TryGetValue(i + 1, out BarometerData original);
                    data[i] = original?.Clone();
                }
                return data;
            }
        }

        /// <summary>
        /// 获取指定工位的静态信息（SN / 配方 / 延时，）
        /// 用于工位设置窗口回显。返回副本，避免外部修改污染内部存储。
        /// </summary>
        /// <param name="deviceId">工位编号（1 ~ TotalBarometers）</param>
        /// <returns>工位静态信息；未配置过时返回 null</returns>
        public StationInfo GetStationInfo(int deviceId)
        {
            lock (_stationInfoLock)
            {
                _stationInfo.TryGetValue(deviceId, out StationInfo info);
                return info?.Clone();
            }
        }

        /// <summary>
        /// 设置指定工位的 SN（）
        /// 【调用方】ID 绑定（IdBindingForm 保存时，扫码枪扫码或手动输入的 SN）、
        /// 工位设置窗口（StationSettingsForm 保存按钮）。
        /// 写入后，采集线程在下次采集时把 SN 叠加到该工位的数据上，
        /// 工位面板的 SN 标签即可同步显示。
        /// </summary>
        /// <param name="deviceId">工位编号（1 ~ TotalBarometers）</param>
        /// <param name="serialNumber">产品序列号（空字符串/空白视为清空）</param>
        public void SetStationSerialNumber(int deviceId, string serialNumber)
        {
            if (deviceId < 1 || deviceId > _config.TotalBarometers) return;
            string sn = serialNumber?.Trim() ?? "";
            bool rebindOnCompleted = false;
            lock (_stationInfoLock)
            {
                if (!_stationInfo.TryGetValue(deviceId, out StationInfo info))
                {
                    info = new StationInfo { DeviceId = deviceId };
                    _stationInfo[deviceId] = info;
                }
                info.SerialNumber = sn;
            }

            // 重新扫码绑定 = 新产品上料：若该台还处于"已完成·待取料"，
            // 自动复位回空闲，操作员不用再手动点复位（流水式作业少一步操作）。
            // 报警(Fault)态不自动清——漏气原因没确认前上新产品有风险，仍需人工复位。
            lock (_cacheLock)
            {
                if (_barometerDataCache.TryGetValue(deviceId, out BarometerData cached)
                    && cached != null && cached.Status == DeviceStatus.Completed)
                {
                    rebindOnCompleted = true;
                }
            }
            if (rebindOnCompleted)
            {
                ResetDevices(new[] { deviceId });
                string rbSn, rbRecipe;
                GetEventIdentity(deviceId, out rbSn, out rbRecipe);
                TestEventLogger.Write(_currentLotNumber, deviceId, "复位", "重新扫码绑定，完成态自动复位",
                    sn: rbSn, recipe: rbRecipe, result: "");
            }
        }

        /// <summary>
        /// 设置指定工位的配方名称（）
        /// 由工位设置窗口保存按钮调用。写入后采集叠加显示在工位面板配方标签上。
        /// </summary>
        /// <param name="deviceId">工位编号（1 ~ TotalBarometers）</param>
        /// <param name="recipeName">配方名称（空白视为清空）</param>
        public void SetStationRecipeName(int deviceId, string recipeName)
        {
            SetStationRecipe(deviceId, recipeName, null, null);
        }

        /// <summary>
        /// 设置指定工位的配方名称 + 负压值 + 显示模式（）
        /// 【为什么要把负压值一起存】配方的 NegativePressure 是该产品的真空工艺要求，
        /// 启动测试时要用它做"到位判定/报警阈值"。原来只存配方名字符串，
        /// 编排层拿不到数值，导致配方参数与实际判定脱节。
        /// negativePressure 传 null = 不修改已有值（兼容只改名不改工艺的调用）。
        /// 显示模式同理：配方 DisplayMode 是"这次烧什么画面"的追溯依据，
        /// 与配方名同步下发、同步清空；displayMode 传 null = 不修改已有值。
        /// </summary>
        /// <param name="deviceId">工位编号（1 ~ TotalBarometers）</param>
        /// <param name="recipeName">配方名称（空白视为清空）</param>
        /// <param name="negativePressure">配方负压值（kPa）；null = 保持不变</param>
        /// <param name="displayMode">配方显示模式；null = 保持不变</param>
        public void SetStationRecipe(int deviceId, string recipeName, decimal? negativePressure, string displayMode)
        {
            if (deviceId < 1 || deviceId > _config.TotalBarometers) return;
            string name = recipeName?.Trim() ?? "";
            lock (_stationInfoLock)
            {
                if (!_stationInfo.TryGetValue(deviceId, out StationInfo info))
                {
                    info = new StationInfo { DeviceId = deviceId };
                    _stationInfo[deviceId] = info;
                }
                info.RecipeName = name;
                if (negativePressure.HasValue)
                {
                    info.RecipeNegativePressure = negativePressure.Value;
                }
                if (displayMode != null)
                {
                    info.DisplayMode = displayMode.Trim();
                }
                // 清空配方名时把负压值与显示模式一并清掉，避免残留旧工艺
                if (string.IsNullOrEmpty(name))
                {
                    info.RecipeNegativePressure = null;
                    info.DisplayMode = null;
                }
            }
        }

        /// <summary>
        /// 把一个配方批量应用到一组工位（分组批量设置用）。
        /// </summary>
        /// <remarks>
        /// 【为什么要单开一个口】"分组批量设置"要把同一个配方套到一批台号上，
        /// 每组一次调用；口径与【批量设置配方】窗完全一致（配方名 + 负压阈值 + 显示模式
        /// ＋ 延时时间 + 烧屏时间），不许两处各写一套。
        /// <para>【在测台不受影响】工位的延时/烧屏时间在启动瞬间定格，
        /// 运行中改只对新启动生效（既有语义，本方法不额外处理）。</para>
        /// </remarks>
        /// <param name="deviceIds">工位编号数组（越界台号自动跳过）</param>
        /// <param name="recipe">要应用的配方（null 直接返回 0）</param>
        /// <returns>实际应用的工位数量</returns>
        /// <remarks>
        /// 【V2.1.3 下发即落盘】以前这里只改内存（`_stationInfo`），
        /// 落盘口（StationSettingsCache.Save）只在单工位设置窗里 →
        /// ① 分组/批量设置的结果重启或切项目后消失（客户要的"1-10 台 4H、11-20 台 8H"静默失效）；
        /// ② 单工位设置窗保存的设置也只在"再次打开该工位设置窗"时看得到，
        ///    面板显示与启动时用的却是全局默认 → "设了不生效"。
        /// 现在下发完就把涉及的工位写进项目目录的 StationSettings.json（跟项目走），
        /// 配合 <see cref="LoadStationSettingsFromCache"/> 的回灌，重启/切项目后依旧生效。
        /// </remarks>
        public int ApplyStationRecipes(int[] deviceIds, RecipeConfig recipe)
        {
            if (deviceIds == null || recipe == null) return 0;
            int applied = 0;
            var dirty = new List<StationCacheEntry>();
            foreach (int deviceId in deviceIds)
            {
                if (deviceId < 1 || deviceId > _config.TotalBarometers) continue;
                SetStationRecipe(deviceId, recipe.Name, recipe.NegativePressure, recipe.DisplayMode);
                SetStationDelayTimes(deviceId, recipe.DelayTime, recipe.BurnInTime);
                StationCacheEntry entry = BuildStationCacheEntry(deviceId);
                if (entry != null) dirty.Add(entry);
                applied++;
            }
            // 一次写盘（逐台 Save = N 次整文件落盘，72 台会明显卡）
            if (dirty.Count > 0) StationSettingsCache.SaveMany(dirty);
            return applied;
        }

        /// <summary>
        /// 用当前内存里的工位信息拼一条缓存条目（落盘用）。
        /// <para>【为什么要保留旧条目里的 SN 与极限温度】分组/批量下发只改配方与时长，
        /// 不能把工位设置窗录的 SN、极限温度冲掉 → 先取旧条目，再覆盖本次涉及的字段。</para>
        /// </summary>
        /// <param name="deviceId">工位编号</param>
        /// <returns>缓存条目；工位无信息时返回 null</returns>
        private StationCacheEntry BuildStationCacheEntry(int deviceId)
        {
            StationInfo info = GetStationInfo(deviceId);
            if (info == null) return null;
            StationCacheEntry old = null;
            try { old = StationSettingsCache.Get(deviceId); } catch { }

            return new StationCacheEntry
            {
                DeviceId = deviceId,
                SerialNumber = !string.IsNullOrEmpty(info.SerialNumber)
                    ? info.SerialNumber
                    : (old != null ? old.SerialNumber : ""),
                RecipeName = info.RecipeName ?? "",
                DelayTime = info.DelayTime ?? TimeSpan.Zero,
                BurnInTime = info.BurnInTime ?? TimeSpan.Zero,
                LimitTemperature = old != null ? old.LimitTemperature : 0m,
                NegativePressure = info.RecipeNegativePressure ?? (old != null ? old.NegativePressure : 0m),
                DisplayMode = info.DisplayMode ?? (old != null ? old.DisplayMode : "")
            };
        }

        /// <summary>
        /// 把项目目录里的工位设置（StationSettings.json）回灌到内存工位信息。
        /// <para>【为什么必须有这一步】工位设置/分组批量设置以前只写文件、不回灌内存：
        /// 重启或切项目后 `_stationInfo` 是空的 → 面板显示全局默认、启动时读不到每台的
        /// 烧屏时长 → 客户要的"1-10 工位 4H、11-20 工位 8H"**静默失效**（没有任何报错）。</para>
        /// <para>【回灌口径】只回灌有内容的条目（有配方名，或延时/烧屏时长大于 0），
        /// 空条目不覆盖内存；SN 只在内存为空时补，不覆盖内存里已有值。</para>
        /// </summary>
        /// <returns>回灌的工位数量</returns>
        public int LoadStationSettingsFromCache()
        {
            int loaded = 0;
            for (int id = 1; id <= _config.TotalBarometers; id++)
            {
                StationCacheEntry entry;
                try { entry = StationSettingsCache.Get(id); }
                catch { continue; }
                if (entry == null) continue;
                bool hasRecipe = !string.IsNullOrEmpty(entry.RecipeName);
                bool hasTime = entry.DelayTime > TimeSpan.Zero || entry.BurnInTime > TimeSpan.Zero;
                if (!hasRecipe && !hasTime) continue;

                lock (_stationInfoLock)
                {
                    if (!_stationInfo.TryGetValue(id, out StationInfo info))
                    {
                        info = new StationInfo { DeviceId = id };
                        _stationInfo[id] = info;
                    }
                    if (hasRecipe)
                    {
                        info.RecipeName = entry.RecipeName;
                        info.RecipeNegativePressure = entry.NegativePressure;
                        info.DisplayMode = entry.DisplayMode;
                    }
                    info.DelayTime = entry.DelayTime;
                    info.BurnInTime = entry.BurnInTime;
                    if (string.IsNullOrEmpty(info.SerialNumber) && !string.IsNullOrEmpty(entry.SerialNumber))
                    {
                        info.SerialNumber = entry.SerialNumber;
                    }
                }
                loaded++;
            }
            return loaded;
        }

        /// <summary>
        /// 设置指定工位的延时时间（）
        /// 由工位设置窗口保存按钮调用。写入后采集叠加显示在工位面板延时标签上。
        /// </summary>
        /// <param name="deviceId">工位编号（1 ~ TotalBarometers）</param>
        /// <param name="delayTime">延时时间（配方窗口"延时时间"，工位面板"延时时间"；可空 = 不修改）</param>
        /// <param name="burnInTime">烧屏时间（配方窗口"烧屏时间"，工位面板"烧屏时间"；可空 = 不修改）</param>
        public void SetStationDelayTimes(int deviceId, TimeSpan? delayTime, TimeSpan? burnInTime)
        {
            if (deviceId < 1 || deviceId > _config.TotalBarometers) return;
            lock (_stationInfoLock)
            {
                if (!_stationInfo.TryGetValue(deviceId, out StationInfo info))
                {
                    info = new StationInfo { DeviceId = deviceId };
                    _stationInfo[deviceId] = info;
                }
                if (delayTime.HasValue)
                {
                    // 【大扫荡】负延时钳零：以前负数原样定格，ShouldPowerOn 里
                    // elapsed>=负数恒真=免等待直接上电（配错=跳过延时保护）。
                    info.DelayTime = delayTime.Value < TimeSpan.Zero ? TimeSpan.Zero : delayTime.Value;
                }
                if (burnInTime.HasValue) info.BurnInTime = burnInTime.Value;
            }
        }

        /// <summary>
        /// 批量设置指定工位的 SN（【V1.19.11 新增，供 ID 绑定保存时调用）
        /// 一次写入多个工位的 SN，避免逐台循环加锁。
        /// </summary>
        /// <param name="serialNumbers">工位编号 → SN 的映射（无效编号自动忽略）</param>
        public void SetStationSerialNumbers(IReadOnlyDictionary<int, string> serialNumbers)
        {
            if (serialNumbers == null || serialNumbers.Count == 0) return;

            // 先记录哪些台处于"已完成·待取料"（重新扫码 = 新产品上料，自动复位）
            var completedIds = new List<int>();
            lock (_cacheLock)
            {
                foreach (int deviceId in serialNumbers.Keys)
                {
                    if (deviceId < 1 || deviceId > _config.TotalBarometers) continue;
                    if (_barometerDataCache.TryGetValue(deviceId, out BarometerData cached)
                        && cached != null && cached.Status == DeviceStatus.Completed)
                    {
                        completedIds.Add(deviceId);
                    }
                }
            }

            lock (_stationInfoLock)
            {
                foreach (var kv in serialNumbers)
                {
                    int deviceId = kv.Key;
                    if (deviceId < 1 || deviceId > _config.TotalBarometers) continue;
                    if (!_stationInfo.TryGetValue(deviceId, out StationInfo info))
                    {
                        info = new StationInfo { DeviceId = deviceId };
                        _stationInfo[deviceId] = info;
                    }
                    info.SerialNumber = kv.Value?.Trim() ?? "";
                }
            }

            // 对"重绑的已完成台"逐台复位（与单台绑定行为一致）
            if (completedIds.Count > 0)
            {
                ResetDevices(completedIds.ToArray());
                // 【大扫荡】带台号名单（以前只记"N 个"，追溯对不上具体台）。
                TestEventLogger.Write(_currentLotNumber, 0, "复位",
                    $"批量扫码重绑，{completedIds.Count} 个完成态工位自动复位" +
                    $"（{string.Join("、", completedIds.ConvertAll(id => "#" + id).ToArray())}）");
            }
        }

        /// <summary>
        /// 把工位静态信息（SN / 配方 / 延时）叠加到采集数据上（）
        /// 【为什么需要叠加】
        /// 真实气压表只上报压力，BarometerData 的 SerialNumber / RecipeName /
        /// DelayTime / BurnInTime 在采集层是空的。
        /// 工位面板（WorkstationPanelView）显示的 SN / 配方 / 延时正是读取这些字段，
        /// 所以必须在数据流出前把 _stationInfo 里维护的配置覆盖上去，
        /// 保证"有显示 SN/配方/延时 的地方都与绑定/设置关联一致"。
        /// 【与 Mock 的关系】
        /// Mock 读取器生成的 SN / 配方 / 延时是模拟值；本方法只在工位静态信息
        /// 已配置（非空）时覆盖，未配置的工位保留原值（Mock 模拟值 / 空）。
        /// </summary>
        /// <param name="data">采集到的工位数据（会被就地修改）</param>
        private void ApplyStationInfo(BarometerData data)
        {
            if (data == null) return;

            StationInfo info;
            lock (_stationInfoLock)
            {
                if (!_stationInfo.TryGetValue(data.DeviceId, out info)) return;
                info = info.Clone();
            }

            // 仅覆盖"已配置"的字段：配置过 SN 才写 SN，配方/延时同理
            if (!string.IsNullOrEmpty(info.SerialNumber))
            {
                data.SerialNumber = info.SerialNumber;
            }
            if (!string.IsNullOrEmpty(info.RecipeName))
            {
                data.RecipeName = info.RecipeName;
            }
            // 显示模式与配方名同步叠加：配了才写，空=没配不过来
            if (!string.IsNullOrEmpty(info.DisplayMode))
            {
                data.DisplayMode = info.DisplayMode;
            }
            if (info.DelayTime.HasValue)
            {
                data.DelayTime = info.DelayTime.Value;
            }
            if (info.BurnInTime.HasValue)
            {
                data.BurnInTime = info.BurnInTime.Value;
            }
        }

        /// <summary>
        /// 写入单台气压表的设备阈值（透传 IBarometerReader.SetThreshold）
        /// 【单位提醒】thresholdValue 是"设备单位"（与压力读数同单位同小数位），
        /// 不是软件报警阈值 AlarmPressureThresholdKPa（kPa）。写前务必确认设备单位。
        /// </summary>
        /// <param name="deviceId">气压表编号（1~TotalBarometers）</param>
        /// <param name="thresholdValue">设备单位阈值（如 -5.0）</param>
        /// <returns>是否写入成功（设备不响应返回 false）</returns>
        public bool SetBarometerThreshold(int deviceId, decimal thresholdValue)
        {
            return _barometerReader.SetThreshold(deviceId, thresholdValue);
        }

        /// <summary>
        /// 更新软件报警压力阈值（）
        /// 公共参数窗口保存负压值（单位 kPa）时同步调用，把界面输入的负压值写入
        /// <see cref="DeviceConfig.AlarmPressureThresholdKPa"/>，让 DeviceManager 的压力
        /// 报警判定（IsAlarm / PressureOutOfRange）与气压表设备阈值保持一致。
        /// 【单位】thresholdKPa 单位是 kPa（与气压表读数同单位，如 -5）。
        /// </summary>
        /// <param name="thresholdKPa">报警压力阈值（kPa，如 -5）</param>
        public void UpdateAlarmPressureThresholdKPa(decimal thresholdKPa)
        {
            _config.AlarmPressureThresholdKPa = thresholdKPa;
        }

        /// <summary>
        /// 批量写入所有气压表的设备阈值（透传 IBarometerReader.SetAllThresholds）
        /// 返回 deviceId → 是否成功，方便上层汇总"哪些台没写进去"。
        /// 【性能提示】72 台连写 + 坏设备会阻塞较久，调用方应在后台线程执行，
        /// 不要直接放在 UI 线程里（否则界面会卡住数十秒）。
        /// 批量写期间【暂停主采集定时器】：
        /// 原来批量写和 1s 采集定时器会争抢同一条 RS485 串口总线，导致写帧大量超时
        /// （现场表现为"保存失败 N 台"）。这里在批量写期间停掉采集，写完再恢复，
        /// 与 Demo 的 BatchSetThreshold（独占总线批量写）行为对齐。
        /// </summary>
        /// <param name="thresholdValue">设备单位阈值（与压力读数同单位同小数位）</param>
        /// <returns>写入结果字典（deviceId → 是否成功）</returns>
        public Dictionary<int, bool> SetAllBarometerThresholds(decimal thresholdValue)
        {
            // 记住采集定时器当前是否在跑，批量写结束后按原状态恢复
            bool timerWasRunning = _collectTimer.Enabled;
            _collectTimer.Stop();

            try
            {
                return _barometerReader.SetAllThresholds(thresholdValue);
            }
            finally
            {
                // 无论成功失败都要恢复采集（try/finally 保证）
                if (timerWasRunning) _collectTimer.Start();
            }
        }

        /// <summary>
        /// 设置输出点状态
        /// </summary>
        public void SetOutput(int outputId, bool state)
        {
            _ioController.WriteOutput(outputId, state);

            // IO 触发后快速跟踪：写输出成功即对目标工位高频补读，
            // 压力变化 ≤0.5 秒内反映到面板（非阀/载台电输出点自动忽略）。
            if (TryGetDeviceIdFromOutput(outputId, out int deviceId))
            {
                StartQuickTracking(new[] { deviceId });
            }
        }

        // =====================================================================
        // 勾选联动（客户 2026-12 需求：勾选工位即自动开真空+电源）
        // =====================================================================

        /// <summary>
        /// 勾选联动的执行结果（逐台回报，供界面做"为什么没反应"的现场反馈）。
        /// <para>为什么必须逐台回报：联动不生效时操作员最容易误判成软件坏了。
        /// 界面要能分别画出"在测被保护"与"下发失败"两类不同的高亮，
        /// 并给出不同的提示文案，所以执行侧必须说清每台到底怎么了。</para>
        /// </summary>
        public class SelectionPowerResult
        {
            /// <summary>已成功下发输出的工位</summary>
            public int[] Applied = new int[0];
            /// <summary>因已在老化计时中而跳过（保护在烧的屏）的工位</summary>
            public int[] SkippedInTest = new int[0];
            /// <summary>因勾选联动开关关闭而跳过的工位</summary>
            public int[] SkippedDisabled = new int[0];
            /// <summary>输出下发失败的工位（硬件状态未变）</summary>
            public int[] Failed = new int[0];
        }

        /// <summary>
        /// 勾选联动：批量把选中/取消选中的工位切到"开真空+上电"或"关真空+下电"。
        /// <para>做什么：操作员在左侧工位网格勾上工位 → 该台自动开真空阀 + 载台上电
        /// （用于上料后的产品测试：通电看产品亮不亮、屏有没有坏点）；
        /// 取消勾选 → 该台自动关真空阀 + 断载台电（客户确认口径：取消就关电关气）。</para>
        /// <para>为什么"已在测的台"要跳过：勾选联动会让载台带电，若台正在老化计时中，
        /// 取消勾选若照常断电，等于把正在烧的屏中途断电——那是事故。
        /// 所以已在测的台输出归老化状态机管，勾选联动一律不碰
        ///（判定见 AgingSequencer.ResolveSelectionPowerAction）。</para>
        /// <para>为什么整个方法要在锁外做 IO：写输出是网络操作（Modbus TCP 往返），
        /// 持状态锁做网络 IO 会把 72 台的状态访问全串行阻塞，故只在锁内取判定所需快照，
        /// 锁外写 IO。</para>
        /// <para>为什么返回逐台结果而不是什么都不返回：跳过与失败都必须让界面看见并说清原因，
        /// 否则操作员只会以为软件坏了（现场最容易报回来的就是这类"点了没反应"）。</para>
        /// </summary>
        /// <param name="deviceIds">被勾选/取消勾选的工位编号数组</param>
        /// <param name="selected">true=刚勾选（开真空+上电）；false=刚取消勾选（关真空+下电）</param>
        /// <returns>逐台执行结果（供界面反馈与高亮）</returns>
        public SelectionPowerResult ApplySelectionPower(int[] deviceIds, bool selected)
        {
            var result = new SelectionPowerResult();
            if (deviceIds == null || deviceIds.Length == 0) return result;

            var outputs = new List<int>();
            var states = new List<bool>();
            var applied = new List<int>();
            var skippedInTest = new List<int>();
            var skippedDisabled = new List<int>();

            foreach (int deviceId in deviceIds)
            {
                if (deviceId < 1 || deviceId > _config.TotalBarometers) continue;

                // 取判定所需快照（锁内）：该台是否已在老化计时中。
                bool alreadyPoweredOn;
                lock (_stateLock)
                {
                    alreadyPoweredOn = _testingStates != null
                        && deviceId - 1 < _testingStates.Length
                        && _testingStates[deviceId - 1];
                }

                bool powerOn;
                AgingSequencer.SelectionPowerDecision decision =
                    AgingSequencer.ResolveSelectionPowerAction(
                        selected, alreadyPoweredOn, _config.SelectAutoVacuumPower, out powerOn);

                if (decision != AgingSequencer.SelectionPowerDecision.Apply)
                {
                    // 跳过的台分两类记：开关关闭（人为配置）与台在烧屏（安全保护），
                    // 界面对两类的提示文案与高亮颜色不同，不能混成一类。
                    if (decision == AgingSequencer.SelectionPowerDecision.SkipInTest)
                        skippedInTest.Add(deviceId);
                    else
                        skippedDisabled.Add(deviceId);
                    continue;
                }

                int valveOutputId = _config.TotalInputs + deviceId;                  // 真空电磁阀
                int carrierOutputId = _config.TotalInputs + _config.TotalBarometers + deviceId; // 载台上电
                outputs.Add(valveOutputId);
                states.Add(powerOn);
                outputs.Add(carrierOutputId);
                states.Add(powerOn);
                applied.Add(deviceId);
            }

            result.SkippedInTest = skippedInTest.ToArray();
            result.SkippedDisabled = skippedDisabled.ToArray();

            if (outputs.Count == 0) return result;

            // 【V2.1.3 关键修复：勾选联动的"下发失败"以前是死代码】
            // ① 失败判不出来：旧写法用 try/catch 捕获 WriteOutputs 的异常，但真实 IO 实现
            //    （ModbusTcpIoController）写失败只"标记断开 + OnError 事件"，**不抛异常**，
            //    所以 catch 永远不触发 → 耦合器掉线时勾选静默无效，界面还显示"已应用"（假成功），
            //    还会把该台记成"已上电"→ 后面点【启动运行】照样进老化计时、到时记 PASS。
            //    改用 WriteOutputsGrouped：它返回**逐点成功标志**，失败能被真正看见。
            // ② 性能：逐点写 = 每点 2 次 Modbus 往返；一行 8 台 = 16 点 = 32 次串行往返，
            //    而且在 UI 线程同步执行（点一下勾选卡住界面几百毫秒，还跟采集线程抢锁）。
            //    按寄存器分组后 = 1~2 个寄存器 = 2~4 次往返。
            // 失败粒度：逐台判定（阀与电都成功才算这台成功），一台失败不连累别人。
            bool[] pointOk = null;
            string writeError = null;
            try
            {
                pointOk = _ioController.WriteOutputsGrouped(outputs.ToArray(), states.ToArray());
            }
            catch (Exception ex)
            {
                // 写失败不能让 UI 崩（勾选是鼠标交互，异常会一路抛到 WinForms 事件循环）。
                writeError = ex.Message;
            }
            if (pointOk == null || pointOk.Length != outputs.Count)
            {
                writeError = writeError ?? "批量下发未返回有效结果";
                pointOk = new bool[outputs.Count];   // 拿不到逐点结果 = 全部失败（不猜成功）
            }

            // 逐台判定失败：阀/电任一没写成功 = 这台没动（保持原状）
            var failed = new List<int>();
            for (int i = 0; i < applied.Count; i++)
            {
                bool valveOk = pointOk[i * 2];
                bool powerOk = pointOk[i * 2 + 1];
                if (valveOk && powerOk) continue;

                int id = applied[i];
                failed.Add(id);
                string detail =
                    $"{(selected ? "勾选开真空+上电" : "取消勾选关真空+下电")}下发失败" +
                    $"（{(valveOk ? "关/开真空阀成功" : "真空阀失败")}、" +
                    $"{(powerOk ? "载台电成功" : "载台电失败")}" +
                    (string.IsNullOrEmpty(writeError) ? "" : $"：{writeError}") +
                    "），本台输出未变";
                System.Diagnostics.Debug.WriteLine($"[勾选联动] 台{id} {detail}");
                try
                {
                    string sn0, recipe0;
                    GetEventIdentity(id, out sn0, out recipe0);
                    TestEventLogger.Write(_currentLotNumber, id, "勾选联动失败", detail,
                        sn: sn0, recipe: recipe0, result: "");
                }
                catch { /* 日志失败不能冲掉界面反馈 */ }
            }
            result.Failed = failed.ToArray();

            // 写成功后：让面板立刻反映上电/真空开（不等下一轮采集）。
            // 【V2.1.3】失败台不动缓存、不置"已上电"标记（它根本没上电，标记错了下次启动会误判）。
            foreach (int id in applied)
            {
                if (failed.Contains(id)) continue;
                UpdateCachedOutputs(id, selected);
                // 记录"已上电"标记：勾选=通了电还没开始老化，点开始作业时**直接开始烧屏倒计时**
                // （计时起点=点开始那一刻；取消勾选=收回，不留标记）。
                lock (_stateLock)
                {
                    if (_prePoweredStates != null && id - 1 < _prePoweredStates.Length)
                    {
                        _prePoweredStates[id - 1] = selected;
                    }
                }
            }
            if (applied.Count > failed.Count)
            {
                BroadcastCacheSnapshot();
            }
            var succeeded = new List<int>();
            foreach (int id in applied)
            {
                if (!failed.Contains(id)) succeeded.Add(id);
            }
            result.Applied = succeeded.ToArray();

            // 【V2.1.3】联动状态落盘：勾选/取消都要记进快照
            // （否则软件重启后这些"通着电却显示空闲"的台没人管——
            //   真空还吸着、电还通着，而界面显示空闲）。
            // 恢复/放弃逻辑与在测台一致（走同一份 TestSession.json 与同一段恢复流程）。
            SaveSessionSnapshot();
            return result;
        }

        /// <summary>
        /// 取消勾选（用户已决策）的执行结果（逐台回报，供界面反馈）。
        /// <para>为什么要逐台回报：取消勾选涉及三种完全不同的后果——
        /// 已按用户选择停止并断电 / 按用户选择保持原样 / 该断没断成功，
        /// 操作员必须一眼看出是哪一种，否则会去反复点同一个按钮（越点越以为坏了）。</para>
        /// </summary>
        public class SelectionCancelResult
        {
            /// <summary>已停止烧屏并关气断电的工位（用户选"全部断电关气"且下发成功）</summary>
            public int[] Stopped = new int[0];
            /// <summary>保持原样的工位（用户选"跳过烧屏台"：继续烧屏、保持勾选、未断电）</summary>
            public int[] Skipped = new int[0];
            /// <summary>断电失败的工位（仍在烧屏，状态未变，需查耦合器）</summary>
            public int[] Failed = new int[0];
            /// <summary>已关气断电的其余工位</summary>
            public int[] PoweredOff = new int[0];
            /// <summary>因勾选联动开关关闭而未动的工位</summary>
            public int[] Disabled = new int[0];
            /// <summary>其余工位里下发失败的</summary>
            public int[] FailedOthers = new int[0];
            /// <summary>其余工位里恰好已进入老化计时、被联动跳过（竞态兜底）的</summary>
            public int[] SkippedInTest = new int[0];
        }

        /// <summary>
        /// 取消勾选时与"正在烧屏"的冲突工位（供界面弹窗决策用）。
        /// <para>做什么：界面在取消勾选前先问一遍"这批被取消的台里有没有正在烧屏的"，
        /// 有就让操作员决策（全部断电关气 / 跳过），没有就直接走常规取消不打扰人。</para>
        /// <para>为什么联动开关关闭时返回空（不弹窗）：开关关闭时勾选联动压根不动硬件，
        /// "要不要断电"这个冲突根本不存在，弹窗只会让操作员白想一遍。</para>
        /// </summary>
        /// <param name="deviceIds">本次被取消勾选的工位号</param>
        /// <returns>冲突台号；无冲突返回空数组</returns>
        public int[] GetSelectionCancelConflicts(int[] deviceIds)
        {
            if (deviceIds == null || deviceIds.Length == 0) return new int[0];
            if (!_config.SelectAutoVacuumPower) return new int[0];
            // 【V2.1.3】只把"**已进入老化计时**"的台算冲突（正在烧屏，断电=烧坏产品）：
            // 以前用"在测"（含刚启动、还在抽真空的台），会对一台根本没烧屏的台
            // 弹"正在烧屏测试"的决策窗，并给它记一条"中止"事件（追溯被污染）。
            // 抽真空阶段的台按"在测中"处理：取消勾选不生效、提示走【停止运行】。
            return AgingSequencer.ResolveSelectionCancelConflict(deviceIds, GetAgingDeviceIds());
        }

        /// <summary>
        /// 已进入**老化计时阶段**的工位（真正在烧屏的台；抽真空阶段的不算）。
        /// </summary>
        /// <returns>工位号数组；无则返回空数组（不返回 null，调用方免判空）</returns>
        public int[] GetAgingDeviceIds()
        {
            lock (_stateLock)
            {
                System.Collections.Generic.List<int> ids =
                    new System.Collections.Generic.List<int>();
                for (int i = 0; i < _testingStates.Length; i++)
                {
                    if (_testingStates[i] && _testPhases != null && i < _testPhases.Length
                        && _testPhases[i] == AgingPhase.Aging)
                    {
                        ids.Add(i + 1);
                    }
                }
                return ids.ToArray();
            }
        }

        /// <summary>
        /// 取消勾选（带用户决策）的执行：冲突台按用户选择处理，其余台照常关气断电。
        /// <para>【直接断电关气】走的是 <see cref="StopTesting"/> 而不是单写 IO：
        /// 只写 IO 会留下软硬分叉——软件状态机还认为这台在烧屏（还在计时、到时还会判完成），
        /// 硬件却已经断电；而 StopTesting 是"先写 IO、成功才清状态机"的顺序
        /// （大扫荡约定），写失败时台仍显示在测、操作员看得见"没停掉"。</para>
        /// <para>【跳过】什么都不做：这台的输出继续由老化状态机管，
        /// 界面负责把勾选框回滚成"仍勾选"，让人看得出这台没被取消。</para>
        /// </summary>
        /// <param name="deviceIds">本次被取消勾选的工位号</param>
        /// <param name="choice">用户对"正在烧屏的台"的选择</param>
        /// <returns>逐台执行结果</returns>
        public SelectionCancelResult ApplySelectionCancel(int[] deviceIds,
            AgingSequencer.SelectionCancelChoice choice)
        {
            var result = new SelectionCancelResult();
            if (deviceIds == null || deviceIds.Length == 0) return result;

            var inTest = new List<int>();
            var others = new List<int>();
            lock (_stateLock)
            {
                foreach (int id in deviceIds)
                {
                    if (id < 1 || id > _config.TotalBarometers) continue;
                    bool testing = _testingStates != null
                        && id - 1 < _testingStates.Length
                        && _testingStates[id - 1];
                    if (testing) inTest.Add(id);
                    else others.Add(id);
                }
            }

            if (inTest.Count > 0)
            {
                if (choice == AgingSequencer.SelectionCancelChoice.StopAll)
                {
                    try
                    {
                        // 真正停止：关阀+断电+退出老化状态机+记"中止"事件（只写 IO 会软硬分叉）
                        StopTesting(inTest.ToArray());
                        result.Stopped = inTest.ToArray();
                    }
                    catch (Exception ex)
                    {
                        // 【大扫荡】先写后清：写失败则状态未清，台仍在测且仍通电，如实回报失败，
                        // 界面据此保持勾选（还能用【停止运行】重试）并标红提示查耦合器。
                        result.Failed = inTest.ToArray();
                        System.Diagnostics.Debug.WriteLine(
                            $"[取消勾选] 台{string.Join(",", inTest.ToArray())} 断电关气失败: {ex.Message}");
                        foreach (int id in inTest)
                        {
                            string sn0, recipe0;
                            GetEventIdentity(id, out sn0, out recipe0);
                            TestEventLogger.Write(_currentLotNumber, id, "取消勾选失败",
                                $"停止烧屏并断电关气下发失败（{ex.Message}），本台输出未变，仍在烧屏",
                                sn: sn0, recipe: recipe0, result: "");
                        }
                    }
                }
                else
                {
                    result.Skipped = inTest.ToArray();
                }
            }

            if (others.Count > 0)
            {
                // 其余台照常"关真空+断电"（走联动同一条路，开关关闭时自然跳过）
                SelectionPowerResult pr = ApplySelectionPower(others.ToArray(), false);
                result.PoweredOff = pr.Applied;
                result.Disabled = pr.SkippedDisabled;
                result.FailedOthers = pr.Failed;
                result.SkippedInTest = pr.SkippedInTest;
            }

            return result;
        }

        /// <summary>
        /// 把缓存里该台的输出状态翻成目标值（勾选联动后立即刷面板用）。
        /// 只改缓存不改硬件（硬件已由调用方写过），也不改 Status——
        /// 勾选联动不是"开始老化"，台的业务状态仍是空闲/测试中，由老化流程管。
        /// </summary>
        private void UpdateCachedOutputs(int deviceId, bool powered)
        {
            lock (_cacheLock)
            {
                BarometerData cached;
                if (!_barometerDataCache.TryGetValue(deviceId, out cached) || cached == null) return;
                if (cached.OutputStatus == null || cached.OutputStatus.Length < 2)
                {
                    cached.OutputStatus = new bool[2];
                }
                cached.OutputStatus[0] = powered; // 真空阀
                cached.OutputStatus[1] = powered; // 载台电源
            }
        }

        /// <summary>
        /// 给每台算好倒计时剩余秒数并写回本轮数据（面板显示用）。
        /// <para>做什么：客户要求面板"延时时间"与"烧屏时间"两个框都改成倒计时显示
        /// （04:00:00 → 03:49:22 这样逐秒递减），本方法在本轮采集里算出剩余秒数，
        /// 填进 BarometerData 的两个倒计时字段。</para>
        /// <para>为什么用"起点+定格总时长-当前时刻"算而不是"总时长-已跑时长"：
        /// 起点与总时长都是启动瞬间定格的，中途改配方/改配置都不影响在跑的这一轮，
        /// 倒计时与"到时自动完成"用的是同一份定格参数，两者永远对得上。</para>
        /// <para>为什么不在这里判"该不该报警"：倒计时纯粹是显示，不参与任何联锁，
        /// 判定口径全部收在 AgingSequencer 的纯函数里（回归可直接断言边界）。</para>
        /// </summary>
        /// <param name="allData">本轮采集到的全部工位数据（就地填倒计时字段）</param>
        private void ApplyCountdowns(BarometerData[] allData)
        {
            if (allData == null) return;
            DateTime now = DateTime.Now;

            foreach (BarometerData data in allData)
            {
                if (data == null) continue;
                int idx = data.DeviceId - 1;
                if (idx < 0 || idx >= _config.TotalBarometers) continue;

                DateTime powerOnTime;
                DateTime valveOpenTime;
                int durationSecs;
                int delaySecs;
                bool testing;
                bool agingStarted;
                lock (_stateLock)
                {
                    if (_testStartTimes == null || idx >= _testStartTimes.Length) continue;
                    testing = _testingStates != null && idx < _testingStates.Length && _testingStates[idx];
                    powerOnTime = _testStartTimes[idx];
                    valveOpenTime = _valveOpenTimes[idx];
                    durationSecs = _sessionDurationSecs != null && idx < _sessionDurationSecs.Length
                        ? _sessionDurationSecs[idx] : 0;
                    delaySecs = _sessionDelaySecs != null && idx < _sessionDelaySecs.Length
                        ? _sessionDelaySecs[idx] : 0;
                    // 【V2.1.3】是否已进入老化计时（延时=0 的台据此显示 00:00:00 而不是配方延时设定值）
                    agingStarted = _testPhases != null && idx < _testPhases.Length
                        && _testPhases[idx] == AgingPhase.Aging;
                }

                if (!testing)
                {
                    // 不在测试：两个框都无倒计时（面板回退显示设定值，见 ApplyData）。
                    data.BurnInRemainingSeconds = -1;
                    data.DelayRemainingSeconds = -1;
                    continue;
                }

                data.BurnInRemainingSeconds = AgingSequencer.ComputeRemainingBurnInSeconds(
                    powerOnTime, durationSecs, now);
                data.DelayRemainingSeconds = AgingSequencer.ComputeRemainingDelaySeconds(
                    valveOpenTime, delaySecs, now, agingStarted);
            }
        }

        // =====================================================================
        // IO 触发后快速跟踪（）
        // 触发 IO 后，目标工位进入快速跟踪集合，由独立高频定时器（250ms）
        // 只补读这几台压力 + IO 状态，并广播 OnQuickTrackDataUpdated 刷新对应面板。
        // 窗口到期（QuickTrackWindowMs）自动清空集合、停止定时器，恢复正常轮询。
        // =====================================================================

        /// <summary>
        /// 启动 IO 触发后的快速跟踪
        /// 把指定工位加入快速跟踪集合并启动高频补读定时器；集合已有该工位则幂等。
        /// 有新工位加入时重置窗口计时，保证最近一次触发也能看满窗口。
        /// </summary>
        /// <param name="deviceIds">要快速跟踪的工位编号数组</param>
        public void StartQuickTracking(int[] deviceIds)
        {
            if (deviceIds == null || deviceIds.Length == 0) return;
            if (_disposed) return;

            lock (_quickTrackLock)
            {
                foreach (int deviceId in deviceIds)
                {
                    if (deviceId < 1 || deviceId > _config.TotalBarometers) continue;
                    _quickTrackSet.Add(deviceId);
                }

                if (_quickTrackSet.Count == 0) return;

                // 刷新窗口起点：有新工位加入就重新计时，保证最近一次触发也能看满窗口
                _quickTrackStart = DateTime.Now;
                if (!_quickTrackTimer.Enabled)
                {
                    _quickTrackTimer.Start();
                }
            }

            System.Diagnostics.Debug.WriteLine($"[快速跟踪] 开始跟踪 {_quickTrackSet.Count} 台");
        }

        /// <summary>
        /// 快速跟踪定时器触发
        /// 对集合内每台：读单台压力 + 补齐 IO 输出状态 → 广播增量事件刷新对应面板。
        /// 窗口到期后清空集合并停止定时器，恢复正常全量轮询。
        /// 【防重入】用 Monitor.TryEnter 防止上一次补读未完成时重复进入（参照 _collectLock 模式）。
        /// </summary>
        private void QuickTrackTimer_Elapsed(object sender, ElapsedEventArgs e)
        {
            if (_disposed) return;

            if (!Monitor.TryEnter(_quickTrackLock))
            {
                return; // 上一次补读未完成，跳过本次
            }

            try
            {
                if (_quickTrackSet.Count == 0)
                {
                    _quickTrackTimer.Stop();
                    return;
                }

                // 窗口到期：结束本次快速跟踪，恢复正常轮询
                if ((DateTime.Now - _quickTrackStart).TotalMilliseconds > QuickTrackWindowMs)
                {
                    _quickTrackSet.Clear();
                    _quickTrackTimer.Stop();
                    System.Diagnostics.Debug.WriteLine("[快速跟踪] 窗口到期，恢复正常轮询");
                    return;
                }

                // 读全量 DO 一次，用于补齐真实模式下读取器不返回的输出状态
                bool[] allOutputs = _ioController.ReadAllOutputs();

                // 全程持有 _quickTrackLock，集合不会被 StartQuickTracking 并发修改，直接遍历安全
                foreach (int deviceId in _quickTrackSet)
                {
                    BarometerData data = _barometerReader.ReadData(deviceId);
                    if (data == null) continue; // 单台读失败跳过，不中断其它台

                    // 补齐 IO 输出状态（真空阀 + 载台上电）；Mock 读取器自带则跳过
                    if (data.OutputStatus == null || data.OutputStatus.Length < 2)
                    {
                        ApplyQuickTrackOutputStatus(data, deviceId, allOutputs);
                    }

                    // 测试中的台状态修正为 Testing（与 CollectData 判定一致）
                    lock (_stateLock)
                    {
                        if (_testingStates[deviceId - 1])
                        {
                            data.Status = DeviceStatus.Testing;
                        }
                    }

                    OnQuickTrackDataUpdated?.Invoke(this, data);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"快速跟踪补读失败: {ex.Message}");
            }
            finally
            {
                Monitor.Exit(_quickTrackLock);
            }
        }

        /// <summary>
        /// 为快速跟踪读到的数据补齐 IO 输出状态（真空阀 + 载台上电 2 位）
        /// 映射逻辑与 CollectData 一致（内部编号：阀 = TotalInputs + deviceId，
        /// 载台电 = TotalInputs + TotalBarometers + deviceId）。
        /// </summary>
        private void ApplyQuickTrackOutputStatus(BarometerData data, int deviceId, bool[] allOutputs)
        {
            if (allOutputs == null || allOutputs.Length < _config.TotalOutputs) return;
            if (data.OutputStatus == null || data.OutputStatus.Length < 2)
            {
                data.OutputStatus = new bool[2];
            }

            int outputStart = _config.TotalInputs + 1;
            int valveOutputId = _config.TotalInputs + deviceId;
            int carrierOutputId = _config.TotalInputs + _config.TotalBarometers + deviceId;

            int valveIndex = valveOutputId - outputStart;
            int carrierIndex = carrierOutputId - outputStart;

            if (valveIndex >= 0 && valveIndex < allOutputs.Length)
            {
                data.OutputStatus[0] = allOutputs[valveIndex];
            }
            if (carrierIndex >= 0 && carrierIndex < allOutputs.Length)
            {
                data.OutputStatus[1] = allOutputs[carrierIndex];
            }
        }

        /// <summary>
        /// 从输出点内部编号反推工位编号
        /// 阀：TotalInputs + deviceId；载台电：TotalInputs + TotalBarometers + deviceId。
        /// 非阀/载台电输出（如预留通道）返回 false。
        /// </summary>
        private bool TryGetDeviceIdFromOutput(int outputId, out int deviceId)
        {
            deviceId = 0;
            if (outputId <= _config.TotalInputs) return false;

            int valveOffset = outputId - _config.TotalInputs;
            if (valveOffset >= 1 && valveOffset <= _config.TotalBarometers)
            {
                deviceId = valveOffset;
                return true;
            }

            int carrierOffset = outputId - _config.TotalInputs - _config.TotalBarometers;
            if (carrierOffset >= 1 && carrierOffset <= _config.TotalBarometers)
            {
                deviceId = carrierOffset;
                return true;
            }

            return false;
        }

        /// <summary>
        /// 读取单个输出点状态（用于手动控制对话框实时回读）
        /// 透传 IIoController.ReadOutput
        /// </summary>
        public bool GetOutput(int outputId)
        {
            return _ioController.ReadOutput(outputId);
        }

        /// <summary>
        /// 获取输入点状态
        /// </summary>
        public bool GetInput(int inputId)
        {
            return _ioController.ReadInput(inputId);
        }

        /// <summary>
        /// 获取所有输入点状态
        /// </summary>
        public bool[] GetAllInputs()
        {
            return _ioController.ReadAllInputs();
        }

        /// <summary>
        /// 获取所有输出点状态
        /// </summary>
        public bool[] GetAllOutputs()
        {
            return _ioController.ReadAllOutputs();
        }

        /// <summary>
        /// 读取连续多个保持寄存器 —— 复用主程序**同一条** IO 耦合器连接（线程安全）
        /// 【用途】通讯测试窗体（CommunicationTestForm）的原始寄存器读写（0x2000~0x2009）走这里，
        /// 与采集线程共用 <see cref="ModbusTcpIoController"/> 及它内部的锁，不再自建第二条 TCP 连接。
        /// Mock 模式（<see cref="MockIoController"/>）不支持原始寄存器访问，返回 null。
        /// </summary>
        /// <param name="startAddress">起始寄存器地址</param>
        /// <param name="count">寄存器数量</param>
        /// <returns>寄存器值数组；未连接/Mock 模式/异常返回 null</returns>
        public ushort[] ReadHoldingRegisters(ushort startAddress, ushort count)
        {
            var real = _ioController as ModbusTcpIoController;
            return real?.ReadHoldingRegisters(startAddress, count);
        }

        /// <summary>
        /// 写单个保持寄存器 —— 复用主程序**同一条** IO 耦合器连接（线程安全）
        /// 【用途】同 <see cref="ReadHoldingRegisters"/>，供通讯测试窗体写入 DO 原始寄存器。
        /// Mock 模式（<see cref="MockIoController"/>）不支持原始寄存器访问，返回 false。
        /// </summary>
        /// <param name="address">寄存器地址</param>
        /// <param name="value">要写入的值</param>
        /// <returns>true=写成功；false=未连接/Mock 模式/异常</returns>
        public bool WriteSingleRegister(ushort address, ushort value)
        {
            var real = _ioController as ModbusTcpIoController;
            return real != null && real.WriteSingleRegister(address, value);
        }

        // =====================================================================
        // 送风机相关（）
        // =====================================================================

        /// <summary>
        /// 获取送风机最新数据（返回副本）
        /// </summary>
        public FanData GetFanData()
        {
            lock (_cacheLock)
            {
                return _fanDataCache?.Clone();
            }
        }

        /// <summary>
        /// 手动定值启动送风机
        /// 幂等：多次调用只下发一次命令（用 _fanRunning 做状态记忆）
        /// 未连接时先按需重连一次，连不上返回 false（上层弹窗提示"送风机未连接"）。
        /// </summary>
        public bool StartFan()
        {
            if (_fanController == null) return false;
            if (!_fanController.IsConnected && !_fanController.ReconnectNow())
            {
                return false;   // 按需重连失败：送风机不可用
            }
            _fanRunning = true;
            return _fanController.StartFixedValue();
        }

        /// <summary>
        /// 手动定值停止送风机
        /// 【注意】如果有任何一台正在测试，下一次采集循环会自动重新启动送风机
        /// （送风机是环境设备，测试期间必须保持运行）。
        /// 未连接时先按需重连一次，连不上返回 false（上层弹窗提示）。
        /// </summary>
        public bool StopFan()
        {
            if (_fanController == null) return false;
            if (!_fanController.IsConnected && !_fanController.ReconnectNow())
            {
                return false;
            }
            _fanRunning = false;
            return _fanController.Stop();
        }

        /// <summary>
        /// 送风机当前是否已连接（）
        /// 供 UI 判断是否需要在启动测试前提示"送风机未连接"。
        /// </summary>
        public bool IsFanConnected => _fanController != null && _fanController.IsConnected;

        /// <summary>
        /// 读取送风机温度/湿度斜率（客户标定用；寄存器 0x0020 / 0x0021）
        /// </summary>
        /// <param name="scaleDivisor">定点换算除数（现场可配，见 DeviceConfig.FanTempScale / FanHumidityScale）</param>
        /// <returns>斜率数据；未启用/未连接/读取失败返回 null</returns>
        public FanSlopeData GetFanSlope(float scaleDivisor)
        {
            if (_fanController == null) return null;
            return _fanController.ReadSlope(scaleDivisor);
        }

        /// <summary>
        /// 写入送风机温度/湿度斜率（客户标定用；寄存器 0x0020 / 0x0021）
        /// 【注意】会改变设备实际行为（升降温速率），仅在客户确认后调用。
        /// </summary>
        /// <param name="temperatureRaw">温度斜率原始值</param>
        /// <param name="humidityRaw">湿度斜率原始值</param>
        /// <returns>是否写成功</returns>
        public bool SetFanSlope(ushort temperatureRaw, ushort humidityRaw)
        {
            if (_fanController == null) return false;
            return _fanController.WriteSlope(temperatureRaw, humidityRaw);
        }

        /// <summary>
        /// 电表是否已连接（Q2 骨架：供面板/诊断显示"电流有没有数"；
        /// false = 未启用或未连上，电流恒 NaN）。
        /// </summary>
        public bool IsPowerMeterConnected => _powerMeter != null && _powerMeter.IsConnected;

        /// <summary>
        /// 送风机按需重连（）
        /// 用户操作需要送风机时调用：已连接直接返回 true，未连接立即重连一次。
        /// </summary>
        /// <returns>重连后是否已连接</returns>
        public bool ReconnectFan()
        {
            if (_fanController == null) return false;
            if (_fanController.IsConnected) return true;
            return _fanController.ReconnectNow();
        }

        /// <summary>
        /// 送风机独立轮询定时器触发
        /// </summary>
        private void FanTimer_Elapsed(object sender, ElapsedEventArgs e)
        {
            // 已释放则不再轮询
            if (_disposed) return;
            if (_fanController == null) return;

            // 防重入：上一次轮询还没结束则跳过本次
            if (!Monitor.TryEnter(_fanPollLock))
            {
                return;
            }

            try
            {
                PollFanData();
            }
            finally
            {
                Monitor.Exit(_fanPollLock);
            }
        }

        /// <summary>
        /// 强制重新轮询一次送风机状态（后台线程，不阻塞调用方）。
        /// 【为什么需要】定点斜率（FanTempScale / FanHumidityScale）校准后，主界面显示应该立刻按新比例刷新，
        /// 不能等下一个 2 秒采集周期 —— 操作员点完【确定】就该看到正确的温度。
        /// 【为什么放后台】Modbus TCP 读最多阻塞几秒（超时配置），卡 UI 会被当成"程序卡死"。
        /// 定时器正在轮询时跳过即可：那个周期本来就会用新斜率。
        /// </summary>
        public void RefreshFanData()
        {
            if (_disposed) return;
            if (_fanController == null) return;

            Task.Run(() =>
            {
                try
                {
                    if (!Monitor.TryEnter(_fanPollLock)) return;   // 定时器正在轮询，下个周期自然刷新
                    try
                    {
                        PollFanData();
                    }
                    finally
                    {
                        Monitor.Exit(_fanPollLock);
                    }
                }
                catch (Exception ex)
                {
                    Diagnostic("送风机状态刷新失败：" + ex.Message);
                }
            });
        }

        /// <summary>
        /// 轮询送风机状态并广播事件
        /// </summary>
        private void PollFanData()
        {
            FanData data = _fanController.ReadStatus();

            // 连接状态边沿检测：只在"连上 / 断开"各提示一次，
            // 明确提醒操作员"哪个设备断了"；连续失败过程不刷日志。
            //（读失败时 FanControllerClient 已把 IsConnected 置 false，data 为 null）
            bool fanConnected = _fanController.IsConnected;
            if (fanConnected != _lastFanConnected)
            {
                _lastFanConnected = fanConnected;
                if (fanConnected)
                {
                    Diagnostic($"冷却送风机已重连：{(_fanController.ActiveIp ?? _config.FanIpAddress)}:{_config.FanPort}");
                }
                else
                {
                    Diagnostic("冷却送风机已断开（通讯异常），正在后台自动重连...");
                }
            }

            // 缓存最新数据（读失败时 data 为 null，UI 据此显示"离线"）
            lock (_cacheLock)
            {
                _fanDataCache = data;
            }

            // 广播事件（后台线程触发，UI 层自行 BeginInvoke）
            OnFanDataUpdated?.Invoke(this, data);
        }

        /// <summary>
        /// 送风机生命周期联动（首台启动 / 末台停止）
        /// 【为什么必须这样设计】
        /// 送风机是 72 台共用的"环境设备"。如果按"选中组"启停送风机，
        /// 会出现"第一组启动（风机开）→ 第二组启动（风机已开）→ 第一组停止（风机被停）"
        /// 的交叉场景，导致仍在老化的设备失去温控。
        /// 正确策略（设计评审结论）：
        /// - 有任何一台在测试 → 送风机必须运行（保持温控）
        /// - 没有任何一台在测试 → 送风机可以停止
        /// 用 _fanRunning 做状态记忆，只在 0→1 / 1→0 边界各下发一次命令。
        /// </summary>
        private void UpdateFanLifecycle()
        {
            if (_fanController == null) return;

            // 判断是否有任何一台正在测试，或处于报警（未复位）
            bool anyTesting;
            bool anyAlarm;
            lock (_stateLock)
            {
                anyTesting = Array.IndexOf(_testingStates, true) >= 0;
                anyAlarm = Array.IndexOf(_lastAlarmStates, true) >= 0;
            }

            // 【报警也保持送风】报警台会退出测试（关阀/断电），若它是最后一台，
            // "无在测就停风机"会连炉子的冷却一起关掉——炉子还在发热，停风机会把
            // 故障扩大成过温事故。报警台未复位前保持送风，人工复位/急停后才按原逻辑停。
            // 判定收在 AgingSequencer.ShouldKeepFanRunning（回归可直接断言）。
            bool keepRunning = AgingSequencer.ShouldKeepFanRunning(anyTesting, anyAlarm);

            if (keepRunning && !_fanRunning)
            {
                // 【大扫荡】失败重试节流：以前 _fanRunning 先置 true，失败也保持，
                // "后台恢复后自动重新启动"的注释成空话（永不再试），整批无温控跑完。
                // 现在失败置回 false + 30s 节流（独立定时器 EnsureConnected 负责重连，
                // 这里负责"连上后补启动"）。
                // 失败重试节流：负跨度钳零，时钟拨慢时不饿死风机启动（与重连节流同口径）。
                double sinceFailSecs = (DateTime.Now - _lastFanStartFailTime).TotalSeconds;
                if (sinceFailSecs < 0) sinceFailSecs = 0;
                if (sinceFailSecs < 30) return;
                _fanRunning = true;
                if (!_fanController.StartFixedValue())
                {
                    _fanRunning = false;
                    _lastFanStartFailTime = DateTime.Now;
                    // 送风机未连上：明确告知操作员（安全提示：
                    // 测试期间没有环境温控，后台会静默重连，恢复后送风机自动重新启动）
                    Diagnostic("送风机未连接，无法启动环境温控，正在后台自动重连（测试期间温度不受控！）");
                }
            }
            else if (!keepRunning && _fanRunning)
            {
                // 最后一台退出测试且没有未复位报警：停止送风机（完成/停止/报警/急停外，退出即走这里）。
                // 报警台未复位时 keepRunning 仍为 true，会一直保持送风（见上）。
                // 停失败不丢：以前 _fanRunning 先置 false，停命令丢了就再也不补
                // （风机一直转，费电）。现在失败保持 _fanRunning=true，下轮继续补停；
                // 事件只记一次（_fanStopNoted 边沿），停成功后清标记。
                bool stopped = false;
                try
                {
                    stopped = _fanController.Stop();
                }
                catch
                {
                    stopped = false;
                }
                if (stopped)
                {
                    _fanRunning = false;
                    _fanStopNoted = false;
                }
                else if (!_fanStopNoted)
                {
                    _fanStopNoted = true;
                    TestEventLogger.Write(_currentLotNumber, 0, "送风机停止失败",
                        "末台退出后停送风机下发失败，后台每轮继续补停（风机暂时还转着，不省电但安全）",
                        sn: "", recipe: "", result: "");
                    Diagnostic("送风机停止失败，正在后台自动补停（风机暂时还转着）");
                }
            }
        }

        // =====================================================================
        // 老化测试业务流程（）
        // =====================================================================

        /// <summary>
        /// 启动老化测试（批量）
        /// 【与旧版的区别】旧版"开阀 + 载台上电"同时下发——真空还没建立产品就带电了，
        /// 与配置注释里"避免产品在未吸附固定的情况下通电老化"的安全意图矛盾。
        /// 新版启动时【只开真空阀】（延时=0 的台例外：阀+电同时开，直接计时），
        /// 载台上电由采集循环在
        /// 「真空压力到位 且 延时时间到」时补发（见 ProcessTestingProgress）；
        /// 真空建立失败（宽限窗口内压力始终不到位）则报警切断，全程不带电。
        /// 【参数定格】启动瞬间从工位配方抄写本次任务的时长/延时/报警阈值，
        /// 中途改配方不影响已在跑的测试（同批产品工艺一致性）。
        /// </summary>
        public void StartTesting(int[] deviceIds)
        {
            if (deviceIds == null || deviceIds.Length == 0) return;

            // 【大扫荡】破空阀关一次（全局单阀；以前每台一次，72 台=72 遍 TCP）。
            TurnOffVentValve();
            // 【大扫荡】IO 预检：耦合器离线先明示（以前直接进循环，第一台写抛即整批中断）。
            if (!EnsureIoConnected())
            {
                Diagnostic("IO耦合器未连接，启动命令可能下发失败（后台自动重连中），逐台尝试下发");
            }
            foreach (int deviceId in deviceIds)
            {
                try
                {
                    StartSingleTestCore(deviceId, null);
                }
                catch (Exception ex)
                {
                    // 【大扫荡】单台失败隔离：以前一台抛异常整批烂尾（已启动的进了、
                    // 未启动的没进、风机联动被跳过）。现在记事件继续下一台。
                    System.Diagnostics.Debug.WriteLine($"[启动] 台{deviceId}启动失败: {ex.Message}");
                    try
                    {
                        string fSn, fRecipe;
                        GetEventIdentity(deviceId, out fSn, out fRecipe);
                        TestEventLogger.Write(_currentLotNumber, deviceId, "启动失败",
                            $"启动下发异常（{ex.Message}），本台未进入测试",
                            sn: fSn, recipe: fRecipe, result: "");
                    }
                    catch { /* 记日志失败不阻断后续台 */ }
                }
            }

            // 批量写输出后对目标工位快速跟踪，实时反映真空建立过程
            StartQuickTracking(deviceIds);

            // 【V2.1.3】快照更新（整批写一次，不逐台写）：
            // 被启动的"勾选联动已上电"台，它的记录要从快照的 PrePowered 挪到在测清单
            // （否则重启后它会被当成"联动台"又恢复一遍，和在测恢复双重）。
            SaveSessionSnapshot();

            // 送风机生命周期联动（首台启动时启动送风机）
            UpdateFanLifecycle();
        }

        /// <summary>
        /// 单台启动测试的核心动作（StartTesting 循环体 / 断电恢复共用）
        /// 【动作】开真空阀（载台保持断电）→ 进入 Vacuuming 阶段 → 定格任务参数 → 快照落盘。
        /// 【overrideDurationSecs】断电恢复时传快照里定格的时长（此时工位配方可能已被改动，
        /// 以快照为准保证"重测参数 = 中断前参数"）；正常启动传 null（现场定格）。
        /// </summary>
        /// <param name="deviceId">工位编号</param>
        /// <param name="overrideParams">恢复用的定格参数；null = 正常启动按当前配置定格</param>
        private void StartSingleTestCore(int deviceId, TestSessionStation overrideParams)
        {
            if (deviceId < 1 || deviceId > _config.TotalBarometers) return;

            // 【V2.1.3】已在测的台禁止重复启动：
            // 以前重复点【启动运行】会把相位与计时起点重置（烧屏倒计时从头重算），
            // 而屏幕全程没断 → 软件记录的烧屏时长与物理点亮时长脱节，
            // 预上电台还会因此丢掉"计时起点=点开始"这个新语义。
            // 正确流程：先【停止运行】再启动（要改参数重来也是这个流程）。
            lock (_stateLock)
            {
                if (_testingStates != null && deviceId - 1 < _testingStates.Length
                    && _testingStates[deviceId - 1])
                {
                    throw new InvalidOperationException(
                        $"工位 {deviceId} 已在测试中，不能重复启动（请先【停止运行】再启动）");
                }
            }

            // ---- 1) 读取工位配方并定格本次任务参数 ----
            string sn = "", recipeName = "", displayMode = "";
            TimeSpan delayTime = TimeSpan.Zero, burnInTime = TimeSpan.Zero;
            decimal? recipePressure = null;
            lock (_stationInfoLock)
            {
                if (_stationInfo.TryGetValue(deviceId, out StationInfo info) && info != null)
                {
                    sn = info.SerialNumber ?? "";
                    recipeName = info.RecipeName ?? "";
                    displayMode = info.DisplayMode ?? "";
                    if (info.DelayTime.HasValue) delayTime = info.DelayTime.Value;
                    if (info.BurnInTime.HasValue) burnInTime = info.BurnInTime.Value;
                    recipePressure = info.RecipeNegativePressure;
                }
            }

            // 老化时长：配方的烧屏时间(BurnInTime) > 0 用配方值，否则回退全局 MaxTestDurationSeconds。
            // 秒级口径与延时侧一致用 Ceiling：(int)截断会把 0.5 秒截成 0 = 不限时长永不完成，
            // 与延时侧"不足 1 秒按 1 秒等"矛盾；Ceiling(30) = 30，整数秒现场不受影响。
            int durationSecs = (int)Math.Ceiling(burnInTime.TotalSeconds);
            if (durationSecs <= 0)
            {
                durationSecs = _config.MaxTestDurationSeconds;
            }
            // 报警/到位阈值：配方负压值优先（null=没下发，如手输配方名未命中），
            // 否则回退全局 AlarmPressureThresholdKPa。
            // 不做"0=回全局"魔法：项目未上线、无老配方包袱，三个录入窗现在必填实数
            // （新建默认=全局值），存什么用什么，所见即所得。
            decimal thresholdKPa = recipePressure ?? _config.AlarmPressureThresholdKPa;

            // 断电恢复：以快照参数为准（中断前的工艺不能被中途改动污染）
            if (overrideParams != null)
            {
                durationSecs = overrideParams.DurationSeconds;
                thresholdKPa = overrideParams.AlarmThresholdKPa;
                sn = overrideParams.SerialNumber ?? sn;
                recipeName = overrideParams.RecipeName ?? recipeName;
                delayTime = TimeSpan.FromSeconds(overrideParams.DelaySeconds);
            }

            // ---- 2) 开阀（延时>0 只开阀！上电由采集循环在真空到位+延时时间到后补发；
            // 延时=0 在下面第 3) 步直接进 Aging 并阀电同开） ----
            // 【大扫荡】写失败直接抛给调用方（批量循环单台隔离；恢复路径同理）：
            // 以前写丢了（耦合器离线静默丢失）状态机照进，真空超时后报假性"真空建立失败"。
            // 调用方必须 try/catch（见 StartTesting），失败的台不进测试态。
            // 【V2.1.3】失败判定改用返回值：真实 IO 实现写失败**不抛异常**
            // （只标记断开 + OnError 事件）→ 以前这个失败分支在生产里永不触发，
            // 阀没开台却照进流程 → 报出假的"真空建立失败"（现场会白排查真空）。
            bool valveStarted = false;
            string valveErr = null;
            try
            {
                valveStarted = _ioController.WriteOutput(_config.TotalInputs + deviceId, true);
                if (!valveStarted) valveErr = "耦合器未连接或读写异常";
            }
            catch (Exception ex)
            {
                valveErr = ex.Message;
            }
            if (!valveStarted)
            {
                throw new InvalidOperationException(
                    $"工位 {deviceId} 开真空阀下发失败（{valveErr}），该台未启动");
            }
            // 开阀成功 = 本台重新启动，视为已确认旧报警：解除该台的蜂鸣提醒
            //（人工复位之外的恢复路径；复位按钮/停止/急停另有各自的解除事件）
            RaiseAlarmCleared(new[] { deviceId });
            // 新任务开始：失压标记清零（破空阀关闭已提至批量入口调一次，见 StartTesting）

            // ---- 2.5) 预上电台（勾选联动已通电的台）：点开始即开始烧屏倒计时 ----
            // 客户口径（2026-12）："点【开始作业】时工位真空不关闭、电源关闭后重新开启，
            // 并开始烧屏倒计时"——这里的"重新开电"是为了让**软件有一个明确的计时起点**，
            // 不是要求物理上真的断电再上电（真断电只会让工件闪一下、计数器跳变）。
            // 所以本实现：真空阀保持开启、电保持通电（不折腾硬件），
            // 点【开始运行】那一刻直接进老化计时并起算烧屏倒计时。
            // 【为什么不再做"断电→等间隔→重新上电"】那是把实现细节当成需求，
            // 还凭空派生出一个"重上电间隔"配置项和一套预备态机制（已删除）。
            // 【为什么真空阀不关】客户明确"工位真空不关闭"：上面写阀=true 就是保持开，
            // 本流程全程不碰阀（阀只在完成/停止/急停/报警时关）。
            bool prePowered = false;
            lock (_stateLock)
            {
                prePowered = overrideParams == null
                    && _prePoweredStates != null
                    && deviceId - 1 < _prePoweredStates.Length
                    && _prePoweredStates[deviceId - 1];
                // 消费掉标记（本次启动已按预上电台口径处理过，不能留到下次启动）
                if (_prePoweredStates != null && deviceId - 1 < _prePoweredStates.Length)
                {
                    _prePoweredStates[deviceId - 1] = false;
                }
            }
            int recipeDelaySecs = (int)Math.Ceiling(delayTime.TotalSeconds);

            // ---- 3) 状态进入 Vacuuming，定格参数 ----
            // SkipVacuum=true（机械夹具、无真空管路）→ 直接进 Aging 并立即上电，
            // 不等真空到位+延时。开之前必须确认产品已机械固定（配错=真空保护全丢，
            // 压力报警同步豁免，见 ClassifyAlarm）。
            // 延时=0 → 同样直接进 Aging 并阀电同开（与客户确认的新口径，
            // 不兼容老"延时0=到位即上电"）：延时段的本意就是"电源断电、只让真空吸附"的等待，
            // 不要这段等待 = 启动瞬间阀+电同时开、直接进老化计时，全程保持常开。
            // 与 SkipVacuum 的区别：真空保护不豁免——确认宽限照常保留（刚开阀压力还在常压，
            // 无宽限则首轮采集即报越限断电，"同开保持常开"落空），宽限内到位后由
            // ProcessTestingProgress 的 Aging 分支关闭宽限，后续失压按老化正常报警断电。
            bool skipVacuum = _config.SkipVacuum;
            // 秒级口径统一 Ceiling：定格 _sessionDelaySecs 同样 Ceiling 存秒，
            // Round(0.5s)=0 会把 0.5s 误判成延时0（银行家舍入），Ceiling 不足1秒按1秒等，
            // 现场整数秒不受影响（Ceiling(30)=30），启动与执行两侧口径永远一致。
            // 【预上电台】勾选联动已通电的台：点开始**直接开始烧屏倒计时**（计时起点=点开始那一刻），
            // 不等配方延时、不等真空到位——客户要的是"点开始就有明确的计时起点"。
            // （未勾选的台照旧：延时>0 先开阀等真空+延时，到点再上电起算。）
            bool zeroDelay = !skipVacuum && recipeDelaySecs <= 0;
            // 启动即上电（阀电同开直接计时）：普通台 延时=0 走这条；
            // 预上电台一律走这条（电本来就通着，写 true 是幂等的，保证"上电"这个动作确实发生过、事件链完整）。
            bool powerOnAtStart = skipVacuum || prePowered || zeroDelay;
            lock (_stateLock)
            {
                DateTime now = DateTime.Now;
                _testingStates[deviceId - 1] = true;                 // 进入测试中
                _testPhases[deviceId - 1] = powerOnAtStart
                    ? AgingPhase.Aging : AgingPhase.Vacuuming;       // 启动即上电：直接老化计时
                _valveOpenTimes[deviceId - 1] = now;                 // 延时/确认超时的计时起点
                _vacuumConfirmTimes[deviceId - 1] = skipVacuum
                    ? DateTime.MinValue : now;                       // 跳过=无确认宽限；延时0=保留宽限
                _testStartTimes[deviceId - 1] = powerOnAtStart
                    ? now : DateTime.MinValue;                       // 启动即上电=计时起点即此刻
                _sessionDurationSecs[deviceId - 1] = durationSecs;
                // Ceiling 存秒（见上 zeroDelay 口径注释）：不足1秒按1秒等，
                // 与启动侧判定同口径，0.5s 不会误判成延时0直接双开。
                // 【预上电台】没有延时等待（点开始直接计时），存 0：
                // 面板延时框显示 00:00:00，与"实际没等"严格一致（不显示一个不存在的等待）。
                _sessionDelaySecs[deviceId - 1] = prePowered ? 0 : recipeDelaySecs;
                _sessionThresholdKPa[deviceId - 1] = thresholdKPa;
                // SN/配方启动定格：sn/recipeName 已含断电恢复覆盖（overrideParams），
                // 存谁=这轮任务归属谁；中途重绑只改 StationInfo 不动这里（现值/定格分叉点）。
                _sessionSn[deviceId - 1] = sn ?? "";
                _sessionRecipe[deviceId - 1] = recipeName ?? "";
                // 【大扫荡】SkipVacuum 启动定格（进行中的任务不受运行中翻开关/切项目影响）。
                _sessionSkipVacuum[deviceId - 1] = skipVacuum;
                _lastAlarmStates[deviceId - 1] = false;              // 清报警边沿，允许重新报警
                _lossNoted[deviceId - 1] = false;                    // 清失压保持标记
                _readFailCounts[deviceId - 1] = 0;                   // 清通讯失败计数
            }
            _rules.ResetStation(deviceId);   // 清规则持续计时（旧任务不带到新任务）

            if (powerOnAtStart)
            {
                // 启动即上电：阀照开（管路阀动作保持一致），载台立即上电。
                // 【预上电台】勾选联动已经通着电，点开始直接开始烧屏倒计时（客户口径：
                // "点开始即开始烧屏倒计时"，不物理断电重启）；这里再写一次 true 是幂等的
                // （保证"上电"这个动作确实发生过、事件链完整）。
                // 【大扫荡】写失败清状态再抛（调用方隔离记事件；不清理会"阀没开但已进 Aging 计时"）。
                // 延时0回滚到 Vacuuming 后，下轮 ShouldPowerOn 短路 true（delay≤0 不等真空），
                // 立即重试上电，语义与启动双开一致。
                // 【V2.1.3 关键修复】写失败必须能被发现：
                // 真实 IO 实现在未连接/读写异常时**不抛异常**（只标记断开 + OnError 事件），
                // 以前这段只有 catch 兜底 → 生产里永远进不了 catch →
                // 该台"从未通电"却照样定格了烧屏时长、面板倒计时照走，到时记 PASS 放行下料。
                // 现在改用返回值判定：写不成功就回滚状态机并抛出去（调用方按台隔离，记"启动失败"）。
                bool powerWritten = false;
                try
                {
                    powerWritten = _ioController.WriteOutput(
                        _config.TotalInputs + _config.TotalBarometers + deviceId, true);
                }
                catch
                {
                    powerWritten = false;
                }
                if (!powerWritten)
                {
                    // 回滚必须全：只清 testing/phase 会残留定格参数，快照口径仍能读到旧任务。
                    lock (_stateLock)
                    {
                        _testingStates[deviceId - 1] = false;
                        _testPhases[deviceId - 1] = AgingPhase.None;
                        _testStartTimes[deviceId - 1] = DateTime.MinValue;
                        _valveOpenTimes[deviceId - 1] = DateTime.MinValue;
                        _vacuumConfirmTimes[deviceId - 1] = DateTime.MinValue;
                        _sessionDurationSecs[deviceId - 1] = 0;
                        _sessionDelaySecs[deviceId - 1] = 0;
                        _sessionThresholdKPa[deviceId - 1] = _config.AlarmPressureThresholdKPa;
                        _sessionSn[deviceId - 1] = "";
                        _sessionRecipe[deviceId - 1] = "";
                        _sessionSkipVacuum[deviceId - 1] = false;
                        _lastAlarmStates[deviceId - 1] = false;
                        _lossNoted[deviceId - 1] = false;
                        _readFailCounts[deviceId - 1] = 0;
                        // 【V2.1.3】恢复"已上电"标记：预上电台的标记在本次启动已被消费成 false，
                        // 但物理上电还通着（写失败≠断电）→ 不恢复的话，下次启动会把它当普通台
                        // 走"开阀→等真空+延时→再上电"，等于带着电干等延时（违背工艺意图）。
                        _prePoweredStates[deviceId - 1] = prePowered;
                    }
                    throw new System.IO.IOException(
                        $"工位 {deviceId} 载台上电下发失败（耦合器未连接或读写异常）：该台未真正通电，不进入老化计时");
                }
                if (skipVacuum)
                {
                    TestEventLogger.Write(_currentLotNumber, deviceId, "跳过抽真空",
                        "策略 SkipVacuum=true：未验证吸附即上电！已确认产品机械固定，压力报警同步豁免",
                        sn: sn, recipe: recipeName, result: "");
                }
                else if (prePowered)
                {
                    // 预上电台（勾选联动已通电）：点开始直接开始烧屏倒计时，真空阀保持开启。
                    // 【不再物理断电】客户那句"电源关闭后重新开启"要的是"软件有明确的计时起点"，
                    // 不是要真的断电重启（真断电只会让工件闪一下、计数器跳变，还白等一个间隔）。
                    // 电本来就通着（上面写的 true 是幂等的），这里补一条事件让现场看得见起点。
                    TestEventLogger.Write(_currentLotNumber, deviceId, "启动上电",
                        "勾选联动已通电：点开始即开始烧屏倒计时（计时起点=此刻；真空阀全程保持开启，" +
                        "电保持通电不重启）",
                        sn: sn, recipe: recipeName, result: "");
                }
                else
                {
                    TestEventLogger.Write(_currentLotNumber, deviceId, "启动上电",
                        "延时=0：真空阀与载台电源同时开启，直接进老化计时并保持常开" +
                        "（真空宽限内建立，超时/失压照常报警断电）",
                        sn: sn, recipe: recipeName, result: "");
                }
            }

            TestEventLogger.Write(_currentLotNumber, deviceId, "启动",
                (prePowered
                    ? "启动老化测试（勾选联动已通电：点开始即开始烧屏倒计时，计时起点=此刻；真空阀全程保持开启，电不重启）"
                    : (powerOnAtStart
                        ? (skipVacuum
                            ? "启动老化测试（跳过抽真空，直接上电计时）"
                            : "启动老化测试（延时=0，阀电同开直接计时并保持常开）")
                        : "启动老化测试（开真空，待真空建立+延时时间到后自动上电）")) +
                (string.IsNullOrEmpty(displayMode) ? "" : $" 显示模式:{displayMode}"),
                sn: sn, recipe: recipeName, result: "");

            // MES 上报：启动事件（触发器 Start；字段按 MesFieldMap 改名；
            // 开关关闭/触发器未命中时 Report 内部直接返回，零开销）
            try
            {
                var startFields = MesCommonFields(deviceId);
                startFields["event"] = "Start";
                startFields["sn"] = sn;
                startFields["recipe"] = recipeName;
                startFields["displayMode"] = displayMode;
                startFields["duration"] = durationSecs.ToString();
                startFields["detail"] = "启动老化测试（开真空）";
                _mes.Report("Start", startFields);
            }
            catch { /* 上报永不阻断启动 */ }

            // ---- 4) 任务快照落盘（断电/崩溃后可恢复重测）----
            SaveSessionSnapshot();
        }

        /// <summary>
        /// 停止老化测试（批量，手动停止 = 中止）
        /// 【动作】对选中的每台：关真空阀 + 断载台电 + 退出"测试中"状态 + 记录日志。
        /// 【结果语义 V1.59】手动中途停止记"中止"（不判 PASS 也不判 FAIL），
        /// 工位回空闲；与"到时自动完成(·待取料)"区分开。
        /// 【送风机】不在这里直接停送风机！最后一台停止时由 UpdateFanLifecycle 统一停止
        /// （避免停掉还在老化的其它台的环境温控）。
        /// </summary>
        public void StopTesting(int[] deviceIds)
        {
            if (deviceIds == null || deviceIds.Length == 0) return;

            var validIds = new List<int>();

            foreach (int deviceId in deviceIds)
            {
                if (deviceId < 1 || deviceId > _config.TotalBarometers) continue;
                validIds.Add(deviceId);
            }

            // 【大扫荡】先写后清：以前先清状态后写 IO，写失败即"软件以为停了、
            // 硬件阀/电还开着"的软硬分叉。
            // 【V2.1.3 关键修复】"先写后清"必须真能看出写失败：
            // 旧写法靠 WriteOutputs 抛异常判断，但真实 IO 实现写失败**不抛异常**
            // （只标记断开 + OnError 事件）→ 写失败也照样清状态 → 软硬分叉照旧。
            // 现在走统一出口 WriteOffValveAndPower（分组批量写 + 失败点单点重试）：
            // 仍失败的台**不清状态**（台仍在测、面板照旧显示），只记失败事件，
            // 并在收尾后抛给调用方弹框——操作员看得见"没停掉"。
            bool[] writeOk = WriteOffValveAndPower(validIds.ToArray(), "停止");
            var failedIds = new List<int>();
            for (int i = 0; i < validIds.Count; i++)
            {
                if (writeOk == null || writeOk.Length <= i || !writeOk[i]) failedIds.Add(validIds[i]);
            }

            foreach (int deviceId in validIds)
            {
                if (failedIds.Contains(deviceId))
                {
                    // 写失败：状态一律不动（台仍在测）——"没停掉"看得见比被蒙住强
                    string fSn, fRecipe;
                    GetEventIdentity(deviceId, out fSn, out fRecipe);
                    try
                    {
                        TestEventLogger.Write(_currentLotNumber, deviceId, "停止下发失败",
                            "手动停止下发失败（耦合器读写异常），本台仍在测、输出状态未变，请检查耦合器后重试",
                            sn: fSn, recipe: fRecipe, result: "");
                    }
                    catch { }
                    continue;
                }

                lock (_stateLock)
                {
                    _testingStates[deviceId - 1] = false;
                    _testPhases[deviceId - 1] = AgingPhase.None;
                    _vacuumConfirmTimes[deviceId - 1] = DateTime.MinValue;
                    _testStartTimes[deviceId - 1] = DateTime.MinValue;
                    _valveOpenTimes[deviceId - 1] = DateTime.MinValue;
                    _sessionDurationSecs[deviceId - 1] = 0;
                    _sessionDelaySecs[deviceId - 1] = 0;
                    _sessionThresholdKPa[deviceId - 1] = _config.AlarmPressureThresholdKPa;
                    _sessionSn[deviceId - 1] = "";
                    _sessionRecipe[deviceId - 1] = "";
                    _sessionSkipVacuum[deviceId - 1] = false;   // 【大扫荡】SkipVacuum 定格同步清
                    _readFailCounts[deviceId - 1] = 0;          // 与 Reset/StopAll 对齐，停机不留通讯计数
                    _lastAlarmStates[deviceId - 1] = false;     // 与 Reset/StopAll 对齐，停机清报警边沿
                    _lossNoted[deviceId - 1] = false;           // 与 Reset/StopAll 对齐，清失压保持标记
                    _prePoweredStates[deviceId - 1] = false;    // 勾选联动已上电标记同步清（停机后不再是"预上电"台）
                }
                _rules.ResetStation(deviceId);   // 清规则持续计时

                string stopSn, stopRecipe;
                GetEventIdentity(deviceId, out stopSn, out stopRecipe);
                TestEventLogger.Write(_currentLotNumber, deviceId, "中止", "手动停止（未到时中止，不计判定结果）",
                    sn: stopSn, recipe: stopRecipe, result: "");
            }

            // 停止测试后快速跟踪压力回落
            StartQuickTracking(deviceIds);

            // 手动停止 = 该台不再处于报警提醒状态（蜂鸣器随之收尾；仍在报警的其它台继续响）
            RaiseAlarmCleared(validIds.ToArray());

            // 送风机生命周期联动（如果是最后一台，这里会停止送风机）
            UpdateFanLifecycle();

            // 在测任务清单变化 → 快照落盘（全部停完时 SaveSessionSnapshot 会自动清文件）
            SaveSessionSnapshot();

            // 停止成功即时刷屏：缓存 Testing→Idle + 输出 OFF 已是已知事实，不等下轮采集；
            // 压力回落由上面的快速跟踪 250ms 内补读，状态先行、数值随后。
            // 【V2.1.3】只刷新**确实停成功**的台（失败台状态没变，刷新会把它误刷成"空闲"）。
            var stoppedOk = new List<int>();
            foreach (int id in validIds)
            {
                if (!failedIds.Contains(id)) stoppedOk.Add(id);
            }
            if (stoppedOk.Count > 0)
            {
                MarkTestingCacheIdle(stoppedOk.ToArray());
                BroadcastCacheSnapshot();
            }

            // 有台没停掉 → 抛给调用方（UI 弹框）：不能闷在日志里让操作员以为停了。
            // 失败台的状态没清（仍在测）、输出也没变（硬件可能还带电），提示必须说清。
            if (failedIds.Count > 0)
            {
                throw new InvalidOperationException(
                    $"台{string.Join(",", failedIds.ToArray())} 停止失败：耦合器未连接或读写异常。" +
                    "该台仍在测、输出状态未变（硬件可能仍带电），请检查耦合器后重试");
            }
        }

        /// <summary>
        /// 人工复位（报警/故障/已完成·待取料台复位回到空闲）
        /// 【动作】清除该台的报警边沿 / 测试状态 / 通讯失败计数，
        /// 并确保输出处于安全关闭状态（阀、载台电都 OFF），可重新启动测试。
        /// Completed（已完成·待取料）也由本方法复位——语义即"确认取件完毕"。
        /// 【设计说明】报警后不自动恢复（真空失效原因未确认前自动重启有风险），
        /// 必须由操作员人工确认复位（设计评审结论）。
        /// </summary>
        public void ResetDevices(int[] deviceIds)
        {
            if (deviceIds == null) return;

            // 先写后清：先把阀/电写 OFF，写成功才清状态；写失败的台保持原态（仍显示报警/
            // 完成，可重试），绝不"软件已回空闲、硬件阀电还开着"。与 StopTesting 同口径。
            var resetOkIds = new List<int>();
            foreach (int deviceId in deviceIds)
            {
                if (deviceId < 1 || deviceId > _config.TotalBarometers) continue;

                // 【V2.1.3】写失败判定改用返回值：真实 IO 实现写失败**不抛异常**
                // （只标记断开 + OnError 事件）→ 以前只靠 catch，生产里这个失败分支永不触发，
                // "写失败也照样清状态"→ 软件显示已回空闲、硬件阀电还开着。
                bool resetOk = false;
                string resetErr = null;
                try
                {
                    bool valveOk = _ioController.WriteOutput(_config.TotalInputs + deviceId, false);
                    bool carrierOk = _ioController.WriteOutput(_config.TotalInputs + _config.TotalBarometers + deviceId, false);
                    resetOk = valveOk && carrierOk;
                    if (!resetOk)
                    {
                        resetErr = $"真空阀={(valveOk ? "成功" : "失败")}、载台电={(carrierOk ? "成功" : "失败")}";
                    }
                }
                catch (Exception ex)
                {
                    resetErr = ex.Message;
                }
                if (!resetOk)
                {
                    System.Diagnostics.Debug.WriteLine($"[复位] 台{deviceId}关阀断电失败: {resetErr}");
                    try
                    {
                        string fSn, fRecipe;
                        GetEventIdentity(deviceId, out fSn, out fRecipe);
                        TestEventLogger.Write(_currentLotNumber, deviceId, "复位失败",
                            $"关阀断电下发失败（{resetErr}），本台保持原态，请检查耦合器后重试复位",
                            sn: fSn, recipe: fRecipe, result: "");
                    }
                    catch { }
                    continue;
                }

                lock (_stateLock)
                {
                    _testingStates[deviceId - 1] = false;
                    _testPhases[deviceId - 1] = AgingPhase.None;
                    _vacuumConfirmTimes[deviceId - 1] = DateTime.MinValue;
                    _testStartTimes[deviceId - 1] = DateTime.MinValue;
                    _valveOpenTimes[deviceId - 1] = DateTime.MinValue;
                    _sessionDurationSecs[deviceId - 1] = 0;
                    _sessionDelaySecs[deviceId - 1] = 0;
                    _sessionThresholdKPa[deviceId - 1] = _config.AlarmPressureThresholdKPa;
                    _sessionSn[deviceId - 1] = "";
                    _sessionRecipe[deviceId - 1] = "";
                    _sessionSkipVacuum[deviceId - 1] = false;   // 【大扫荡】SkipVacuum 定格同步清
                    _readFailCounts[deviceId - 1] = 0;
                    _lastAlarmStates[deviceId - 1] = false;
                    _lossNoted[deviceId - 1] = false;   // 清失压保持标记
                    _prePoweredStates[deviceId - 1] = false;   // 勾选联动已上电标记同步清（复位后不再是"预上电"台）
                }
                _rules.ResetStation(deviceId);   // 清规则持续计时
                resetOkIds.Add(deviceId);

                string rstSn, rstRecipe;
                GetEventIdentity(deviceId, out rstSn, out rstRecipe);
                TestEventLogger.Write(_currentLotNumber, deviceId, "复位", "人工复位（报警解除/取件确认）",
                    sn: rstSn, recipe: rstRecipe, result: "");
            }

            // 【大扫荡】破空阀关一次：全局单阀，以前每台一次。
            // 且只在"没有其他 Completed 待取料台"时关：A/B 都完成待取→复位 A 取件→
            // 以前阀直接关，B 台残压下取料无二次泄压（完成事件只发一次）。
            bool otherCompleted = false;
            lock (_cacheLock)
            {
                foreach (var kv in _barometerDataCache)
                {
                    if (kv.Value != null && kv.Value.Status == DeviceStatus.Completed
                        && !ContainsId(deviceIds, kv.Key))
                    {
                        otherCompleted = true;
                        break;
                    }
                }
            }
            // 破空阀同关（完成泄压后阀还开着，复位=确认取件，不残留输出）
            if (!otherCompleted) TurnOffVentValve();

            // 把缓存里这些台的状态改为空闲，并清掉上次测试结果标记
            // （只清写成功的台：写失败的保持原态，可重试复位）
            lock (_cacheLock)
            {
                foreach (int deviceId in resetOkIds)
                {
                    if (_barometerDataCache.TryGetValue(deviceId, out BarometerData cached) && cached != null)
                    {
                        cached.Status = DeviceStatus.Idle;
                        cached.LastTestResult = "";
                        // 输出 OFF 是刚写过 IO 的已知事实，面板阀/电块当场灭，不等下轮采集。
                        if (cached.OutputStatus == null || cached.OutputStatus.Length < 2)
                        {
                            cached.OutputStatus = new bool[2];
                        }
                        cached.OutputStatus[0] = false;
                        cached.OutputStatus[1] = false;
                    }
                }
            }

            // 复位成功 = 报警解除：通知蜂鸣器等提醒设施收尾（写失败的台保持原态、继续提醒）
            if (resetOkIds.Count > 0)
            {
                RaiseAlarmCleared(resetOkIds.ToArray());
            }

            // 在测任务清单变化 → 快照落盘
            SaveSessionSnapshot();

            // 复位成功即时刷屏：只推写成功的台（写失败的保持原态可重试，绝不谎报已复位）。
            if (resetOkIds.Count > 0)
            {
                BroadcastCacheSnapshot();
            }
        }

        /// <summary>
        /// 本地状态变化后立即推缓存快照刷界面（停止/复位/急停成功路径用）。
        /// <para>做什么：按缓存现状组装全量广播并触发 <see cref="OnBatchDataUpdated"/>，面板与右下角汇总当场刷新，不等下一轮采集（72 台轮询一轮远超采集间隔，干等会被误会"点了没反应"）。</para>
        /// <para>为什么安全：推的只是"已知正确"的状态（阀/电已写 OFF、测试态已清）；压力值是旧值，下轮采集/快速跟踪自然补新，不造假数据。订阅异常逐个隔离，与采集广播同口径。</para>
        /// <para>怎么改：只在 IO 写成功、状态已清的成功路径调；写失败保持原态可重试，绝不推（推了就是谎报已停）。</para>
        /// </summary>
        private void BroadcastCacheSnapshot()
        {
            BarometerData[] snapshot;
            lock (_cacheLock)
            {
                snapshot = new BarometerData[_config.TotalBarometers];
                for (int i = 0; i < snapshot.Length; i++)
                {
                    BarometerData cached;
                    if (_barometerDataCache.TryGetValue(i + 1, out cached) && cached != null)
                    {
                        snapshot[i] = cached.Clone();
                    }
                }
            }
            var batchHandler = OnBatchDataUpdated;
            if (batchHandler == null) return;
            foreach (EventHandler<BarometerData[]> single in batchHandler.GetInvocationList())
            {
                try
                {
                    single(this, snapshot);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"[本地刷新] 界面订阅异常（非状态故障）: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// 把缓存里"还在显示测试中"的台翻成空闲并记输出已关（停止/急停用，null=全部台）。
        /// <para>只翻 Testing→Idle：完成待取料/故障必须留给报警复位清（点停止清不掉红蓝屏是既定语义）；输出两位置 OFF 是刚写过 IO 的已知事实，面板阀/电块当场灭。</para>
        /// </summary>
        /// <param name="deviceIds">工位号；null=全部工位</param>
        private void MarkTestingCacheIdle(int[] deviceIds)
        {
            lock (_cacheLock)
            {
                if (deviceIds == null)
                {
                    for (int deviceId = 1; deviceId <= _config.TotalBarometers; deviceId++)
                    {
                        MarkSingleTestingCacheIdle(deviceId);
                    }
                    return;
                }
                foreach (int deviceId in deviceIds)
                {
                    MarkSingleTestingCacheIdle(deviceId);
                }
            }
        }

        /// <summary>单台翻转（调用方已持 _cacheLock；非法编号直接跳过）。</summary>
        private void MarkSingleTestingCacheIdle(int deviceId)
        {
            if (deviceId < 1 || deviceId > _config.TotalBarometers) return;
            BarometerData cached;
            if (!_barometerDataCache.TryGetValue(deviceId, out cached) || cached == null) return;
            if (cached.Status != DeviceStatus.Testing) return;
            cached.Status = DeviceStatus.Idle;
            if (cached.OutputStatus == null || cached.OutputStatus.Length < 2)
            {
                cached.OutputStatus = new bool[2];
            }
            cached.OutputStatus[0] = false;
            cached.OutputStatus[1] = false;
        }

        /// <summary>数组是否包含指定工位号（复位/判定批量语义用，null 安全）。</summary>
        private static bool ContainsId(int[] deviceIds, int deviceId)
        {
            if (deviceIds == null) return false;
            foreach (int id in deviceIds)
            {
                if (id == deviceId) return true;
            }
            return false;
        }

        /// <summary>
        /// MES 通用字段（time/lot/device/project；各事件再加自己的字段）。
        /// </summary>
        private Dictionary<string, string> MesCommonFields(int deviceId)
        {
            return new Dictionary<string, string>
            {
                { "time", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") },
                { "lot", _currentLotNumber ?? "" },
                { "device", deviceId.ToString() },
                { "project", ProjectProfile.ActiveProfileName }
            };
        }
        /// <summary>
        /// 组装规则变量表（三期：一次快照，多处复用——自定义报警 + 完成表达式）。
        /// 传感器不可用 → NaN（表达式里含它的比较恒 false，不误报，见 RuleExpr 注释）；
        /// 未上电 → agesecs=0；数组越界防御（防火墙同思路）。
        /// </summary>
        private Dictionary<string, double> BuildRuleVars(int deviceId, BarometerData data, DateTime now)
        {
            int idx = deviceId - 1;
            double pressure = (data != null) ? (double)data.VacuumPressure : double.NaN;
            double di0 = (data != null && data.InputStatus != null
                && data.InputStatus.Length >= 1 && data.InputStatus[0]) ? 1.0 : 0.0;

            double temp = double.NaN, tempset = double.NaN, hum = double.NaN;
            lock (_cacheLock)
            {
                // 风机离线/未启用 → 保持 NaN（含 temp 的规则不触发，不误报）
                if (_fanDataCache != null && _fanDataCache.IsOnline)
                {
                    temp = _fanDataCache.Temperature;
                    tempset = _fanDataCache.TempSetpoint;
                    hum = _fanDataCache.Humidity;
                }
            }

            int duration = 0, delay = 0;
            double threshold = 0;
            DateTime valveOpen = DateTime.MinValue, powerOn = DateTime.MinValue;
            AgingPhase phase = AgingPhase.None;
            lock (_stateLock)
            {
                if (idx >= 0 && idx < _sessionDurationSecs.Length)
                {
                    duration = _sessionDurationSecs[idx];
                    delay = _sessionDelaySecs[idx];
                    threshold = (double)_sessionThresholdKPa[idx];
                    valveOpen = _valveOpenTimes[idx];
                    powerOn = _testStartTimes[idx];
                    phase = _testPhases[idx];
                }
            }
            double vacsecs = (valveOpen == DateTime.MinValue) ? 0.0
                : Math.Max(0.0, (now - valveOpen).TotalSeconds);
            double agesecs = (phase == AgingPhase.Aging && powerOn != DateTime.MinValue)
                ? Math.Max(0.0, (now - powerOn).TotalSeconds) : 0.0;

            return new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
            {
                { "pressure", pressure },
                { "temp", temp },
                { "tempset", tempset },
                { "hum", hum },
                { "device", (double)deviceId },
                { "delaysecs", (double)delay },
                { "vacsecs", vacsecs },
                { "agesecs", agesecs },
                { "duration", (double)duration },
                { "threshold", threshold },
                { "di0", di0 },
                { "hour", (double)now.Hour },
                // current=本工位载台电流A（无表=NaN，比较恒 false，不误报）
                { "current", (data != null && !float.IsNaN(data.LoadCurrentA)) ? (double)data.LoadCurrentA : double.NaN }
            };
        }

        /// <summary>
        /// 读工位 SN/配方（MES 上报用；无则空串，不抛异常）。
        /// </summary>
        private void GetStationSnRecipe(int deviceId, out string sn, out string recipe)
        {
            sn = "";
            recipe = "";
            try
            {
                lock (_stationInfoLock)
                {
                    StationInfo info;
                    if (_stationInfo.TryGetValue(deviceId, out info) && info != null)
                    {
                        sn = info.SerialNumber ?? "";
                        recipe = info.RecipeName ?? "";
                    }
                }
            }
            catch { /* 上报辅助失败不影响主链路 */ }
        }

        /// <summary>
        /// 事件行 SN/配方口径决策（纯函数：CSV/报表/MES 三处统一走它）。
        /// 【为什么要抽纯函数】"定格还是现值"是个分支，不抽出来就散落在 20 个调用点，
        /// 改一次口径要改 20 处（家规：判定类分支先写纯函数，DeviceManager 只做执行）。
        /// - RecordTime（现状）：永远取现值（事件瞬间绑定的 SN/配方）；
        /// - StartSnapshot：有快照（该轮已启动）取启动值，中途重绑不污染；
        ///   无快照（复位后/未启动/空启动）回退现值——复位/下料判定行天然走现值，
        ///   调用方不用区分"在测还是复位后"，传进来就行。
        /// 空串统一转 ""（调用方可能传 null，CSV 里不写"null"字样）。
        /// </summary>
        /// <param name="mode">口径开关（_config.EventIdentityMode，跟项目走）</param>
        /// <param name="snapshotSn">启动定格 SN（_sessionSn，无快照=空串）</param>
        /// <param name="snapshotRecipe">启动定格配方（_sessionRecipe，无快照=空串）</param>
        /// <param name="currentSn">现值 SN（StationInfo 当前绑定）</param>
        /// <param name="currentRecipe">现值配方（StationInfo 当前设置）</param>
        /// <param name="sn">决策出的 SN</param>
        /// <param name="recipe">决策出的配方</param>
        public static void ResolveEventIdentity(EventIdentityMode mode,
            string snapshotSn, string snapshotRecipe,
            string currentSn, string currentRecipe,
            out string sn, out string recipe)
        {
            if (mode == EventIdentityMode.StartSnapshot
                && (!string.IsNullOrEmpty(snapshotSn) || !string.IsNullOrEmpty(snapshotRecipe)))
            {
                sn = snapshotSn ?? "";
                recipe = snapshotRecipe ?? "";
            }
            else
            {
                sn = currentSn ?? "";
                recipe = currentRecipe ?? "";
            }
        }

        /// <summary>
        /// 取某工位事件行的 SN/配方（执行侧：快照读 + 现值读 + 纯函数决策三步）。
        /// 锁顺序与 SaveSessionSnapshot 一致（先 _stateLock 后 _stationInfoLock），不死锁。
        /// </summary>
        private void GetEventIdentity(int deviceId, out string sn, out string recipe)
        {
            string snapSn = "", snapRecipe = "";
            int idx = deviceId - 1;
            if (idx >= 0 && idx < _sessionSn.Length)
            {
                lock (_stateLock)
                {
                    snapSn = _sessionSn[idx] ?? "";
                    snapRecipe = _sessionRecipe[idx] ?? "";
                }
            }
            string curSn, curRecipe;
            GetStationSnRecipe(deviceId, out curSn, out curRecipe);
            ResolveEventIdentity(_config.EventIdentityMode,
                snapSn, snapRecipe, curSn, curRecipe, out sn, out recipe);
        }

        /// <summary>
        /// 关闭破空阀（完成泄压是"开着保持"，复位/启动/急停时统一关闭，
        /// 不残留输出。点位未配置（=0）直接跳过，绝不写未知通道）。
        /// </summary>
        private void TurnOffVentValve()
        {
            if (_config.VentValveDoPoint <= 0) return;
            try
            {
                // 【V2.1.3】写失败用返回值判定（真实 IO 实现写失败不抛异常）：
                // 破空阀关不掉 = 残留输出（客户现场本项目无破空阀，但接了阀的项目要看日志）。
                bool ok = _ioController.WriteOutput(_config.VentValveDoPoint, false);
                if (!ok)
                {
                    System.Diagnostics.Debug.WriteLine("[破空阀] 关闭失败（IO 写失败）");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[破空阀] 关闭失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 下料判定（Q22 PendingReview 配套：到时标"待判定"的台，
        /// 下料时人工录 PASS/FAIL + 不良代码 + 处置）。
        /// 【流程】只收"已完成·待取料(Completed)"的台 → 逐台写"下料判定"事件
        /// （判定结果/不良代码/处置/SN 全进 CSV，追溯靠历史查询）→ 调 ResetDevices
        /// 回空闲（= 确认取件，面板清掉待判定）。
        /// 非 Completed 的台（空闲/测试中/故障）不碰，进 skipped 由调用方提示。
        /// 判定结果以 CSV/历史查询为准——面板回空闲后不再保留，这是既有追溯链，
        /// 不是新坑（LastTestResult 本来就只活到复位）。
        /// </summary>
        /// <param name="deviceIds">选中的工位号</param>
        /// <param name="pass"> true=PASS，false=FAIL</param>
        /// <param name="defectCode">不良代码（PASS 时可空）</param>
        /// <param name="disposition">处置（重测/报废/降级/让步放行，FAIL 时必填）</param>
        /// <param name="judgedIds">实际完成判定的工位号</param>
        /// <param name="skippedIds">跳过的工位号（非完成态/非法编号）</param>
        public void RecordUnloadJudge(int[] deviceIds, bool pass, string defectCode,
            string disposition, out int[] judgedIds, out int[] skippedIds)
        {
            var judged = new List<int>();
            var skipped = new List<int>();
            if (deviceIds != null)
            {
                foreach (int deviceId in deviceIds)
                {
                    if (deviceId < 1 || deviceId > _config.TotalBarometers)
                    {
                        skipped.Add(deviceId);
                        continue;
                    }
                    bool completed = false;
                    // 【大扫荡】认领原子化：检查+改状态一次完成。以前"查 Completed→写事件→
                    // 循环外 Reset"非原子，两处 UI 并发对同一台判定→双"下料判定"行
                    //（PASS/FAIL 可不同），SN 追溯双记。现在锁内直接改 Idle 认领，
                    // 后面的 ResetDevices 只做收尾（重复复位无害）。
                    lock (_cacheLock)
                    {
                        if (_barometerDataCache.TryGetValue(deviceId, out BarometerData cached)
                            && cached != null)
                        {
                            if (cached.Status == DeviceStatus.Completed)
                            {
                                cached.Status = DeviceStatus.Idle;
                                completed = true;
                            }
                        }
                    }
                    if (!completed)
                    {
                        skipped.Add(deviceId);
                        continue;
                    }
                    string result = pass ? "PASS" : "FAIL";
                    // 快照在完成时已清，这里天然回退现值（产品还在台上，值一致）；
                    // 详情里的 SN 字串摘除（SN 列已结构化，详情只留判定三要素）。
                    string ujSn, ujRecipe;
                    GetEventIdentity(deviceId, out ujSn, out ujRecipe);
                    TestEventLogger.Write(_currentLotNumber, deviceId, "下料判定",
                        $"判定={result} 不良代码:{defectCode} 处置:{disposition}",
                        sn: ujSn, recipe: ujRecipe, result: result);
                    // MES 上报：下料判定事件（触发器 UnloadJudge）
                    try
                    {
                        var ujFields = MesCommonFields(deviceId);
                        ujFields["event"] = "UnloadJudge";
                        ujFields["sn"] = ujSn;
                        ujFields["recipe"] = ujRecipe;
                        ujFields["result"] = result;
                        ujFields["defectCode"] = defectCode ?? "";
                        ujFields["disposition"] = disposition ?? "";
                        _mes.Report("UnloadJudge", ujFields);
                    }
                    catch { /* 上报永不阻断判定 */ }
                    judged.Add(deviceId);
                }
            }
            if (judged.Count > 0)
            {
                // 判定完即确认取件：回空闲可投下一批（ResetDevices 会再记一条复位事件，正常）
                ResetDevices(judged.ToArray());
            }
            judgedIds = judged.ToArray();
            skippedIds = skipped.ToArray();
        }

        /// <summary>
        /// 全部停止（急停）
        /// 【动作】关闭所有真空阀 + 断开所有载台上电 + 停止送风机 + 全部状态复位。
        /// 【安全意义】老化现场的一键兜底：发现异常立即切断全部输出。
        /// </summary>
        public void StopAll()
        {
            // 收集所有设备的输出点（全部阀 + 全部载台电 → OFF）
            var outputIds = new List<int>();
            var states = new List<bool>();
            for (int deviceId = 1; deviceId <= _config.TotalBarometers; deviceId++)
            {
                outputIds.Add(_config.TotalInputs + deviceId);                          // 真空阀 OFF
                states.Add(false);
                outputIds.Add(_config.TotalInputs + _config.TotalBarometers + deviceId); // 载台上电 OFF
                states.Add(false);
            }
            // 【大扫荡】急停写失败必须让操作员知道（抛给调用方 UI 弹框），
            // 但清理（破空阀/状态/快照/记账）必须照做——否则部分阀电还开着、
            // 快照残留，下次启动还问"恢复"已被急停的任务。异常在末尾重抛。
            Exception ioStopError = null;
            try
            {
                // 【V2.1.3】写失败判定改用返回值：真实 IO 实现写失败**不抛异常**
                // （只标记断开 + OnError 事件）→ 以前这个 catch 在生产里永不触发，
                // 急停写失败也会照常清状态 → "急停了但部分阀电还开着"（急停是最后一道兜底，不能假成功）。
                if (!_ioController.WriteOutputs(outputIds.ToArray(), states.ToArray()))
                {
                    ioStopError = new InvalidOperationException("耦合器未连接或读写异常");
                }
            }
            catch (Exception ex)
            {
                ioStopError = ex;
            }
            // 【大扫荡】破空阀同关：以前漏了，完成泄压后按急停阀一直开着残留输出，
            // 与"急停不残留任何输出"矛盾（注释写了"急停时统一关闭"，实现没做）。
            // 写失败同样尽力关（异常吞掉统一在末尾报），不残留输出优先。
            try
            {
                TurnOffVentValve();
            }
            catch (Exception ex)
            {
                if (ioStopError == null) ioStopError = ex;
            }

            // 写失败路径：状态不清、快照不删——部分阀电可能还开着，台必须还显示在测、
            // 下次启动仍问恢复，操作员看得见"没停掉"可重试。只记一条失败事件后重抛。
            if (ioStopError != null)
            {
                try
                {
                    TestEventLogger.Write(_currentLotNumber, 0, "急停失败",
                        $"全部停止下发失败（{ioStopError.Message}），部分阀/电可能还开着，" +
                        "在测态与快照已保留，请检查耦合器后重试急停",
                        sn: "", recipe: "", result: "");
                }
                catch { }
                System.Runtime.ExceptionServices.ExceptionDispatchInfo
                    .Capture(ioStopError).Throw();
                return;   //  unreachable（Throw 必抛），防编译器抱怨
            }

            // 全部状态复位（走到这里说明阀电已全关，状态可清）
            lock (_stateLock)
            {
                for (int i = 0; i < _config.TotalBarometers; i++)
                {
                    _testingStates[i] = false;
                    _testPhases[i] = AgingPhase.None;
                    _vacuumConfirmTimes[i] = DateTime.MinValue;
                    _testStartTimes[i] = DateTime.MinValue;
                    _valveOpenTimes[i] = DateTime.MinValue;
                    _sessionDurationSecs[i] = 0;
                    _sessionDelaySecs[i] = 0;
                    _sessionThresholdKPa[i] = _config.AlarmPressureThresholdKPa;
                    _sessionSn[i] = "";
                    _sessionRecipe[i] = "";
                    _sessionSkipVacuum[i] = false;   // 【大扫荡】SkipVacuum 定格同步清
                    _lastAlarmStates[i] = false;
                    _lossNoted[i] = false;   // 清失压保持标记
                    _prePoweredStates[i] = false;   // 勾选联动已上电标记同步清（急停后不再是"预上电"台）
                    _rules.ResetStation(i + 1);   // 清规则持续计时
                }
            }

            // 急停成功即时刷屏（与停止/复位同口径：只翻 Testing→Idle，完成/故障留给复位）。
            MarkTestingCacheIdle(null);
            BroadcastCacheSnapshot();

            // 急停 = 全部报警提醒解除（蜂鸣器收尾；急停按钮本来就要停送风机，不走"报警保持送风"）
            RaiseAlarmCleared(null);

            // 停止送风机（急停时也停）
            // 【复查补齐】风机停失败不能跳过快照清理+急停记账：以前 Stop() 一抛，
            // 后面 Clear/记事件全跳过——下次启动问"恢复"已被急停的任务。
            // 现在记账照做，异常仍抛给 UI（"没停掉"看得见）。
            Exception fanStopError = null;
            if (_fanController != null)
            {
                _fanRunning = false;
                try
                {
                    _fanController.Stop();
                }
                catch (Exception ex)
                {
                    fanStopError = ex;
                }
            }

            // 急停 = 放弃全部在测任务：删除快照，下次启动不再询问恢复
            TestSessionStore.Clear();

            TestEventLogger.Write(_currentLotNumber, 0, "急停",
                fanStopError == null
                    ? "全部停止（关闭所有阀与载台电）"
                    : $"全部停止（关闭所有阀与载台电；送风机停止失败：{fanStopError.Message}，请检查后重试）");
            // 原堆栈重抛（throw ex 会抹堆栈，DispatchInfo 保现场，排障看得见真源头）
            if (fanStopError != null)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo
                    .Capture(fanStopError).Throw();
            }
        }

        /// <summary>
        /// 获取每台是否正在测试（返回副本）
        /// </summary>
        public bool[] GetTestingStates()
        {
            lock (_stateLock)
            {
                return (bool[])_testingStates.Clone();
            }
        }

        /// <summary>
        /// 获取当前正在测试的台数
        /// </summary>
        public int GetTestingCount()
        {
            lock (_stateLock)
            {
                int count = 0;
                for (int i = 0; i < _testingStates.Length; i++)
                {
                    if (_testingStates[i]) count++;
                }
                return count;
            }
        }

        /// <summary>
        /// 获取当前正在测试的工位号列表（超温全线联停用）。
        /// 【为什么单开一个方法】调用方（MainForm 超温联停）要的是"id 列表"而不是
        /// bool 向量，用 GetTestingStates 再自己转一遍也行，但"在测 id"是个稳定业务概念，
        /// 值得一个名字。返回副本，调用方随便改不影响内部状态。
        /// </summary>
        /// <returns>在测工位号数组；无在测返回空数组（不返回 null，调用方免判空）</returns>
        public int[] GetTestingDeviceIds()
        {
            lock (_stateLock)
            {
                System.Collections.Generic.List<int> ids =
                    new System.Collections.Generic.List<int>();
                for (int i = 0; i < _testingStates.Length; i++)
                {
                    if (_testingStates[i]) ids.Add(i + 1);
                }
                return ids.ToArray();
            }
        }

        /// <summary>
        /// 各阶段实时台数（工艺策略窗节点计数用）。
        /// 在测按子阶段拆抽真空/老化计时；完成/故障/空闲读缓存状态（与面板显示一致口径）。
        /// 两把锁分开取（先状态后缓存），1 秒级刷新 wink 一下不同步无所谓，不持双锁防死锁。
        /// </summary>
        /// <param name="vacuuming">抽真空阶段台数</param>
        /// <param name="aging">老化计时阶段台数</param>
        /// <param name="completed">已完成·待取料台数</param>
        /// <param name="fault">故障台数</param>
        /// <param name="idle">空闲台数（含从未投料）</param>
        public void GetPhaseCounts(out int vacuuming, out int aging,
            out int completed, out int fault, out int idle)
        {
            vacuuming = 0;
            aging = 0;
            lock (_stateLock)
            {
                for (int i = 0; i < _testingStates.Length; i++)
                {
                    if (!_testingStates[i]) continue;
                    if (_testPhases[i] == AgingPhase.Aging) aging++;
                    else vacuuming++;   // Vacuuming（含刚启动、None 中间态都算"抽真空侧"）
                }
            }
            completed = 0;
            fault = 0;
            idle = 0;
            lock (_cacheLock)
            {
                foreach (var kv in _barometerDataCache)
                {
                    if (kv.Value == null) continue;
                    if (kv.Value.Status == DeviceStatus.Completed) completed++;
                    else if (kv.Value.Status == DeviceStatus.Fault) fault++;
                    else if (kv.Value.Status == DeviceStatus.Idle) idle++;
                    // Testing 状态的台已在上面按阶段计数，这里跳过（不重复算）
                }
                // 【大扫荡】缓存没覆盖的台算空闲：启动首轮前缓存为空，以前 idle=0
                // （总数对不上，驾驶舱"空闲 0 台"误导）；stale 的未知台也按空闲兜底。
                int known = completed + fault + idle + vacuuming + aging;
                int total = _config.TotalBarometers;
                if (known < total) idle += total - known;
            }
        }

        /// <summary>
        /// 获取当前"通讯在线"的台数
        /// 【判断规则】新鲜窗口（<see cref="_onlineFreshnessSeconds"/>，快轮询 10 秒、
        /// 慢轮询按实测耗时自适应）内成功读到过数据的视为在线。
        /// </summary>
        public int GetOnlineCount()
        {
            lock (_stateLock)
            {
                int count = 0;
                DateTime now = DateTime.Now;
                for (int i = 0; i < _lastGoodTimes.Length; i++)
                {
                    // 负跨度钳零：系统时钟被拨慢时 (now - last) 为负，不钳会被判"在线"、
                    // stale 台误在线；与重连节流处的钳制同口径。
                    double ageSecs = (now - _lastGoodTimes[i]).TotalSeconds;
                    if (ageSecs < 0) ageSecs = 0;
                    if (ageSecs < _onlineFreshnessSeconds)
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        /// <summary>
        /// 在线新鲜窗口自适应（纯函数，V1.103，回归可直接断言）
        /// 轮询一轮要 D 秒，每台每 D 秒才被刷新一次，窗口必须大于 D，
        /// 否则两轮间隙在线数掉零再弹回（抖动）。取 2D＋2 秒余量（漏一轮仍在线），
        /// 下限 10 秒（现状口径，快轮询行为不变），上限 300 秒
        /// （串口极端卡死时离线台也要能翻成离线，不能永远"在线"）。
        /// </summary>
        /// <param name="pollDurationMs">上轮实测轮询耗时（毫秒，负数按 0 算）</param>
        /// <returns>新鲜窗口（秒）</returns>
        public static int ComputeOnlineFreshnessSeconds(long pollDurationMs)
        {
            if (pollDurationMs < 0) pollDurationMs = 0;
            long need = pollDurationMs * 2 / 1000 + 2;
            if (need < 10) need = 10;
            if (need > 300) need = 300;
            return (int)need;
        }

        /// <summary>
        /// 获取当前"通讯离线"的工位号清单（与 <see cref="GetOnlineCount"/> 同口径：新鲜窗口内没读到过数据）。
        /// 首轮采集诊断与现场排查用：直接报出台号，不用逐台点面板。
        /// </summary>
        /// <returns>离线工位号（1 起；全在线返回空列表）</returns>
        public List<int> GetOfflineIds()
        {
            var offline = new List<int>();
            lock (_stateLock)
            {
                DateTime now = DateTime.Now;
                for (int i = 0; i < _lastGoodTimes.Length; i++)
                {
                    double ageSecs = (now - _lastGoodTimes[i]).TotalSeconds;
                    if (ageSecs < 0) ageSecs = 0;
                    if (ageSecs >= _onlineFreshnessSeconds)
                        offline.Add(i + 1);
                }
            }
            return offline;
        }

        /// <summary>
        /// 首轮采集诊断行（纯函数）：在线数 + 离线台号 + 耗时拼成一行 LOG。
        /// 离线台集中在尾段多为从站地址/接线问题，散布多为总线负载/供电问题，见 LOG 后半句指引。
        /// </summary>
        /// <param name="onlineCount">在线台数</param>
        /// <param name="total">总数</param>
        /// <param name="offlineIds">离线工位号（可为 null/空）</param>
        /// <param name="elapsedMs">首轮耗时毫秒</param>
        /// <returns>诊断文本</returns>
        public static string BuildFirstPollSummary(int onlineCount, int total, IList<int> offlineIds, long elapsedMs)
        {
            if (offlineIds == null || offlineIds.Count == 0)
                return $"首轮采集完成：在线 {onlineCount}/{total}，耗时 {elapsedMs}ms";
            string ids = string.Join("、", offlineIds);
            return $"首轮采集完成：在线 {onlineCount}/{total}，离线 {offlineIds.Count} 台 [{ids}]，" +
                   $"耗时 {elapsedMs}ms（排查从站地址/终端电阻/中继器/供电；尾段集中多为地址接线，散布多为总线负载）";
        }

        // =====================================================================
        // 断电恢复：快照落盘 / 恢复重测 / 放弃恢复
        // =====================================================================

        /// <summary>
        /// 把"当前所有在测任务"快照到 TestSession.json（内部各状态变化点调用）
        /// 【实现说明】在测清单为空时等价于 Clear（删除文件），调用方无需区分。
        /// 写文件失败静默（存储类异常不能拖垮采集/编排主链路）。
        /// </summary>
        private void SaveSessionSnapshot()
        {
            try
            {
                var stations = new List<TestSessionStation>();
                var prePowered = new List<int>();
                lock (_stateLock)
                {
                    for (int i = 0; i < _config.TotalBarometers; i++)
                    {
                        // 【V2.1.3】勾选联动已通电、但还没开始老化的台也进快照：
                        // 它们同样"硬件带电、软件显示空闲"，必须和在测台一样
                        // 走重启后的"恢复/放弃"流程，否则这台没人管（真空还吸着、电还通着）。
                        if (!_testingStates[i] && _prePoweredStates != null
                            && i < _prePoweredStates.Length && _prePoweredStates[i])
                        {
                            prePowered.Add(i + 1);
                            continue;
                        }
                        if (!_testingStates[i]) continue;

                        int deviceId = i + 1;
                        string sn = "", recipeName = "";
                        lock (_stationInfoLock)
                        {
                            if (_stationInfo.TryGetValue(deviceId, out StationInfo info) && info != null)
                            {
                                sn = info.SerialNumber ?? "";
                                recipeName = info.RecipeName ?? "";
                            }
                        }

                        stations.Add(new TestSessionStation
                        {
                            DeviceId = deviceId,
                            SerialNumber = sn,
                            RecipeName = recipeName,
                            DurationSeconds = _sessionDurationSecs[i],
                            DelaySeconds = _sessionDelaySecs[i],
                            AlarmThresholdKPa = _sessionThresholdKPa[i],
                            // 续跑需要：中断时的子阶段 + 上电时刻（锁内读，与定格参数同一快照）
                            Phase = (int)_testPhases[i],
                            PowerOnTime = _testStartTimes[i]
                        });
                    }
                }

                if (stations.Count == 0 && prePowered.Count == 0)
                {
                    // 没有在测任务、也没有联动上电的台了：清掉快照，避免下次启动误询问恢复
                    TestSessionStore.Clear();
                    return;
                }

                TestSessionStore.Save(new TestSession
                {
                    LotNumber = _currentLotNumber ?? "",
                    Stations = stations,
                    PrePowered = prePowered
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[任务快照] 生成快照失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 读取待恢复的在测任务快照（MainForm 启动时调用，用于弹窗询问）
        /// </summary>
        /// <returns>待恢复的快照；无待恢复任务返回 null</returns>
        public TestSession LoadPendingSession()
        {
            return TestSessionStore.Load();
        }

        /// <summary>
        /// 断电恢复：把快照里的在测工位重新投入测试（用户选定的策略）
        /// 断电期间载台已断电、产品状态未知，老化数据不连续
        /// （行业通识 + 设计评审结论）。参数用快照里定格的值，批号一并写回保证追溯连贯。
        /// PowerLossPolicy=ResumeRemaining 时：Aging 阶段中断的台
        /// 按"中断时刻的剩余时长"补足（断电期间不计入老化）；但真空必须重抽
        /// （断电后管路已泄压，不重抽就上电=安全事故，所以一律重新开阀走 Vacuuming）。
        /// Vacuuming 阶段中断 / 老快照无阶段字段 → 整段重跑（安全回退）。
        /// </summary>
        /// <param name="session">LoadPendingSession 读到的快照</param>
        public void RecoverSession(TestSession session)
        {
            // 【V2.1.3】两类都要恢复：在测老化任务 + 勾选联动已上电的台
            bool hasStations = session != null && session.Stations != null && session.Stations.Count > 0;
            bool hasPrePowered = session != null && session.PrePowered != null && session.PrePowered.Count > 0;
            if (!hasStations && !hasPrePowered) return;

            // 批号写回：恢复的重测记录仍挂在原批次下
            if (!string.IsNullOrEmpty(session.LotNumber))
            {
                _currentLotNumber = session.LotNumber;
            }

            bool resume = (_config.PowerLossPolicy == PowerLossPolicy.ResumeRemaining);
            // 【大扫荡】单台隔离+实数：以前某台抛异常中断整个恢复循环，后面的台全没恢复；
            // 汇总日志用 Stations.Count，脏快照混 null 时撒谎。
            int recoveredCount = 0;
            foreach (var station in hasStations ? session.Stations : new List<TestSessionStation>())
            {
                if (station == null) continue;
                try
                {
                    if (resume && station.Phase == (int)AgingPhase.Aging)
                    {
                        // 续跑：重抽真空 + 补足剩余时长（ComputeResumeDurationSeconds 纯函数，
                        // 边界：不限时长→仍不限；断电前已到时→给 1 秒下一轮即完成）
                        int resumeSecs = AgingSequencer.ComputeResumeDurationSeconds(
                            station.DurationSeconds, station.PowerOnTime, session.SavedAt);
                        var adjusted = new TestSessionStation
                        {
                            DeviceId = station.DeviceId,
                            SerialNumber = station.SerialNumber,
                            RecipeName = station.RecipeName,
                            DurationSeconds = resumeSecs,
                            DelaySeconds = station.DelaySeconds,
                            AlarmThresholdKPa = station.AlarmThresholdKPa,
                            Phase = station.Phase,
                            PowerOnTime = station.PowerOnTime
                        };
                        StartSingleTestCore(station.DeviceId, adjusted);
                        string rsSn, rsRecipe;
                        GetEventIdentity(station.DeviceId, out rsSn, out rsRecipe);
                        TestEventLogger.Write(_currentLotNumber, station.DeviceId, "断电恢复",
                            $"续跑：已重抽真空，老化按剩余 {resumeSecs} 秒补足（断电期间不计入老化）",
                            sn: rsSn, recipe: rsRecipe, result: "");
                    }
                    else
                    {
                        // 用快照参数重新走完整启动流程（开阀→抽真空→延时→上电→满时长老化；
                        // 快照延时=0 的台同样阀电同开直接计时，与正常启动一致）
                        StartSingleTestCore(station.DeviceId, station);
                    }
                    recoveredCount++;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"[断电恢复] 台{(station != null ? station.DeviceId : 0)}恢复失败: {ex.Message}");
                    try
                    {
                        TestEventLogger.Write(_currentLotNumber,
                            station != null ? station.DeviceId : 0, "断电恢复失败",
                            $"该台恢复下发异常（{ex.Message}），请手动启动",
                            sn: "", recipe: "", result: "");
                    }
                    catch { }
                }
            }
            // 脏快照里可能混着 null 台（上轮循环已跳过 null）：
            // ConvertAll 直接取 s.DeviceId 会空引用，这里只收有效台的编号
            // （StartQuickTracking 本身也会忽略非法编号，双保险）。
            var validIds = new List<int>();
            foreach (var station in hasStations ? session.Stations : new List<TestSessionStation>())
            {
                if (station != null) validIds.Add(station.DeviceId);
            }
            StartQuickTracking(validIds.ToArray());
            UpdateFanLifecycle();

            // 恢复汇总日志（文案跟随策略：重测 / 续跑）
            // 【大扫荡】记实际恢复台数（以前用 Stations.Count，脏快照混 null/非法号时撒谎）。
            if (_config.PowerLossPolicy == PowerLossPolicy.ResumeRemaining)
            {
                TestEventLogger.Write(_currentLotNumber, 0, "断电恢复",
                    $"检测到上次未完成任务，{recoveredCount} 台已投入续跑（重抽真空+补足剩余时长）");
            }
            else
            {
                TestEventLogger.Write(_currentLotNumber, 0, "断电恢复",
                    $"检测到上次未完成任务，{recoveredCount} 台已按原参数整台重测");
            }

            // ---- 勾选联动已上电的台：恢复成"通着电待开始"的状态 ----
            // 【V2.1.3】逻辑与在测台一致（都是恢复硬件到中断时的状态），差别在恢复成什么：
            // 联动台本来就没开始烧屏，所以**不进入老化计时**，
            // 只把真空阀与载台电重新打开，并恢复"已上电"标记
            //（标记恢复了，之后点【开始运行】仍是"直接起算烧屏倒计时"，与中断前语义一致）。
            int restoredPrePowered = RestorePrePoweredStations(session);
            if (restoredPrePowered > 0)
            {
                TestEventLogger.Write(_currentLotNumber, 0, "断电恢复",
                    $"{restoredPrePowered} 台勾选联动已上电的工位已恢复（重新开真空+上电，等待开始烧屏）");
            }

            // 恢复后的快照状态已变（在测台重新定格、联动台标记恢复）→ 重新落盘
            SaveSessionSnapshot();
        }

        /// <summary>
        /// 恢复"勾选联动已通电、尚未开始老化"的工位（断电恢复用）。
        /// <para>【恢复成什么】重新打开真空阀 + 载台电，并把"已上电"标记恢复回来
        /// ——即回到中断前的"产品测试通电"状态；**不进入老化计时**（它没开始烧屏）。
        /// 写失败（耦合器未连接）就如实记失败事件，不假装恢复成功。</para>
        /// </summary>
        /// <param name="session">待恢复的快照</param>
        /// <returns>恢复成功的台数</returns>
        private int RestorePrePoweredStations(TestSession session)
        {
            if (session == null || session.PrePowered == null || session.PrePowered.Count == 0) return 0;
            int restored = 0;
            foreach (int deviceId in session.PrePowered)
            {
                if (deviceId < 1 || deviceId > _config.TotalBarometers) continue;
                try
                {
                    bool valveOk = _ioController.WriteOutput(_config.TotalInputs + deviceId, true);
                    bool powerOk = _ioController.WriteOutput(
                        _config.TotalInputs + _config.TotalBarometers + deviceId, true);
                    if (valveOk && powerOk)
                    {
                        lock (_stateLock)
                        {
                            if (_prePoweredStates != null && deviceId - 1 < _prePoweredStates.Length)
                            {
                                _prePoweredStates[deviceId - 1] = true;
                            }
                        }
                        restored++;
                        TestEventLogger.Write(_currentLotNumber, deviceId, "断电恢复",
                            "勾选联动已上电的台已恢复（重新开真空+上电，等待点【开始运行】起算烧屏倒计时）",
                            sn: "", recipe: "", result: "");
                    }
                    else
                    {
                        TestEventLogger.Write(_currentLotNumber, deviceId, "断电恢复失败",
                            "勾选联动已上电的台恢复下发失败（耦合器未连接或读写异常），该台未通电，请手动勾选",
                            sn: "", recipe: "", result: "");
                    }
                }
                catch (Exception ex)
                {
                    TestEventLogger.Write(_currentLotNumber, deviceId, "断电恢复失败",
                        $"勾选联动已上电的台恢复下发异常（{ex.Message}），该台未通电，请手动勾选",
                        sn: "", recipe: "", result: "");
                }
            }
            return restored;
        }

        /// <summary>
        /// 放弃断电恢复（操作员选择"否"时调用）：
        /// 对快照涉及的所有工位执行安全关闭（关阀+断电——耦合器 DO 保持态，
        /// 上次退出时阀/电可能还开着，不能放着不管），然后删除快照。
        /// </summary>
        /// <param name="session">LoadPendingSession 读到的快照</param>
        public void DiscardSession(TestSession session)
        {
            bool hasStations = session != null && session.Stations != null && session.Stations.Count > 0;
            bool hasPrePowered = session != null && session.PrePowered != null && session.PrePowered.Count > 0;
            if (!hasStations && !hasPrePowered)
            {
                TestSessionStore.Clear();
                return;
            }

            var outputIds = new List<int>();
            var states = new List<bool>();
            int handled = 0;
            if (hasStations)
            {
                foreach (var station in session.Stations)
                {
                    if (station == null || station.DeviceId < 1 || station.DeviceId > _config.TotalBarometers)
                    {
                        continue;
                    }
                    handled++;
                    outputIds.Add(_config.TotalInputs + station.DeviceId);                          // 阀 OFF
                    states.Add(false);
                    outputIds.Add(_config.TotalInputs + _config.TotalBarometers + station.DeviceId); // 电 OFF
                    states.Add(false);
                }
            }
            // 【V2.1.3】勾选联动已上电的台同样要关阀断电（逻辑与在测台一致：
            // 不能留着带电）；它们没进老化，放弃只关输出、不动老化状态机。
            if (hasPrePowered)
            {
                foreach (int deviceId in session.PrePowered)
                {
                    if (deviceId < 1 || deviceId > _config.TotalBarometers) continue;
                    handled++;
                    outputIds.Add(_config.TotalInputs + deviceId);
                    states.Add(false);
                    outputIds.Add(_config.TotalInputs + _config.TotalBarometers + deviceId);
                    states.Add(false);
                    // 清"已上电"标记：这台已经关电断气了，不能再当成待开始的联动台
                    lock (_stateLock)
                    {
                        if (_prePoweredStates != null && deviceId - 1 < _prePoweredStates.Length)
                        {
                            _prePoweredStates[deviceId - 1] = false;
                        }
                    }
                }
            }
            if (outputIds.Count > 0)
            {
                bool discardOk = false;
                string discardErr = null;
                try
                {
                    // 【V2.1.3】写失败判定改用返回值（真实 IO 实现写失败不抛异常），
                    // 否则"放弃恢复"会在阀电没关掉的情况下照样删快照 → 残留输出无人知晓。
                    discardOk = _ioController.WriteOutputs(outputIds.ToArray(), states.ToArray());
                    if (!discardOk) discardErr = "耦合器未连接或读写异常";
                }
                catch (Exception ex)
                {
                    discardErr = ex.Message;
                }
                if (!discardOk)
                {
                    // 写失败：快照不删（下次启动继续问恢复，可重试），破空阀尽力关，记事件后抛给调用方。
                    try { TurnOffVentValve(); } catch { }
                    try
                    {
                        TestEventLogger.Write(_currentLotNumber, 0, "放弃恢复失败",
                            $"放弃恢复下发失败（{discardErr}），快照已保留，请检查耦合器后重试",
                            sn: "", recipe: "", result: "");
                    }
                    catch { }
                    throw new InvalidOperationException(
                        $"放弃恢复下发失败（{discardErr}），快照已保留，请检查耦合器后重试");
                }
            }
            // 破空阀同关（放弃恢复不残留任何输出）
            // 【大扫荡】移出 if：以前包在"有输出可写"里，脏快照全非法→阀不关。
            TurnOffVentValve();

            TestSessionStore.Clear();
            TestEventLogger.Write(_currentLotNumber, 0, "放弃恢复",
                $"放弃 {handled} 台未完成任务并已安全关闭其阀与电源");
        }

        // =====================================================================
        // 数据采集（主循环）
        // =====================================================================

        /// <summary>
        /// 数据采集定时器触发事件
        /// 【防重入】用 Monitor.TryEnter 防止上一次采集未完成时重复进入
        /// </summary>
        private void CollectTimer_Elapsed(object sender, ElapsedEventArgs e)
        {
            if (_disposed) return;

            if (!Monitor.TryEnter(_collectLock))
            {
                return;
            }

            try
            {
                CollectData();
            }
            finally
            {
                Monitor.Exit(_collectLock);
            }
        }

        /// <summary>
        /// 执行数据采集（主循环）
        /// 1) 通讯失败不再简单 continue：连续失败达到阈值 → 触发"通讯故障报警"
        /// 2) 报警判定增强：压力越限 / 真空建立超时 / （可选）DI 报警触点
        /// 3) 测试中且未报警的台 → 状态置"测试中"
        /// 4) 老化计时：到时自动停止该台
        /// 5) 广播数据时，读失败的台用缓存数据并标 Fault（让面板显示报警而非旧值）
        /// </summary>
        private void CollectData()
        {
            try
            {
                // ===== IO 耦合器心跳 + 自动重连（V1.16 / V1.16.2）=====
                // 门禁解耦后，耦合器断开时每 5 秒在后台静默重连；已连接则本调用几乎无开销。
                TryReconnectIo();

                // ===== 气压表串口心跳 + 自动重连（V1.16.2）=====
                // 串口断开时 1 秒内感知并提示 + 后台静默重连；已连接则本调用几乎无开销。
                TryReconnectBarometer();

                // 读取所有气压表数据
                //（串口断开时返回"全 null 数组"，让下面的逐台循环继续累加失败次数、
                //   触发"通讯故障"关阀断电的安全兜底——见 ModbusRtuBarometerReader.ReadAllData）
                // V1.103：挂逐台进度回调＋测本轮耗时。每读完一台即刷新该台在线时间戳
                // （OnBarometerSingleRead，成功台用真实读取时刻），状态栏在线数从 0 开始
                // 实时爬，不再等整轮结束；耗时供在线窗口自适应（慢轮询两轮间隙不掉零抖动）。
                _barometerReader.SingleReadCallback = OnBarometerSingleRead;
                _pollStartUtc = DateTime.UtcNow;
                var pollSw = System.Diagnostics.Stopwatch.StartNew();
                var allData = _barometerReader.ReadAllData();
                pollSw.Stop();
                lock (_stateLock)
                {
                    _lastPollDurationMs = pollSw.ElapsedMilliseconds;
                    _onlineFreshnessSeconds = ComputeOnlineFreshnessSeconds(pollSw.ElapsedMilliseconds);
                    _firstPollDone = true;
                }

                // 防御性检查（_config 未初始化时返回空数组 → 结束本轮）
                if (allData == null || allData.Length == 0) return;

                // 批量读取 IO 状态
                bool[] allInputs = _ioController.ReadAllInputs();
                bool[] allOutputs = _ioController.ReadAllOutputs();

                DateTime now = DateTime.Now;

                // 规则配置同步（两次字符串比较，配置没变零开销；变了自动重编+清计时）
                _rules.UpdateRules(_config.CustomAlarmRules, _config.CompleteExpression);

                // 只处理前 TotalBarometers 个位置：
                // 内置读取器返回数组长度恒等于总数；若某个读取器实现返回更长的数组，
                // 超出的位置会先把 _readFailCounts[i] 等状态数组索引越界（越界检查在后）。
                // 【大扫荡】循环按总数走：短数组尾部视同通讯失败（失败计数照涨，
                // 以前尾部既不成功也不失败，缓存永久 stale，失联报警也出不来）。
                int laneCount = _config.TotalBarometers;
                // 热更窗口防火墙：CopyFrom 改了总数、RebuildStationArrays 还没跑时，
                // 状态数组还是旧长度，按新总数循环会越界抛到整轮 catch。按实际数组长度钳制。
                lock (_stateLock)
                {
                    if (_testingStates != null && _testingStates.Length < laneCount)
                        laneCount = _testingStates.Length;
                    if (_readFailCounts != null && _readFailCounts.Length < laneCount)
                        laneCount = _readFailCounts.Length;
                }
                // ===== 3.6) 回填载台电流（Q2 通用骨架） =====
                // 与 2)/3) 同位置：真实气压表不上报电流，由上位机电表回填。
                // - 未启用/未连接/读失败 → NaN（无数据，不参与任何判定，追溯不断）；
                // - 越界防御：电表实现返回短数组时只填能对上的路（防火墙同思路）。
                // 注意 data==null（通讯失败）分支走缓存延续，不进这里（见本方法 1)）。
                // 【大扫荡】全量读一次提到循环前：以前在逐台循环里每台读一次全量，
                // 72 台×每轮 72 遍总线往返，接真表后 1s 周期直接撑爆。
                float[] currents = null;
                if (_config.UsePowerMeter && _powerMeter != null && _powerMeter.IsConnected)
                {
                    try { currents = _powerMeter.ReadAllCurrents(_config.TotalBarometers); }
                    catch { currents = null; }
                }
                // 本轮到期的工位（先收集、循环外统一下发 IO，见 5.5）：
                // 72 台同时到时逐台写 = 288 个串行 Modbus 请求，采集周期只有 1 秒会被拖长。
                var pendingCompletions = new List<PendingCompletion>();
                for (int i = 0; i < laneCount; i++)
                {
                    int deviceId = i + 1;
                    // 短数组：位置 i 无数据，视同该台本轮读取失败。
                    BarometerData data = i < allData.Length ? allData[i] : null;

                    // 上报 id 必须与轮询位置一致（内置实现恒一致）。
                    // 不一致说明读取器实现有 bug：IsAlarm 用上报 id 查状态数组、
                    // 缓存却按位置 id 读写，会状态分裂甚至越界。本轮跳过该台
                    // （缓存保留上轮值），不计通讯失败（不是通讯问题）。
                    if (data != null && data.DeviceId != deviceId)
                    {
                        System.Diagnostics.Debug.WriteLine(
                            $"[采集] 台{deviceId}上报 DeviceId={data.DeviceId} 与轮询位置不一致，已忽略本轮数据");
                        continue;
                    }

                    // ===== 1) 通讯状态判断（新增：传感器失联报警） =====
                    if (data == null)
                    {
                        // 该台读取失败：累加失败次数
                        bool triggerAlarm = false;
                        bool wasTesting = false;
                        lock (_stateLock)
                        {
                            _readFailCounts[i]++;
                            wasTesting = _testingStates[i];
                            // 连续失败达到阈值，且还没报过警 → 触发通讯故障报警
                            // （最高级静默下只计数不触发：恢复照自愈，状态栏在线数照实显示，
                            // 面板不标故障不断电——空载调试显式 opt-in，正常生产不受影响）
                            if (_readFailCounts[i] >= _config.CommunicationLossAlarmCount && !_lastAlarmStates[i]
                                && !AgingSequencer.ShouldSuppressAlarm(_config.MuteAllAlarms))
                            {
                                // 只有"测试中的台"失联才是一次报警：置边沿锁＋关阀断电标故障。
                                // 【为什么空闲台不能置锁】它没有任何报警/断电动作，但 _lastAlarmStates
                                // 同时被"报警未复位保持送风"和蜂鸣提醒当作现状读——置了会永久残留
                                // （通讯恢复只清失败计数、不清这个锁），结果是空闲台一抖动，
                                // 送风机就被当成"有未复位报警"一直转；顺带把该台下次失联的边沿吞掉。
                                // 空闲台只累计失败次数，在线台数照实反映离线（回归 E26d 锁死）。
                                if (wasTesting)
                                {
                                    _lastAlarmStates[i] = true;
                                    _testingStates[i] = false;
                                    triggerAlarm = true;
                                }
                            }
                        }

                        if (triggerAlarm)
                        {
                            if (wasTesting)
                            {
                                // 测试中的台失联：关阀 + 断电 + 标故障
                                //（失压未知，安全起见断电；面板显示报警色）
                                // 设备责任：不判产品 FAIL，结果记"设备异常"
                                HandleAlarm(deviceId, "通讯故障（连续读取失败）", productRelated: false, vacuumCause: false);
                                lock (_cacheLock)
                                {
                                    if (_barometerDataCache.TryGetValue(deviceId, out BarometerData cached) && cached != null)
                                    {
                                        cached.Status = DeviceStatus.Fault;
                                    }
                                }
                            }
                            // 非测试中的台：不处理（输出本来就是安全关闭状态），
                            // 状态栏"在线 X/72"会如实反映离线台数
                        }
                        continue;
                    }

                    // 读到数据：清零失败计数，记录最后成功时间
                    lock (_stateLock)
                    {
                        _readFailCounts[i] = 0;
                        _lastGoodTimes[i] = now;
                    }

                    if (deviceId < 1 || deviceId > _config.TotalBarometers) continue;

                    // ===== 2) 回填输入状态（每个气压表 1 个输入：真空负压表报警触点） =====
                    if (allInputs != null && allInputs.Length >= _config.TotalInputs && deviceId <= _config.TotalInputs)
                    {
                        if (data.InputStatus == null || data.InputStatus.Length < 1) data.InputStatus = new bool[1];
                        data.InputStatus[0] = allInputs[deviceId - 1];
                    }

                    // ===== 3) 回填输出状态（每个气压表 2 个输出：真空电磁阀 + 载台上电） =====
                    if (allOutputs != null && allOutputs.Length >= _config.TotalOutputs)
                    {
                        if (data.OutputStatus == null || data.OutputStatus.Length < 2) data.OutputStatus = new bool[2];

                        int outputStart = _config.TotalInputs + 1;
                        int valveOutputId = _config.TotalInputs + deviceId;
                        int carrierOutputId = _config.TotalInputs + _config.TotalBarometers + deviceId;

                        int valveIndex = valveOutputId - outputStart;
                        int carrierIndex = carrierOutputId - outputStart;

                        if (valveIndex >= 0 && valveIndex < allOutputs.Length)
                        {
                            data.OutputStatus[0] = allOutputs[valveIndex];
                        }
                        if (carrierIndex >= 0 && carrierIndex < allOutputs.Length)
                        {
                            data.OutputStatus[1] = allOutputs[carrierIndex];
                        }
                    }

                    if (_config.UsePowerMeter && currents != null && i < currents.Length)
                    {
                        data.LoadCurrentA = currents[i];
                    }
                    else
                    {
                        data.LoadCurrentA = float.NaN;
                    }

                    // ===== 3.5) 叠加工位静态信息（） =====
                    // 真实气压表只上报压力，SN / 配方 / 延时需由上位机维护
                    // （ID 绑定扫码/手动录入 SN、工位设置窗口录入配方/延时）。
                    // 这里把 _stationInfo 里存的静态信息覆盖到采集数据上，
                    // 使工位面板的 SN / 配方 / 延时显示与绑定/设置保持关联一致。
                    ApplyStationInfo(data);

                    // ===== 3.6) 真空到位标记（工位面板真空块三色显示用） =====
                    // 【判定口径与 ClassifyAlarm 完全一致】测试中用启动时定格的本次任务阈值
                    // （配方负压优先、全局兜底），未测试用全局阈值；跳过抽真空恒为到位
                    // （无真空信号可判，阀开即绿，不谎报红）。
                    // 【为什么在这里算】阈值源（定格数组/全局配置/跳过开关）全是本类的状态，
                    // 面板只做显示不碰阈值，显示与报警永远同口径，不会"灯绿了却报警"。
                    {
                        int sidx = deviceId - 1;
                        bool testing;
                        decimal threshold;
                        bool skipVacuum;
                        lock (_stateLock)
                        {
                            testing = (sidx >= 0 && sidx < _testingStates.Length) && _testingStates[sidx];
                            threshold = (sidx >= 0 && sidx < _sessionThresholdKPa.Length)
                                ? _sessionThresholdKPa[sidx] : _config.AlarmPressureThresholdKPa;
                            if (!testing)
                            {
                                threshold = _config.AlarmPressureThresholdKPa;
                            }
                            skipVacuum = testing
                                ? ((sidx >= 0 && sidx < _sessionSkipVacuum.Length) && _sessionSkipVacuum[sidx])
                                : _config.SkipVacuum;
                        }
                        data.VacuumInRange = skipVacuum || !PressureOutOfRange(data.VacuumPressure, threshold);
                    }

                    // ===== 4) 报警判定（增强版） =====
                    bool isTesting;
                    lock (_stateLock)
                    {
                        isTesting = _testingStates[deviceId - 1];
                    }

                    // 【业务修正】只有"正在测试"的台才做压力报警判定。
                    // 原因：未测试的台（阀关着）压力是常压（接近 0kPa），
                    // 按"压力 > 阈值"判定必然越限，但这是正常状态，不是报警。
                    // 报警联动（关阀+断电）只对测试中的台有意义。
                    // 提前读取上一轮缓存中需要延续的标记（在状态分支之前）：
                    // - Completed（已完成·待取料）/ Fault（报警）：保留到人工复位/重新扫码；
                    // - LastTestResult（PASS/FAIL/设备异常）：保留到复位。
                    // 每个采集周期的 data 都是读取器新建的对象，不主动延续的话
                    // 这些标记会在下一轮被批量更新缓存时冲掉，追溯链就断了。
                    bool prevCompleted = false;
                    bool prevFaulted = false;
                    string prevResult = null;
                    lock (_cacheLock)
                    {
                        if (_barometerDataCache.TryGetValue(deviceId, out BarometerData prev) && prev != null)
                        {
                            prevCompleted = (prev.Status == DeviceStatus.Completed);
                            prevFaulted = (prev.Status == DeviceStatus.Fault);
                            prevResult = prev.LastTestResult;
                        }
                    }

                    bool isAlarm = false;
                    if (isTesting)
                    {
                        // 带原因的分类（Q19 责任策略与 Q11 失压策略的前置输入）
                        AlarmClassification classified = ClassifyAlarm(data);
                        isAlarm = classified.IsAlarm;

                        // 老化中失压 KeepRunning：Aging 阶段的真空类报警只记事件、不停机
                        // （抽真空阶段的真空建立失败不在此列：phase==Vacuuming 照常报警，
                        // 否则阀开了永不上电、无限空等，操作员还被蒙在鼓里）。
                        // 当轮按"正常测试中"走：状态 Testing、计时继续推进。
                        bool inAgingPhase = false;
                        if (isAlarm && classified.VacuumCause
                            && _config.AgingPressureLossPolicy == AgingPressureLossPolicy.KeepRunning)
                        {
                            lock (_stateLock)
                            {
                                inAgingPhase = (_testPhases[deviceId - 1] == AgingPhase.Aging);
                            }
                        }
                        if (inAgingPhase)
                        {
                            isAlarm = false;
                            // 身份先拍照再进锁（GetEventIdentity 自己取 _stateLock，
                            // 锁内调虽不会死锁（同线程可重入），但先拍更干净）。
                            string lossSn, lossRecipe;
                            GetEventIdentity(deviceId, out lossSn, out lossRecipe);
                            bool lossEdge = false;
                            lock (_stateLock)
                            {
                                if (!_lossNoted[deviceId - 1])
                                {
                                    _lossNoted[deviceId - 1] = true;
                                    lossEdge = true;
                                }
                            }
                            // 记账与蜂鸣提醒都放锁外：CSV 落盘/UI 事件不能顶在状态锁上
                            //（72 台齐报时会把全部状态访问串行放大）。
                            if (lossEdge)
                            {
                                TestEventLogger.Write(_currentLotNumber, deviceId, "失压保持运行",
                                    $"老化中压力越限（{data.VacuumPressure} kPa），策略=只记不停，继续老化",
                                    pressureKPa: data.VacuumPressure,
                                    currentA: float.IsNaN(data.LoadCurrentA) ? (float?)null : data.LoadCurrentA,
                                    sn: lossSn, recipe: lossRecipe, result: "");
                                // KeepRunning 也是真空异常：蜂鸣提醒一声/持续响，压力恢复自动解除。
                                RaiseVacuumAlarm(deviceId,
                                    $"老化中失压（{data.VacuumPressure} kPa），只记不停", true);
                            }
                        }
                        else
                        {
                            // KeepRunning 失压恢复沿：解除该台的真空蜂鸣（恢复前一直响）。
                            bool wasLossNoted;
                            lock (_stateLock)
                            {
                                wasLossNoted = _lossNoted[deviceId - 1];
                                _lossNoted[deviceId - 1] = false;
                            }
                            if (wasLossNoted)
                            {
                                RaiseAlarmCleared(new[] { deviceId });
                            }

                            // 自定义报警规则（只在内置没报警时评估；触发→产品 FAIL 联动，
                            // 与内置走同一个边沿（_lastAlarmStates 共用，进一次出一次，不重复下发）。
                            // 规则求值错 → 按不触发 + 边沿记一条日志（LastError 去重，不刷屏）。
                            string customRule = null;
                            // 【大扫荡】边沿动作锁外执行（见下 _stateLock 块），这里只收集。
                            bool alarmEdge = false;
                            string alarmReason = null;
                            bool alarmVacuumCause = false;
                            // 最高级静默下自定义规则不求值（求值失败日志也不出，彻底静默；
                            // 完成表达式 R2 不是报警，不受影响，照常提前完成）。
                            if (isAlarm == false && !AgingSequencer.ShouldSuppressAlarm(_config.MuteAllAlarms))
                            {
                                customRule = _rules.EvalAlarms(deviceId,
                                    BuildRuleVars(deviceId, data, now), true);
                                if (customRule != null) isAlarm = true;
                                string ruleErr = _rules.LastError;
                                if (ruleErr != null && ruleErr != _lastRuleErrorLogged)
                                {
                                    _lastRuleErrorLogged = ruleErr;
                                    string ruleSn, ruleRecipe;
                                    GetEventIdentity(deviceId, out ruleSn, out ruleRecipe);
                                    TestEventLogger.Write(_currentLotNumber, deviceId,
                                        "规则求值失败", ruleErr + "（已按不触发处理）",
                                        sn: ruleSn, recipe: ruleRecipe, result: "");
                                }
                            }

                            lock (_stateLock)
                            {
                                if (isAlarm && !_lastAlarmStates[deviceId - 1])
                                {
                                    // 进入报警边沿：先占边沿，联动锁外执行。
                                    // 【大扫荡】以前锁内直接调 HandleAlarm（两次 WriteOutput +
                                    // 写 CSV + 快照落盘全顶在状态锁上）：锁可重入不死锁，
                                    // 但一次报警卡住全部状态访问，72 台齐报时串行放大。
                                    // （失联分支一直是锁外调，两处现已一致。）
                                    // 压力类报警（越限/真空建立失败）= 产品责任
                                    // Q19：真空类按 VacuumFailKind 记 FAIL/装夹异常
                                    // 自定义规则 = 产品相关但非真空类 → 永远 FAIL
                                    // （HandleAlarm 内部会退出测试态并把结果写入缓存；
                                    //   这里同步给本轮广播数据，面板当轮就能显示）
                                    _lastAlarmStates[deviceId - 1] = true;
                                    alarmEdge = true;
                                    alarmReason = customRule != null
                                        ? $"自定义规则[{customRule}]触发"
                                        : (!string.IsNullOrEmpty(classified.Reason)
                                            ? classified.Reason : GetAlarmReason(data));
                                    alarmVacuumCause = customRule != null
                                        ? false : classified.VacuumCause;
                                }
                                _lastAlarmStates[deviceId - 1] = isAlarm;
                            }
                            if (alarmEdge)
                            {
                                // 【大扫荡】本轮 data 透传：报警行压力/电流记触发当轮现值，
                                // 以前读缓存旧值差一拍，快变漏气场景误导漏率分析。
                                prevResult = HandleAlarm(deviceId, alarmReason,
                                    productRelated: true, vacuumCause: alarmVacuumCause,
                                    currentData: data);
                            }
                        }
                    }

                    if (isAlarm)
                    {
                        data.Status = DeviceStatus.Fault;
                        if (!string.IsNullOrEmpty(prevResult))
                        {
                            data.LastTestResult = prevResult;
                        }
                    }
                    else if (isTesting)
                    {
                        data.Status = DeviceStatus.Testing;
                    }
                    else
                    {
                        // 非测试的台：延续完成态/故障态标记；其余情况覆盖读取器对常压
                        // （接近 0kPa）的"压力越限"误判，恢复为空闲。
                        // Fault 也延续（prev.Status==Fault 只有报警/失联写过）：
                        // 否则报警台退出测试后下一轮就被冲成 Idle，面板上故障
                        // "闪一帧"即逝，操作员根本看不到（V1.10 以来的既有瑕疵）。
                        // Fault/Completed/结果标记都持续到人工复位或重新扫码才清除。
                        data.Status = prevCompleted ? DeviceStatus.Completed
                                    : prevFaulted ? DeviceStatus.Fault
                                    : DeviceStatus.Idle;
                        if (!string.IsNullOrEmpty(prevResult))
                        {
                            data.LastTestResult = prevResult;
                        }
                    }

                    // ===== 5) 真空建立确认 + 老化计时 =====
                    if (isTesting && !isAlarm)
                    {
                        ProcessTestingProgress(deviceId, data, pendingCompletions);
                    }
                }

                // ===== 5.5) 到期工位统一下发（批量关阀断电）=====
                // 本轮所有到期的台在这里一次性按寄存器分组下发，再逐台收尾。
                // 【为什么放在循环外】72 台同时到时，逐台写 = 288 个串行 Modbus 请求，
                // 采集周期只有 1 秒 → 那轮采集被拖长、界面刷新滞后。
                // 【中途异常不丢完成】上面的循环若抛异常，本列表不落地 →
                // 这些台的状态机没清，下轮重新判定到期并重新下发（不会漏判完成）。
                CompletePendingDevices(pendingCompletions);

                // ===== 6) 送风机生命周期联动（首台启动 / 末台停止） =====
                UpdateFanLifecycle();

                // ===== 6.5) 倒计时下发（客户 2026-12 需求：面板显示实时倒计时）=====
                // 放在 ProcessTestingProgress 之后算：本轮刚上电/刚到点的台，
                // 阶段与起点已是最新值，倒计时第一帧就对得上（不会先闪一帧旧值）。
                ApplyCountdowns(allData);

                // ===== 7) 批量更新缓存 =====
                lock (_cacheLock)
                {
                    foreach (var data in allData)
                    {
                        // 只收合法编号的数据进缓存（与逐台循环的 id 一致性
                        // 检查呼应）：上报 id 非法的脏数据不许污染缓存，避免按位置读缓存
                        // 的面板/快照拿到错台数据。
                        if (data != null && data.DeviceId >= 1 && data.DeviceId <= _config.TotalBarometers)
                        {
                            _barometerDataCache[data.DeviceId] = data;
                        }
                    }
                }

                // ===== 8) 组装广播数据 =====
                // 读失败的台，用缓存数据并保持 Fault 状态，让面板显示报警而不是停在上次旧值。
                // 【大扫荡】按总数组装（以前按 allData.Length：短数组/超长数组时广播与
                // 面板期望的总数对不上，下游按索引取直接错位）。
                var broadcastData = new BarometerData[_config.TotalBarometers];
                for (int i = 0; i < _config.TotalBarometers; i++)
                {
                    BarometerData fresh = i < allData.Length ? allData[i] : null;
                    if (fresh != null)
                    {
                        broadcastData[i] = fresh;
                    }
                    else
                    {
                        lock (_cacheLock)
                        {
                            if (_barometerDataCache.TryGetValue(i + 1, out BarometerData cached))
                            {
                                broadcastData[i] = cached?.Clone();
                            }
                        }
                    }
                }

                // 触发批量数据更新事件（一次采集只触发一次）
                // 【大扫荡】订阅方异常独立隔离：以前在采集大 try 内，UI 订阅者 bug
                // 被吞且误记成"数据采集失败"，界面失败无声。订阅异常只记订阅的账。
                // 【复查补齐】逐订阅者隔离：多播 Invoke 遇第一个抛异常即中断，
                // 后面的订阅者收不到（坏订阅拖累好订阅）。逐个调、逐个吞。
                var batchHandler = OnBatchDataUpdated;
                if (batchHandler != null)
                {
                    foreach (EventHandler<BarometerData[]> single
                        in batchHandler.GetInvocationList())
                    {
                        try
                        {
                            single(this, broadcastData);
                        }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine(
                                $"[采集] 界面刷新订阅异常（非采集故障）: {ex.Message}");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"数据采集失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 逐台读取进度回调（V1.103）：跑在采集线程（ReadAllData 循环内逐台触发）。
        /// 成功台立即刷新在线时间戳（真实读取时刻，不等整轮结束）；
        /// 首轮首个成功立即广播＋之后每 400ms 广播一次进度，状态栏实时爬数。
        /// 只碰 _stateLock（时间戳/广播节流态），不碰缓存与业务状态：
        /// 失败计数/失联报警仍由主循环统一处理，这里不记、不判，不双记。
        /// </summary>
        /// <param name="deviceId">从 1 起的设备号</param>
        /// <param name="data">本台数据；读失败为 null（直接返回，等主循环记失败）</param>
        private void OnBarometerSingleRead(int deviceId, BarometerData data)
        {
            if (_disposed) return;
            if (data == null || deviceId < 1) return;
            BarometerScanProgressEventArgs args = null;
            lock (_stateLock)
            {
                if (_lastGoodTimes == null || deviceId > _lastGoodTimes.Length) return;
                _lastGoodTimes[deviceId - 1] = DateTime.Now;
                // 广播节流：首轮首个成功立即刷（首屏秒出数）＋之后 400ms 一次；
                // 快轮询（全在线毫秒级）整轮内基本只触发首轮这一次，不刷屏。
                DateTime nowUtc = DateTime.UtcNow;
                bool firstPoll = !_firstPollDone;
                bool fire = false;
                if (firstPoll && !_firstProgressFired)
                {
                    _firstProgressFired = true;
                    _lastProgressFireUtc = nowUtc;
                    fire = true;
                }
                else if ((nowUtc - _lastProgressFireUtc).TotalMilliseconds >= ScanProgressIntervalMs)
                {
                    _lastProgressFireUtc = nowUtc;
                    fire = true;
                }
                if (fire)
                {
                    args = new BarometerScanProgressEventArgs();
                    args.Total = _config.TotalBarometers;
                    args.IsFirstPoll = firstPoll;
                    args.ElapsedMs = _pollStartUtc == DateTime.MinValue
                        ? 0 : (long)(nowUtc - _pollStartUtc).TotalMilliseconds;
                    // 在线数锁内现算（与 GetOnlineCount 同口径，不另调避免锁重入啰嗦）
                    int count = 0;
                    DateTime now = DateTime.Now;
                    for (int i = 0; i < _lastGoodTimes.Length; i++)
                    {
                        double ageSecs = (now - _lastGoodTimes[i]).TotalSeconds;
                        if (ageSecs < 0) ageSecs = 0;
                        if (ageSecs < _onlineFreshnessSeconds) count++;
                    }
                    args.OnlineCount = count;
                }
            }
            // 事件锁外广播（订阅者在后台线程收，UI 侧 BeginInvoke；异常逐个隔离）
            if (args != null) FireScanProgress(args);
        }

        /// <summary>
        /// 广播扫描进度（订阅异常逐个隔离，坏订阅不拖累好订阅，同 OnBatchDataUpdated）。
        /// </summary>
        /// <param name="args">进度参数（调用方已填好，锁外只管广播）</param>
        private void FireScanProgress(BarometerScanProgressEventArgs args)
        {
            var handler = OnScanProgress;
            if (handler == null) return;
            foreach (EventHandler<BarometerScanProgressEventArgs> single in handler.GetInvocationList())
            {
                try
                {
                    single(this, args);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"[采集] 扫描进度订阅异常（非采集故障）: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// 处理测试中的进度（三阶段状态机：抽真空 → 上电老化计时 → 到时完成）
        /// 仅在"测试中且未报警"时由采集循环调用。
        /// 【阶段推进逻辑】（判定函数在 <see cref="AgingSequencer"/>，本方法只负责执行）
        /// - Vacuuming：等「压力到位」且「距开阀 ≥ 延时时间」（两者自然取较晚；
        ///   延时≤0 的台 ShouldPowerOn 短路 true，首轮即上电——正常启动走不到这里，
        ///   只覆盖"启动上电写失败回滚后重试"的路径）；
        ///   压力首次到位时记"真空建立"事件；到位前超时由 IsAlarm 判真空建立失败报警；
        ///   条件满足 → 载台上电 → Aging，老化计时起点 = 此刻。
        /// - Aging：延时=0 的台启动即进 Aging 且确认宽限仍开着，
        ///   压力首次到位时关闭宽限并记"真空建立"事件（之后失压按老化正常报警）；
        ///   到配方定格时长 → 自动完成（下电+关阀+PASS·待取料）。
        /// </summary>
        private void ProcessTestingProgress(int deviceId, BarometerData data,
            List<PendingCompletion> pendingCompletions)
        {
            int idx = deviceId - 1;
            // 越界防火墙：热更窗口数组还是旧长度时直接返回，等重建后下轮再推进。
            lock (_stateLock)
            {
                if (idx < 0 || _sessionThresholdKPa == null || idx >= _sessionThresholdKPa.Length
                    || _testPhases == null || idx >= _testPhases.Length) return;
            }

            // 该台本次任务的定格阈值（启动测试时已从配方/全局配置抄写）
            decimal threshold;
            lock (_stateLock)
            {
                threshold = _sessionThresholdKPa[idx];
            }
            bool inRange = !PressureOutOfRange(data.VacuumPressure, threshold);

            bool powerOnNow = false;   // 锁内决策、锁外执行 IO
            bool completeNow = false;
            bool completeByRule = false;   // 完成表达式触发（与时长到取或，只能提前）

            lock (_stateLock)
            {
                switch (_testPhases[idx])
                {
                    case AgingPhase.Vacuuming:
                    {
                        // ---- 真空到位确认（只记一次"真空建立"事件）----
                        if (_vacuumConfirmTimes[idx] != DateTime.MinValue && inRange)
                        {
                            _vacuumConfirmTimes[idx] = DateTime.MinValue;
                            string vacSn, vacRecipe;
                            GetEventIdentity(deviceId, out vacSn, out vacRecipe);
                            TestEventLogger.Write(_currentLotNumber, deviceId, "真空建立",
                                $"真空已到位: {data.VacuumPressure} kPa（阈值 {threshold} kPa），等待上电",
                                pressureKPa: data.VacuumPressure,
                                currentA: float.IsNaN(data.LoadCurrentA) ? (float?)null : data.LoadCurrentA,
                                sn: vacSn, recipe: vacRecipe, result: "");
                        }

                        // ---- 到位 且 延时时间已到 → 上电进入老化计时 ----
                        if (_vacuumConfirmTimes[idx] == DateTime.MinValue &&
                            AgingSequencer.ShouldPowerOn(inRange, DateTime.Now - _valveOpenTimes[idx],
                                _sessionDelaySecs[idx]))
                        {
                            _testPhases[idx] = AgingPhase.Aging;
                            _testStartTimes[idx] = DateTime.Now;   // 老化计时起点 = 上电时刻
                            powerOnNow = true;
                        }
                        break;
                    }

                    case AgingPhase.Aging:
                    {
                        // ---- 延时=0 启动即进 Aging，确认宽限还开着：
                        // 压力首次到位 = 真空已建立，关闭宽限并记事件，之后失压按老化正常报警。
                        // （延时>0 / SkipVacuum 的台到这里时宽限早已是 MinValue，此分支恒跳过。）
                        if (_vacuumConfirmTimes[idx] != DateTime.MinValue && inRange)
                        {
                            _vacuumConfirmTimes[idx] = DateTime.MinValue;
                            string vacSn, vacRecipe;
                            GetEventIdentity(deviceId, out vacSn, out vacRecipe);
                            TestEventLogger.Write(_currentLotNumber, deviceId, "真空建立",
                                $"真空已到位: {data.VacuumPressure} kPa（阈值 {threshold} kPa），老化计时中",
                                pressureKPa: data.VacuumPressure,
                                currentA: float.IsNaN(data.LoadCurrentA) ? (float?)null : data.LoadCurrentA,
                                sn: vacSn, recipe: vacRecipe, result: "");
                        }

                        // ---- 老化计时到点 → 自动完成 ----
                        // 只举旗不动状态：变迁归 CompleteDeviceInternal（先写后清），
                        // 写失败本台保持在测下轮重试，不"假完成"。
                        if (_testStartTimes[idx] != DateTime.MinValue &&
                            AgingSequencer.ShouldComplete(DateTime.Now - _testStartTimes[idx],
                                _sessionDurationSecs[idx]))
                        {
                            completeNow = true;
                        }
                        break;
                    }
                }
            }

            // 完成表达式 OR（锁外求值：BuildRuleVars 自己取锁，不持锁调）：
            // 未配置/求值错 → false（按内置时长走）；成立 → 提前完成。
            // 只能提前不能拖后——烧屏架少点亮比多点亮安全（过老化+火灾风险），方向是加严。
            if (!completeNow)
            {
                try
                {
                    if (_rules.EvalComplete(BuildRuleVars(deviceId, data, DateTime.Now)))
                    {
                        lock (_stateLock)
                        {
                            // 复查：求值期间状态可能已变（报警/停止），只对仍在 Aging 的台举旗；
                            // 变迁归 CompleteDeviceInternal（先写后清），这里不动状态。
                            if (_testingStates[idx] && _testPhases[idx] == AgingPhase.Aging)
                            {
                                completeNow = true;
                                completeByRule = true;
                            }
                        }
                    }
                }
                catch { /* 求值永不阻断计时 */ }
            }

            // ---- 锁外执行副作用（IO / 日志 / 快照），不持锁做网络通讯 ----
            if (powerOnNow)
            {
                // 载台上电（内部编号 = TotalInputs + TotalBarometers + deviceId）
                // 【大扫荡】写失败回滚：耦合器恰在上电瞬间掉线，以前状态机已进 Aging
                // 开始计时、压力凑巧在阈值内就一路走到 PASS（产品实际没通电=假合格流出）。
                // 现在写失败→阶段滚回 Vacuuming + 记"上电失败"事件，下轮重试。
                // 【V2.1.3】失败判定改用返回值：真实 IO 实现写失败**不抛异常**
                // （只标记断开 + OnError 事件）→ 以前这个 catch 在生产里永不触发，
                // "从未通电的台照样跑满时长判 PASS"。
                bool powerOk = false;
                string powerErr = null;
                try
                {
                    powerOk = _ioController.WriteOutput(_config.TotalInputs + _config.TotalBarometers + deviceId, true);
                }
                catch (Exception ex)
                {
                    powerErr = ex.Message;
                }
                if (!powerOk)
                {
                    string errText = string.IsNullOrEmpty(powerErr) ? "耦合器未连接或读写异常" : powerErr;
                    System.Diagnostics.Debug.WriteLine($"[上电] 台{deviceId}上电下发失败: {errText}");
                    lock (_stateLock)
                    {
                        // 复查：回滚期间若被停止/报警动过，不碰（以最新状态为准）。
                        if (_testingStates[idx] && _testPhases[idx] == AgingPhase.Aging)
                        {
                            _testPhases[idx] = AgingPhase.Vacuuming;
                            _testStartTimes[idx] = DateTime.MinValue;
                        }
                    }
                    string pwSn0, pwRecipe0;
                    GetEventIdentity(deviceId, out pwSn0, out pwRecipe0);
                    TestEventLogger.Write(_currentLotNumber, deviceId, "上电失败",
                        $"载台上电下发失败（{errText}），已退回抽真空等待重试",
                        sn: pwSn0, recipe: pwRecipe0, result: "");
                }
                if (!powerOk) return;
                string durationText = (_sessionDurationSecs[idx] <= 0) ? "不限" : (_sessionDurationSecs[idx] + "秒");
                string pwSn, pwRecipe;
                GetEventIdentity(deviceId, out pwSn, out pwRecipe);
                TestEventLogger.Write(_currentLotNumber, deviceId, "上电",
                    // 延时=0 的台走不到启动双开才到这里——只有"启动上电写失败回滚后重试"
                    // 这一种（ShouldPowerOn 短路 true），文案区分开，免得日志里"真空确认"对不上。
                    (_sessionDelaySecs[idx] <= 0
                        ? $"延时=0 直接上电（重试成功），载台上电开始老化（时长 {durationText}）"
                        : $"真空确认+延时时间到，载台上电开始老化（时长 {durationText}）"),
                    currentA: float.IsNaN(data.LoadCurrentA) ? (float?)null : data.LoadCurrentA,
                    sn: pwSn, recipe: pwRecipe, result: "");
                // 上电=计时起点落定：快照一次（含 Phase=Aging + 上电时刻，
                // 断电续跑就靠这份快照算剩余时长；边沿一次，非每轮写盘）
                SaveSessionSnapshot();
            }

            if (completeNow)
            {
                // 【批量下发】到期的台先登记，不在这里写 IO：
                // 72 台同时到时，逐台"读一次寄存器→改1bit→写一次" = 288 个串行 Modbus 请求，
                // 采集周期只有 1 秒，那一轮会被拖长（界面刷新滞后）。
                // 登记完由本轮末统一按寄存器分组下发（10 个寄存器 = 20 个请求），
                // 写成功才逐台收尾（清状态机/记事件/MES/完成动作）。
                // 【失败口径不变】下发失败的台保持在测、下轮继续尝试完成，绝不"假完成"。
                pendingCompletions.Add(new PendingCompletion
                {
                    DeviceId = deviceId,
                    Data = data,
                    Reason = completeByRule ? "自定义完成条件触发" : "老化时长到"
                });
                return;
            }
        }

        /// <summary>
        /// 本轮到期、等待统一下发 IO 的工位（收集 → 批量写 → 逐台收尾）。
        /// </summary>
        private sealed class PendingCompletion
        {
            /// <summary>工位编号</summary>
            public int DeviceId;
            /// <summary>该台本轮采集数据（收尾时同步修正广播里的状态）</summary>
            public BarometerData Data;
            /// <summary>完成原因（记事件用）</summary>
            public string Reason;
        }

        /// <summary>
        /// 批量下发本轮到期工位的"关真空阀 + 断载台电"，再逐台收尾。
        /// </summary>
        /// <remarks>
        /// 【为什么要批量】逐台写 = 每台 2 个 Modbus 读-改-写 = 4 个往返；
        /// 72 台同时到时 = 288 个串行请求，采集周期只有 1 秒 → 那轮采集被拖长。
        /// 按物理寄存器分组后（每寄存器 16 路）= 10 个寄存器 = 20 个请求。
        /// 【口径不变】仍是"先写后清"：写成功的台才清状态机、才记完成事件；
        /// 写失败的台保持在测、下轮继续尝试（不"假完成"）。
        /// 【失败粒度：批量只是快路径，失败一律退回逐台重试】
        /// 批量写的失败粒度是"按寄存器"（同一寄存器的点共用一次读写），
        /// 理论上一次失败会连累同寄存器内的其它台。这比逐台写"放宽"了语义，
        /// 所以批量失败时对失败点**逐台重试一次**（单点写），
        /// 把最终判定粒度还原成"一台失败不连累别人"。
        /// 代价只出现在异常路径（正常路径 0 额外请求），
        /// 换来的是"批量"这个性能优化不会偷偷放宽任何失败语义。
        /// </remarks>
        /// <summary>
        /// 已被勾选联动通上电、但还没开始老化的工位（点【启动运行】时直接起算烧屏倒计时）。
        /// <para>用途：启动确认框要把"这批台点开始就直接计时"说清楚——
        /// 不说的话操作员会按"到位+延时到才上电"去理解，
        /// 看到台已经在计时却没到延时，以为软件错了。</para>
        /// </summary>
        public int[] GetPrePoweredDeviceIds()
        {
            var list = new List<int>();
            lock (_stateLock)
            {
                if (_prePoweredStates == null) return new int[0];
                int max = Math.Min(_prePoweredStates.Length, _config.TotalBarometers);
                for (int i = 0; i < max; i++)
                {
                    if (_prePoweredStates[i]) list.Add(i + 1);
                }
            }
            return list.ToArray();
        }

        /// <summary>
        /// 批量"关真空阀 + 断载台电"，逐台返回是否**确认写成功**。
        /// <para>【为什么要有这个唯一口】完成路径与停止路径都要"先写后清"
        /// （写成功才清状态机），而"写失败"在真实 IO 实现里**不抛异常**
        /// （ModbusTcpIoController 只标记断开 + OnError 事件，并返回失败标志），
        /// 两处各写一套判定迟早分叉（AGENTS.md：判定口径单一出处）。</para>
        /// <para>【做法】① 按寄存器分组批量写（快路径：72 台 = 20 个请求，而不是 288 个）；
        /// ② 失败点**单点重试一次**（把"按寄存器失败"的粒度还原成"一台失败不连累别人"）；
        /// ③ 仍失败的台 = 硬件状态未变 → 调用方**不得清状态机**（"先写后清"）。</para>
        /// </summary>
        /// <param name="deviceIds">涉及的工位（每台两个点：真空阀、载台电）</param>
        /// <param name="tag">日志标签（"完成"/"停止"），只影响日志文案</param>
        /// <returns>与 deviceIds 一一对应的逐台成功标志（true=阀与电都已确认写成功）</returns>
        private bool[] WriteOffValveAndPower(int[] deviceIds, string tag)
        {
            int n = deviceIds == null ? 0 : deviceIds.Length;
            var result = new bool[n];
            if (n == 0) return result;

            var outputIds = new int[n * 2];
            var states = new bool[n * 2];
            for (int i = 0; i < n; i++)
            {
                outputIds[i * 2] = _config.TotalInputs + deviceIds[i];                              // 真空阀 OFF
                outputIds[i * 2 + 1] = _config.TotalInputs + _config.TotalBarometers + deviceIds[i]; // 载台上电 OFF
                states[i * 2] = false;
                states[i * 2 + 1] = false;
            }

            bool[] pointOk = null;
            try
            {
                pointOk = _ioController.WriteOutputsGrouped(outputIds, states);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[{tag}] 批量下电关阀异常: {ex.Message}");
            }
            if (pointOk == null || pointOk.Length != n * 2)
            {
                // 拿不到逐点结果 = 全部失败（绝不猜成功）
                pointOk = new bool[n * 2];
            }

            for (int i = 0; i < n; i++)
            {
                bool valveOk = pointOk[i * 2];
                bool powerOk = pointOk[i * 2 + 1];
                if (!valveOk)
                {
                    try { valveOk = _ioController.WriteOutput(outputIds[i * 2], false); }
                    catch { valveOk = false; }
                    if (!valveOk)
                        System.Diagnostics.Debug.WriteLine($"[{tag}] 台{deviceIds[i]}关阀重试失败（IO 写失败）");
                }
                if (!powerOk)
                {
                    try { powerOk = _ioController.WriteOutput(outputIds[i * 2 + 1], false); }
                    catch { powerOk = false; }
                    if (!powerOk)
                        System.Diagnostics.Debug.WriteLine($"[{tag}] 台{deviceIds[i]}断电重试失败（IO 写失败）");
                }
                result[i] = valveOk && powerOk;
            }
            return result;
        }

        private void CompletePendingDevices(List<PendingCompletion> pending)
        {
            if (pending == null || pending.Count == 0) return;

            int n = pending.Count;
            var deviceIds = new int[n];
            for (int i = 0; i < n; i++) deviceIds[i] = pending[i].DeviceId;

            // 批量下发 + 失败点单点重试（判定唯一出口：WriteOffValveAndPower）
            bool[] writeOk = WriteOffValveAndPower(deviceIds, "完成");

            for (int i = 0; i < n; i++)
            {
                int deviceId = pending[i].DeviceId;
                bool ok = writeOk != null && writeOk.Length > i && writeOk[i];
                if (!ok)
                {
                    // 写失败：本台保持在测（下轮继续尝试完成），面板继续显示测试中——
                    // "没完成"看得见，比"假完成"安全。
                    string fSn, fRecipe;
                    GetEventIdentity(deviceId, out fSn, out fRecipe);
                    try
                    {
                        TestEventLogger.Write(_currentLotNumber, deviceId, "完成下发失败",
                            "到时下电关阀失败（耦合器读写异常），本台保持在测，下轮继续尝试",
                            sn: fSn, recipe: fRecipe, result: "");
                    }
                    catch { }
                    continue;
                }

                CompleteDeviceFinalize(deviceId, pending[i].Reason);

                // 同步修正本轮广播数据：状态分支在本轮早于完成动作执行，
                // data.Status 还是 Testing；若不改回来，本轮末尾"批量更新缓存"会用
                // Testing 覆盖刚写入缓存的 Completed/判定结果，
                // 导致"已完成·待取料"只存活不到一个采集周期就被冲掉（面板闪一下即逝）。
                if (pending[i].Data != null)
                {
                    pending[i].Data.Status = DeviceStatus.Completed;
                    pending[i].Data.LastTestResult = GetCompletionJudgeResult();
                }
            }
        }

        /// <summary>
        /// 完成单台老化（收尾部分：清状态机 + 记事件 + MES + 完成动作 + 快照）。
        /// </summary>
        /// <remarks>
        /// 【IO 已由 CompletePendingDevices 批量下发成功后才调用本方法】
        /// 本方法不再自己写 IO（写失败的口径上移到批量层：失败的台根本不进本方法，
        /// 保持在测、下轮继续尝试），职责只剩"事实已成立后的收尾"。
        /// 【动作】状态置"已完成·待取料(Completed)" + 结果标 PASS（全程无报警才会走到这里）
        /// → 记日志 → 快照落盘。
        /// 【为什么不回空闲】操作员需要一眼区分"没投料"和"测完该取件"，
        /// 取件后通过人工复位或重新扫码绑定回到空闲。
        /// 【注意】本方法会写日志，必须在 _stateLock 锁外调用。
        /// </remarks>
        /// <param name="deviceId">设备编号</param>
        /// <param name="reason">完成原因描述</param>
        private void CompleteDeviceFinalize(int deviceId, string reason)
        {
            // MES 上报先拍照：时长定格值在下面被清零；
            // SN/配方同口径拍照（GetEventIdentity：定格/现值由开关定），CSV 与 MES 共用。
            int doneDuration = 0;
            string doneSn, doneRecipe;
            lock (_stateLock) { doneDuration = _sessionDurationSecs[deviceId - 1]; }
            GetEventIdentity(deviceId, out doneSn, out doneRecipe);

            _rules.ResetStation(deviceId);   // 清规则持续计时（完成即任务结束，不带到下轮）

            // 清理该台状态机
            lock (_stateLock)
            {
                _testingStates[deviceId - 1] = false;
                _testPhases[deviceId - 1] = AgingPhase.None;
                _vacuumConfirmTimes[deviceId - 1] = DateTime.MinValue;
                _testStartTimes[deviceId - 1] = DateTime.MinValue;
                _valveOpenTimes[deviceId - 1] = DateTime.MinValue;
                _sessionDurationSecs[deviceId - 1] = 0;
                _sessionDelaySecs[deviceId - 1] = 0;
                _sessionThresholdKPa[deviceId - 1] = _config.AlarmPressureThresholdKPa;
                _sessionSn[deviceId - 1] = "";
                _sessionRecipe[deviceId - 1] = "";
                _sessionSkipVacuum[deviceId - 1] = false;   // 【大扫荡】SkipVacuum 定格同步清
                _lossNoted[deviceId - 1] = false;   // 完成即任务结束，清失压保持标记
                _prePoweredStates[deviceId - 1] = false;   // 勾选联动已上电标记同步清（完成即任务结束）
            }

            // 记录完成事件（Q22 策略化：AutoPass=标PASS（现状）；
            // PendingReview=标"待判定"，下料时人工录 PASS/FAIL+不良代码+处置）
            string judgeResult = GetCompletionJudgeResult();
            TestEventLogger.Write(_currentLotNumber, deviceId, "完成",
                $"{reason}·待取料({judgeResult})", currentA: GetDeviceLastCurrent(deviceId),
                sn: doneSn, recipe: doneRecipe, result: judgeResult);

            // 缓存置为"已完成·待取料"+ 判定结果（不覆盖 Fault——报警台的结果另行标记）
            lock (_cacheLock)
            {
                if (_barometerDataCache.TryGetValue(deviceId, out BarometerData cached) && cached != null
                    && cached.Status != DeviceStatus.Fault)
                {
                    cached.Status = DeviceStatus.Completed;
                    cached.LastTestResult = judgeResult;
                }
            }

            // MES 上报：完成事件（触发器 Complete）
            try
            {
                var doneFields = MesCommonFields(deviceId);
                doneFields["event"] = "Complete";
                doneFields["sn"] = doneSn;
                doneFields["recipe"] = doneRecipe;
                doneFields["result"] = judgeResult;
                doneFields["duration"] = doneDuration.ToString();
                doneFields["detail"] = reason;
                _mes.Report("Complete", doneFields);
            }
            catch { /* 上报永不阻断完成 */ }

            // 完成动作策略（Q6/Q15）：蜂鸣提醒 / 破空泄压
            // - Beep：PC 蜂鸣一声（无硬件要求；无音频设备时静默跳过，不抛异常）；
            // - Vent：开破空阀泄压（关阀≠泄压，残压还在徒手可能拿不下）。
            //   点位未配置（VentValveDoPoint=0）只记日志跳过——绝不写坏未知通道。
            try
            {
                CompletionAction action = _config.CompletionAction;
                if (action == CompletionAction.PowerOffAndBeep
                    || action == CompletionAction.PowerOffVentAndBeep)
                {
                    try { Console.Beep(880, 400); }
                    catch { /* 无音频设备时静默跳过 */ }
                }
            // 开关未开（VentValveEnabled=false，本机无阀）同样只记日志跳过：
            // 保存时校验已拦泄压组合，这里是纵深防御（老 Policy.json 残留泄压动作也不写 DO）。
                if (action == CompletionAction.PowerOffAndVent
                    || action == CompletionAction.PowerOffVentAndBeep)
                {
                    if (_config.VentValveEnabled && _config.VentValveDoPoint > 0)
                    {
                        _ioController.WriteOutput(_config.VentValveDoPoint, true);
                        TestEventLogger.Write(_currentLotNumber, deviceId, "破空泄压",
                            $"已开启破空阀（DO内部编号 {_config.VentValveDoPoint}），取料后复位/启动自动关闭",
                            sn: doneSn, recipe: doneRecipe, result: "");
                    }
                    else
                    {
                        TestEventLogger.Write(_currentLotNumber, deviceId, "破空泄压",
                            "完成动作要求泄压但本机未装破空阀或未配点位（VentValveEnabled=false 或 VentValveDoPoint=0），已跳过泄压只下电",
                            sn: doneSn, recipe: doneRecipe, result: "");
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[完成动作] 蜂鸣/泄压执行失败: {ex.Message}");
            }

            // 完成 = 该台报警提醒解除（若此前是 KeepRunning 失压，任务已结束不再响；
            // 其它仍在报警的台不受影响）
            RaiseAlarmCleared(new[] { deviceId });

            // 在测任务清单变化 → 快照落盘
            SaveSessionSnapshot();
        }

        /// <summary>
        /// 本次完成的判定结果（Q22 策略）：
        /// AutoPass → "PASS"（现状）；PendingReview → "待判定"（下料人工录）。
        /// </summary>
        private string GetCompletionJudgeResult()
        {
            return _config.CompletionJudgePolicy == CompletionJudgePolicy.PendingReview
                ? "待判定" : "PASS";
        }

        /// <summary>
        /// 报警联动（关阀 + 断电 + 记日志 + 结果标记）
        /// 【设计说明】
        /// - 只在进入报警的边沿触发一次（调用方保证）
        /// - 报警后不自动恢复，需要人工复位（ResetDevices）后再重新测试
        /// productRelated 决定结果口径：
        /// - true  = 产品相关（压力越限/真空建立失败/DI 触点）→ LastTestResult="FAIL"；
        /// - false = 设备异常（气压表通讯失联）→ LastTestResult="设备异常"，不判产品不合格，
        ///   避免设备问题拉低产品直通率、冤枉良品。
        /// </summary>
        /// <param name="deviceId">设备编号</param>
        /// <param name="reason">报警原因描述</param>
        /// <param name="productRelated">是否产品相关的报警（决定 FAIL 口径）</param>
        /// <param name="vacuumCause">是否为真空类原因（压力越限/真空建立失败）：
        /// 真空类才受 VacuumFailKind 策略影响（Q19）；DI 触点传 false，永远 FAIL</param>
        /// <param name="currentData">本轮采集数据（有则报警行记当轮现值；null=读缓存旧值，
        /// 如通讯失联分支本就没有新数据）</param>
        /// <returns>写入缓存的结果标记（FAIL / 装夹异常 / 设备异常，调用方同步给本轮广播数据）</returns>
        private string HandleAlarm(int deviceId, string reason, bool productRelated, bool vacuumCause,
            BarometerData currentData = null)
        {
            int valveOutputId = _config.TotalInputs + deviceId;
            int carrierOutputId = _config.TotalInputs + _config.TotalBarometers + deviceId;

            // 报警联动动作：
            // - 关真空阀（防止继续抽真空/泄漏等异常扩大）
            // - 断载台上电（保护被测件/治具）
            // 【大扫荡】IO 写包 try/catch：耦合器抖动瞬间抛异常不能冲掉整轮采集，
            // 更不能让"软件以为关了、硬件其实还开着"无声分叉（失败记事件+后台重连兜底）。
            // 【V2.1.3】写失败判定改用返回值：真实 IO 实现写失败**不抛异常**（只标记断开+OnError），
            // 以前只靠 catch → 生产里这条"失败记事件"永远不触发 → 硬件带电却无任何痕迹。
            string alarmIoError = null;
            try
            {
                bool valveOk = _ioController.WriteOutput(valveOutputId, false);
                bool carrierOk = _ioController.WriteOutput(carrierOutputId, false);
                if (!valveOk || !carrierOk)
                {
                    alarmIoError = $"关阀={(valveOk ? "成功" : "失败")}、断电={(carrierOk ? "成功" : "失败")}";
                }
            }
            catch (Exception ex)
            {
                alarmIoError = ex.Message;
            }
            if (!string.IsNullOrEmpty(alarmIoError))
            {
                System.Diagnostics.Debug.WriteLine($"[报警联动] 台{deviceId}关阀断电失败: {alarmIoError}");
                TestEventLogger.Write(_currentLotNumber, deviceId, "报警联动失败",
                    $"关阀断电下发失败（{alarmIoError}），后台重连后仍开着就是隐患，请检查耦合器",
                    sn: "", recipe: "", result: "");
            }

            // 身份先拍照：下面清掉快照，CSV 与 MES 共用同一份（定格/现值由开关定）
            string almSn, almRecipe;
            GetEventIdentity(deviceId, out almSn, out almRecipe);

            // 清理该台状态机（退出测试）
            lock (_stateLock)
            {
                _testingStates[deviceId - 1] = false;
                _testPhases[deviceId - 1] = AgingPhase.None;
                _vacuumConfirmTimes[deviceId - 1] = DateTime.MinValue;
                _testStartTimes[deviceId - 1] = DateTime.MinValue;
                _valveOpenTimes[deviceId - 1] = DateTime.MinValue;
                _sessionDurationSecs[deviceId - 1] = 0;
                _sessionDelaySecs[deviceId - 1] = 0;
                _sessionThresholdKPa[deviceId - 1] = _config.AlarmPressureThresholdKPa;
                _sessionSn[deviceId - 1] = "";
                _sessionRecipe[deviceId - 1] = "";
                    _sessionSkipVacuum[deviceId - 1] = false;   // 【大扫荡】SkipVacuum 定格同步清
                    _prePoweredStates[deviceId - 1] = false;   // 勾选联动已上电标记同步清（报警即任务结束）
            }
            _rules.ResetStation(deviceId);   // 清规则持续计时（报警即任务结束，不带到下次启动）

            // 结果标记（Q19 策略化：真空类报警按 VacuumFailKind 记 FAIL/装夹异常；
            // 缺省 ProductFail 时与原来逐字一致；DI 与失联口径不受策略影响）
            string result = AgingSequencer.MapAlarmResult(
                productRelated, vacuumCause, _config.VacuumFailKind);

            // 记录报警事件（供追溯；压力值用于漏气分析；电流值用于负载分析，无表记空）
            // 【大扫荡】有本轮数据用现值（触发值），没有才回退缓存旧值。
            decimal? almPressure = (currentData != null)
                ? (decimal?)currentData.VacuumPressure : GetDeviceLastPressure(deviceId);
            float? almCurrent = (currentData != null)
                ? (float.IsNaN(currentData.LoadCurrentA) ? (float?)null : currentData.LoadCurrentA)
                : GetDeviceLastCurrent(deviceId);
            TestEventLogger.Write(_currentLotNumber, deviceId, $"报警({result})", reason,
                pressureKPa: almPressure, currentA: almCurrent,
                sn: almSn, recipe: almRecipe, result: result);

            // 缓存里标结果（Status 由调用方置 Fault）
            lock (_cacheLock)
            {
                if (_barometerDataCache.TryGetValue(deviceId, out BarometerData cached) && cached != null)
                {
                    cached.LastTestResult = result;
                }
            }

            // MES 上报：报警事件（触发器 Alarm；含压力值供 MES 侧漏气分析）
            try
            {
                var almFields = MesCommonFields(deviceId);
                almFields["event"] = "Alarm";
                almFields["sn"] = almSn;
                almFields["recipe"] = almRecipe;
                almFields["result"] = result;
                almFields["detail"] = reason;
                almFields["pressure"] = almPressure.HasValue ? almPressure.Value.ToString() : "";
                _mes.Report("Alarm", almFields);
            }
            catch { /* 上报永不阻断报警 */ }

            // 在测任务清单变化 → 快照落盘
            SaveSessionSnapshot();

            // 真空类报警 → 蜂鸣提醒（只报真空类；DI/失联/自定义规则不走本事件）。
            // 放在所有落盘/日志之后：订阅者（UI）出问题也不能影响报警记账。
            if (vacuumCause)
            {
                RaiseVacuumAlarm(deviceId, reason, false);
            }

            return result;
        }

        /// <summary>
        /// 获取某台最近一次的压力值（用于报警日志），无缓存返回 null
        /// </summary>
        private decimal? GetDeviceLastPressure(int deviceId)
        {
            lock (_cacheLock)
            {
                if (_barometerDataCache.TryGetValue(deviceId, out BarometerData cached) && cached != null)
                {
                    return cached.VacuumPressure;
                }
            }
            return null;
        }

        /// <summary>
        /// 获取某台最近一次的电流值（用于报警/完成日志；无缓存或无数据返回 null，
        /// CSV 记空。NaN 在这里转 null——CSV 里不写"NaN"字样，见 TestEventLogger 注释）。
        /// </summary>
        private float? GetDeviceLastCurrent(int deviceId)
        {
            lock (_cacheLock)
            {
                if (_barometerDataCache.TryGetValue(deviceId, out BarometerData cached) && cached != null
                    && !float.IsNaN(cached.LoadCurrentA))
                {
                    return cached.LoadCurrentA;
                }
            }
            return null;
        }

        /// <summary>
        /// 压力是否越限（失压 / 超抽）
        /// 【判定规则】（单位 kPa，与气压表读数一致，V1.19.9 由 Pa 改为 kPa）
        /// - AlarmWhenPressureHigherThanThreshold=true（默认）：压力 > 阈值 → 报警
        ///   真空压力为负，数值越大（越接近 0）真空越差，触发失压报警
        /// - false：压力 &lt; 阈值 → 报警（扩展用）
        /// 阈值由调用方传入：测试中的台用"定格的本次任务阈值"
        /// （配方负压值优先、全局兜底），使不同产品可按各自工艺要求判定。
        /// </summary>
        private bool PressureOutOfRange(decimal pressureKPa, decimal thresholdKPa)
        {
            // 判定口径收拢进 AgingSequencer.IsPressureOutOfRange，
            // 本方法只剩"取配置方向与总开关后转调"（总开关关闭恒不越限，见 PressureAlarmEnabled）。
            return AgingSequencer.IsPressureOutOfRange(
                pressureKPa, thresholdKPa, _config.AlarmWhenPressureHigherThanThreshold,
                _config.PressureAlarmEnabled);
        }

        /// <summary>
        /// 报警分类结果（Q19/Q11 策略化的前置：先分清"真空类"还是"设备类"，
        /// 策略才知道该不该插手）。
        /// - 真空类（压力越限 / 真空建立失败）→ Q19 责任策略、Q11 失压策略可干预；
        /// - 非真空类（通讯失联 / DI 触点）→ 策略不碰：失联永远"设备异常"，
        ///   DI 触点是仪表硬件判的永远 FAIL（沿用 V1.59 口径）。
        /// </summary>
        private struct AlarmClassification
        {
            public bool IsAlarm;
            public bool ProductRelated;
            public bool VacuumCause;
            /// <summary>
            /// 人话原因（【大扫荡】以前真空建立超时也写"压力越限"，现场按越限查方向跑偏；
            /// 现在超时/越限/DI 各说各的，边沿日志直接用它）。
            /// </summary>
            public string Reason;
        }

        /// <summary>
        /// 综合报警分类（IsAlarm 的"带原因版"；IsAlarm 转调本方法，
        /// 判定口径只有一份，行为与原来逐字一致）。
        /// </summary>
        private AlarmClassification ClassifyAlarm(BarometerData data)
        {
            var none = new AlarmClassification { IsAlarm = false };
            // 最高级静默（MuteAllAlarms）：压住本函数全部三条分支（建立超时/越限/DI），
            // 空数据也一并压住（失联走下面 CollectData 空分支，同样被压，见该处）。
            if (AgingSequencer.ShouldSuppressAlarm(_config.MuteAllAlarms)) return none;
            if (data == null) return new AlarmClassification { IsAlarm = true }; // 空数据视为异常

            int idx = data.DeviceId - 1;

            // 读取测试状态与该台的定格阈值（与原 IsAlarm 同口径）
            bool isTesting = false;
            bool inConfirmWindow = false;
            bool skipVacuum = false;
            DateTime valveOpenTime = DateTime.MinValue;
            decimal threshold;
            lock (_stateLock)
            {
                isTesting = (idx >= 0 && idx < _testingStates.Length) && _testingStates[idx];
                threshold = (idx >= 0 && idx < _sessionThresholdKPa.Length)
                    ? _sessionThresholdKPa[idx] : _config.AlarmPressureThresholdKPa;
                // 未在测试的台没有定格任务，用全局阈值兜底
                if (!isTesting && (idx < 0 || idx >= _testPhases.Length || _testPhases[idx] == AgingPhase.None))
                {
                    threshold = _config.AlarmPressureThresholdKPa;
                }
                if (isTesting)
                {
                    inConfirmWindow = (idx >= 0 && idx < _vacuumConfirmTimes.Length)
                        && (_vacuumConfirmTimes[idx] != DateTime.MinValue);
                    valveOpenTime = (idx >= 0 && idx < _valveOpenTimes.Length)
                        ? _valveOpenTimes[idx] : DateTime.MinValue;
                    // 【大扫荡】SkipVacuum 用启动定格：以前活读配置，运行中翻开关/
                    // 切项目，在跑 Aging 台的保护当场加/卸。
                    skipVacuum = (idx >= 0 && idx < _sessionSkipVacuum.Length)
                        && _sessionSkipVacuum[idx];
                }
            }

            // 压力越限判断（按该台的有效阈值）
            bool pressureAlarm = PressureOutOfRange(data.VacuumPressure, threshold);

            // 跳过抽真空 = 无真空治具（机械夹具）：没真空就没压力信号，
            // 压力越限恒为"误报"，直接豁免（DI 触点/失联不受影响，照常报警）。
            // 配错在真空架上开本开关 = 真空保护全丢，启动日志已大写警告，责任在配置不在代码。
            if (skipVacuum) pressureAlarm = false;

            // ===== 真空确认宽限窗口 =====
            if (isTesting && inConfirmWindow)
            {
                // 【注意传参语义】pressureAlarm=true 表示"越限"="尚未到位"，
                // 而 IsVacuumBuildFailed 的首参要的是"是否已到位"，必须取反传入。
                if (AgingSequencer.IsVacuumBuildFailed(!pressureAlarm,
                    DateTime.Now - valveOpenTime, _config.VacuumConfirmTimeoutMs))
                {
                    return new AlarmClassification
                    {
                        IsAlarm = true,
                        ProductRelated = true,
                        VacuumCause = true,
                        Reason = $"真空建立超时：开阀后宽限内压力未到位" +
                            $"（当前 {data.VacuumPressure} kPa，阈值 {threshold} kPa）"
                    };
                }
                return none;    // 窗口内：暂不报警（压力到位后由 ProcessTestingProgress 推进）
            }

            // 1) 压力越限 → 真空类（本函数只被采集循环对"测试中"的台调用，
            //    未测试的台走不到这里——见 CollectData 的 isTesting 门控）。
            if (pressureAlarm)
            {
                return new AlarmClassification
                {
                    IsAlarm = true,
                    ProductRelated = true,
                    VacuumCause = true,
                    Reason = $"真空压力越限: {data.VacuumPressure} kPa（阈值 {threshold} kPa）"
                };
            }

            // 2) DI 报警触点 → 产品相关但【非真空类】（Q19 策略不改它，永远 FAIL）
            if (_config.UseDiAlarmContact &&
                data.InputStatus != null && data.InputStatus.Length >= 1 &&
                data.InputStatus[0])
            {
                return new AlarmClassification
                {
                    IsAlarm = true,
                    ProductRelated = true,
                    VacuumCause = false,
                    Reason = "DI 报警触点触发"
                };
            }

            return none;
        }

        /// <summary>
        /// 综合报警判定（）
        /// 报警来源与责任归属（决定 LastTestResult 的 FAIL 口径）：
        /// 1) 压力越限（失压 / 超抽）——【产品相关】漏气/没放好 → FAIL
        /// 2) 真空建立超时：抽真空阶段宽限窗口内压力始终未到位——【产品相关】→ FAIL
        /// 3) （可选，配置 UseDiAlarmContact）气压表硬件报警触点——【产品相关】→ FAIL
        /// （通讯失联报警在 CollectData 的 data==null 分支处理，属【设备异常】不判产品 FAIL）
        /// 【真空确认宽限说明】
        /// 刚开阀时压力还接近常压，处于"越限"状态是正常的（真空需要时间建立）。
        /// 所以在确认窗口内不按压力报警；超时还没建立才报警。
        /// 本方法只剩"转调 ClassifyAlarm 取是否报警"（行为逐字一致）；
        /// 需要原因的调用方（CollectData 边沿/失压策略）直接调 ClassifyAlarm。
        /// </summary>
        private bool IsAlarm(BarometerData data)
        {
            return ClassifyAlarm(data).IsAlarm;
        }

        /// <summary>
        /// 生成报警原因描述（用于日志 / 显示）
        /// 阈值取该台的定格值（配方优先），与实际判定一致便于现场对数
        /// </summary>
        private string GetAlarmReason(BarometerData data)
        {
            if (data == null) return "通讯故障";
            decimal threshold = _config.AlarmPressureThresholdKPa;
            int idx = data.DeviceId - 1;
            lock (_stateLock)
            {
                // 测试中的台用定格任务阈值；否则用全局兜底
                if (idx >= 0 && idx < _sessionThresholdKPa.Length && _testingStates[idx])
                {
                    threshold = _sessionThresholdKPa[idx];
                }
            }
            return $"真空压力越限: {data.VacuumPressure} kPa（阈值 {threshold} kPa）";
        }

        /// <summary>
        /// 释放资源
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// 释放资源的实际实现
        /// 补上送风机的退订 / 断开 / 定时器释放（均 null 判空）
        /// </summary>
        protected virtual void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                _disposed = true;

                if (disposing)
                {
                    try { Stop(); }
                    catch (Exception ex)
                    {
                        // 【大扫荡】Stop 抛异常不能冲出 Dispose（以前 Disconnect 一抛，
                        // 后面定时器/MES 全漏放，句柄泄漏）。
                        System.Diagnostics.Debug.WriteLine($"[释放] Stop 异常: {ex.Message}");
                    }

                    // 取消事件订阅（避免内存泄漏）
                    _barometerReader.OnError -= BarometerReader_OnError;
                    // 逐台进度回调摘掉（V1.103）：在途轮询的回调靠 _disposed 自拦，
                    // 这里再摘一次防释放后新轮询被误触发（Stop 已停定时器，双保险）。
                    try { _barometerReader.SingleReadCallback = null; } catch { }
                    _ioController.OnError -= IoController_OnError;
                    if (_fanController != null)
                    {
                        _fanController.OnError -= FanController_OnError;
                        _fanController.Disconnect();
                    }
                    // 【大扫荡】持句柄的真实控制器必须 Dispose（以前只 Disconnect：
                    // 串口/TCP 句柄靠终结器回收，主窗热重建/反复启停即泄漏；
                    // _powerMeter 早就放了，唯独这两大件漏了）。
                    var baroDisp = _barometerReader as IDisposable;
                    if (baroDisp != null)
                    {
                        try { baroDisp.Dispose(); } catch { }
                    }
                    var ioDisp = _ioController as IDisposable;
                    if (ioDisp != null)
                    {
                        try { ioDisp.Dispose(); } catch { }
                    }
                    if (_powerMeter != null)
                    {
                        _powerMeter.OnError -= PowerMeter_OnError;
                        _powerMeter.Disconnect();
                        _powerMeter.Dispose();
                    }

                    // 释放定时器
                    _collectTimer?.Dispose();
                    _fanTimer?.Stop();
                    _fanTimer?.Dispose();
                    _quickTrackTimer?.Stop();
                    _quickTrackTimer?.Dispose();

                    // 停 MES 后台发送线程（最多等2秒，不拖退出）
                    if (_mes != null) { try { _mes.Dispose(); } catch { } }
                }
            }
        }
    }
}
