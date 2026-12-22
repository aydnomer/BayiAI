using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using BayiAI.Core.Interfaces;

namespace BayiAI.Business.YapayZeka;

// Google Gemini'ye bağlanan sınıf. IYapayZekaServisi arayüzünü uygular.
// Program geri kalanı Gemini'yi TANIMAZ, sadece arayüzü tanır. Yarın Claude veya OpenAI'ye geçmek istersek
// sadece bu sınıfın bir benzerini yazarız, diğer kodlara dokunmayız (arayüze göre programlama).
//
// Nasıl çalışır? İnternet üzerinden Gemini'nin adresine JSON gönderir, cevap olarak JSON alır (REST API).
//
// DAYANIKLILIK: Gemini bazen "çok yoğunum" (503) veya "çok fazla istek" (429) der. Bu durumda hemen pes etmeyiz:
//   1) Aynı modeli kısa beklemelerle (1 sn, 2 sn) en fazla 2 kez daha deneriz.
//   2) Yine olmazsa sıradaki YEDEK modele geçeriz (ör. ana model yoğunsa daha hafif bir model).
//   3) Hepsi başarısız olursa kullanıcıya ham kod yerine anlaşılır bir Türkçe mesaj gösteririz.
public class GeminiServisi : IYapayZekaServisi
{
    // appsettings'te model yazılmamışsa kullanılacak model.
    public const string VarsayilanModel = "gemini-3.6-flash";

    // appsettings'te "YapayZeka:YedekModeller" yoksa kullanılacak yedekler (sırayla denenir).
    public static readonly IReadOnlyList<string> VarsayilanYedekModeller = ["gemini-3.5-flash-lite", "gemini-3.5-flash"];

