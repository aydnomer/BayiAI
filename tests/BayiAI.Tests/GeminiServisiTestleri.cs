using System.Net;
using System.Text;
using BayiAI.Business.YapayZeka;

namespace BayiAI.Tests;

// SAHTE İNTERNET: HttpClient'ın arkasındaki "gönderici"yi taklit eder. İstek internete hiç çıkmaz.
// Gelen isteği kaydeder ve bizim belirlediğimiz cevabı döner.
public class SahteHttpGonderici : HttpMessageHandler
{
    private readonly HttpStatusCode _kod;
    private readonly string _cevapJson;

    public HttpRequestMessage? SonIstek { get; private set; }
    public string? SonGovde { get; private set; }
    public int IstekSayisi { get; private set; }

    public SahteHttpGonderici(HttpStatusCode kod, string cevapJson)
    {
        _kod = kod;
        _cevapJson = cevapJson;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        IstekSayisi++;
        SonIstek = request;
        SonGovde = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        return new HttpResponseMessage(_kod) { Content = new StringContent(_cevapJson, Encoding.UTF8, "application/json") };
    }
}

// SIRALI SAHTE İNTERNET: Her istekte istenen modele (adresten okunur) göre sıradaki cevabı döner.
// Böylece "önce 503, sonra 200" veya "ilk model hep 503, yedek model 200" gibi senaryoları kurabiliriz.
public class SiraliSahteGonderici : HttpMessageHandler
{
    // Model adı → o modele sırayla verilecek cevaplar. Liste bitince son cevap tekrar edilir.
    private readonly Dictionary<string, Queue<(HttpStatusCode Kod, string Json)>> _cevaplar = new();
    private readonly Dictionary<string, (HttpStatusCode Kod, string Json)> _sonCevaplar = new();

    // İstek atılan modellerin sırası (adresten çıkarılır).
    public List<string> IstenenModeller { get; } = [];

    public SiraliSahteGonderici Ekle(string model, HttpStatusCode kod, string json = "{}")
    {
        if (!_cevaplar.TryGetValue(model, out var kuyruk))
            _cevaplar[model] = kuyruk = new Queue<(HttpStatusCode, string)>();
        kuyruk.Enqueue((kod, json));
        return this;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        // Adres: .../models/{model}:generateContent
        string son = request.RequestUri!.AbsolutePath.Split('/').Last();
        string model = son.Split(':')[0];
        IstenenModeller.Add(model);

        (HttpStatusCode Kod, string Json) cevap;
        if (_cevaplar.TryGetValue(model, out var kuyruk) && kuyruk.Count > 0)
            _sonCevaplar[model] = cevap = kuyruk.Dequeue();
        else if (!_sonCevaplar.TryGetValue(model, out cevap))
            cevap = (HttpStatusCode.NotFound, "{}");   // Tanımlanmamış model: yok say

        return Task.FromResult(new HttpResponseMessage(cevap.Kod)
        {
            Content = new StringContent(cevap.Json, Encoding.UTF8, "application/json")
        });
    }
}

// İŞLEVLİ SAHTE İNTERNET: Her istekte verilen işlevi çalıştırır (ağ hatası fırlatmak gibi senaryolar için).
public class IslevliGonderici(Func<HttpResponseMessage> islev) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(islev());
}

// GeminiServisi testleri: Doğru adrese, doğru biçimde istek atıyor mu? Cevabı doğru okuyor mu?
public class GeminiServisiTestleri
{
    private const string BasariliCevap =
        """{"candidates":[{"content":{"role":"model","parts":[{"text":"  Merhaba, ben Gemini.  "}]}}]}""";

