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
    public async Task BosCevapGelirse_HataVerir()
    {
        var gonderici = new SahteHttpGonderici(HttpStatusCode.OK, """{"candidates":[]}""");
        var gemini = new GeminiServisi(new HttpClient(gonderici), "test-anahtar");

        await Assert.ThrowsAsync<InvalidOperationException>(() => gemini.SorAsync("t", "m"));
    }
}
