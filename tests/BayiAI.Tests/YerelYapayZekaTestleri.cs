using System.Net;
using System.Text.Json;
using BayiAI.Business.YapayZeka;

namespace BayiAI.Tests;

// Yerel yapay zeka (Ollama) ve yedekli servis testleri. Gerçek Ollama gerekmez: Sahte HttpMessageHandler kullanılır.
public class YerelYapayZekaTestleri
{
    private const string OllamaCevabi =
        """{"model":"qwen2.5:3b","message":{"role":"assistant","content":"  Bu ay en çok Su 5 L sattı.  "},"done":true}""";

    // ---------- OllamaServisi ----------

    [Fact]
    public async Task Ollama_DogruAdreseDogruGovdeyiGonderir_CevabiOkur()
    {
        var gonderici = new SahteHttpGonderici(HttpStatusCode.OK, OllamaCevabi);
        var ollama = new OllamaServisi(new HttpClient(gonderici));

        string cevap = await ollama.SorAsync("Türkçe cevap ver.", "Bu ay en çok ne sattı?");

        Assert.Equal("Bu ay en çok Su 5 L sattı.", cevap);
        Assert.Equal("http://localhost:11434/api/chat", gonderici.SonIstek!.RequestUri!.ToString());

        using var json = JsonDocument.Parse(gonderici.SonGovde!);
        var kok = json.RootElement;
        Assert.Equal("qwen2.5:3b", kok.GetProperty("model").GetString());
        Assert.False(kok.GetProperty("stream").GetBoolean());
        var mesajlar = kok.GetProperty("messages");
        Assert.Equal("system", mesajlar[0].GetProperty("role").GetString());
        Assert.Equal("Türkçe cevap ver.", mesajlar[0].GetProperty("content").GetString());
        Assert.Equal("user", mesajlar[1].GetProperty("role").GetString());
        Assert.Equal(0.2, kok.GetProperty("options").GetProperty("temperature").GetDouble());
    }

    [Fact]
    public async Task Ollama_AyardakiAdresVeModelKullanilir()
    {
        var gonderici = new SahteHttpGonderici(HttpStatusCode.OK, OllamaCevabi);
        var ollama = new OllamaServisi(new HttpClient(gonderici), "http://192.168.1.10:11434/", "qwen2.5:7b");

        await ollama.SorAsync("t", "m");

        Assert.Equal("http://192.168.1.10:11434/api/chat", gonderici.SonIstek!.RequestUri!.ToString());
        Assert.Contains("qwen2.5:7b", gonderici.SonGovde);
    }

    [Fact]
    public async Task Ollama_Kapaliysa_AnlasilirMesaj()
    {
        var gonderici = new IslevliGonderici(() =>
            throw new HttpRequestException(HttpRequestError.ConnectionError, "Hedef makine bağlantıyı reddetti."));
        var ollama = new OllamaServisi(new HttpClient(gonderici));

        var hata = await Assert.ThrowsAsync<InvalidOperationException>(() => ollama.SorAsync("t", "m"));

        Assert.Equal(OllamaServisi.CalismiyorMesaji, hata.Message);
        Assert.IsType<HttpRequestException>(hata.InnerException);   // Teknik ayrıntı kayda yazılabilsin
    }

    [Fact]
    public async Task Ollama_ModelIndirilmemisse_PullKomutunuSoyler()
    {
        var gonderici = new SahteHttpGonderici(HttpStatusCode.NotFound, """{"error":"model 'qwen2.5:3b' not found"}""");
        var ollama = new OllamaServisi(new HttpClient(gonderici));

        var hata = await Assert.ThrowsAsync<InvalidOperationException>(() => ollama.SorAsync("t", "m"));

        Assert.Contains("ollama pull qwen2.5:3b", hata.Message);
    }

    [Fact]
    public async Task Ollama_Isitma_ModeliBellekteTutmayiIster()
    {
        var gonderici = new SahteHttpGonderici(HttpStatusCode.OK, "{}");
        var ollama = new OllamaServisi(new HttpClient(gonderici));

        Assert.True(await ollama.IsitAsync());
        Assert.Equal("http://localhost:11434/api/generate", gonderici.SonIstek!.RequestUri!.ToString());
        Assert.Contains("keep_alive", gonderici.SonGovde);
    }

    [Fact]
    public async Task Ollama_Kapaliysa_IsitmaHataFirlatmaz()
    {
        var ollama = new OllamaServisi(new HttpClient(new IslevliGonderici(() => throw new HttpRequestException("kapalı"))));

        Assert.False(await ollama.IsitAsync());
    }

