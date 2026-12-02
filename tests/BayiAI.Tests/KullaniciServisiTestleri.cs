using BayiAI.Business.Guvenlik;
using BayiAI.Business.Servisler;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;

namespace BayiAI.Tests;

// KullaniciServisi testleri: ekleme, güncelleme, kendini kilitleme koruması ve şifre işlemleri.
public class KullaniciServisiTestleri
{
    private readonly SahteRepository<Kullanici> _kullanicilar = new();
    private readonly SahteRepository<IslemLog> _loglar = new();
    private readonly OturumBilgisi _oturum = new();
    private readonly SabitSaat _saat = new(new DateTime(2026, 11, 30, 10, 0, 0));
    private readonly KullaniciServisi _servis;

    // Oturum açan Admin (Id = 1). Şifresi: "Admin1234".
    private readonly Kullanici _admin;

    public KullaniciServisiTestleri()
    {
        _admin = TestYardimci.IdVer(new Kullanici { AdSoyad = "Yönetici", KullaniciAdi = "admin", Rol = KullaniciRolu.Admin }, 1);
        _admin.SifreAta(SifreHasher.Hashle("Admin1234"), sonrakiGiristeDegistirsin: false);
        _kullanicilar.Kayitlar.Add(_admin);
        _oturum.Baslat(_admin, _saat.GetUtcNow().DateTime);

        var log = new IslemLogServisi(_loglar, _oturum, _saat);
        _servis = new KullaniciServisi(_kullanicilar, log, _oturum, _saat);
    }

    // Oturumu başka rolde biriyle açar (yetki testleri için).
    private void GirisYap(Kullanici k) => _oturum.Baslat(k, _saat.GetUtcNow().DateTime);

    // ---------- EKLE ----------

    [Fact]
    public async Task KullaniciEklenir_AdKucukHarfeCevrilir_SifreHashlenir()
    {
        var sonuc = await _servis.EkleAsync("Ali Veli", "  Ali.Veli ", KullaniciRolu.Satis, "Gecici123");

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        var k = sonuc.Veri!;
        Assert.Equal("ali.veli", k.KullaniciAdi);
        // Şifre düz metin saklanmamalı, ama hash doğrulanabilmeli.
        Assert.NotEqual("Gecici123", k.SifreHash);
        Assert.True(SifreHasher.Dogrula("Gecici123", k.SifreHash));
        // İlk girişte şifre değiştirmesi istenmeli.
        Assert.True(k.SifreDegistirmeli);
        Assert.Single(_loglar.Kayitlar);
    }

    [Fact]
    public async Task AyniKullaniciAdi_BuyukKucukHarfFarkliOlsaBile_Eklenemez()
    {
        var sonuc = await _servis.EkleAsync("Başka Biri", "ADMIN", KullaniciRolu.Satis, "Gecici123");

        Assert.False(sonuc.Basarili);
        Assert.Single(_kullanicilar.Kayitlar);
    }

    [Theory]
    [InlineData("kisa1")]       // 8 karakterden kısa
    [InlineData("sadeceharf")]  // rakam yok
    [InlineData("12345678")]    // harf yok
    public async Task ZayifSifreyle_KullaniciEklenemez(string sifre)
    {
        var sonuc = await _servis.EkleAsync("Ali Veli", "ali", KullaniciRolu.Satis, sifre);

        Assert.False(sonuc.Basarili);
        Assert.Single(_kullanicilar.Kayitlar);
    }

    [Fact]
    public async Task BoslukluKullaniciAdi_Eklenemez()
    {
        var sonuc = await _servis.EkleAsync("Ali Veli", "ali veli", KullaniciRolu.Satis, "Gecici123");

        Assert.False(sonuc.Basarili);
    }

