using BayiAI.Core.Interfaces;

namespace BayiAI.Business.YapayZeka;

// YEDEKLİ YAPAY ZEKA: Önce birincil sağlayıcı (Gemini) denenir; hata verirse yedek (yerel Ollama) devreye girer.
// Böylece internet, API anahtarı veya Google tarafında bir sorun olsa da yazılı sorular cevapsız kalmaz.
// "Bileşik" (composite) tasarım: Kendisi de IYapayZekaServisi'dir; program geri kalanı tek bir servis görür.
public class YedekliYapayZekaServisi : IYapayZekaServisi
{
    private readonly IYapayZekaServisi _birincil;
    private readonly IYapayZekaServisi _yedek;
    private string _sonKaynak;

    public YedekliYapayZekaServisi(IYapayZekaServisi birincil, IYapayZekaServisi yedek)
    {
        _birincil = birincil;
        _yedek = yedek;
        _sonKaynak = birincil.SonKaynak;
    }

    // Son cevabı hangi sağlayıcı verdi? (Ekranda "• Gemini" / "• Yerel model (Ollama)" olarak gösterilir.)
    public string SonKaynak => _sonKaynak;

    public async Task<string> SorAsync(string sistemTalimati, string kullaniciMesaji, CancellationToken iptal = default)
    {
        Exception birincilHata;
        try
        {
            string cevap = await _birincil.SorAsync(sistemTalimati, kullaniciMesaji, iptal);
            _sonKaynak = _birincil.SonKaynak;
            return cevap;
        }
        catch (Exception ex) when (GeciciMi(ex, iptal))
        {
            birincilHata = ex;
        }

        try
        {
            string cevap = await _yedek.SorAsync(sistemTalimati, kullaniciMesaji, iptal);
            // Yedeğe neden geçildiğini ekranda göster (teşhis için): "Yerel model (Ollama) - Gemini: ..."
            _sonKaynak = $"{_yedek.SonKaynak} (neden: {_birincil.SonKaynak} - {Mesaj(birincilHata).ReplaceLineEndings(" ")})";
            return cevap;
        }
        catch (Exception yedekHata) when (GeciciMi(yedekHata, iptal))
        {
            // İkisi de olmadı: Kullanıcıya her ikisinin nedenini de söyle.
            throw new InvalidOperationException(
                "Yapay zekaya ulaşılamadı.\n" +
                $"• {_birincil.SonKaynak}: {Mesaj(birincilHata)}\n" +
                $"• {_yedek.SonKaynak}: {Mesaj(yedekHata)}",
                new AggregateException(birincilHata, yedekHata));
        }
    }

    // Ses → yazı sadece Gemini ile yapılabilir (yerel model ses anlamaz). Gemini olmazsa yazılı soru önerilir.
    public async Task<string> SesiYaziyaCevirAsync(byte[] ses, string mimeType = "audio/wav", CancellationToken iptal = default)
    {
        try
        {
            string metin = await _birincil.SesiYaziyaCevirAsync(ses, mimeType, iptal);
            _sonKaynak = _birincil.SonKaynak;
            return metin;
        }
        catch (Exception ex) when (GeciciMi(ex, iptal))
        {
            throw new InvalidOperationException(
                $"{OllamaServisi.SesDesteklenmiyorMesaji}\n({_birincil.SonKaynak}: {Mesaj(ex)})", ex);
        }
    }

    // Yedeğe geçmeyi gerektiren hatalar: Servisin anlaşılır hataları, ağ hataları ve zaman aşımı.
    // Kullanıcının kendi iptali (iptal düğmesi) yedeğe geçirmez.
    private static bool GeciciMi(Exception ex, CancellationToken iptal) =>
        ex is InvalidOperationException or HttpRequestException
        || (ex is TaskCanceledException && !iptal.IsCancellationRequested);

    private static string Mesaj(Exception ex) => ex switch
    {
        HttpRequestException h => YapayZekaAsistani.BaglantiHatasiMesaji(h),
        TaskCanceledException => "zamanında cevap vermedi.",
        _ => ex.Message
    };
}
