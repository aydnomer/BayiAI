namespace BayiAI.UI.Formlar
{
    partial class UrunListeKontrol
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
            lblKategori = new DevExpress.XtraEditors.LabelControl();
            lkpKategori = new DevExpress.XtraEditors.LookUpEdit();
            btnYeni = new DevExpress.XtraEditors.SimpleButton();
            btnDuzenle = new DevExpress.XtraEditors.SimpleButton();
            btnStokGiris = new DevExpress.XtraEditors.SimpleButton();
            btnSayim = new DevExpress.XtraEditors.SimpleButton();
            btnYenile = new DevExpress.XtraEditors.SimpleButton();
            btnExcel = new DevExpress.XtraEditors.SimpleButton();
            lblSayi = new DevExpress.XtraEditors.LabelControl();
            gridUrunler = new DevExpress.XtraGrid.GridControl();
            gvUrunler = new DevExpress.XtraGrid.Views.Grid.GridView();
            ((System.ComponentModel.ISupportInitialize)pnlUst).BeginInit();
            pnlUst.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)lkpKategori.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)gridUrunler).BeginInit();
            ((System.ComponentModel.ISupportInitialize)gvUrunler).BeginInit();
            SuspendLayout();
            // 
            // pnlUst
            // 
            pnlUst.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
            pnlUst.Controls.Add(lblSayi);
            pnlUst.Controls.Add(btnExcel);
            pnlUst.Controls.Add(btnYenile);
            pnlUst.Controls.Add(btnSayim);
            pnlUst.Controls.Add(btnStokGiris);
            pnlUst.Controls.Add(btnDuzenle);
            pnlUst.Controls.Add(btnYeni);
            pnlUst.Controls.Add(lkpKategori);
            pnlUst.Controls.Add(lblKategori);
            pnlUst.Controls.Add(lblBaslik);
            pnlUst.Dock = System.Windows.Forms.DockStyle.Top;
            pnlUst.Location = new System.Drawing.Point(0, 0);
            pnlUst.Name = "pnlUst";
            pnlUst.Size = new System.Drawing.Size(1150, 56);
            pnlUst.TabIndex = 0;
            // 
            // lblBaslik
            // 
            lblBaslik.Appearance.Font = new System.Drawing.Font("Segoe UI", 14F, System.Drawing.FontStyle.Bold);
            lblBaslik.Appearance.Options.UseFont = true;
            lblBaslik.Location = new System.Drawing.Point(12, 14);
            lblBaslik.Name = "lblBaslik";
            lblBaslik.Size = new System.Drawing.Size(80, 25);
            lblBaslik.TabIndex = 0;
            lblBaslik.Text = "Ürünler";
            // 
            // lblKategori
            // 
            lblKategori.Location = new System.Drawing.Point(110, 21);
            lblKategori.Name = "lblKategori";
            lblKategori.Size = new System.Drawing.Size(45, 13);
            lblKategori.TabIndex = 1;
            lblKategori.Text = "Kategori:";
            // 
            // lkpKategori
            // 
            lkpKategori.Location = new System.Drawing.Point(165, 17);
            lkpKategori.Name = "lkpKategori";
            lkpKategori.Properties.NullText = "Tüm kategoriler";
            lkpKategori.Properties.ShowFooter = false;
            lkpKategori.Properties.ShowHeader = false;
            lkpKategori.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
            lkpKategori.Size = new System.Drawing.Size(200, 22);
            lkpKategori.TabIndex = 2;
            lkpKategori.EditValueChanged += lkpKategori_EditValueChanged;
            // 
            // btnYeni
            // 
            btnYeni.Location = new System.Drawing.Point(380, 11);
            btnYeni.Name = "btnYeni";
            btnYeni.Size = new System.Drawing.Size(100, 34);
            btnYeni.TabIndex = 3;
            btnYeni.Text = "Yeni Ürün";
            btnYeni.Click += btnYeni_Click;
            // 
            // btnDuzenle
            // 
            btnDuzenle.Location = new System.Drawing.Point(486, 11);
            btnDuzenle.Name = "btnDuzenle";
            btnDuzenle.Size = new System.Drawing.Size(90, 34);
            btnDuzenle.TabIndex = 4;
            btnDuzenle.Text = "Düzenle";
            btnDuzenle.Click += btnDuzenle_Click;
            // 
            // btnStokGiris
            // 
            btnStokGiris.Location = new System.Drawing.Point(582, 11);
            btnStokGiris.Name = "btnStokGiris";
            btnStokGiris.Size = new System.Drawing.Size(100, 34);
            btnStokGiris.TabIndex = 5;
            btnStokGiris.Text = "Stok Girişi";
            btnStokGiris.Click += btnStokGiris_Click;
            // 
            // btnSayim
            // 
            btnSayim.Location = new System.Drawing.Point(688, 11);
            btnSayim.Name = "btnSayim";
            btnSayim.Size = new System.Drawing.Size(80, 34);
            btnSayim.TabIndex = 6;
            btnSayim.Text = "Sayım";
            btnSayim.Click += btnSayim_Click;
            // 
            // btnYenile
            // 
            btnYenile.Location = new System.Drawing.Point(774, 11);
            btnYenile.Name = "btnYenile";
            btnYenile.Size = new System.Drawing.Size(80, 34);
            btnYenile.TabIndex = 7;
            btnYenile.Text = "Yenile";
            btnYenile.Click += btnYenile_Click;
            // 
            // btnExcel
            // 
            btnExcel.Location = new System.Drawing.Point(860, 11);
            btnExcel.Name = "btnExcel";
            btnExcel.Size = new System.Drawing.Size(120, 34);
            btnExcel.TabIndex = 8;
            btnExcel.Text = "Excel'e Aktar";
            btnExcel.Click += btnExcel_Click;
            // 
            // lblSayi
            // 
            lblSayi.Appearance.ForeColor = System.Drawing.Color.Gray;
            lblSayi.Appearance.Options.UseForeColor = true;
            lblSayi.Location = new System.Drawing.Point(996, 21);
            lblSayi.Name = "lblSayi";
            lblSayi.Size = new System.Drawing.Size(30, 13);
            lblSayi.TabIndex = 9;
            lblSayi.Text = "0 ürün";
            // 
            // gridUrunler
            // 
            gridUrunler.Dock = System.Windows.Forms.DockStyle.Fill;
            gridUrunler.Location = new System.Drawing.Point(0, 56);
            gridUrunler.MainView = gvUrunler;
            gridUrunler.Name = "gridUrunler";
            gridUrunler.Size = new System.Drawing.Size(1150, 544);
            gridUrunler.TabIndex = 1;
            gridUrunler.ViewCollection.AddRange(new DevExpress.XtraGrid.Views.Base.BaseView[] { gvUrunler });
            // 
            // gvUrunler
            // 
            gvUrunler.GridControl = gridUrunler;
            gvUrunler.Name = "gvUrunler";
            gvUrunler.OptionsBehavior.Editable = false;
            gvUrunler.OptionsFind.AlwaysVisible = true;
            gvUrunler.OptionsFind.FindNullPrompt = "Ürün adı veya kodu ile ara...";
            gvUrunler.OptionsSelection.EnableAppearanceFocusedCell = false;
            gvUrunler.OptionsView.ShowGroupPanel = false;
            gvUrunler.RowStyle += gvUrunler_RowStyle;
            gvUrunler.DoubleClick += gvUrunler_DoubleClick;
            // 
            // UrunListeKontrol
            // 
            AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            Controls.Add(gridUrunler);
            Controls.Add(pnlUst);
            Name = "UrunListeKontrol";
            Size = new System.Drawing.Size(1150, 600);
            Load += UrunListeKontrol_Load;
            ((System.ComponentModel.ISupportInitialize)pnlUst).EndInit();
            pnlUst.ResumeLayout(false);
            pnlUst.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)lkpKategori.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)gridUrunler).EndInit();
            ((System.ComponentModel.ISupportInitialize)gvUrunler).EndInit();
            ResumeLayout(false);
        }

        #endregion

        private DevExpress.XtraEditors.PanelControl pnlUst;
        private DevExpress.XtraEditors.LabelControl lblBaslik;
        private DevExpress.XtraEditors.LabelControl lblKategori;
        private DevExpress.XtraEditors.LookUpEdit lkpKategori;
        private DevExpress.XtraEditors.SimpleButton btnYeni;
        private DevExpress.XtraEditors.SimpleButton btnDuzenle;
        private DevExpress.XtraEditors.SimpleButton btnStokGiris;
        private DevExpress.XtraEditors.SimpleButton btnSayim;
        private DevExpress.XtraEditors.SimpleButton btnYenile;
        private DevExpress.XtraEditors.SimpleButton btnExcel;
        private DevExpress.XtraEditors.LabelControl lblSayi;
        private DevExpress.XtraGrid.GridControl gridUrunler;
        private DevExpress.XtraGrid.Views.Grid.GridView gvUrunler;
    }
}
