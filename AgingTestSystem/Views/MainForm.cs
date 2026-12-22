using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using AgingTestSystem.Dialogs;
using AgingTestSystem.Models;
using AgingTestSystem.Services;

// 本文件是主窗体的业务逻辑部分（设备管理、数据更新、事件处理），
// 界面布局见 MainForm.Designer.cs。用户权限：点"用户权限"下拉选角色→LoginForm 登录→
// 切换顶栏显示；无权限点"参数设置"弹提示（按钮常亮可点，点了才拦）。

namespace AgingTestSystem.Views
{
    /// <summary>
    /// 主窗体（主视图）—— 业务逻辑部分
    /// 整个软件的界面框架
    /// 【说明】
    /// 本文件只包含业务逻辑（设备管理、数据更新、事件处理）。
    /// 界面控件的创建和布局代码在 <see cref="MainForm.Designer.cs"/> 文件中，
    /// 由 Visual Studio 设计器自动维护，请勿手动修改 Designer.cs 中的控件布局。
    /// 窗体布局说明（无系统标题栏：Sunny 蓝标题整体藏掉，纵向 35px 全还给工作站区；
    /// 最小化/最大化/关闭进顶栏最右，自绘字形，行为见 InitWindowChrome）：
    /// ┌──────────────────────────────────────────────────────────────────┐
    /// │顶栏30: 项目 │ 权限 │ 通讯状态 │ …弹性… │4按钮│[—][□][×]│自绘40×3│
    /// │ (前缀常规+值加粗，9pt)                    (9pt)  (悬停：灰/红)      │
    /// ├──────────────────────────────┬──────────────────────────┤
    /// │                              │ 运行状态                 │
    /// │                              │ ┌────────────────────┐   │
    /// │   工位显示区域               │ │ 空闲/测试中        │   │
    /// │   (72 面板自绘一屏铺满)       │ └────────────────────┘   │
    /// │                              │                         │
    ///   自绘大画布                 │ 监视  当前温度(长按校准)│
    ///   WorkstationGridView       │ 送风机状态 设置温度      │
    ///   (8列 × 9行，无滚动条)      │ (长按温度值=定点校准)   │
    /// │                              │                         │
    /// │                              │ 操作（7按钮）           │
    /// │                              │ [批量设置配方]          │
    /// │                              │ [录入批号]             │
    /// │                              │ [启动运行（选中台）]    │
    /// │                              │ [停止运行（选中台）]    │
    /// │                              │ [报警复位（选中台）]    │
    /// │                              │ [下料判定（选中台）]    │
    /// │                              │ [全部停止（急停）]      │
    /// ├──────────────────────────────┴──────────────────────────┤
    /// │ 状态栏：[临时提示] 设备数量: 72 | 采集间隔: 1000ms | 测试中: n | 在线: n/72 | 扫码枪 | 当前时间 │
    /// └─────────────────────────────────────────────────────────┘
    ///
    /// 【勾选联动的现场反馈（2.1.0）】
    /// 勾选联动不生效时（台在烧屏被保护 / 联动开关被关 / 输出下发失败），
    /// 界面必须让操作员一眼看出"是哪台、为什么"，否则会被当成软件坏了：
    ///   ① 工位面板画高亮描边（琥珀=在测被保护、红=下发失败），5 秒后自动消失；
    ///   ② 状态栏最前显示一句话提示（6 秒后自动清除），写清正确操作路径；
    ///   ③ 【取消勾选且里面有正在烧屏的台】→ 弹决策窗让操作员选：
    ///      【跳过烧屏台】保持原样（继续烧屏、保持勾选）／【全部断电关气】停烧屏并断电。
    ///      默认焦点落在"跳过"上（顺手回车不会中断正在烧的屏）；
    ///      关窗＝跳过（不替操作员做危险决定）。
    /// </summary>
    /// <remarks>
    /// 基类写完整路径（Sunny.UI.UIForm）：含中文注释的文件在某些 VS 设计器编码识别下会
    /// 报"未能加载基类"，完整路径可避开；所有 .cs 保持 UTF-8 编码。
    /// </remarks>
    public partial class MainForm : Sunny.UI.UIForm
    {
        /// <summary>顶栏高度（固定 30，不可调：与 9pt 字/18px 按钮咬合，改了只出坏结果）</summary>
        public const int HeaderHeight = 30;

        /// <summary>底部状态栏高度（固定 30，不可调）</summary>
        public const int StatusBarHeight = 30;

        /// <summary>
        /// 右侧区宽度占分隔容器总宽的比例（写死像素换台工控机就溢出/留白，所以按窗口实际宽等比；
        /// 0.16（V1.94 起：按钮宽=右侧宽-38 是固定关系，文字实测 151px，按钮 162 目检不断字（155 贴边），
        /// 故右侧 200 即底线；16% 下常用屏右侧约 204、按钮约 166，省出的全还给网格，站内字跟 zoomX 长大）；
        /// 大小屏分别由 <see cref="RightPanelMinWidth"/>/<see cref="RightPanelMaxWidth"/> 钳住）。
        /// </summary>
        public const double RightPanelRatio = 0.16;

        /// <summary>比例算出的右侧宽度下限：按钮宽=右侧宽-38（分组边距8＋按钮左右留白30），
        /// 最长文字"下料判定（选中台）"实测 151px，按钮 162 目检不断字，故下限取 200（按钮 162）。</summary>
        public const int RightPanelMinWidth = 200;

        /// <summary>比例算出的右侧宽度上限：大屏上按 16% 会算出 300+，右侧用不了那么多，省给左侧网格。</summary>
        public const int RightPanelMaxWidth = 240;

        /// <summary>
        /// 工作站列表区最小宽度（像素）。右侧再宽也不能吃掉这 640px（否则 72 站被压成小方块没法看；
        /// 640/8 列≈每列 80px，4pt 字可辨认的底线），不够时右侧被钳住。见 <see cref="ClampRightPanelWidthForWorkstation"/>。
        /// </summary>
        public const int MinWorkstationPanelWidth = 640;

        /// <summary>
        /// 设备配置
        /// 从 App.config 加载，包含设备数量、通信参数等
        /// </summary>
        private readonly DeviceConfig _config;

        /// <summary>
        /// 设备管理器
        /// 负责管理所有气压表和IO设备的连接、数据采集
        /// </summary>
        private readonly DeviceManager _deviceManager;

        /// <summary>
        /// 主窗正在关闭标记（FormClosing 首行置位：后台线程已排队的 UI 回调在入口自查丢弃，
        /// 防句柄销毁后执行崩溃；volatile 保证采集线程立即可见）。
        /// </summary>
        private volatile bool _mainClosing;

        /// <summary>
        /// 温度标签长按触发校准的判定时长（毫秒）。
        /// 600ms 是"明显在按住"与"顺手点一下"的分界：短按不弹窗（弹窗是模态，会挡界面）。
        /// </summary>
        private const int FanLongPressMs = 600;

        /// <summary>
        /// 长按计时起点（MouseDown 时刻）。
        /// </summary>
        private DateTime _fanLongPressDownAt;

        /// <summary>
        /// 正在长按的温度标签（触发时用它做视觉反馈）。
        /// </summary>
        private Sunny.UI.UILabel _fanLongPressTarget;

        /// <summary>
        /// 用户管理器（登录验证/改密；默认 admin/technician/operator 均 123456；
        /// 隐藏最高权限 dev/dev123，走"用户权限→管理员"登录框进入，界面无提示）。
        /// </summary>
        private readonly UserManager _userManager = new UserManager();

        /// <summary>
        /// 扫码枪服务（真实扫码枪接入）
        /// 参考 SerialScannerTest Demo 实现：WMI 自动识别串口 + 串口读码。
        /// 作用：
        /// - 扫码结果写入 LOG 日志
        /// - ID绑定窗体（IdBindingForm）打开时，扫码结果自动填充 SN 输入框
        /// 说明：扫码枪是可选设备，App.config 里 ScannerEnabled=false 时不连接。
        /// </summary>
        private ScannerService _scanner;

        /// <summary>
        /// 工位网格（自绘大画布，）。
        /// 整个工位区域 = 1 个自绘 UserControl（含全部面板 + 行全选按钮列），
        /// 由 <see cref="CreateWorkstationPanels"/> 创建并放入外层 Panel 容器（一屏铺满，无滚动）。
        /// </summary>
        private WorkstationGridView _gridView;

        /// <summary>
        /// 当前操作权限（中文显示名：操作员/技术员/管理员）
        /// 初始为"操作员"（未登录状态），登录成功后更新为对应角色名
        /// </summary>
        private string _currentPermission = "操作员";

        /// <summary>通讯模块状态（true=已连接：只反映 IO 耦合器，气压表/送风机断开只记 LOG 诊断）</summary>
        private bool _commConnected = false;

        /// <summary>
        /// 运行状态文本
        /// 用于显示在右侧"运行状态"分组中
        /// </summary>
        private string _runStatus = "空闲";

        /// <summary>
        /// 配方列表（内存中维护，启动时从 Recipes.json 加载，保存设置时写回）
        /// 通过"配方管理"窗体维护
        /// </summary>
        private readonly List<RecipeConfig> _recipes = new List<RecipeConfig>();

        // 下拉菜单走 ShowDropdownPopup 动态建无边框弹出窗体（选项尺寸与主按钮对齐），无常驻字段

        /// <summary>日志文本框的最大字符数，超过时自动裁剪旧内容</summary>
        private const int MaxLogTextLength = 100_000;
        /// <summary>日志裁剪后保留的字符数（保留最近一半内容）</summary>
        private const int LogTrimKeepLength = MaxLogTextLength / 2;

        /// <summary>
        /// 状态栏临时提示的显示时长（毫秒）。
        /// <para>为什么要有这个提示：勾选联动不生效时（台在烧屏被保护 / 联动开关被关 / 输出下发失败），
        /// 操作员看到"点了没反应"第一反应是软件坏了。提示要够读完一句话（6 秒），
        /// 又不能一直占着状态栏（下一条正常状态会被顶掉）。</para>
        /// </summary>
        private const int StatusHintDurationMs = 6000;

        /// <summary>状态栏临时提示标签（懒建：只在真需要提示时才挂上，不占常态状态栏空间）</summary>
        private ToolStripStatusLabel _statusHintLabel;

        /// <summary>状态栏提示自动清除定时器（挂 components 随窗体释放；Tick 入口自查关窗竞态）</summary>
        private System.Windows.Forms.Timer _statusHintTimer;

        /// <summary>
        /// 初始化主窗体
        /// </summary>
        public MainForm()
        {
            // 界面控件最先初始化，后续代码才能碰控件
            InitializeComponent();

            // 任务栏图标恒等于 exe 文件图标（即 Resources/app.ico）：
            // 任务栏取的是窗口图标（Form.Icon），不是 exe 嵌入图标，缺省不设样式不可控；
            // 这里每次从自身 exe 文件提取，换 app.ico 重编即同步，永不分叉
            Icon taskIcon = LoadTaskbarIcon();
            if (taskIcon != null) this.Icon = taskIcon;

            // 顶栏加粗/字号走代码（Sunny 继承样式字号，Designer 写死会分叉；见两方法注释）
            ApplyHeaderBoldFonts();
            ApplyHeaderFonts();

            // 去标题栏：任务栏标题带着版本号，顶栏三按钮接线
            InitWindowChrome();

            // 前缀标签按实际字宽定宽（写死像素换字号就夹字；放加粗之后，粗体更宽）
            lblProjectPrefix.Width = lblProjectPrefix.PreferredWidth;
            lblPermissionPrefix.Width = lblPermissionPrefix.PreferredWidth;

            // 主题：读配置→刷主窗（含操作按钮与窗口三按钮）；大画布在 Load 里跟随，子窗打开前各刷一次
            ThemeManager.LoadFromConfig();
            ThemeManager.ApplyTo(this);
            ApplyOperationButtonsTheme();
            SyncWindowChromeTheme();

            this.DoubleBuffered = true;

            // 项目档案就位（配方/策略路径都依赖它，必须在 LoadConfig 之前；首跑自动建"烧屏测试"）
            string activeProject = ProjectProfile.EnsureActiveProfile();
            System.Diagnostics.Debug.WriteLine($"[项目档案] 当前项目: {activeProject}");
            UpdateProjectDisplay(activeProject);

            // 应用固定主页布局（顶栏 30/状态栏 30/右侧按窗口比例）
            ApplyHomeLayout();

            // 右侧分组宽变时操作按钮跟着缩放，防溢出
            groupBoxOperation.SizeChanged += (s, e) => ResizeOperationButtons();

            // 2. 加载配置（从 App.config 读取设备数量、采集间隔等）
            _config = LoadConfig();

            // 蜂鸣通道要拿 _config 闭包与写日志，实例化放构造（readonly 字段不能用 this 初始化）：
            // 点位/方式按路闭包现取（超温认 Fan 系 key、真空认 Vacuum 系 key），-drive
            _fanBuzzer = new AlarmBuzzerChannel(this, FanBuzzerChannelTitle,
                () => _config.FanBuzzerDoPoint, () => _config.FanBuzzerMode);
            _vacuumBuzzer = new AlarmBuzzerChannel(this, VacuumBuzzerChannelTitle,
                () => _config.VacuumBuzzerDoPoint, () => _config.VacuumBuzzerMode);

            // 2.5 启动时从本地 Recipes.json 加载配方列表
            LoadRecipes();

            // 3. 初始化设备管理器（连接硬件、启动数据采集）
            _deviceManager = new DeviceManager(_config);

            // 启动水印必须是第一行日志（定版本用；UI 文本框与文件双写，构造期可安全调用）
            WriteLog(Services.BuildWatermark.GetStartupLine());

            // MES 开了的话首屏可见（开没开、往哪发、Mock 还是真发）
            if (_config.MesEnabled)
            {
                string mesWhere = string.IsNullOrWhiteSpace(_config.MesEndpoint)
                    ? "（未配地址，只记日志不发）" : ("→ " + _config.MesEndpoint.Trim());
                WriteLog("[MES] 上报已启用" + (_config.MesMockEnabled ? "（Mock：只记 CSV 不发 HTTP）" : mesWhere));
            }

            // 4. 订阅设备管理器事件（批量更新一次刷全部门板；快速跟踪只刷触发那台；诊断走后台线程，内部切回 UI 写 LOG）
            _deviceManager.OnBatchDataUpdated += DeviceManager_OnBatchDataUpdated;
            _deviceManager.OnScanProgress += DeviceManager_OnScanProgress;
            _deviceManager.OnQuickTrackDataUpdated += DeviceManager_OnQuickTrackDataUpdated;
            _deviceManager.OnConnectionStatusChanged += DeviceManager_OnConnectionStatusChanged;
            _deviceManager.OnFanDataUpdated += DeviceManager_OnFanDataUpdated;
            _deviceManager.OnDiagnostic += DeviceManager_OnDiagnostic;
            // 真空异常蜂鸣：报警事件加入提醒集合，复位/停止/急停/重启时移除
            _deviceManager.OnVacuumAlarm += DeviceManager_OnVacuumAlarm;
            _deviceManager.OnAlarmCleared += DeviceManager_OnAlarmCleared;

            // 4.5 初始化扫码枪服务（必须在 UI 线程创建，事件才能直接更新控件）
            _scanner = new ScannerService(_config);
            _scanner.OnBarcodeScanned += Scanner_OnBarcodeScanned;
            _scanner.OnStatusChanged += Scanner_OnStatusChanged;

            // 5. 更新权限显示（角色名按权限着色）、状态栏、按钮权限态（常亮可点，无权限点时提示）
            UpdatePermissionDisplay(_currentPermission);
            UpdateStatusBar();
            UpdateButtonPermissionStates();
        }

        /// <summary>
        /// 右侧区目标宽度（纯函数）：按窗口宽×比例算，上下限钳住（无配置文件，永远跟窗口走）。
        /// </summary>
        /// <param name="containerWidth">分隔容器当前总宽（像素）；≤0 时按设计宽 1400 兜底</param>
        public static int ComputeRightPanelWidth(int containerWidth)
        {
            int baseWidth = containerWidth > 0 ? containerWidth : 1400;
            int target = (int)Math.Round(baseWidth * RightPanelRatio);
            if (target < RightPanelMinWidth) target = RightPanelMinWidth;
            if (target > RightPanelMaxWidth) target = RightPanelMaxWidth;
            return target;
        }

        /// <summary>
        /// 按工作站列表区最小宽度钳制右侧宽度（纯函数，不碰控件）。
        /// 上一道只管"右侧想要多宽"，不管"左侧还剩多少"：小屏＋右侧 600 会把 72 站挤成小方块，
        /// 这里保证 Panel1 ≥ 最小宽（超了右侧压回来，显示优先）；容器本身太窄时保右侧下限（按钮字不断）。
        /// </summary>
        /// <param name="targetRight">ComputeRightPanelWidth 算出的右侧期望宽度</param>
        /// <param name="containerWidth">分隔容器当前总宽（≤0 时不钳直接返回，构造早期宽不可读）</param>
        /// <param name="splitterWidth">分隔条宽度（splitContainerMain.SplitterWidth）</param>
        /// <param name="minWorkstationWidth">左侧最小宽度（传 <see cref="MinWorkstationPanelWidth"/>）</param>
        /// <returns>钳制后的右侧宽度（≥RightPanelMinWidth，保证按钮文字不截断）</returns>
        public static int ClampRightPanelWidthForWorkstation(int targetRight, int containerWidth,
            int splitterWidth, int minWorkstationWidth)
        {
            if (containerWidth <= 0) return targetRight;
            int maxRight = containerWidth - splitterWidth - minWorkstationWidth;
            int clamped = targetRight < RightPanelMinWidth ? RightPanelMinWidth : targetRight;
            if (maxRight < RightPanelMinWidth) return clamped;   // 容器本身太窄：保右侧下限
            if (clamped > maxRight) clamped = maxRight;
            return clamped;
        }

        /// <summary>
        /// 上次分隔容器总宽（Resize 防重复：只有总宽变了才按比例重算右侧；
        /// 分隔条已锁死（IsSplitterFixed），用户拖不动，比例永远按窗口走）。
        /// </summary>
        private int _lastSplitWidth = -1;

        /// <summary>分隔容器尺寸变化 → 总宽变了按比例重算右侧宽度</summary>
        private void SplitContainerMain_Resize(object sender, EventArgs e)
        {
            if (splitContainerMain.Width == _lastSplitWidth) return;
            _lastSplitWidth = splitContainerMain.Width;
            AdjustRightPanelWidth();
        }

        /// <summary>
        /// 按目标宽度摆右侧区：设 SplitterDistance 让 Panel2 等于目标宽，再同步操作按钮宽防溢出。
        /// 目标宽按窗口比例算（<see cref="ComputeRightPanelWidth"/>）。
        /// </summary>
        private void AdjustRightPanelWidth()
        {
            // 构造极早期分隔容器宽不可读（≤0）时，ComputeRightPanelWidth 内部按设计宽 1400 兜底。
            int targetRight = ComputeRightPanelWidth(splitContainerMain.Width);
            // 第二道钳：保左侧最小宽（见 ClampRightPanelWidthForWorkstation）
            targetRight = ClampRightPanelWidthForWorkstation(targetRight, splitContainerMain.Width,
                splitContainerMain.SplitterWidth, MinWorkstationPanelWidth);
            _lastSplitWidth = splitContainerMain.Width;

            // SplitterDistance = 总宽 - 右侧宽 - 分隔条宽；极端尺寸瞬间可能越界抛，吞掉等下次 Resize
            int distance = splitContainerMain.Width - targetRight - splitContainerMain.SplitterWidth;
            if (distance > 0)
            {
                try
                {
                    splitContainerMain.SplitterDistance = distance;
                }
                catch (ArgumentOutOfRangeException) { /* 极端尺寸瞬间越界，下次 Resize 再算 */ }
                catch (InvalidOperationException) { /* 同上 */ }
            }

            // 2. 同步操作按钮宽（按分组可用宽重算，防溢出）
            ResizeOperationButtons();
        }

        /// <summary>
        /// 应用主页布局：顶栏 30、状态栏 30 固定，右侧按窗口比例调宽。
        /// 入口：构造启动、窗口 Resize、项目切换后重排（布局是纯代码固定值，不读任何文件）。
        /// </summary>
        private void ApplyHomeLayout()
        {
            tableLayoutPanelMain.RowStyles[0].Height = HeaderHeight;
            // 底部状态栏高度（第 2 行）
            tableLayoutPanelMain.RowStyles[2].Height = StatusBarHeight;

            // 右侧区域宽度（按窗口比例，见 AdjustRightPanelWidth）
            AdjustRightPanelWidth();
        }

        /// <summary>
        /// 操作分组按钮宽同步为分组客户区宽 - 30（左右各留 15；下限 80防截断；只动 Sunny 按钮）。
        /// </summary>
        private void ResizeOperationButtons()
        {
            if (groupBoxOperation == null) return;

            int buttonWidth = groupBoxOperation.ClientSize.Width - 30;
            if (buttonWidth < 80) buttonWidth = 80;

            foreach (Control ctl in groupBoxOperation.Controls)
            {
                if (ctl is Sunny.UI.UIButton btn && btn != null)
                {
                    btn.Width = buttonWidth;
                }
            }
        }

        #region 窗口标题栏（无系统标题栏，三按钮进顶栏）

        // 主窗是 Sunny UIForm（本身 FormBorderStyle=None），标题栏用 ShowTitle=false 整体藏掉，
        // 省出的 35px 纵向全还给工作站区。最小化/最大化/关闭三个按钮做到顶栏最右（40px 列×3），
        // 行为与原来标题栏按钮一致：最小化进任务栏、最大化铺满工作区（不盖任务栏）、关闭走正常
        // FormClosing 流程（后台停采集、退订事件不断）。Alt+F4 照常用（Sunny 默认不禁）。
        // 拖动：顶栏空白/标签区按住即拖窗口（按钮不抢，见 IsWindowChromePassthrough）；
        // 双击顶栏空白切换最大化/还原；Normal 下边缘 6px 可拖边缩放（最大化时不给边码）。

        /// <summary>无边框窗口边缘拖动厚度（逻辑像素，只在 Normal 下生效）</summary>
        private const int WindowEdgeGrip = 6;

        private const int WM_NCHITTEST = 0x0084;
        private const int WM_NCLBUTTONDBLCLK = 0x00A3;
        private const int HTCLIENT = 1;
        private const int HTCAPTION = 2;
        private const int HTLEFT = 10;
        private const int HTRIGHT = 11;
        private const int HTTOP = 12;
        private const int HTTOPLEFT = 13;
        private const int HTTOPRIGHT = 14;
        private const int HTBOTTOM = 15;
        private const int HTBOTTOMLEFT = 16;
        private const int HTBOTTOMRIGHT = 17;

        /// <summary>当前悬停的窗口按钮（null=都没悬停；Paint 按它画悬停底）</summary>
        private Button _hoverWinBtn;

        /// <summary>
        /// 取任务栏窗口图标：从指定的 exe 文件提取关联图标（缺省为自身 exe，即 app.ico 样式）。
        /// 失败（路径无效/文件不存在）返回 null，调用方保持缺省图标；一律不抛异常
        /// （构造期图标拿不到不能影响启动）。
        /// </summary>
        private static Icon LoadTaskbarIcon(string exePath = null)
        {
            try
            {
                string path = string.IsNullOrEmpty(exePath) ? Application.ExecutablePath : exePath;
                if (string.IsNullOrEmpty(path) || !System.IO.File.Exists(path)) return null;
                return Icon.ExtractAssociatedIcon(path);
            }
            catch { return null; }
        }

        /// <summary>
        /// 接线窗口三按钮：自绘字形＋悬停底＋点击行为＋提示＋任务栏标题。
        /// 字形用 GDI 线条画（横线/方框/叉），不用 Unicode 符号（老工控机字体回退显示方块）。
        /// 三个是原生 Button：ThemeManager 按语义色保护跳过按钮类，换肤后这里手动 Invalidate
        /// 重画一次即可（底色按当前主题现算，不存快照）。
        /// </summary>
        private void InitWindowChrome()
        {
            this.Text = "烧屏测试控制中心 " + BuildWatermark.ReleaseLabel;
            if (btnWinMin == null || btnWinMax == null || btnWinClose == null) return;
            Button[] wins = { btnWinMin, btnWinMax, btnWinClose };
            foreach (Button b in wins)
            {
                b.Paint += WinBtn_Paint;
                b.MouseEnter += WinBtn_HoverEnter;
                b.MouseLeave += WinBtn_HoverLeave;
                b.Click += WinBtn_Click;
            }
            ToolTip tip = new ToolTip(this.components);
            tip.SetToolTip(btnWinMin, "最小化");
            tip.SetToolTip(btnWinMax, "最大化/还原");
            tip.SetToolTip(btnWinClose, "关闭");
            // 校准入口藏在长按里（监视区没空间放按钮），必须给个提示否则没人知道
            tip.SetToolTip(lblUpperTemp, "长按可校准送风机温度的小数点位置");
            tip.SetToolTip(lblSetTemp, "长按可校准送风机温度的小数点位置");
            tip.SetToolTip(lblUpperTempLabel, "长按可校准送风机温度的小数点位置");
            tip.SetToolTip(lblSetTempLabel, "长按可校准送风机温度的小数点位置");
            // 长按校准：温度值与它的标题文字四个控件都挂上
            //（绑定集中在这里，Designer 里不挂 —— 两处都挂会双触发，弹两次模态窗；
            //  集中一处也省得"改了一个漏了另一个"；标题文字也挂是方便客户按住整行）
            lblUpperTemp.MouseDown += FanTempLabel_MouseDown;
            lblUpperTemp.MouseUp += FanTempLabel_MouseUp;
            lblUpperTemp.MouseLeave += FanTempLabel_MouseLeave;
            lblSetTemp.MouseDown += FanTempLabel_MouseDown;
            lblSetTemp.MouseUp += FanTempLabel_MouseUp;
            lblSetTemp.MouseLeave += FanTempLabel_MouseLeave;
            lblUpperTempLabel.MouseDown += FanTempLabel_MouseDown;
            lblUpperTempLabel.MouseUp += FanTempLabel_MouseUp;
            lblUpperTempLabel.MouseLeave += FanTempLabel_MouseLeave;
            lblSetTempLabel.MouseDown += FanTempLabel_MouseDown;
            lblSetTempLabel.MouseUp += FanTempLabel_MouseUp;
            lblSetTempLabel.MouseLeave += FanTempLabel_MouseLeave;
            // 最大化↔还原切换时方框字形跟着换（画还原叠框），状态变即重画
            this.SizeChanged += (s, e) =>
            {
                if (btnWinMax != null && !btnWinMax.IsDisposed) btnWinMax.Invalidate();
            };
        }

        /// <summary>
        /// 顶栏命中传递判定（纯函数，回归可直接断言）：按钮类一律自己吃点击，
        /// 调用方别把它抢成标题拖动，否则按钮点不动；其余（标签/面板/空白）归拖动。
        /// Sunny UIButton 不是原生 Button 子类，按类型名认；顶栏以后加新按钮零改动。
        /// </summary>
        /// <param name="child">顶栏格子里命中的直接子控件（null=空白）</param>
        /// <returns>true=按钮自己处理，false=可当标题拖</returns>
        public static bool IsWindowChromePassthrough(Control child)
        {
            if (child == null) return false;
            if (child is ButtonBase) return true;
            string tn = child.GetType().FullName ?? "";
            return string.Equals(tn, "Sunny.UI.UIButton", StringComparison.Ordinal);
        }

        /// <summary>
        /// 窗口按钮配色（纯函数，回归可直接断言）：底色与顶栏同色（浅=Control/深=深灰），
        /// 悬停 min/max 加深一档提示可点，关闭悬停走标准红底白字。
        /// </summary>
        /// <param name="dark">当前是否为深色主题</param>
        /// <param name="hover">鼠标是否悬停在本按钮上</param>
        /// <param name="isClose">是否为关闭按钮</param>
        /// <param name="back">按钮底色</param>
        /// <param name="fore">字形颜色</param>
        public static void GetWindowChromeColors(bool dark, bool hover, bool isClose,
            out Color back, out Color fore)
        {
            if (isClose && hover)
            {
                back = Color.FromArgb(232, 17, 35);
                fore = Color.White;
                return;
            }
            back = dark ? Color.FromArgb(45, 45, 48) : SystemColors.Control;
            if (hover) back = dark ? Color.FromArgb(70, 70, 74) : Color.FromArgb(210, 210, 210);
            fore = dark ? Color.FromArgb(220, 220, 220) : Color.FromArgb(60, 60, 60);
        }

