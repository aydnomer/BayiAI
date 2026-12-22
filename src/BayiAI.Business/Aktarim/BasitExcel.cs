using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;
using System.Xml.Linq;

namespace BayiAI.Business.Aktarim;

// Excel (.xlsx) dosyasını okuyup yazan küçük yardımcı. Ek bir kütüphane gerektirmez.
// .xlsx aslında içinde XML dosyaları olan bir ZIP'tir:
//   xl/workbook.xml          → sayfaların listesi
//   xl/sharedStrings.xml     → metin hücrelerinin ortak listesi (hücrede sadece sıra numarası durur)
//   xl/worksheets/sheet1.xml → satırlar ve hücreler
// Sadece ilk sayfa okunur. İlk dolu satır başlık kabul edilir, sonraki satırlar Başlık → Değer sözlüğü olarak döner.
public static class BasitExcel
{
    private static readonly XNamespace Ana = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace RelAd = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private static readonly XNamespace PaketRel = "http://schemas.openxmlformats.org/package/2006/relationships";
    private static readonly CultureInfo Tr = new("tr-TR");

    // İlk sayfayı okur. Sayısal hücreler Türkçe biçimde döner ("45,5"), böylece servis tek biçimle uğraşır.
    // Hatalı veya .xlsx olmayan dosyada InvalidDataException fırlatır.
    public static List<Dictionary<string, string>> Oku(Stream akis)
    {
        ZipArchive zip;
        try
        {
            zip = new ZipArchive(akis, ZipArchiveMode.Read, leaveOpen: true);
        }
        catch (InvalidDataException)
        {
            throw new InvalidDataException("Dosya bir Excel (.xlsx) dosyası değil. Eski .xls dosyasını Excel'de .xlsx olarak kaydedin.");
        }

        using (zip)
        {
            var ortakMetinler = OrtakMetinleriOku(zip);
            var sayfa = XmlOku(zip, IlkSayfaYolu(zip))
                        ?? throw new InvalidDataException("Excel dosyasında sayfa bulunamadı.");

            // Satır numarası → (sütun no → değer). Boş hücreler hiç yazılmaz.
            var satirlar = new List<Dictionary<int, string>>();
            foreach (var row in sayfa.Descendants(Ana + "row"))
            {
                var hucreler = new Dictionary<int, string>();
                int sonrakiSutun = 0;
                foreach (var c in row.Elements(Ana + "c"))
                {
                    // r="B3" → sütun 1. r yoksa bir önceki hücrenin yanı.
                    int sutun = c.Attribute("r") is XAttribute r ? SutunNo(r.Value) : sonrakiSutun;
                    sonrakiSutun = sutun + 1;
                    string deger = HucreDegeri(c, ortakMetinler).Trim();
                    if (deger.Length > 0) hucreler[sutun] = deger;
                }
                satirlar.Add(hucreler);
            }

            // İlk dolu satır başlıktır.
            int baslikSirasi = satirlar.FindIndex(s => s.Count > 0);
            if (baslikSirasi < 0) return new List<Dictionary<string, string>>();
            var basliklar = satirlar[baslikSirasi];

            // Başlıktan sonraki satırlar. Tamamen boş satırlar da listeye girer (servis "atlandı" sayar),
            // ama dosyanın sonundaki boş satırlar atılır.
            var sonuc = satirlar.Skip(baslikSirasi + 1)
                .Select(s => basliklar.ToDictionary(b => b.Value, b => s.GetValueOrDefault(b.Key, "")))
                .ToList();
            while (sonuc.Count > 0 && sonuc[^1].Values.All(string.IsNullOrWhiteSpace)) sonuc.RemoveAt(sonuc.Count - 1);
            return sonuc;
        }
    }

    // Başlık satırı kalın, sütunlar geniş olan boş bir şablon dosyası üretir. satirlar verilirse onlar da yazılır.
    public static byte[] Yaz(string sayfaAdi, IReadOnlyList<string> basliklar, IEnumerable<IReadOnlyList<string>>? satirlar = null)
    {
        var govde = new StringBuilder();
        int no = 2;
        foreach (var satir in satirlar ?? Enumerable.Empty<IReadOnlyList<string>>())
            SatirYaz(govde, no++, satir, stil: 0);
        return DosyaOlustur(sayfaAdi, basliklar, basliklar.Select(b => Math.Max(14, b.Length + 6)).ToList(), govde.ToString());
    }

