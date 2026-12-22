using System;
using System.Drawing;
using System.Windows.Forms;
using Sunny.UI;

namespace AgingTestSystem.Dialogs
{
    /// <summary>
    /// 取消勾选与"正在烧屏"冲突决策窗的界面构造部分（纯代码窗，无 VS 设计器）。
    /// 【缩放口径】AutoScaleMode=None + ZoomScaleRect（Sunny 自己做缩放），
    /// 不设 AutoScaleDimensions —— 微软雅黑 9F 与 (6,12) 基准对不上，
    /// 设了会被固化成 7×17，客户区缩小导致内容溢出（照抄 FanCalibrationForm 口径）。
    /// 【标题区】UIForm 自绘蓝标题占 35px，绝对定位内容从 y=47 起排（Y&lt;35 会被静默搬到 35 压标题）。
    /// 【布局】标题行 47 / 台号行 72 / 两个选项说明 108 与 132 / 按钮行 164，客户区 520×212。
    /// </summary>
    partial class SelectionCancelConflictForm
    {
        /// <summary>必需的设计器变量（本窗无组件，留空容器与他窗同口径，设计器不报错）。</summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>释放所有正在使用的资源。</summary>
        /// <param name="disposing">是否释放托管资源</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this._lblTitle = new Sunny.UI.UILabel();
            this._lblIds = new Sunny.UI.UILabel();
            this._lblOptSkip = new Sunny.UI.UILabel();
            this._lblOptStop = new Sunny.UI.UILabel();
            this._btnSkip = new Sunny.UI.UIButton();
            this._btnStopAll = new Sunny.UI.UIButton();
            this.SuspendLayout();
            //
            // _lblTitle
            //
            this._lblTitle.Font = new System.Drawing.Font("微软雅黑", 11F, System.Drawing.FontStyle.Bold);
            this._lblTitle.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(48)))), ((int)(((byte)(48)))), ((int)(((byte)(48)))));
            this._lblTitle.Location = new System.Drawing.Point(16, 47);
            this._lblTitle.Name = "_lblTitle";
            this._lblTitle.Size = new System.Drawing.Size(488, 22);
            this._lblTitle.TabIndex = 0;
            this._lblTitle.Text = "取消选中的工位中有 0 台正在烧屏测试";
            this._lblTitle.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            //
            // _lblIds
            //
            this._lblIds.BackColor = System.Drawing.Color.Transparent;
            this._lblIds.Font = new System.Drawing.Font("微软雅黑", 12F, System.Drawing.FontStyle.Bold);
            this._lblIds.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(204)))), ((int)(((byte)(102)))), ((int)(((byte)(0)))));
            this._lblIds.Location = new System.Drawing.Point(16, 72);
            this._lblIds.Name = "_lblIds";
            this._lblIds.Size = new System.Drawing.Size(488, 24);
            this._lblIds.TabIndex = 1;
            this._lblIds.Text = "1号";
            this._lblIds.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            //
            // _lblOptSkip
            //
            this._lblOptSkip.BackColor = System.Drawing.Color.Transparent;
            this._lblOptSkip.Font = new System.Drawing.Font("微软雅黑", 9F);
            this._lblOptSkip.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(80)))), ((int)(((byte)(80)))), ((int)(((byte)(80)))));
            this._lblOptSkip.Location = new System.Drawing.Point(16, 108);
            this._lblOptSkip.Name = "_lblOptSkip";
            this._lblOptSkip.Size = new System.Drawing.Size(488, 20);
            this._lblOptSkip.TabIndex = 2;
            this._lblOptSkip.Text = "【跳过烧屏台】这两台保持烧屏与勾选，其余工位照常断电关气";
            this._lblOptSkip.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            //
            // _lblOptStop
            //
            this._lblOptStop.BackColor = System.Drawing.Color.Transparent;
            this._lblOptStop.Font = new System.Drawing.Font("微软雅黑", 9F);
            this._lblOptStop.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(80)))), ((int)(((byte)(80)))), ((int)(((byte)(80)))));
            this._lblOptStop.Location = new System.Drawing.Point(16, 132);
            this._lblOptStop.Name = "_lblOptStop";
            this._lblOptStop.Size = new System.Drawing.Size(488, 20);
            this._lblOptStop.TabIndex = 3;
            this._lblOptStop.Text = "【全部断电关气】这两台停止烧屏并断电，本次不判完成";
            this._lblOptStop.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            //
            // _btnSkip
            //
            this._btnSkip.Cursor = System.Windows.Forms.Cursors.Hand;
            this._btnSkip.FillColor = System.Drawing.Color.DodgerBlue;
            this._btnSkip.Font = new System.Drawing.Font("微软雅黑", 9F, System.Drawing.FontStyle.Bold);
            this._btnSkip.ForeColor = System.Drawing.Color.White;
            this._btnSkip.Location = new System.Drawing.Point(16, 164);
            this._btnSkip.MinimumSize = new System.Drawing.Size(1, 1);
            this._btnSkip.Name = "_btnSkip";
            this._btnSkip.RectColor = System.Drawing.Color.DodgerBlue;
            this._btnSkip.Size = new System.Drawing.Size(160, 36);
            this._btnSkip.Style = Sunny.UI.UIStyle.Custom;
            this._btnSkip.TabIndex = 4;
            this._btnSkip.Text = "跳过烧屏台";
            this._btnSkip.TipsFont = new System.Drawing.Font("宋体", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this._btnSkip.Click += new System.EventHandler(this.btnSkip_Click);
            //
            // _btnStopAll
            //
            this._btnStopAll.Cursor = System.Windows.Forms.Cursors.Hand;
            this._btnStopAll.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(120)))), ((int)(((byte)(0)))));
            this._btnStopAll.Font = new System.Drawing.Font("微软雅黑", 9F, System.Drawing.FontStyle.Bold);
            this._btnStopAll.ForeColor = System.Drawing.Color.White;
            this._btnStopAll.Location = new System.Drawing.Point(188, 164);
            this._btnStopAll.MinimumSize = new System.Drawing.Size(1, 1);
            this._btnStopAll.Name = "_btnStopAll";
            this._btnStopAll.RectColor = System.Drawing.Color.FromArgb(((int)(((byte)(220)))), ((int)(((byte)(120)))), ((int)(((byte)(0)))));
            this._btnStopAll.Size = new System.Drawing.Size(160, 36);
            this._btnStopAll.Style = Sunny.UI.UIStyle.Custom;
            this._btnStopAll.TabIndex = 5;
            this._btnStopAll.Text = "全部断电关气";
            this._btnStopAll.TipsFont = new System.Drawing.Font("宋体", 9F, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point, ((byte)(134)));
            this._btnStopAll.Click += new System.EventHandler(this.btnStopAll_Click);
            //
            // SelectionCancelConflictForm
            //
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
            this.ClientSize = new System.Drawing.Size(520, 212);
            this.Controls.Add(this._lblTitle);
            this.Controls.Add(this._lblIds);
            this.Controls.Add(this._lblOptSkip);
            this.Controls.Add(this._lblOptStop);
            this.Controls.Add(this._btnSkip);
            this.Controls.Add(this._btnStopAll);
            this.EscClose = true;
            this.Font = new System.Drawing.Font("微软雅黑", 9F);
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.MinimumSize = new System.Drawing.Size(520, 212);
            this.Name = "SelectionCancelConflictForm";
            this.ShowIcon = false;
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Style = Sunny.UI.UIStyle.Custom;
            this.Text = "取消勾选与烧屏冲突";
            this.TitleFont = new System.Drawing.Font("微软雅黑", 12F, System.Drawing.FontStyle.Bold);
            this.ZoomScaleRect = new System.Drawing.Rectangle(15, 15, 520, 212);
            this.ResumeLayout(false);

        }
    }
}