    [Fact]
    public async Task SatisKullanicisi_KullaniciEkleyemez()
    {
        GirisYap(TestYardimci.IdVer(new Kullanici { AdSoyad = "Satışçı", KullaniciAdi = "satis", Rol = KullaniciRolu.Satis }, 2));

        var sonuc = await _servis.EkleAsync("Ali Veli", "ali", KullaniciRolu.Satis, "Gecici123");

        Assert.False(sonuc.Basarili);
        Assert.Contains("yetki", sonuc.Mesaj);
    }

    // ---------- GÜNCELLE ----------

    [Fact]
    public async Task Admin_KendiniPasifYapamaz()
    {
        var sonuc = await _servis.GuncelleAsync(_admin.Id, "Yönetici", KullaniciRolu.Admin, aktifMi: false);

        Assert.False(sonuc.Basarili);
        Assert.True(_admin.AktifMi);
    }

    [Fact]
    public async Task Admin_KendiAdminRolunuKaldiramaz()
    {
        var sonuc = await _servis.GuncelleAsync(_admin.Id, "Yönetici", KullaniciRolu.Muhasebe, aktifMi: true);

        Assert.False(sonuc.Basarili);
        Assert.Equal(KullaniciRolu.Admin, _admin.Rol);
    }

    [Fact]
    public async Task SonAktifAdmin_PasifYapilamaz()
    {
        // Senaryo: İki admin var ama "ikinci" PASİF. Aktif tek admin _admin.
        // "ikinci" oturum açıp _admin'i pasif yapmaya çalışırsa sistemde aktif admin kalmaz → engellenmeli.
        var ikinci = TestYardimci.IdVer(new Kullanici { AdSoyad = "İkinci", KullaniciAdi = "ikinci", Rol = KullaniciRolu.Admin, AktifMi = false }, 2);
        _kullanicilar.Kayitlar.Add(ikinci);
        GirisYap(ikinci);

        var sonuc = await _servis.GuncelleAsync(_admin.Id, "Yönetici", KullaniciRolu.Admin, aktifMi: false);

        Assert.False(sonuc.Basarili);
        Assert.Contains("en az bir aktif Admin", sonuc.Mesaj);
        Assert.True(_admin.AktifMi);
    }

    [Fact]
    public async Task BaskaAktifAdminVarsa_AdminPasifYapilabilir()
    {
        var ikinci = TestYardimci.IdVer(new Kullanici { AdSoyad = "İkinci", KullaniciAdi = "ikinci", Rol = KullaniciRolu.Admin }, 2);
        _kullanicilar.Kayitlar.Add(ikinci);

        var sonuc = await _servis.GuncelleAsync(ikinci.Id, "İkinci", KullaniciRolu.Admin, aktifMi: false);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.False(ikinci.AktifMi);
        Assert.Single(_loglar.Kayitlar);
    }

    [Fact]
    public async Task BaskaKullanicininRoluDegistirilebilir()
    {
        var eklenen = (await _servis.EkleAsync("Ali Veli", "ali", KullaniciRolu.Satis, "Gecici123")).Veri!;

        var sonuc = await _servis.GuncelleAsync(eklenen.Id, "Ali Veli", KullaniciRolu.Depo, aktifMi: true);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal(KullaniciRolu.Depo, eklenen.Rol);
    }

    // ---------- ŞİFRE ----------

    [Fact]
    public async Task SifreSifirlama_KilidiAcar_DegistirmeZorunluOlur()
    {
        var k = TestYardimci.IdVer(new Kullanici { AdSoyad = "Ali", KullaniciAdi = "ali", Rol = KullaniciRolu.Satis }, 2);
        // 5 hatalı giriş → hesap kilitlenir.
        for (int i = 0; i < Kullanici.MaksHataliGiris; i++) k.HataliGirisKaydet(_saat.GetUtcNow().DateTime);
        _kullanicilar.Kayitlar.Add(k);
        Assert.True(k.KilitliMi(_saat.GetUtcNow().DateTime));

        var sonuc = await _servis.SifreSifirlaAsync(k.Id, "YeniSifre1");

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.False(k.KilitliMi(_saat.GetUtcNow().DateTime));
        Assert.True(k.SifreDegistirmeli);
        Assert.True(SifreHasher.Dogrula("YeniSifre1", k.SifreHash));
    }