        /// <summary>窗口按钮自绘：底色＋居中字形（2px 线：横线/方框/叉）</summary>
        private void WinBtn_Paint(object sender, PaintEventArgs e)
        {
            Button b = sender as Button;
            if (b == null) return;
            Color back;
            Color fore;
            GetWindowChromeColors(ThemeManager.IsDark, b == _hoverWinBtn, b == btnWinClose,
                out back, out fore);
            using (var bg = new SolidBrush(back))
            {
                e.Graphics.FillRectangle(bg, b.ClientRectangle);
            }
            int cx = b.ClientRectangle.Width / 2;
            int cy = b.ClientRectangle.Height / 2;
            using (var pen = new Pen(fore, 2f))
            {
                if (b == btnWinMin)
                {
                    e.Graphics.DrawLine(pen, cx - 5, cy, cx + 5, cy);
                }
                else if (b == btnWinMax)
                {
                    if (this.WindowState == FormWindowState.Maximized)
                    {
                        // 还原叠框：前框左下＋后框右上各画一个，后框被盖的边不管（小尺寸示意即可）
                        e.Graphics.DrawRectangle(pen, cx - 4, cy - 1, 8, 7);
                        e.Graphics.DrawRectangle(pen, cx - 1, cy - 4, 8, 7);
                    }
                    else
                    {
                        e.Graphics.DrawRectangle(pen, cx - 5, cy - 4, 10, 9);
                    }
                }
                else
                {
                    e.Graphics.DrawLine(pen, cx - 5, cy - 5, cx + 5, cy + 5);
                    e.Graphics.DrawLine(pen, cx + 5, cy - 5, cx - 5, cy + 5);
                }
            }
        }

        /// <summary>悬停进入：记下是谁＋重画（画悬停底）</summary>
        private void WinBtn_HoverEnter(object sender, EventArgs e)
        {
            _hoverWinBtn = sender as Button;
            if (_hoverWinBtn != null) _hoverWinBtn.Invalidate();
        }

        /// <summary>悬停离开：清掉＋重画（恢复常态底）</summary>
        private void WinBtn_HoverLeave(object sender, EventArgs e)
        {
            Button b = sender as Button;
            if (_hoverWinBtn == b) _hoverWinBtn = null;
            if (b != null && !b.IsDisposed) b.Invalidate();
        }

        /// <summary>三按钮点击：最小化进任务栏／最大化还原互切／关闭走正常 FormClosing 流程</summary>
        private void WinBtn_Click(object sender, EventArgs e)
        {
            if (sender == btnWinMin)
            {
                this.WindowState = FormWindowState.Minimized;
            }
            else if (sender == btnWinMax)
            {
                ToggleMaxRestore();
            }
            else if (sender == btnWinClose)
            {
                this.Close();
            }
        }

        /// <summary>最大化↔还原互切（顶栏双击与方框按钮共用）</summary>
        private void ToggleMaxRestore()
        {
            if (this.WindowState == FormWindowState.Maximized)
            {
                this.WindowState = FormWindowState.Normal;
            }
            else
            {
                this.WindowState = FormWindowState.Maximized;
            }
        }

        /// <summary>换肤后窗口按钮重画（底色按新主题现算；调一次即可，入口只有主题切换一处）</summary>
        private void SyncWindowChromeTheme()
        {
            Button[] wins = { btnWinMin, btnWinMax, btnWinClose };
            foreach (Button b in wins)
            {
                if (b != null && !b.IsDisposed) b.Invalidate();
            }
        }

        /// <summary>
        /// 无边框窗口命中改写：先让 Sunny 走完它自己的，再把三类改成系统行为。
        /// 边缘 6px（Normal 下）回缩放码实现拖边缩放；顶栏非按钮区回 HTCAPTION 实现按住拖窗口；
        /// 按钮上保持 HTCLIENT 保证点得动。最大化下不给边码（给了也拖不动）。
        /// LParam 取屏坐标要按 short 拆（负坐标直接截断会错位）。
        /// </summary>
        protected override void WndProc(ref Message m)
        {
            // 顶栏空白双击：最大化↔还原。必须拦在 base 之前自己切完直接返回：
            // DefWindowProc 收到 HTCAPTION 双击也会切一次，两边各切一次正好抵消（harness 实锤两次都纹丝不动）。
            if (m.Msg == WM_NCLBUTTONDBLCLK && m.WParam == (IntPtr)HTCAPTION)
            {
                ToggleMaxRestore();
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
            if (m.Msg == WM_NCHITTEST && m.Result == (IntPtr)HTCLIENT
                && !this.IsDisposed && !this.Disposing && this.IsHandleCreated)
            {
                int l = m.LParam.ToInt32();
                Point screen = new Point((short)(l & 0xFFFF), (short)((l >> 16) & 0xFFFF));
                Point pt = this.PointToClient(screen);
                if (this.WindowState == FormWindowState.Normal)
                {
                    bool left = pt.X < WindowEdgeGrip;
                    bool right = pt.X >= this.ClientSize.Width - WindowEdgeGrip;
                    bool top = pt.Y < WindowEdgeGrip;
                    bool bottom = pt.Y >= this.ClientSize.Height - WindowEdgeGrip;
                    int edge = 0;
                    if (left && top) edge = HTTOPLEFT;
                    else if (right && top) edge = HTTOPRIGHT;
                    else if (left && bottom) edge = HTBOTTOMLEFT;
                    else if (right && bottom) edge = HTBOTTOMRIGHT;
                    else if (left) edge = HTLEFT;
                    else if (right) edge = HTRIGHT;
                    else if (top) edge = HTTOP;
                    else if (bottom) edge = HTBOTTOM;
                    if (edge != 0)
                    {
                        m.Result = (IntPtr)edge;
                        return;
                    }
                }
                if (tableLayoutPanelHeader != null && !tableLayoutPanelHeader.IsDisposed
                    && tableLayoutPanelHeader.Visible)
                {
                    Point inHeader = tableLayoutPanelHeader.PointToClient(screen);
                    if (tableLayoutPanelHeader.ClientRectangle.Contains(inHeader)
                        && !IsWindowChromePassthrough(tableLayoutPanelHeader.GetChildAtPoint(inHeader)))
                    {
                        m.Result = (IntPtr)HTCAPTION;
                    }
                }
            }
        }

        #endregion

        /// <summary>
        /// 主按钮下方弹下拉菜单（无边框窗体＋Button 列表；不用系统菜单是为了和主按钮对齐）。
        /// 选项格取 max(主按钮，下限)＋文本实测（原生按钮 chrome 厚，等尺寸硬套会裁字）；
        /// 字体与主按钮同源（改字号只改 ApplyHeaderFonts 一处）；点选项/失焦/Esc 关窗。
        /// </summary>
        /// <param name="hostButton">触发下拉的主按钮，菜单将显示在按钮下方（兼选项字体唯一来源）</param>
        /// <param name="items">菜单项数组，每项包含文本和点击处理程序</param>
        private void ShowDropdownPopup(Control hostButton, (string Text, EventHandler ClickHandler)[] items)
        {
            // ===== 1. 创建弹出窗体（无边框） =====
            var popup = new Form
            {
                FormBorderStyle = FormBorderStyle.None,        // 无边框
                StartPosition = FormStartPosition.Manual,      // 手动指定位置
                ShowInTaskbar = false,                         // 不在任务栏显示
                KeyPreview = true,                             // 允许接收按键事件（按 Esc 关闭）
                // 禁自动缩放：下面 ClientSize/行高列宽全是运行时物理像素
                // （hostButton.Width/Height），再跟缩一次就和主按钮对不上——
                // 实锤：12pt 时下拉窗被撑到 136 宽（主按钮 114），选项字还被夹掉一半。
                // 纯代码窗体 + 全显式尺寸，AutoScaleMode.None 即正确值（与网格自绘同理）。
                AutoScaleMode = AutoScaleMode.None,
                // MinimumSize 破 Windows 最小跟踪宽度（min-track 136px）：
                // 边框 None 的窗体窄于 136 会被系统钳到 136（harness 二分实锤：裸窗 ClientSize
                // 114×66 显示出来 136×66，与 TLP/按钮/主题全无关），MinimumSize=(1,1)
                // 让 WinForms 接管 MINMAXINFO（(0,0) 不接管，照样被钳），114 宽弹窗得以精确落地。
                MinimumSize = new Size(1, 1),
            };

            // ===== 2. 计算弹出窗体尺寸 =====
            // 选项格按文本实测撑开（ComputePopupItemSize）：主按钮尺寸只当下限——
            // 选项字比主按钮字长是常态（"主页区域调整" vs "关于"），等尺寸硬套即裁字；
            // 字体与主按钮同源（下面 Font = hostButton.Font），字号一处调、两处跟。
            int maxTextW = 0;
            int textH = 0;
            foreach (var it in items)
            {
                Size need = TextRenderer.MeasureText(it.Text, hostButton.Font);
                if (need.Width > maxTextW) maxTextW = need.Width;
                if (need.Height > textH) textH = need.Height;
            }
            Size itemSize = ComputePopupItemSize(hostButton.Width, hostButton.Height, maxTextW, textH);
            int itemWidth = itemSize.Width;
            int itemHeight = itemSize.Height;
            popup.ClientSize = new Size(itemWidth, itemHeight * items.Length);

            // ===== 3. 创建 TableLayoutPanel 用于垂直排列菜单项按钮 =====
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = items.Length,
                Padding = new Padding(0),
                Margin = new Padding(0)
            };

            // 设置列宽（绝对值，等于主按钮宽度）
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, itemWidth));

