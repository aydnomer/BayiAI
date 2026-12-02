using BayiAI.Business.YapayZeka;
using NAudio.Utils;
using NAudio.Wave;

namespace BayiAI.UI.Altyapi;

// Mikrofondan ses kaydı alan küçük sınıf (NAudio paketi).
// Kayıt 16 kHz, mono, 16 bit WAV olarak DİSKE DEĞİL belleğe (MemoryStream) yazılır.
// Kullanım: Baslat() → konuşma → Durdur(). Kayıt bitince KayitBitti olayı WAV baytlarını ve süreyi verir.
// En fazla SesKurallari.MaksSure (30 sn) kaydeder, süre dolunca kendiliğinden durur.
public sealed class MikrofonKaydedici : IDisposable
{
    // Kayıt bitti: (WAV baytları, kayıt süresi, hata mesajı). Hata yoksa mesaj null.
    public event Action<byte[], TimeSpan, string?>? KayitBitti;

    private WaveInEvent? _mikrofon;
    private MemoryStream? _bellek;
    private WaveFileWriter? _yazici;
    private bool _sureDoldu;

    public bool KaydediyorMu => _mikrofon != null;

    // Kaydı başlatır. Mikrofon yoksa veya açılamazsa anlaşılır bir Türkçe mesaj döner; başarılıysa null.
    public string? Baslat()
    {
        if (KaydediyorMu) return null;

        // WaveInEvent.DeviceCount: Bilgisayardaki kayıt aygıtı (mikrofon) sayısı.
        if (WaveInEvent.DeviceCount == 0)
            return "Mikrofon bulunamadı. Bir mikrofon bağlayıp tekrar deneyin.";

        var bicim = new WaveFormat(16000, 16, 1);   // 16 kHz, 16 bit, mono
        _bellek = new MemoryStream();
        // IgnoreDisposeStream: Yazıcı kapatılırken bellek akışını kapatmasın, baytları sonra okuyabilelim.
        _yazici = new WaveFileWriter(new IgnoreDisposeStream(_bellek), bicim);
        _sureDoldu = false;
        _mikrofon = new WaveInEvent { WaveFormat = bicim, BufferMilliseconds = 100 };
        _mikrofon.DataAvailable += VeriGeldi;
        _mikrofon.RecordingStopped += KayitDurdu;

        try
        {
            _mikrofon.StartRecording();
            return null;
        }
        catch (Exception ex)
        {
            // Windows gizlilik ayarlarında mikrofon izni kapalıysa veya aygıt meşgulse buraya düşer.
            Temizle();
            return "Mikrofon açılamadı. Windows Ayarlar > Gizlilik ve güvenlik > Mikrofon bölümünden " +
                   "masaüstü uygulamalarının mikrofona erişimine izin verildiğini kontrol edin.\n\nAyrıntı: " + ex.Message;
        }
    }

    // Kaydı durdurur. Sonuç KayitBitti olayıyla gelir.
    public void Durdur() => _mikrofon?.StopRecording();

    private void VeriGeldi(object? sender, WaveInEventArgs e)
    {
        if (_yazici is null || _sureDoldu) return;
        _yazici.Write(e.Buffer, 0, e.BytesRecorded);

        // 30 saniye dolduysa kendiliğinden durdur.
        if (_yazici.TotalTime >= SesKurallari.MaksSure)
        {
            _sureDoldu = true;
            _mikrofon?.StopRecording();
        }
    }

    private void KayitDurdu(object? sender, StoppedEventArgs e)
    {
        TimeSpan sure = _yazici?.TotalTime ?? TimeSpan.Zero;
        // Yazıcıyı kapatınca WAV başlığındaki uzunluk bilgileri doldurulur.
        _yazici?.Dispose();
        _yazici = null;
        byte[] wav = _bellek?.ToArray() ?? [];
        string? hata = e.Exception is null ? null : "Kayıt sırasında mikrofon hatası oluştu: " + e.Exception.Message;
        Temizle();
        KayitBitti?.Invoke(wav, sure, hata);
    }

    private void Temizle()
    {
        if (_mikrofon != null)
        {
            _mikrofon.DataAvailable -= VeriGeldi;
            _mikrofon.RecordingStopped -= KayitDurdu;
            _mikrofon.Dispose();
            _mikrofon = null;
        }
        _yazici?.Dispose();
        _yazici = null;
        _bellek?.Dispose();
        _bellek = null;
    }

    public void Dispose()
    {
        // Ekran kapanırken kayıt sürüyorsa sonucu kimseye bildirmeden kapat.
        KayitBitti = null;
        Temizle();
    }
}
