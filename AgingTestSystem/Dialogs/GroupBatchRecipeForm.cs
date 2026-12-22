using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Sunny.UI;
using AgingTestSystem.Models;
using AgingTestSystem.Services;

namespace AgingTestSystem.Dialogs
{
    /// <summary>
    /// 分组批量设置配方窗（每组一个台号范围 + 一个配方，一次下发多组）。
    /// </summary>
    /// <remarks>
    /// <para><b>解决什么</b>：客户《Burn in 新设备相关问题汇总》里的诉求——
    /// "设定 1-10 工位 4H 结束烧屏，11-20 工位 8H 结束烧屏，4H 后只关闭 1-10 工位，
    /// 不能关闭 11-20"。程序侧"到时只关对应工位"本来就是逐台判定的
    /// （每台按自己的配方烧屏时长定格、到时只断自己的阀和电），
    /// 真正缺的是<b>一次把不同工位组设成不同烧屏时长</b>的操作入口：
    /// 原【批量设置配方】是"一个配方 → 所有选中台"，而且要在 72 格触摸屏上
    /// 手工框选 20 个格子，又慢又容易漏。</para>
    /// <para><b>怎么用</b>：每行一组 = 台号范围（"1-10"）+ 配方（从配方库里选）；
    /// 点【应用】一次性下发。每组按自己的配方烧屏时长分别到时、只关自己那组。</para>
    /// <para><b>为什么不手输配方名</b>：配方名手输错会静默回退全局配置（串配方），
    /// 这是 V1.88.13 踩过的坑，所以配方一律走下拉选择。</para>
    /// <para><b>布局</b>（UIForm 自绘蓝标题占 35px，绝对定位内容从 y=47 起排；
    /// 缩放口径照抄 <c>SelectionCancelConflictForm</c>：<c>AutoScaleMode=None</c> + <c>ZoomScaleRect</c>）：</para>
    /// <code>
    /// ┌──────────────────────────────────────────────────────┐
    /// │ 分组批量设置配方                            (蓝标题)  │  ← UIForm 自绘 35px
    /// ├──────────────────────────────────────────────────────┤
    /// │ 每行一组：台号范围 + 配方；各组按各自时长分别到时关闭  │  ← 一行短句说明
    /// │ ┌────────────┬──────────────────┬───────────────┐   │
    /// │ │ 台号范围   │ 配方             │ （空行）      │   │
    /// │ │ 1-10       │ 4小时            │               │   │  ← 分组表（可加行）
    /// │ │ 11-20      │ 8小时            │               │   │
    /// │ └────────────┴──────────────────┴───────────────┘   │
    /// │ (结果/错误一行，平时留白)                            │
    /// │ [添加一组] [删除选中组]        [应用] [关闭]         │
    /// └──────────────────────────────────────────────────────┘
    /// </code>
    /// </remarks>
    public partial class GroupBatchRecipeForm : UIForm
    {
        /// <summary>设备管理器（把配方应用到工位；null 时不可应用，只作查看）</summary>
        private readonly DeviceManager _deviceManager;

        /// <summary>主窗体共享的配方列表（下拉选项来源；只读不改）</summary>
        private readonly List<RecipeConfig> _recipes;

        /// <summary>工位总数（台号合法范围 1 ~ TotalBarometers）</summary>
        private readonly int _maxStation;

        /// <summary>分组表：列 = 台号范围 / 配方</summary>
        private UIDataGridView _grid;

        /// <summary>顶部说明（一行短句）</summary>
        private UILabel _lblHint;

        /// <summary>结果/错误提示（平时整行留白，出错才出红字）</summary>
        private UILabel _lblResult;

        /// <summary>添加一组</summary>
        private UIButton _btnAddRow;

        /// <summary>删除选中组</summary>
        private UIButton _btnDelRow;

        /// <summary>应用（下发到工位）</summary>
        private UIButton _btnApply;

        /// <summary>关闭</summary>
        private UIButton _btnClose;