            // 设置每行行高（绝对值，等于主按钮高度）
            for (int i = 0; i < items.Length; i++)
            {
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, itemHeight));
            }

            // ===== 4. 创建每个菜单项按钮（样式和主按钮一致） =====
            // 宿主已换 Sunny UIButton：BackColor 读出来是底衬不是显示色，
            // 用 ThemeManager.GetEffectiveButtonColors 读真实显示色（FillColor）。
            Color hostBack;
            Color hostFore;
            ThemeManager.GetEffectiveButtonColors(hostButton, out hostBack, out hostFore);
            for (int i = 0; i < items.Length; i++)
            {
                var item = items[i];

                var btn = new Button
                {
                    Text = item.Text,                          // 菜单项文本
                    Dock = DockStyle.Fill,                     // 填满单元格
                    Margin = new Padding(0),                   // 无外边距，紧贴相邻项
                    BackColor = hostBack,                      // 继承主按钮显示底色
                    ForeColor = hostFore,                      // 继承主按钮文字色
                    FlatStyle = FlatStyle.Flat,                // 扁平化样式
                    Cursor = Cursors.Hand,                     // 鼠标悬停显示手型
                    Font = hostButton.Font                     // 继承主按钮字体
                };

                // 点击菜单项：先关闭弹出窗体，再执行处理程序
                // 【注意】捕获当前循环变量到局部变量，避免闭包捕获问题
                var capturedItem = item;
                btn.Click += (s, e) =>
                {
                    popup.Close();                  // 1. 关闭弹出窗体
                    capturedItem.ClickHandler(s, e); // 2. 执行菜单项处理逻辑
                };

                // 添加到布局面板的第 i 行
                layout.Controls.Add(btn, 0, i);
            }

            // 把布局面板加入弹出窗体
            popup.Controls.Add(layout);

            // ===== 5. 设置弹出位置：主按钮下方左对齐 =====
            Point screenPos = hostButton.PointToScreen(new Point(0, hostButton.Height));
            popup.Location = screenPos;

            // ===== 6. 注册自动关闭事件 =====
            // 失去焦点时自动关闭（点击弹出窗体外任何地方都会触发 Deactivate）
            EventHandler deactivateHandler = null;
            deactivateHandler = (s, e) =>
            {
                popup.Close();
            };
            popup.Deactivate += deactivateHandler;

            // 按 Esc 键关闭弹出窗体
            KeyEventHandler keyDownHandler = null;
            keyDownHandler = (s, e) =>
            {
                if (e.KeyCode == Keys.Escape)
                {
                    popup.Close();
                }
            };
            popup.KeyDown += keyDownHandler;

            // 【修复 M9】窗体关闭时取消事件订阅，避免闭包持有 popup 引用导致内存泄漏
            popup.FormClosed += (s, e) =>
            {
                popup.Deactivate -= deactivateHandler;
                popup.KeyDown -= keyDownHandler;
                // 非模态关闭后释放（与设置窗三 popup 同病根：Close 不释放
                // 非模态窗体；这里虽是原生 Button 不炸跨线程，不释放就是纯泄漏，顺手收掉）
                popup.Dispose();
            };

            // ===== 7. 显示弹出窗体（非模态，不阻塞主窗体） =====
            // 弹出窗体跟随当前主题（菜单项按钮继承主按钮绿配色不动，只换窗体底）
            ThemeManager.ApplyTo(popup);
            popup.Show(this);
        }

        /// <summary>
        /// 加载配置
        /// 从 App.config 读取设备配置参数，读取失败时使用默认值
        /// </summary>
        /// <returns>设备配置对象</returns>
        private DeviceConfig LoadConfig()
        {
            var config = new DeviceConfig();

            // 尝试从配置文件读取气压表总数
            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["TotalBarometers"], out int count))
            {
                // 【大扫荡】总数必须 >0：手改 0/负数以前直通构造，零长数组后面全越界。
                // 回缺省 72（与 DeviceConfig 缺省一致，V1.63 钳制同模式）。
                if (count <= 0)
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"配置警告: TotalBarometers({count}) 非法，已回退 72");
                }
                else
                {
                    config.TotalBarometers = count;
                }
            }

            // 尝试从配置文件读取采集间隔
            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["CollectInterval"], out int interval))
            {
                // 【大扫荡】采集间隔必须 ≥50ms：0/负数 Timer 构造即抛；太小打爆串口。
                if (interval < 50)
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"配置警告: CollectInterval({interval}) 非法，已回退 1000");
                }
                else
                {
                    config.CollectInterval = interval;
                }
            }

            // 【修复 H7】补全所有配置项的读取，避免 App.config 修改不生效
            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["PanelColumns"], out int panelCols))
            {
                config.PanelColumns = panelCols;
            }

            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["PanelRows"], out int panelRows))
            {
                config.PanelRows = panelRows;
            }

            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["TotalInputs"], out int totalInputs))
            {
                config.TotalInputs = totalInputs;
            }

            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["TotalOutputs"], out int totalOutputs))
            {
                config.TotalOutputs = totalOutputs;
            }

            // 读取 PLC 通讯参数
            string plcAddress = System.Configuration.ConfigurationManager.AppSettings["PlcAddress"];
            if (!string.IsNullOrWhiteSpace(plcAddress))
            {
                config.PlcAddress = plcAddress;
            }

            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["PlcPort"], out int plcPort))
            {
                config.PlcPort = plcPort;
            }

            string portName = System.Configuration.ConfigurationManager.AppSettings["PortName"];
            if (!string.IsNullOrWhiteSpace(portName))
            {
                config.PortName = portName;
            }

            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["BaudRate"], out int baudRate))
            {
                // 手改配置可能写出 0/负数（设置窗下拉造不出来，但记事本手改能绕过校验）：
                // SerialPort 赋值时直接抛异常，被 Connect 的 try/catch 吃成"连不上"，排查方向误导。
                // 这里钳制 + 记警告，非法值启动日志里一眼可见（与下方 TotalInputs 纠错同模式）。
                int clampedBaud = SerialPortHelper.ClampBaudRate(baudRate, config.BaudRate);
                if (clampedBaud != baudRate)
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"配置警告: BaudRate({baudRate}) 非法，已回退 {clampedBaud}");
                }
                config.BaudRate = clampedBaud;
            }

            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["DataBits"], out int dataBits))
            {
                // DataBits 只认 5~8（同上，非法配了就是"连不上"误导）。
                int clampedBits = SerialPortHelper.ClampDataBits(dataBits);
                if (clampedBits != dataBits)
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"配置警告: DataBits({dataBits}) 非法，已回退 {clampedBits}");
                }
                config.DataBits = clampedBits;
            }

            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["StopBits"], out int stopBits))
            {
                config.StopBits = stopBits;
            }

            string parity = System.Configuration.ConfigurationManager.AppSettings["Parity"];
            if (!string.IsNullOrWhiteSpace(parity))
            {
                config.Parity = parity;
            }

            if (bool.TryParse(System.Configuration.ConfigurationManager.AppSettings["UseMockCommunication"], out bool useMock))
            {
                config.UseMockCommunication = useMock;
            }

            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["SerialReadTimeoutMs"], out int serialReadTimeoutMs))
            {
                // 超时必须为正数（同上，非法配了也是"连不上"误导）。
                int clampedReadTimeout = SerialPortHelper.ClampTimeoutMs(serialReadTimeoutMs, config.SerialReadTimeoutMs);
                if (clampedReadTimeout != serialReadTimeoutMs)
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"配置警告: SerialReadTimeoutMs({serialReadTimeoutMs}) 非法，已回退 {clampedReadTimeout}");
                }
                config.SerialReadTimeoutMs = clampedReadTimeout;
            }

            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["SerialWriteTimeoutMs"], out int serialWriteTimeoutMs))
            {
                int clampedWriteTimeout = SerialPortHelper.ClampTimeoutMs(serialWriteTimeoutMs, config.SerialWriteTimeoutMs);
                if (clampedWriteTimeout != serialWriteTimeoutMs)
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"配置警告: SerialWriteTimeoutMs({serialWriteTimeoutMs}) 非法，已回退 {clampedWriteTimeout}");
                }
                config.SerialWriteTimeoutMs = clampedWriteTimeout;
            }

            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["TcpSendTimeoutMs"], out int tcpSendTimeoutMs))
            {
                config.TcpSendTimeoutMs = tcpSendTimeoutMs;
            }

            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["TcpReceiveTimeoutMs"], out int tcpReceiveTimeoutMs))
            {
                config.TcpReceiveTimeoutMs = tcpReceiveTimeoutMs;
            }

            if (bool.TryParse(System.Configuration.ConfigurationManager.AppSettings["InvertInputs"], out bool invertInputs))
            {
                config.InvertInputs = invertInputs;
            }

            if (bool.TryParse(System.Configuration.ConfigurationManager.AppSettings["InvertOutputs"], out bool invertOutputs))
            {
                config.InvertOutputs = invertOutputs;
            }

            if (byte.TryParse(System.Configuration.ConfigurationManager.AppSettings["IoUnitId"], out byte ioUnitId))
            {
                config.IoUnitId = ioUnitId;
            }

            if (TryParseUShortFromAppSettings("IoInputRegisterStartAddress", out ushort ioInputStart))
            {
                config.IoInputRegisterStartAddress = ioInputStart;
            }

            if (TryParseUShortFromAppSettings("IoOutputRegisterStartAddress", out ushort ioOutputStart))
            {
                config.IoOutputRegisterStartAddress = ioOutputStart;
            }

            // 【备用通道映射】总开关：现场某个 DQ 通道烧毁后，把该通道信号改写到备用通道。
            // 默认 false（多数工作台正常，不受影响）；只有需要的现场才置 true。
            if (bool.TryParse(System.Configuration.ConfigurationManager.AppSettings["IoBackupChannelMappingEnabled"], out bool ioBackupEnabled))
            {
                config.IoBackupChannelMappingEnabled = ioBackupEnabled;
            }

            // 备用通道映射表：格式 "0x2000@0x00->0x2009@0x00;0x2008@0x00->0x2009@0x01"
            // （寄存器@通道均为十六进制，通道 0x00~0x0F，与设置界面显示一致）
            // 解析失败的项会跳过（不影响合法项）；若有解析问题且开关为 true，额外记一条告警日志方便排查。
            string ioBackupMappingsRaw = System.Configuration.ConfigurationManager.AppSettings["IoBackupChannelMappings"];
            if (!string.IsNullOrWhiteSpace(ioBackupMappingsRaw))
            {
                config.IoBackupChannelMappings = AgingTestSystem.Models.IoOutputChannelRemap.ParseAll(ioBackupMappingsRaw, out string parseError);
                if (config.IoBackupChannelMappingEnabled && !string.IsNullOrEmpty(parseError))
                {
                    System.Diagnostics.Trace.TraceWarning($"IoBackupChannelMappings 配置存在未解析项：{parseError}");
                }
            }

            if (TryParseUShortFromAppSettings("BarometerPressureRegisterAddress", out ushort barometerPressureReg))
            {
                config.BarometerPressureRegisterAddress = barometerPressureReg;
            }

            if (decimal.TryParse(System.Configuration.ConfigurationManager.AppSettings["BarometerPressureScale"], out decimal barometerPressureScale))
            {
                config.BarometerPressureScale = barometerPressureScale;
            }

            if (decimal.TryParse(System.Configuration.ConfigurationManager.AppSettings["AlarmPressureThresholdKPa"], out decimal alarmThresholdKPa))
            {
                config.AlarmPressureThresholdKPa = alarmThresholdKPa;
            }

            if (bool.TryParse(System.Configuration.ConfigurationManager.AppSettings["AlarmWhenPressureHigherThanThreshold"], out bool alarmHigher))
            {
                config.AlarmWhenPressureHigherThanThreshold = alarmHigher;
            }

            // 压力报警总开关：默认 true（现状报警开）；false=阈值越限与真空建立超时全不报，常开不报警。
            if (bool.TryParse(System.Configuration.ConfigurationManager.AppSettings["PressureAlarmEnabled"], out bool pressureAlarmEnabled))
            {
                config.PressureAlarmEnabled = pressureAlarmEnabled;
            }

            // 报警全关·最高级：默认 false（现状）；true=全部静默（DI/失联/规则也不报），优先级高于压力报警总开关。
            if (bool.TryParse(System.Configuration.ConfigurationManager.AppSettings["MuteAllAlarms"], out bool muteAllAlarms))
            {
                config.MuteAllAlarms = muteAllAlarms;
            }

            // ===== 冷却送风机配置读取（V1.10 新增） =====
            if (bool.TryParse(System.Configuration.ConfigurationManager.AppSettings["FanEnabled"], out bool fanEnabled))
            {
                config.FanEnabled = fanEnabled;
            }

            string fanIpAddress = System.Configuration.ConfigurationManager.AppSettings["FanIpAddress"];
            if (!string.IsNullOrWhiteSpace(fanIpAddress))
            {
                config.FanIpAddress = fanIpAddress;
            }

            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["FanPort"], out int fanPort))
            {
                config.FanPort = fanPort;
            }

            if (byte.TryParse(System.Configuration.ConfigurationManager.AppSettings["FanUnitId"], out byte fanUnitId))
            {
                config.FanUnitId = fanUnitId;
            }

            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["FanTimeoutMs"], out int fanTimeoutMs))
            {
                config.FanTimeoutMs = fanTimeoutMs;
            }

            // 送风机定点换算斜率（寄存器原始值 × 该值 = 实际值）：
            // 温度、湿度各一份（厂商手册里两路小数位可能不同：常见 温度×0.01、湿度×0.1）。
            // 0.1=0.1 精度定点（屏显 22.2 ↔ 寄存器 222）；0.01=0.01 精度定点（屏显 22.20 ↔ 寄存器 2220）。
            // 手改配置文件写成 0/负数/非档位值时钳回缺省 0.1，不带病启动（除零会让温度变成无穷大）。
            config.FanTempScale = DeviceConfig.ParseFanScale(
                System.Configuration.ConfigurationManager.AppSettings["FanTempScale"]);
            config.FanHumidityScale = DeviceConfig.ParseFanScale(
                System.Configuration.ConfigurationManager.AppSettings["FanHumidityScale"]);

            // 送风机 IP 自动识别（V1.12 新增）：
            // FanAutoDetectEnabled=true 时，连接送风机按顺序尝试 FanIpAddress + FanIpCandidates，
            // 第一个连上的就是设备真实地址，现场换控制器/IP 不用改配置。
            if (bool.TryParse(System.Configuration.ConfigurationManager.AppSettings["FanAutoDetectEnabled"], out bool fanAutoDetect))
            {
                config.FanAutoDetectEnabled = fanAutoDetect;
            }

            // 候选 IP 列表（逗号/分号分隔，自动过滤非法 IP 并去重）
            string fanIpCandidates = System.Configuration.ConfigurationManager.AppSettings["FanIpCandidates"];
            config.FanIpCandidates = DeviceConfig.ParseFanIpCandidates(fanIpCandidates);

            // ===== 老化测试业务参数读取（V1.10 新增） =====
            // 真空确认超时 0=关闭（不限时等，不判建立超时）；负数非法：
            // 保存校验已拦，手改 App.config 绕过时这里钳回缺省 15000，不带病启动。
            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["VacuumConfirmTimeoutMs"], out int vacuumConfirmTimeoutMs))
            {
                if (vacuumConfirmTimeoutMs >= 0)
                {
                    config.VacuumConfirmTimeoutMs = vacuumConfirmTimeoutMs;
                }
            }

            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["CommunicationLossAlarmCount"], out int commLossCount))
            {
                config.CommunicationLossAlarmCount = commLossCount;
            }

            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["MaxTestDurationSeconds"], out int maxTestDurationSeconds))
            {
                config.MaxTestDurationSeconds = maxTestDurationSeconds;
            }

            if (bool.TryParse(System.Configuration.ConfigurationManager.AppSettings["UseDiAlarmContact"], out bool useDiAlarmContact))
            {
                config.UseDiAlarmContact = useDiAlarmContact;
            }

            if (float.TryParse(System.Configuration.ConfigurationManager.AppSettings["FanTempAlarmLimitC"], out float fanTempAlarmLimitC))
            {
                config.FanTempAlarmLimitC = fanTempAlarmLimitC;
            }

            // 超温全线联停开关：默认 false（只记日志不停机=现状），现场确认后置 true。
            if (bool.TryParse(System.Configuration.ConfigurationManager.AppSettings["FanTempShutdownEnabled"], out bool fanTempShutdown))
            {
                config.FanTempShutdownEnabled = fanTempShutdown;
            }

            // ===== 扫码枪配置读取（V1.16 新增，参考 SerialScannerTest Demo） =====
            // 扫码枪是可选设备：默认关闭，现场需要扫码（如 ID 绑定扫 SN）时在 App.config 打开
            if (bool.TryParse(System.Configuration.ConfigurationManager.AppSettings["ScannerEnabled"], out bool scannerEnabled))
            {
                config.ScannerEnabled = scannerEnabled;
            }

            // 固定串口：留空表示按关键词 WMI 自动识别
            string scannerPort = System.Configuration.ConfigurationManager.AppSettings["ScannerPort"];
            if (!string.IsNullOrWhiteSpace(scannerPort))
            {
                config.ScannerPort = scannerPort.Trim();
            }

            // 设备识别关键词（设备管理器显示的名称关键字，默认 Honeywell Xenon 1902）
            string scannerDeviceKeyword = System.Configuration.ConfigurationManager.AppSettings["ScannerDeviceKeyword"];
            if (!string.IsNullOrWhiteSpace(scannerDeviceKeyword))
            {
                config.ScannerDeviceKeyword = scannerDeviceKeyword.Trim();
            }

            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["ScannerBaudRate"], out int scannerBaudRate))
            {
                // 扫码枪串口同气压表串口：非法值钳制 + 记警告（回退 115200）。
                int clampedScannerBaud = SerialPortHelper.ClampBaudRate(scannerBaudRate, config.ScannerBaudRate);
                if (clampedScannerBaud != scannerBaudRate)
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"配置警告: ScannerBaudRate({scannerBaudRate}) 非法，已回退 {clampedScannerBaud}");
                }
                config.ScannerBaudRate = clampedScannerBaud;
            }

            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["ScannerDataBits"], out int scannerDataBits))
            {
                int clampedScannerBits = SerialPortHelper.ClampDataBits(scannerDataBits);
                if (clampedScannerBits != scannerDataBits)
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"配置警告: ScannerDataBits({scannerDataBits}) 非法，已回退 {clampedScannerBits}");
                }
                config.ScannerDataBits = clampedScannerBits;
            }

            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["ScannerStopBits"], out int scannerStopBits))
            {
                config.ScannerStopBits = scannerStopBits;
            }

            string scannerParity = System.Configuration.ConfigurationManager.AppSettings["ScannerParity"];
            if (!string.IsNullOrWhiteSpace(scannerParity))
            {
                config.ScannerParity = scannerParity;
            }

            // 扫码枪心跳调试日志开关（排查"断连识别不到"用）
            if (bool.TryParse(System.Configuration.ConfigurationManager.AppSettings["ScannerDebugLog"], out bool scannerDebugLog))
            {
                config.ScannerDebugLog = scannerDebugLog;
            }

            // 工艺策略（机器级缺省；随后 ProjectPolicyStore.ApplyOverlay 用
            // 当前项目的 Policy.json 覆盖——项目没配过的项保持这里的缺省=现状行为）。
            // 枚举非法/缺省一律回"现状值"，不抛异常（手改配置文件写错也不炸，见 ParsePolicyEnum）。
            config.ZeroDurationPolicy = ParsePolicyEnum(
                System.Configuration.ConfigurationManager.AppSettings["ZeroDurationPolicy"], ZeroDurationPolicy.Warn);
            config.EmptySnPolicy = ParsePolicyEnum(
                System.Configuration.ConfigurationManager.AppSettings["EmptySnPolicy"], EmptySnPolicy.Warn);
            config.FanDisconnectPolicy = ParsePolicyEnum(
                System.Configuration.ConfigurationManager.AppSettings["FanDisconnectPolicy"], FanDisconnectPolicy.LogOnly);
            config.VacuumFailKind = ParsePolicyEnum(
                System.Configuration.ConfigurationManager.AppSettings["VacuumFailKind"], VacuumFailKind.ProductFail);
            config.CompletionJudgePolicy = ParsePolicyEnum(
                System.Configuration.ConfigurationManager.AppSettings["CompletionJudgePolicy"], CompletionJudgePolicy.AutoPass);
            config.PowerLossPolicy = ParsePolicyEnum(
                System.Configuration.ConfigurationManager.AppSettings["PowerLossPolicy"], PowerLossPolicy.RestartFull);
            config.AgingPressureLossPolicy = ParsePolicyEnum(
                System.Configuration.ConfigurationManager.AppSettings["AgingPressureLossPolicy"], AgingPressureLossPolicy.StopOnLoss);
            config.CompletionAction = ParsePolicyEnum(
                System.Configuration.ConfigurationManager.AppSettings["CompletionAction"], CompletionAction.PowerOffOnly);
            // 事件行SN/配方取值（Q8 追溯口径；随后 Policy.json 可按项目覆盖）
            config.EventIdentityMode = ParsePolicyEnum(
                System.Configuration.ConfigurationManager.AppSettings["EventIdentityMode"], EventIdentityMode.RecordTime);
            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["VentValveDoPoint"], out int ventPoint))
            {
                config.VentValveDoPoint = Math.Max(0, ventPoint);
            }
            // 本机破空阀开关（无阀=false 现状：手动按钮隐藏+泄压保存即拦）
            if (bool.TryParse(System.Configuration.ConfigurationManager.AppSettings["VentValveEnabled"], out bool ventEnabled))
            {
                config.VentValveEnabled = ventEnabled;
            }
            // 报警蜂鸣器（2.0.9 起超温/真空异常分开，各用各的蜂鸣器）。
            // 点位是本机接线事实跟机器走（App.config；系统设置下拉选空余预留输出点，
            // 不再跟项目策略覆盖——负值钳 0 防手改文件）；方式跟项目走（Policy.json 可按项目覆盖，
            // 非法方式名 ParsePolicyEnum 兜底回 Level）。超温沿用 Fan 系 key（老配置平滑过渡），
            // 真空用新增 Vacuum 系 key（缺省 0=未接，接蜂鸣器后现场在系统设置配点位即响）。
            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["FanBuzzerDoPoint"], out int buzzerPoint))
            {
                config.FanBuzzerDoPoint = Math.Max(0, buzzerPoint);
            }
            config.FanBuzzerMode = ParsePolicyEnum(
                System.Configuration.ConfigurationManager.AppSettings["FanBuzzerMode"], FanBuzzerMode.Level);
            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["VacuumBuzzerDoPoint"], out int vacuumBuzzerPoint))
            {
                config.VacuumBuzzerDoPoint = Math.Max(0, vacuumBuzzerPoint);
            }
            config.VacuumBuzzerMode = ParsePolicyEnum(
                System.Configuration.ConfigurationManager.AppSettings["VacuumBuzzerMode"], FanBuzzerMode.Level);
            // 真空异常蜂鸣开关（跟项目走：随后 Policy.json 可按项目覆盖；
            // 缺省 true=接了点位就提醒。与超温联停 FanTempShutdownEnabled 完全独立）
            if (bool.TryParse(System.Configuration.ConfigurationManager.AppSettings["VacuumAlarmBuzzerEnabled"], out bool vacuumBuzz))
            {
                config.VacuumAlarmBuzzerEnabled = vacuumBuzz;
            }
            // 超温蜂鸣开关（跟项目走：随后 Policy.json 可按项目覆盖；
            // 缺省 true=历史现状超温照叫。2.0.7 客户要求可配置，关掉后超温只记日志，
            // 真空异常那路真空蜂鸣器不受影响。2.0.9 起两路蜂鸣器分开，互不牵连）
            if (bool.TryParse(System.Configuration.ConfigurationManager.AppSettings["FanTempAlarmBuzzerEnabled"], out bool fanTempBuzz))
            {
                config.FanTempAlarmBuzzerEnabled = fanTempBuzz;
            }
            // 载台电流总开关（无表=false 现状：不断任何线、不读数，电流恒 NaN）
            if (bool.TryParse(System.Configuration.ConfigurationManager.AppSettings["UsePowerMeter"], out bool usePower))
            {
                config.UsePowerMeter = usePower;
            }

            // 勾选联动（2026-12 客户需求）：勾选工位自动开真空+电源，取消勾选关阀断电。
            // 缺省 true＝按客户当前要求预置；关掉后勾选只作批量选择用、不动硬件。
            if (bool.TryParse(System.Configuration.ConfigurationManager.AppSettings["SelectAutoVacuumPower"], out bool selectAutoPower))
            {
                config.SelectAutoVacuumPower = selectAutoPower;
            }

            // MES 对接（机器级：开关/URL/超时/鉴权/重试；触发器/映射/静态字段跟项目，
            // 由下面的 ApplyOverlay 从 Policy.json 覆盖——非法字符串同样兜底缺省）。
            if (bool.TryParse(System.Configuration.ConfigurationManager.AppSettings["MesEnabled"], out bool mesEnabled))
            {
                config.MesEnabled = mesEnabled;
            }
            if (bool.TryParse(System.Configuration.ConfigurationManager.AppSettings["MesMockEnabled"], out bool mesMock))
            {
                config.MesMockEnabled = mesMock;
            }
            string mesEndpoint = System.Configuration.ConfigurationManager.AppSettings["MesEndpoint"];
            if (mesEndpoint != null) config.MesEndpoint = mesEndpoint.Trim();
            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["MesTimeoutMs"], out int mesTimeout))
            {
                config.MesTimeoutMs = Math.Max(500, mesTimeout);
            }
            string mesAuth = System.Configuration.ConfigurationManager.AppSettings["MesAuthType"];
            if (!string.IsNullOrWhiteSpace(mesAuth))
            {
                string a = mesAuth.Trim();
                config.MesAuthType = (a.Equals("Bearer", StringComparison.OrdinalIgnoreCase)
                    || a.Equals("Basic", StringComparison.OrdinalIgnoreCase)) ? a : "None";
            }
            string mesToken = System.Configuration.ConfigurationManager.AppSettings["MesAuthToken"];
            if (mesToken != null) config.MesAuthToken = mesToken;
            string mesUser = System.Configuration.ConfigurationManager.AppSettings["MesAuthUser"];
            if (mesUser != null) config.MesAuthUser = mesUser;
            string mesPass = System.Configuration.ConfigurationManager.AppSettings["MesAuthPassword"];
            if (mesPass != null) config.MesAuthPassword = mesPass;
            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["MesRetryCount"], out int mesRetry))
            {
                config.MesRetryCount = Math.Max(0, mesRetry);
            }
            if (int.TryParse(System.Configuration.ConfigurationManager.AppSettings["MesRetryIntervalMs"], out int mesRetryIv))
            {
                config.MesRetryIntervalMs = Math.Max(0, mesRetryIv);
            }
            // 自定义头 + 按事件分地址（机器级，自由文本；格式错误保存时拦，
            // 这里只做"读得到"，脏值上报时跳过——MesMapping 兜底）
            string mesHeaders = System.Configuration.ConfigurationManager.AppSettings["MesCustomHeaders"];
            if (mesHeaders != null) config.MesCustomHeaders = mesHeaders;
            string mesEpMap = System.Configuration.ConfigurationManager.AppSettings["MesEndpointMap"];
            if (mesEpMap != null) config.MesEndpointMap = mesEpMap;
            // 密钥解密进内存（文件里必须是 DPAPI 密文；明文=配错了，
            // 解密失败按空处理 + 记日志，绝不带着密文去当 token 发）
            string rawToken = System.Configuration.ConfigurationManager.AppSettings["MesAuthToken"];
            string rawPass = System.Configuration.ConfigurationManager.AppSettings["MesAuthPassword"];
            config.MesAuthToken = DecryptMesSecret("MesAuthToken", rawToken);
            config.MesAuthPassword = DecryptMesSecret("MesAuthPassword", rawPass);

            // 规则流程（机器缺省；项目 Policy.json 随后叠加覆盖）。
            // 字符串默认空（=禁用）；SkipVacuum 默认 false（=现状三阶段）。
            if (bool.TryParse(System.Configuration.ConfigurationManager.AppSettings["SkipVacuum"], out bool skipVacuum))
            {
                config.SkipVacuum = skipVacuum;
            }

            // 显示模式维度开关（机器缺省 false=三窗隐藏；项目 Policy.json 随后叠加）。
            // DisplayModes 字典本身无机器读取（与 MesTriggers 同口径：缺省空+叠加）。
            if (bool.TryParse(System.Configuration.ConfigurationManager.AppSettings["DisplayModeEnabled"], out bool dmEnabled))
            {
                config.DisplayModeEnabled = dmEnabled;
            }

            // 自由文本策略的机器缺省（App.config 同名 key；项目 Policy.json 随后叠加覆盖——
            // 以前这里没读，App.config 改这 7 项永不生效，与 DeviceConfig 注释矛盾，现补齐。
            // 直写赋值不用反射：反射传字面量会被混淆改名静默打断（见部署诊断约定）。）
            if (System.Configuration.ConfigurationManager.AppSettings["MesTriggers"] != null)
                config.MesTriggers = System.Configuration.ConfigurationManager.AppSettings["MesTriggers"];
            if (System.Configuration.ConfigurationManager.AppSettings["MesFieldMap"] != null)
                config.MesFieldMap = System.Configuration.ConfigurationManager.AppSettings["MesFieldMap"];
            if (System.Configuration.ConfigurationManager.AppSettings["MesStaticFields"] != null)
                config.MesStaticFields = System.Configuration.ConfigurationManager.AppSettings["MesStaticFields"];
            if (System.Configuration.ConfigurationManager.AppSettings["CustomAlarmRules"] != null)
                config.CustomAlarmRules = System.Configuration.ConfigurationManager.AppSettings["CustomAlarmRules"];
            if (System.Configuration.ConfigurationManager.AppSettings["CompleteExpression"] != null)
                config.CompleteExpression = System.Configuration.ConfigurationManager.AppSettings["CompleteExpression"];
            if (System.Configuration.ConfigurationManager.AppSettings["ReportColumns"] != null)
                config.ReportColumns = System.Configuration.ConfigurationManager.AppSettings["ReportColumns"];
            if (System.Configuration.ConfigurationManager.AppSettings["DisplayModes"] != null)
                config.DisplayModes = System.Configuration.ConfigurationManager.AppSettings["DisplayModes"];

            // 项目策略叠加（Projects/<当前项目>/Policy.json 覆盖同名机器缺省）
            ProjectPolicyStore.ApplyOverlay(config);
            // 真空确认超时负数钳制：手改 Policy.json 绕过保存校验时钳回缺省 15000
            // （0 是合法的"关闭"，只有负数算脏值；纯函数侧 ≤0 一律按关闭是防崩兜底）。
            if (config.VacuumConfirmTimeoutMs < 0)
            {
                config.VacuumConfirmTimeoutMs = 15000;
            }

            if (config.TotalInputs < config.TotalBarometers)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"配置警告: TotalInputs({config.TotalInputs}) < TotalBarometers({config.TotalBarometers})，将自动把 TotalInputs 纠正为 {config.TotalBarometers}");
                config.TotalInputs = config.TotalBarometers;
            }

            int minOutputs = config.TotalBarometers * 2;
            if (config.TotalOutputs < minOutputs)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"配置警告: TotalOutputs({config.TotalOutputs}) < TotalBarometers×2({minOutputs})，将自动把 TotalOutputs 纠正为 {minOutputs}");
                config.TotalOutputs = minOutputs;
            }

            // 配置项一致性校验：TotalBarometers 应等于 PanelRows × PanelColumns
            // 不匹配时记录警告（不阻止启动，但布局可能错位）
            int expectedTotal = config.PanelRows * config.PanelColumns;
            if (config.TotalBarometers != expectedTotal)
            {
                System.Diagnostics.Debug.WriteLine(
                    $"配置警告: TotalBarometers({config.TotalBarometers}) != PanelRows({config.PanelRows}) × PanelColumns({config.PanelColumns})={expectedTotal}");
            }

            return config;
        }

        /// <summary>
        /// 解密 MES 密钥配置（ MesAuthToken/MesAuthPassword 专用）：
        /// DPAPI 密文（"DPAPI:" 前缀）→ 明文进内存；无前缀的明文=配错，按空处理
        /// （项目未上线，不兼容明文——PasswordHasher 同先例）；
        /// 解密失败 → "" + Debug 日志（带着密文当 token 发一定 401，不如空着让问题浮现）。
        /// </summary>
        private static string DecryptMesSecret(string key, string raw)
        {
            if (raw == null) return "";
            if (!MesCrypto.IsProtected(raw))
            {
                if (raw.Length > 0)
                {
                    System.Diagnostics.Debug.WriteLine(
                        $"[MES密钥] {key} 非密文格式（明文不兼容），已按空处理，请重填后保存");
                }
                return "";
            }
            string dec = MesCrypto.Unprotect(raw);
            if (dec == null)
            {
                System.Diagnostics.Debug.WriteLine($"[MES密钥] {key} 解密失败，已按空处理（请重填后保存）");
                return "";
            }
            return dec;
        }

        /// <summary>
        /// 解析工艺策略枚举（）：
        /// 大小写不敏感（"warn"/"Warn" 都认）；空/非法/未定义值一律回 fallback
        /// （= 现状行为）——手改配置文件写错也不炸，SettingsForm 下拉选项保证正常路径全合法。
        /// </summary>
        private static T ParsePolicyEnum<T>(string raw, T fallback) where T : struct
        {
            if (string.IsNullOrWhiteSpace(raw)) return fallback;
            T parsed;
            if (Enum.TryParse<T>(raw.Trim(), true, out parsed)
                && Enum.IsDefined(typeof(T), parsed))
            {
                return parsed;
            }
            System.Diagnostics.Debug.WriteLine($"[工艺策略] 非法值 \"{raw}\" 已兜底为 {fallback}（{typeof(T).Name}）");
            return fallback;
        }

        /// <summary>
        /// 从 App.config 的 appSettings 读取 ushort
        /// 给新手的说明：
        /// - 有些寄存器地址习惯用十六进制表示（例如 0x1000）
        /// - 但 ConfigurationManager 读出来一定是字符串，所以这里同时支持：
        ///   1) "4096" 这种十进制写法
        ///   2) "0x1000" 这种十六进制写法
        /// </summary>
        private bool TryParseUShortFromAppSettings(string key, out ushort value)
        {
            value = 0;
            string raw = System.Configuration.ConfigurationManager.AppSettings[key];
            if (string.IsNullOrWhiteSpace(raw)) return false;

            if (raw.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                return ushort.TryParse(raw.Substring(2), System.Globalization.NumberStyles.HexNumber,
                    System.Globalization.CultureInfo.InvariantCulture, out value);
            }

            return ushort.TryParse(raw, out value);
        }

        /// <summary>
        /// 窗体加载完成事件
        /// 在窗体显示之前完成动态控件的创建；设备连接改到后台线程，避免首屏卡顿
        /// </summary>
        private void MainForm_Load(object sender, EventArgs e)
        {
            // 动态创建工位显示面板（根据配置的设备数量）
            CreateWorkstationPanels();

            // 窗口宽度变化时右侧按比例跟进（无自定义 json 才跟进，有则保持绝对值）。
            // 挂在分隔容器 Resize 上：只关心总宽变化（见 SplitContainerMain_Resize 内部防重复），
            // 用户手动拖分隔条不触发重算。先记当前宽为基准。
            _lastSplitWidth = splitContainerMain.Width;
            splitContainerMain.Resize += SplitContainerMain_Resize;
            // Load 时窗口可能还没最大化：主动按当前实际宽度对齐一次右侧，
            // 后续最大化/还原/拖边框都由 Resize 事件自动跟进。
            AdjustRightPanelWidth();

            // 【V2.1.3】工位设置回灌（必须在开始采集之前）：
            // 把项目目录里的 StationSettings.json（每台的配方/延时/烧屏时长/SN）灌进内存，
            // 否则重启后第一轮面板显示的是全局默认、启动时读不到每台的烧屏时长
            // → 客户要的"1-10 工位 4H、11-20 工位 8H"重启后静默失效。
            try
            {
                int loaded = _deviceManager.LoadStationSettingsFromCache();
                if (loaded > 0)
                {
                    WriteLog($"[工位设置] 已从项目文件回灌 {loaded} 个工位的设置（配方/延时/烧屏时长）");
                }
            }
            catch (Exception ex)
            {
                // 回灌失败不阻断启动（走全局默认继续跑），但要留痕
                WriteLog("[工位设置] 回灌失败：" + ex.Message);
            }

            // 【启动优化】原逻辑在 UI 线程同步执行 _deviceManager.Start()（连接气压表串口、
            // IO 耦合器、送风机 + 首次同步轮询全部 72 台气压表，串口/网线异常时可能耗时数秒）
            // 和 _scanner.Start()，导致窗体显示前明显卡顿。现改为后台线程执行：
            // - 界面立即显示，采集/扫码枪在后台陆续就绪；
            // - DeviceManager 内部定时器为 System.Timers.Timer（线程池触发），
            //   所有事件已自行 BeginInvoke 封送，后台调用 Start() 线程安全。
            StartDevicesInBackground();
            // 启动定时器更新状态栏时间显示
            timerTime.Start();

            // 授权计时器（与 HJVision 的 HashTimer 一致：1 小时一格，
            // 新设备/过期弹框 + 置灰用户权限入口，不阻断启动与生产）。
            // 先补空模板（缺文件才建，已有激活绝不覆盖）：厂商只填值，不用记文件名。
            Services.SoftwareActivation.EnsureIniTemplate();
            hashTimer.Start();

            // 顶栏状态列按内容定宽（首显即对；行高/字体此时就绪，
            // 文本变更三处各自重算，这里只管首显）。
            LayoutHeaderColumns();
        }

        /// <summary>
        /// 后台启动设备管理器与扫码枪（【启动优化】）
        /// - 扫码枪先行（UI 线程直接 Start：内部已非阻塞，建定时器+窗口后立即返回，
        ///   WMI 识别走线程池，与 72 台采集并行，不再排队等首轮轮询）；
        /// - _deviceManager.Start()：连接气压表/IO耦合器/送风机 + 定时器 + 连接事件，
        ///   首轮 72 台采集放后台（Start 内部 Task），耗时步骤放后台；
        /// 完成后切回 UI 线程刷新顶部"通讯模块状态"与状态栏"扫码枪"状态。
        /// 注意：ScannerService 的 Start() 必须在 UI 线程执行——它内部会创建
        /// System.Windows.Forms.Timer（重连/心跳）和 DeviceChangeWindow（NativeWindow，
        /// 用于接收 WM_DEVICECHANGE 热插拔消息），两者都依赖 UI 消息泵；
        /// 在 Task.Run 后台线程执行会导致定时器与热插拔监听失效，扫码枪无法自动重连。
        /// 本方法由 MainForm_Load（UI 线程）调用，正好满足该约束。
        /// </summary>
        private void StartDevicesInBackground()
        {
            // 扫码枪先行：UI 线程直接启动（非阻塞，毫秒级返回；未启用内部跳过）。
            // 与下面设备采集并行：无扫码枪现场的 WMI 搜索不再卡住气压表/送风机状态刷新。
            try
            {
                _scanner?.Start();
            }
            catch (Exception ex)
            {
                WriteLog($"扫码枪启动异常：{ex.Message}");
            }

            Task.Run(() =>
            {
                // 启动设备管理器（开始数据采集）
                // Start 只要求"气压表串口"连通；耦合器/送风机断开不影响压力采集，
                // 具体哪一步连不上会通过 OnDiagnostic 事件写进 LOG。
                bool started = false;
                try
                {
                    started = _deviceManager.Start();
                }
                catch (Exception ex)
                {
                    WriteLogOnUi($"设备启动异常：{ex.Message}");
                }

                if (!started)
                {
                    // 启动失败（气压表串口没连上）：把原因写到 LOG，方便现场排查
                    WriteLogOnUi($"设备启动失败：{_deviceManager.LastStartupError}");
                }

                // 顶部"通讯模块状态"只反映 IO 耦合器（阀/载台电控制）是否连接，
                // 不再用"气压表串口是否连上"冒充。Start() 内部已同步触发
                // OnConnectionStatusChanged 事件（数据源 = 耦合器），这里再按实际状态兜底刷新一次。
                // 同时刷新状态栏"扫码枪"连接状态（已连接/未连接/未启用）。
                RunOnUi(() =>
                {
                    if (IsDisposed || Disposing) return;
                    _commConnected = _deviceManager.IsIoConnected;
                    UpdateConnectionStatus();
                    RefreshScannerStatus();
                });

                // 断电恢复：启动完成后检查有没有上次未完成的老化任务，
                // 有则切回 UI 线程弹窗询问"整台重测 / 放弃"。
                RunOnUi(() =>
                {
                    if (IsDisposed || Disposing) return;
                    CheckPendingSessionOnStartup();
                });
            });
        }

        /// <summary>
        /// 断电恢复检查（，UI 线程调用）
        /// 【场景】异常断电/程序崩溃时，在测工位的阀与电源在耦合器上还保持最后状态，
        /// 任务参数快照存在 TestSession.json。重启后在这里发现快照并询问操作员：
        /// - 选"是"：对每台按中断前的定格参数【整台重测】（重新开阀→抽真空→延时→
        ///   上电→满时长老化）。老化讲究连续性，断电期间产品状态未知，不续跑剩余时长；
        /// - 选"否"：安全关闭这些工位的阀与电源并删除快照（不能放着不管——
        ///   耦合器 DO 不会随程序退出自动复位）。
        /// </summary>
        private void CheckPendingSessionOnStartup()
        {
            TestSession session = _deviceManager.LoadPendingSession();
            if (session == null) return;
            int agingCount = session.Stations != null ? session.Stations.Count : 0;
            int prePoweredCount = session.PrePowered != null ? session.PrePowered.Count : 0;
            if (agingCount == 0 && prePoweredCount == 0) return;

            // 【V2.1.3】两类台分开说清（在测老化任务 / 勾选联动已上电）：
            // 两类的"恢复"动作不同（前者重新投入老化，后者只恢复通电待开始），
            // 混成一句"未完成的工位"会让操作员不知道恢复后是什么状态。
            var lines = new System.Collections.Generic.List<string>();
            if (agingCount > 0)
            {
                var idList = string.Join("、", session.Stations.ConvertAll(s => s.DeviceId));
                lines.Add($"· {agingCount} 台老化测试未完成：{idList}");
            }
            if (prePoweredCount > 0)
            {
                lines.Add($"· {prePoweredCount} 台由勾选联动通着电（真空开着、载台带电，尚未开始烧屏）："
                    + string.Join("、", session.PrePowered));
            }

            // 恢复文案跟随 PowerLossPolicy：续跑（重抽真空+补剩余）/ 整台重测
            bool resume = (_config.PowerLossPolicy == PowerLossPolicy.ResumeRemaining);
            string resumeLine = "";
            if (agingCount > 0)
            {
                resumeLine = resume
                    ? "【是】恢复测试 —— 这些台将重抽真空，按中断时刻的剩余时长补足老化（断电期间不计）\n"
                    : "【是】恢复测试 —— 这些台将按原参数整台重新老化（推荐，老化要求连续性）\n";
            }
            if (prePoweredCount > 0)
            {
                resumeLine += "【是】联动台将重新开真空+上电，等点【开始运行】起算烧屏倒计时\n";
            }
            string abandonLine = agingCount > 0
                ? "【否】放弃任务 —— 关闭这些工位的真空阀与载台电"
                : "【否】放弃 —— 关闭这些工位的真空阀与载台电";

            DialogResult r = MessageBox.Show(
                $"检测到上次退出时有工位未收尾：\n\n" +
                $"批号：{(string.IsNullOrEmpty(session.LotNumber) ? "（无批号）" : session.LotNumber)}\n" +
                string.Join("\n", lines) + "\n\n" +
                resumeLine +
                abandonLine,
                "断电恢复",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button1);

            if (r == DialogResult.Yes)
            {
                _deviceManager.RecoverSession(session);
                if (agingCount > 0)
                {
                    WriteLog(resume
                        ? $"[断电恢复] {agingCount} 台已投入续跑（重抽真空+补足剩余时长）"
                        : $"[断电恢复] {agingCount} 台已重新投入测试（整台重测）");
                }
                if (prePoweredCount > 0)
                {
                    WriteLog($"[断电恢复] {prePoweredCount} 台勾选联动已上电的工位已恢复通电（等待开始烧屏）");
                }
            }
            else
            {
                _deviceManager.DiscardSession(session);
                WriteLog($"[断电恢复] 已放弃 {agingCount + prePoweredCount} 台未收尾工位，阀与电源已关闭");
            }
        }

        /// <summary>切换到 UI 线程写日志（后台线程调用时使用，避免跨线程访问控件）</summary>
        private void WriteLogOnUi(string message)
        {
            RunOnUi(() => WriteLog(message));
        }

        /// <summary>切 UI 线程执行（退出期/已释放直接丢弃，一个异常都不抛；只用 BeginInvoke，禁同步 Invoke）</summary>
        private void RunOnUi(Action action)
        {
            if (action == null) return;
            if (_mainClosing || IsDisposed || Disposing) return;
            try
            {
                if (!IsHandleCreated) return;
                if (InvokeRequired) BeginInvoke(action);
                else action();
            }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }

        /// <summary>
        /// 装配工位网格：8列×9行＋行全选列合并为 1 个自绘 <see cref="WorkstationGridView"/>
        /// （双向铺满一屏），外层普通 Panel 托管（无滚动条；别用 FlowLayoutPanel，它不认 Dock=Fill）。
        /// </summary>
        private void CreateWorkstationPanels()
        {
            // 先释放旧控件再清集合：Clear 只摘父子关系，孤儿进终结器线程会炸；
            // 逐个 Dispose 会改集合致枚举跳过，一律走 ControlDisposeHelper（快照后释放）。
            ControlDisposeHelper.DisposeAllAndClear(splitContainerMain.Panel1.Controls);

            var scrollContainer = new Panel();
            scrollContainer.Dock = DockStyle.Fill;
            scrollContainer.AutoScroll = false;
            EnableDoubleBuffering(scrollContainer);

            _gridView = new WorkstationGridView();
            _gridView.Configure(_config.PanelColumns, _config.PanelRows, _config.TotalBarometers);
            // 电流行开关（UsePowerMeter；改后重启生效）：开=面板加"电流："行（144→160），关=原布局
            _gridView.ShowCurrentRow = _config.UsePowerMeter;

            // 画布跟随主题（语义状态色两边不动，见 SetDarkMode）
            _gridView.SetDarkMode(ThemeManager.IsDark);

            // 点哪台开哪台设置窗（不看选中集）；行全选等内部动作转 LOG（具名方法，可退订）
            _gridView.OnSetClicked += Panel_OnSetClicked;
            _gridView.OnLog += GridView_OnLog;
            // 勾选联动（客户 2026-12 需求）：勾选工位自动开真空+电源，取消勾选关真空+下电。
            // 由网格抛事件（网格是唯一知道"哪几台的勾选状态变了"的地方），这里转设备管理器写 IO。
            _gridView.OnSelectionChanged += GridView_OnSelectionChanged;

            scrollContainer.Controls.Add(_gridView);
            splitContainerMain.Panel1.Controls.Add(scrollContainer);
        }

        /// <summary>
        /// 反射开双缓冲（DoubleBuffered 是受保护属性，直接访问不到；消重绘闪烁）。
        /// </summary>
        /// <param name="control">目标控件</param>
        private static void EnableDoubleBuffering(Control control)
        {
            if (control == null) return;
            var prop = typeof(Control).GetProperty("DoubleBuffered",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (prop != null && prop.CanWrite)
            {
                prop.SetValue(control, true, null);
            }
        }

        /// <summary>
        /// 采集周期完成 → 一次刷全部面板（后台线程回调，入口先拦释放/退出期，再 BeginInvoke 上 UI）。
        /// </summary>
        private void DeviceManager_OnBatchDataUpdated(object sender, BarometerData[] allData)
        {
            if (_mainClosing || this.IsDisposed || this.Disposing) return;
            if (allData == null || allData.Length == 0) return;

            try
            {
                // 使用 BeginInvoke 异步投递到 UI 线程（不阻塞后台采集线程）
                // 【修复 H9】TargetParameterCountException 参数计数不匹配
                // 【问题原因】
                // Control.BeginInvoke 的签名是：BeginInvoke(Delegate method, params object[] args)
                // 当传入的第二个参数 allData 是 BarometerData[] 类型时，
                // 由于数组协变规则（BarometerData[] 可隐式转换为 object[]），
                // 编译器会把 allData 当作 params object[] 的展开值直接传入，
                // 即把数组中的每个 BarometerData 元素都当作委托的一个参数。
                // 这导致委托被调用时实际收到 N 个参数（N=allData.Length，如72个），
                // 而 Action<BarometerData[]> 只接受 1 个参数（一个 BarometerData[]），
                // 参数个数不匹配 → 抛出 TargetParameterCountException。
                // 【修复方法】
                // 显式构造一个 object[] 数组，把 allData 作为它的唯一元素传入：
                //   new object[] { allData }
                // 这样 BeginInvoke 内部调用 DynamicInvoke 时，
                // 会用 object[0]（即 allData 本身）作为委托的唯一参数，
                // 与 Action<BarometerData[]> 的签名匹配。
                //
                if (this.InvokeRequired)
                {
                    this.BeginInvoke(
                        new Action<BarometerData[]>(UpdateAllPanels),
                        new object[] { allData });
                }
                else
                {
                    UpdateAllPanels(allData);
                }
            }
            catch (ObjectDisposedException)
            {
                // 窗体已释放，忽略此异常
                // 【注意】ObjectDisposedException 继承自 InvalidOperationException，
                // 必须先 catch 子类异常，否则会被父类 catch 提前捕获（CS0160 编译错误）
            }
            catch (InvalidOperationException)
            {
                // 窗体在 BeginInvoke 前刚好释放，忽略此异常
            }
        }

        /// <summary>
        /// 首轮全量广播是否到过（V1.103：到之前在线标签显示"扫描中"，到了切"在线"）
        /// </summary>
        private bool _firstBatchDone;

        /// <summary>
        /// 气压表轮询进度处理（V1.103 离线加速：慢轮询时在线数实时爬，首轮显示"扫描中"）
        /// 后台线程触发，BeginInvoke 切 UI（H9 参数展开坑：显式包 object[]）。
        /// </summary>
        private void DeviceManager_OnScanProgress(object sender, BarometerScanProgressEventArgs e)
        {
            if (_mainClosing || this.IsDisposed || this.Disposing) return;
            if (e == null) return;
            try
            {
                if (this.InvokeRequired)
                {
                    this.BeginInvoke(
                        new Action<BarometerScanProgressEventArgs>(UpdateOnlineLabelLive),
                        new object[] { e });
                }
                else
                {
                    UpdateOnlineLabelLive(e);
                }
            }
            catch (ObjectDisposedException)
            {
                // 窗体已释放，忽略
            }
            catch (InvalidOperationException)
            {
                // 窗体在 BeginInvoke 前刚好释放，忽略
            }
        }

        /// <summary>
        /// 实时刷状态栏在线数（V1.103：只动在线标签，不碰面板/运行状态，轻量高频可刷）
        /// 首轮完成前显示"扫描中 M/N"（不等整轮），之后与 UpdateRunStatusSummary 同口径"在线 M/N"。
        /// 0 台红色只在首轮完成后判（扫描中途的 0 是"还没扫到"，不是"全离线"，不变红闪）。
        /// </summary>
        /// <param name="e">扫描进度（后台已算好在线数，UI 只管显示）</param>
        private void UpdateOnlineLabelLive(BarometerScanProgressEventArgs e)
        {
            if (_mainClosing || this.IsDisposed || this.Disposing) return;
            toolStripStatusLabelOnline.Text = (e.IsFirstPoll && !_firstBatchDone)
                ? $"扫描中: {e.OnlineCount}/{e.Total}"
                : $"在线: {e.OnlineCount}/{_config.TotalBarometers}";
            toolStripStatusLabelOnline.ForeColor = (e.OnlineCount == 0 && _firstBatchDone)
                ? Color.Red
                : SystemColors.ControlText;
        }

        /// <summary>
        /// 单台快速跟踪增量更新事件处理（）
        /// IO 触发后高频补读指定工位，每读到一次触发一次。
        /// 【注意】此方法由快速跟踪定时器的后台线程调用，必须用 BeginInvoke
        /// 切到 UI 线程更新对应面板；仅刷新该台，不影响其它面板。
        /// </summary>
        private void DeviceManager_OnQuickTrackDataUpdated(object sender, BarometerData data)
        {
            // 窗体已释放或正在释放时直接返回，避免 Invoke 抛 ObjectDisposedException
            // 加 _mainClosing（同 BatchData）。
            if (_mainClosing || this.IsDisposed || this.Disposing) return;

            // 防御性检查：数据为空时直接返回
            if (data == null) return;

            try
            {
                if (this.InvokeRequired)
                {
                    // 显式包成 object[]，避免 H9 参数展开陷阱
                    this.BeginInvoke(
                        new Action<BarometerData>(UpdateSinglePanel),
                        new object[] { data });
                }
                else
                {
                    UpdateSinglePanel(data);
                }
            }
            catch (ObjectDisposedException)
            {
                // 窗体已释放，忽略此异常
            }
            catch (InvalidOperationException)
            {
                // 窗体在 BeginInvoke 前刚好释放，忽略此异常
            }
        }

        /// <summary>
        /// 更新单个面板显示（，快速跟踪专用）
        /// 按设备编号找到对应面板并调用其 UpdateData 方法，只刷新触发 IO 的那台。
        /// </summary>
        /// <param name="data">该工位最新数据</param>
        private void UpdateSinglePanel(BarometerData data)
        {
            // 窗体已释放则不更新
            // 加 _mainClosing/Disposing（排队回调关后丢弃）。
            if (_mainClosing || this.IsDisposed || this.Disposing || data == null) return;

            if (_gridView != null)
            {
                _gridView.UpdateSingle(data);
            }
        }

        /// <summary>
        /// 批量更新所有面板数据显示
        /// 一次调用完成所有面板更新，减少 UI 线程切换次数
        /// </summary>
        /// <param name="allData">本次采集的所有气压表数据</param>
        private void UpdateAllPanels(BarometerData[] allData)
        {
            // 窗体已释放则不更新
            // 加 _mainClosing/Disposing（同上）。
            if (_mainClosing || this.IsDisposed || this.Disposing || allData == null) return;

            if (_gridView != null)
            {
                _gridView.UpdateAll(allData);
            }

            // 首轮全量广播到了：在线标签切回"在线"口径（V1.103，进度事件不再显示"扫描中"）
            _firstBatchDone = true;

            // 顺便更新右侧整机状态汇总（测试中 N 台 / 在线 M / 报警 Z）
            UpdateRunStatusSummary();
        }

        /// <summary>
        /// 送风机数据更新事件处理（）
        /// 【线程安全】此事件在送风机独立定时器的后台线程触发，
        /// 必须用 BeginInvoke 切到 UI 线程更新控件。
        /// 【易踩的坑（H9）】BeginInvoke(Delegate, params object[] args) 会把参数数组展开。
        /// 如果直接传 data（FanData 类型），会按数组协变规则被当成 object[] 展开，
        /// 导致"参数个数不匹配"异常。必须显式包成 new object[] { data }。
        /// </summary>
        private void DeviceManager_OnFanDataUpdated(object sender, FanData data)
        {
            // 窗体已释放或正在释放时直接返回
            // 加 _mainClosing（同 BatchData）。
            if (_mainClosing || this.IsDisposed || this.Disposing) return;

            try
            {
                if (this.InvokeRequired)
                {
                    // 用 new object[] { data } 包裹，避免 H9 参数展开陷阱
                    this.BeginInvoke(
                        new Action<FanData>(UpdateFanDisplay),
                        new object[] { data });
                }
                else
                {
                    UpdateFanDisplay(data);
                }
            }
            catch (ObjectDisposedException)
            {
                // 窗体已释放，忽略
            }
            catch (InvalidOperationException)
            {
                // 窗体在 BeginInvoke 前刚好释放，忽略
            }
        }

        /// <summary>
        /// 更新送风机监视区显示（）
        /// 显示：运行状态 / 设置温度（控制屏设定值） / 当前温度（控制屏当前温度，唯一探头）。
        /// 下部温度已按需求删除（后续加装下部探头再加）。送风机这边不关注湿度。
        /// data 为 null 表示通讯失败/离线。
        /// 【运行状态文字颜色约定（V1.16.1）】
        /// - 未连接（通讯失败/离线）= 红
        /// - 定值启动 / 程式运行中 / 已连接 = 绿（在转/在线都是绿色）
        /// - 定值停止 / 程式停止 = 灰
        /// - 未启用（配置关掉送风机）= 灰
        /// </summary>
        private void UpdateFanDisplay(FanData data)
        {
            if (this.IsDisposed) return;
            // 缓存最近一帧给蜂鸣判定：真空报警事件可能先于/晚于送风机轮询到达，
            // 两路报警源都要能立刻参与"响不响"的组合判断（未启用风机时 data 为 null）。
            _lastFanData = data;

            // 报警蜂鸣驱动放在分支之前：未启用/离线也要走一次组合判定
            // （离线时超温源"未知"，由 ShouldHoldAlarmBuzzer 决定保持还是收尾）。
            UpdateAlarmBuzzer();

            // 未启用送风机（配置 FanEnabled=false）
            if (!_deviceManager.IsFanEnabled)
            {
                lblFanState.Text = "未启用";
                lblFanState.ForeColor = Color.Gray;
                lblSetTemp.Text = "---";
                lblUpperTemp.Text = "---";
                return;
            }

            // 通讯失败 / 离线 → "未连接"（红）
            if (data == null)
            {
                lblFanState.Text = "未连接";
                lblFanState.ForeColor = Color.Red;
                lblSetTemp.Text = "---";
                lblUpperTemp.Text = "---";
                return;
            }

            // 运行状态文本 + 颜色（V1.16.1：按用户需求统一为 定值启动/定值停止/已连接 等）
            string stateText;
            Color stateColor;
            switch (data.RunState)
            {
                case FanRunState.FixedValueRunning:
                    stateText = "定值启动";     // 定值运行中 → 显示"定值启动"（绿）
                    stateColor = Color.Green;
                    break;
                case FanRunState.ProgramRunning:
                    stateText = "程式运行中";   // 程式模式运行（绿，与"在转=绿色"一致）
                    stateColor = Color.Green;
                    break;
                case FanRunState.FixedValueStopped:
                    stateText = "定值停止";     // 定值停止（灰）
                    stateColor = Color.Gray;
                    break;
                case FanRunState.ProgramStopped:
                    stateText = "程式停止";     // 程式模式停止（灰）
                    stateColor = Color.Gray;
                    break;
                default:
                    stateText = "已连接";       // 在线但状态未知 → 归为"已连接"（绿）
                    stateColor = Color.Green;
                    break;
            }
            lblFanState.Text = stateText;
            lblFanState.ForeColor = stateColor;

            // ===== 两项温度显示（V1.16.1：下部温度已删除） =====
            // 设置温度 = 控制屏的温度设定值（厂商控制屏设定，上位机只读）
            lblSetTemp.Text = $"{data.TempSetpoint:F2} °C";

            // 当前温度 = 控制屏当前温度（目前唯一探头，数据源就是设备的当前温度寄存器）
            lblUpperTemp.Text = $"{data.Temperature:F2} °C";

            // 当前温度颜色按"与设置温度的偏差"显示（控件由 TextBox 改为 Label，
            // 避免 ReadOnly 文本框获得焦点/文字选中时 ForeColor 被高亮色覆盖而不生效）：
            // 高于设置温度（lblSetTemp）→ 红（偏热，风扇需加强降温）；不高于 → 绿（正常/已到温）。
            // 原来按固定告警上限 FanTempAlarmLimitC 判断，现场更关心相对"设置温度"的高低。
            if (data.Temperature > data.TempSetpoint)
            {
                lblUpperTemp.ForeColor = Color.Red;
            }
            else
            {
                lblUpperTemp.ForeColor = Color.Green;
            }

            // 送风机温度安全告警：超过配置上限 FanTempAlarmLimitC →
            // 仅记日志提示（不覆盖上面按设置温度显示的颜色）。
            // 【大扫荡】探头失效（NaN）边沿记"传感器无效"：以前 NaN 比较恒 false，
            // 超温保护静默致盲，全程无任何一行说明。NaN 不当超温（误停产线更糟），
            // 但必须明示"保护已盲"，恢复有效即复位边沿。
            if (float.IsNaN(data.Temperature))
            {
                if (!_fanTempInvalidLogged)
                {
                    _fanTempInvalidLogged = true;
                    WriteLog("[送风机] 温度传感器无效（读数 NaN）" +
                        (_config.FanTempShutdownEnabled
                            ? "，超温联停已盲！请检查送风机通讯/探头"
                            : "，温度告警暂停，请检查送风机通讯/探头"));
                }
            }
            else
            {
                _fanTempInvalidLogged = false;
                if (_config.FanTempAlarmLimitC > 0 && data.Temperature > _config.FanTempAlarmLimitC)
                {
                    if (data.Temperature > _fanTempAlarmLoggedThreshold)
                    {
                        // 只在第一次超过新阈值时记日志，避免每秒重复记录
                        _fanTempAlarmLoggedThreshold = data.Temperature;
                        WriteLog($"[送风机] 上部温度 {data.Temperature:F1}°C 超过告警上限 {_config.FanTempAlarmLimitC:F1}°C");
                    }
                }
            }

            // 超温全线联停：烧屏架 72 台 24h 点亮，超温是火灾级风险。
            // 开关 FanTempShutdownEnabled 默认 false = 现状（只记日志）；现场答完 Q16 打开即生效，
            // 不用二次开发。边沿触发：停过一次后必须回温（≤上限）才允许再停，避免每秒重复停；
            // StopTesting 空数组是 no-op，无在测时只记一行日志。
            if (AgingSequencer.IsFanOverTempShutdown(
                data.Temperature, _config.FanTempAlarmLimitC, _config.FanTempShutdownEnabled)
                && !AgingSequencer.ShouldSuppressAlarm(_config.MuteAllAlarms))
            {
                if (!_fanShutdownTriggered)
                {
                    _fanShutdownTriggered = true;
                    int[] testing = _deviceManager.GetTestingDeviceIds();
                    try
                    {
                        _deviceManager.StopTesting(testing);
                        WriteLog($"[送风机] 上部温度 {data.Temperature:F1}°C 超限，全线联停（{testing.Length} 台，" +
                            "手动复位/重启动前请先排查温控）");
                    }
                    catch (Exception ex)
                    {
                        // 【V2.1.3】下发失败不能抛到 UI 事件循环（未处理异常 = 程序崩）：
                        // 超温联停是保护动作，写失败要在日志里说清"部分台可能仍带电"，不能装作停了。
                        WriteLog($"[送风机] 上部温度 {data.Temperature:F1}°C 超限，全线联停**下发失败**：{ex.Message}" +
                            "（部分台可能仍带电，请检查耦合器后手动停止）");
                    }
                }
            }
            else
            {
                _fanShutdownTriggered = false;
            }
        }

        /// <summary>
        /// 已记录过的送风机温度告警阈值（避免重复写日志）
        /// </summary>
        private float _fanTempAlarmLoggedThreshold = 0f;

        /// <summary>
        /// 温度传感器无效边沿锁（【大扫荡】NaN 记一次，恢复有效即复位）。
        /// </summary>
        private bool _fanTempInvalidLogged = false;

        /// <summary>
        /// 超温全线联停边沿锁（）：true=本次超温已停过，回温（≤上限）后自动复位 false。
        /// 避免超温期间每秒重复执行 StopTesting + 刷屏写日志。
        /// </summary>
        private bool _fanShutdownTriggered = false;

        // =====================================================================
        // 报警蜂鸣器（2.0.9 起超温/真空异常分开，各用各的蜂鸣器互不合并）
        // 硬件：两个蜂鸣器分别接 IO 耦合器 DO 输出点；点位超温=FanBuzzerDoPoint、
        // 真空=VacuumBuzzerDoPoint（0=未接，不写任何通道，只记提示日志让观众知道还得配点位）；
        // 方式各配一份：超温=FanBuzzerMode、真空=VacuumBuzzerMode，三档 Level 持续响（默认）/
        // Pulse 短鸣一声 / Intermittent 断续响；响不响另有开关 FanTempAlarmBuzzerEnabled /
        // VacuumAlarmBuzzerEnabled（默认 true），报警全关 MuteAllAlarms 压制两路。
        // 判定本体是纯函数 AgingSequencer.ShouldFanBuzzerAlarm / ShouldVacuumBuzzerAlarm /
        // ShouldHoldAlarmBuzzer（回归直接断言），本文件只做边沿锁、方式轮转、收尾这些"执行"。
        // 两路驱动逻辑完全同构，抽 AlarmBuzzerChannel 一个类承载，不许各写一份。
        // 写 IO 走 DeviceManager.SetOutput：内部未连接只发 OnError 不写通道、连接异常吞掉标记
        // 断连（ModbusTcpIoController.WriteOutput），不会炸本线程。
        // =====================================================================

        /// <summary>短鸣一声时长（秒，Pulse 档响这么久自动停；两路共用同一节奏）。</summary>
        private const int FanBuzzerPulseSeconds = 3;

        /// <summary>断续响每相位时长（秒，Intermittent 档响这么久→停这么久循环；两路共用）。</summary>
        private const int FanBuzzerCycleSeconds = 2;

        /// <summary>超温蜂鸣通道（点位/方式以闭包从 _config 每次现取，热改配置立即生效）。</summary>
        private readonly AlarmBuzzerChannel _fanBuzzer;

        /// <summary>真空蜂鸣通道（与超温同构，独立边沿锁与定时器）。</summary>
        private readonly AlarmBuzzerChannel _vacuumBuzzer;

        /// <summary>日志路名（超温/真空启动与停止日志按它区分两路）。</summary>
        private const string FanBuzzerChannelTitle = "超温蜂鸣器";
        private const string VacuumBuzzerChannelTitle = "真空蜂鸣器";

        /// <summary>
        /// 当前存在真空异常提醒的工位集合（真空蜂鸣器的报警源；集合非空且开关开=真空路应响）。
        /// 【只在 UI 线程读写】报警事件经 BeginInvoke 汇入；复位/停止/急停/重新启动走解除事件移除。
        /// 不在响的时候清空必然导致"另一路还在报警却被静默"——分开两路后真空蜂鸣器只看本集合，
        /// 超温蜂鸣器不再受它牵连，但本集合仍只按台解除、不整体覆盖（与报警灯同口径）。
        /// </summary>
        private readonly HashSet<int> _vacuumAlarmStations = new HashSet<int>();

        /// <summary>
        /// 最近一次送风机数据（超温蜂鸣判定用）。真空报警事件可能先于下一轮送风机数据到达，
        /// 没有这份缓存就只能等 1 秒轮询才响；风机未启用时为 null（真空蜂鸣器照常工作）。
        /// </summary>
        private FanData _lastFanData;

        /// <summary>
        /// 单路蜂鸣通道驱动：每路一个实例，承载"边沿锁 + 方式轮转 + 定时器 + 收尾"这套
        /// 与报警源无关的机制。点位/方式每次从 _config 现取（改配置立即生效），判定
        /// （该不该叫）全部留在 AgingSequencer 纯函数与 UpdateAlarmBuzzer，本类只认
        /// "要响/要停"两个指令，拿指令后保证"响了会停、停了停在 OFF、写不进会重试"。
        /// 【关窗竞态】定时器挂 components 容器随窗体释放，Tick 入口自查释放（V1.72 四模式②）。
        /// </summary>
        private sealed class AlarmBuzzerChannel
        {
            /// <summary>宿主窗体（嵌套类拿 components/设备/日志/主关旗全走它）。</summary>
            private readonly MainForm _host;

            /// <summary>本路配置取值闭包（每次现取 _config，热更配置立即生效）。</summary>
            private readonly Func<int> _doPointGetter;
            private readonly Func<FanBuzzerMode> _modeGetter;

            private readonly string _title;

            /// <summary>蜂鸣中边沿锁：true=本路报警已处理过（叫着/已短鸣过），收尾时复位 false。</summary>
            private bool _active;

            /// <summary>断续当前相位：true=正在响、false=在停（Tick 里翻转）。</summary>
            private bool _phaseOn;

            /// <summary>"IO 未连接写不进"边沿日志锁：连接恢复后才复位，未连接期间只记首次。</summary>
            private bool _unavailableLogged;

            /// <summary>"点位未接配置还开着"边沿日志锁：防止每次报警都刷一条提示。</summary>
            private bool _missingLogged;

            private System.Windows.Forms.Timer _timer;

            public AlarmBuzzerChannel(string title) { _title = title; }

            /// <summary>
            /// 实例化需宿主引用（readonly 字段不能在初始化器里用 this），在 MainForm 构造里创建：
            /// 点位/方式闭包按路注入（超温认 FanBuzzerDoPoint/FanBuzzerMode、真空认 Vacuum 系）。
            /// </summary>
            public AlarmBuzzerChannel(MainForm host, string title,
                Func<int> doPointGetter, Func<FanBuzzerMode> modeGetter)
            {
                _host = host;
                _title = title;
                _doPointGetter = doPointGetter;
                _modeGetter = modeGetter;
            }

            /// <summary>本路是否正处于蜂鸣流程中（供调用方判"该停了还停不停"）。</summary>
            public bool Running { get { return _active; } }

            /// <summary>
            /// 确保"应响"真的响了：已响不重复触发；点位未接/IO 未连接不置锁按下周期重试，
            /// 且各记一条一次性提示让现场知道缺什么。
            /// </summary>
            /// <param name="reason">触发原因（写日志，现场据此知道是哪路报警）</param>
            public void EnsureRunning(string reason)
            {
                if (_active) return;                       // 已在蜂鸣流程中（响着/已短鸣过/轮转中）
                MainForm host = _host;
                int point = _doPointGetter();
                if (point <= 0)
                {
                    // 未接蜂鸣器：不写任何通道；提示只记一次（下次报警不再刷屏），
                    // 手动让现场知道"开关开着但蜂鸣器没接线没配点位，要响请先配点位"。
                    if (!_missingLogged)
                    {
                        _missingLogged = true;
                        host.WriteLog($"[报警] {_title}未接（点位 0）：{reason}；只记日志不响，"
                            + "接线后在系统设置'老化测试业务'选择本蜂鸣器点位");
                    }
                    return;
                }
                if (!host._deviceManager.IsIoConnected)
                {
                    if (!_unavailableLogged)
                    {
                        _unavailableLogged = true;
                        host.WriteLog($"[报警] {_title}待触发但 IO 未连接（点位 {point}）：{reason}；连接后自动重试");
                    }
                    return;
                }

                FanBuzzerMode mode = _modeGetter();
                switch (mode)
                {
                    case FanBuzzerMode.Pulse:
                        // 短鸣一声：先响，PulseSeconds 秒后由 Tick 收尾自动停（本轮报警内不再触发）
                        host._deviceManager.SetOutput(point, true);
                        break;
                    case FanBuzzerMode.Intermittent:
                        // 断续响：先响，每 CycleSeconds 翻一个相位（响↔停），报警解除时收尾保证停在 OFF
                        host._deviceManager.SetOutput(point, true);
                        _phaseOn = true;
                        break;
                    default:
                        // 持续响（Level）：触发沿写一次 ON，不涉及定时器，报警解除沿写 OFF
                        host._deviceManager.SetOutput(point, true);
                        break;
                }

                // 写完立刻复查连接：这下发若因连接刚断而失败（内部吞异常置断连），
                // 不置锁 → 下个数据周期自动重试，蜂鸣器不会"锁上不响"
                if (!host._deviceManager.IsIoConnected) return;

                _active = true;
                if (mode != FanBuzzerMode.Level)
                {
                    EnsureTimer(host);
                    _timer.Interval =
                        (mode == FanBuzzerMode.Pulse
                            ? FanBuzzerPulseSeconds : FanBuzzerCycleSeconds) * 1000;
                    _timer.Start();
                }
                host.WriteLog($"[报警] {_title}启动（{mode}，点位 {point}）：{reason}；本路报警解除后自动停");
            }

            /// <summary>
            /// 停蜂鸣收尾（本路报警解除 / 报警全关压制 / 程序退出）：先停表再写 OFF，最后清锁。
            /// 没在蜂鸣流程或点位未接时是空操作（每周期刷新会带空参数进来，不能每次都真写一层）；
            /// IO 已断连时跳过写 OFF 只清锁（写也到不了设备，避免白白发错误事件），连接恢复后
            /// 若报警仍在会重新走触发流程。
            /// </summary>
            /// <param name="reason">停止原因（写进日志，让现场知道为什么安静了）</param>
            public void FinishIfRunning(string reason)
            {
                MainForm host = _host;
                StopTimer();
                bool wasActive = _active;
                _active = false;
                _phaseOn = false;
                int point = _doPointGetter();
                if (wasActive && point > 0 && host._deviceManager.IsIoConnected)
                {
                    host._deviceManager.SetOutput(point, false);
                    host.WriteLog($"[报警] {_title}停止（{reason}）");
                }
            }

            /// <summary>IO 重连后的残留补写：本路不该响却发现可能还响着（断连期间 OFF 没写进），幂等写 OFF。</summary>
            public void WriteOffIfIdle()
            {
                if (_active) return;
                MainForm host = _host;
                int point = _doPointGetter();
                if (point > 0 && host._deviceManager.IsIoConnected)
                {
                    host._deviceManager.SetOutput(point, false);
                }
            }

            /// <summary>每轮判定周期末复位"未连接/未接点位"日志边沿（连接恢复后允许再记下一次）。</summary>
            public void ResetLogEdges()
            {
                _unavailableLogged = false;
                _missingLogged = false;
            }

            /// <summary>懒建本路定时器（挂 components 容器随窗体自动释放；Tick 入口自查释放防关窗竞态）。</summary>
            private void EnsureTimer(MainForm host)
            {
                if (_timer != null) return;
                _timer = new System.Windows.Forms.Timer(host.components);
                _timer.Tick += Timer_Tick;
            }

            /// <summary>
            /// 蜂鸣定时器到点：Pulse=响够自动停（锁保持 active，本路报警解除才清——本轮报警只叫一声）；
            /// Intermittent=翻相位（响↔停循环）。
            /// </summary>
            private void Timer_Tick(object sender, EventArgs e)
            {
                MainForm host = _host;
                if (host._mainClosing || host.IsDisposed || host.Disposing)
                {
                    // 关窗竞态自查（V1.72 四模式②）：定时器在关窗瞬间可能还排着一次 Tick
                    StopTimer();
                    return;
                }
                int point = _doPointGetter();
                if (point <= 0 || !_active)
                {
                    StopTimer();
                    return;
                }

                if (_modeGetter() == FanBuzzerMode.Pulse)
                {
                    StopTimer();
                    host._deviceManager.SetOutput(point, false);
                    return;
                }

                // Intermittent：翻相位（冲着"响↔停循环"来；收尾永远走 FinishIfRunning 完成 OFF）
                _phaseOn = !_phaseOn;
                host._deviceManager.SetOutput(point, _phaseOn);
            }

            /// <summary>停本路定时器（存在才停；不释放——挂 components 由窗体统一释放）。</summary>
            private void StopTimer()
            {
                if (_timer != null && _timer.Enabled) _timer.Stop();
            }
        }

        /// <summary>
        /// 报警蜂鸣决策与执行（在 UpdateFanDisplay 末尾、真空报警/解除事件里调用，UI 线程）。
        /// 【两路独立蜂鸣（2.0.9）】超温与真空异常各用各的蜂鸣器，互不合并：
        /// - 超温：`_lastFanData` 有效温度 &gt; FanTempAlarmLimitC → 超温蜂鸣器；
        /// - 真空异常：`_vacuumAlarmStations` 非空且 VacuumAlarmBuzzerEnabled → 真空蜂鸣器
        ///   （压力越限/真空建立超时/失压保持运行，只退那一台，不联停整线）。
        /// 每路各自"触发→响→解除→停"，一路解除不影响另一路还在响的提醒；
        /// 报警全关 MuteAllAlarms 压制两路（最高级静默）。
        /// 【超温温度未知不静默】超温功能启用但本轮读不到温度（风机离线/NaN）时保持现状
        /// （AgingSequencer.ShouldHoldAlarmBuzzer），读数恢复后按真实温度决定；在响继续响、没响不凭空开。
        /// 【真空未知无保持问题】真空源现状就是提醒集合本身（在不在报是一直看得见的），
        /// 集合空了就收尾，不需要"保持"。
        /// </summary>
        private void UpdateAlarmBuzzer()
        {
            if (_mainClosing || this.IsDisposed || this.Disposing) return;

            bool suppress = AgingSequencer.ShouldSuppressAlarm(_config.MuteAllAlarms);
            bool tempKnown = _lastFanData != null && !float.IsNaN(_lastFanData.Temperature);
            // 超温蜂鸣开关（FanTempAlarmBuzzerEnabled）在 ShouldFanBuzzerAlarm 内判定：
            // 关掉后超温这一路不参与超温蜂鸣器（只记报警日志）。真空路状态与它互不影响。
            bool fanOverTemp = tempKnown && AgingSequencer.ShouldFanBuzzerAlarm(
                _lastFanData.Temperature, _config.FanTempAlarmLimitC,
                _config.FanTempAlarmBuzzerEnabled, suppress);
            // 真空源的开关门控收进纯函数 ShouldVacuumBuzzerAlarm（真空路判定唯一口），
            // 这里只算"源在不在"；开关关=真空蜂鸣器这一路不响（只记报警日志），
            // 已经在集合里的台仍按解除事件移除不在此清空（清掉会把正在提醒的台的
            // 解除记录一起丢了，下一轮真空报警也就无从判"新报警"）。
            bool vacuumPending = _vacuumAlarmStations.Count > 0;
            bool vacuumShouldBuzz = AgingSequencer.ShouldVacuumBuzzerAlarm(
                vacuumPending, _config.VacuumAlarmBuzzerEnabled, suppress);

            // —— 超温蜂鸣器 ——
            if (fanOverTemp)
            {
                _fanBuzzer.EnsureRunning(BuildFanBuzzerReason());
            }
            else if (_fanBuzzer.Running)
            {
                // 温度未知且开关开着：保持现状，不因为"看不见温度"而静默（报警全关除外）
                if (!AgingSequencer.ShouldHoldAlarmBuzzer(
                    _config.FanEnabled, _config.FanTempAlarmBuzzerEnabled,
                    _config.FanTempAlarmLimitC, tempKnown, suppress))
                {
                    _fanBuzzer.FinishIfRunning(suppress ? "报警全关" : "超温已解除");
                }
            }

            // —— 真空蜂鸣器（源只有提醒集合，集合空即收尾，无"保持"分支）——
            if (vacuumShouldBuzz)
            {
                _vacuumBuzzer.EnsureRunning(BuildVacuumBuzzerReason());
            }
            else if (_vacuumBuzzer.Running)
            {
                _vacuumBuzzer.FinishIfRunning(suppress ? "报警全关" : "真空异常已解除");
            }

            // 本路"没有触发诉求且已停"时复位一次性日志边沿（未连接/未接点位提示重开记录权）。
            // 保持期不能复位：温度未知+IO 未连接时若每轮复位，下轮会再记一条同样提示刷日志；
            // 报警源在期间也不复位（未连接边沿等这一轮报警彻底了账再允许下一次）。
            if (!fanOverTemp && !_fanBuzzer.Running) _fanBuzzer.ResetLogEdges();
            if (!vacuumShouldBuzz && !_vacuumBuzzer.Running) _vacuumBuzzer.ResetLogEdges();
        }

        /// <summary>拼超温蜂鸣启动原因（写日志用，现场据此判断是哪一路报警）。</summary>
        private string BuildFanBuzzerReason()
        {
            return $"超温 {_lastFanData.Temperature:F2}°C（上限 {_config.FanTempAlarmLimitC:F2}°C）";
        }

        /// <summary>拼真空蜂鸣启动原因（写日志用，现场据此判断是哪一路报警）。</summary>
        private string BuildVacuumBuzzerReason()
        {
            return $"真空异常 {_vacuumAlarmStations.Count} 台";
        }

        /// <summary>
        /// 真空异常事件处理（后台线程触发 → 切 UI 线程登记提醒台并刷新蜂鸣）。
        /// 只登记"哪几台在报警"，具体响不响交给 UpdateAlarmBuzzer 合并判定。
        /// </summary>
        private void DeviceManager_OnVacuumAlarm(object sender, VacuumAlarmEventArgs e)
        {
            if (_mainClosing || this.IsDisposed || this.Disposing) return;
            if (e == null || e.DeviceId < 1) return;

            try
            {
                if (this.InvokeRequired)
                {
                    this.BeginInvoke(new Action<VacuumAlarmEventArgs>(ApplyVacuumAlarmOnUi),
                        new object[] { e });
                }
                else
                {
                    ApplyVacuumAlarmOnUi(e);
                }
            }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }

        /// <summary>UI 线程：把报警台加入提醒集合（同台重复事件只记一次日志/只触发一次启动）。</summary>
        private void ApplyVacuumAlarmOnUi(VacuumAlarmEventArgs e)
        {
            if (_mainClosing || this.IsDisposed || this.Disposing) return;
            if (e == null || e.DeviceId < 1) return;

            bool firstForStation = _vacuumAlarmStations.Add(e.DeviceId);
            if (firstForStation)
            {
                WriteLog($"[报警] 工位 {e.DeviceId} 真空异常：{e.Reason}"
                    + "（只退该台，其他工位继续；报警复位后自动解除）");
            }
            UpdateAlarmBuzzer();
        }

        /// <summary>
        /// 报警解除事件处理（复位/停止/急停/重新启动，可能来自 UI 或后台线程）。
        /// deviceIds=null 表示全部解除（急停）；只移除指定台，绝不清空其它仍在报警的台。
        /// </summary>
        private void DeviceManager_OnAlarmCleared(object sender, int[] deviceIds)
        {
            if (_mainClosing || this.IsDisposed || this.Disposing) return;

            try
            {
                if (this.InvokeRequired)
                {
                    this.BeginInvoke(new Action<int[]>(ApplyAlarmClearedOnUi),
                        new object[] { deviceIds });
                }
                else
                {
                    ApplyAlarmClearedOnUi(deviceIds);
                }
            }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }

        /// <summary>UI 线程：按台移除真空提醒并重算蜂鸣（超温源不受影响，仍在超限就继续响）。</summary>
        private void ApplyAlarmClearedOnUi(int[] deviceIds)
        {
            if (_mainClosing || this.IsDisposed || this.Disposing) return;

            if (deviceIds == null)
            {
                _vacuumAlarmStations.Clear();   // 急停：全部解除
            }
            else
            {
                foreach (int id in deviceIds)
                {
                    if (id >= 1) _vacuumAlarmStations.Remove(id);
                }
            }
            UpdateAlarmBuzzer();
        }

        /// <summary>
        /// 更新右侧整机状态汇总（）
        /// 在批量数据更新后调用（UI 线程）：
        /// - 顶部运行状态：空闲 / 测试中(N台) / 有报警
        /// - 状态栏：测试中 N 台、在线 M/72 台
        /// </summary>
        private void UpdateRunStatusSummary()
        {
            if (this.IsDisposed) return;

            // 从设备管理器获取聚合数据
            bool[] testingStates = _deviceManager.GetTestingStates();
            int testingCount = 0;
            int alarmCount = 0;
            for (int i = 0; i < testingStates.Length; i++)
            {
                if (testingStates[i]) testingCount++;
            }

            BarometerData[] allData = _deviceManager.GetAllBarometerData();
            if (allData != null)
            {
                foreach (var d in allData)
                {
                    if (d != null && d.Status == DeviceStatus.Fault) alarmCount++;
                }
            }

            int onlineCount = _deviceManager.GetOnlineCount();

            // 顶部运行状态文本
            if (alarmCount > 0)
            {
                _runStatus = $"报警 {alarmCount} 台";
                lblRunStatus.Text = _runStatus;
                lblRunStatus.ForeColor = Color.Red;
            }
            else if (testingCount > 0)
            {
                _runStatus = $"测试中 {testingCount} 台";
                lblRunStatus.Text = _runStatus;
                lblRunStatus.ForeColor = Color.DarkOrange;
            }
            else
            {
                _runStatus = "空闲";
                lblRunStatus.Text = _runStatus;
                lblRunStatus.ForeColor = Color.Green;
            }

            // 状态栏统计
            toolStripStatusLabelTesting.Text = $"测试中: {testingCount}";
            toolStripStatusLabelOnline.Text = $"在线: {onlineCount}/{_config.TotalBarometers}";

            // 全部离线（在线 0/N）时"在线"文本标红，其余情况恢复默认颜色
            toolStripStatusLabelOnline.ForeColor = onlineCount == 0
                ? Color.Red
                : SystemColors.ControlText;
        }

        /// <summary>
        /// 设备管理器连接状态变更事件处理
        /// </summary>
        private void DeviceManager_OnConnectionStatusChanged(object sender, bool isConnected)
        {
            // 退出期丢弃（此回调无 try，关后 UpdateConnectionStatus 虽自拦，
            // 但 _commConnected 写脏无妨，直接早退最干净）。
            if (_mainClosing || this.IsDisposed || this.Disposing) return;
            _commConnected = isConnected;
            UpdateConnectionStatus();

            // IO 恢复连接：待触发的报警蜂鸣立刻补上（真空报警可能发生在断连期间，
            // 那时 TryFanBuzzerStart 只记了"连接后自动重试"，没有其它周期驱动它）。
            if (!isConnected) return;
            try
            {
                if (this.InvokeRequired)
                {
                    this.BeginInvoke(new Action(OnIoReconnectedForBuzzer));
                }
                else
                {
                    OnIoReconnectedForBuzzer();
                }
            }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }

        /// <summary>
        /// IO 重连后校准蜂鸣器状态：先按当前报警重算（该响的补响），
        /// 再把"断连期间已解除、OFF 没写进去"的残留补写 OFF——
        /// 不补的话蜂鸣器会一直响到下次报警或程序退出（DO 输出断连时保持最后状态）。
        /// </summary>
        private void OnIoReconnectedForBuzzer()
        {
            if (_mainClosing || this.IsDisposed || this.Disposing) return;

            UpdateAlarmBuzzer();

            // 该响的已在上面置 active；这里只收拾"不该响却可能还响着"的残留（幂等写 OFF；两路各一）
            _fanBuzzer.WriteOffIfIdle();
            _vacuumBuzzer.WriteOffIfIdle();
        }

        /// <summary>
        /// 设备管理器启动/连接诊断事件处理（）
        /// 把连接诊断（实际气压表串口、耦合器连接结果、送风机连接结果、自动重连成功等）
        /// 写到 LOG 面板，让现场一眼看到"到底哪一步连不上"。
        /// 【线程安全】后台线程触发，用 BeginInvoke 切回 UI 线程写日志。
        /// </summary>
        private void DeviceManager_OnDiagnostic(object sender, string message)
        {
            // 窗体已释放或正在释放时直接返回
            // 加 _mainClosing（同 BatchData）。
            if (_mainClosing || this.IsDisposed || this.Disposing) return;

            try
            {
                if (this.InvokeRequired)
                {
                    this.BeginInvoke(new Action<string>(WriteLog), message);
                }
                else
                {
                    WriteLog(message);
                }
            }
            catch (ObjectDisposedException)
            {
                // 窗体已释放，忽略
            }
            catch (InvalidOperationException)
            {
                // 窗体在 BeginInvoke 前刚好释放，忽略
            }
        }

        /// <summary>
        /// 更新顶部"通讯模块状态"显示
        /// 语义 = IO 耦合器（阀 / 载台电控制）是否连接，不再反映气压表串口。
        /// 数据来源 _commConnected（由 DeviceManager.OnConnectionStatusChanged 事件驱动）。
        /// 【修复 H1】增加 IsDisposed 检查，使用 BeginInvoke 异步切换
        /// </summary>
        private void UpdateConnectionStatus()
        {
            // 窗体已释放或正在释放时直接返回
            // 加 _mainClosing（排队回调关后丢弃，与通讯窗 SetConnected 同因）。
            if (_mainClosing || this.IsDisposed || this.Disposing) return;

            try
            {
                // 跨线程安全检查
                if (this.InvokeRequired)
                {
                    this.BeginInvoke(new Action(UpdateConnectionStatus));
                    return;
                }

                lblCommStatus.Text = _commConnected ? "已连接" : "未连接";
                lblCommStatus.ForeColor = _commConnected ? Color.Green : Color.Red;
                // 文本变了列宽即重算（"已连接/未连接"同长，但以后文案变了自动跟）。
                LayoutHeaderColumns();
            }
            catch (ObjectDisposedException)
            {
                // 窗体已释放，忽略
                // 【注意】ObjectDisposedException 继承自 InvalidOperationException，
                // 必须先 catch 子类异常，否则会被父类 catch 提前捕获（CS0160 编译错误）
            }
            catch (InvalidOperationException)
            {
                // 窗体释放中，忽略
            }
        }

        /// <summary>
        /// 更新状态栏信息
        /// 显示设备数量和采集间隔
        /// </summary>
        private void UpdateStatusBar()
        {
            toolStripStatusLabelDeviceCount.Text = $"设备数量: {_config.TotalBarometers}";
            toolStripStatusLabelInterval.Text = $"采集间隔: {_config.CollectInterval}ms";
        }

        /// <summary>
        /// 面板"设置"按钮点击事件处理（由单台手动控制改为工位设置窗口）
        /// 【本次需求】点哪个工位的"设置"按钮，就弹该工位的工位设置窗口（StationSettingsForm），
        /// 不看页面上勾选了几个工位、也不改任何选中状态：
        /// 以前按选中数量分流（≥2 个弹批量窗）容易误触——只想看 1 号参数，
        /// 却因之前勾了别的工位而弹成批量窗。批量入口只走右侧"批量设置配方"按钮
        /// （见 ShowBatchRecipeForm，按当前选中集批量下发）。
        /// 选中状态统一由 <see cref="WorkstationGridView"/> 内部维护，本方法不碰选中集。
        /// </summary>
        private void Panel_OnSetClicked(object sender, int deviceId)
        {
            // 直接按被点工位号开窗（deviceId 由 WorkstationGridView 命中面板传来，必为有效工位号）；
            // 不读选中集、不调 SetSelected：看单台参数不该顺手改勾选，勾选只留给批量按钮用。
            // 传入共享配方列表 _recipes，供"保存/加入对列"把当前配方写入本地配方存储
            using (var form = new StationSettingsForm(_deviceManager, _config, _recipes, deviceId))
            {
                // 子窗体打开前按当前主题着色（以下各 ShowDialog/Show 处同，不再重复解释）
                ThemeManager.ApplyTo(form);
                form.ShowDialog(this);
            }
        }

        /// <summary>
        /// "连接中..."提示窗体（）
        /// 异步按需重连期间显示：告诉操作员正在连接哪个设备，同时禁用主窗体，
        /// 防止连接期间重复点击其它按钮造成并发连接。
        /// </summary>
        private Form _connectingForm;

        /// <summary>
        /// 显示"连接中..."提示并禁用主窗体（）
        /// 仅在异步重连开始时调用；结束时由 <see cref="HideConnecting"/> 恢复。
        /// </summary>
        /// <param name="deviceName">设备名（如"耦合器"/"送风机"），用于提示文案</param>
        private void ShowConnecting(string deviceName)
        {
            // 退出中不再建提示窗（异步重连收尾与退出并行时，建了即孤儿）。
            if (_mainClosing || this.IsDisposed || this.Disposing) return;
            if (_connectingForm != null) return;

            _connectingForm = new Sunny.UI.UIForm
            {
                // 【屏幕居中】以前 CenterParent 跟着主窗走，主窗拖到副屏角落时
                // 提示框也贴边；现改 CenterScreen，永远在屏幕正中，现场一眼看到。
                StartPosition = FormStartPosition.CenterScreen,
                // UIForm 自己管边框，不设 FormBorderStyle（家规，设了白设）。
                ControlBox = false,           // 不显示关闭按钮（连接期间不可取消）
                ShowInTaskbar = false,
                // 【高度含标题】UIForm 自绘蓝标题占顶部约 35px 客户区：
                // 原生窗 80 高刚好，Sunny 窗要加高到 115，文字才不顶标题。
                ClientSize = new Size(300, 115),
                Text = "连接中"
            };
            _connectingForm.Controls.Add(new Sunny.UI.UILabel
            {
                Text = $"正在连接{deviceName}，请稍候...",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter
            });

            // 禁用主窗体，防止连接期间重复点击（连接只影响自身，后台采集照常进行）
            this.Enabled = false;
            // 提示窗跟随当前主题
            ThemeManager.ApplyTo(_connectingForm);
            _connectingForm.Show(this);
        }

        /// <summary>
        /// 关闭"连接中..."提示并恢复主窗体（）
        /// 在 async 方法的 finally 中调用，保证无论成功失败都恢复。
        /// </summary>
        private void HideConnecting()
        {
            if (_connectingForm != null)
            {
                try { _connectingForm.Close(); } catch { /* 窗体已关闭则忽略 */ }
                // Dispose 包 try：Close 竞态后 Dispose 再抛会连带炸 finally 链。
                try { _connectingForm.Dispose(); } catch { }
                _connectingForm = null;
            }

            // 主窗体可能正在被关闭（用户点了退出），此时不能再操作
            if (!this.IsDisposed && !this.Disposing)
            {
                this.Enabled = true;
            }
        }

        /// <summary>
        /// 确保 IO 耦合器已连接（完全异步版，替代原同步 EnsureIoReady）
        /// 用户操作需要耦合器时先调用：未连接则后台异步重连一次，
        /// 期间弹"正在连接耦合器..."提示（不卡界面）；连不上则弹窗提示并返回 false。
        /// </summary>
        /// <returns>true = 耦合器可用，可继续执行操作</returns>
        private async Task<bool> EnsureIoReadyAsync()
        {
            // 已连接直接可用（无任何等待/提示）
            if (_deviceManager.IsIoConnected) return true;

            ShowConnecting("耦合器");
            bool ok;
            try
            {
                ok = await Task.Run(() => _deviceManager.EnsureIoConnected());
            }
            catch (Exception ex)
            {
                // 防御：连接实现内部已捕获异常，正常情况下不会走到这里
                WriteLog($"耦合器连接异常: {ex.Message}");
                ok = false;
            }
            finally
            {
                HideConnecting();
            }

            if (!ok)
            {
                // 【SunnyUI 弹窗】操作区提示统一 Sunny 蓝标题风格，警告类用 Orange。
                Sunny.UI.UIMessageBox.Show("耦合器未连接，请先连接（阀/载台上电等操作暂不可用）", "提示",
                    Sunny.UI.UIStyle.Orange, Sunny.UI.UIMessageBoxButtons.OK, true, 0);
            }
            return ok;
        }

        /// <summary>
        /// 确保送风机已连接（异步版）
        /// 需要送风机的操作（定值启动/停止、启动测试）先调用：未连接则后台异步重连一次，
        /// 期间弹"正在连接送风机..."提示；连不上返回 false（由调用方决定是否阻断/提示）。
        /// </summary>
        /// <returns>true = 送风机可用</returns>
        private async Task<bool> EnsureFanReadyAsync()
        {
            // 未启用送风机（App.config FanEnabled=false）：不弹"连接中"，直接按不可用处理
            if (!_deviceManager.IsFanEnabled) return false;
            if (_deviceManager.IsFanConnected) return true;

            ShowConnecting("送风机");
            bool ok;
            try
            {
                ok = await Task.Run(() => _deviceManager.ReconnectFan());
            }
            catch (Exception ex)
            {
                WriteLog($"送风机连接异常: {ex.Message}");
                ok = false;
            }
            finally
            {
                HideConnecting();
            }
            return ok;
        }

        #region 顶部菜单按钮事件处理（显示下拉菜单）

        /// <summary>
        /// 用户权限按钮点击 → 显示用户权限下拉菜单
        /// 菜单项：操作员 / 技术员 / 管理员
        /// 【新增】如果当前是管理员权限，额外显示"用户管理"菜单项
        /// </summary>
        private void btnUserPermission_Click(object sender, EventArgs e)
        {
            // 构建菜单项列表
            var items = new List<(string Text, EventHandler ClickHandler)>
            {
                ("操作员", MenuPermissionOperator_Click),
                ("技术员", MenuPermissionTechnician_Click),
                ("管理员", MenuPermissionAdmin_Click)
            };

            // 【新增】如果当前已登录管理员，追加"用户管理"选项
            if (_userManager.CurrentUser != null &&
                _userManager.CurrentUser.Role == UserRole.Administrator)
            {
                items.Add(("用户管理", MenuPermissionUserManagement_Click));
            }

            // 【新增】任意已登录角色可修改自己的密码（操作员/技术员/管理员）
            if (_userManager.CurrentUser != null)
            {
                items.Add(("修改密码", MenuPermissionChangePassword_Click));
            }

            ShowDropdownPopup(btnUserPermission, items.ToArray());
        }

        /// <summary>
        /// 参数设置按钮点击 → 显示参数设置下拉菜单
        /// 菜单项：公共参数 / 配方管理 / 项目切换（管理员限定，见 MenuParamProject_Click）
        /// 【无权限点后提示】按钮常亮可点（见 UpdateButtonPermissionStates）：
        /// 操作员点了不直接弹菜单，先拦一道"权限不够"明示去哪提权，
        /// 现场不再是"点了没反应、以为卡死"。下拉里的敏感项（项目切换仅管理员）
        /// 各自二次校验，不因入口放行而漏防。
        /// </summary>
        private void btnParameter_Click(object sender, EventArgs e)
        {
            string denied = GetParameterDeniedMessage(_userManager.HasPermission(UserRole.Technician));
            if (!string.IsNullOrEmpty(denied))
            {
                // 【SunnyUI 弹窗】全软件弹窗统一 Sunny 蓝标题风格（通讯测试窗先例）：
                // 警告类用 Orange（与"请先点击连接测试"同级），不走系统 MessageBox。
                Sunny.UI.UIMessageBox.Show(denied, "提示",
                    Sunny.UI.UIStyle.Orange, Sunny.UI.UIMessageBoxButtons.OK, true, 0);
                return;
            }
            ShowDropdownPopup(btnParameter, new (string, EventHandler)[]
            {
                ("公共参数", MenuParamCommon_Click),
                ("配方管理", MenuParamRecipe_Click),
                ("工艺策略", MenuParamPolicy_Click),
                ("项目切换", MenuParamProject_Click)
            });
        }

        /// <summary>
        /// 参数设置入口权限文案（【新增】纯函数，可单测，不碰任何控件）。
        /// 【为什么抽出来】权限判定本身只有一句话（有技术员及以上放行），
        /// 但"无权限时说什么"值得锁死：必须含"权限不够"四字（用户原话），
        /// 并指明去【用户权限】提权，现场才知道下一步干什么。
        /// 有权限返回 ""（放行），无权限返回提示语（调用方弹框）。
        /// </summary>
        /// <param name="hasTechnicianPermission">是否有技术员及以上权限（HasPermission(Technician) 结果）</param>
        /// <returns>""=放行；否则=弹框文案</returns>
        public static string GetParameterDeniedMessage(bool hasTechnicianPermission)
        {
            if (hasTechnicianPermission) return "";
            return "权限不够，参数设置需要技术员及以上权限，请先在【用户权限】中切换。";
        }

        /// <summary>
        /// 工艺策略 → 弹出可视化工艺配置窗体（点节点改配置，
        /// 与系统设置同一条保存路； savedKeys 非空走同样的热生效分发）。
        /// 入口挂在参数设置下拉下（技术员及以上可见；编辑限管理员——
        /// 只读看图所有人可看，改配置与系统设置同级，不开后门）。
        /// </summary>
        private void MenuParamPolicy_Click(object sender, EventArgs e)
        {
            bool canEdit = _userManager.HasPermission(UserRole.Administrator);
            using (var form = new ProcessPolicyForm(_config, _deviceManager, canEdit))
            {
                ThemeManager.ApplyTo(form);
                if (form.ShowDialog(this) == DialogResult.OK &&
                    form.SavedKeys != null && form.SavedKeys.Count > 0)
                {
                    ApplySettingsHotReload(form.SavedKeys);
                }
            }
        }

        /// <summary>
        /// 项目切换 → 弹出项目档案窗体（仅管理员：项目=工艺归属，
        /// 切错项目=跑错工艺，所以与系统设置同级管控；技术员/操作员点此直接提示）。
        /// 窗体只改指针并带回项目名，真正的换装在这里做
        /// （ReloadActiveProject：配方/工位设置/策略/布局即时生效，无需重启）。
        /// </summary>
        private void MenuParamProject_Click(object sender, EventArgs e)
        {
            if (!_userManager.HasPermission(UserRole.Administrator))
            {
                MessageBox.Show("项目切换仅管理员可用，请先在【用户权限】中切换为管理员权限。",
                    "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            using (var form = new ProjectSwitchForm(() => _deviceManager.GetTestingDeviceIds().Length))
            {
                ThemeManager.ApplyTo(form);
                if (form.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(form.SwitchedProjectName))
                {
                    ReloadActiveProject(form.SwitchedProjectName.Trim());
                }
            }
        }

        /// <summary>
        /// 项目热加载（切换项目后即时生效，无需重启）。
        /// 【为什么以前必须重启】跟项目走的四个文件（配方/工位设置/主页布局/策略）
        /// 在启动时一次性读进内存（_recipes 列表/StationSettingsCache/DeviceConfig/
        /// 当前布局），运行中只改 ActiveProject 指针，内存还是旧项目的数据，
        /// 继续跑就会"一半读旧目录一半读新目录"。本方法把启动时那一套加载动作
        /// 原样重放一遍，数据源换成新项目：
        /// 1) 在测复查（双保险：切换窗已拦，这里再查一次，防竞态）；
        /// 2) 暂停主采集（拷配置时不让采集线程读到"半新半旧"）；
        /// 3) LoadConfig 重读（App.config 机器缺省 + 新项目 Policy.json 叠加）
        ///    → CopyFrom 就地换血（_config 是 readonly 引用，DeviceManager/MES
        ///    持同一别名，就地拷才都生效；换引用只换自己手里的）；
        /// 4) StationSettingsCache.Reload（丢掉旧项目回填，读新项目文件）；
        /// 5) DeviceManager.ClearProjectScopedState（清旧工位指派 + 规则计时）；
        /// 6) LoadRecipes（同一 List 就地换数据，自动完成源引用不变）；
        /// 7) ApplyHomeLayout（固定布局重排：顶栏/状态栏/右侧宽与项目无关，纯代码值）+ 顶栏项目名刷新；
        /// 8) 恢复采集 + 立即刷一帧面板（不等下个 1 秒周期，SN/配方当场清空）。
        /// 【不动什么】硬件连接不断（串口/耦合器/送风机/扫码枪是跟机器的）；
        /// 结构型配置（设备数/Mock 等）本就跟机器，LoadConfig 读出来与原来一致。
        /// 失败兜底：任何一步抛异常 → 恢复采集 + 提示"热加载失败请重启"，
        /// 不让程序停在"采集停了但数据没换完"的半截状态。
        /// </summary>
        /// <param name="newName">刚切换到的项目名（ProjectSwitchForm.SwitchedProjectName）</param>
        private void ReloadActiveProject(string newName)
        {
            // 1) 在测复查：跑中任务禁切（窗体里拦过，这里防"选完到点切换之间刚好点了启动"）
            int testing = 0;
            try { testing = _deviceManager.GetTestingDeviceIds().Length; }
            catch { testing = 0; }
            if (testing > 0)
            {
                MessageBox.Show($"指针已指到项目 [{newName}]，但当前有 {testing} 台在测，" +
                    "热加载已取消（防跑中任务读劈叉）。\n请等待完成/停止并复位后重新切换。",
                    "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                WriteLog($"[项目切换] 热加载取消：在测 {testing} 台，指针={newName}");
                return;
            }

            // 2) 暂停主采集（记住原状态，finally 按原样恢复）
            bool wasRunning = false;
            try { wasRunning = _deviceManager.PauseCollection(); }
            catch { wasRunning = false; }

            try
            {
                // 3) 配置换血：重读（含新项目 Policy 叠加）→ 就地拷进 _config
                int oldStations = _config.TotalBarometers;
                DeviceConfig fresh = LoadConfig();
                _config.CopyFrom(fresh);

                // 4) 工位回填缓存：读新项目 StationSettings.json
                StationSettingsCache.Reload();
                // 【V2.1.3】并把工位设置回灌到内存（工位静态信息）：
                // 不回灌的话，新项目里设好的"每台烧屏时长/配方"只躺在文件里，
                // 面板显示与启动时用的仍是全局默认 → 客户要的分组不同时长静默失效。
                _deviceManager.LoadStationSettingsFromCache();

                // 5) 编排层项目状态：清旧指派 + 规则计时（idle 台，无硬件动作）
                _deviceManager.ClearProjectScopedState();

                // 【大扫荡 5.5】工位数变了→重建状态数组+规则计时+采集间隔：
                // 以前只 CopyFrom 换血，数组还是旧尺寸——调大采集越界、调小尾部够不到。
                // （TotalBarometers 跟机器，正常切项目不变；防手改 App.config 后切项目。）
                if (_config.TotalBarometers != oldStations)
                {
                    _deviceManager.RebuildStationArrays();
                    WriteLog($"[项目切换] 工位数 {oldStations}→{_config.TotalBarometers}，状态数组已重建");
                }

                // 【大扫荡 5.6】策略组合重验：组合键分两文件（开关跟项目/限值跟机器），
                // 切项目可拼出"联停开但上限0"脏组合；保存时拦过，热更这里只告警不断线。
                try
                {
                    string comboWarn = Dialogs.SettingsForm.CheckPolicyCombination(_config, null);
                    if (!string.IsNullOrEmpty(comboWarn))
                        WriteLog("[项目切换] 策略组合告警（新项目与机器限值矛盾，请检查）：" + comboWarn);
                }
                catch { /* 校验本身永不阻断热更 */ }

                // 6) 配方列表：同一 List 就地换（自动完成源/各录入窗引用不变）
                LoadRecipes();

                // 7) 固定布局重排 + 顶栏项目名
                ApplyHomeLayout();
                UpdateProjectDisplay(newName);

                // 8) 立即刷一帧（SN/配方当场换新，不等下个采集周期）
                try { UpdateAllPanels(_deviceManager.GetAllBarometerData()); }
                catch { /* 刷帧失败不影响切换，下个周期自动刷 */ }

                WriteLog($"[项目切换] 已热加载项目 [{newName}]（配方/工位设置/策略/布局即时生效，无需重启）");
                MessageBox.Show($"已切换到项目 [{newName}]，配方/策略/布局已即时生效，无需重启。",
                    "项目切换", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                WriteLog($"[项目切换] 热加载项目 [{newName}] 失败：{ex.Message}（采集已恢复，建议重启程序）");
                MessageBox.Show($"切换到项目 [{newName}] 后热加载失败：{ex.Message}\n" +
                    "为防新旧数据混用，请重启程序。",
                    "项目切换", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                try { _deviceManager.ResumeCollection(wasRunning); }
                catch { /* 恢复失败下个周期自愈（定时器自启逻辑在 DeviceManager 内部） */ }
            }
        }

        /// <summary>
        /// 日志记录按钮点击 → 显示日志记录下拉菜单
        /// 菜单项：历史记录
        /// </summary>
        private void btnLog_Click(object sender, EventArgs e)
        {
            ShowDropdownPopup(btnLog, new (string, EventHandler)[]
            {
                ("历史记录", MenuLogHistory_Click)
            });
        }

        /// <summary>
        /// 关于按钮点击 → 显示下拉菜单（V1.19.12 更名：btnHelp_Click → btnAbout_Click）
        /// 菜单项：
        /// - 设置：仅管理员可见（V1.17 权限控制，非管理员自动隐藏）
        /// - 版本说明：所有权限可见（V1.19.12 更名：关于 → 版本说明）
        /// - 深浅模式切换：仅 dev 最高权限可见（V1.64 起从顶部独立按钮收进这里）
        /// - 大字/铺满切换（只留一屏铺满，不再提供入口）。
        /// </summary>
        private void btnAbout_Click(object sender, EventArgs e)
        {
            var items = new List<(string Text, EventHandler ClickHandler)>();

            // "系统设置"只对管理员开放，非管理员时该菜单项直接隐藏
            if (_userManager.HasPermission(UserRole.Administrator))
            {
                items.Add(("设置", MenuHelpSettings_Click));
            }

            // 【通讯测试】仅技术员及以上权限可见（操作员不可见）
            if (_userManager.HasPermission(UserRole.Technician))
            {
                items.Add(("通讯测试", MenuHelpCommunicationTest_Click));
            }

            // 【送风机测试】仅技术员及以上权限可见（操作员不可见）
            if (_userManager.HasPermission(UserRole.Technician))
            {
                items.Add(("送风机测试", MenuHelpFanTest_Click));
            }

            items.Add(("版本说明", MenuHelpVersionInfo_Click));

            // 软件授权：所有人可看状态，导入仅管理员（窗体内二次限）。
            items.Add(("软件授权", MenuHelpLicense_Click));

            // 深浅模式切换收进"关于"下拉，只给 dev 看：
            // 普通用户菜单里根本没这一项（隐藏效果）；文字永远表示"下一次去哪"，
            // 菜单每次打开现拼，天然就是最新状态，不用像以前的顶部按钮那样同步文字
            if (_userManager.IsDevLoggedIn)
            {
                items.Add((ThemeManager.IsDark ? "浅色模式" : "深色模式", MenuThemeToggle_Click));
            }

            ShowDropdownPopup(btnAbout, items.ToArray());
        }

        // MenuHelpWorkstationFit_Click（大字/铺满切换，随双模式开关移除）。

        /// <summary>
        /// 深色/浅色主题切换（入口从顶部独立按钮收进"关于"下拉，仅 dev 可见）。
        /// 【流程】ThemeManager.Toggle（内存切换 + 写 App.config 下次启动接着用）
        /// → ApplyToAllOpenForms（主窗体 + 所有已打开的子窗体/自绘画布当场换肤）
        /// → 停止/复位按钮配色跟上 → 写 LOG。
        /// 注意：各子窗体打开前本来就 ApplyTo 过（见各 ShowDialog/Show 处），
        /// 这里全刷一次是为了"非模态窗（通讯测试/送风机测试）开着时切换也能即时跟上"。
        /// </summary>
        private void MenuThemeToggle_Click(object sender, EventArgs e)
        {
            AppThemeMode mode = ThemeManager.Toggle();
            ThemeManager.ApplyToAllOpenForms();
            ApplyOperationButtonsTheme();
            SyncWindowChromeTheme();
            WriteLog(mode == AppThemeMode.Dark ? "已切换为深色模式" : "已切换为浅色模式");
        }

        /// <summary>
        /// 无语义灰按钮的主题配色（纯函数）：浅色默认灰底黑字，深色深灰底白字（与各窗取消钮同款）。
        /// </summary>
        /// <param name="dark">true=深色配色，false=浅色配色</param>
        /// <param name="back">按钮底色</param>
        /// <param name="fore">按钮文字色</param>
        public static void GetOperationButtonThemeColors(bool dark, out Color back, out Color fore)
        {
            back = dark ? Color.DimGray : SystemColors.Control;
            fore = dark ? Color.White : SystemColors.ControlText;
        }

        /// <summary>
        /// 三个无语义灰按钮换肤（ThemeManager 跳过按钮类，这里手动跟；启动＋每次切换后调用）。
        /// </summary>
        private void ApplyOperationButtonsTheme()
        {
            Color back;
            Color fore;
            GetOperationButtonThemeColors(ThemeManager.IsDark, out back, out fore);
            if (btnStopRun != null)
            {
                ThemeManager.ApplyButtonColors(btnStopRun, back, fore);
            }
            if (btnResetAlarm != null)
            {
                ThemeManager.ApplyButtonColors(btnResetAlarm, back, fore);
            }
            // 下料判定同为无语义默认灰，随它俩一起换肤
            if (btnUnloadJudge != null)
            {
                // 按钮已换 Sunny：BackColor 画不出来，走 ApplyButtonColors。
                ThemeManager.ApplyButtonColors(btnUnloadJudge, back, fore);
            }
        }

        #endregion

        #region 下拉菜单项点击事件处理

        #region 用户权限菜单项

        /// <summary>
        /// 切换为操作员权限
        /// 【实现】弹出 LoginForm 让用户输入操作员账号密码
        /// </summary>
        private void MenuPermissionOperator_Click(object sender, EventArgs e)
        {
            TryLoginAndSwitchPermission(UserRole.Operator);
        }

        /// <summary>
        /// 切换为技术员权限
        /// 【实现】弹出 LoginForm 让用户输入技术员账号密码
        /// </summary>
        private void MenuPermissionTechnician_Click(object sender, EventArgs e)
        {
            TryLoginAndSwitchPermission(UserRole.Technician);
        }

        /// <summary>
        /// 切换为管理员权限
        /// 【实现】弹出 LoginForm 让用户输入管理员账号密码
        /// </summary>
        private void MenuPermissionAdmin_Click(object sender, EventArgs e)
        {
            TryLoginAndSwitchPermission(UserRole.Administrator);
        }

        /// <summary>
        /// 【新增】用户管理菜单项点击事件
        /// 仅管理员可见，弹出 UserManagementForm 修改操作员/技术员账号
        /// </summary>
        private void MenuPermissionUserManagement_Click(object sender, EventArgs e)
        {
            using (var form = new UserManagementForm(_userManager))
            {
                ThemeManager.ApplyTo(form);
                form.ShowDialog(this);
            }
        }

        /// <summary>
        /// 【新增】修改密码菜单项点击事件
        /// 任意已登录角色可见，弹出 ChangePasswordForm 修改当前用户自己的密码
        /// </summary>
        private void MenuPermissionChangePassword_Click(object sender, EventArgs e)
        {
            using (var form = new ChangePasswordForm(_userManager))
            {
                ThemeManager.ApplyTo(form);
                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    // 密码修改成功，若已记住该角色登录信息则已被自动清除，写日志提示
                    WriteLog($"用户 {_userManager.CurrentUser?.Username} 修改了自己的密码");
                }
            }
        }

        /// <summary>
        /// 【新增】尝试登录并切换权限
        /// 【流程】
        /// 1. 弹出 LoginForm 让用户输入用户名和密码
        /// 2. 用户点击"确认"后，UserManager 校验账号密码
        /// 3. 校验成功：切换权限标签，更新按钮可用状态，写入日志
        /// 4. 校验失败：LoginForm 内部弹出错误提示，用户可重试
        /// 5. 用户点击"取消"：不做任何操作
        /// 【特别说明 - 操作员权限】
        /// 操作员权限允许任意用户切换（视为"注销当前用户"），
        /// 因此选择"操作员"时不强制要求登录，直接弹出登录框但允许取消。
        /// 如果用户取消，则恢复为未登录状态（操作员权限）。
        /// </summary>
        /// <param name="targetRole">目标角色</param>
        private void TryLoginAndSwitchPermission(UserRole targetRole)
        {
            using (var loginForm = new LoginForm(_userManager, targetRole))
            {
                ThemeManager.ApplyTo(loginForm);
                DialogResult result = loginForm.ShowDialog(this);

                if (result == DialogResult.OK)
                {
                    // 登录成功，更新权限显示
                    string roleName = GetRoleDisplayName(targetRole);
                    // dev 登录成功后顶栏明示最高身份（红色），和普通管理员一眼区分
                    if (_userManager.IsDevLoggedIn)
                    {
                        roleName = "最高权限(dev)";
                    }
                    _currentPermission = roleName;
                    // V1.19.7：角色名着色（管理员=红/技术员=蓝/操作员=绿；V1.47 技术员蓝色加深）
                    UpdatePermissionDisplay(roleName);

                    // 更新按钮可用状态（根据权限启用/禁用）
                    UpdateButtonPermissionStates();

                    // 写入日志
                    WriteLog($"权限切换为: {roleName}（用户: {_userManager.CurrentUser?.Username}）");
                }
                else
                {
                    // 用户点击取消，不切换权限
                    WriteLog($"取消切换为 {GetRoleDisplayName(targetRole)} 权限");
                }
            }
        }

        /// <summary>
        /// 【新增】获取角色的中文显示名
        /// </summary>
        /// <param name="role">角色枚举</param>
        /// <returns>中文名（操作员/技术员/管理员）</returns>
        private string GetRoleDisplayName(UserRole role)
        {
            switch (role)
            {
                case UserRole.Operator:
                    return "操作员";
                case UserRole.Technician:
                    return "技术员";
                case UserRole.Administrator:
                    return "管理员";
                default:
                    return role.ToString();
            }
        }

        /// <summary>
        /// 顶栏与状态区文本加粗（前缀常规、值加粗）。放代码里按当前字号原样或 Bold：
        /// Sunny 继承样式字体，Designer 写死字号即与样式分叉；名/值两套必须同源，否则大小眼。
        /// </summary>
        private void ApplyHeaderBoldFonts()
        {
            // 顶栏：项目名（值加粗） + 权限角色名 + 通讯状态值。
            // 三个前缀/标签（lblProjectPrefix/lblPermissionPrefix/lblCommStatusLabel）
            // 保持常规体——"前缀常规、值加粗"，主次分明（用户点名）。
            SetBold(lblProject);
            SetBold(lblPermissionRole);
            SetBold(lblCommStatus);
            // 运行状态组：分组标题"运行状态" + 状态文本
            SetBold(groupBoxStatus);
            SetBold(lblRunStatus);
            // 监视组：分组标题"监视" + 名/值三对（当前温度/设置温度/送风机状态）
            SetBold(groupBoxMonitor);
            SetBold(lblUpperTempLabel);
            SetBold(lblUpperTemp);
            SetBold(lblSetTempLabel);
            SetBold(lblSetTemp);
            SetBold(lblFanStateLabel);
            SetBold(lblFanState);
        }

        /// <summary>
        /// 单个控件按原字号加粗（幂等：已是粗体不再重复创建字体对象）。
        /// 空控件/已释放时静默跳过（构造早期调用，防空引用拖垮启动）。
        /// </summary>
        /// <param name="c">要加粗的控件（Label/GroupBox 均可，Font 是 Control 基类属性）</param>
        private static void SetBold(Control c)
        {
            if (c == null || c.IsDisposed) return;
            if (c.Font == null) return;
            if ((c.Font.Style & FontStyle.Bold) != 0) return;
            c.Font = new Font(c.Font, c.Font.Style | FontStyle.Bold);
        }

        /// <summary>
        /// 顶栏 10 个控件统一 9pt（字族/风格不动；下拉选项字体与主按钮同源，改字号只改此处常量）。
        /// 比较用 SizeInPoints（pt 与 DPI 无关）。
        /// </summary>
        private void ApplyHeaderFonts()
        {
            const float HeaderFontPt = 9f;
            SetFontSizePt(btnUserPermission, HeaderFontPt);
            SetFontSizePt(btnParameter, HeaderFontPt);
            SetFontSizePt(btnLog, HeaderFontPt);
            SetFontSizePt(btnAbout, HeaderFontPt);
            SetFontSizePt(lblProjectPrefix, HeaderFontPt);
            SetFontSizePt(lblProject, HeaderFontPt);
            SetFontSizePt(lblPermissionPrefix, HeaderFontPt);
            SetFontSizePt(lblPermissionRole, HeaderFontPt);
            SetFontSizePt(lblCommStatusLabel, HeaderFontPt);
            SetFontSizePt(lblCommStatus, HeaderFontPt);
        }

        /// <summary>
        /// 单个控件按字族/风格不变只换字号（幂等：已是目标字号不再重复创建字体对象）。
        /// 空控件/已释放时静默跳过（构造早期调用，防空引用拖垮启动）。
        /// </summary>
        /// <param name="c">目标控件（Font 是 Control 基类属性，Sunny/原生通用）</param>
        /// <param name="sizePt">目标字号（pt）</param>
        private static void SetFontSizePt(Control c, float sizePt)
        {
            if (c == null || c.IsDisposed) return;
            if (c.Font == null) return;
            if (Math.Abs(c.Font.SizeInPoints - sizePt) < 0.01f) return;
            c.Font = new Font(c.Font.FontFamily, sizePt, c.Font.Style);
        }

        /// <summary>项目列总宽上限（长名再长也只给 320，超的省略号；短名按实测紧凑）。</summary>
        private const int MaxHeaderProjectColWidth = 320;

        /// <summary>
        /// 标签绘制预留内边距（Sunny 标签实占总比纯文本宽一点；不留绘制一抖就进省略号）。
        /// </summary>
        private const int HeaderLabelPaintSlack = 4;

        /// <summary>
        /// 按六段首选宽度算顶栏 4 个状态列的内容宽（纯函数）。
        /// 列宽=各标签 GetPreferredSize 实测＋内边距，落列时调用方再加控件 Margin（忘加会被单元格边距吃掉）。
        /// 注意 Sunny 标签缺省 AutoSize=false，AutoSize 列的填充子必须显式打开，否则首选宽报 0。
        /// </summary>
        /// <param name="prefixW">项目前缀首选宽</param>
        /// <param name="nameW">项目名首选宽</param>
        /// <param name="permPreW">权限前缀首选宽</param>
        /// <param name="roleW">角色名首选宽</param>
        /// <param name="commLabelW">通讯标签首选宽</param>
        /// <param name="commValW">通讯状态值首选宽</param>
        /// <returns>[项目列内容宽， 权限列内容宽， 通讯标签列内容宽， 通讯值列内容宽]
        /// （项目列封顶 320，非法输入钳 0；返回的是内容宽，落列时调用方再加 Margin）</returns>
        public static int[] ComputeHeaderColumnWidths(int prefixW, int nameW,
            int permPreW, int roleW, int commLabelW, int commValW)
        {
            int c0 = prefixW + nameW + HeaderLabelPaintSlack * 2;
            if (c0 > MaxHeaderProjectColWidth) c0 = MaxHeaderProjectColWidth;
            if (c0 < 0) c0 = 0;
            int c1 = Math.Max(0, permPreW + roleW + 4 + HeaderLabelPaintSlack * 2);
            int c2 = Math.Max(0, commLabelW + HeaderLabelPaintSlack * 2);
            int c3 = Math.Max(0, commValW + HeaderLabelPaintSlack * 2);
            return new int[] { c0, c1, c2, c3 };
        }

        /// <summary>下拉选项横向内边距（原生 Button chrome＋留白，实测值）</summary>
        public const int PopupItemHPad = 16;

        /// <summary>
        /// 下拉选项纵向内边距（原生 Button 上下 chrome 约 4px，余量不足字贴边即被裁）。
        /// </summary>
        public const int PopupItemVPad = 10;

        /// <summary>
        /// 下拉选项格尺寸（纯函数）：主按钮尺寸只当下限，文本实测＋内边距才是实际尺寸；
        /// 字体与主按钮同源（调用方 Font = hostButton.Font）。
        /// </summary>
        /// <param name="hostW">主按钮宽（下限）</param>
        /// <param name="hostH">主按钮高（下限）</param>
        /// <param name="maxTextW">各选项文本实测最大宽（同字体 MeasureText）</param>
        /// <param name="textH">选项文本实测高（单行，各项同高取最大）</param>
        /// <returns>选项格尺寸（宽/高各 ≥1；调用方列宽＝W、行高＝H、窗高＝H×项数）</returns>
        public static Size ComputePopupItemSize(int hostW, int hostH, int maxTextW, int textH)
        {
            int w = Math.Max(hostW, maxTextW + PopupItemHPad);
            int h = Math.Max(hostH, textH + PopupItemVPad);
            if (w < 1) w = 1;
            if (h < 1) h = 1;
            return new Size(w, h);
        }

        /// <summary>
        /// 顶栏状态列按内容定宽（执行侧，见 ComputeHeaderColumnWidths）。
        /// 三段状态统一 Panel＋Dock 全高＋MiddleLeft，居中由 Dock 保证（禁 Padding.Top 硬垫）。
        /// 口径走 GetPreferredSize（无句柄可跑，构造期调用安全）。调用点：Load 末尾＋
        /// UpdateProjectDisplay / UpdatePermissionDisplay / UpdateConnectionStatus
        /// （文本变即重算）。窗口 Resize 不用跟（行高固定由配置定，内容宽与窗宽无关）。
        /// </summary>
        private void LayoutHeaderColumns()
        {
            if (tableLayoutPanelHeader == null || tableLayoutPanelMain == null) return;
            if (lblProject == null || lblProjectPrefix == null || panelPermission == null) return;
            if (lblPermissionPrefix == null || lblPermissionRole == null) return;
            if (lblCommStatusLabel == null || lblCommStatus == null) return;
            var zero = new Size(0, 0);
            int[] w = ComputeHeaderColumnWidths(
                lblProjectPrefix.GetPreferredSize(zero).Width,
                lblProject.GetPreferredSize(zero).Width,
                lblPermissionPrefix.GetPreferredSize(zero).Width,
                lblPermissionRole.GetPreferredSize(zero).Width,
                lblCommStatusLabel.GetPreferredSize(zero).Width,
                lblCommStatus.GetPreferredSize(zero).Width);
            var styles = tableLayoutPanelHeader.ColumnStyles;
            if (styles.Count >= 4)
            {
                // 内容宽＋各自单元格边距（Margin 是 cell 内控件外的留白，不加就吃内容）：
                // pnlProject(3+12)/panelPermission(0+12)/comm标签(0+12)/comm值(默认3+3)。
                styles[0].Width = w[0] + pnlProject.Margin.Horizontal;
                styles[1].Width = w[1] + panelPermission.Margin.Horizontal;
                styles[2].Width = w[2] + lblCommStatusLabel.Margin.Horizontal;
                styles[3].Width = w[3] + lblCommStatus.Margin.Horizontal;
            }
        }

        /// <summary>
        /// 更新权限显示（）
        /// 拆为"前缀 + 角色名"两个标签（panelPermission 内 Panel 横排：前缀 Dock=Left＋角色名 Dock=Fill，
        /// 与 pnlProject 同构，全高 Dock＋MiddleLeft 上下居中天然成立）：
        /// 前缀 lblPermissionPrefix 固定默认黑字；角色名 lblPermissionRole 按权限设置 ForeColor：
        /// - 管理员 → 红色（Red）
        /// - 最高权限(dev) → 红色（Red，V1.64：dev 登录后的顶栏身份，和普通管理员区分）
        /// - 技术员 → 深蓝色（RoyalBlue，V1.47 起由天蓝加深，更醒目）
        /// - 操作员 → 绿色（Green）
        /// - 未知角色 → 默认文字色
        /// </summary>
        /// <param name="roleName">角色中文名（操作员/技术员/管理员/最高权限(dev)）</param>
        private void UpdatePermissionDisplay(string roleName)
        {
            Color roleColor;
            switch (roleName)
            {
                case "管理员":
                case "最高权限(dev)":
                    roleColor = Color.Red;
                    break;
                case "技术员":
                    roleColor = Color.RoyalBlue;
                    break;
                case "操作员":
                    roleColor = Color.Green;
                    break;
                default:
                    roleColor = SystemColors.ControlText;
                    break;
            }

            lblPermissionRole.Text = roleName;
            lblPermissionRole.ForeColor = roleColor;
            // 角色名长短差很多（"操作员"3字 vs "最高权限(dev)"9字），列宽即重算。
            LayoutHeaderColumns();
        }

        /// <summary>
        /// 顶栏显示当前项目（切错项目=跑错工艺，首屏防呆）。
        /// 前缀常规＋项目名加粗，超长省略号；文本变即重算列宽（短名紧凑、长名封顶 320）。
        /// </summary>
        /// <param name="projectName">生效的项目名（EnsureActiveProfile/热加载传入，null 兜底烧屏测试）</param>
        private void UpdateProjectDisplay(string projectName)
        {
            if (lblProject == null) return;
            lblProject.Text = string.IsNullOrWhiteSpace(projectName) ? "烧屏测试" : projectName.Trim();
            LayoutHeaderColumns();
        }

        /// <summary>
        /// 按钮权限态：常亮可点（禁用按钮吞 Click 零反馈，现场以为卡死），
        /// 无权限点后弹提示；参数设置要技术员以上，敏感子项各自二次校验。
        /// </summary>
        private void UpdateButtonPermissionStates()
        {
            // 常亮可点，无权限在点击时提示（原来 Enabled=false 点了没反应）。
            // 注意：不要再按权限置灰——置灰即回到"点了没反应"的老坑。
            btnParameter.Enabled = true;

            // 【预留】其他需要权限控制的按钮可在此处添加
            // TODO: 根据业务需求补充其他按钮的权限控制
        }

        #endregion

        #region 参数设置菜单项

        /// <summary>
        /// 公共参数窗口 → 弹出"设置所有气压表负压阈值"窗口
        /// 公共参数窗口从"采集间隔+报警阈值"简化为"设置所有气压表负压阈值"：
        /// 传入 _deviceManager，由窗体在后台线程逐台写入气压表阈值寄存器（0x0010），
        /// 写入期间 DeviceManager 会暂停主采集定时器（避免与批量写争抢串口总线），
        /// 写入完成汇总成功/失败台数后返回。
        /// </summary>
        private void MenuParamCommon_Click(object sender, EventArgs e)
        {
            using (var form = new CommonParameterForm(_deviceManager))
            {
                // 走窗体自己的 ApplyTheme：整窗着色 + 保存按钮深色换灰底白字
                form.ApplyTheme();
                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    WriteLog("所有气压表负压阈值设置完成");
                }
            }
        }

        /// <summary>
        /// 配方管理 → 弹出配方管理窗体
        /// 把生效配置传进去：显示模式开关与字典走它（开关关=该行隐藏）
        /// </summary>
        private void MenuParamRecipe_Click(object sender, EventArgs e)
        {
            using (var form = new RecipeManagerForm(_recipes, _config.AlarmPressureThresholdKPa, _config))
            {
                ThemeManager.ApplyTo(form);
                form.ShowDialog(this);
            }
        }

        /// <summary>
        /// 加载本地持久化的配方列表（Recipes.json）
        /// 由"配方管理"窗体的"保存设置"写入；文件不存在或加载失败时保持空列表
        /// </summary>
        private void LoadRecipes()
        {
            ApplyLoadedRecipes(_recipes, RecipeStorage.Load());
        }

        /// <summary>
        /// 把刚从文件读到的配方列表换装进内存（启动与热加载共用）。
        /// 【修什么 bug】原来这里是 `loaded != null && loaded.Count > 0` 才换：
        /// 用户在 B 项目把配方删光（文件变成空数组 `[]`，Load 返回"非 null 空列表"），
        /// 切到别的项目再切回，空列表被条件拦掉、内存还留着上个项目的数据——
        /// "删掉的配方切一圈又回来了"。策略没这毛病（CopyFrom 全量覆盖无条件）。
        /// 【语义】内存永远等于文件：文件无/损坏（null）= 空项目，同样清空，
        /// 不留旧项目残留。target 为 null 防御性返回（调用方恒传 _recipes）。
        /// </summary>
        /// <param name="target">内存配方列表（就地换，引用不变，自动完成源不受影响）</param>
        /// <param name="loaded">刚读到的文件内容（null=无文件/损坏）</param>
        public static void ApplyLoadedRecipes(List<RecipeConfig> target, List<RecipeConfig> loaded)
        {
            if (target == null) return;
            target.Clear();
            if (loaded != null) target.AddRange(loaded);
        }

        #endregion

        #region LOG记录菜单项

        /// <summary>
        /// 历史记录 → 弹出历史记录查询窗体
        /// 报表列按钮按管理员权限传入（与系统设置同口径：操作员看不见按钮）
        /// </summary>
        private void MenuLogHistory_Click(object sender, EventArgs e)
        {
            bool canConfigure = false;
            try { canConfigure = _userManager.HasPermission(UserRole.Administrator); }
            catch { canConfigure = false; }
            using (var form = new HistoryRecordForm(canConfigure))
            {
                ThemeManager.ApplyTo(form);
                form.ShowDialog(this);
            }
        }

        #endregion

        #region 关于下拉菜单项（V1.19.12 更名：帮助 → 关于）

        /// <summary>
        /// 设置 → 弹出"系统设置"窗口，查看并编辑 App.config 中的全部配置项
        /// 仅管理员可打开。菜单项在非管理员下已隐藏，
        /// 这里再加一道兜底校验，防止权限被绕过（如权限刚降级时窗口仍在）。
        /// </summary>
        private void MenuHelpSettings_Click(object sender, EventArgs e)
        {
            if (!_userManager.HasPermission(UserRole.Administrator))
            {
                MessageBox.Show("系统设置仅管理员可用，请先在【用户权限】中切换为管理员权限。",
                    "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // 传 _deviceManager：设置表里的"校准湿度"按钮要读送风机当前湿度
            using (var form = new SettingsForm(_config, _deviceManager))
            {
                ThemeManager.ApplyTo(form);
                if (form.ShowDialog(this) == DialogResult.OK &&
                    form.SavedKeys != null && form.SavedKeys.Count > 0)
                {
                    ApplySettingsHotReload(form.SavedKeys);
                }
            }
        }

        /// <summary>
        /// 系统设置保存后热生效（V1.40）：
        /// SettingsForm 已把非结构型配置就地回写内存 _config 实例，各服务实时读取自动生效；
        /// 这里只处理"需要额外动作"的部分：
        /// - CollectInterval：更新主采集定时器间隔
        /// - 连接参数类：触发对应设备重连（气压表串口 / 耦合器 / 送风机 / 扫码枪）
        /// - 结构型配置（设备数量/布局/Mock/送风机启用）：设置窗体已提示需重启，无需重复提醒
        /// </summary>
        private void ApplySettingsHotReload(HashSet<string> keys)
        {
            // 采集间隔：A 类，直接更新定时器间隔（状态栏随之刷新）
            if (keys.Contains("CollectInterval"))
            {
                _deviceManager.UpdateCollectInterval(_config.CollectInterval);
                UpdateStatusBar();
            }

            // 气压表串口参数：重连（Connect 内部先断开旧串口，再按新参数连接）
            if (keys.Overlaps(Dialogs.SettingsForm.BarometerConnectionKeys))
            {
                System.Threading.Tasks.Task.Run(() => _deviceManager.ReconnectBarometerReader());
            }

            // IO 耦合器连接参数：强制重连 TCP（IP/端口/超时变化需断开重连才生效）
            if (keys.Overlaps(Dialogs.SettingsForm.IoConnectionKeys))
            {
                System.Threading.Tasks.Task.Run(() => _deviceManager.ReconnectIo());
            }

            // 送风机连接参数：强制重连
            if (keys.Overlaps(Dialogs.SettingsForm.FanConnectionKeys))
            {
                System.Threading.Tasks.Task.Run(() => _deviceManager.ForceReconnectFan());
            }

            // 扫码枪：启用开关走 Start/Stop（内部按最新 ScannerEnabled 决定是否连接）；
            // 其余参数改动走立即重连一次（用最新串口参数）。串口/WMI 操作放后台线程，避免卡 UI。
            bool scannerEnabledChanged = keys.Contains("ScannerEnabled");
            bool scannerParamChanged = keys.Overlaps(Dialogs.SettingsForm.ScannerConnectionKeys) && !scannerEnabledChanged;
            if (scannerEnabledChanged || scannerParamChanged)
            {
                System.Threading.Tasks.Task.Run(() =>
                {
                    if (scannerEnabledChanged)
                    {
                        if (_config.ScannerEnabled) _scanner?.Start();
                        else _scanner?.Stop();
                    }
                    else
                    {
                        _scanner?.TryReconnectNow();
                    }
                });
            }
        }

        /// <summary>
        /// 通讯测试 → 弹出通讯测试窗体（技术员及以上权限）
        /// 用于手动测试负压开关与载台上电的 Modbus TCP 输出（直接操作 PLC DO 寄存器）
        /// V1.21：改为非模态（Show 替代 ShowDialog），打开测试窗体的同时仍可点击操作主窗体
        /// 及其它窗体（测试窗体关闭时自动 Dispose 释放资源）。
        /// FormClosed 里包 try：Dispose 偶发竞态抛一次即够炸框，吞掉保主窗不连带。
        /// </summary>
        private void MenuHelpCommunicationTest_Click(object sender, EventArgs e)
        {
            var form = new Dialogs.CommunicationTestForm(_deviceManager);
            form.FormClosed += (s, args) => { try { form.Dispose(); } catch { } };
            ThemeManager.ApplyTo(form);
            form.Show(this);
        }

        /// <summary>
        /// 送风机测试 → 弹出冷却送风机通讯测试窗体（技术员及以上权限）
        /// 用于手动测试送风机控制屏的 Modbus TCP 通讯与定值启动/停止（直接读写设备寄存器）
        /// 非模态（Show 替代 ShowDialog），打开测试窗体的同时仍可点击操作主窗体。
        /// 同上，释放包 try。
        /// </summary>
        private void MenuHelpFanTest_Click(object sender, EventArgs e)
        {
            var form = new Dialogs.FanTestForm(_deviceManager);
            form.FormClosed += (s, args) => { try { form.Dispose(); } catch { } };
            ThemeManager.ApplyTo(form);
            form.Show(this);
        }

        /// <summary>
        /// 温度标签长按 → 弹出送风机定点校准窗。
        /// 【为什么是长按】右栏"监视"区空间有限，放不下独立的校准按钮；
        /// 而单击温度标签没有业务含义（只是显示），正好把"按住不放"这个手势让给校准。
        /// 【为什么要防误触】长按判定 600ms：短按（<600ms）什么都不做，
        /// 避免操作员点一下/划一下就弹窗（弹窗是模态，会挡住整个界面）。
        /// 【手感反馈】长按判定成立后先把标签字变蓝，弹窗关闭再恢复原色 ——
        /// 让用户确认"长按被识别了"，而不是突然弹窗。
        /// 【释放】计时器在 components 容器里（Designer 构造），窗体 Dispose 时自动停。
        /// </summary>
        private void FanTempLabel_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            if (_mainClosing || this.IsDisposed || this.Disposing) return;

            _fanLongPressTarget = sender as Sunny.UI.UILabel;
            _fanLongPressDownAt = DateTime.Now;
            if (fanLongPressTimer != null) fanLongPressTimer.Start();
        }

        /// <summary>
        /// 松开鼠标：停止长按计时（未达 600ms 的短按什么都不做）。
        /// </summary>
        private void FanTempLabel_MouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            StopFanLongPress();
        }

        /// <summary>
        /// 鼠标移出标签：取消长按（按住后拖走不算长按）。
        /// </summary>
        private void FanTempLabel_MouseLeave(object sender, EventArgs e)
        {
            StopFanLongPress();
        }

        /// <summary>
        /// 长按判定纯函数（回归可直接断言，不依赖窗体实例）。
        /// 按住时长达到阈值才算长按；未达阈值是短按（什么都不做）。
        /// 负跨度（系统时钟被拨慢）按 0 处理，不当成"按了很久"。
        /// </summary>
        /// <param name="downAt">按下时刻</param>
        /// <param name="now">当前时刻</param>
        /// <param name="thresholdMs">阈值（毫秒）</param>
        /// <returns>true=算长按</returns>
        private static bool IsLongPress(DateTime downAt, DateTime now, int thresholdMs)
        {
            double elapsed = (now - downAt).TotalMilliseconds;
            if (elapsed < 0) elapsed = 0;      // 时钟拨慢：钳零，不误判成长按
            return elapsed >= thresholdMs;
        }

        /// <summary>
        /// 长按计时 Tick：按住够 600ms 就弹校准窗。
        /// </summary>
        private void FanLongPressTimer_Tick(object sender, EventArgs e)
        {
            if (_mainClosing || this.IsDisposed || this.Disposing) { StopFanLongPress(); return; }
            if (_fanLongPressTarget == null) { StopFanLongPress(); return; }
            if (!IsLongPress(_fanLongPressDownAt, DateTime.Now, FanLongPressMs)) return;

            Sunny.UI.UILabel target = _fanLongPressTarget;
            StopFanLongPress();            // 先停表：弹窗是模态，Tick 不能再进

            Color oldColor = target.ForeColor;
            target.ForeColor = Color.DodgerBlue;      // 视觉反馈：长按被识别
            try
            {
                ShowFanCalibration();
            }
            finally
            {
                if (!target.IsDisposed && !target.Disposing) target.ForeColor = oldColor;
            }
        }

        /// <summary>
        /// 停止长按计时并清状态（MouseUp / MouseLeave / Tick 里调用）。
        /// </summary>
        private void StopFanLongPress()
        {
            if (fanLongPressTimer != null) fanLongPressTimer.Stop();
            _fanLongPressTarget = null;
        }

        /// <summary>
        /// 打开送风机**温度**定点校准窗（长按温度标签的入口）。
        /// 【为什么主界面只有温度】主界面"监视"区只显示温度（湿度不占位置），
        /// 所以长按这里只校温度；湿度校准在系统设置 → 冷却送风机 → "校准湿度"按钮
        /// （温度、湿度各有各的斜率，互不影响）。
        /// 【权限】不限角色（与"开放给客户自行标定"一致）。
        /// 模态：设置类弹窗，与"参数设置/配方管理"同一口径；using 保证释放。
        /// 【未连接不开窗】送风机没连上就没有对照值，校准无从谈起 ——
        /// 走 FanCalibrationForm.TryShow 统一入口，未连接只弹一句提示。
        /// </summary>
        private void ShowFanCalibration()
        {
            if (_mainClosing || this.IsDisposed || this.Disposing) return;
            Dialogs.FanCalibrationForm.TryShow(_deviceManager, _config,
                Services.FanCalibrationTarget.Temperature, this);
        }

        /// <summary>
        /// 版本说明弹窗（内容口径：全称→版本号→简介→环境→功能→版权；版本号取水印常量，改版零维护）。
        /// 不用 MessageBox：系统弹窗跟不了深色主题；弹窗走 SunnyUI 风格（蓝标题＋确认蓝钮）。
        /// </summary>
        private void MenuHelpVersionInfo_Click(object sender, EventArgs e)
        {
            using (Form dlg = BuildVersionInfoDialog())
            {
                ThemeManager.ApplyTo(dlg);
                dlg.ShowDialog(this);
            }
        }

        /// <summary>
        /// 软件授权 → 弹出激活窗（与 HJVision 一致：设备ID/设备码/激活码，
        /// 同一套《获取激活码》工具通用；激活无需权限，人人可开）。
        /// 付费即恢复：弹窗里输对一次码关闭后，重读一次 ini，
        /// 状态有效就把用户权限按钮解灰，不用重启（打开看看/输错不触发重查）。
        /// </summary>
        private void MenuHelpLicense_Click(object sender, EventArgs e)
        {
            bool activated;
            using (var form = new SoftActivation())
            {
                ThemeManager.ApplyTo(form);
                form.ShowDialog(this);
                activated = form.ActivatedSuccessfully;
            }
            if (!activated) return;
            RefreshActivationPermissionState();
        }

        /// <summary>
        /// 激活成功后重查并解灰（付费即恢复的落点）。
        /// <para>做什么：重读 RunHash 双键 + 重算状态，有效（永久/试用中）就解灰用户权限按钮。</para>
        /// <para>为什么这么写：计时器置灰后本轮不自动恢复，之前要重启；
        /// 这里只认重算出的状态（不认弹窗的标记本身），新设备即使写过 RunHash2
        /// 也依然是新设备、不会被误解灰；过期机用 30 天码回到试用中则正常解灰。</para>
        /// <para>怎么改：恢复规则只认 <see cref="Services.SoftwareActivation.ShouldRestoreUserPermission"/>，
        /// 不要在这里另写一套状态判断；失败一律静默（不弹框，计时器下轮还会说话）。</para>
        /// </summary>
        private void RefreshActivationPermissionState()
        {
            try
            {
                if (IsDisposed || Disposing) return;
                string runHash1;
                string runHash2;
                Services.SoftwareActivation.ReadRunHash(out runHash1, out runHash2);
                string cpuId = Services.SoftwareActivation.GetCpuSerialNumber();
                int slot;
                int daysLeft;
                Services.SoftwareActivation.ActivationStatus status =
                    Services.SoftwareActivation.ComputeStatus(runHash1, runHash2, cpuId, out slot, out daysLeft);
                if (!Services.SoftwareActivation.ShouldRestoreUserPermission(status)) return;
                try { btnUserPermission.Enabled = true; }
                catch { }
            }
            catch { /* 重查永不拖垮主窗 */ }
        }

        /// <summary>
        /// 授权计时器（与 HJVision 的 HashTimer_Tick 对齐：每小时推一格）。
        /// 先对 RunHash1（设备不对=新设备），再看 RunHash2（永久跳过，否则在
        /// 0..839 格里找当前格：找到且小于 768 就写下一格；大于等于 768 或
        /// 找不到=过期）。新设备/过期只弹框 + 置灰用户权限入口（= HJVision 置灰
        /// 它的口令按钮 button4），不阻断启动、不拦生产；计时器内不自动恢复
        /// （与 HJVision 一致），付费成功由激活窗关闭后的重查即时解灰（V1.88.1）。
        /// </summary>
        private void HashTimer_Tick(object sender, EventArgs e)
        {
            try
            {
                if (IsDisposed || Disposing) return;
                string runHash1;
                string runHash2;
                Services.SoftwareActivation.ReadRunHash(out runHash1, out runHash2);
                // CPU 序列号在整个校验过程中不会变，提到循环外只查一次 WMI
                //（HJVision 同款优化：旧版在循环内调用导致 840 次 WMI 卡 UI）。
                string cpuId = Services.SoftwareActivation.GetCpuSerialNumber();
                if (!Services.SoftwareActivation.IsDeviceBound(runHash1, cpuId))
                {
                    try { btnUserPermission.Enabled = false; }
                    catch { }
                    MessageBox.Show("新设备请联系厂商激活", "软件授权",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                if (runHash2 == Services.SoftwareActivation.PermanentMark(cpuId)) return;
                int slot = Services.SoftwareActivation.FindSlot(runHash2, cpuId);
                if (Services.SoftwareActivation.IsSlotValid(slot))
                {
                    try
                    {
                        Services.SoftwareActivation.WriteRunHash2(
                            Services.SoftwareActivation.Encrypt(cpuId + (slot + 1).ToString()));
                    }
                    catch { }
                    return;
                }
                try { btnUserPermission.Enabled = false; }
                catch { }
                MessageBox.Show("软件已过期，请联系厂商", "软件授权",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch { /* 计时器永不拖垮主窗 */ }
        }

        /// <summary>
        /// 构建版本说明对话框（，纯界面搭建，方便探针反射直调验证）。
        /// 原生 Form+TextBox+Button 改 SunnyUI：UIForm 蓝标题 + UITextBox 只读多行 +
        /// UIButton 确认蓝（DodgerBlue 白字 Custom，与登录确认/各弹窗确认同色，V1.72.1 收敛）。
        /// 布局：UIForm 自绘标题占 35px，内容从 y=47 起排（txt 12→47，btn 386→421，窗高 430→465），
        /// MinimumSize=ClientSize 锁缩小；只读框 TabStop=false，焦点落"确定"上，不全文蓝底选中。
        /// 【可测性】不碰任何实例状态，特意做成 internal static，回归可直调断言 SunnyUI 风格，
        /// 不必 new 整个主窗（主窗构造会建 DeviceManager/扫码枪，测试里太重）。
        /// </summary>
        internal static Form BuildVersionInfoDialog()
        {
            // 用 string.Join("\n", ...) 组织多行文本：比字符串逐行 + 拼接更易读、易增删，避免拼错换行。
            string[] lines =
            {
                "老化测试系统（AgingTestSystem）",
                "版本 " + BuildWatermark.ReleaseLabel + "（与 CHANGELOG 顶部小节同值，改版只改常量）",
                "",
                "真空老化产线专用上位机监控软件：实时监控 72 路真空压力，控制真空电磁阀与",
                "载台上电，完成老化测试全流程及报警联动保护。",
                "",
                "运行环境：Windows 7 及以上 / .NET Framework 4.7.2",
                "",
                "主要功能：",
                "[监控与控制]",
                "- 72 路气压表真空压力实时监控（Modbus RTU）",
                "- 72 路真空电磁阀 + 载台上电控制（IO 耦合器，Modbus TCP）",
                "- 冷却送风机接入：定值启停 + 温湿度监视 + IP 自动识别",
                "[老化测试业务]",
                "- 启动运行 / 停止运行 / 报警复位 / 急停全流程",
                "- 真空建立确认、老化计时自动停止、测试事件 CSV 落盘追溯",
                "- 报警联动：压力越限 / 通讯失联 / 真空建立失败 → 自动关阀断电",
                "[生产与工程]",
                "- 工位↔SN 绑定、批号录入、扫码枪自动扫码",
                "- 配方管理 / 批量下发 / 工位参数缓存",
                "- 三级权限（操作员 / 技术员 / 管理员）",
                "- 通讯测试 / 送风机测试工具、配置与布局可视化定制",
                "",
                "版权所有 © 2024-2026。保留所有权利。",
            };

            var dlg = new Sunny.UI.UIForm
            {
                Text = "版本说明",
                Name = "VersionInfoDialog",
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowIcon = false,
                ShowInTaskbar = false,
                Font = new Font("微软雅黑", 9F),
                ClientSize = new Size(560, 465),
                MinimumSize = new Size(560, 465),
                Style = Sunny.UI.UIStyle.Custom,
                TitleFont = new Font("微软雅黑", 12F, FontStyle.Bold),
                EscClose = true,
                // 【大扫荡 R8c】纯代码坐标已是终值：AutoScaleMode=None，不跟 Font 缩放双算
                //（ZoomScaleRect 与 Font 混搭高 DPI 布局偏移，已删；判定/批量/布局三窗同口径）。
                AutoScaleMode = AutoScaleMode.None
            };
            var txt = new Sunny.UI.UITextBox
            {
                Name = "txtVersionInfo",
                Multiline = true,
                ReadOnly = true,
                ShowScrollBar = true,
                ShowText = false,
                Location = new Point(12, 47),
                Size = new Size(536, 364),
                Font = new Font("微软雅黑", 9F),
                TabStop = false, // 只读展示框不抢焦点：打开时焦点落在"确定"上，避免全文蓝底选中
                Text = string.Join(Environment.NewLine, lines)
            };
            var btnOk = new Sunny.UI.UIButton
            {
                Name = "btnOk",
                Text = "确定",
                DialogResult = DialogResult.OK,
                Location = new Point(232, 421),
                Size = new Size(96, 32),
                Font = new Font("微软雅黑", 10F, FontStyle.Bold),
                Style = Sunny.UI.UIStyle.Custom,
                FillColor = Color.DodgerBlue,
                RectColor = Color.DodgerBlue,
                ForeColor = Color.White
            };
            dlg.Controls.Add(txt);
            dlg.Controls.Add(btnOk);
            dlg.AcceptButton = btnOk;
            dlg.CancelButton = btnOk;
            return dlg;
        }

        #endregion

        #endregion

        #region 右侧操作按钮事件处理

        /// <summary>
        /// 批量设置配方按钮点击
        /// 弹出批量设置配方窗口，允许用户配置配方参数并加入队列
        /// </summary>
        private void btnBatchRecipe_Click(object sender, EventArgs e)
        {
            ShowBatchRecipeForm();
        }

        /// <summary>
        /// 弹出批量设置配方窗口（抽取为公共方法；本次需求后唯一入口是右侧
        /// "批量设置配方"按钮，不再被面板"设置"按钮多选分流调用；
        /// 加入队列=保存配方+应用到选中工位）
        /// - 传入当前选中的工位编号（允许为 0 个）：若一个工位都没选中，
        ///   "加入队列"时批量窗口先把配方保存到本地配方列表，再提示用户先选择工位；
        /// - 传入共享配方列表 _recipes 与设备管理器，供批量窗口保存配方 / 应用到选中工位。
        /// </summary>
        private void ShowBatchRecipeForm()
        {
            // 收集当前选中的工位编号（允许为 0 个：是否满足"至少选中一个"由批量窗口判断并提示，
            // 因此这里不弹提示、也不返回 null）
            int[] selectedArray = _gridView != null ? _gridView.GetSelectedDeviceIds() : new int[0];
            var selectedIds = new List<int>(selectedArray);

            using (var form = new BatchRecipeForm(_deviceManager, _recipes, selectedIds))
            {
                // 显示窗口（模态对话框，阻塞主窗口直到关闭）
                ThemeManager.ApplyTo(form);
                form.ShowDialog(this);
            }
        }

        /// <summary>
        /// 录入批号按钮点击事件
        /// 弹出录入批号窗口，允许用户手动输入产品批号
        /// </summary>
        private void btnInputLot_Click(object sender, EventArgs e)
        {
            // 扫码枪按需重连：打开"录入批号"前重连一次；
            // 仍连不上则提示（扫码枪是可选设备，不影响手动输入批号/SN）。
            // 重连后刷新状态栏扫码枪状态。
            if (_config.ScannerEnabled && _scanner != null && !_scanner.IsConnected)
            {
                bool scannerOk = _scanner.TryReconnectNow();
                RefreshScannerStatus();
                if (!scannerOk)
                {
                    // 【SunnyUI 弹窗】警告类用 Orange（与参数无权限提示同口径），不走系统 MessageBox。
                    Sunny.UI.UIMessageBox.Show("扫码枪未连接，请先连接（不影响手动输入批号/SN）", "提示",
                        Sunny.UI.UIStyle.Orange, Sunny.UI.UIMessageBoxButtons.OK, true, 0);
                }
            }

            // 传入扫码枪服务：ID绑定窗体打开时，扫码结果自动填充 SN 输入框
            // 传入设备管理器：ID绑定保存时把"工位 → SN"写入工位静态信息，工位面板 SN 同步显示
            using (var form = new InputLotForm(_scanner, _deviceManager))
            {
                // 订阅批号录入完成事件：记录日志 + 通知设备管理器（用于事件落盘追溯）
                form.OnLotInputCompleted += (sender2, lotNumber) =>
                {
                    // 批号写入设备管理器，后续启动/报警/停止日志都会带上批号
                    _deviceManager.CurrentLotNumber = lotNumber;
                    WriteLog($"[录入批号] 用户录入批号: {lotNumber}");
                };

                // 显示窗口（模态对话框，阻塞主窗口直到关闭）
                ThemeManager.ApplyTo(form);
                DialogResult result = form.ShowDialog(this);

                // 用户关闭窗口后，处理录入结果
                if (result == DialogResult.OK)
                {
                    string lotNumber = form.GetLotNumber();
                    WriteLog($"[录入批号] 批号录入成功: {lotNumber}");
                    // 【SunnyUI 弹窗】成功类用 Green。
                    Sunny.UI.UIMessageBox.Show(
                        $"批号录入成功！\n\n录入的批号: {lotNumber}\n\n【预留】批号将用于标识当前生产批次，便于后续追溯和数据分析。",
                        "录入批号",
                        Sunny.UI.UIStyle.Green, Sunny.UI.UIMessageBoxButtons.OK, true, 0);
                }
                else
                {
                    WriteLog("[录入批号] 用户取消了批号录入");
                }
            }
        }

        /// <summary>
        /// 启动运行按钮点击（接真实业务）
        /// 对选中的面板执行（V1.59 三阶段状态机）：开真空阀 → 真空到位+延时时间到自动载台上电
        /// （延时=0 的台启动时阀电同开、直接计时并保持常开）
        /// → 按配方烧屏时间老化计时（到时自动下电关阀标完成）；送风机由生命周期自动定值启动（首台）
        /// 异步：连接耦合器/送风机时弹"连接中"，不卡界面
        /// </summary>
        private async void btnStartRun_Click(object sender, EventArgs e)
        {
            int[] ids = GetSelectedDeviceIds();
            if (ids == null) return;

            // 启动前风险提示（烧屏场景）：0 时长=不限时长永不自动完成（无限点亮），
            // 空 SN=完成后无法追溯到单体。只警告不拦截——点"是"照跑、点"否"取消，
            // 是否允许是现场工艺权，软件只负责把丑话说在前面（文案见 AgingSequencer）。
            var zeroDurationIds = new List<int>();
            var emptySnIds = new List<int>();
            foreach (int id in ids)
            {
                BarometerData data = _deviceManager.GetBarometerData(id);
                if (data == null) continue;
                if (string.IsNullOrWhiteSpace(data.SerialNumber)) emptySnIds.Add(id);
                double burnInSecs = data.BurnInTime.TotalSeconds;
                int effectiveSecs = burnInSecs > 0 ? (int)burnInSecs : _config.MaxTestDurationSeconds;
                if (effectiveSecs <= 0) zeroDurationIds.Add(id);
            }
            string riskWarning = AgingSequencer.BuildStartWarningText(
                zeroDurationIds.ToArray(), emptySnIds.ToArray());

            // Q13 硬拦截：策略=Block 且命中 0 时长/空 SN 工位时直接阻断，
            // 连确认框都不进（Warn 走上面的警告拼框，点"是"照跑）。
            string blockText = AgingSequencer.BuildStartBlockText(
                zeroDurationIds.ToArray(), emptySnIds.ToArray(),
                _config.ZeroDurationPolicy, _config.EmptySnPolicy);
            if (!string.IsNullOrEmpty(blockText))
            {
                // 【SunnyUI 弹窗】阻断/失败类用 Red。
                Sunny.UI.UIMessageBox.Show("启动已被工艺策略阻断：\n\n" + blockText +
                    "\n\n（如现场允许放行，到系统设置 → 工艺策略 改回\"只警告\"）",
                    "启动阻断", Sunny.UI.UIStyle.Red, Sunny.UI.UIMessageBoxButtons.OK, true, 0);
                return;
            }

            // 【SunnyUI 确认框】是/否确认走 OKCancel（确定=True 继续，取消=False 返回，
            // 与原来 `r != DialogResult.Yes → return` 同语义）。
            // 注意不用 YesNoCancel：本仓 SunnyUI 3.9.8 的 YesNoCancel 只画出单个"确定"
            //（Gitee 官方 issue 同款 bug，截图实证），确认框会丢掉"否"路；
            // OKCancel 经截图验证是"确定+取消"双键。返回值语义经 IL 实证：
            // 确定键置 DialogResult.OK（Show 返回 True），取消/X 置 None（返回 False）。
            // 【文案压短】同急停确认：UIMessageBox 限高不可调，基本文案压到 6 短行一次看全；
            // riskWarning（0 时长/空 SN 警告，有才拼）超长时仍可能出滚动条，
            // 那是极少数台的异常提示，非常态，可接受。
            // 【V2.1.3】勾选联动已通电的台走的是另一条路（点开始直接起算烧屏倒计时，
            // 不等真空到位、不等延时）→ 确认框必须说清楚，否则操作员会以为"还没到延时怎么在计时"。
            // 只列本次要启动的台（预上电标记是全局的，别把没启动的台也报出来）。
            var preList = new List<int>();
            int[] prePowered = _deviceManager.GetPrePoweredDeviceIds();
            if (prePowered != null && prePowered.Length > 0)
            {
                foreach (int id in ids)
                {
                    foreach (int p in prePowered)
                    {
                        if (id == p) { preList.Add(id); break; }
                    }
                }
            }
            string prePoweredNote = preList.Count > 0
                ? $"\n注：台{string.Join(",", preList.ToArray())}已由勾选联动上电，点开始直接烧屏倒计时（不等延时）"
                : "";

            if (!Sunny.UI.UIMessageBox.Show(
                $"确认启动 {ids.Length} 台老化测试？\n" +
                "1. 开真空阀建立负压固定产品\n" +
                "2. 到位+延时时间到自动载台上电\n" +
                "   （延时=0 的台阀电同开直接计时）\n" +
                "3. 按配方计时，到时下电标完成\n" +
                "4. 送风机定值启动\n" +
                "注：真空久未建立自动报警断电。" +
                prePoweredNote +
                riskWarning,
                "启动运行",
                Sunny.UI.UIStyle.Orange, Sunny.UI.UIMessageBoxButtons.OKCancel, true, 0)) return;

            // 启动测试需要耦合器（开阀+载台上电）：先异步连接（弹"连接中"），连不上弹窗提示
            if (!await EnsureIoReadyAsync()) return;

            // 启动测试依赖送风机保持温控：送风机没连上时给一次异步按需重连
            //（弹"连接中"），仍连不上则提示（不阻断测试，但操作员要知道没有温控）。
            // Q16：FanDisconnectPolicy=BlockStart 时改为阻断启动（先修风机再点火）。
            if (_deviceManager.IsFanEnabled && !_deviceManager.IsFanConnected)
            {
                bool fanOk = await EnsureFanReadyAsync();
                if (!fanOk)
                {
                    if (_config.FanDisconnectPolicy == FanDisconnectPolicy.BlockStart)
                    {
                        Sunny.UI.UIMessageBox.Show("送风机未连接，工艺策略要求阻断启动：\n\n" +
                            "请先连上送风机（测试需要环境温控），\n" +
                            "或到系统设置 → 工艺策略 改回\"只提示\"。",
                            "启动阻断", Sunny.UI.UIStyle.Red, Sunny.UI.UIMessageBoxButtons.OK, true, 0);
                        return;
                    }
                    Sunny.UI.UIMessageBox.Show("送风机未连接，请先连接（测试仍会启动，但老化过程没有环境温控）", "提示",
                        Sunny.UI.UIStyle.Orange, Sunny.UI.UIMessageBoxButtons.OK, true, 0);
                }
            }

            _deviceManager.StartTesting(ids);
            WriteLog($"启动老化测试（{ids.Length} 台）");
        }

        /// <summary>
        /// 停止运行按钮点击（）
        /// 对选中的面板执行：关真空阀 + 断载台上电 + 退出测试中
        /// （最后一台停止时送风机自动停止）
        /// </summary>
        private async void btnStopRun_Click(object sender, EventArgs e)
        {
            int[] ids = GetSelectedDeviceIds();
            if (ids == null) return;

            // 【SunnyUI 确认框】同启动确认：OKCancel，确定=True 继续（YesNoCancel 在 3.9.8 只出单键，见上）。
            if (!Sunny.UI.UIMessageBox.Show(
                $"确认停止 {ids.Length} 台的运行？\n\n将执行：\n1. 关闭真空电磁阀\n2. 断开载台上电",
                "停止运行",
                Sunny.UI.UIStyle.Orange, Sunny.UI.UIMessageBoxButtons.OKCancel, true, 0)) return;

            // 停止测试需要耦合器（关阀+断载台电）：先异步连接，连不上弹窗提示
            if (!await EnsureIoReadyAsync()) return;

            // 【大扫荡】下发失败明示（async void 不接住即崩溃；状态不清=台还显示在测）。
            try
            {
                _deviceManager.StopTesting(ids);
            }
            catch (Exception ex)
            {
                WriteLog("[停止] 下发失败：" + ex.Message + "（选中台可能还开着，请检查耦合器后重试）");
                Sunny.UI.UIMessageBox.Show("停止下发失败：\n\n" + ex.Message +
                    "\n\n选中工位可能仍在运行！请检查耦合器连接后重试停止。",
                    "停止失败", Sunny.UI.UIStyle.Red, Sunny.UI.UIMessageBoxButtons.OK, true, 0);
                return;
            }
            WriteLog($"停止运行（{ids.Length} 台）");
        }

        /// <summary>
        /// 报警复位按钮点击（）
        /// 对选中的报警/故障/已完成·待取料面板执行人工复位：清除故障标记，
        /// 回到空闲，可重新启动。
        /// 【设计说明】报警后不自动恢复，必须人工确认（防止真空失效原因未确认就重启）；
        /// "已完成·待取料"由本按钮确认取件，或重新扫码绑定时自动复位。
        /// </summary>
        private void btnResetAlarm_Click(object sender, EventArgs e)
        {
            int[] ids = GetSelectedDeviceIds();
            if (ids == null) return;

            // 【SunnyUI 确认框】同启动确认：OKCancel，确定=True 继续（YesNoCancel 在 3.9.8 只出单键，见上）。
            if (!Sunny.UI.UIMessageBox.Show(
                $"确认复位 {ids.Length} 台？\n\n" +
                "将清除故障标记或确认取件完毕，设备回到空闲状态，可重新启动老化测试。",
                "复位",
                Sunny.UI.UIStyle.Orange, Sunny.UI.UIMessageBoxButtons.OKCancel, true, 0)) return;

            _deviceManager.ResetDevices(ids);
            WriteLog($"复位（{ids.Length} 台：报警/完成态已清除）");
        }

        /// <summary>
        /// 下料判定按钮点击（Q22 PendingReview 配套）。
        /// 选中已完成·待取料的台 → 弹窗录 PASS/FAIL + 不良代码 + 处置 → 写 CSV 追溯 → 回空闲。
        /// AutoPass 模式下点它只提示（无需判定），不做任何事——操作员误触零风险。
        /// </summary>
        private void btnUnloadJudge_Click(object sender, EventArgs e)
        {
            if (_config.CompletionJudgePolicy != CompletionJudgePolicy.PendingReview)
            {
                // 【SunnyUI 弹窗】中性说明类用 Blue。
                Sunny.UI.UIMessageBox.Show("当前完成判定 = 自动PASS，无需下料判定。\n\n" +
                    "如需人工判定，到系统设置 → 工艺策略 把完成判定切到\"待判定\"。",
                    "下料判定", Sunny.UI.UIStyle.Blue, Sunny.UI.UIMessageBoxButtons.OK, true, 0);
                return;
            }

            int[] ids = GetSelectedDeviceIds();
            if (ids == null) return;

            using (var form = new UnloadJudgeForm(ids, _deviceManager))
            {
                ThemeManager.ApplyTo(form);
                form.ShowDialog(this);
                WriteLog($"下料判定窗口已关闭（{ids.Length} 台送判，明细见历史查询 CSV）");
            }
        }

        /// <summary>
        /// 全部停止（急停）按钮点击（）
        /// 一键关闭所有真空阀 + 断开所有载台上电 + 停止送风机，带防误触确认。
        /// </summary>
        private async void btnStopAll_Click(object sender, EventArgs e)
        {
            // 【SunnyUI 确认框】同启动确认：OKCancel，确定=True 继续（YesNoCancel 在 3.9.8 只出单键，见上）。
            // 【文案压到 5 短行】UIMessageBox 限高不可调（内部滚动+末行会被按钮区裁掉，
            // 真屏截图实证）：去空行去"将执行"头，每行不超 15 字不换行，5 行一次看全。
            if (!Sunny.UI.UIMessageBox.Show(
                "确认【全部停止】？\n" +
                "1. 关闭所有 72 路真空阀\n" +
                "2. 断开所有 72 路载台上电\n" +
                "3. 停止送风机\n" +
                "此操作不可撤销，请确认现场安全！",
                "全部停止（急停）",
                Sunny.UI.UIStyle.Orange, Sunny.UI.UIMessageBoxButtons.OKCancel, true, 0)) return;

            // 急停需要耦合器（关阀+断载台电）：先异步连接；连不上要明确告诉
            // 操作员，否则可能误以为阀门已关闭（安全提示）。
            if (!await EnsureIoReadyAsync()) return;

            // 【大扫荡】急停下发失败必须明示：StopAll 写失败抛异常（状态不清、台还显示在测），
            // async void 里不接住即崩溃；接住弹框，操作员看得见"没停掉"。
            try
            {
                _deviceManager.StopAll();
            }
            catch (Exception ex)
            {
                WriteLog("[急停] 下发失败：" + ex.Message + "（部分阀/电可能还开着，请检查耦合器后重试）");
                Sunny.UI.UIMessageBox.Show("急停下发失败：\n\n" + ex.Message +
                    "\n\n部分阀门/载台电可能还开着！请检查耦合器连接后重试急停。",
                    "急停失败", Sunny.UI.UIStyle.Red, Sunny.UI.UIMessageBoxButtons.OK, true, 0);
                return;
            }
            WriteLog("已执行全部停止（急停）");
        }

        #endregion

        /// <summary>
        /// 获取当前选中的设备编号数组（）
        /// 从工位网格读取所有选中工位。
        /// 一个都没选时弹提示并返回 null。
        /// </summary>
        /// <returns>选中的设备编号数组；未选择时返回 null</returns>
        private int[] GetSelectedDeviceIds()
        {
            int[] ids = _gridView != null ? _gridView.GetSelectedDeviceIds() : new int[0];

            if (ids.Length == 0)
            {
                // 【SunnyUI 弹窗】中性说明类用 Blue（操作区 7 按钮共用的选台提示）。
                Sunny.UI.UIMessageBox.Show("请先在气压表区域选中要操作的设备\n（点击面板或用行全选按钮）",
                    "提示", Sunny.UI.UIStyle.Blue, Sunny.UI.UIMessageBoxButtons.OK, true, 0);
                return null;
            }

            return ids;
        }

        /// <summary>
        /// 时间更新定时器 Tick 事件
        /// 每秒更新状态栏的当前时间显示
        /// </summary>
        private void timerTime_Tick(object sender, EventArgs e)
        {
            // 【大扫荡】关窗守卫：全仓他窗 Tick 都有 _closed，此处独漏；
            // 关闭瞬间 Tick 与 Dispose 竞态即碰已释放 toolStrip。
            if (_mainClosing || this.IsDisposed || this.Disposing || !this.IsHandleCreated) return;
            if (toolStripStatusLabelTime == null || toolStripStatusLabelTime.IsDisposed) return;
            toolStripStatusLabelTime.Text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        }

        // ===================== 扫码枪事件处理（V1.16 新增） =====================

        /// <summary>
        /// 扫码完成事件处理（已封送到 UI 线程，可直接操作控件）
        /// 扫码结果写入 LOG 日志，供操作追溯
        /// </summary>
        /// <param name="sender">扫码枪服务</param>
        /// <param name="barcode">扫到的条码内容</param>
        private void Scanner_OnBarcodeScanned(object sender, string barcode)
        {
            // 退出期丢弃（WriteLog 虽自拦，早退少一次排队）。
            if (_mainClosing || this.IsDisposed || this.Disposing) return;
            // 写日志（条码内容可能含敏感字符，仅记录内容即可）
            WriteLog($"[扫码枪] 读码成功: {barcode}");

            // 【预留】如需根据扫码内容匹配设备/配方，可在这里扩展业务
            // TODO: 根据扫码内容匹配设备/配方，触发对应业务流程
        }

        /// <summary>
        /// 扫码枪连接状态变化事件处理（已封送到 UI 线程）
        /// 把连接成功/未找到端口/错误等状态写入 LOG 日志
        /// </summary>
        /// <param name="sender">扫码枪服务</param>
        /// <param name="message">状态描述文本</param>
        private void Scanner_OnStatusChanged(object sender, string message)
        {
            // 退出期丢弃（同上）。
            if (_mainClosing || this.IsDisposed || this.Disposing) return;
            WriteLog($"[扫码枪] {message}");

            // 扫码枪连接状态变化 → 刷新状态栏显示（已连接/未连接/未启用）
            RefreshScannerStatus();
        }

        /// <summary>
        /// 刷新状态栏"扫码枪"连接状态（）
        /// 让操作员在底部状态栏一眼看到扫码枪当前连接状态：
        /// - 已连接 = 绿；未连接 = 红；未启用（App.config 关掉）= 灰。
        /// 与顶部"通讯模块状态"（耦合器）、送风机状态标签一起，
        /// 构成完整的设备连接状态总览（四个设备断了哪个一眼可见）。
        /// </summary>
        private void RefreshScannerStatus()
        {
            // 加 _mainClosing（排队回调关后丢弃）。
            if (_mainClosing || this.IsDisposed || this.Disposing) return;

            try
            {
                if (this.InvokeRequired)
                {
                    this.BeginInvoke(new Action(RefreshScannerStatus));
                    return;
                }

                if (!_config.ScannerEnabled || _scanner == null)
                {
                    toolStripStatusLabelScanner.Text = "扫码枪: 未启用";
                    toolStripStatusLabelScanner.ForeColor = Color.Gray;
                }
                else if (_scanner.IsConnected)
                {
                    toolStripStatusLabelScanner.Text = "扫码枪: 已连接";
                    toolStripStatusLabelScanner.ForeColor = Color.Green;
                }
                else
                {
                    toolStripStatusLabelScanner.Text = "扫码枪: 未连接";
                    toolStripStatusLabelScanner.ForeColor = Color.Red;
                }
            }
            catch (ObjectDisposedException)
            {
                // 窗体已释放，忽略
            }
            catch (InvalidOperationException)
            {
                // 窗体释放中，忽略
            }
        }

        /// <summary>
        /// 写入日志到右侧 LOG 文本框
        /// 自动添加时间戳，最新日志显示在末尾并自动滚动
        /// 日志不只显示在 UI 文本框（内存）里，同时由 <see cref="AgingTestSystem.Services.AppLogFileWriter"/>
        /// 追加写入本地文件 Logs\AppLog_yyyyMMdd.log（按日期分文件）。程序重启后日志不丢失，
        /// 可离线追溯。写文件失败静默处理，不影响界面显示。
        /// </summary>
        /// <param name="message">日志消息</param>
        private void WriteLog(string message)
        {
            // 退出/释放期 UI 丢弃、文件照写：此方法此前零守卫，退出瞬间排队回调
            // 直碰 txtLog 即炸（UI 线程 ObjectDisposedException 弹框）；文件写无窗口依赖，照写。
            string logLine = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}\r\n";
            try
            {
                if (!_mainClosing && !this.IsDisposed && !this.Disposing
                    && txtLog != null && !txtLog.IsDisposed)
                {
                    // 【修复 M8】限制日志文本框最大字符数，避免长时间运行后 GDI 句柄耗尽或卡顿
                    // 超过上限时裁剪掉旧内容，只保留最近一半
                    if (txtLog.TextLength > MaxLogTextLength)
                    {
                        txtLog.Text = txtLog.Text.Substring(txtLog.TextLength - LogTrimKeepLength);
                    }

                    // 追加到日志文本框
                    txtLog.AppendText(logLine);
                }
            }
            catch { }

            // 同一行日志同时写入本地文件（Logs\AppLog_yyyyMMdd.log），
            // 与 UI 显示内容一致；内部有 lock 线程安全 + 写失败静默，不影响主流程
            AgingTestSystem.Services.AppLogFileWriter.Write(logLine);
        }

        /// <summary>
        /// 窗体关闭：首行置退出标记 → 先退订事件 → 再 Dispose（顺序不可反，
        /// 否则 Dispose 中事件回调已释放 UI；退订拦不住已排队回调，靠入口 _mainClosing 拦）。
        /// </summary>
        private void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            _mainClosing = true;
            // 长按计时器停手（关窗期间不该再弹校准窗；它虽在 components 容器里会随窗体释放，
            // 但这里先停可避免"关窗瞬间长按到点"的竞态）。
            StopFanLongPress();
            // 退出恰撞后台连接时，"连接中"提示窗靠 async finally 才关，会成孤儿泄漏：
            // 这里先关（HideConnecting 已做空/释放判空，后台 finally 再调一次无害）。
            HideConnecting();
            if (_deviceManager != null)
            {
                _deviceManager.OnBatchDataUpdated -= DeviceManager_OnBatchDataUpdated;
                _deviceManager.OnScanProgress -= DeviceManager_OnScanProgress;
                _deviceManager.OnQuickTrackDataUpdated -= DeviceManager_OnQuickTrackDataUpdated;
                _deviceManager.OnConnectionStatusChanged -= DeviceManager_OnConnectionStatusChanged;
                _deviceManager.OnFanDataUpdated -= DeviceManager_OnFanDataUpdated;
                _deviceManager.OnDiagnostic -= DeviceManager_OnDiagnostic;
                _deviceManager.OnVacuumAlarm -= DeviceManager_OnVacuumAlarm;
                _deviceManager.OnAlarmCleared -= DeviceManager_OnAlarmCleared;
            }
            // 蜂鸣器退出收尾：还响着就尽量写 OFF（要在 Dispose 前写，争一个"退出不残留输出"；两路各一）
            _fanBuzzer.FinishIfRunning("程序退出");
            _vacuumBuzzer.FinishIfRunning("程序退出");
            _deviceManager?.Dispose();

            if (_scanner != null)
            {
                _scanner.OnBarcodeScanned -= Scanner_OnBarcodeScanned;
                _scanner.OnStatusChanged -= Scanner_OnStatusChanged;
                _scanner.Dispose();
                _scanner = null;
            }

            // 下拉弹窗失焦自关，无需手动释放；网格事件退订防重建时旧画布被拽住
            if (_gridView != null)
            {
                _gridView.OnSetClicked -= Panel_OnSetClicked;
                _gridView.OnLog -= GridView_OnLog;
                _gridView.OnSelectionChanged -= GridView_OnSelectionChanged;
            }
        }

        /// <summary>
        /// 网格内部动作日志转发主窗 LOG（具名方法，可退订；见装配处与 FormClosing）。
        /// </summary>
        private void GridView_OnLog(object sender, string message)
        {
            WriteLog(message);
        }

        /// <summary>
        /// 工位勾选状态变化 → 设备管理器写 IO（客户 2026-12 需求：勾选联动）。
        /// <para>做什么：勾上工位 → 开真空+上电（产品测试用）；取消勾选 → 关真空+下电。
        /// 开关关闭时什么都不做（勾选只作批量选择用，不动硬件）。</para>
        /// <para>为什么 IO 写在设备管理器而不是这里：输出点编号规则（真空阀=TotalInputs+台号，
        /// 载台电=TotalInputs+TotalBarometers+台号）只有设备管理器清楚，
        /// 主窗体不该自己拼点号（拼错就是往别的台下发指令）。</para>
        /// <para>为什么不弹模态提示框：勾选是高频动作，普通情况下的"没动作"用
        /// "面板高亮描边 + 状态栏一句话"反馈即可，不挡画面也能说清原因。</para>
        /// <para>【例外：取消勾选且其中有正在烧屏的台 → 必须弹窗让操作员决策】。
        /// 取消勾选的常规语义是"这台不测了 → 关气断电"，可碰上正在烧的屏就直接断电，
        /// 等于把产品中途断电烧坏（事故）；静默跳过又会被当成"软件没反应"。
        /// 所以这两种后果必须由操作员自己选（全部断电关气 / 跳过烧屏台），
        /// 见 <see cref="HandleSelectionCancelWithDecision"/>。</para>
        /// </summary>
        private void GridView_OnSelectionChanged(object sender, WorkstationGridView.SelectionChangedEventArgs e)
        {
            if (_mainClosing || this.IsDisposed || this.Disposing) return;
            if (e == null || e.DeviceIds == null || e.DeviceIds.Length == 0) return;

            // 【取消勾选且含正在烧屏的台】→ 弹窗让操作员决策（断电关气 / 跳过），
            // 决策后由设备管理器按选择执行（停止烧屏要连状态机一起停，不能只写 IO）。
            if (!e.Selected)
            {
                int[] conflicts = _deviceManager.GetSelectionCancelConflicts(e.DeviceIds);
                if (conflicts != null && conflicts.Length > 0)
                {
                    HandleSelectionCancelWithDecision(e.DeviceIds, conflicts);
                    return;
                }
            }

            // 联动开关的判定在设备管理器里（单一出处：它才知道台是否在测）；
            // 这里不做重复判断，避免两边口径不一致。
            DeviceManager.SelectionPowerResult result =
                _deviceManager.ApplySelectionPower(e.DeviceIds, e.Selected);
            if (result == null) return;

            // 兜底：万一仍有在测台被联动跳过（正常路径已在上面弹窗处理），
            // 保持勾选——否则该台从选中集消失，【停止运行】再也停不到它。
            if (!e.Selected && result.SkippedInTest != null && result.SkippedInTest.Length > 0)
            {
                foreach (int id in result.SkippedInTest)
                {
                    _gridView.SetSelected(id, true);
                }
            }

            // 反馈优先级：下发失败 > 在测被保护 > 联动开关关闭（失败最需要立刻看到）。
            if (result.Failed != null && result.Failed.Length > 0)
            {
                _gridView.HighlightDevices(result.Failed, WorkstationGridView.SelectionHighlightKind.Error);
                ShowStatusHint(
                    AgingSequencer.BuildSelectionPowerHint(result.Failed,
                        AgingSequencer.SelectionPowerDecision.Failed, e.Selected),
                    Color.Red);
                WriteLog($"[勾选联动] 台{string.Join(",", result.Failed)} 输出下发失败（面板已标红）");
            }
            else if (result.SkippedInTest != null && result.SkippedInTest.Length > 0)
            {
                _gridView.HighlightDevices(result.SkippedInTest,
                    WorkstationGridView.SelectionHighlightKind.Warning);
                ShowStatusHint(
                    AgingSequencer.BuildSelectionPowerHint(result.SkippedInTest,
                        AgingSequencer.SelectionPowerDecision.SkipInTest, e.Selected),
                    Color.DarkOrange);
                WriteLog($"[勾选联动] 台{string.Join(",", result.SkippedInTest)} 在老化计时中，联动已跳过（未断电）");
            }
            else if (result.SkippedDisabled != null && result.SkippedDisabled.Length > 0)
            {
                _gridView.HighlightDevices(result.SkippedDisabled,
                    WorkstationGridView.SelectionHighlightKind.Warning);
                ShowStatusHint(
                    AgingSequencer.BuildSelectionPowerHint(result.SkippedDisabled,
                        AgingSequencer.SelectionPowerDecision.SkipDisabled, e.Selected),
                    Color.Gray);
                WriteLog("[勾选联动] 联动开关已关闭，本次未下发任何输出");
            }
        }

        /// <summary>
        /// 取消勾选时遇到"正在烧屏"的台 → 弹窗让操作员决策，再按决策执行并反馈。
        /// <para>【两种决策】跳过烧屏台：这台保持原样（继续烧屏、保持勾选、不断电），
        /// 其余被取消的台照常关气断电；全部断电关气：这台停止烧屏并断电（本次不判完成）。
        /// 两者都是操作员明确选出来的，所以无论选哪个都要把结果说清楚（哪台做了什么）。</para>
        /// <para>【为什么跳过的台要回滚勾选】："保持原样"不只是输出不变，
        /// 勾选框也得回到勾上态——否则操作员看到"勾选取消了、电还通着"，
        /// 又会以为软件没反应；而且该台留在选中集里，【停止运行】才停得到它。</para>
        /// <para>【为什么断电失败也要回滚勾选】：写失败时台仍在烧屏（状态机没清），
        /// 勾选若留在取消态，这台既没停掉、又不在选中集里，流程直接断掉。</para>
        /// </summary>
        private void HandleSelectionCancelWithDecision(int[] cancelIds, int[] conflicts)
        {
            AgingSequencer.SelectionCancelChoice choice =
                AgingTestSystem.Dialogs.SelectionCancelConflictForm.ShowConflict(this, conflicts);

            // 关窗竞态自查：弹窗期间主窗可能被程序关闭，此时不该再写 IO（关窗路径会自己 StopAll）
            if (_mainClosing || this.IsDisposed || this.Disposing) return;

            DeviceManager.SelectionCancelResult result =
                _deviceManager.ApplySelectionCancel(cancelIds, choice);
            if (result == null) return;

            // 跳过 / 失败的台：回滚成"仍勾选"（见方法注释）
            if (result.Skipped != null)
            {
                foreach (int id in result.Skipped) _gridView.SetSelected(id, true);
            }
            if (result.Failed != null)
            {
                foreach (int id in result.Failed) _gridView.SetSelected(id, true);
            }
            // 【V2.1.3 补漏】其余台（弹窗期间恰好在测被跳过 / 断电失败）同样要回滚勾选：
            // 它们既没被断电（仍在烧屏/仍在测），勾选若留在取消态，
            // 【停止运行】（取的是"选中的台"）就再也停不到它们 → 流程直接断掉。
            // （正常路径有同样的回滚，这里是弹窗路径，两处口径必须一致。）
            if (result.SkippedInTest != null)
            {
                foreach (int id in result.SkippedInTest) _gridView.SetSelected(id, true);
            }
            if (result.FailedOthers != null)
            {
                foreach (int id in result.FailedOthers) _gridView.SetSelected(id, true);
            }

            // 反馈优先级：失败 > 跳过 > 已停止（失败最需要立刻看到）
            if (result.Failed != null && result.Failed.Length > 0)
            {
                _gridView.HighlightDevices(result.Failed, WorkstationGridView.SelectionHighlightKind.Error);
                ShowStatusHint(
                    AgingSequencer.BuildSelectionCancelConflictHint(result.Stopped, result.Skipped, result.Failed),
                    Color.Red);
                WriteLog($"[勾选联动] 台{string.Join(",", result.Failed)} 断电关气失败，仍在烧屏（已保持勾选）");
                // 失败需要人工介入（查耦合器），用弹窗确保被看见；只此一处用模态，其余一律不挡画面
                Sunny.UI.UIMessageBox.Show(
                    "断电关气下发失败：\n\n" +
                    AgingSequencer.FormatStationIds(result.Failed) + "仍在烧屏，输出未变。\n\n" +
                    "请检查耦合器连接后重试（该台已保持勾选，可用【停止运行】重试）。",
                    "断电失败", Sunny.UI.UIStyle.Red, Sunny.UI.UIMessageBoxButtons.OK, true, 0);
            }
            else if (result.Skipped != null && result.Skipped.Length > 0)
            {
                _gridView.HighlightDevices(result.Skipped, WorkstationGridView.SelectionHighlightKind.Warning);
                ShowStatusHint(
                    AgingSequencer.BuildSelectionCancelConflictHint(result.Stopped, result.Skipped, result.Failed),
                    Color.DarkOrange);
                WriteLog($"[勾选联动] 台{string.Join(",", result.Skipped)} 在烧屏，按操作员选择保持原样（未断电）");
            }
            else if (result.Stopped != null && result.Stopped.Length > 0)
            {
                ShowStatusHint(
                    AgingSequencer.BuildSelectionCancelConflictHint(result.Stopped, result.Skipped, result.Failed),
                    Color.DarkOrange);
                WriteLog($"[勾选联动] 台{string.Join(",", result.Stopped)} 按操作员选择停止烧屏并断电关气");
            }

            // 其余被取消的台：断电失败 / 联动开关关闭 / 恰好在测（竞态兜底）分别反馈
            if (result.FailedOthers != null && result.FailedOthers.Length > 0)
            {
                _gridView.HighlightDevices(result.FailedOthers, WorkstationGridView.SelectionHighlightKind.Error);
                ShowStatusHint(
                    AgingSequencer.BuildSelectionPowerHint(result.FailedOthers,
                        AgingSequencer.SelectionPowerDecision.Failed, true),
                    Color.Red);
                WriteLog($"[勾选联动] 台{string.Join(",", result.FailedOthers)} 断电关气下发失败（面板已标红）");
            }
            else if (result.SkippedInTest != null && result.SkippedInTest.Length > 0)
            {
                _gridView.HighlightDevices(result.SkippedInTest,
                    WorkstationGridView.SelectionHighlightKind.Warning);
                ShowStatusHint(
                    AgingSequencer.BuildSelectionPowerHint(result.SkippedInTest,
                        AgingSequencer.SelectionPowerDecision.SkipInTest, true),
                    Color.DarkOrange);
            }
            else if (result.Disabled != null && result.Disabled.Length > 0)
            {
                _gridView.HighlightDevices(result.Disabled,
                    WorkstationGridView.SelectionHighlightKind.Warning);
                ShowStatusHint(
                    AgingSequencer.BuildSelectionPowerHint(result.Disabled,
                        AgingSequencer.SelectionPowerDecision.SkipDisabled, true),
                    Color.Gray);
                WriteLog("[勾选联动] 联动开关已关闭，本次未下发任何输出");
            }
        }

        /// <summary>
        /// 状态栏临时提示（勾选联动等"为什么不动作"的现场反馈）。
        /// <para>为什么放状态栏最前面：状态栏宽度不够时靠右的标签先被裁掉，
        /// 提示必须优先可见（它是给操作员的即时反馈，不是装饰）。</para>
        /// <para>为什么不写日志代替提示：日志要主动去翻才看得到，状态栏是常驻视线内。</para>
        /// </summary>
        /// <param name="text">提示文字（空串则忽略）</param>
        /// <param name="color">提示颜色（红=失败、橙=被保护跳过、灰=配置态跳过）</param>
        private void ShowStatusHint(string text, Color color)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (_mainClosing || this.IsDisposed || this.Disposing) return;

            if (_statusHintLabel == null)
            {
                _statusHintLabel = new ToolStripStatusLabel();
                _statusHintLabel.Name = "statusHintLabel";
                // 插最前：宽度不够时靠右的先被裁，提示要优先可见
                statusStripMain.Items.Insert(0, _statusHintLabel);
            }
            _statusHintLabel.Text = text;
            _statusHintLabel.ForeColor = color;
            _statusHintLabel.Visible = true;

            if (_statusHintTimer == null)
            {
                // 挂 components 容器随窗体自动释放（不手动 Dispose，避免释放顺序坑）
                _statusHintTimer = new System.Windows.Forms.Timer(components);
                _statusHintTimer.Interval = StatusHintDurationMs;
                _statusHintTimer.Tick += StatusHintTimer_Tick;
            }
            _statusHintTimer.Stop();
            _statusHintTimer.Start();
        }

        /// <summary>
        /// 状态栏提示到点清除（关窗竞态自查：关窗瞬间可能还排着一次 Tick）。
        /// </summary>
        private void StatusHintTimer_Tick(object sender, EventArgs e)
        {
            if (_mainClosing || this.IsDisposed || this.Disposing)
            {
                if (_statusHintTimer != null) _statusHintTimer.Stop();
                return;
            }
            _statusHintTimer.Stop();
            if (_statusHintLabel != null && !_statusHintLabel.IsDisposed)
            {
                _statusHintLabel.Text = "";
                _statusHintLabel.Visible = false;
            }
        }
    }
}
