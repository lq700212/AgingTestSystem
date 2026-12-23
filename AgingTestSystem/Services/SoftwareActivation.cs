using System;
using Kaleidoscope.Security;
using LicenseState = Kaleidoscope.Security.LicenseState;

namespace AgingTestSystem.Services
{
    /// <summary>
    /// 软件授权宿主接线层（AgingTestSystem ⇄ Kaleidoscope.Security 唯一接入口）。
    ///
    /// 【职责】授权判定/验签/设备指纹/防回拨水位全部在通讯子模块
    /// ThirdParty/kaleidoscope（V2.10.10 起核心逻辑下沉原生 KxSecurityNative.dll），
    /// 本类只做三件事：
    ///   ① 把宿主侧才有的覆盖点一次性注入子模块（产品 ID / 注册表根）——只有这里允许
    ///      出现 LicenseGate 覆盖点赋值。子模块缺省是 HJVision 口径（0xFFFF），
    ///      不经 Setup 直接用会把本产品的激活码判成别家产品；
    ///   ② 提供宿主侧 UI 文案（激活窗状态行/顶栏短文案/详情）与状态边沿事件
    ///      （子模块 Refresh 无事件，宿主在唯一的 Refresh 口包一层差分触发）；
    ///   ③ 给激活窗/主窗/测试提供统一 API（设备码、激活、巡检、权限恢复判定）。
    ///
    /// 【产品身份】产品 ID = 0x4154（ASCII 'A''T'），设备码前缀 AGING，
    /// 展示名 AgingTestSystem；该登记同时存在于 native 源码
    /// native/KxSecurityNative/src/kx_security.cpp 的产品表里（KxLicGetDeviceCodePrefix /
    /// KxLicGetProductName / 设备码校验 / 激活错误文案全部按它走）。
    ///
    /// 【落盘口径（与 kaleidoscope 统一）】
    ///   · 授权记录 + 水位 ini：exe\MainSetting\LicenseState.ini（子模块缺省路径，
    ///     运行时商业数据，.gitignore 排除）；换机/清目录后重新激活一次即可；
    ///   · 防回拨水位：LicenseState.ini [License]/WaterMark + HKCU\Software\AgingTestSystem\License
    ///     + 下限 max(BuiltOnOverride="2026-11-04 00:00", exe 文件时间)；
    ///   · 挑战值按指纹 + 30 天档确定性派生（同档内设备码恒定，永久↔限时换码直接粘贴
    ///     新码即生效，跨档后旧码自动失配）。
    ///
    /// 【原生 DLL 依赖】KxSecurityNative.dll 必须与 exe 同目录（csproj Content 随
    /// $(Configuration) 从 native/KxSecurityNative/bin/<配置>/ 拷贝）；缺 DLL 时原生核
    /// 加载失败 → 从严按未激活锁定（LoadError 进 LastReason），绝不异常放行。
    ///
    /// 【怎么改】判定/激活/指纹逻辑一律改 native 源码或子模块薄封装，本文件只许改
    /// 文案与接线，禁止在此另写一套判定；新增/改产品身份要同步 native 产品表。
    ///
    /// 【线程】Setup/Refresh/TryActivate 只在 UI 线程调；StateChanged 在 Refresh 调用线程
    /// 触发，订阅方只刷新 UI 文案/记日志，禁止在回调里再调 Refresh（本类已做单层防重入）。
    /// </summary>
    public static class SoftwareActivation
    {
        /// <summary>产品 ID：AgingTestSystem（ASCII 'A''T'，与库产品表 / native 产品表同源）。</summary>
        public const ushort ProductId = LicenseCodec.ProductAgingTestSystem;

        /// <summary>产品展示名（与 native ProductName 表一致）。</summary>
        public const string ProductName = "AgingTestSystem";

        /// <summary>设备码前缀（与库产品表 / native DevicePrefix 表同源）。</summary>
        public const string DeviceCodePrefix = LicenseCodec.DeviceCodePrefixAging;

        /// <summary>注册表防回拨水位根（HKCU，与其它产品共机互不踩值）。</summary>
        public const string RegRoot = @"Software\AgingTestSystem\License";

        // ════════════════ 覆盖点注入（幂等） ════════════════

        private static bool _wired;

