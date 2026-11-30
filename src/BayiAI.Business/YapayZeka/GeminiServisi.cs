using System.Net.Http.Json;
using System.Text.Json.Nodes;
using BayiAI.Core.Interfaces;

namespace BayiAI.Business.YapayZeka;

// Google Gemini'ye bağlanan sınıf. IYapayZekaServisi arayüzünü uygular.
// Program geri kalanı Gemini'yi TANIMAZ, sadece arayüzü tanır. Yarın Claude veya OpenAI'ye geçmek istersek
// sadece bu sınıfın bir benzerini yazarız, diğer kodlara dokunmayız (arayüze göre programlama).
//
// Nasıl çalışır? İnternet üzerinden Gemini'nin adresine JSON gönderir, cevap olarak JSON alır (REST API).
public class GeminiServisi : IYapayZekaServisi
{
    // HttpClient: .NET'in internete istek atan sınıfı. Dışarıdan verilir, testte sahtesini verebilelim diye.
    private readonly HttpClient _http;
    private readonly string _apiAnahtari;
    private readonly string _model;

    // apiAnahtari: appsettings.json'daki "YapayZeka:ApiAnahtari". Asla koda veya GitHub'a yazılmaz.
    public GeminiServisi(HttpClient http, string apiAnahtari, string model = "gemini-2.5-flash")
    {
        _http = http;
        _apiAnahtari = apiAnahtari;
        _model = model;
    }

    // sistemTalimati: Yapay zekanın "rolü" ve kuralları (ör. "Sen bir finans asistanısın, Türkçe cevap ver").
    // kullaniciMesaji: Asıl soru ve veriler.
    // iptal: Kullanıcı beklemekten vazgeçerse isteği yarıda kesmek için.
    public async Task<string> SorAsync(string sistemTalimati, string kullaniciMesaji, CancellationToken iptal = default)
    {
        // Anahtar girilmemişse boşuna istek atma, ne yapılacağını söyle.
        if (string.IsNullOrWhiteSpace(_apiAnahtari) || _apiAnahtari.StartsWith("BURAYA"))
            throw new InvalidOperationException("Yapay zeka API anahtarı girilmemiş. appsettings.json dosyasına anahtarınızı yazın.");

        string adres = $"https://generativelanguage.googleapis.com/v1beta/models/{_model}:generateContent";

        // Gemini'nin beklediği JSON biçimi. "new { ... }": Adı olmayan (anonim) bir nesne. JSON'a aynen bu şekilde çevrilir:
        // { "system_instruction": { "parts": [ { "text": "..." } ] },
        //   "contents": [ { "role": "user", "parts": [ { "text": "..." } ] } ] }
        var govde = new
        {
            system_instruction = new { parts = new[] { new { text = sistemTalimati } } },
            contents = new[] { new { role = "user", parts = new[] { new { text = kullaniciMesaji } } } }
        };

        // using: İş bitince isteği ve cevabı bellekten temizle.
        using var istek = new HttpRequestMessage(HttpMethod.Post, adres) { Content = JsonContent.Create(govde) };
        // Anahtarı adrese (URL) değil, başlığa (header) koyuyoruz. Adresler log'lara yazılabilir, anahtar sızmasın.
        istek.Headers.Add("x-goog-api-key", _apiAnahtari);

        using var cevap = await _http.SendAsync(istek, iptal);
        string json = await cevap.Content.ReadAsStringAsync(iptal);

        // 200 dışında bir kod geldiyse (400 hatalı istek, 403 anahtar yanlış, 429 çok fazla istek...)
        if (!cevap.IsSuccessStatusCode)
            throw new InvalidOperationException(cevap.StatusCode switch
            {
                System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.Unauthorized => "Yapay zeka API anahtarı geçersiz.",
                System.Net.HttpStatusCode.TooManyRequests => "Yapay zekaya çok fazla istek gönderildi. Bir dakika sonra tekrar deneyin.",
                _ => $"Yapay zeka hata döndürdü (kod {(int)cevap.StatusCode})."
            });

        // Cevaptaki metni çıkar: candidates[0].content.parts[0].text
        // JsonNode: JSON'u sınıf yazmadan, ağaç gibi gezmemizi sağlar. ?. → Bir parça yoksa hata verme, null dön.
        // "as JsonArray" + FirstOrDefault: Liste boşsa [0] gibi hata fırlatmaz, null döner.
        string? metin;
        try
        {
            var aday = (JsonNode.Parse(json)?["candidates"] as JsonArray)?.FirstOrDefault();
            var parca = (aday?["content"]?["parts"] as JsonArray)?.FirstOrDefault();
            metin = parca?["text"]?.GetValue<string>();
        }
        catch (System.Text.Json.JsonException)
        {
            // Gelen cevap geçerli bir JSON değilse.
            throw new InvalidOperationException("Yapay zekadan anlaşılamayan bir cevap geldi.");
        }

        if (string.IsNullOrWhiteSpace(metin))
            throw new InvalidOperationException("Yapay zeka boş cevap döndürdü.");

        return metin.Trim();
    }
}
