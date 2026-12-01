using BayiAI.Business.Servisler;
using BayiAI.UI.Altyapi;

namespace BayiAI.UI.Formlar;

// Giriş ekranı. Başarılı girişte DialogResult.OK ile kapanır, Program.cs ana ekranı açar.
public partial class GirisForm : TemelForm
{
    public GirisForm()
    {
        InitializeComponent();
    }

    private async void btnGiris_Click(object sender, EventArgs e)
    {
        lblHata.Text = "";
        // Giriş sürerken düğmeye ikinci kez basılmasın.
        btnGiris.Enabled = false;
        try
        {
            var giris = Servis<GirisServisi>();
            var sonuc = await giris.GirisYapAsync(txtKullaniciAdi.Text, txtSifre.Text);

            if (!sonuc.Basarili)
            {
                lblHata.Text = sonuc.Mesaj;
                txtSifre.Text = "";
                txtSifre.Focus();
                return;
            }

            // İlk giriş veya şifre sıfırlandıysa: Yeni şifre belirlemeden içeri giremez.
            if (sonuc.Veri!.SifreDegistirmeli)
            {
                using var sifreForm = new SifreDegistirForm(zorunlu: true, mevcutSifre: txtSifre.Text);
                if (sifreForm.ShowDialog(this) != DialogResult.OK)
                {
                    // Şifresini değiştirmeden vazgeçti: Oturumu kapat, giriş ekranında kal.
                    await giris.CikisYapAsync();
                    txtSifre.Text = "";
                    lblHata.Text = "Devam etmek için yeni şifre belirlemelisiniz.";
                    return;
                }
            }

            DialogResult = DialogResult.OK;   // Formu kapatır ve Program.cs'e "giriş tamam" der.
        }
        catch (Exception ex)
        {
            // Veritabanı bağlantısı koptu gibi beklenmeyen bir hata.
            Hata("Giriş sırasında beklenmeyen bir hata oluştu:\n" + ex.GetBaseException().Message);
        }
        finally
        {
            btnGiris.Enabled = true;
        }
    }

    private void btnKapat_Click(object sender, EventArgs e) => DialogResult = DialogResult.Cancel;
}
