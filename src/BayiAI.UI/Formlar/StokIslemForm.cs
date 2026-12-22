using BayiAI.Business.Guvenlik;
using BayiAI.Business.Servisler;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.UI.Altyapi;

namespace BayiAI.UI.Formlar;

// Stok penceresinin iki kullanımı:
//  Giris: Depoya mal geldi, girilen miktar stoğa EKLENİR.
//  Sayim: Depoda elle sayılan miktar girilir, stok bu miktara EŞİTLENİR (fark kaydı otomatik yazılır).
public enum StokIslemTuru { Giris, Sayim }

public partial class StokIslemForm : TemelForm
{
    private readonly Urun _urun;
    private readonly StokIslemTuru _tur;
    private readonly bool _maliyetGorur;   // Kayıtlı alış fiyatını sadece yönetici ve muhasebe görür

    public StokIslemForm(Urun urun, StokIslemTuru tur)
    {
        InitializeComponent();
        _urun = urun;
        _tur = tur;
        _maliyetGorur = Servis<OturumBilgisi>().YetkiVarMi(Yetki.KarGoruntule);
        // Depo, gelen malın alış fiyatını yazar ama kayıtlı ortalamayı görmez: Girişte kutu boş açılır, sayımda satır gizlenir.
        if (!_maliyetGorur && tur == StokIslemTuru.Sayim) Gorunum.SatiriGizle(this, lblAlis, spnAlis, txtTeslimEden);
        if (tur == StokIslemTuru.Sayim) Gorunum.SatiriGizle(this, lblTeslimEden, txtTeslimEden, txtAciklama);

        lblUrun.Text = $"{urun.UrunKodu} - {urun.Ad}";
        lblMevcut.Text = $"Sistemdeki stok: {urun.StokMiktari:N0} {urun.Birim}";
        lblAciklamaBilgi.Appearance.ForeColor = Tema.YardimciYazi;
        lblAciklamaBilgi.Appearance.Options.UseForeColor = true;

        if (tur == StokIslemTuru.Giris)
        {
            Text = "Stok Girişi";
            lblMiktar.Text = "Gelen miktar *";
            lblAciklamaBilgi.Text = "Girilen miktar mevcut stoğa eklenir." + (_maliyetGorur ? "" : " Fiyat bilinmiyorsa 0 bırakın.");
            spnMiktar.Properties.MinValue = 1;
            spnMiktar.Value = 1;
            txtAciklama.Properties.NullValuePrompt = "Örnek: Fatura no";
            // Son ortalama önerilir. 0 bırakılırsa ürünün maliyeti değişmez.
            if (_maliyetGorur) spnAlis.Value = Math.Round(urun.AlisFiyati, 2);
            spnAlis.ToolTip = "Gelen malın birim alış fiyatı, KDV hariç. Ortalama maliyet buna göre yeniden hesaplanır.";
        }
        else
        {
            Text = "Stok Sayımı";
            lblMiktar.Text = "Sayılan miktar *";
            lblAciklamaBilgi.Text = "Stok, sayılan miktara eşitlenir. Fark otomatik kaydedilir.";
            spnMiktar.Value = urun.StokMiktari;
            // Sayım maliyeti değiştirmez; ortalama alış fiyatı sadece bilgi olarak görünür.
            lblAlis.Text = "Ortalama alış (TL)";
            if (_maliyetGorur) spnAlis.Value = Math.Round(urun.AlisFiyati, 2);
            spnAlis.Properties.ReadOnly = true;
            spnAlis.TabStop = false;
            txtAciklama.Properties.NullValuePrompt = "Örnek: Kırık şişe, yıl sonu sayımı";
        }
    }

    // Yazılan alış fiyatı; 0 ise null (bilinmiyor). Önerilen değere dokunulmadıysa yuvarlanmamış ortalama gönderilir, ortalama kaymaz.
    private decimal? AlisFiyati() =>
        spnAlis.Value <= 0 ? null : _maliyetGorur && spnAlis.Value == Math.Round(_urun.AlisFiyati, 2) ? _urun.AlisFiyati : spnAlis.Value;

    private async void btnKaydet_Click(object sender, EventArgs e)
    {
        int miktar = (int)spnMiktar.Value;
        string? aciklama = string.IsNullOrWhiteSpace(txtAciklama.Text) ? null : txtAciklama.Text.Trim();

        btnKaydet.Enabled = false;
        try
        {
            var servis = Servis<UrunServisi>();
            var sonuc = _tur == StokIslemTuru.Giris
                ? await servis.MalKabulAsync(_urun.Id, miktar, txtTeslimEden.Text, aciklama, AlisFiyati())
                : await servis.SayimAsync(_urun.Id, miktar, aciklama);

            if (!sonuc.Basarili)
            {
                Hata(sonuc.Mesaj);
                return;
            }

            Bilgi(sonuc.Mesaj);   // Örnek: "50 Adet giriş yapıldı. Yeni stok: 150."
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex)
        {
            Hata("Stok işlemi kaydedilemedi:\n" + ex.GetBaseException().Message);
        }
        finally
        {
            if (!IsDisposed) btnKaydet.Enabled = true;
        }
    }
}
