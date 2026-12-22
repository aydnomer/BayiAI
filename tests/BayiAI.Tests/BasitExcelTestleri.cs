using System.IO.Compression;
using System.Text;
using BayiAI.Business.Aktarim;

namespace BayiAI.Tests;

// BasitExcel testleri: Yazılan şablon geri okunabilmeli; Excel'in ortak metin ve sayı hücreleri doğru çözülmeli.
public class BasitExcelTestleri
{
    [Theory]
    [InlineData("A1", 0)]
    [InlineData("B12", 1)]
    [InlineData("Z3", 25)]
    [InlineData("AA7", 26)]
    [InlineData("AB1", 27)]
    public void SutunNo_HarfleriSirayaCevirir(string adres, int beklenen)
    {
        Assert.Equal(beklenen, BasitExcel.SutunNo(adres));
        Assert.Equal(adres.TrimEnd("0123456789".ToCharArray()), BasitExcel.SutunAdi(beklenen));
    }

    [Fact]
    public void YazilanDosya_GeriOkunur()
    {
        var basliklar = new[] { "Unvan", "Vergi No", "İskonto %" };
        var satirlar = new List<IReadOnlyList<string>>
        {
            new[] { "Yaman Gıda & Ticaret", "1234567890", "5" },
            new[] { "", "", "" },                             // boş satır (atlanacak satır olarak gelir)
            new[] { "Ak <Ltd>", "9876543217", "" }
        };

        var dosya = BasitExcel.Yaz("Bayiler", basliklar, satirlar);
        var okunan = BasitExcel.Oku(new MemoryStream(dosya));

        Assert.Equal(3, okunan.Count);
        Assert.Equal("Yaman Gıda & Ticaret", okunan[0]["Unvan"]);
        Assert.Equal("5", okunan[0]["İskonto %"]);
        Assert.All(okunan[1].Values, v => Assert.Equal("", v));
        Assert.Equal("Ak <Ltd>", okunan[2]["Unvan"]);
        Assert.Equal("", okunan[2]["İskonto %"]);
    }

    [Fact]
    public void BosSablon_SatirsizOkunur()
    {
        var dosya = BasitExcel.Yaz("Ürünler", new[] { "Kod", "Ad" });

        Assert.Empty(BasitExcel.Oku(new MemoryStream(dosya)));
    }

    [Fact]
    public void ExcelinKaydettigiDosya_OrtakMetinVeSayilarCozulur()
    {
        // Excel'in kendisinin kaydettiği biçim: Metinler sharedStrings'te, sayılar noktalı, boş hücre yazılmaz.
        var dosya = ElleXlsx(
            sharedStrings: "<si><t>Kod</t></si><si><t>Liste Fiyatı</t></si><si><r><t>Su </t></r><r><t>5 L</t></r></si>",
            satirlar:
                "<row r=\"1\"><c r=\"A1\" t=\"s\"><v>0</v></c><c r=\"B1\" t=\"s\"><v>1</v></c></row>" +
                "<row r=\"2\"><c r=\"A2\" t=\"s\"><v>2</v></c><c r=\"B2\"><v>45.5</v></c></row>" +
                "<row r=\"4\"><c r=\"B4\"><v>1250</v></c></row>");

        var okunan = BasitExcel.Oku(new MemoryStream(dosya));

        Assert.Equal(2, okunan.Count);
        Assert.Equal("Su 5 L", okunan[0]["Kod"]);
        Assert.Equal("45,5", okunan[0]["Liste Fiyatı"]);    // Türkçe biçime çevrildi
        Assert.Equal("", okunan[1]["Kod"]);
        Assert.Equal("1250", okunan[1]["Liste Fiyatı"]);
    }

    [Fact]
    public void XlsxOlmayanDosya_AnlasilirHataVerir()
    {
        var hata = Assert.Throws<InvalidDataException>(() => BasitExcel.Oku(new MemoryStream(Encoding.UTF8.GetBytes("Kod;Ad"))));
        Assert.Contains(".xlsx", hata.Message);
    }

    // Liste dışa aktarımı: Sayılar gerçek sayı olarak yazılır, tek sayfa bulunur, toplam satırı en alttadır.
    [Fact]
    public void TabloYaz_SayilariSayiOlarakYazar_VeTekSayfaUretir()
    {
        var dosya = BasitExcel.TabloYaz("Siparişler", new[] { "Bayi", "Tutar", "Adet", "Özel", "Tarih" },
            new[] { new object?[] { "Işık & Şen <Ltd>", 1234.5m, 3, true, new DateTime(2026, 12, 22) }, new object?[] { "Ak", 10m, 1, false, null } },
            new object?[] { null, 1244.5m, null, null, null });

        var satirlar = BasitExcel.Oku(new MemoryStream(dosya));
        Assert.Equal(3, satirlar.Count);
        Assert.Equal("Işık & Şen <Ltd>", satirlar[0]["Bayi"]);
        Assert.Equal("1234,5", satirlar[0]["Tutar"]);
        Assert.Equal("Evet", satirlar[0]["Özel"]);
        Assert.Equal(new DateTime(2026, 12, 22).ToOADate().ToString(), satirlar[0]["Tarih"]);
        Assert.Equal("1244,5", satirlar[2]["Tutar"]);

        using var zip = new ZipArchive(new MemoryStream(dosya));
        Assert.Single(zip.Entries, e => e.FullName.StartsWith("xl/worksheets/"));
    }

    // Excel'in ürettiği yapıya benzer küçük bir .xlsx (sayfa yolu workbook ilişkisinden bulunur).
    private static byte[] ElleXlsx(string sharedStrings, string satirlar)
    {
        const string ana = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        using var bellek = new MemoryStream();
        using (var zip = new ZipArchive(bellek, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Ekle(string yol, string icerik)
            {
                using var w = new StreamWriter(zip.CreateEntry(yol).Open());
                w.Write(icerik);
            }
            Ekle("xl/workbook.xml", $"<workbook xmlns=\"{ana}\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">" +
                                    "<sheets><sheet name=\"Ürünler\" sheetId=\"1\" r:id=\"rId7\"/></sheets></workbook>");
            Ekle("xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                                               "<Relationship Id=\"rId7\" Type=\"x\" Target=\"worksheets/urun.xml\"/></Relationships>");
            Ekle("xl/sharedStrings.xml", $"<sst xmlns=\"{ana}\">{sharedStrings}</sst>");
            Ekle("xl/worksheets/urun.xml", $"<worksheet xmlns=\"{ana}\"><sheetData>{satirlar}</sheetData></worksheet>");
        }
        return bellek.ToArray();
    }
}