        /// <summary>悬停说明</summary>
        private ToolTip _tip;

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="deviceManager">设备管理器（把配方应用（写入工位静态信息）到工位）</param>
        /// <param name="recipes">主窗体共享的配方列表（下拉选项来源）</param>
        public GroupBatchRecipeForm(DeviceManager deviceManager, List<RecipeConfig> recipes)
        {
            InitializeComponent();

            _deviceManager = deviceManager;
            _recipes = recipes ?? new List<RecipeConfig>();
            _maxStation = deviceManager != null && deviceManager.Config != null
                ? deviceManager.Config.TotalBarometers
                : 0;

            FillRecipeColumn();
            AddRow();
            SetupTooltips();

            // ToolTip 没有托管容器（components 为 null），窗体释放时手动放，
            // 否则它会拖到终结器线程才回收（终结器线程碰 UI 控件会炸）。
            this.Disposed += (s, e) =>
            {
                if (_tip != null)
                {
                    _tip.Dispose();
                    _tip = null;
                }
            };
        }

        /// <summary>
        /// 把配方库里的名字填进"配方"列的下拉（只能选库中配方，不许手输）。
        /// </summary>
        private void FillRecipeColumn()
        {
            if (_grid == null || _grid.Columns.Count < 2) return;
            var col = _grid.Columns[1] as DataGridViewComboBoxColumn;
            if (col == null) return;
            col.Items.Clear();
            foreach (RecipeConfig recipe in _recipes)
            {
                if (recipe == null || string.IsNullOrEmpty(recipe.Name)) continue;
                col.Items.Add(recipe.Name);
            }
        }

        /// <summary>加一个空分组行（台号范围空、配方空）。</summary>
        private void AddRow()
        {
            if (_grid == null) return;
            int idx = _grid.Rows.Add();
            var row = _grid.Rows[idx];
            row.Cells[0].Value = "";
            row.Cells[1].Value = "";
        }

        /// <summary>给两个按钮挂悬停说明（规则同全仓：说明写清"做什么/填错会怎样"）。</summary>
        private void SetupTooltips()
        {
            _tip = new ToolTip();
            _tip.SetToolTip(_btnAddRow,
                SettingsForm.WrapTooltip("加一组：左边填台号范围（如 1-10），右边选配方；一组就是一批工位用同一个配方。"));
            _tip.SetToolTip(_btnDelRow,
                SettingsForm.WrapTooltip("删掉当前选中的分组行（不会影响已经下发的配方）。"));
            _tip.SetToolTip(_btnApply,
                SettingsForm.WrapTooltip("把上面每一组一次性下发给对应工位。各组按自己的烧屏时长分别到时，只关自己那组。"));
            _tip.SetToolTip(_grid,
                SettingsForm.WrapTooltip("台号范围可写 1-10、1,3,5 或 1-10,20-30；台号不能超出工位总数，同一个台号不能出现在两组里。"));
        }

        /// <summary>添加一组按钮</summary>
        private void btnAddRow_Click(object sender, EventArgs e)
        {
            AddRow();
            ShowResult("", false);
        }

        /// <summary>删除选中组按钮</summary>
        private void btnDelRow_Click(object sender, EventArgs e)
        {
            if (_grid == null) return;
            try
            {
                foreach (DataGridViewRow row in _grid.SelectedRows)
                {
                    if (!_grid.Rows.Contains(row)) continue;
                    _grid.Rows.Remove(row);
                }
                // 至少留一个空行，操作员随时能接着填
                if (_grid.Rows.Count == 0) AddRow();
                ShowResult("", false);
            }
            catch { /* 选中行已被删（并发重绘）忽略 */ }
        }

