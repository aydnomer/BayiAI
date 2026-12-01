namespace BayiAI.UI.Formlar
{
    partial class SifreDegistirForm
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
            lblAciklama = new DevExpress.XtraEditors.LabelControl();
            lblMevcutSifre = new DevExpress.XtraEditors.LabelControl();
            txtMevcutSifre = new DevExpress.XtraEditors.TextEdit();
            lblYeniSifre = new DevExpress.XtraEditors.LabelControl();
            txtYeniSifre = new DevExpress.XtraEditors.TextEdit();
            lblYeniSifreTekrar = new DevExpress.XtraEditors.LabelControl();
            txtYeniSifreTekrar = new DevExpress.XtraEditors.TextEdit();
            lblKural = new DevExpress.XtraEditors.LabelControl();
            lblHata = new DevExpress.XtraEditors.LabelControl();
            btnKaydet = new DevExpress.XtraEditors.SimpleButton();
            btnIptal = new DevExpress.XtraEditors.SimpleButton();
            ((System.ComponentModel.ISupportInitialize)txtMevcutSifre.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)txtYeniSifre.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)txtYeniSifreTekrar.Properties).BeginInit();
            SuspendLayout();
            // 
            // lblAciklama
            // 
            lblAciklama.Appearance.Font = new System.Drawing.Font("Segoe UI", 10F);
            lblAciklama.Appearance.Options.UseFont = true;
            lblAciklama.Location = new System.Drawing.Point(30, 20);
            lblAciklama.Name = "lblAciklama";
            lblAciklama.Size = new System.Drawing.Size(200, 17);
            lblAciklama.TabIndex = 0;
            lblAciklama.Text = "Şifrenizi değiştirin.";
            // 
            // lblMevcutSifre
            // 
            lblMevcutSifre.Location = new System.Drawing.Point(30, 55);
            lblMevcutSifre.Name = "lblMevcutSifre";
            lblMevcutSifre.Size = new System.Drawing.Size(60, 13);
            lblMevcutSifre.TabIndex = 1;
            lblMevcutSifre.Text = "Mevcut şifre";
            // 
            // txtMevcutSifre
            // 
            txtMevcutSifre.Location = new System.Drawing.Point(30, 74);
            txtMevcutSifre.Name = "txtMevcutSifre";
            txtMevcutSifre.Properties.UseSystemPasswordChar = true;
            txtMevcutSifre.Size = new System.Drawing.Size(340, 22);
            txtMevcutSifre.TabIndex = 2;
            // 
            // lblYeniSifre
            // 
            lblYeniSifre.Location = new System.Drawing.Point(30, 108);
            lblYeniSifre.Name = "lblYeniSifre";
            lblYeniSifre.Size = new System.Drawing.Size(45, 13);
            lblYeniSifre.TabIndex = 3;
            lblYeniSifre.Text = "Yeni şifre";
            // 
            // txtYeniSifre
            // 
            txtYeniSifre.Location = new System.Drawing.Point(30, 127);
            txtYeniSifre.Name = "txtYeniSifre";
            txtYeniSifre.Properties.UseSystemPasswordChar = true;
            txtYeniSifre.Size = new System.Drawing.Size(340, 22);
            txtYeniSifre.TabIndex = 4;
            // 
            // lblYeniSifreTekrar
            // 
            lblYeniSifreTekrar.Location = new System.Drawing.Point(30, 161);
            lblYeniSifreTekrar.Name = "lblYeniSifreTekrar";
            lblYeniSifreTekrar.Size = new System.Drawing.Size(85, 13);
            lblYeniSifreTekrar.TabIndex = 5;
            lblYeniSifreTekrar.Text = "Yeni şifre (tekrar)";
            // 
            // txtYeniSifreTekrar
            // 
            txtYeniSifreTekrar.Location = new System.Drawing.Point(30, 180);
            txtYeniSifreTekrar.Name = "txtYeniSifreTekrar";
            txtYeniSifreTekrar.Properties.UseSystemPasswordChar = true;
            txtYeniSifreTekrar.Size = new System.Drawing.Size(340, 22);
            txtYeniSifreTekrar.TabIndex = 6;
            // 
            // lblKural
            // 
            lblKural.Appearance.ForeColor = System.Drawing.Color.Gray;
            lblKural.Appearance.Options.UseForeColor = true;
            lblKural.Location = new System.Drawing.Point(30, 208);
            lblKural.Name = "lblKural";
            lblKural.Size = new System.Drawing.Size(250, 13);
            lblKural.TabIndex = 7;
            lblKural.Text = "En az 8 karakter, en az bir harf ve bir rakam.";
            // 
            // lblHata
            // 
            lblHata.Appearance.ForeColor = System.Drawing.Color.Firebrick;
            lblHata.Appearance.Options.UseForeColor = true;
            lblHata.Appearance.Options.UseTextOptions = true;
            lblHata.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
            lblHata.AutoSizeMode = DevExpress.XtraEditors.LabelAutoSizeMode.None;
            lblHata.Location = new System.Drawing.Point(30, 230);
            lblHata.Name = "lblHata";
            lblHata.Size = new System.Drawing.Size(340, 30);
            lblHata.TabIndex = 8;
            // 
            // btnKaydet
            // 
            btnKaydet.Location = new System.Drawing.Point(30, 268);
            btnKaydet.Name = "btnKaydet";
            btnKaydet.Size = new System.Drawing.Size(165, 34);
            btnKaydet.TabIndex = 9;
            btnKaydet.Text = "Kaydet";
            btnKaydet.Click += btnKaydet_Click;
            // 
            // btnIptal
            // 
            btnIptal.Location = new System.Drawing.Point(205, 268);
            btnIptal.Name = "btnIptal";
            btnIptal.Size = new System.Drawing.Size(165, 34);
            btnIptal.TabIndex = 10;
            btnIptal.Text = "Vazgeç";
            btnIptal.Click += btnIptal_Click;
            // 
            // SifreDegistirForm
            // 
            AcceptButton = btnKaydet;
            AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            CancelButton = btnIptal;
            ClientSize = new System.Drawing.Size(400, 325);
            Controls.Add(btnIptal);
            Controls.Add(btnKaydet);
            Controls.Add(lblHata);
            Controls.Add(lblKural);
            Controls.Add(txtYeniSifreTekrar);
            Controls.Add(lblYeniSifreTekrar);
            Controls.Add(txtYeniSifre);
            Controls.Add(lblYeniSifre);
            Controls.Add(txtMevcutSifre);
            Controls.Add(lblMevcutSifre);
            Controls.Add(lblAciklama);
            FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "SifreDegistirForm";
            StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            Text = "Şifre Değiştir";
            ((System.ComponentModel.ISupportInitialize)txtMevcutSifre.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)txtYeniSifre.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)txtYeniSifreTekrar.Properties).EndInit();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private DevExpress.XtraEditors.LabelControl lblAciklama;
        private DevExpress.XtraEditors.LabelControl lblMevcutSifre;
        private DevExpress.XtraEditors.TextEdit txtMevcutSifre;
        private DevExpress.XtraEditors.LabelControl lblYeniSifre;
        private DevExpress.XtraEditors.TextEdit txtYeniSifre;
        private DevExpress.XtraEditors.LabelControl lblYeniSifreTekrar;
        private DevExpress.XtraEditors.TextEdit txtYeniSifreTekrar;
        private DevExpress.XtraEditors.LabelControl lblKural;
        private DevExpress.XtraEditors.LabelControl lblHata;
        private DevExpress.XtraEditors.SimpleButton btnKaydet;
        private DevExpress.XtraEditors.SimpleButton btnIptal;
    }
}
