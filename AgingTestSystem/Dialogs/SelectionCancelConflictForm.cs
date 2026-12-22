using System;
using System.Drawing;
using System.Windows.Forms;
using Sunny.UI;
using AgingTestSystem.Services;

namespace AgingTestSystem.Dialogs
{
    /// <summary>
    /// 取消勾选与"正在烧屏"冲突的决策窗（客户 2026-12 需求）。
    /// <para><b>什么场景弹这个窗</b>：操作员在工位网格里取消勾选，而被取消的这几台里
    /// 有正在烧屏测试的台。取消勾选的常规语义是"这台不测了 → 关真空 ＋ 断电"，
    /// 但碰上正在烧的屏就直接断电，等于把产品中途断电烧坏（那是事故）；
    /// 而静默跳过又会被当成"软件没反应"（勾选框取消了、电还通着）。
    /// 所以把两种后果并排摆出来，让操作员自己决定。</para>
    /// <para><b>为什么用自建窗而不是系统 MessageBox</b>：这两个选择的后果差别很大
    /// （一个是保护在烧的产品，一个是中断烧屏），"是/否"这种按钮文字现场根本分不清，
    /// 必须把后果写进按钮与说明里；而且系统 MessageBox 的默认按钮落在"确定"上，
    /// 顺手一个回车就会把正在烧的屏全停掉——本窗把默认焦点放在安全的"跳过"上。</para>
    /// <para><b>两个选择</b>：</para>
    /// <list type="bullet">
    /// <item>【跳过烧屏台】：这几台保持原样（继续烧屏、保持勾选、不断电），其余工位照常关气断电。</item>
    /// <item>【全部断电关气】：这几台停止烧屏并关气断电（本次不判完成，事件记"中止"）。</item>
    /// </list>
    /// <para><b>关闭窗（点 X / Esc）＝跳过</b>：用户没做选择时不能替他做危险决定，
    /// 保守按"跳过烧屏台"处理（在烧的屏不动，其余台照常断电关气）。</para>
    /// <para><b>缩放口径</b>：照抄 <c>FanCalibrationForm</c>——<c>AutoScaleMode=None</c> ＋
    /// <c>ZoomScaleRect</c>（Sunny 自己做缩放）；不设 <c>AutoScaleDimensions</c>
    /// （微软雅黑 9F 与 (6,12) 基准对不上，设了会被固化成 7×17，客户区缩小导致内容溢出）。
    /// <b>标题区</b>：UIForm 自绘蓝标题占 35px，绝对定位内容从 y=47 起排（Y&lt;35 会被静默搬到 35 压标题）。</para>
    /// <code>
    /// ┌────────────────────────────────────────────────────────┐
    /// │ 取消勾选与烧屏冲突                        (蓝标题 35px)│
    /// ├────────────────────────────────────────────────────────┤
    /// │ 取消选中的工位中有 2 台正在烧屏测试                    │ ← 11pt 加粗
    /// │ 3号、7号                                            │ ← 12pt 加粗 橙色（台号一眼可见）
    /// │                                                      │
    /// │ 【跳过烧屏台】这两台保持烧屏与勾选，其余工位照常断电关气│ ← 9pt 灰
    /// │ 【全部断电关气】这两台停止烧屏并断电，本次不判完成      │ ← 9pt 灰
    /// │                                                      │
    /// │   [ 跳过烧屏台 ]   [ 全部断电关气 ]                   │ ← 蓝=安全默认焦点 / 橙=危险
    /// └────────────────────────────────────────────────────────┘
    /// </code>
    /// </summary>
    public partial class SelectionCancelConflictForm : UIForm
    {
        /// <summary>正在烧屏、需要用户决策的台号</summary>
        private readonly int[] _inTestIds;

        /// <summary>主提示（取消选中的台里有几台正在烧屏）</summary>
        private UILabel _lblTitle;

        /// <summary>台号清单（放大加粗，让操作员一眼扫到是自己点的那些台）</summary>
        private UILabel _lblIds;

        /// <summary>选项一说明（跳过）</summary>
        private UILabel _lblOptSkip;

        /// <summary>选项二说明（全部断电关气）</summary>
        private UILabel _lblOptStop;

        /// <summary>跳过烧屏台（安全，默认焦点）</summary>
        private UIButton _btnSkip;

        /// <summary>全部断电关气（危险，橙色）</summary>
        private UIButton _btnStopAll;

