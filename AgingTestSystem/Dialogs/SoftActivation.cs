using System;
using System.Drawing;
using System.Windows.Forms;
using AgingTestSystem.Services;

namespace AgingTestSystem.Dialogs
{
    /// <summary>
    /// 软件激活窗（AgingTestSystem ⇄ Kaleidoscope 授权核，宿主接线层
    /// <see cref="SoftwareActivation"/> 是唯一出口）。
    /// 【流程】打开显示设备ID/设备码/激活状态 → 把设备码（AGING-…）发给厂商换激活码
    /// （永久码/限期码均可）→ 粘贴到激活码框点【激活】→ 授权核完成验签/产品隔离/
    /// 指纹与挑战比对并落盘，成功即热生效；失败把原因显示在状态行。
    /// 【口径】设备码由 指纹+30 天档挑战值 派生：同一档内重开窗/重启不变，跨档自动换新；
    /// 永久↔限期换码直接粘贴新码即可，无需重开窗重新抄码。
    /// 界面布局（ClientSize 409x433；UIForm 自绘蓝标题占 35px，整体下移 35px + 窗体加高）：
    /// ┌──────────────────────────────────────┐
    /// │ UIForm 标题栏（SunnyUI 蓝色） 软件授权 │
    /// ├──────────────────────────────────────┤
    /// │ 激活状态：…（失败时显示原因，自动换行）│ Row0（_lblStatus）
    /// │ ┌设备ID───────────────┐              │ Row1（_grpDeviceId + _txtDeviceId，只读）
    /// │ ┌设备码───────────────┐              │ Row2（_grpDeviceCode + _txtDeviceCode，只读）
    /// │ ┌激活码───────────────┐              │ Row3（_grpActivation + _txtActivationCode，可输）
    /// │           [激活]                   │ Row4（_btnActivate，弹窗确认蓝）
    /// └──────────────────────────────────────┘
    /// 【harness】无参构造、不依赖主窗体；RefreshStatus 公开，自动化可显式触发；
    /// 只读值不断言弹窗（构造/刷新全程吞异常保界面必开）。
    /// </summary>
    public partial class SoftActivation : Sunny.UI.UIForm
    {
        /// <summary>
        /// 本次打开是否激活成功过（付费即恢复用）。
        /// <para>做什么：记住"用户这次有没有成功激活过"。</para>
        /// <para>为什么这么写：主窗要在弹窗关闭后决定"要不要重查状态解灰"，
        /// 不能只看弹窗关没关——用户打开看看就关、粘贴错码关，都不该触发重查；
        /// 只有授权核真正写盘成功才值得重查一次。</para>
        /// <para>怎么改：只在 <see cref="BtnActivate_Click"/> 调
        /// <see cref="SoftwareActivation.TryActivate"/> 返回 null 后置 true，
        /// 不提供外部 setter，不随 <see cref="RefreshStatus"/> 复位（一次成功整轮有效）。</para>
        /// </summary>
        public bool ActivatedSuccessfully { get; private set; }

        public SoftActivation()
        {
            InitializeComponent();
        }

        /// <summary>打开时回填三件套（设备ID/设备码/激活状态）。</summary>
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            RefreshStatus();
        }

        /// <summary>
        /// 回填并显示状态（OnShown 与自动化探针共用；全程吞异常保界面必开）。
        /// </summary>
        public void RefreshStatus()
        {
            try
            {
                _txtDeviceId.Text = SoftwareActivation.GetCpuSerialNumber();
                SoftwareActivation.Refresh();
                _lblStatus.Text = SoftwareActivation.StateText();
                string code;
                string error;
                if (SoftwareActivation.TryBuildDeviceCode(out code, out error))
                {
                    _txtDeviceCode.Text = code;
                }
                else
                {
                    _txtDeviceCode.Text = "";
                    _lblStatus.Text = error ?? "设备码生成失败";
                }
            }
            catch (Exception ex)
            {
                try { _lblStatus.Text = "读取授权状态失败：" + ex.Message; } catch { }
            }
        }

        /// <summary>
        /// 激活（授权核校验并落盘；成功热生效并置成功位，失败把中文原因显示在状态行）。
        /// </summary>
        private void BtnActivate_Click(object sender, EventArgs e)
        {
            try
            {
                string code = _txtActivationCode.Text;
                if (string.IsNullOrWhiteSpace(code))
                {
                    _lblStatus.Text = "请先粘贴激活码";
                    return;
                }
                string error = SoftwareActivation.TryActivate(code.Trim());
                if (error != null)
                {
                    _lblStatus.Text = error;
                    return;
                }
                _lblStatus.Text = SoftwareActivation.StateText();
                ActivatedSuccessfully = true;
            }
            catch (Exception ex)
            {
                try { _lblStatus.Text = "激活失败：" + ex.Message; } catch { }
            }
        }
    }
}
