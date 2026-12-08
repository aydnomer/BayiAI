using System.Drawing.Printing;
using BayiAI.Business.Servisler;

namespace BayiAI.UI.Altyapi;

// Faturayı A4 kâğıda çizer. Önizleme penceresinden yazıcıya veya "Microsoft Print to PDF" ile PDF'e gönderilir.
public static class FaturaYazdirici
{
    public static void Onizle(IWin32Window sahip, FaturaYazdirmaVerisi v)
    {
        using var belge = Hazirla(v);
        using var onizleme = new PrintPreviewDialog
        {
            Document = belge,
            Width = 1000,
            Height = 800,
            StartPosition = FormStartPosition.CenterParent,
            Text = $"Fatura önizleme - {v.FaturaNo}",
            UseAntiAlias = true
        };
        onizleme.ShowDialog(sahip);
    }

    private static PrintDocument Hazirla(FaturaYazdirmaVerisi v)
    {
        var belge = new PrintDocument { DocumentName = v.FaturaNo };
        belge.DefaultPageSettings.PaperSize = new PaperSize("A4", 827, 1169);
        belge.DefaultPageSettings.Margins = new Margins(50, 50, 50, 50);
        int sira = 0;                       // Çizilen kalem sayısı (sayfalar arası devam için)
        belge.BeginPrint += (_, _) => sira = 0;
        belge.PrintPage += (_, e) => sira = SayfaCiz(e, v, sira);
        return belge;
    }

