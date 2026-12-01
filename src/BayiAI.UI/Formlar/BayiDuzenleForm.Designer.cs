namespace BayiAI.UI.Formlar
{
    partial class BayiDuzenleForm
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
            lblUnvan = new DevExpress.XtraEditors.LabelControl();
            txtUnvan = new DevExpress.XtraEditors.TextEdit();
            lblVergiNo = new DevExpress.XtraEditors.LabelControl();
            txtVergiNo = new DevExpress.XtraEditors.TextEdit();
            lblVergiDairesi = new DevExpress.XtraEditors.LabelControl();
            txtVergiDairesi = new DevExpress.XtraEditors.TextEdit();
            lblYetkili = new DevExpress.XtraEditors.LabelControl();
            txtYetkili = new DevExpress.XtraEditors.TextEdit();
            lblTelefon = new DevExpress.XtraEditors.LabelControl();
            txtTelefon = new DevExpress.XtraEditors.TextEdit();
            lblEposta = new DevExpress.XtraEditors.LabelControl();
            txtEposta = new DevExpress.XtraEditors.TextEdit();
            lblBolge = new DevExpress.XtraEditors.LabelControl();
            lkpBolge = new DevExpress.XtraEditors.LookUpEdit();
            lblIskonto = new DevExpress.XtraEditors.LabelControl();
            spnIskonto = new DevExpress.XtraEditors.SpinEdit();
            lblRisk = new DevExpress.XtraEditors.LabelControl();
            spnRisk = new DevExpress.XtraEditors.SpinEdit();
            lblAdres = new DevExpress.XtraEditors.LabelControl();
            memAdres = new DevExpress.XtraEditors.MemoEdit();
            chkAktif = new DevExpress.XtraEditors.CheckEdit();
            btnKaydet = new DevExpress.XtraEditors.SimpleButton();
            btnIptal = new DevExpress.XtraEditors.SimpleButton();
            ((System.ComponentModel.ISupportInitialize)txtKod.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)txtUnvan.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)txtVergiNo.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)txtVergiDairesi.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)txtYetkili.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)txtTelefon.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)txtEposta.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)lkpBolge.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)spnIskonto.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)spnRisk.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)memAdres.Properties).BeginInit();
            ((System.ComponentModel.ISupportInitialize)chkAktif.Properties).BeginInit();
            SuspendLayout();
            // 
            // lblKod
            // 
            lblKod.Location = new System.Drawing.Point(20, 24);
            lblKod.Name = "lblKod";
            lblKod.Size = new System.Drawing.Size(110, 13);
            lblKod.TabIndex = 0;
            lblKod.Text = "Bayi kodu";
            // 
            // txtKod
            // 
            txtKod.Location = new System.Drawing.Point(150, 20);
            txtKod.Name = "txtKod";
            txtKod.Properties.MaxLength = 20;
            txtKod.Properties.NullValuePrompt = "Boş bırakılırsa otomatik verilir";
            txtKod.Size = new System.Drawing.Size(330, 22);
            txtKod.TabIndex = 1;
            // 
            // lblUnvan
            // 
            lblUnvan.Location = new System.Drawing.Point(20, 58);
            lblUnvan.Name = "lblUnvan";
            lblUnvan.Size = new System.Drawing.Size(110, 13);
            lblUnvan.TabIndex = 2;
            lblUnvan.Text = "Unvan *";
            // 
            // txtUnvan
            // 
            txtUnvan.Location = new System.Drawing.Point(150, 54);
            txtUnvan.Name = "txtUnvan";
            txtUnvan.Properties.MaxLength = 200;
            txtUnvan.Size = new System.Drawing.Size(330, 22);
            txtUnvan.TabIndex = 3;
            // 
            // lblVergiNo
            // 
            lblVergiNo.Location = new System.Drawing.Point(20, 92);
            lblVergiNo.Name = "lblVergiNo";
            lblVergiNo.Size = new System.Drawing.Size(110, 13);
            lblVergiNo.TabIndex = 4;
            lblVergiNo.Text = "Vergi / T.C. No *";
            // 
            // txtVergiNo
            // 
            txtVergiNo.Location = new System.Drawing.Point(150, 88);
            txtVergiNo.Name = "txtVergiNo";
            txtVergiNo.Properties.MaxLength = 11;
            txtVergiNo.Properties.NullValuePrompt = "10 haneli VKN veya 11 haneli TCKN";
            txtVergiNo.Size = new System.Drawing.Size(330, 22);
            txtVergiNo.TabIndex = 5;
            // 
            // lblVergiDairesi
            // 
            lblVergiDairesi.Location = new System.Drawing.Point(20, 126);
            lblVergiDairesi.Name = "lblVergiDairesi";
            lblVergiDairesi.Size = new System.Drawing.Size(110, 13);
            lblVergiDairesi.TabIndex = 6;
            lblVergiDairesi.Text = "Vergi dairesi";
            // 
            // txtVergiDairesi
            // 
            txtVergiDairesi.Location = new System.Drawing.Point(150, 122);
            txtVergiDairesi.Name = "txtVergiDairesi";
            txtVergiDairesi.Properties.MaxLength = 100;
            txtVergiDairesi.Size = new System.Drawing.Size(330, 22);
            txtVergiDairesi.TabIndex = 7;
            // 
            // lblYetkili
            // 
            lblYetkili.Location = new System.Drawing.Point(20, 160);
            lblYetkili.Name = "lblYetkili";
            lblYetkili.Size = new System.Drawing.Size(110, 13);
            lblYetkili.TabIndex = 8;
            lblYetkili.Text = "Yetkili ad soyad";
            // 
            // txtYetkili
            // 
            txtYetkili.Location = new System.Drawing.Point(150, 156);
            txtYetkili.Name = "txtYetkili";
            txtYetkili.Properties.MaxLength = 100;
            txtYetkili.Size = new System.Drawing.Size(330, 22);
            txtYetkili.TabIndex = 9;
            // 
            // lblTelefon
            // 
            lblTelefon.Location = new System.Drawing.Point(20, 194);
            lblTelefon.Name = "lblTelefon";
            lblTelefon.Size = new System.Drawing.Size(110, 13);
            lblTelefon.TabIndex = 10;
            lblTelefon.Text = "Telefon";
            // 
            // txtTelefon
            // 
            txtTelefon.Location = new System.Drawing.Point(150, 190);
            txtTelefon.Name = "txtTelefon";
            txtTelefon.Properties.MaxLength = 20;
            txtTelefon.Properties.NullValuePrompt = "0532 111 22 33";
            txtTelefon.Size = new System.Drawing.Size(330, 22);
            txtTelefon.TabIndex = 11;
            // 
            // lblEposta
            // 
            lblEposta.Location = new System.Drawing.Point(20, 228);
            lblEposta.Name = "lblEposta";
            lblEposta.Size = new System.Drawing.Size(110, 13);
            lblEposta.TabIndex = 12;
            lblEposta.Text = "E-posta";
            // 
            // txtEposta
            // 
            txtEposta.Location = new System.Drawing.Point(150, 224);
            txtEposta.Name = "txtEposta";
            txtEposta.Properties.MaxLength = 100;
            txtEposta.Size = new System.Drawing.Size(330, 22);
            txtEposta.TabIndex = 13;
            // 
            // lblBolge
            // 
            lblBolge.Location = new System.Drawing.Point(20, 262);
            lblBolge.Name = "lblBolge";
            lblBolge.Size = new System.Drawing.Size(110, 13);
            lblBolge.TabIndex = 14;
            lblBolge.Text = "Bölge *";
            // 
            // lkpBolge
            // 
            lkpBolge.Location = new System.Drawing.Point(150, 258);
            lkpBolge.Name = "lkpBolge";
            lkpBolge.Properties.NullText = "Bölge seçin";
            lkpBolge.Properties.ShowFooter = false;
            lkpBolge.Properties.ShowHeader = false;
            lkpBolge.Properties.TextEditStyle = DevExpress.XtraEditors.Controls.TextEditStyles.DisableTextEditor;
            lkpBolge.Size = new System.Drawing.Size(330, 22);
            lkpBolge.TabIndex = 15;
            // 
            // lblIskonto
            // 
            lblIskonto.Location = new System.Drawing.Point(20, 296);
            lblIskonto.Name = "lblIskonto";
            lblIskonto.Size = new System.Drawing.Size(110, 13);
            lblIskonto.TabIndex = 16;
            lblIskonto.Text = "İskonto oranı (%)";
            // 
            // spnIskonto
            // 
            spnIskonto.Location = new System.Drawing.Point(150, 292);
            spnIskonto.Name = "spnIskonto";
            spnIskonto.Properties.MinValue = 0M;
            spnIskonto.Properties.MaxValue = 50M;
            spnIskonto.Properties.Increment = 1M;
            spnIskonto.Properties.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            spnIskonto.Properties.DisplayFormat.FormatString = "N2";
            spnIskonto.Properties.EditFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            spnIskonto.Properties.EditFormat.FormatString = "N2";
            spnIskonto.Size = new System.Drawing.Size(330, 22);
            spnIskonto.TabIndex = 17;
            // 
            // lblRisk
            // 
            lblRisk.Location = new System.Drawing.Point(20, 330);
            lblRisk.Name = "lblRisk";
            lblRisk.Size = new System.Drawing.Size(110, 13);
            lblRisk.TabIndex = 18;
            lblRisk.Text = "Risk limiti (TL)";
            // 
            // spnRisk
            // 
            spnRisk.Location = new System.Drawing.Point(150, 326);
            spnRisk.Name = "spnRisk";
            spnRisk.Properties.MinValue = 0M;
            spnRisk.Properties.MaxValue = 1000000000M;
            spnRisk.Properties.Increment = 1000M;
            spnRisk.Properties.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            spnRisk.Properties.DisplayFormat.FormatString = "N2";
            spnRisk.Properties.EditFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            spnRisk.Properties.EditFormat.FormatString = "N2";
            spnRisk.Size = new System.Drawing.Size(330, 22);
            spnRisk.TabIndex = 19;
            // 
            // lblAdres
            // 
            lblAdres.Location = new System.Drawing.Point(20, 364);
            lblAdres.Name = "lblAdres";
            lblAdres.Size = new System.Drawing.Size(110, 13);
            lblAdres.TabIndex = 20;
            lblAdres.Text = "Adres";
            // 
            // memAdres
            // 
            memAdres.Location = new System.Drawing.Point(150, 360);
            memAdres.Name = "memAdres";
            memAdres.Properties.MaxLength = 400;
            memAdres.Size = new System.Drawing.Size(330, 60);
            memAdres.TabIndex = 21;
            // 
            // chkAktif
            // 
            chkAktif.Location = new System.Drawing.Point(150, 432);
            chkAktif.Name = "chkAktif";
            chkAktif.Properties.Caption = "Aktif (pasif bayiye sipariş girilemez)";
            chkAktif.Size = new System.Drawing.Size(330, 20);
            chkAktif.TabIndex = 22;
            // 
            // btnKaydet
            // 
            btnKaydet.Location = new System.Drawing.Point(150, 468);
            btnKaydet.Name = "btnKaydet";
            btnKaydet.Size = new System.Drawing.Size(160, 34);
            btnKaydet.TabIndex = 23;
            btnKaydet.Text = "Kaydet";
            btnKaydet.Click += btnKaydet_Click;
            // 
            // btnIptal
            // 
            btnIptal.Location = new System.Drawing.Point(320, 468);
            btnIptal.Name = "btnIptal";
            btnIptal.Size = new System.Drawing.Size(160, 34);
            btnIptal.TabIndex = 24;
            btnIptal.Text = "Vazgeç";
            btnIptal.DialogResult = System.Windows.Forms.DialogResult.Cancel;
            // 
            // BayiDuzenleForm
            // 
            AcceptButton = btnKaydet;
            AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            CancelButton = btnIptal;
            ClientSize = new System.Drawing.Size(510, 522);
            Controls.Add(btnIptal);
            Controls.Add(btnKaydet);
            Controls.Add(chkAktif);
            Controls.Add(memAdres);
            Controls.Add(lblAdres);
            Controls.Add(spnRisk);
            Controls.Add(lblRisk);
            Controls.Add(spnIskonto);
            Controls.Add(lblIskonto);
            Controls.Add(lkpBolge);
            Controls.Add(lblBolge);
            Controls.Add(txtEposta);
            Controls.Add(lblEposta);
            Controls.Add(txtTelefon);
            Controls.Add(lblTelefon);
            Controls.Add(txtYetkili);
            Controls.Add(lblYetkili);
            Controls.Add(txtVergiDairesi);
            Controls.Add(lblVergiDairesi);
            Controls.Add(txtVergiNo);
            Controls.Add(lblVergiNo);
            Controls.Add(txtUnvan);
            Controls.Add(lblUnvan);
            Controls.Add(txtKod);
            Controls.Add(lblKod);
            FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "BayiDuzenleForm";
            StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
            Text = "Bayi";
            ((System.ComponentModel.ISupportInitialize)txtKod.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)txtUnvan.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)txtVergiNo.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)txtVergiDairesi.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)txtYetkili.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)txtTelefon.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)txtEposta.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)lkpBolge.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)spnIskonto.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)spnRisk.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)memAdres.Properties).EndInit();
            ((System.ComponentModel.ISupportInitialize)chkAktif.Properties).EndInit();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private DevExpress.XtraEditors.LabelControl lblKod;
        private DevExpress.XtraEditors.TextEdit txtKod;
        private DevExpress.XtraEditors.LabelControl lblUnvan;
        private DevExpress.XtraEditors.TextEdit txtUnvan;
        private DevExpress.XtraEditors.LabelControl lblVergiNo;
        private DevExpress.XtraEditors.TextEdit txtVergiNo;
        private DevExpress.XtraEditors.LabelControl lblVergiDairesi;
        private DevExpress.XtraEditors.TextEdit txtVergiDairesi;
        private DevExpress.XtraEditors.LabelControl lblYetkili;
        private DevExpress.XtraEditors.TextEdit txtYetkili;
        private DevExpress.XtraEditors.LabelControl lblTelefon;
        private DevExpress.XtraEditors.TextEdit txtTelefon;
        private DevExpress.XtraEditors.LabelControl lblEposta;
        private DevExpress.XtraEditors.TextEdit txtEposta;
        private DevExpress.XtraEditors.LabelControl lblBolge;
        private DevExpress.XtraEditors.LookUpEdit lkpBolge;
        private DevExpress.XtraEditors.LabelControl lblIskonto;
        private DevExpress.XtraEditors.SpinEdit spnIskonto;
        private DevExpress.XtraEditors.LabelControl lblRisk;
        private DevExpress.XtraEditors.SpinEdit spnRisk;
        private DevExpress.XtraEditors.LabelControl lblAdres;
        private DevExpress.XtraEditors.MemoEdit memAdres;
        private DevExpress.XtraEditors.CheckEdit chkAktif;
        private DevExpress.XtraEditors.SimpleButton btnKaydet;
        private DevExpress.XtraEditors.SimpleButton btnIptal;
    }
}