    // Aynı modelde en fazla kaç kez TEKRAR denenecek (ilk deneme hariç) ve her tekrardan önce ne kadar beklenecek.
    private static readonly TimeSpan[] TekrarBeklemeleri = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2)];

    private const string YogunMesaji = "Yapay zeka şu an çok yoğun. Lütfen biraz sonra tekrar deneyin.";
    private const string CokIstekMesaji = "Yapay zekaya çok fazla istek gönderildi. Bir dakika sonra tekrar deneyin.";
    private const string ModelYokMesaji = "Yapay zeka modeli bulunamadı. Ayarlardaki model adını kontrol edin.";
    private const string AnahtarGecersizMesaji = "Yapay zeka API anahtarı geçersiz.";
    private const string HataliIstekMesaji = "Yapay zekaya gönderilen istek hatalı. Lütfen sorunuzu değiştirip tekrar deneyin.";
    private const string AnahtarGirilmemisMesaji = "Yapay zeka API anahtarı girilmemiş. appsettings.json dosyasına anahtarınızı yazın.";
    public const string AnahtarKarakterMesaji =
        "Yapay zeka API anahtarında geçersiz bir karakter var (Türkçe harf veya kopyalarken araya giren özel bir karakter olabilir). " +
        "appsettings.json dosyasındaki anahtarı silip Google AI Studio'dan yeniden kopyalayıp yapıştırın.";

    // HttpClient: .NET'in internete istek atan sınıfı. Dışarıdan verilir, testte sahtesini verebilelim diye.
    private readonly HttpClient _http;
    private readonly string _apiAnahtari;
    // Denenecek modeller: önce ana model, sonra yedekler. Aynı isim iki kez yazılmışsa bir kez denenir.
    private readonly IReadOnlyList<string> _modeller;
    // Bekleme işlemi dışarıdan verilebilir: testlerde gerçekten saniyelerce beklememek için "hiç bekleme" verilir.
    private readonly Func<TimeSpan, CancellationToken, Task> _bekle;

    // apiAnahtari: appsettings.json'daki "YapayZeka:ApiAnahtari". Asla koda veya GitHub'a yazılmaz.
    // yedekModeller: null ise varsayılan yedekler kullanılır. Boş liste verilirse yedek kullanılmaz.
    // bekle: null ise gerçek bekleme (Task.Delay) kullanılır.
    public GeminiServisi(HttpClient http, string apiAnahtari, string model = VarsayilanModel,
        IEnumerable<string>? yedekModeller = null, Func<TimeSpan, CancellationToken, Task>? bekle = null)
    {
        _http = http;
        _apiAnahtari = AnahtariTemizle(apiAnahtari);
        _modeller = new[] { string.IsNullOrWhiteSpace(model) ? VarsayilanModel : model }
            .Concat(yedekModeller ?? VarsayilanYedekModeller)
            .Where(m => !string.IsNullOrWhiteSpace(m))
            .Select(m => m.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        _bekle = bekle ?? ((sure, iptal) => Task.Delay(sure, iptal));
    }

    // Denenecek model sırası (bilgi amaçlı, testlerde de işe yarar).
    public IReadOnlyList<string> Modeller => _modeller;

    // Anahtarı kopyalarken araya girebilen boşlukları ve görünmez karakterleri siler:
    // normal/bölünmez boşluk, satır sonu, sekme, sıfır genişlikli karakterler (U+200B..U+200D), BOM (U+FEFF).
    // Neden? Bu karakterler istek başlığına (x-goog-api-key) girince .NET isteği hiç göndermez ve
    // "bağlanılamadı" türünden yanıltıcı bir hata (HttpRequestException) verir.
    public static string AnahtariTemizle(string? anahtar) =>
        new string((anahtar ?? "").Where(c => !char.IsWhiteSpace(c) && c is not ('​' or '‌' or '‍' or '﻿')).ToArray());

    // Anahtar kullanılabilir mi? Değilse kullanıcıya gösterilecek mesajla hata fırlatır.
    private void AnahtariDogrula()
    {
        if (string.IsNullOrWhiteSpace(_apiAnahtari) || _apiAnahtari.StartsWith("BURAYA"))
            throw new InvalidOperationException(AnahtarGirilmemisMesaji);
        // Google anahtarları sadece İngilizce harf, rakam, "-" ve "_" içerir. Türkçe harf veya özel karakter varsa
        // istek başlığa yazılamaz: Göndermeden önce anlaşılır bir mesajla durduruyoruz.
        if (_apiAnahtari.Any(c => c > 127 || char.IsControl(c)))
            throw new InvalidOperationException(AnahtarKarakterMesaji);
    }

    // Ekranda "cevap nereden geldi" bilgisi.
    public string SonKaynak => "Gemini";

    // sistemTalimati: Yapay zekanın "rolü" ve kuralları (ör. "Sen bir finans asistanısın, Türkçe cevap ver").
    // kullaniciMesaji: Asıl soru ve veriler.
    // iptal: Kullanıcı beklemekten vazgeçerse isteği yarıda kesmek için.
    public async Task<string> SorAsync(string sistemTalimati, string kullaniciMesaji, CancellationToken iptal = default)
    {
        // Anahtar girilmemiş veya bozuksa boşuna istek atma, ne yapılacağını söyle.
        AnahtariDogrula();

        // Gemini'nin beklediği JSON biçimi. "new { ... }": Adı olmayan (anonim) bir nesne. JSON'a aynen bu şekilde çevrilir:
        // { "system_instruction": { "parts": [ { "text": "..." } ] },
        //   "contents": [ { "role": "user", "parts": [ { "text": "..." } ] } ] }
        // generationConfig.thinkingConfig.thinkingBudget = 0: Modelin uzun "düşünme" aşamasını kapatır, cevap 2-3 kat hızlı gelir.
        // (Bu sorular veriyi özetleme işi; derin akıl yürütme gerekmiyor.) Hafif ("lite") modeller bu ayarı kabul etmez, onlara gönderilmez.
        var govde = new JsonObject
        {
            ["system_instruction"] = new JsonObject { ["parts"] = new JsonArray(new JsonObject { ["text"] = sistemTalimati }) },
            ["contents"] = new JsonArray(new JsonObject
            {
                ["role"] = "user",
                ["parts"] = new JsonArray(new JsonObject { ["text"] = kullaniciMesaji })
            }),
            // Kod çalıştırma: Gemini hesabı kafadan değil, Google tarafında küçük bir program çalıştırarak yapar; sonuç hatasız olur.
            ["tools"] = new JsonArray(new JsonObject { ["code_execution"] = new JsonObject() }),
            ["generationConfig"] = new JsonObject { ["thinkingConfig"] = new JsonObject { ["thinkingBudget"] = 0 } }
        };

        return await DayanikliGonderAsync(govde, iptal);
    }

    // Ses kaydını yazıya çevirmek için verilen talimat.
    public const string SesTalimati = "Bu ses kaydını Türkçe olarak aynen yazıya dök, sadece metni döndür.";

    // Sesi yazıya çevirir. Ses, JSON'un içine base64 metni olarak gömülür ("inline_data").
    // Base64: İkili (byte) veriyi sadece harf/rakamlardan oluşan metne çevirme yöntemi. JSON ikili veri taşıyamaz.
    // Tekrar deneme ve yedek model mantığı SorAsync ile aynıdır.
    public async Task<string> SesiYaziyaCevirAsync(byte[] ses, string mimeType = "audio/wav", CancellationToken iptal = default)
    {
        AnahtariDogrula();
        if (ses is null || ses.Length == 0)
            throw new InvalidOperationException("Ses kaydı boş.");

        // { "contents": [ { "role": "user", "parts": [ { "text": "..." },
        //                                             { "inline_data": { "mime_type": "audio/wav", "data": "<base64>" } } ] } ] }
        // İki farklı şekilli parça aynı dizide olduğu için "object" dizisi kullanıyoruz.
        var govde = new
        {
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new object[]
                    {
                        new { text = SesTalimati },
                        new { inline_data = new { mime_type = mimeType, data = Convert.ToBase64String(ses) } }
                    }
                }
            }
        };

        return await DayanikliGonderAsync(govde, iptal);
    }

    // Asıl gönderme işi: Modelleri sırayla dener, geçici hatalarda bekleyip tekrar dener.
    private async Task<string> DayanikliGonderAsync(object govde, CancellationToken iptal)
    {
        // Son alınan hata kodu: hepsi başarısız olursa kullanıcıya hangi mesajı göstereceğimizi belirler.
        HttpStatusCode sonHata = HttpStatusCode.ServiceUnavailable;

        foreach (string model in _modeller)
        {
            // deneme 0 = ilk deneme, 1 ve 2 = tekrarlar.
            for (int deneme = 0; ; deneme++)
            {
                HttpStatusCode kod;
                string json;
                try
                {
                    (kod, json) = await IstekGonderAsync(model, govde, iptal);
                }
                catch (HttpRequestException) when (deneme < TekrarBeklemeleri.Length && !iptal.IsCancellationRequested)
                {
                    // Bağlantı kopması / sunucunun bağlantıyı kapatması gibi geçici ağ hataları: Biraz bekleyip tekrar dene.
                    // Tekrarlar da başarısız olursa hata yukarı iletilir (asistan anlaşılır bir mesaja çevirir ve kaydeder).
                    await _bekle(TekrarBeklemeleri[deneme], iptal);
                    continue;
                }

                // 2xx: Başarılı, cevabı oku ve dön.
                if ((int)kod is >= 200 and < 300)
                    return CevaptanMetniAl(json);

                sonHata = kod;

                // Anahtar hatası (401/403) veya hatalı istek (400): Tekrar denemek veya model değiştirmek işe yaramaz.
                if (kod is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                    throw new InvalidOperationException(AnahtarGecersizMesaji);
                if (kod == HttpStatusCode.BadRequest)
                {
                    // Google geçersiz anahtar için 403 değil 400 döner ("API_KEY_INVALID"): Kullanıcıya doğru nedeni söyle.
                    bool anahtarGecersiz = json.Contains("API_KEY_INVALID", StringComparison.OrdinalIgnoreCase)
                                           || json.Contains("API key not valid", StringComparison.OrdinalIgnoreCase);
                    // Model kod çalıştırmayı desteklemiyorsa istek 400 döner: Aracı çıkarıp aynı modele bir kez daha sor.
                    if (!anahtarGecersiz && govde is JsonObject aracli && aracli.ContainsKey("tools"))
                    {
                        var aracsiz = (JsonObject)aracli.DeepClone();
                        aracsiz.Remove("tools");
                        govde = aracsiz;
                        continue;
                    }
                    throw new InvalidOperationException(anahtarGecersiz ? AnahtarGecersizMesaji : HataliIstekMesaji);
                }

                // Geçici hatalar (503 yoğun, 429 çok istek, 500 sunucu hatası): Biraz bekleyip aynı modeli tekrar dene.
                bool geciciHata = kod is HttpStatusCode.ServiceUnavailable or HttpStatusCode.TooManyRequests
                    or HttpStatusCode.InternalServerError;
                if (geciciHata && deneme < TekrarBeklemeleri.Length)
                {
                    await _bekle(TekrarBeklemeleri[deneme], iptal);
                    continue;
                }

                // 404 (model yok), tekrarları biten geçici hata veya bilinmeyen başka bir kod: sıradaki modele geç.
                break;
            }
        }

        // Hiçbir model cevap veremedi: ham kod yerine anlaşılır mesaj göster (son alınan hataya göre).
        throw new InvalidOperationException(sonHata switch
        {
            HttpStatusCode.TooManyRequests => CokIstekMesaji,
            HttpStatusCode.NotFound => ModelYokMesaji,
            _ => YogunMesaji
        });
    }

    // Tek bir modele tek bir istek atar; durum kodunu ve gelen metni döner.
    // Not: Aynı HttpRequestMessage iki kez gönderilemez, bu yüzden her denemede yenisi oluşturulur.
    private async Task<(HttpStatusCode Kod, string Json)> IstekGonderAsync(string model, object govde, CancellationToken iptal)
    {
        string adres = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent";

        // using: İş bitince isteği ve cevabı bellekten temizle.
        // Hafif modeller thinkingConfig'i reddeder (400): onlar için ayarı çıkar.
        if (govde is JsonObject jo && model.Contains("lite", StringComparison.OrdinalIgnoreCase) && jo.ContainsKey("generationConfig"))
        {
            var kopya = (JsonObject)jo.DeepClone();
            kopya.Remove("generationConfig");
            govde = kopya;
        }
        using var istek = new HttpRequestMessage(HttpMethod.Post, adres) { Content = JsonContent.Create(govde) };
        // Anahtarı adrese (URL) değil, başlığa (header) koyuyoruz. Adresler log'lara yazılabilir, anahtar sızmasın.
        istek.Headers.Add("x-goog-api-key", _apiAnahtari);

        using var cevap = await _http.SendAsync(istek, iptal);
        string json = await cevap.Content.ReadAsStringAsync(iptal);
        return (cevap.StatusCode, json);
    }

    // Cevaptaki metni çıkar: candidates[0].content.parts[*].text
    // Gemini uzun cevabı birden fazla parçaya bölebilir; hepsini birleştiriyoruz (yoksa cevap yarıda kesilir).
    // "thought": true olan parçalar modelin düşünme notudur, kullanıcıya gösterilmez.
    // JsonNode: JSON'u sınıf yazmadan, ağaç gibi gezmemizi sağlar. ?. → Bir parça yoksa hata verme, null dön.
    // "as JsonArray" + FirstOrDefault: Liste boşsa [0] gibi hata fırlatmaz, null döner.
    private static string CevaptanMetniAl(string json)
    {
        string? metin;
        try
        {
            var aday = (JsonNode.Parse(json)?["candidates"] as JsonArray)?.FirstOrDefault();
            var parcalar = aday?["content"]?["parts"] as JsonArray;
            metin = string.Concat((parcalar ?? []).Where(p => p?["thought"]?.GetValue<bool>() != true)
                                                  .Select(p => p?["text"]?.GetValue<string>()));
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
