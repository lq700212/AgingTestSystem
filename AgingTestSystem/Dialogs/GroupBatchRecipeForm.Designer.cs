using System;
using System.Drawing;
using System.Windows.Forms;
using Sunny.UI;

namespace AgingTestSystem.Dialogs
{
    /// <summary>
    /// 分组批量设置配方窗的界面构造部分（纯代码窗，无 VS 设计器）。
    /// 【缩放口径】AutoScaleMode=None + ZoomScaleRect（Sunny 自己做缩放），
    /// 不设 AutoScaleDimensions —— 微软雅黑 9F 与 (6,12) 基准对不上，
    /// 设了会被固化成 7×17，客户区缩小导致内容溢出（照抄 SelectionCancelConflictForm 口径）。
    /// 【标题区】UIForm 自绘蓝标题占 35px，绝对定位内容从 y=47 起排（Y&lt;35 会被静默搬到 35 压标题）。
    /// 【布局】说明行 47 / 分组表 75（高 240）/ 结果行 322 / 按钮行 364，客户区 660×430。
    /// </summary>
    partial class GroupBatchRecipeForm
    {
        private System.ComponentModel.IContainer components = null;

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
            this._lblHint = new Sunny.UI.UILabel();
            this._grid = new Sunny.UI.UIDataGridView();
            this._lblResult = new Sunny.UI.UILabel();
            this._btnAddRow = new Sunny.UI.UIButton();
            this._btnDelRow = new Sunny.UI.UIButton();
            this._btnApply = new Sunny.UI.UIButton();
            this._btnClose = new Sunny.UI.UIButton();
            ((System.ComponentModel.ISupportInitialize)(this._grid)).BeginInit();
            this.SuspendLayout();
            this._lblHint.BackColor = System.Drawing.Color.Transparent;
            this._lblHint.Font = new System.Drawing.Font("微软雅黑", 9F);
            this._lblHint.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(80)))), ((int)(((byte)(80)))), ((int)(((byte)(80)))));
            this._lblHint.Location = new System.Drawing.Point(16, 47);
            this._lblHint.Name = "_lblHint";
            this._lblHint.Size = new System.Drawing.Size(628, 22);
            this._lblHint.TabIndex = 0;
            this._lblHint.Text = "每行一组：台号范围 + 配方；各组按各自的烧屏时长分别到时，只关自己那组";
            this._lblHint.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            this._grid.AllowUserToAddRows = false;
            this._grid.AllowUserToDeleteRows = false;
            this._grid.AllowUserToResizeRows = false;
            this._grid.BackgroundColor = System.Drawing.Color.White;
            this._grid.ColumnHeadersHeightSizeMode = System.Windows.Forms.DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            this._grid.Columns.AddRange(new System.Windows.Forms.DataGridViewColumn[] {
            new System.Windows.Forms.DataGridViewTextBoxColumn(),
            new System.Windows.Forms.DataGridViewComboBoxColumn()});
            this._grid.Columns[0].HeaderText = "台号范围";
            this._grid.Columns[0].Name = "colRange";
            this._grid.Columns[0].Width = 180;
            this._grid.Columns[1].HeaderText = "配方";
            this._grid.Columns[1].Name = "colRecipe";
            this._grid.Columns[1].Width = 240;
            ((System.Windows.Forms.DataGridViewComboBoxColumn)this._grid.Columns[1]).DisplayStyle = System.Windows.Forms.DataGridViewComboBoxDisplayStyle.ComboBox;
            ((System.Windows.Forms.DataGridViewComboBoxColumn)this._grid.Columns[1]).FlatStyle = System.Windows.Forms.FlatStyle.Flat;
            this._grid.EditMode = System.Windows.Forms.DataGridViewEditMode.EditOnEnter;
            this._grid.Location = new System.Drawing.Point(16, 75);
            this._grid.MultiSelect = false;
            this._grid.Name = "_grid";
            this._grid.RowHeadersVisible = false;
            this._grid.SelectionMode = System.Windows.Forms.DataGridViewSelectionMode.FullRowSelect;
            this._grid.Size = new System.Drawing.Size(628, 240);
            this._grid.TabIndex = 1;
            this._lblResult.BackColor = System.Drawing.Color.Transparent;
            this._lblResult.Font = new System.Drawing.Font("微软雅黑", 9F);
            this._lblResult.ForeColor = System.Drawing.Color.FromArgb(((int)(((byte)(30)))), ((int)(((byte)(90)))), ((int)(((byte)(30)))));
            this._lblResult.Location = new System.Drawing.Point(16, 322);
            this._lblResult.Name = "_lblResult";
            this._lblResult.Size = new System.Drawing.Size(628, 36);
            this._lblResult.TabIndex = 2;
            this._lblResult.Text = "";
            this._lblResult.TextAlign = System.Drawing.ContentAlignment.MiddleLeft;
            this._btnAddRow.Cursor = System.Windows.Forms.Cursors.Hand;
            this._btnAddRow.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(110)))), ((int)(((byte)(110)))), ((int)(((byte)(110)))));
            this._btnAddRow.Font = new System.Drawing.Font("微软雅黑", 9F, System.Drawing.FontStyle.Bold);
            this._btnAddRow.ForeColor = System.Drawing.Color.White;
            this._btnAddRow.Location = new System.Drawing.Point(16, 364);
            this._btnAddRow.MinimumSize = new System.Drawing.Size(1, 1);
            this._btnAddRow.Name = "_btnAddRow";
            this._btnAddRow.RectColor = System.Drawing.Color.FromArgb(((int)(((byte)(110)))), ((int)(((byte)(110)))), ((int)(((byte)(110)))));
            this._btnAddRow.Size = new System.Drawing.Size(120, 36);
            this._btnAddRow.Style = Sunny.UI.UIStyle.Custom;
            this._btnAddRow.TabIndex = 3;
            this._btnAddRow.Text = "添加一组";
            this._btnAddRow.Click += new System.EventHandler(this.btnAddRow_Click);
            this._btnDelRow.Cursor = System.Windows.Forms.Cursors.Hand;
            this._btnDelRow.FillColor = System.Drawing.Color.FromArgb(((int)(((byte)(110)))), ((int)(((byte)(110)))), ((int)(((byte)(110)))));
            this._btnDelRow.Font = new System.Drawing.Font("微软雅黑", 9F, System.Drawing.FontStyle.Bold);
            this._btnDelRow.ForeColor = System.Drawing.Color.White;
            this._btnDelRow.Location = new System.Drawing.Point(144, 364);
            this._btnDelRow.MinimumSize = new System.Drawing.Size(1, 1);
            this._btnDelRow.Name = "_btnDelRow";
            this._btnDelRow.RectColor = System.Drawing.Color.FromArgb(((int)(((byte)(110)))), ((int)(((byte)(110)))), ((int)(((byte)(110)))));
            this._btnDelRow.Size = new System.Drawing.Size(120, 36);
            this._btnDelRow.Style = Sunny.UI.UIStyle.Custom;
            this._btnDelRow.TabIndex = 4;
            this._btnDelRow.Text = "删除选中组";
            this._btnDelRow.Click += new System.EventHandler(this.btnDelRow_Click);
            this._btnApply.Cursor = System.Windows.Forms.Cursors.Hand;
            this._btnApply.FillColor = System.Drawing.Color.DodgerBlue;
            this._btnApply.Font = new System.Drawing.Font("微软雅黑", 9F, System.Drawing.FontStyle.Bold);
            this._btnApply.ForeColor = System.Drawing.Color.White;
            this._btnApply.Location = new System.Drawing.Point(388, 364);
            this._btnApply.MinimumSize = new System.Drawing.Size(1, 1);
            this._btnApply.Name = "_btnApply";
            this._btnApply.RectColor = System.Drawing.Color.DodgerBlue;
            this._btnApply.Size = new System.Drawing.Size(120, 36);
            this._btnApply.Style = Sunny.UI.UIStyle.Custom;
            this._btnApply.TabIndex = 5;
            this._btnApply.Text = "应用";
            this._btnApply.Click += new System.EventHandler(this.btnApply_Click);
            this._btnClose.Cursor = System.Windows.Forms.Cursors.Hand;
            this._btnClose.FillColor = System.Drawing.Color.DimGray;
            this._btnClose.Font = new System.Drawing.Font("微软雅黑", 9F, System.Drawing.FontStyle.Bold);
            this._btnClose.ForeColor = System.Drawing.Color.White;
            this._btnClose.Location = new System.Drawing.Point(516, 364);
            this._btnClose.MinimumSize = new System.Drawing.Size(1, 1);
            this._btnClose.Name = "_btnClose";
            this._btnClose.RectColor = System.Drawing.Color.DimGray;
            this._btnClose.Size = new System.Drawing.Size(120, 36);
            this._btnClose.Style = Sunny.UI.UIStyle.Custom;
            this._btnClose.TabIndex = 6;
            this._btnClose.Text = "关闭";
            this._btnClose.Click += new System.EventHandler(this.btnClose_Click);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.None;
            this.ClientSize = new System.Drawing.Size(660, 430);
            this.Controls.Add(this._lblHint);
            this.Controls.Add(this._grid);
            this.Controls.Add(this._lblResult);
            this.Controls.Add(this._btnAddRow);
            this.Controls.Add(this._btnDelRow);
            this.Controls.Add(this._btnApply);
            this.Controls.Add(this._btnClose);
            this.EscClose = true;
            this.Font = new System.Drawing.Font("微软雅黑", 9F);
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.MinimumSize = new System.Drawing.Size(660, 430);
            this.Name = "GroupBatchRecipeForm";
            this.ShowIcon = false;
            this.StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            this.Style = Sunny.UI.UIStyle.Custom;
            this.Text = "分组批量设置配方";
            this.TitleFont = new System.Drawing.Font("微软雅黑", 12F, System.Drawing.FontStyle.Bold);
            this.ZoomScaleRect = new System.Drawing.Rectangle(15, 15, 660, 430);
            ((System.ComponentModel.ISupportInitialize)(this._grid)).EndInit();
            this.ResumeLayout(false);
        }
    }
}
