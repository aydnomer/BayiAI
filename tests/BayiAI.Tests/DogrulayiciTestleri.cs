using BayiAI.Business.Dogrulama;

namespace BayiAI.Tests;

public class DogrulayiciTestleri
{
    // => ile tek satırda test: Assert'in sonucu metodun gövdesi.
    [Theory]
    [InlineData("1234567890", true)]    // algoritmaya uyan gerçek formatta VKN
    [InlineData("9876543217", true)]
    [InlineData("1234567891", false)]   // son hane (kontrol basamağı) yanlış
    [InlineData("12345", false)]        // eksik hane
    [InlineData("12345abcde", false)]   // rakam olmayan karakter
    public void Vkn(string vkn, bool beklenen) => Assert.Equal(beklenen, Dogrulayici.VknGecerliMi(vkn));

    [Theory]
    [InlineData("10000000146", true)]   // algoritmaya uyan örnek TCKN
    [InlineData("12345678901", false)]
    [InlineData("01234567890", false)]  // 0 ile başlayamaz
    public void Tckn(string tckn, bool beklenen) => Assert.Equal(beklenen, Dogrulayici.TcknGecerliMi(tckn));

    [Theory]
    [InlineData("satis@yildizgida.com", true)]
    [InlineData("yanlis-adres", false)]
    [InlineData(null, true)]            // boş bırakılabilir, zorunlu alan değil
    public void Eposta(string? eposta, bool beklenen) => Assert.Equal(beklenen, Dogrulayici.EpostaGecerliMi(eposta));

    [Theory]
    [InlineData("0216 000 00 01", true)]  // boşluklar sayılmaz, 11 rakam
    [InlineData("123", false)]
    public void Telefon(string telefon, bool beklenen) => Assert.Equal(beklenen, Dogrulayici.TelefonGecerliMi(telefon));

    [Theory]
    [InlineData("TR330006100519786457841326", true)]       // geçerli örnek IBAN
    [InlineData("TR33 0006 1005 1978 6457 8413 26", true)] // boşluklu yazım da kabul
    [InlineData("tr330006100519786457841326", true)]       // küçük harf de kabul
    [InlineData("TR330006100519786457841327", false)]      // son hane yanlış
    [InlineData("TR3300061005", false)]                     // eksik hane
    [InlineData("DE89370400440532013000", false)]          // Türkiye IBAN'ı değil
    [InlineData(null, false)]
    public void Iban(string? iban, bool beklenen) => Assert.Equal(beklenen, Dogrulayici.IbanGecerliMi(iban));
}
