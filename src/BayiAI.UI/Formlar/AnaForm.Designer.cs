namespace BayiAI.UI.Formlar
{
    partial class AnaForm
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
            accMenu = new DevExpress.XtraBars.Navigation.AccordionControl();
            pnlUst = new DevExpress.XtraEditors.PanelControl();
            btnSifreDegistir = new DevExpress.XtraEditors.SimpleButton();
            btnCikis = new DevExpress.XtraEditors.SimpleButton();
            lblKullanici = new DevExpress.XtraEditors.LabelControl();
            pnlIcerik = new DevExpress.XtraEditors.PanelControl();
            ((System.ComponentModel.ISupportInitialize)accMenu).BeginInit();
            ((System.ComponentModel.ISupportInitialize)pnlUst).BeginInit();
            pnlUst.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)pnlIcerik).BeginInit();
            SuspendLayout();
            // 
            // accMenu
            // 
            accMenu.Dock = System.Windows.Forms.DockStyle.Left;
            accMenu.Location = new System.Drawing.Point(0, 0);
            accMenu.Name = "accMenu";
            accMenu.Size = new System.Drawing.Size(250, 700);
            accMenu.TabIndex = 0;
            accMenu.ElementClick += accMenu_ElementClick;
            // 
            // pnlUst
            // 
            pnlUst.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
            pnlUst.Controls.Add(btnSifreDegistir);
            pnlUst.Controls.Add(btnCikis);
            pnlUst.Controls.Add(lblKullanici);
            pnlUst.Dock = System.Windows.Forms.DockStyle.Top;
            pnlUst.Location = new System.Drawing.Point(250, 0);
            pnlUst.Name = "pnlUst";
            pnlUst.Size = new System.Drawing.Size(950, 52);
            pnlUst.TabIndex = 1;
            // 
            // btnSifreDegistir
            // 
            btnSifreDegistir.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
            btnSifreDegistir.Location = new System.Drawing.Point(714, 10);
            btnSifreDegistir.Name = "btnSifreDegistir";
            btnSifreDegistir.Size = new System.Drawing.Size(110, 32);
            btnSifreDegistir.TabIndex = 1;
            btnSifreDegistir.Text = "Şifre Değiştir";
            btnSifreDegistir.Click += btnSifreDegistir_Click;
            // 
            // btnCikis
            // 
            btnCikis.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
            btnCikis.Location = new System.Drawing.Point(830, 10);
            btnCikis.Name = "btnCikis";
            btnCikis.Size = new System.Drawing.Size(110, 32);
            btnCikis.TabIndex = 2;
            btnCikis.Text = "Çıkış Yap";
            btnCikis.Click += btnCikis_Click;
            // 
            // lblKullanici
            // 
            lblKullanici.Appearance.Font = new System.Drawing.Font("Segoe UI", 11F, System.Drawing.FontStyle.Bold);
            lblKullanici.Appearance.Options.UseFont = true;
            lblKullanici.Location = new System.Drawing.Point(16, 15);
            lblKullanici.Name = "lblKullanici";
            lblKullanici.Size = new System.Drawing.Size(70, 20);
            lblKullanici.TabIndex = 0;
            lblKullanici.Text = "Kullanıcı";
            // 
            // pnlIcerik
            // 
            pnlIcerik.BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder;
            pnlIcerik.Dock = System.Windows.Forms.DockStyle.Fill;
            pnlIcerik.Location = new System.Drawing.Point(250, 52);
            pnlIcerik.Name = "pnlIcerik";
            pnlIcerik.Padding = new System.Windows.Forms.Padding(12);
            pnlIcerik.Size = new System.Drawing.Size(950, 648);
            pnlIcerik.TabIndex = 2;
            // 
            // AnaForm
            // 
            AutoScaleDimensions = new System.Drawing.SizeF(6F, 13F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            ClientSize = new System.Drawing.Size(1200, 700);
            Controls.Add(pnlIcerik);
            Controls.Add(pnlUst);
            Controls.Add(accMenu);
            MinimumSize = new System.Drawing.Size(900, 550);
            Name = "AnaForm";
            StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen;
            Text = "BayiAI - Bayi Yönetimi ve Ön Muhasebe";
            WindowState = System.Windows.Forms.FormWindowState.Maximized;
            Load += AnaForm_Load;
            ((System.ComponentModel.ISupportInitialize)accMenu).EndInit();
            ((System.ComponentModel.ISupportInitialize)pnlUst).EndInit();
            pnlUst.ResumeLayout(false);
            pnlUst.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)pnlIcerik).EndInit();
            ResumeLayout(false);
        }

        #endregion

        private DevExpress.XtraBars.Navigation.AccordionControl accMenu;
        private DevExpress.XtraEditors.PanelControl pnlUst;
        private DevExpress.XtraEditors.SimpleButton btnSifreDegistir;
        private DevExpress.XtraEditors.SimpleButton btnCikis;
        private DevExpress.XtraEditors.LabelControl lblKullanici;
        private DevExpress.XtraEditors.PanelControl pnlIcerik;
    }
}