        /// <summary>关闭按钮</summary>
        private void btnClose_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        /// <summary>
        /// 应用按钮：逐组校验后一次性下发。
        /// </summary>
        /// <remarks>
        /// 【校验顺序（先错先停，不做半截下发）】
        /// ① 台号范围格式/越界 → ② 配方是否在库里 → ③ 跨组台号是否重复。
        /// 三条都过了才下发——半途失败会留下"一半改了、一半没改"的现场配置，比直接不生效更难查。
        /// </remarks>
        private void btnApply_Click(object sender, EventArgs e)
        {
            if (_deviceManager == null)
            {
                ShowResult("设备管理器未就绪，无法下发", true);
                return;
            }
            if (_maxStation <= 0)
            {
                ShowResult("工位总数无效，请检查设备配置", true);
                return;
            }

            // 收集表格里的行（范围文本 + 配方名）
            var rangeTexts = new List<string>();
            var recipeNames = new List<string>();
            for (int row = 0; row < _grid.Rows.Count; row++)
            {
                rangeTexts.Add(Convert.ToString(_grid.Rows[row].Cells[0].Value) ?? "");
                recipeNames.Add(Convert.ToString(_grid.Rows[row].Cells[1].Value) ?? "");
            }

            // 校验与出计划走纯函数（GroupRecipePlanner）：要么给一份完整计划，要么一条都不下发
            if (!GroupRecipePlanner.TryBuild(rangeTexts, recipeNames, _maxStation, _recipes,
                out List<GroupRecipePlan> plans, out string error))
            {
                ShowResult(error, true);
                return;
            }

            int applied = 0;
            foreach (GroupRecipePlan plan in plans)
            {
                applied += _deviceManager.ApplyStationRecipes(plan.StationIds, plan.Recipe);
            }

            ShowResult(
                $"已应用 {plans.Count} 组共 {applied} 个工位\r\n" + BuildGroupDetail(plans)
                + BuildTestingNote(plans), false);
        }

        /// <summary>分组明细文案（每组写"范围→配方名（烧屏时长）"，操作员一眼能核对）。</summary>
        private string BuildGroupDetail(List<GroupRecipePlan> plans)
        {
            var parts = new List<string>();
            foreach (GroupRecipePlan plan in plans)
            {
                string burnIn = FormatBurnIn(plan.Recipe.BurnInTime);
                parts.Add($"{plan.RangeText}→{plan.Recipe.Name}（{burnIn}）");
            }
            return string.Join("、", parts.ToArray());
        }

        /// <summary>烧屏时长文本（小时/分钟，与面板口径一致）。</summary>
        /// <remarks>
        /// 【V2.1.3】配方烧屏时间为 0 时**不是"不限时长"**：执行侧会回退到全局
        /// MaxTestDurationSeconds（设备配置里的"最大测试时长"）。
        /// 说成"不限时长"会让操作员以为这台会一直烧，与实际（跑全局时长）完全对不上。
        /// </remarks>
        private static string FormatBurnIn(TimeSpan burnIn)
        {
            if (burnIn == null || burnIn.TotalSeconds <= 0) return "走全局时长";
            double hours = burnIn.TotalHours;
            if (hours >= 1) return $"{hours:0.##}小时";
            return $"{burnIn.TotalMinutes:0}分钟";
        }

        /// <summary>
        /// 定格提示（与【批量设置配方】同口径：涉及的工位里有在测任务时提示"在测按启动时定格参数跑完"）。
        /// 【V2.1.3】原来带 \r\n\r\n 且提示语超长，结果标签只有 36px（两行）→ 关键提示被裁掉看不见，
        /// 操作员会误以为本次修改已经生效。现在压成一行短句，独立成行。
        /// </summary>
        private string BuildTestingNote(List<GroupRecipePlan> plans)
        {
            try
            {
                int[] testing = _deviceManager.GetTestingDeviceIds();
                if (testing == null || testing.Length == 0) return "";
                foreach (GroupRecipePlan plan in plans)
                {
                    foreach (int id in plan.StationIds)
                    {
                        foreach (int t in testing)
                        {
                            if (id == t)
                            {
                                return "\r\n注意：有在测任务，本次修改仅对新启动生效";
                            }
                        }
                    }
                }
            }
            catch { /* 在测查询失败按无在测处理，不阻断下发 */ }
            return "";
        }

        /// <summary>结果提示（成功黑字、失败红字；平时整行留白）。</summary>
        private void ShowResult(string text, bool isError)
        {
            if (_lblResult == null) return;
            _lblResult.Text = text ?? "";
            _lblResult.ForeColor = isError
                ? Color.FromArgb(200, 40, 40)
                : Color.FromArgb(30, 90, 30);
        }
    }
}