        /// <summary>
        /// 注入子模块覆盖点（幂等：重复调用零副作用）。
        /// 主窗启动最早调用；测试可在 Setup 之后改 LicenseGate 覆盖点做隔离
        /// （_wired 已置位，后续 Refresh 不会再冲掉测试覆盖点）。
        /// 必须先于首次 Refresh——产品 ID 晚了会把本产品码判成别家产品。
        /// </summary>
        public static void Setup()
        {
            if (_wired) return;
            _wired = true;

            // 产品隔离：payload [14..15] 产品 ID 必须等于它（AgingTestSystem=0x4154）。
            // 所有产品共用同一把 ECDsa 私钥，没这个覆盖 = 别家产品的码也能激活本软件。
            LicenseGate.HostProductId = ProductId;

            // 注册表水位根：本项目独立口径（与 kaleidoscope/HJVision 等共机互不踩值）。
            LicenseGate.RegRootOverride = RegRoot;

            // 状态文件走子模块缺省 exe\MainSetting\LicenseState.ini，故意不设
            // StateIniPathOverride——缺省即我们想要的。
            // BuiltOnOverride 用子模块缺省 "2026-11-04 00:00"（与 exe 修改时间取大做下限）。
        }

        // ════════════════ 主门禁转发 ════════════════

        /// <summary>生产放行唯一口（试用/永久=true，其余 false；原生核综合判定）。</summary>
        public static bool IsProductionAllowed
        {
            get
            {
                Setup();
                return LicenseGate.IsProductionAllowed();
            }
        }

        /// <summary>当前授权状态（Refresh 重算；启动门禁/巡检/UI 文案消费）。</summary>
        public static LicenseState CurrentState
        {
            get { return LicenseGate.CurrentState; }
        }

        /// <summary>最近一次 Refresh 的补充原因（巡检失效弹窗/激活窗详情展示用）。</summary>
        public static string LastReason
        {
            get { return LicenseGate.LastReason; }
        }

        /// <summary>试用到期日（State=Trial 时有意义）。</summary>
        public static DateTime TrialExpiry
        {
            get { return LicenseGate.TrialExpiry; }
        }

        /// <summary>
        /// 重算授权状态（启动/激活成功后/每小时巡检的唯一入口——必须经本类，
        /// 因为宿主侧 StateChanged 边沿在本方法内差分产生；绕过本类直调子模块
        /// Refresh 会导致订阅方漏刷文案）。
        /// </summary>
        public static void Refresh()
        {
            Setup();
            LicenseGate.Refresh();
            PublishStateEdge();
        }

        /// <summary>后台预热指纹（激活窗/Refresh 首调前的可选优化——WMI 采集几百毫秒）。</summary>
        public static void Warmup()
        {
            Setup();
            LicenseGate.Warmup();
        }

        /// <summary>清空授权记录（设备指纹不符时的自愈入口——重新激活即可覆盖）。</summary>
        public static void ClearActivation()
        {
            Setup();
            LicenseGate.ClearActivation();
        }

        /// <summary>本机 CPU 序列号（激活窗"设备ID"展示；失败返回空串，不抛）。</summary>
        public static string GetCpuSerialNumber()
        {
            Setup();
            return LicenseGate.GetCpuSerialNumber() ?? "";
        }

        // ════════════════ 宿主边沿事件（子模块无事件，宿主差分补） ════════════════

        private static LicenseState? _lastSeen;
        private static bool _publishing;

        /// <summary>
        /// 授权状态边沿（前态→新态）。触发点：Refresh（启动门禁/巡检/激活成功）、
        /// TryActivate 收口——每次状态真的变了才触发，巡检同值不刷（防界面抖动）。
        /// 订阅方约定：只刷新 UI 文案 + 记一行操作日志，禁止回调 Refresh（重入）。
        /// </summary>
        public static event Action<LicenseState, LicenseState> StateChanged;

        /// <summary>差分上报：状态与上次不同才发事件（进程内首次 Refresh 也算边沿）。</summary>
        private static void PublishStateEdge()
        {
            if (_publishing) return;   // 订阅方重入 Refresh 时兜底——不递归
            LicenseState now = LicenseGate.CurrentState;
            if (now == _lastSeen) return;
            LicenseState old = _lastSeen ?? now;
            _lastSeen = now;
            _publishing = true;
            try
            {
                Action<LicenseState, LicenseState> handler = StateChanged;
                if (handler != null) handler(old, now);
            }
            finally { _publishing = false; }
        }

        // ════════════════ 设备码 / 激活（激活窗链） ════════════════