        /// <summary>按钮悬停说明（无容器托管，关闭时手动释放）</summary>
        private ToolTip _tip;

        /// <summary>窗体关闭标志（关窗后不再写控件）</summary>
        private bool _closed;

        /// <summary>
        /// 用户的选择（默认"跳过烧屏台"＝关闭窗口/未做选择时的安全默认）。
        /// </summary>
        public AgingSequencer.SelectionCancelChoice Choice { get; private set; }

        /// <summary>
        /// 设计器预览用无参构造（空快照占位；文案为空串）。
        /// </summary>
        public SelectionCancelConflictForm() : this(new int[0])
        {
        }

        /// <summary>
        /// 打开决策窗。
        /// </summary>
        /// <param name="inTestIds">正在烧屏、需要用户决策的台号</param>
        public SelectionCancelConflictForm(int[] inTestIds)
        {
            _inTestIds = inTestIds ?? new int[0];
            Choice = AgingSequencer.SelectionCancelChoice.SkipInTest;

            InitializeComponent();

            _lblTitle.Text = AgingSequencer.BuildSelectionCancelConflictText(_inTestIds);
            _lblIds.Text = AgingSequencer.FormatStationIds(_inTestIds);

            // 悬停说明：按钮文字短（现场一眼认得出），后果写悬停里
            _tip = new ToolTip();
            _tip.ShowAlways = true;
            _tip.SetToolTip(_btnSkip,
                SettingsForm.WrapTooltip(
                    AgingSequencer.FormatStationIds(_inTestIds) +
                    "保持烧屏与勾选不变；其余被取消的工位照常关真空＋断电。"));
            _tip.SetToolTip(_btnStopAll,
                SettingsForm.WrapTooltip(
                    AgingSequencer.FormatStationIds(_inTestIds) +
                    "停止烧屏并关真空＋断电（本次不判完成，事件记中止）；其余被取消的工位照常关真空＋断电。"));

            // 回车=安全选项（跳过），Esc/点 X 也是跳过（Choice 的默认值）
            this.AcceptButton = _btnSkip;

            // 悬停提示没有托管容器（components 为空容器），挂 Disposed 事件兜底释放：
            // 构造了没 Show 就被释放的路径走不到 OnFormClosed。
            this.Disposed += (s, e) =>
            {
                try { if (_tip != null) { _tip.Dispose(); _tip = null; } }
                catch { }
            };
        }

        /// <summary>
        /// 打开决策窗并返回用户的选择（默认值＝跳过烧屏台）。
        /// </summary>
        /// <param name="owner">父窗体（模态归属用）</param>
        /// <param name="inTestIds">正在烧屏、需要用户决策的台号</param>
        /// <returns>用户的选择</returns>
        public static AgingSequencer.SelectionCancelChoice ShowConflict(IWin32Window owner, int[] inTestIds)
        {
            using (var form = new SelectionCancelConflictForm(inTestIds))
            {
                ThemeManager.ApplyTo(form);
                form.ShowDialog(owner);
                return form.Choice;
            }
        }

        /// <summary>
        /// 打开时焦点直接落在"跳过烧屏台"（安全选项）：操作员连按回车不会中断正在烧的屏。
        /// </summary>
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            try { _btnSkip.Focus(); } catch { }
        }

        /// <summary>
        /// 【跳过烧屏台】：这几台保持原样（继续烧屏、保持勾选、不断电），其余台照常关气断电。
        /// </summary>
        private void btnSkip_Click(object sender, EventArgs e)
        {
            if (_closed || IsDisposed) return;
            Choice = AgingSequencer.SelectionCancelChoice.SkipInTest;
            DialogResult = DialogResult.Cancel;
            Close();
        }

        /// <summary>
        /// 【全部断电关气】：这几台停止烧屏并关气断电（由调用方走 DeviceManager.StopTesting 执行，
        /// 本窗只负责收集决策，不碰硬件）。
        /// </summary>
        private void btnStopAll_Click(object sender, EventArgs e)
        {
            if (_closed || IsDisposed) return;
            Choice = AgingSequencer.SelectionCancelChoice.StopAll;
            DialogResult = DialogResult.OK;
            Close();
        }

        /// <summary>
        /// 窗体关闭：置关闭标志并释放悬停提示（无托管组件，手动释放）。
        /// </summary>
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _closed = true;
            try { if (_tip != null) { _tip.Dispose(); _tip = null; } }
            catch { }
            base.OnFormClosed(e);
        }
    }
}