    [Fact]
    public async Task Ollama_SesiYaziyaCeviremez()
    {
        var ollama = new OllamaServisi(new HttpClient(new SahteHttpGonderici(HttpStatusCode.OK, OllamaCevabi)));

        var hata = await Assert.ThrowsAsync<InvalidOperationException>(() => ollama.SesiYaziyaCevirAsync([1, 2, 3]));

        Assert.Equal(OllamaServisi.SesDesteklenmiyorMesaji, hata.Message);
    }

    // ---------- YedekliYapayZekaServisi ----------

    [Fact]
    public async Task Yedekli_GeminiCalisirsa_OllamaDenenmez()
    {
        var gemini = new SahteYapayZeka { Cevap = "Gemini cevabı", SonKaynak = "Gemini" };
        var ollama = new SahteYapayZeka { Cevap = "Yerel cevap", SonKaynak = "Yerel model (Ollama)" };
        var servis = new YedekliYapayZekaServisi(gemini, ollama);

        string cevap = await servis.SorAsync("t", "m");

        Assert.Equal("Gemini cevabı", cevap);
        Assert.Equal("Gemini", servis.SonKaynak);
        Assert.Equal(0, ollama.SoruSayisi);
    }

    [Theory]
    [MemberData(nameof(GeminiHatalari))]
    public async Task Yedekli_GeminiHataVerirse_OllamayaGecer(Exception geminiHatasi)
    {
        var gemini = new SahteYapayZeka { FirlatilacakHata = geminiHatasi, SonKaynak = "Gemini" };
        var ollama = new SahteYapayZeka { Cevap = "Yerel cevap", SonKaynak = "Yerel model (Ollama)" };
        var servis = new YedekliYapayZekaServisi(gemini, ollama);

        string cevap = await servis.SorAsync("t", "m");

        Assert.Equal("Yerel cevap", cevap);
        Assert.StartsWith("Yerel model (Ollama) (neden: Gemini - ", servis.SonKaynak);
        Assert.Equal(1, ollama.SoruSayisi);
    }

    public static TheoryData<Exception> GeminiHatalari() => new()
    {
        new InvalidOperationException("Yapay zeka API anahtarı geçersiz."),
        new HttpRequestException(HttpRequestError.ConnectionError, "bağlantı yok"),
        new TaskCanceledException("zaman aşımı"),
    };

    [Fact]
    public async Task Yedekli_IkisiDeHataVerirse_IkiNedenDeSoylenir()
    {
        var gemini = new SahteYapayZeka { FirlatilacakHata = new InvalidOperationException("Yapay zeka API anahtarı geçersiz."), SonKaynak = "Gemini" };
        var ollama = new SahteYapayZeka { FirlatilacakHata = new InvalidOperationException(OllamaServisi.CalismiyorMesaji), SonKaynak = "Yerel model (Ollama)" };
        var servis = new YedekliYapayZekaServisi(gemini, ollama);

        var hata = await Assert.ThrowsAsync<InvalidOperationException>(() => servis.SorAsync("t", "m"));

        Assert.Contains("Gemini: Yapay zeka API anahtarı geçersiz.", hata.Message);
        Assert.Contains("Yerel model (Ollama): " + OllamaServisi.CalismiyorMesaji, hata.Message);
    }

    [Fact]
    public async Task Yedekli_SesGeminiyleYapilir_OlmazsaYaziylaSorOnerilir()
    {
        var gemini = new SahteYapayZeka { FirlatilacakHata = new InvalidOperationException("Yapay zeka API anahtarı geçersiz."), SonKaynak = "Gemini" };
        var ollama = new SahteYapayZeka { SonKaynak = "Yerel model (Ollama)" };
        var servis = new YedekliYapayZekaServisi(gemini, ollama);

        var hata = await Assert.ThrowsAsync<InvalidOperationException>(() => servis.SesiYaziyaCevirAsync([1, 2, 3]));

        Assert.StartsWith(OllamaServisi.SesDesteklenmiyorMesaji, hata.Message);
        Assert.Equal(0, ollama.SesSayisi);   // Ses yerel modele hiç gönderilmez
    }

    [Fact]
    public async Task Yedekli_KullaniciIptalEderse_YedegeGecilmez()
    {
        using var iptal = new CancellationTokenSource();
        iptal.Cancel();
        var gemini = new SahteYapayZeka { FirlatilacakHata = new TaskCanceledException(), SonKaynak = "Gemini" };
        var ollama = new SahteYapayZeka { SonKaynak = "Yerel model (Ollama)" };
        var servis = new YedekliYapayZekaServisi(gemini, ollama);

        await Assert.ThrowsAsync<TaskCanceledException>(() => servis.SorAsync("t", "m", iptal.Token));

        Assert.Equal(0, ollama.SoruSayisi);
    }
}