    private static int SayfaCiz(PrintPageEventArgs e, FaturaYazdirmaVerisi v, int baslaSira)
    {
        var g = e.Graphics!;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        var m = e.MarginBounds;
        using var kalin = new Font("Segoe UI", 10F, FontStyle.Bold);
        using var normal = new Font("Segoe UI", 9.5F);
        using var kucuk = new Font("Segoe UI", 8.5F);
        using var kucukKalin = new Font("Segoe UI", 8.5F, FontStyle.Bold);
        using var baslikF = new Font("Segoe UI", 22F, FontStyle.Bold);
        using var mavi = new SolidBrush(Color.FromArgb(37, 99, 235));
        using var gri = new SolidBrush(Color.FromArgb(100, 116, 139));
        using var siyah = new SolidBrush(Color.FromArgb(15, 23, 42));
        using var cizgi = new Pen(Color.FromArgb(226, 232, 240));
        using var sag = new StringFormat { Alignment = StringAlignment.Far };
        using var orta = new StringFormat { Alignment = StringAlignment.Center };
        using var kes = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        var tr = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
        int y = m.Top;

        // Üst bilgi: logo + firma | FATURA başlığı
        int solX = m.Left;
        if (v.Logo is { Length: > 0 })
        {
            try
            {
                using var ms = new MemoryStream(v.Logo);
                using var logo = Image.FromStream(ms);
                float oran = Math.Min(80f / logo.Height, 160f / logo.Width);
                int lw = (int)(logo.Width * oran), lh = (int)(logo.Height * oran);
                g.DrawImage(logo, m.Left, y, lw, lh);
                solX = m.Left + lw + 12;
            }
            catch { /* Bozuk logo çıktıyı engellemesin. */ }
        }
        var firmaYazi = new List<string> { v.FirmaUnvan };
        if (!string.IsNullOrWhiteSpace(v.FirmaAdres)) firmaYazi.Add(v.FirmaAdres!);
        if (!string.IsNullOrWhiteSpace(v.FirmaTelefon)) firmaYazi.Add("Tel: " + v.FirmaTelefon);
        if (!string.IsNullOrWhiteSpace(v.FirmaVergiNo)) firmaYazi.Add($"VKN: {v.FirmaVergiNo}  {v.FirmaVergiDairesi}");
        var firmaAlan = new RectangleF(solX, y, m.Width * 0.55f - (solX - m.Left), 90);
        g.DrawString(string.Join("\n", firmaYazi), kucuk, siyah, firmaAlan);
        g.DrawString("FATURA", baslikF, mavi, new RectangleF(m.Left, y, m.Width, 40), sag);
        g.DrawString($"No: {v.FaturaNo}\nTarih: {v.FaturaTarihi:dd.MM.yyyy}\nVade: {v.VadeTarihi:dd.MM.yyyy}\nSipariş: {v.SiparisNo}",
                     normal, siyah, new RectangleF(m.Left, y + 44, m.Width, 80), sag);
        y += 130;
        g.DrawLine(cizgi, m.Left, y, m.Right, y);
        y += 12;

        // Alıcı
        g.DrawString("SAYIN", kucuk, gri, m.Left, y);
        g.DrawString(v.BayiUnvan, kalin, siyah, m.Left, y + 16);
        var alici = new List<string>();
        if (!string.IsNullOrWhiteSpace(v.BayiAdres)) alici.Add(v.BayiAdres!);
        if (!string.IsNullOrWhiteSpace(v.BayiVergiNo)) alici.Add($"VKN: {v.BayiVergiNo}  {v.BayiVergiDairesi}");
        g.DrawString(string.Join("\n", alici), kucuk, siyah, new RectangleF(m.Left, y + 38, m.Width * 0.6f, 50));
        y += 100;

        // Tablo
        int[] gen = { 70, 0, 80, 90, 50, 45, 90 };           // 0 = kalan genişlik (ürün adı)
        gen[1] = m.Width - gen.Sum();
        string[] baslik = { "Kod", "Ürün", "Miktar", "Birim fiyat", "İsk. %", "KDV %", "Tutar" };
        var x = new int[gen.Length + 1];
        x[0] = m.Left;
        for (int i = 0; i < gen.Length; i++) x[i + 1] = x[i] + gen[i];

        void BaslikCiz()
        {
            g.FillRectangle(new SolidBrush(Color.FromArgb(241, 245, 249)), m.Left, y, m.Width, 24);
            for (int i = 0; i < baslik.Length; i++)
                g.DrawString(baslik[i], kucukKalin, siyah, new RectangleF(x[i] + 3, y + 3, gen[i] - 6, 20), i >= 2 ? sag : kes);
            y += 26;
        }
        BaslikCiz();

        int sira = baslaSira;
        int altAlan = 150;   // Toplamlar için ayrılan alan
        while (sira < v.Kalemler.Count)
        {
            if (y + 24 > m.Bottom - altAlan && sira < v.Kalemler.Count)
            {
                g.DrawString($"Devam edecek...", kucuk, gri, m.Left, m.Bottom - 14);
                e.HasMorePages = true;
                return sira;
            }
            var k = v.Kalemler[sira];
            string[] hucre =
            {
                k.UrunKodu, k.UrunAd, $"{k.Miktar} {k.Birim}", k.BirimFiyat.ToString("N2", tr),
                k.IskontoOrani.ToString("0.##", tr), k.KdvOrani.ToString("0.##", tr), k.Tutar.ToString("N2", tr)
            };
            for (int i = 0; i < hucre.Length; i++)
                g.DrawString(hucre[i], normal, siyah, new RectangleF(x[i] + 3, y + 3, gen[i] - 6, 20), i >= 2 ? sag : kes);
            y += 24;
            g.DrawLine(cizgi, m.Left, y, m.Right, y);
            sira++;
        }

        // Toplamlar (son sayfada)
        y += 14;
        int tx = m.Right - 240;
        void Satir(string ad, decimal d, Font f, Brush b)
        {
            g.DrawString(ad, f, b, tx, y);
            g.DrawString(d.ToString("N2", tr) + " TL", f, b, new RectangleF(tx, y, 240, 22), sag);
            y += 24;
        }
        Satir("Ara toplam", v.AraToplam, normal, siyah);
        Satir("KDV", v.KdvTutari, normal, siyah);
        g.DrawLine(cizgi, tx, y, m.Right, y);
        y += 4;
        Satir("GENEL TOPLAM", v.GenelToplam, kalin, mavi);

        g.DrawString($"Vade tarihi: {v.VadeTarihi:dd.MM.yyyy}. Bu belge BayiAI ile hazırlanmıştır.", kucuk, gri, m.Left, m.Bottom - 14);
        e.HasMorePages = false;
        return sira;
    }
}
