using BayiAI.Business.Guvenlik;
using BayiAI.Business.Servisler;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;

namespace BayiAI.Tests;

// İşlem kayıtları ekranının servisi: yetki, tarih aralığı, filtre ve kullanıcı adı.
public class IslemLogServisiTestleri
{
    private readonly SahteRepository<IslemLog> _loglar = new();
    private readonly SahteRepository<Kullanici> _kullanicilar = new();
    private readonly OturumBilgisi _oturum = new();
    private readonly SabitSaat _saat = new(new DateTime(2026, 12, 2, 10, 0, 0));
    private readonly IslemLogServisi _servis;
    private readonly Kullanici _admin, _satisci;

    public IslemLogServisiTestleri()
    {
        _admin = TestYardimci.IdVer(new Kullanici { AdSoyad = "Yönetici", KullaniciAdi = "admin", Rol = KullaniciRolu.Admin }, 1);
        _satisci = TestYardimci.IdVer(new Kullanici { AdSoyad = "Ali Veli", KullaniciAdi = "ali", Rol = KullaniciRolu.Satis }, 2);
        _kullanicilar.Kayitlar.AddRange(new[] { _admin, _satisci });
        _oturum.Baslat(_admin, _saat.GetUtcNow().DateTime);
        _servis = new IslemLogServisi(_loglar, _oturum, _saat, _kullanicilar);

        Ekle(1, new DateTime(2026, 11, 30, 9, 0, 0), "Bayi", "Ekle");
        Ekle(2, new DateTime(2026, 12, 1, 23, 59, 0), "Siparis", "Ekle");
        Ekle(null, new DateTime(2026, 12, 2, 8, 0, 0), "Bayi", "Guncelle");
        Ekle(1, new DateTime(2026, 12, 3, 0, 0, 0), "Bayi", "Sil");   // Aralık dışı
    }

    private void Ekle(int? kullaniciId, DateTime tarih, string tablo, string islem) =>
        _loglar.Kayitlar.Add(TestYardimci.IdVer(new IslemLog
        {
            KullaniciId = kullaniciId, Tarih = tarih, TabloAdi = tablo, KayitId = 7, Islem = islem
        }, _loglar.Kayitlar.Count + 1));

    [Fact]
    public async Task BitisGunuDahil_EnYeniUstte_KullaniciAdiYazilir()
    {
        var sonuc = await _servis.LogSatirlariAsync(new DateTime(2026, 11, 30), new DateTime(2026, 12, 2));

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        var liste = sonuc.Veri!;
        Assert.Equal(3, liste.Count);
        Assert.Equal("Guncelle", liste[0].Islem);           // En yeni
        Assert.Equal("Sistem", liste[0].Kullanici);         // Kullanıcısız işlem
        Assert.Equal("Ali Veli (ali)", liste[1].Kullanici);
    }

    [Fact]
    public async Task TabloVeKullaniciFiltresiUygulanir()
    {
        var tablo = await _servis.LogSatirlariAsync(new DateTime(2026, 11, 1), new DateTime(2026, 12, 31), tabloAdi: "Bayi");
        Assert.Equal(3, tablo.Veri!.Count);

        var kisi = await _servis.LogSatirlariAsync(new DateTime(2026, 11, 1), new DateTime(2026, 12, 31), kullaniciId: 2);
        Assert.Single(kisi.Veri!);
        Assert.Equal("Siparis", kisi.Veri![0].Tablo);
    }

    [Fact]
    public async Task YetkisizKullaniciLoglariGoremez()
    {
        _oturum.Baslat(_satisci, _saat.GetUtcNow().DateTime);

        var sonuc = await _servis.LogSatirlariAsync(new DateTime(2026, 11, 1), new DateTime(2026, 12, 31));

        Assert.False(sonuc.Basarili);
    }

    [Fact]
    public async Task TersTarihAraligiReddedilir()
    {
        var sonuc = await _servis.LogSatirlariAsync(new DateTime(2026, 12, 2), new DateTime(2026, 12, 1));
        Assert.False(sonuc.Basarili);
    }
}
