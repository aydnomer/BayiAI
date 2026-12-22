using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using BayiAI.Core.Interfaces;

namespace BayiAI.Business.YapayZeka;

// YEREL YAPAY ZEKA: Ollama ile bilgisayarda çalışan model (ör. qwen2.5:3b).
// Ollama, bilgisayara kurulan ücretsiz bir programdır; hazır modelleri yerelde çalıştırır ve
// http://localhost:11434 adresinden basit bir REST API sunar. İnternet ve API anahtarı gerekmez.
// Gemini'yle aynı arayüzü (IYapayZekaServisi) uygular: Programın geri kalanı farkı bilmez.
public class OllamaServisi : IYapayZekaServisi
{
    public const string VarsayilanAdres = "http://localhost:11434";
    public const string VarsayilanModel = "qwen2.5:3b";   // Türkçeyi iyi bilen, 4 GB ekran kartında da çalışan küçük model

    public const string CalismiyorMesaji = "Yerel yapay zeka (Ollama) çalışmıyor. Ollama uygulamasını açın.";
    public const string SesDesteklenmiyorMesaji = "Sesli soru için Gemini gerekli; soruyu yazarak sorabilirsiniz.";

    private readonly HttpClient _http;
    private readonly string _adres;
    private readonly string _model;

    // keep_alive: Model son sorudan sonra bellekte ne kadar beklesin? Ollama'nın varsayılanı 5 dakikadır;
    // süre dolunca model bellekten atılır ve sonraki soru modelin yeniden yüklenmesini (1 dakikayı bulabilir) bekler.
    public const string BellekteKalmaSuresi = "2h";

    // num_ctx: Modelin okuyabileceği metin uzunluğu. Varsayılanı küçük; satış verileri sığmayıp baştan kesilmesin.
    // Isıtma da aynı değeri kullanır, yoksa Ollama ilk soruda modeli yeniden yükler.
    private const int BaglamUzunlugu = 16384;

    // http: Zaman aşımı dışarıda ayarlanır (yerel model yavaş olabilir: ~180 sn önerilir).
    public OllamaServisi(HttpClient http, string? adres = null, string? model = null)
    {
        _http = http;
        _adres = (string.IsNullOrWhiteSpace(adres) ? VarsayilanAdres : adres.Trim()).TrimEnd('/');
        _model = string.IsNullOrWhiteSpace(model) ? VarsayilanModel : model.Trim();
    }

    public string Model => _model;
    public string SonKaynak => "Yerel model (Ollama)";

    // Ollama'nın sohbet uç noktası: POST /api/chat
    // { "model": "...", "stream": false, "messages": [ {role: system}, {role: user} ], "options": { "temperature": 0.2 } }
    // Cevap: { "message": { "role": "assistant", "content": "..." }, ... }
    // stream = false: Cevabı parça parça değil, tek seferde ister. temperature 0.2: Daha tutarlı, daha az "yaratıcı" cevap.
    public async Task<string> SorAsync(string sistemTalimati, string kullaniciMesaji, CancellationToken iptal = default)
    {
        var govde = new
        {
            model = _model,
            stream = false,
            keep_alive = BellekteKalmaSuresi,
            messages = new[]
            {
                new { role = "system", content = sistemTalimati },
                new { role = "user", content = kullaniciMesaji }
            },
            options = new { temperature = 0.2, num_ctx = BaglamUzunlugu }
        };

        HttpResponseMessage cevap;
        try
        {
            cevap = await _http.PostAsync($"{_adres}/api/chat", JsonContent.Create(govde), iptal);
        }
        catch (HttpRequestException ex)
        {
            // Bağlantı reddedildi: Ollama kurulu değil ya da açık değil.
            throw new InvalidOperationException(CalismiyorMesaji, ex);
        }

        using (cevap)
        {
            string json = await cevap.Content.ReadAsStringAsync(iptal);

            if (cevap.StatusCode == HttpStatusCode.NotFound)
                // Model indirilmemiş: Ollama "model 'qwen2.5:3b' not found" der.
                throw new InvalidOperationException(
                    $"Yerel yapay zeka modeli ({_model}) bulunamadı. PowerShell'de \"ollama pull {_model}\" komutunu çalıştırın.");

            if (!cevap.IsSuccessStatusCode)
                throw new InvalidOperationException($"Yerel yapay zeka hata döndürdü: {HataMetni(json) ?? ((int)cevap.StatusCode).ToString()}");

            string? metin;
            try
            {
                metin = JsonNode.Parse(json)?["message"]?["content"]?.GetValue<string>();
            }
            catch (System.Text.Json.JsonException)
            {
                throw new InvalidOperationException("Yerel yapay zekadan anlaşılamayan bir cevap geldi.");
            }

            if (string.IsNullOrWhiteSpace(metin))
                throw new InvalidOperationException("Yerel yapay zeka boş cevap döndürdü.");
            return metin.Trim();
        }
    }

    // ISITMA: Modeli soru sormadan belleğe yükler (Ollama, mesajsız istekte sadece modeli yükler).
    // Program açılırken arka planda çağrılır; böylece ilk soru modelin yüklenmesini beklemez.
    // Sadece hızlandırma içindir: Ollama kapalıysa veya hata olursa sessizce false döner, program etkilenmez.
    public async Task<bool> IsitAsync(CancellationToken iptal = default)
    {
        try
        {
            var govde = new { model = _model, keep_alive = BellekteKalmaSuresi, options = new { num_ctx = BaglamUzunlugu } };
            using var cevap = await _http.PostAsync($"{_adres}/api/generate", JsonContent.Create(govde), iptal);
            return cevap.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return false;
        }
    }

    // Ollama sesi yazıya çeviremez (sadece metin modeli).
    public Task<string> SesiYaziyaCevirAsync(byte[] ses, string mimeType = "audio/wav", CancellationToken iptal = default) =>
        throw new InvalidOperationException(SesDesteklenmiyorMesaji);

    // Ollama hata cevabı: { "error": "..." }
    private static string? HataMetni(string json)
    {
        try { return JsonNode.Parse(json)?["error"]?.GetValue<string>(); }
        catch (System.Text.Json.JsonException) { return null; }
    }
}