    [Fact]
    public async Task DogruAdreseAnahtarlaIstekAtar_CevapMetniniOkur()
    {
        var gonderici = new SahteHttpGonderici(HttpStatusCode.OK, BasariliCevap);
        var gemini = new GeminiServisi(new HttpClient(gonderici), "test-anahtar", "gemini-2.5-flash");

        string cevap = await gemini.SorAsync("Türkçe cevap ver.", "Merhaba");

        Assert.Equal("Merhaba, ben Gemini.", cevap);   // Baştaki ve sondaki boşluklar temizlenmiş
        Assert.Equal(HttpMethod.Post, gonderici.SonIstek!.Method);
        Assert.EndsWith("/models/gemini-2.5-flash:generateContent", gonderici.SonIstek.RequestUri!.AbsolutePath);
        Assert.Equal("test-anahtar", gonderici.SonIstek.Headers.GetValues("x-goog-api-key").Single());
        // Anahtar adreste (URL) OLMAMALI.
        Assert.DoesNotContain("test-anahtar", gonderici.SonIstek.RequestUri.ToString());
        Assert.Contains("system_instruction", gonderici.SonGovde);
        Assert.Contains("code_execution", gonderici.SonGovde);   // Hesapları kod çalıştırarak yapsın
        Assert.Contains("Merhaba", gonderici.SonGovde);
    }

    [Theory]
    [InlineData("")]
    [InlineData("BURAYA_KENDI_ANAHTARINIZI_YAZIN")]
    public async Task AnahtarGirilmemisse_IstekAtilmaz(string anahtar)
    {
        var gonderici = new SahteHttpGonderici(HttpStatusCode.OK, BasariliCevap);
        var gemini = new GeminiServisi(new HttpClient(gonderici), anahtar);

        var hata = await Assert.ThrowsAsync<InvalidOperationException>(() => gemini.SorAsync("t", "m"));

        Assert.Contains("anahtarı girilmemiş", hata.Message);
        Assert.Equal(0, gonderici.IstekSayisi);
    }

    [Fact]
    public async Task AnahtarYanlissa_AnlasilirHataVerir()
    {
        var gonderici = new SahteHttpGonderici(HttpStatusCode.Forbidden, """{"error":{"code":403}}""");
        var gemini = new GeminiServisi(new HttpClient(gonderici), "yanlis-anahtar");

        var hata = await Assert.ThrowsAsync<InvalidOperationException>(() => gemini.SorAsync("t", "m"));

        Assert.Equal("Yapay zeka API anahtarı geçersiz.", hata.Message);
    }

    [Fact]
    public async Task CevapParcalaraBolunmusse_HepsiBirlestirilir_DusunmeNotuAtlanir()
    {
        var gonderici = new SahteHttpGonderici(HttpStatusCode.OK,
            """{"candidates":[{"content":{"parts":[{"text":"düşünüyorum","thought":true},{"text":"Bay"},{"text":"inin borcu yok."}]}}]}""");
        var gemini = new GeminiServisi(new HttpClient(gonderici), "test-anahtar");

        Assert.Equal("Bayinin borcu yok.", await gemini.SorAsync("t", "m"));
    }

    [Fact]
    public async Task BosCevapGelirse_HataVerir()
    {
        var gonderici = new SahteHttpGonderici(HttpStatusCode.OK, """{"candidates":[]}""");
        var gemini = new GeminiServisi(new HttpClient(gonderici), "test-anahtar");

        await Assert.ThrowsAsync<InvalidOperationException>(() => gemini.SorAsync("t", "m"));
    }

    // ---------- Dayanıklılık (tekrar deneme ve yedek model) ----------

    private const string Ana = "ana-model";
    private const string Yedek1 = "yedek-1";
    private const string Yedek2 = "yedek-2";

    // Beklenen süreleri kaydeden, ama gerçekte hiç beklemeyen sahte bekleme.
    private readonly List<TimeSpan> _beklemeler = [];

    private GeminiServisi Olustur(SiraliSahteGonderici gonderici) =>
        new(new HttpClient(gonderici), "test-anahtar", Ana, [Yedek1, Yedek2],
            (sure, _) => { _beklemeler.Add(sure); return Task.CompletedTask; });