    // Tek sayfalı .xlsx paketini kurar. govde: Başlıktan sonraki satırların hazır XML'i.
    private static byte[] DosyaOlustur(string sayfaAdi, IReadOnlyList<string> basliklar, IReadOnlyList<int> genislikler, string govde)
    {
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        sb.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");
        // Başlık satırı kaydırınca yerinde kalsın (bölmeleri dondur).
        sb.Append("<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews>");
        sb.Append("<cols>");
        for (int i = 0; i < basliklar.Count; i++)
            sb.Append($"<col min=\"{i + 1}\" max=\"{i + 1}\" width=\"{genislikler[i]}\" customWidth=\"1\"/>");
        sb.Append("</cols><sheetData>");
        SatirYaz(sb, 1, basliklar, stil: 1);
        sb.Append(govde);
        sb.Append("</sheetData></worksheet>");

        using var bellek = new MemoryStream();
        using (var zip = new ZipArchive(bellek, ZipArchiveMode.Create, leaveOpen: true))
        {
            Ekle(zip, "[Content_Types].xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
                "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
                "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>" +
                "<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>" +
                "</Types>");
            Ekle(zip, "_rels/.rels",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
                "</Relationships>");
            Ekle(zip, "xl/workbook.xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">" +
                $"<sheets><sheet name=\"{SecurityElement.Escape(SayfaAdiDuzelt(sayfaAdi))}\" sheetId=\"1\" r:id=\"rId1\"/></sheets>" +
                "</workbook>");
            Ekle(zip, "xl/_rels/workbook.xml.rels",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>" +
                "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>" +
                "</Relationships>");
            // Stil 0: normal, 1: başlık (kalın + açık mavi), 2: para, 3: tam sayı, 4: tarih, 5: tarih + saat,
            // 6: kalın para, 7: kalın tam sayı, 8: kalın metin (toplam satırı).
            Ekle(zip, "xl/styles.xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">" +
                "<numFmts count=\"2\"><numFmt numFmtId=\"164\" formatCode=\"dd\\.mm\\.yyyy\"/><numFmt numFmtId=\"165\" formatCode=\"dd\\.mm\\.yyyy\\ hh:mm\"/></numFmts>" +
                "<fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts>" +
                "<fills count=\"3\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill>" +
                "<fill><patternFill patternType=\"solid\"><fgColor rgb=\"FFDDEBF7\"/><bgColor indexed=\"64\"/></patternFill></fill></fills>" +
                "<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders>" +
                "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
                "<cellXfs count=\"9\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
                "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"2\" borderId=\"0\" xfId=\"0\" applyFont=\"1\" applyFill=\"1\"/>" +
                SayiStili(4, 0) + SayiStili(3, 0) + SayiStili(164, 0) + SayiStili(165, 0) + SayiStili(4, 1) + SayiStili(3, 1) + SayiStili(0, 1) +
                "</cellXfs>" +
                "<cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles>" +
                "</styleSheet>");
            Ekle(zip, "xl/worksheets/sheet1.xml", sb.ToString());
        }
        return bellek.ToArray();
    }

