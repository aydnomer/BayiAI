using BayiAI.Business.Servisler;
using BayiAI.UI.Altyapi;

namespace BayiAI.UI.Formlar;

// Şifre değiştirme penceresi. İki durumda açılır:
//  1) Zorunlu: İlk girişte veya Admin şifreyi sıfırladıktan sonra. Mevcut şifre giriş ekranından gelir, tekrar sorulmaz.
//  2) İsteğe bağlı: Ana ekrandaki "Şifre Değiştir" düğmesiyle. Mevcut şifre sorulur.
public partial class SifreDegistirForm : TemelForm
{
    private readonly bool _zorunlu;

    // Visual Studio tasarım ekranı parametresiz constructor ister.
    public SifreDegistirForm() : this(false, null) { }

    public SifreDegistirForm(bool zorunlu, string? mevcutSifre)
    {
        InitializeComponent();
        _zorunlu = zorunlu;

        if (zorunlu)
        {
            // Kullanıcı az önce şifresini yazdı; tekrar sormuyoruz, alanı gizliyoruz.
            txtMevcutSifre.Text = mevcutSifre ?? "";
            lblMevcutSifre.Visible = false;
            txtMevcutSifre.Visible = false;
            lblAciklama.Text = "Güvenliğiniz için kendinize yeni bir şifre belirleyin.";
        }
    }

    private async void btnKaydet_Click(object sender, EventArgs e)
    {
        lblHata.Text = "";

        // Yeni şifre iki kez aynı yazılmalı (yazım hatasıyla kilitlenmeyi önler).
        if (txtYeniSifre.Text != txtYeniSifreTekrar.Text)
        {
            lblHata.Text = "Yeni şifreler birbirinin aynısı değil.";
            return;
        }

        btnKaydet.Enabled = false;
        try
        {
            // Kurallar (en az 8 karakter, harf + rakam, eskisiyle aynı olmasın) serviste kontrol ediliyor.
            var sonuc = await Servis<KullaniciServisi>().SifreDegistirAsync(txtMevcutSifre.Text, txtYeniSifre.Text);
            if (!sonuc.Basarili)
            {
                lblHata.Text = sonuc.Mesaj;
                return;
            }

            Bilgi(sonuc.Mesaj);
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex)
        {
            Hata("Şifre değiştirilemedi:\n" + ex.GetBaseException().Message);
        }
        finally
        {
            btnKaydet.Enabled = true;
        }
    }

    private void btnIptal_Click(object sender, EventArgs e) => DialogResult = DialogResult.Cancel;
}