    [Fact]
    public async Task Once503SonraBasari_AyniModeldeBasariliOlur()
    {
        var gonderici = new SiraliSahteGonderici()
            .Ekle(Ana, HttpStatusCode.ServiceUnavailable)
            .Ekle(Ana, HttpStatusCode.OK, BasariliCevap);

        string cevap = await Olustur(gonderici).SorAsync("t", "m");

        Assert.Equal("Merhaba, ben Gemini.", cevap);
        Assert.Equal([Ana, Ana], gonderici.IstenenModeller);
        Assert.Equal([TimeSpan.FromSeconds(1)], _beklemeler);
    }

    [Fact]
    public async Task IlkModelHep503_YedekModelKullanilir()
    {
        var gonderici = new SiraliSahteGonderici()
            .Ekle(Ana, HttpStatusCode.ServiceUnavailable)
            .Ekle(Yedek1, HttpStatusCode.OK, BasariliCevap);

        string cevap = await Olustur(gonderici).SorAsync("t", "m");

        Assert.Equal("Merhaba, ben Gemini.", cevap);
        // Ana model 1 + 2 tekrar = 3 kez denenir, sonra yedeğe geçilir (model istek adresinden doğrulanır).
        Assert.Equal([Ana, Ana, Ana, Yedek1], gonderici.IstenenModeller);
        Assert.Equal([TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2)], _beklemeler);
    }

    [Fact]
    public async Task Model404_TekrarEtmedenSiradakiModeleGecer()
    {
        var gonderici = new SiraliSahteGonderici()
            .Ekle(Ana, HttpStatusCode.NotFound)
            .Ekle(Yedek1, HttpStatusCode.OK, BasariliCevap);

        string cevap = await Olustur(gonderici).SorAsync("t", "m");

        Assert.Equal("Merhaba, ben Gemini.", cevap);
        Assert.Equal([Ana, Yedek1], gonderici.IstenenModeller);
        Assert.Empty(_beklemeler);
    }

    [Fact]
    public async Task Anahtar403_TekrarYok_TekIstek()
    {
        var gonderici = new SiraliSahteGonderici().Ekle(Ana, HttpStatusCode.Forbidden);

        var hata = await Assert.ThrowsAsync<InvalidOperationException>(() => Olustur(gonderici).SorAsync("t", "m"));

        Assert.Equal("Yapay zeka API anahtarı geçersiz.", hata.Message);
        Assert.Equal([Ana], gonderici.IstenenModeller);
        Assert.Empty(_beklemeler);
    }

    [Fact]
    public async Task HataliIstek400_KodCalistirmaAraciOlmadanBirKezDahaDenenir_SonraDurur()
    {
        var gonderici = new SiraliSahteGonderici().Ekle(Ana, HttpStatusCode.BadRequest);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Olustur(gonderici).SorAsync("t", "m"));

        // İlk istek araçlı, ikincisi araçsız; yedek modellere geçilmez.
        Assert.Equal([Ana, Ana], gonderici.IstenenModeller);
    }

    [Fact]
    public async Task HepsiYogun503_DostuMesajVerir_HamKodGostermez()
    {
        var gonderici = new SiraliSahteGonderici()
            .Ekle(Ana, HttpStatusCode.ServiceUnavailable)
            .Ekle(Yedek1, HttpStatusCode.ServiceUnavailable)
            .Ekle(Yedek2, HttpStatusCode.ServiceUnavailable);

        var hata = await Assert.ThrowsAsync<InvalidOperationException>(() => Olustur(gonderici).SorAsync("t", "m"));

        Assert.Equal("Yapay zeka şu an çok yoğun. Lütfen biraz sonra tekrar deneyin.", hata.Message);
        Assert.DoesNotContain("503", hata.Message);
        Assert.Equal(9, gonderici.IstenenModeller.Count);   // 3 model × 3 deneme
    }

    [Fact]
    public async Task HepsiCokIstek429_MevcutMesajVerir()
    {
        var gonderici = new SiraliSahteGonderici()
            .Ekle(Ana, HttpStatusCode.TooManyRequests)
            .Ekle(Yedek1, HttpStatusCode.TooManyRequests)
            .Ekle(Yedek2, HttpStatusCode.TooManyRequests);

        var hata = await Assert.ThrowsAsync<InvalidOperationException>(() => Olustur(gonderici).SorAsync("t", "m"));

        Assert.Equal("Yapay zekaya çok fazla istek gönderildi. Bir dakika sonra tekrar deneyin.", hata.Message);
    }

    [Fact]
    public async Task HicModelYok404_ModelAdiMesajiVerir()
    {
        var gonderici = new SiraliSahteGonderici();   // Hiçbir model tanımlı değil → hepsi 404

        var hata = await Assert.ThrowsAsync<InvalidOperationException>(() => Olustur(gonderici).SorAsync("t", "m"));

        Assert.Equal("Yapay zeka modeli bulunamadı. Ayarlardaki model adını kontrol edin.", hata.Message);
        Assert.Equal([Ana, Yedek1, Yedek2], gonderici.IstenenModeller);
    }

    // ---------- Sesi yazıya çevirme ----------

    [Fact]
    public async Task SesiYaziyaCevir_GovdedeInlineDataVeWavVar_CevapMetneCevrilir()
    {
        var gonderici = new SahteHttpGonderici(HttpStatusCode.OK,
            """{"candidates":[{"content":{"parts":[{"text":"  Bu ay en çok hangi ürün sattı?  "}]}}]}""");
        var gemini = new GeminiServisi(new HttpClient(gonderici), "test-anahtar", "gemini-3.8-flash");
        byte[] ses = [1, 2, 3, 4, 5];

        string metin = await gemini.SesiYaziyaCevirAsync(ses);

        Assert.Equal("Bu ay en çok hangi ürün sattı?", metin);
        Assert.EndsWith("/models/gemini-3.8-flash:generateContent", gonderici.SonIstek!.RequestUri!.AbsolutePath);
        Assert.Equal("test-anahtar", gonderici.SonIstek.Headers.GetValues("x-goog-api-key").Single());

        // Gövde: talimat + inline_data (mime_type audio/wav, data = base64)
        using var json = System.Text.Json.JsonDocument.Parse(gonderici.SonGovde!);
        var parcalar = json.RootElement.GetProperty("contents")[0].GetProperty("parts");
        Assert.Equal(GeminiServisi.SesTalimati, parcalar[0].GetProperty("text").GetString());
        var inline = parcalar[1].GetProperty("inline_data");
        Assert.Equal("audio/wav", inline.GetProperty("mime_type").GetString());
        Assert.Equal(Convert.ToBase64String(ses), inline.GetProperty("data").GetString());
    }

    [Fact]
    public async Task SesiYaziyaCevir_IlkModelYogun_YedekModelKullanilir()
    {
        var gonderici = new SiraliSahteGonderici()
            .Ekle(Ana, HttpStatusCode.ServiceUnavailable)
            .Ekle(Yedek1, HttpStatusCode.OK, BasariliCevap);

        string metin = await Olustur(gonderici).SesiYaziyaCevirAsync([1, 2, 3]);

        Assert.Equal("Merhaba, ben Gemini.", metin);
        Assert.Equal([Ana, Ana, Ana, Yedek1], gonderici.IstenenModeller);
    }

    [Fact]
    public async Task SesiYaziyaCevir_BosSes_IstekAtilmaz()
    {
        var gonderici = new SahteHttpGonderici(HttpStatusCode.OK, BasariliCevap);
        var gemini = new GeminiServisi(new HttpClient(gonderici), "test-anahtar");

        await Assert.ThrowsAsync<InvalidOperationException>(() => gemini.SesiYaziyaCevirAsync([]));

        Assert.Equal(0, gonderici.IstekSayisi);
    }

    // ---------- Anahtar sorunları ve ağ hataları ----------

    [Theory]
    [InlineData(" abc-123 ", "abc-123")]            // Baş/son boşluk
    [InlineData("abc 123", "abc123")]           // Bölünmez boşluk (kopyalarken gelir)
    [InlineData("﻿abc​123\r\n", "abc123")] // BOM, sıfır genişlikli boşluk, satır sonu
    public void AnahtariTemizle_GorunmezKarakterleriSiler(string girdi, string beklenen)
    {
        Assert.Equal(beklenen, GeminiServisi.AnahtariTemizle(girdi));
    }

    [Fact]
    public async Task AnahtardaTurkceKarakterVarsa_IstekAtilmaz_AnlasilirMesaj()
    {
        var gonderici = new SahteHttpGonderici(HttpStatusCode.OK, BasariliCevap);
        var gemini = new GeminiServisi(new HttpClient(gonderici), "AIzaSyçok-yanlış");

        var hata = await Assert.ThrowsAsync<InvalidOperationException>(() => gemini.SorAsync("t", "m"));

        Assert.Equal(GeminiServisi.AnahtarKarakterMesaji, hata.Message);
        Assert.Equal(0, gonderici.IstekSayisi);
    }

    [Fact]
    public async Task BoslukluAnahtar_TemizlenipGonderilir()
    {
        var gonderici = new SahteHttpGonderici(HttpStatusCode.OK, BasariliCevap);
        var gemini = new GeminiServisi(new HttpClient(gonderici), "  test-anahtar \r\n");

        await gemini.SorAsync("t", "m");

        Assert.Equal("test-anahtar", gonderici.SonIstek!.Headers.GetValues("x-goog-api-key").Single());
    }

    [Fact]
    public async Task Google400AnahtarGecersiz_AnahtarMesajiVerir()
    {
        var gonderici = new SahteHttpGonderici(HttpStatusCode.BadRequest,
            """{"error":{"code":400,"message":"API key not valid. Please pass a valid API key.","status":"INVALID_ARGUMENT","details":[{"reason":"API_KEY_INVALID"}]}}""");
        var gemini = new GeminiServisi(new HttpClient(gonderici), "yanlis-anahtar");

        var hata = await Assert.ThrowsAsync<InvalidOperationException>(() => gemini.SorAsync("t", "m"));

        Assert.Equal("Yapay zeka API anahtarı geçersiz.", hata.Message);
        Assert.Equal(1, gonderici.IstekSayisi);
    }

    [Fact]
    public async Task GeciciAgHatasi_TekrarDenenir_SonraBasarili()
    {
        int sayac = 0;
        var gonderici = new IslevliGonderici(() =>
        {
            if (++sayac == 1) throw new HttpRequestException(HttpRequestError.ResponseEnded, "The response ended prematurely.");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(BasariliCevap, Encoding.UTF8, "application/json") };
        });

        string cevap = await Olustur2(gonderici).SorAsync("t", "m");

        Assert.Equal("Merhaba, ben Gemini.", cevap);
        Assert.Equal(2, sayac);
        Assert.Equal([TimeSpan.FromSeconds(1)], _beklemeler);
    }

    [Fact]
    public async Task AgHatasiSurerse_HttpRequestException_YukariIletilir()
    {
        int sayac = 0;
        var gonderici = new IslevliGonderici(() =>
        {
            sayac++;
            throw new HttpRequestException(HttpRequestError.ConnectionError, "Bağlantı reddedildi");
        });

        var hata = await Assert.ThrowsAsync<HttpRequestException>(() => Olustur2(gonderici).SorAsync("t", "m"));

        Assert.Equal(HttpRequestError.ConnectionError, hata.HttpRequestError);
        Assert.Equal(3, sayac);   // İlk deneme + 2 tekrar
    }

    private GeminiServisi Olustur2(HttpMessageHandler gonderici) =>
        new(new HttpClient(gonderici), "test-anahtar", Ana, [Yedek1, Yedek2],
            (sure, _) => { _beklemeler.Add(sure); return Task.CompletedTask; });

    [Fact]
    public void ModelListesi_AnaModelIlkte_TekrarlarCikarilir()
    {
        var gemini = new GeminiServisi(new HttpClient(new SiraliSahteGonderici()), "a", "gemini-3.6-flash");

        Assert.Equal(["gemini-3.6-flash", "gemini-3.5-flash-lite", "gemini-3.5-flash"], gemini.Modeller);
        Assert.Equal("gemini-3.6-flash", GeminiServisi.VarsayilanModel);
    }
}
