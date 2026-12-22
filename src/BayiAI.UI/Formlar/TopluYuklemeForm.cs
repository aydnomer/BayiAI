using BayiAI.Business.Aktarim;
using BayiAI.Business.Servisler;
using BayiAI.UI.Altyapi;
using DevExpress.XtraEditors;
using static BayiAI.UI.Altyapi.Gorunum;

namespace BayiAI.UI.Formlar;

// Excel'den toplu bayi veya ürün yükleme.
// 1) "Şablonu indir": Doğru başlıklı boş bir Excel dosyası kaydedilir.
// 2) Kullanıcı dosyayı doldurur, "Dosya seç ve yükle" ile seçer.
// 3) Her satır tek tek kontrol edilip kaydedilir; hatalı satırlar satır numarasıyla aşağıda listelenir.
public class TopluYuklemeForm : TemelForm
{
    private readonly bool _bayiMi;
    private readonly MemoEdit _txtSonuc = new();
    private readonly LabelControl _lblOzet;
    private readonly SimpleButton _btnYukle;

    // Yükleme sonunda en az bir kayıt eklendiyse true (liste ekranı yenilensin diye).
    public bool KayitEklendi { get; private set; }

    public TopluYuklemeForm(bool bayiMi)
    {
        _bayiMi = bayiMi;
        string ad = bayiMi ? "Bayi" : "Ürün";

        Text = $"Excel'den {ad} Yükle";
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ClientSize = new Size(760, 560);
        MinimumSize = new Size(640, 460);

        string kurallar = bayiMi
            ? "• Zorunlu sütunlar: Unvan, Vergi No, Bölge.\n" +
              "• Bölge, Tanımlar ekranındaki bölge adıyla aynı olmalı (büyük/küçük harf ve Türkçe karakter fark etmez).\n" +
              "• Bayi kodu otomatik verilir. İskonto 0-50 arası olmalı.\n" +
              "• Aynı vergi numarası zaten kayıtlıysa o satır eklenmez."
            : "• Zorunlu sütunlar: Kod, Ad, Kategori, Liste Fiyatı, Alış Fiyatı.\n" +
              "• Kategori, Tanımlar ekranındaki kategori adıyla aynı olmalı.\n" +
              "• KDV boş bırakılırsa %20 kabul edilir (0, 1, 10 veya 20 olabilir). Birim boşsa \"Adet\".\n" +
              "• Başlangıç stoğu yazılırsa ürün eklendikten sonra stok girişi olarak işlenir.";

        var lblBilgi = Etiket("Nasıl yapılır: Önce şablonu indirip doldurun, sonra dosyayı seçip yükleyin.\n" + kurallar,
                              10F, FontStyle.Regular, SonukYazi);
        lblBilgi.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        lblBilgi.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Top;

        var butonlar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        _btnYukle = Buton("Dosya seç ve yükle", async (_, _) => await YukleAsync(), 170);
        butonlar.Controls.AddRange(new Control[] { Buton("Şablonu indir", (_, _) => SablonKaydet(), 140), _btnYukle });

        _lblOzet = Etiket("", 11F, FontStyle.Bold);
        _txtSonuc.Properties.ReadOnly = true;
        _txtSonuc.Properties.ScrollBars = ScrollBars.Both;
        _txtSonuc.Properties.WordWrap = false;
        _txtSonuc.Properties.Appearance.Font = new Font("Consolas", 10F);
        _txtSonuc.Properties.Appearance.Options.UseFont = true;

        var yerlesim = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(16, 10, 16, 14) };
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 120));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        yerlesim.Controls.Add(lblBilgi, 0, 0);
        yerlesim.Controls.Add(butonlar, 0, 1);
        yerlesim.Controls.Add(_lblOzet, 0, 2);
        yerlesim.Controls.Add(Grup("Sonuç", _txtSonuc), 0, 3);
        Controls.Add(yerlesim);
    }

    private string[] Basliklar => _bayiMi ? TopluYuklemeServisi.BayiBasliklari : TopluYuklemeServisi.UrunBasliklari;

    // Başlıkları hazır boş Excel dosyası.
    private void SablonKaydet()
    {
        using var kaydet = new SaveFileDialog
        {
            Filter = "Excel dosyası (*.xlsx)|*.xlsx",
            FileName = _bayiMi ? "Bayi_Yukleme_Sablonu.xlsx" : "Urun_Yukleme_Sablonu.xlsx"
        };
        if (kaydet.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            File.WriteAllBytes(kaydet.FileName, BasitExcel.Yaz(_bayiMi ? "Bayiler" : "Ürünler", Basliklar));
            Bilgi("Şablon kaydedildi:\n" + kaydet.FileName);
        }
        catch (Exception ex)
        {
            Hata("Şablon kaydedilemedi (dosya açık olabilir):\n" + ex.GetBaseException().Message);
        }
    }

    private async Task YukleAsync()
    {
        using var ac = new OpenFileDialog { Filter = "Excel dosyası (*.xlsx)|*.xlsx", Title = "Yüklenecek Excel dosyasını seçin" };
        if (ac.ShowDialog(this) != DialogResult.OK) return;

        List<Dictionary<string, string>> satirlar;
        try
        {
            // FileShare.ReadWrite: Dosya Excel'de açıkken de okunabilsin.
            using var akis = new FileStream(ac.FileName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            satirlar = BasitExcel.Oku(akis);
        }
        catch (Exception ex)
        {
            Hata("Dosya okunamadı:\n" + ex.GetBaseException().Message);
            return;
        }

        // Başlıklar şablona uyuyor mu? Eksik sütun varsa yüklemeden önce söyleyelim.
        var dosyadakiler = satirlar.FirstOrDefault()?.Keys.Select(TopluYuklemeServisi.Sadelestir).ToHashSet() ?? new HashSet<string>();
        var eksikler = Basliklar.Where(b => !dosyadakiler.Contains(TopluYuklemeServisi.Sadelestir(b))).ToList();
        if (satirlar.Count > 0 && eksikler.Count == Basliklar.Length)
        {
            Hata("Dosyadaki başlıklar şablona uymuyor. Lütfen \"Şablonu indir\" ile aldığınız dosyayı kullanın.");
            return;
        }
        if (eksikler.Count > 0 && !Onayla($"Dosyada şu sütunlar yok: {string.Join(", ", eksikler)}.\nBu sütunlar boş kabul edilsin mi?"))
            return;
        if (!Onayla($"{satirlar.Count} satır yüklenecek. Devam edilsin mi?")) return;

        _btnYukle.Enabled = false;
        UseWaitCursor = true;
        try
        {
            var servis = Servis<TopluYuklemeServisi>();
            var sonuc = _bayiMi ? await servis.BayileriYukleAsync(satirlar) : await servis.UrunleriYukleAsync(satirlar);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }

            var r = sonuc.Veri!;
            KayitEklendi |= r.Eklenen > 0;
            _lblOzet.Text = $"{r.Eklenen} kayıt eklendi • {r.Hatalar.Count} satır eklenemedi • {r.Atlanan} boş satır atlandı";
            _lblOzet.Appearance.ForeColor = r.Hatalar.Count == 0 ? Yesil : Kirmizi;
            _lblOzet.Appearance.Options.UseForeColor = true;
            _txtSonuc.Text = r.Hatalar.Count == 0
                ? "Tüm satırlar sorunsuz yüklendi."
                : "Eklenemeyen satırlar (satır numarası Excel'deki satırdır):" + Environment.NewLine + Environment.NewLine +
                  string.Join(Environment.NewLine, r.Hatalar);
        }
        catch (Exception ex)
        {
            Hata("Yükleme sırasında hata oluştu:\n" + ex.GetBaseException().Message);
        }
        finally
        {
            UseWaitCursor = false;
            if (!IsDisposed) _btnYukle.Enabled = true;
        }
    }
}