    // Ekrandaki listeyi Excel'e yazar. Sayı ve tarihler metin değil gerçek Excel değeri olur (toplanabilir, sıralanabilir).
    // toplamlar: Altta kalın yazılan toplam satırı; o sütunda toplam yoksa null.
    public static byte[] TabloYaz(string sayfaAdi, IReadOnlyList<string> basliklar, IEnumerable<IReadOnlyList<object?>> satirlar,
                                  IReadOnlyList<object?>? toplamlar = null)
    {
        var liste = satirlar.ToList();
        var sb = new StringBuilder();
        int no = 2;
        foreach (var satir in liste) DegerSatiriYaz(sb, no++, satir, kalin: false);
        if (toplamlar is not null && toplamlar.Any(t => t is not null)) DegerSatiriYaz(sb, no, toplamlar, kalin: true);

        // Sütun genişliği: Başlık ve değerlerin en uzunu (en az 12, en çok 60 karakter).
        var genislikler = basliklar.Select((b, i) => Math.Clamp(
            liste.Select(s => i < s.Count ? DegerUzunlugu(s[i]) : 0).Append(b.Length).Max() + 3, 12, 60)).ToList();
        return DosyaOlustur(sayfaAdi, basliklar, genislikler, sb.ToString());
    }

    private static int DegerUzunlugu(object? d) => d switch
    {
        null => 0,
        DateTime => 16,
        decimal or double or float => 14,
        _ => d.ToString()?.Length ?? 0
    };

    // "AB" → 27 (0'dan başlar: A = 0). "B12" gibi hücre adresinin harf kısmını kullanır.
    public static int SutunNo(string hucreAdresi)
    {
        int no = 0;
        foreach (char c in hucreAdresi)
        {
            if (!char.IsLetter(c)) break;
            no = no * 26 + (char.ToUpperInvariant(c) - 'A' + 1);
        }
        return no - 1;
    }

    // 0 → "A", 27 → "AB".
    public static string SutunAdi(int no)
    {
        var ad = "";
        for (no++; no > 0; no = (no - 1) / 26) ad = (char)('A' + (no - 1) % 26) + ad;
        return ad;
    }

    // ---------------- Okuma yardımcıları ----------------

