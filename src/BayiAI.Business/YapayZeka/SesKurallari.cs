namespace BayiAI.Business.YapayZeka;

// Sesli soru için iş kuralları. Ekrandan bağımsızdır, bu yüzden testle kolayca denenebilir.
public static class SesKurallari
{
    // Bir kayıt en fazla kaç saniye olabilir? Ekran bu süre dolunca kaydı kendiliğinden durdurur.
    public static readonly TimeSpan MaksSure = TimeSpan.FromSeconds(30);

    // Çok kısa kayıt (yanlışlıkla iki kez basma) anlamsızdır.
    public static readonly TimeSpan MinSure = TimeSpan.FromMilliseconds(500);

    // Kayıt biçimi: 16 kHz, mono (tek kanal), 16 bit. Saniyede 16000 × 2 bayt = 32.000 bayt.
    // 30 saniye ≈ 960 KB. Üstüne biraz pay bırakıp 2 MB sınır koyuyoruz (başka biçimde gelen dosyalar için).
    public const int MaksBoyutBayt = 2 * 1024 * 1024;

    // WAV dosyasının başlık kısmı 44 bayttır. Bundan küçükse içinde ses yok demektir.
    private const int WavBaslikBoyutu = 44;

    // Kayıt kullanılabilir mi? Sorun varsa kullanıcıya gösterilecek Türkçe mesajı, yoksa null döner.
    public static string? Dogrula(byte[]? ses, TimeSpan sure)
    {
        if (ses is null || ses.Length <= WavBaslikBoyutu)
            return "Ses kaydı boş. Mikrofonun bağlı olduğundan emin olup tekrar deneyin.";
        if (sure < MinSure)
            return "Kayıt çok kısa. Düğmeye basıp sorunuzu söyleyin, bitince tekrar basın.";
        // Ekran 30. saniyede durduruyor; küçük zamanlama farkları için 1 saniye tolerans.
        if (sure > MaksSure + TimeSpan.FromSeconds(1))
            return $"Kayıt en fazla {MaksSure.TotalSeconds:0} saniye olabilir.";
        if (ses.Length > MaksBoyutBayt)
            return $"Ses kaydı çok büyük (en fazla {MaksBoyutBayt / 1024 / 1024} MB).";
        return null;
    }
}
