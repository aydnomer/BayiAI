namespace BayiAI.UI.Formlar
{
    partial class UrunDuzenleForm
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

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            lblKod = new DevExpress.XtraEditors.LabelControl();
            txtKod = new DevExpress.XtraEditors.TextEdit();
            lblAd = new DevExpress.XtraEditors.LabelControl();
            txtAd = new DevExpress.XtraEditors.TextEdit();
            lblKategori = new DevExpress.XtraEditors.LabelControl();
            lkpKategori = new DevExpress.XtraEditors.LookUpEdit();
            lblBirim = new DevExpress.XtraEditors.LabelControl();
            cmbBirim = new DevExpress.XtraEditors.ComboBoxEdit();
            lblFiyat = new DevExpress.XtraEditors.LabelControl();
            spnFiyat = new DevExpress.XtraEditors.SpinEdit();
            lblAlis = new DevExpress.XtraEditors.LabelControl();
            spnAlis = new DevExpress.XtraEditors.SpinEdit();
            lblKdv = new DevExpress.XtraEditors.LabelControl();
            cmbKdv = new DevExpress.XtraEditors.ComboBoxEdit();
            lblKritik = new DevExpress.XtraEditors.LabelControl();
            spnKritik = new DevExpress.XtraEditors.SpinEdit();
            lblStok = new DevExpress.XtraEditors.LabelControl();
            txtStok = new DevExpress.XtraEditors.TextEdit();
            chkAktif = new DevExpress.XtraEditors.CheckEdit();
            btnKaydet = new DevExpress.XtraEditors.SimpleButton();
            btnIptal = new DevExpress.XtraEditors.SimpleButton();
            ((System.ComponentModel.ISupportInitialize)txtKod.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)txtAd.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)lkpKategori.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)cmbBirim.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)spnFiyat.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)spnAlis.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)cmbKdv.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)spnKritik.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)txtStok.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)chkAktif.Properties).BeginInit();
            SuspendLayout();
            // 
            // lblKod
            // 
            lblKod.Location = new System.Drawing.Point(20, 24);
            lblKod.Name = "lblKod";
            lblKod.Size = new System.Drawing.Size(110, 13);
            lblKod.TabIndex = 0;
            lblKod.Text = "Ürün kodu *";
            // 
            // txtKod
            // 
            txtKod.Location = new System.Drawing.Point(150, 20);
            txtKod.Name = "txtKod";
            txtKod.Properties.CharacterCasing = System.Windows.Forms.CharacterCasing.Upper;
            txtKod.Properties.MaxLength = 30;
            txtKod.Properties.NullValuePrompt = "Örnek: SU-05";
            txtKod.Size = new System.Drawing.Size(330, 22);
            txtKod.TabIndex = 1;
            // 
            // lblAd
            // 
            lblAd.Location = new System.Drawing.Point(20, 58);
            lblAd.Name = "lblAd";
            lblAd.Size = new System.Drawing.Size(110, 13);
            lblAd.TabIndex = 2;
            lblAd.Text = "Ürün adı *";
            // 
            // txtAd
            // 
            txtAd.Location = new System.Drawing.Point(150, 54);
            txtAd.Name = "txtAd";
            txtAd.Properties.MaxLength = 200;
            txtAd.Size = new System.Drawing.Size(330, 22);
            txtAd.TabIndex = 3;
            // 
            // lblKategori
            // 
            lblKategori.Location = new System.Drawing.Point(20, 92);
            lblKategori.Name = "lblKategori";
            lblKategori.Size = new System.Drawing.Size(110, 13);
            lblKategori.TabIndex = 4;
            lblKategori.Text = "Kategori *";
            // 
            // lkpKategori
            // 
            lkpKategori.Location = new System.Drawing.Point(150, 88);
            lkpKategori.Name = "lkpKategori";
            lkpKategori.Properties.NullText = "Kategori seçin";
            lkpKategori.Properties.ShowFooter = false;
            lkpKategori.Properties.ShowHeader = false;
            lkpKategori.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
            lkpKategori.Size = new System.Drawing.Size(330, 22);
            lkpKategori.TabIndex = 5;
            // 
            // lblBirim
            // 
            lblBirim.Location = new System.Drawing.Point(20, 126);
            lblBirim.Name = "lblBirim";
            lblBirim.Size = new System.Drawing.Size(110, 13);
            lblBirim.TabIndex = 6;
            lblBirim.Text = "Birim";
            // 
            // cmbBirim
            // 
            cmbBirim.Location = new System.Drawing.Point(150, 122);
            cmbBirim.Name = "cmbBirim";
            cmbBirim.Properties.MaxLength = 20;
            cmbBirim.Size = new System.Drawing.Size(330, 22);
            cmbBirim.TabIndex = 7;
            // 
            // lblFiyat
            // 
            lblFiyat.Location = new System.Drawing.Point(20, 160);
            lblFiyat.Name = "lblFiyat";
            lblFiyat.Size = new System.Drawing.Size(110, 13);
            lblFiyat.TabIndex = 8;
            lblFiyat.Text = "Liste fiyatı (TL) *";
            // 
            // spnFiyat
            // 
            spnFiyat.Location = new System.Drawing.Point(150, 156);
            spnFiyat.Name = "spnFiyat";
            spnFiyat.Properties.MinValue = 0M;
            spnFiyat.Properties.MaxValue = 1000000000M;
            spnFiyat.Properties.Increment = 1M;
            spnFiyat.Properties.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            spnFiyat.Properties.DisplayFormat.FormatString = "N2";
            spnFiyat.Properties.EditFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            spnFiyat.Properties.EditFormat.FormatString = "N2";
            spnFiyat.Size = new System.Drawing.Size(330, 22);
            spnFiyat.TabIndex = 9;
            // 
            // lblAlis
            // 
            lblAlis.Location = new System.Drawing.Point(20, 194);
            lblAlis.Name = "lblAlis";
            lblAlis.Size = new System.Drawing.Size(110, 13);
            lblAlis.TabIndex = 10;
            lblAlis.Text = "Alış fiyatı (TL) *";
            // 
            // spnAlis
            // 
            spnAlis.Location = new System.Drawing.Point(150, 190);
            spnAlis.Name = "spnAlis";
            spnAlis.Properties.MinValue = 0M;
            spnAlis.Properties.MaxValue = 1000000000M;
            spnAlis.Properties.Increment = 1M;
            spnAlis.Properties.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            spnAlis.Properties.DisplayFormat.FormatString = "N2";
            spnAlis.Properties.EditFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            spnAlis.Properties.EditFormat.FormatString = "N2";
            spnAlis.Size = new System.Drawing.Size(330, 22);
            spnAlis.TabIndex = 11;
            // 
            // lblKdv
            // 
            lblKdv.Location = new System.Drawing.Point(20, 228);
            lblKdv.Name = "lblKdv";
            lblKdv.Size = new System.Drawing.Size(110, 13);
            lblKdv.TabIndex = 12;
            lblKdv.Text = "KDV oranı (%)";
            // 
            // cmbKdv
            // 
            cmbKdv.Location = new System.Drawing.Point(150, 224);
            cmbKdv.Name = "cmbKdv";
            cmbKdv.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
            cmbKdv.Size = new System.Drawing.Size(330, 22);
            cmbKdv.TabIndex = 13;
            // 
            // lblKritik
            // 
            lblKritik.Location = new System.Drawing.Point(20, 262);
            lblKritik.Name = "lblKritik";
            lblKritik.Size = new System.Drawing.Size(110, 13);
            lblKritik.TabIndex = 14;
            lblKritik.Text = "Kritik stok";
            // 
            // spnKritik
            // 
            spnKritik.Location = new System.Drawing.Point(150, 258);
            spnKritik.Name = "spnKritik";
            spnKritik.Properties.MinValue = 0M;
            spnKritik.Properties.MaxValue = 10000000M;
            spnKritik.Properties.Increment = 1M;
            spnKritik.Properties.IsFloatValue = false;
            spnKritik.Properties.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            spnKritik.Properties.DisplayFormat.FormatString = "N0";
            spnKritik.Properties.EditFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            spnKritik.Properties.EditFormat.FormatString = "N0";
            spnKritik.Size = new System.Drawing.Size(330, 22);
            spnKritik.TabIndex = 15;
            // 
            // lblStok
            // 
            lblStok.Location = new System.Drawing.Point(20, 296);
            lblStok.Name = "lblStok";
            lblStok.Size = new System.Drawing.Size(110, 13);
            lblStok.TabIndex = 16;
            lblStok.Text = "Mevcut stok";
            // 
            // txtStok
            // 
            txtStok.Location = new System.Drawing.Point(150, 292);
            txtStok.Name = "txtStok";
            txtStok.Properties.ReadOnly = true;
            txtStok.Properties.NullValuePrompt = "Stok, Stok Girişi ve Sayım ile değişir";
            txtStok.Size = new System.Drawing.Size(330, 22);
            txtStok.TabIndex = 17;
            // 
            // chkAktif
            // 
            chkAktif.Location = new System.Drawing.Point(150, 326);
            chkAktif.Name = "chkAktif";
            chkAktif.Properties.Caption = "Aktif (pasif ürün siparişe eklenemez)";
            chkAktif.Size = new System.Drawing.Size(330, 20);
            chkAktif.TabIndex = 18;
            // 
            // btnKaydet
            // 
            btnKaydet.Location = new System.Drawing.Point(150, 362);
            btnKaydet.Name = "btnKaydet";
            btnKaydet.Size = new System.Drawing.Size(160, 34);
            btnKaydet.TabIndex = 19;
            btnKaydet.Text = "Kaydet";
            btnKaydet.Click += btnKaydet_Click;
            // 
            // btnIptal
            // 
            btnIptal.Location = new System.Drawing.Point(320, 362);
            btnIptal.Name = "btnIptal";
            btnIptal.Size = new System.Drawing.Size(160, 34);
            btnIptal.TabIndex = 20;
            btnIptal.Text = "Vazgeç";
            btnIptal.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            // 
            // UrunDuzenleForm
            // 
            AcceptButton = btnKaydet;
            AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            CancelButton = btnIptal;
            ClientSize = new System.Drawing.Size(510, 416);
            Controls.Add(btnIptal);
            Controls.Add(btnKaydet);
            Controls.Add(chkAktif);
            Controls.Add(txtStok);
            Controls.Add(lblStok);
            Controls.Add(spnKritik);
            Controls.Add(lblKritik);
            Controls.Add(cmbKdv);
            Controls.Add(lblKdv);
            Controls.Add(spnAlis);
            Controls.Add(lblAlis);
            Controls.Add(spnFiyat);
            Controls.Add(lblFiyat);
            Controls.Add(cmbBirim);
            Controls.Add(lblBirim);
            Controls.Add(lkpKategori);
            Controls.Add(lblKategori);
            Controls.Add(txtAd);
            Controls.Add(lblAd);
            Controls.Add(txtKod);
            Controls.Add(lblKod);
            FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "UrunDuzenleForm";
            StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            Text = "Ürün";
            ((System.ComponentModel.ISupportInitialize)txtKod.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)txtAd.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)lkpKategori.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)cmbBirim.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)spnFiyat.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)spnAlis.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)cmbKdv.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)spnKritik.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)txtStok.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)chkAktif.Properties).EndInit();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private DevExpress.XtraEditors.LabelControl lblKod;
        private DevExpress.XtraEditors.TextEdit txtKod;
        private DevExpress.XtraEditors.LabelControl lblAd;
        private DevExpress.XtraEditors.TextEdit txtAd;
        private DevExpress.XtraEditors.LabelControl lblKategori;
        private DevExpress.XtraEditors.LookUpEdit lkpKategori;
        private DevExpress.XtraEditors.LabelControl lblBirim;
        private DevExpress.XtraEditors.ComboBoxEdit cmbBirim;
        private DevExpress.XtraEditors.LabelControl lblFiyat;
        private DevExpress.XtraEditors.SpinEdit spnFiyat;
        private DevExpress.XtraEditors.LabelControl lblAlis;
        private DevExpress.XtraEditors.SpinEdit spnAlis;
        private DevExpress.XtraEditors.LabelControl lblKdv;
        private DevExpress.XtraEditors.ComboBoxEdit cmbKdv;
        private DevExpress.XtraEditors.LabelControl lblKritik;
        private DevExpress.XtraEditors.SpinEdit spnKritik;
        private DevExpress.XtraEditors.LabelControl lblStok;
        private DevExpress.XtraEditors.TextEdit txtStok;
        private DevExpress.XtraEditors.CheckEdit chkAktif;
        private DevExpress.XtraEditors.SimpleButton btnKaydet;
        private DevExpress.XtraEditors.SimpleButton btnIptal;
    }
}
