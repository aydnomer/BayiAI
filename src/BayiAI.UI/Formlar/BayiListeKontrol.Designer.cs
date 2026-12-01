namespace BayiAI.UI.Formlar
{
    partial class BayiListeKontrol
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

        #region Component Designer generated code

        private void InitializeComponent()
        {
            pnlUst = new DevExpress.XtraEditors.PanelControl();
            lblBaslik = new DevExpress.XtraEditors.LabelControl();
            lblBolge = new DevExpress.XtraEditors.LabelControl();
            lkpBolge = new DevExpress.XtraEditors.LookUpEdit();
            btnYeni = new DevExpress.XtraEditors.SimpleButton();
            btnDuzenle = new DevExpress.XtraEditors.SimpleButton();
            btnSil = new DevExpress.XtraEditors.SimpleButton();
            btnYenile = new DevExpress.XtraEditors.SimpleButton();
            btnExcel = new DevExpress.XtraEditors.SimpleButton();
            lblSayi = new DevExpress.XtraEditors.LabelControl();
            gridBayiler = new DevExpress.XtraGrid.GridControl();
            gvBayiler = new DevExpress.XtraGrid.Views.Grid.GridView();
            ((System.ComponentModel.ISupportInitialize)pnlUst).BeginInit();
            pnlUst.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)lkpBolge.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)gridBayiler).BeginInit();
            ((System.ComponentModel.ISupportInitialize)gvBayiler).BeginInit();
            SuspendLayout();
            // 
            // pnlUst
            // 
            pnlUst.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
            pnlUst.Controls.Add(lblSayi);
            pnlUst.Controls.Add(btnExcel);
            pnlUst.Controls.Add(btnYenile);
            pnlUst.Controls.Add(btnSil);
            pnlUst.Controls.Add(btnDuzenle);
            pnlUst.Controls.Add(btnYeni);
            pnlUst.Controls.Add(lkpBolge);
            pnlUst.Controls.Add(lblBolge);
            pnlUst.Controls.Add(lblBaslik);
            pnlUst.Dock = System.Windows.Forms.DockStyle.Top;
            pnlUst.Location = new System.Drawing.Point(0, 0);
            pnlUst.Name = "pnlUst";
            pnlUst.Size = new System.Drawing.Size(1000, 56);
            pnlUst.TabIndex = 0;
            // 
            // lblBaslik
            // 
            lblBaslik.Appearance.Font = new System.Drawing.Font("Segoe UI", 14F, System.Drawing.FontStyle.Bold);
            lblBaslik.Appearance.Options.UseFont = true;
            lblBaslik.Location = new System.Drawing.Point(12, 14);
            lblBaslik.Name = "lblBaslik";
            lblBaslik.Size = new System.Drawing.Size(70, 25);
            lblBaslik.TabIndex = 0;
            lblBaslik.Text = "Bayiler";
            // 
            // lblBolge
            // 
            lblBolge.Location = new System.Drawing.Point(120, 21);
            lblBolge.Name = "lblBolge";
            lblBolge.Size = new System.Drawing.Size(30, 13);
            lblBolge.TabIndex = 1;
            lblBolge.Text = "Bölge:";
            // 
            // lkpBolge
            // 
            lkpBolge.Location = new System.Drawing.Point(160, 17);
            lkpBolge.Name = "lkpBolge";
            lkpBolge.Properties.NullText = "Tüm bölgeler";
            lkpBolge.Properties.ShowFooter = false;
            lkpBolge.Properties.ShowHeader = false;
            lkpBolge.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
            lkpBolge.Size = new System.Drawing.Size(180, 22);
            lkpBolge.TabIndex = 2;
            lkpBolge.EditValueChanged += lkpBolge_EditValueChanged;
            // 
            // btnYeni
            // 
            btnYeni.Location = new System.Drawing.Point(360, 11);
            btnYeni.Name = "btnYeni";
            btnYeni.Size = new System.Drawing.Size(100, 34);
            btnYeni.TabIndex = 3;
            btnYeni.Text = "Yeni Bayi";
            btnYeni.Click += btnYeni_Click;
            // 
            // btnDuzenle
            // 
            btnDuzenle.Location = new System.Drawing.Point(466, 11);
            btnDuzenle.Name = "btnDuzenle";
            btnDuzenle.Size = new System.Drawing.Size(90, 34);
            btnDuzenle.TabIndex = 4;
            btnDuzenle.Text = "Düzenle";
            btnDuzenle.Click += btnDuzenle_Click;
            // 
            // btnSil
            // 
            btnSil.Location = new System.Drawing.Point(562, 11);
            btnSil.Name = "btnSil";
            btnSil.Size = new System.Drawing.Size(80, 34);
            btnSil.TabIndex = 5;
            btnSil.Text = "Sil";
            btnSil.Click += btnSil_Click;
            // 
            // btnYenile
            // 
            btnYenile.Location = new System.Drawing.Point(648, 11);
            btnYenile.Name = "btnYenile";
            btnYenile.Size = new System.Drawing.Size(80, 34);
            btnYenile.TabIndex = 6;
            btnYenile.Text = "Yenile";
            btnYenile.Click += btnYenile_Click;
            // 
            // btnExcel
            // 
            btnExcel.Location = new System.Drawing.Point(734, 11);
            btnExcel.Name = "btnExcel";
            btnExcel.Size = new System.Drawing.Size(120, 34);
            btnExcel.TabIndex = 7;
            btnExcel.Text = "Excel'e Aktar";
            btnExcel.Click += btnExcel_Click;
            // 
            // lblSayi
            // 
            lblSayi.Appearance.ForeColor = System.Drawing.Color.Gray;
            lblSayi.Appearance.Options.UseForeColor = true;
            lblSayi.Location = new System.Drawing.Point(870, 21);
            lblSayi.Name = "lblSayi";
            lblSayi.Size = new System.Drawing.Size(30, 13);
            lblSayi.TabIndex = 8;
            lblSayi.Text = "0 bayi";
            // 
            // gridBayiler
            // 
            gridBayiler.Dock = System.Windows.Forms.DockStyle.Fill;
            gridBayiler.Location = new System.Drawing.Point(0, 56);
            gridBayiler.MainView = gvBayiler;
            gridBayiler.Name = "gridBayiler";
            gridBayiler.Size = new System.Drawing.Size(1000, 544);
            gridBayiler.TabIndex = 1;
            gridBayiler.ViewCollection.AddRange(new DevExpress.XtraGrid.Views.Base.BaseView[] { gvBayiler });
            // 
            // gvBayiler
            // 
            gvBayiler.GridControl = gridBayiler;
            gvBayiler.Name = "gvBayiler";
            gvBayiler.OptionsBehavior.Editable = false;
            gvBayiler.OptionsFind.AlwaysVisible = true;
            gvBayiler.OptionsFind.FindNullPrompt = "Unvan, kod, vergi no veya telefon ile ara...";
            gvBayiler.OptionsSelection.EnableAppearanceFocusedCell = false;
            gvBayiler.OptionsView.ShowGroupPanel = false;
            gvBayiler.RowStyle += gvBayiler_RowStyle;
            gvBayiler.DoubleClick += gvBayiler_DoubleClick;
            // 
            // BayiListeKontrol
            // 
            AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            Controls.Add(gridBayiler);
            Controls.Add(pnlUst);
            Name = "BayiListeKontrol";
            Size = new System.Drawing.Size(1000, 600);
            Load += BayiListeKontrol_Load;
            ((System.ComponentModel.ISupportInitialize)pnlUst).EndInit();
            pnlUst.ResumeLayout(false);
            pnlUst.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)lkpBolge.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)gridBayiler).EndInit();
            ((System.ComponentModel.ISupportInitialize)gvBayiler).EndInit();
            ResumeLayout(false);
        }

        #endregion

        private DevExpress.XtraEditors.PanelControl pnlUst;
        private DevExpress.XtraEditors.LabelControl lblBaslik;
        private DevExpress.XtraEditors.LabelControl lblBolge;
        private DevExpress.XtraEditors.LookUpEdit lkpBolge;
        private DevExpress.XtraEditors.SimpleButton btnYeni;
        private DevExpress.XtraEditors.SimpleButton btnDuzenle;
        private DevExpress.XtraEditors.SimpleButton btnSil;
        private DevExpress.XtraEditors.SimpleButton btnYenile;
        private DevExpress.XtraEditors.SimpleButton btnExcel;
        private DevExpress.XtraEditors.LabelControl lblSayi;
        private DevExpress.XtraGrid.GridControl gridBayiler;
        private DevExpress.XtraGrid.Views.Grid.GridView gvBayiler;
    }
}