    [Fact]
    public async Task KendiSifresiniDegistirir_EskiSifreDogruysa()
    {
        var sonuc = await _servis.SifreDegistirAsync("Admin1234", "YeniSifre99");

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.True(SifreHasher.Dogrula("YeniSifre99", _admin.SifreHash));
        Assert.False(_admin.SifreDegistirmeli);
    }

    [Fact]
    public async Task EskiSifreYanlissa_SifreDegismez()
    {
        string eskiHash = _admin.SifreHash;

        var sonuc = await _servis.SifreDegistirAsync("YanlisSifre1", "YeniSifre99");

        Assert.False(sonuc.Basarili);
        Assert.Equal(eskiHash, _admin.SifreHash);
    }

    [Fact]
    public async Task YeniSifreEskisiyleAyniysa_Reddedilir()
    {
        var sonuc = await _servis.SifreDegistirAsync("Admin1234", "Admin1234");

        Assert.False(sonuc.Basarili);
    }

    [Fact]
    public async Task SatisKullanicisi_KendiSifresiniDegistirebilir()
    {
        // Şifre değiştirmek için yetki gerekmez: Herkes kendi şifresini değiştirebilir.
        var satis = TestYardimci.IdVer(new Kullanici { AdSoyad = "Satışçı", KullaniciAdi = "satis", Rol = KullaniciRolu.Satis }, 2);
        satis.SifreAta(SifreHasher.Hashle("Satis1234"), sonrakiGiristeDegistirsin: true);
        _kullanicilar.Kayitlar.Add(satis);
        GirisYap(satis);

        var sonuc = await _servis.SifreDegistirAsync("Satis1234", "Satis5678");

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.False(satis.SifreDegistirmeli);
    }

    // ---------- İLETİŞİM BİLGİLERİ ----------

    [Fact]
    public async Task Eposta_KucukHarfeCevrilir_TelefonKirpilir()
    {
        var sonuc = await _servis.EkleAsync("Ayşe Kaya", "ayse", KullaniciRolu.Muhasebe, "Gecici123",
                                            eposta: " Ayse.Kaya@Firma.com ", telefon: " 0532 111 22 33 ");

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal("ayse.kaya@firma.com", sonuc.Veri!.Eposta);
        Assert.Equal("0532 111 22 33", sonuc.Veri.Telefon);
    }

    [Theory]
    [InlineData("yanlis-adres", null)]
    [InlineData(null, "123")]
    public async Task HataliEpostaVeyaTelefon_Reddedilir(string? eposta, string? telefon)
    {
        var sonuc = await _servis.EkleAsync("Ayşe Kaya", "ayse", KullaniciRolu.Muhasebe, "Gecici123", eposta, telefon);

        Assert.False(sonuc.Basarili);
        Assert.Single(_kullanicilar.Kayitlar);   // Sadece admin
    }

    [Fact]
    public async Task Guncelle_EpostaVerilmezseEskisiKorunur_BosVerilirseSilinir()
    {
        var k = (await _servis.EkleAsync("Ayşe Kaya", "ayse", KullaniciRolu.Muhasebe, "Gecici123", "ayse@firma.com", "05321112233")).Veri!;

        await _servis.GuncelleAsync(k.Id, "Ayşe Kaya", KullaniciRolu.Muhasebe, true);
        Assert.Equal("ayse@firma.com", k.Eposta);

        await _servis.GuncelleAsync(k.Id, "Ayşe Kaya", KullaniciRolu.Muhasebe, true, eposta: "", telefon: "");
        Assert.Null(k.Eposta);
        Assert.Null(k.Telefon);
    }
}
