using System.Text.RegularExpressions;

namespace BayiAI.Business.YapayZeka;

// Yapay zekadan gelen metni ekrana uygun hale getiren küçük yardımcılar.
// Ekrandaki cevap kutusu düz metin gösterir; "**kalın**" veya "## Başlık" gibi Markdown işaretleri olduğu gibi görünür.
public static class YapayZekaMetni
{
    // Satır başındaki "#", "##" ... başlık işaretleri (ardından boşluk gelenler).
    private static readonly Regex BaslikIsareti = new(@"^[ \t]*#{1,6}[ \t]+", RegexOptions.Multiline);

    // "**" (kalın) işaretlerini ve satır başındaki "#" başlık işaretlerini siler.
    // Tek "*" ve "_" silinmez: "5 * 3" gibi çarpma, "* madde" gibi liste veya "URUN_01" gibi kodlar bozulmasın.
    public static string MarkdownTemizle(string? metin)
    {
        if (string.IsNullOrEmpty(metin)) return metin ?? "";

        string sonuc = metin.Replace("**", "");
        sonuc = BaslikIsareti.Replace(sonuc, "");
        return sonuc.Trim();
    }
}