    private static string HucreDegeri(XElement c, List<string> ortakMetinler)
    {
        string? tip = c.Attribute("t")?.Value;
        string? v = c.Element(Ana + "v")?.Value;
        switch (tip)
        {
            case "s":   // Ortak metin listesindeki sıra numarası
                return int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i) && i >= 0 && i < ortakMetinler.Count
                    ? ortakMetinler[i] : "";
            case "inlineStr":   // Metin hücrenin içinde
                return string.Concat(c.Descendants(Ana + "t").Select(t => t.Value));
            case "str":   // Formül sonucu metin
            case "e":     // Hata (#N/A gibi)
                return v ?? "";
            case "b":
                return v == "1" ? "DOĞRU" : "YANLIŞ";
            default:      // Sayı. Excel noktayla saklar; Türkçe biçime çeviriyoruz ("45.5" → "45,5").
                if (v is null) return "";
                return decimal.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var sayi)
                    ? sayi.ToString("0.############", Tr)
                    : v;
        }
    }

    private static List<string> OrtakMetinleriOku(ZipArchive zip)
    {
        var xml = XmlOku(zip, "xl/sharedStrings.xml");
        if (xml is null) return new List<string>();
        // Her <si> bir metin. Biçimli metinde birden çok <t> parçası olabilir, birleştiriyoruz.
        // (Telaffuz ipuçları <rPh> içindeki <t>'ler alınmaz.)
        return xml.Root!.Elements(Ana + "si")
            .Select(si => string.Concat(si.Descendants(Ana + "t")
                .Where(t => t.Parent?.Name != Ana + "rPh")
                .Select(t => t.Value)))
            .ToList();
    }

    // workbook.xml'deki ilk sayfanın dosya yolunu bulur. Bulamazsa varsayılan yolu dener.
    private static string IlkSayfaYolu(ZipArchive zip)
    {
        const string varsayilan = "xl/worksheets/sheet1.xml";
        var kitap = XmlOku(zip, "xl/workbook.xml");
        var iliskiler = XmlOku(zip, "xl/_rels/workbook.xml.rels");
        string? rid = kitap?.Descendants(Ana + "sheet").FirstOrDefault()?.Attribute(RelAd + "id")?.Value;
        string? hedef = iliskiler?.Descendants(PaketRel + "Relationship")
            .FirstOrDefault(r => r.Attribute("Id")?.Value == rid)?.Attribute("Target")?.Value;
        if (hedef is null) return varsayilan;
        // Hedef "worksheets/sheet1.xml" (xl/ klasörüne göre) veya "/xl/worksheets/sheet1.xml" (köke göre) olabilir.
        return hedef.StartsWith('/') ? hedef.TrimStart('/') : "xl/" + hedef;
    }

    private static XDocument? XmlOku(ZipArchive zip, string yol)
    {
        var giris = zip.GetEntry(yol) ?? zip.Entries.FirstOrDefault(e => e.FullName.Equals(yol, StringComparison.OrdinalIgnoreCase));
        if (giris is null) return null;
        using var akis = giris.Open();
        return XDocument.Load(akis);
    }

    // ---------------- Yazma yardımcıları ----------------

    private static void SatirYaz(StringBuilder sb, int satirNo, IReadOnlyList<string> degerler, int stil)
    {
        sb.Append($"<row r=\"{satirNo}\">");
        for (int i = 0; i < degerler.Count; i++)
        {
            string adres = SutunAdi(i) + satirNo;
            string stilAttr = stil > 0 ? $" s=\"{stil}\"" : "";
            sb.Append($"<c r=\"{adres}\" t=\"inlineStr\"{stilAttr}><is><t xml:space=\"preserve\">{SecurityElement.Escape(degerler[i] ?? "")}</t></is></c>");
        }
        sb.Append("</row>");
    }

    private static string SayiStili(int bicimNo, int yaziNo) =>
        $"<xf numFmtId=\"{bicimNo}\" fontId=\"{yaziNo}\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyNumberFormat=\"1\" applyFont=\"1\"/>";

    // Değerleri türüne göre yazar: sayı, tarih, evet/hayır veya metin. null hücre boş kalır.
    private static void DegerSatiriYaz(StringBuilder sb, int satirNo, IReadOnlyList<object?> degerler, bool kalin)
    {
        sb.Append($"<row r=\"{satirNo}\">");
        for (int i = 0; i < degerler.Count; i++)
        {
            string adres = SutunAdi(i) + satirNo;
            switch (degerler[i])
            {
                case null:
                    break;
                case decimal or double or float:
                    sb.Append($"<c r=\"{adres}\" s=\"{(kalin ? 6 : 2)}\"><v>{Convert.ToString(degerler[i], CultureInfo.InvariantCulture)}</v></c>");
                    break;
                case int or long or short or byte:
                    sb.Append($"<c r=\"{adres}\" s=\"{(kalin ? 7 : 3)}\"><v>{Convert.ToString(degerler[i], CultureInfo.InvariantCulture)}</v></c>");
                    break;
                case DateTime t:   // Excel tarihi "1900'den beri geçen gün" sayısı olarak saklar.
                    sb.Append($"<c r=\"{adres}\" s=\"{(t.TimeOfDay == TimeSpan.Zero ? 4 : 5)}\"><v>{t.ToOADate().ToString("0.##########", CultureInfo.InvariantCulture)}</v></c>");
                    break;
                default:
                    string metin = degerler[i] is bool b ? (b ? "Evet" : "Hayır") : degerler[i]!.ToString() ?? "";
                    sb.Append($"<c r=\"{adres}\" t=\"inlineStr\"{(kalin ? " s=\"8\"" : "")}><is><t xml:space=\"preserve\">{SecurityElement.Escape(metin)}</t></is></c>");
                    break;
            }
        }
        sb.Append("</row>");
    }

    private static void Ekle(ZipArchive zip, string yol, string icerik)
    {
        var giris = zip.CreateEntry(yol, CompressionLevel.Optimal);
        using var yazici = new StreamWriter(giris.Open(), new UTF8Encoding(false));
        yazici.Write(icerik);
    }

    // Excel sayfa adı en fazla 31 karakter olabilir ve : \ / ? * [ ] içeremez.
    private static string SayfaAdiDuzelt(string ad)
    {
        var temiz = new string(ad.Where(c => !":\\/?*[]".Contains(c)).ToArray()).Trim();
        if (temiz.Length == 0) temiz = "Sayfa1";
        return temiz.Length > 31 ? temiz[..31] : temiz;
    }
}
