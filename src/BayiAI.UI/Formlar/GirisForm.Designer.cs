namespace BayiAI.UI.Formlar
{
    partial class GirisForm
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
            lblBaslik = new DevExpress.XtraEditors.LabelControl();
            lblAltBaslik = new DevExpress.XtraEditors.LabelControl();
            lblKullaniciAdi = new DevExpress.XtraEditors.LabelControl();
            txtKullaniciAdi = new DevExpress.XtraEditors.TextEdit();
            lblSifre = new DevExpress.XtraEditors.LabelControl();
            txtSifre = new DevExpress.XtraEditors.TextEdit();
            lblHata = new DevExpress.XtraEditors.LabelControl();
            btnGiris = new DevExpress.XtraEditors.SimpleButton();
            btnKapat = new DevExpress.XtraEditors.SimpleButton();
            ((System.ComponentModel.ISupportInitialize)txtKullaniciAdi.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)txtSifre.Properties).BeginInit();
            SuspendLayout();
            // 
            // lblBaslik
            // 
            lblBaslik.Appearance.Font = new System.Drawing.Font("Segoe UI", 22F, System.Drawing.FontStyle.Bold);
            lblBaslik.Appearance.Options.UseFont = true;
            lblBaslik.Location = new System.Drawing.Point(40, 24);
            lblBaslik.Name = "lblBaslik";
            lblBaslik.Size = new System.Drawing.Size(90, 40);
            lblBaslik.TabIndex = 0;
            lblBaslik.Text = "BayiAI";
            // 
            // lblAltBaslik
            // 
            lblAltBaslik.Appearance.Font = new System.Drawing.Font("Segoe UI", 10F);
            lblAltBaslik.Appearance.ForeColor = System.Drawing.Color.Gray;
            lblAltBaslik.Appearance.Options.UseFont = true;
            lblAltBaslik.Appearance.Options.UseForeColor = true;
            lblAltBaslik.Location = new System.Drawing.Point(40, 68);
            lblAltBaslik.Name = "lblAltBaslik";
            lblAltBaslik.Size = new System.Drawing.Size(270, 17);
            lblAltBaslik.TabIndex = 1;
            lblAltBaslik.Text = "Bayi Yönetimi ve Ön Muhasebe Sistemi";
            // 
            // lblKullaniciAdi
            // 
            lblKullaniciAdi.Location = new System.Drawing.Point(40, 110);
            lblKullaniciAdi.Name = "lblKullaniciAdi";
            lblKullaniciAdi.Size = new System.Drawing.Size(60, 13);
            lblKullaniciAdi.TabIndex = 2;
            lblKullaniciAdi.Text = "Kullanıcı adı";
            // 
            // txtKullaniciAdi
            // 
            txtKullaniciAdi.Location = new System.Drawing.Point(40, 130);
            txtKullaniciAdi.Name = "txtKullaniciAdi";
            txtKullaniciAdi.Properties.MaxLength = 50;
            txtKullaniciAdi.Size = new System.Drawing.Size(320, 22);
            txtKullaniciAdi.TabIndex = 3;
            // 
            // lblSifre
            // 
            lblSifre.Location = new System.Drawing.Point(40, 166);
            lblSifre.Name = "lblSifre";
            lblSifre.Size = new System.Drawing.Size(24, 13);
            lblSifre.TabIndex = 4;
            lblSifre.Text = "Şifre";
            // 
            // txtSifre
            // 
            txtSifre.Location = new System.Drawing.Point(40, 186);
            txtSifre.Name = "txtSifre";
            txtSifre.Properties.UseSystemPasswordChar = true;
            txtSifre.Size = new System.Drawing.Size(320, 22);
            txtSifre.TabIndex = 5;
            // 
            // lblHata
            // 
            lblHata.Appearance.ForeColor = System.Drawing.Color.Firebrick;
            lblHata.Appearance.Options.UseForeColor = true;
            lblHata.Appearance.Options.UseTextOptions = true;
            lblHata.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
            lblHata.AutoSizeMode = DevExpress.XtraEditors.LabelAutoSizeMode.None;
            lblHata.Location = new System.Drawing.Point(40, 218);
            lblHata.Name = "lblHata";
            lblHata.Size = new System.Drawing.Size(320, 32);
            lblHata.TabIndex = 6;
            // 
            // btnGiris
            // 
            btnGiris.Location = new System.Drawing.Point(40, 258);
            btnGiris.Name = "btnGiris";
            btnGiris.Size = new System.Drawing.Size(155, 34);
            btnGiris.TabIndex = 7;
            btnGiris.Text = "Giriş Yap";
            btnGiris.Click += btnGiris_Click;
            // 
            // btnKapat
            // 
            btnKapat.Location = new System.Drawing.Point(205, 258);
            btnKapat.Name = "btnKapat";
            btnKapat.Size = new System.Drawing.Size(155, 34);
            btnKapat.TabIndex = 8;
            btnKapat.Text = "Kapat";
            btnKapat.Click += btnKapat_Click;
            // 
            // GirisForm
            // 
            AcceptButton = btnGiris;
            AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            CancelButton = btnKapat;
            ClientSize = new System.Drawing.Size(400, 320);
            Controls.Add(btnKapat);
            Controls.Add(btnGiris);
            Controls.Add(lblHata);
            Controls.Add(txtSifre);
            Controls.Add(lblSifre);
            Controls.Add(txtKullaniciAdi);
            Controls.Add(lblKullaniciAdi);
            Controls.Add(lblAltBaslik);
            Controls.Add(lblBaslik);
            FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "GirisForm";
            StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            Text = "BayiAI - Giriş";
            ((System.ComponentModel.ISupportInitialize)txtKullaniciAdi.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)txtSifre.Properties).EndInit();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private DevExpress.XtraEditors.LabelControl lblBaslik;
        private DevExpress.XtraEditors.LabelControl lblAltBaslik;
        private DevExpress.XtraEditors.LabelControl lblKullaniciAdi;
        private DevExpress.XtraEditors.TextEdit txtKullaniciAdi;
        private DevExpress.XtraEditors.LabelControl lblSifre;
        private DevExpress.XtraEditors.TextEdit txtSifre;
        private DevExpress.XtraEditors.LabelControl lblHata;
        private DevExpress.XtraEditors.SimpleButton btnGiris;
        private DevExpress.XtraEditors.SimpleButton btnKapat;
    }
}
