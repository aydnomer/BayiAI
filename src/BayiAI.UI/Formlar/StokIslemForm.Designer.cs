namespace BayiAI.UI.Formlar
{
    partial class StokIslemForm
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
            lblUrun = new DevExpress.XtraEditors.LabelControl();
            lblMevcut = new DevExpress.XtraEditors.LabelControl();
            lblAciklamaBilgi = new DevExpress.XtraEditors.LabelControl();
            lblMiktar = new DevExpress.XtraEditors.LabelControl();
            spnMiktar = new DevExpress.XtraEditors.SpinEdit();
            lblAlis = new DevExpress.XtraEditors.LabelControl();
            spnAlis = new DevExpress.XtraEditors.SpinEdit();
            lblTeslimEden = new DevExpress.XtraEditors.LabelControl();
            txtTeslimEden = new DevExpress.XtraEditors.TextEdit();
            lblAciklama = new DevExpress.XtraEditors.LabelControl();
            txtAciklama = new DevExpress.XtraEditors.TextEdit();
            btnKaydet = new DevExpress.XtraEditors.SimpleButton();
            btnIptal = new DevExpress.XtraEditors.SimpleButton();
            ((System.ComponentModel.ISupportInitialize)spnMiktar.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)spnAlis.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)txtTeslimEden.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)txtAciklama.Properties).BeginInit();
            SuspendLayout();
            // 
            // lblUrun
            // 
            lblUrun.Appearance.Font = new System.Drawing.Font("Segoe UI", 11F, System.Drawing.FontStyle.Bold);
            lblUrun.Appearance.Options.UseFont = true;
            lblUrun.Location = new System.Drawing.Point(20, 20);
            lblUrun.Name = "lblUrun";
            lblUrun.TabIndex = 0;
            lblUrun.Text = "Ürün";
            // 
            // lblMevcut
            // 
            lblMevcut.Location = new System.Drawing.Point(20, 50);
            lblMevcut.Name = "lblMevcut";
            lblMevcut.TabIndex = 1;
            lblMevcut.Text = "Mevcut stok";
            // 
            // lblAciklamaBilgi
            // 
            lblAciklamaBilgi.Location = new System.Drawing.Point(20, 74);
            lblAciklamaBilgi.Name = "lblAciklamaBilgi";
            lblAciklamaBilgi.TabIndex = 2;
            lblAciklamaBilgi.Text = "";
            // 
            // lblMiktar
            // 
            lblMiktar.Location = new System.Drawing.Point(20, 110);
            lblMiktar.Name = "lblMiktar";
            lblMiktar.Size = new System.Drawing.Size(110, 13);
            lblMiktar.TabIndex = 3;
            lblMiktar.Text = "Miktar *";
            // 
            // spnMiktar
            // 
            spnMiktar.Location = new System.Drawing.Point(130, 106);
            spnMiktar.Name = "spnMiktar";
            spnMiktar.Properties.MinValue = 0M;
            spnMiktar.Properties.MaxValue = 10000000M;
            spnMiktar.Properties.Increment = 1M;
            spnMiktar.Properties.IsFloatValue = false;
            spnMiktar.Properties.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            spnMiktar.Properties.DisplayFormat.FormatString = "N0";
            spnMiktar.Properties.EditFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            spnMiktar.Properties.EditFormat.FormatString = "N0";
            spnMiktar.Size = new System.Drawing.Size(290, 22);
            spnMiktar.TabIndex = 4;
            // 
            // lblAlis
            // 
            lblAlis.Location = new System.Drawing.Point(20, 144);
            lblAlis.Name = "lblAlis";
            lblAlis.Size = new System.Drawing.Size(110, 13);
            lblAlis.TabIndex = 5;
            lblAlis.Text = "Alış fiyatı (TL)";
            // 
            // spnAlis
            // 
            spnAlis.Location = new System.Drawing.Point(130, 140);
            spnAlis.Name = "spnAlis";
            spnAlis.Properties.MinValue = 0M;
            spnAlis.Properties.MaxValue = 1000000000M;
            spnAlis.Properties.Increment = 1M;
            spnAlis.Properties.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            spnAlis.Properties.DisplayFormat.FormatString = "N2";
            spnAlis.Properties.EditFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            spnAlis.Properties.EditFormat.FormatString = "N2";
            spnAlis.Size = new System.Drawing.Size(290, 22);
            spnAlis.TabIndex = 6;
            // 
            // lblTeslimEden
            // 
            lblTeslimEden.Location = new System.Drawing.Point(20, 178);
            lblTeslimEden.Name = "lblTeslimEden";
            lblTeslimEden.Size = new System.Drawing.Size(110, 13);
            lblTeslimEden.TabIndex = 7;
            lblTeslimEden.Text = "Teslim eden *";
            // 
            // txtTeslimEden
            // 
            txtTeslimEden.Location = new System.Drawing.Point(130, 174);
            txtTeslimEden.Name = "txtTeslimEden";
            txtTeslimEden.Properties.MaxLength = 100;
            txtTeslimEden.Properties.NullValuePrompt = "Malı getiren kişi ve firması";
            txtTeslimEden.Size = new System.Drawing.Size(290, 22);
            txtTeslimEden.TabIndex = 8;
            // 
            // lblAciklama
            // 
            lblAciklama.Location = new System.Drawing.Point(20, 212);
            lblAciklama.Name = "lblAciklama";
            lblAciklama.Size = new System.Drawing.Size(110, 13);
            lblAciklama.TabIndex = 9;
            lblAciklama.Text = "Açıklama";
            // 
            // txtAciklama
            // 
            txtAciklama.Location = new System.Drawing.Point(130, 208);
            txtAciklama.Name = "txtAciklama";
            txtAciklama.Properties.MaxLength = 200;
            txtAciklama.Size = new System.Drawing.Size(290, 22);
            txtAciklama.TabIndex = 10;
            // 
            // btnKaydet
            // 
            btnKaydet.Location = new System.Drawing.Point(130, 246);
            btnKaydet.Name = "btnKaydet";
            btnKaydet.Size = new System.Drawing.Size(140, 34);
            btnKaydet.TabIndex = 11;
            btnKaydet.Text = "Kaydet";
            btnKaydet.Click += btnKaydet_Click;
            // 
            // btnIptal
            // 
            btnIptal.Location = new System.Drawing.Point(280, 246);
            btnIptal.Name = "btnIptal";
            btnIptal.Size = new System.Drawing.Size(140, 34);
            btnIptal.TabIndex = 12;
            btnIptal.Text = "Vazgeç";
            btnIptal.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            // 
            // StokIslemForm
            // 
            AcceptButton = btnKaydet;
            AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            CancelButton = btnIptal;
            ClientSize = new System.Drawing.Size(440, 300);
            Controls.Add(btnIptal);
            Controls.Add(btnKaydet);
            Controls.Add(txtAciklama);
            Controls.Add(lblAciklama);
            Controls.Add(txtTeslimEden);
            Controls.Add(lblTeslimEden);
            Controls.Add(spnAlis);
            Controls.Add(lblAlis);
            Controls.Add(spnMiktar);
            Controls.Add(lblMiktar);
            Controls.Add(lblAciklamaBilgi);
            Controls.Add(lblMevcut);
            Controls.Add(lblUrun);
            FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "StokIslemForm";
            StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            Text = "Stok İşlemi";
            ((System.ComponentModel.ISupportInitialize)spnMiktar.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)spnAlis.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)txtTeslimEden.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)txtAciklama.Properties).EndInit();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private DevExpress.XtraEditors.LabelControl lblUrun;
        private DevExpress.XtraEditors.LabelControl lblMevcut;
        private DevExpress.XtraEditors.LabelControl lblAciklamaBilgi;
        private DevExpress.XtraEditors.LabelControl lblMiktar;
        private DevExpress.XtraEditors.SpinEdit spnMiktar;
        private DevExpress.XtraEditors.LabelControl lblAlis;
        private DevExpress.XtraEditors.SpinEdit spnAlis;
        private DevExpress.XtraEditors.LabelControl lblTeslimEden;
        private DevExpress.XtraEditors.TextEdit txtTeslimEden;
        private DevExpress.XtraEditors.LabelControl lblAciklama;
        private DevExpress.XtraEditors.TextEdit txtAciklama;
        private DevExpress.XtraEditors.SimpleButton btnKaydet;
        private DevExpress.XtraEditors.SimpleButton btnIptal;
    }
}