        /// <summary>
        /// 生成激活窗展示的设备码（"AGING-指纹-挑战-校验位"）。返回 false = 指纹采集
        /// 失败（error 带原因）——激活窗必须显示错误而不是空设备码。
        /// 挑战值用当前 era 档（30 天档内恒定——重开窗/换码不重签口径的根据）。
        /// </summary>
        public static bool TryBuildDeviceCode(out string deviceCode, out string error)
        {
            Setup();
            deviceCode = "";
            error = null;
            string fp8;
            if (!LicenseGate.TryGetFingerprint(out fp8, out error))
            {
                if (string.IsNullOrEmpty(error)) error = "设备指纹采集失败";
                return false;
            }
            string challenge = LicenseGate.NewChallenge();
            if (string.IsNullOrEmpty(challenge))
            {
                error = "无法获取设备挑战值，请稍后重试";
                return false;
            }
            try
            {
                deviceCode = LicenseCodec.BuildDeviceCode(ProductId, fp8, challenge);
            }
            catch (Exception ex)
            {
                // 原生核未加载/产品未登记时 BuildDeviceCode 会抛参数异常：转成激活窗可显示的错误
                error = ex.Message;
                return false;
            }
            return true;
        }

        /// <summary>
        /// 尝试激活（验签→产品隔离→指纹比对→era 挑战比对→写 ini→Refresh）。
        /// 返回 null=成功；非 null=失败原因（中文，直接展示给激活窗）。
        /// 挑战值取当前档（与激活窗打开时设备码内嵌的挑战值同源；跨档旧码自动拦）。
        /// 换码切换（永久↔限时）同链路覆盖落盘，Refresh 后即刻热生效。
        /// </summary>
        public static string TryActivate(string codeText)
        {
            Setup();
            string challenge = LicenseGate.NewChallenge();
            if (string.IsNullOrEmpty(challenge))
                return "无法获取设备挑战值，请稍后重试";

            string error = LicenseGate.TryActivate(codeText, challenge);
            if (error != null) return error;

            // 子模块 TryActivate 内部 Refresh 过但绕过了宿主差分——这里补发边沿
            //（界面/日志跟着即时刷新；同值时 PublishStateEdge 自动跳过）。
            PublishStateEdge();
            return null;
        }

        /// <summary>
        /// 付费后是否应恢复用户权限入口（纯函数，可单测）。
        /// 只有永久/试用中算有效授权（未激活/过期/指纹不符一律不恢复），
        /// 激活窗关闭后主窗重查与巡检共用这一处判定。
        /// </summary>
        public static bool ShouldRestoreUserPermission(LicenseState state)
        {
            return state == LicenseState.Permanent || state == LicenseState.Trial;
        }

        // ════════════════ UI 文案 ════════════════

        /// <summary>激活窗状态行文案（含剩余天数与到期日）。</summary>
        public static string StateText()
        {
            switch (LicenseGate.CurrentState)
            {
                case LicenseState.Permanent: return "激活状态：永久使用";
                case LicenseState.Trial:
                    return "激活状态：试用中，剩余 "
                        + Math.Max(0, (TrialExpiry.Date - DateTime.Now.Date).Days)
                        + " 天，到期 " + TrialExpiry.ToString("yyyy-MM-dd");
                case LicenseState.Expired: return "激活状态：软件已过期";
                case LicenseState.FingerprintError: return "激活状态：设备指纹不符，请联系厂商";
                default: return "激活状态：未激活";
            }
        }

        /// <summary>顶栏短文案（永久 / 试用剩 N 天 / 未激活 / 已过期 / 指纹不符）。</summary>
        public static string ShortStatusText()
        {
            switch (LicenseGate.CurrentState)
            {
                case LicenseState.Permanent: return "授权：永久";
                case LicenseState.Trial:
                    return "授权：试用剩 "
                        + Math.Max(0, (TrialExpiry.Date - DateTime.Now.Date).Days) + " 天";
                case LicenseState.Expired: return "授权：已过期";
                case LicenseState.FingerprintError: return "授权：指纹不符";
                default: return "授权：未激活";
            }
        }

        /// <summary>激活窗详情行（LastReason 优先；可用态给操作引导）。</summary>
        public static string DetailText()
        {
            string reason = LicenseGate.LastReason ?? "";
            if (!string.IsNullOrEmpty(reason)) return reason;
            switch (LicenseGate.CurrentState)
            {
                case LicenseState.Permanent:
                    return "本机已永久授权。如需更换授权类型（限期↔永久），按当前设备码向厂商"
                        + "签发新激活码，粘贴到下方输入框即可切换（立即生效）。";
                case LicenseState.Trial:
                    return "试用期内可正常使用。可粘贴新激活码更换授权类型"
                        + "（限期↔永久均可，立即生效，无需重启）；到期后需输入新激活码。";
                default:
                    return "请把设备码提供给厂商，收到激活码后粘贴到下方输入框。";
            }
        }
    }
}
