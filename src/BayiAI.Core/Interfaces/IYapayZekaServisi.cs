namespace BayiAI.Core.Interfaces;

/// <summary>
/// Yapay zeka sağlayıcısından bağımsız sözleşme.
/// Gemini, Claude, OpenAI veya yerel Ollama: hepsi bu arayüzü uygular,
/// sağlayıcı değiştirmek Program.cs'te tek satırı değiştirmektir.
/// </summary>
public interface IYapayZekaServisi
{
    Task<string> SorAsync(string sistemTalimati, string kullaniciMesaji, CancellationToken iptal = default);

    /// <summary>
    /// Ses kaydını (ör. mikrofondan alınan WAV) Türkçe yazıya çevirir ve sadece metni döndürür.
    /// </summary>
    Task<string> SesiYaziyaCevirAsync(byte[] ses, string mimeType = "audio/wav", CancellationToken iptal = default);

    /// <summary>
    /// Son başarılı cevabı veren sağlayıcının ekranda gösterilecek adı (ör. "Gemini", "Yerel model (Ollama)").
    /// Yedekli kullanımda cevabın hangi sağlayıcıdan geldiğini kullanıcıya göstermek için.
    /// </summary>
    string SonKaynak { get; }
}
