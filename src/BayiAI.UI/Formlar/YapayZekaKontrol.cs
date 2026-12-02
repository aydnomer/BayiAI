using BayiAI.Business.Servisler;
using BayiAI.Business.YapayZeka;
using BayiAI.Core;
using BayiAI.UI.Altyapi;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using static BayiAI.UI.Altyapi.Gorunum;

namespace BayiAI.UI.Formlar;

// Yapay zeka asistanı ekranı.
// Üstte serbest soru (programın özet raporlarına bakarak cevaplar), altında bayi seçip risk yorumu
// veya gelecek ay sipariş tahmini. Cevap sağdaki kutuda görünür. Yapay zeka hiçbir kaydı değiştiremez.
public class YapayZekaKontrol : TemelKontrol
{
    private static readonly string[] OrnekSorular =
    {
        "Bu ay en çok hangi ürünler sattı?",
        "Hangi bayilerin borcu riskli görünüyor?",
        "Bu yılın satışları aylara göre nasıl gidiyor?",
        "Bugün ilgilenmem gereken en önemli 3 iş ne?",
    };

    private readonly MemoEdit _txtSoru = new();
    private readonly LookUpEdit _lkpBayi = new();
    private readonly MemoEdit _txtCevap = new();
    private readonly LabelControl _lblDurum;
    private readonly LabelControl _lblKarakter;
    private readonly List<SimpleButton> _butonlar = new();

    // Sesli soru: Mikrofon kaydı ve düğmesi.
    private const string SesliSorMetni = "🎤 Sesli sor";
    private const string DurdurMetni = "⏹ Durdur";
    private readonly MikrofonKaydedici _kaydedici = new();
    private readonly SimpleButton _btnSesli;

    public YapayZekaKontrol()
    {
        // --- Serbest soru
        _txtSoru.Properties.MaxLength = YapayZekaAsistani.MaksSoruUzunlugu;
        _txtSoru.Properties.NullValuePrompt = "Sorunuzu yazın. Örnek: Bu ay en çok satan ürünler hangileri?";
        _txtSoru.Properties.NullValuePromptShowForEmptyValue = true;
        _txtSoru.Properties.Appearance.Font = Yazi(10.5F);
        _txtSoru.Properties.Appearance.Options.UseFont = true;
        _txtSoru.Dock = DockStyle.Fill;
        _lblKarakter = Etiket($"0 / {YapayZekaAsistani.MaksSoruUzunlugu}", 9F, FontStyle.Regular, SonukYazi);
        _txtSoru.EditValueChanged += (_, _) => _lblKarakter.Text = $"{_txtSoru.Text.Length} / {YapayZekaAsistani.MaksSoruUzunlugu}";
        // Ctrl + Enter ile sor.
        _txtSoru.KeyDown += async (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await SoruSorAsync(); }
        };

        var ornekler = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, Margin = Padding.Empty, AutoSize = true };
        foreach (var ornek in OrnekSorular)
        {
            var b = new HyperlinkLabelControl { Text = ornek, Margin = new Padding(0, 4, 18, 4), AutoSize = true };
            b.Appearance.Font = Yazi(9.5F);
            b.Appearance.Options.UseFont = true;
            b.Click += (_, _) => { _txtSoru.Text = ornek; _txtSoru.Focus(); };
            ornekler.Controls.Add(b);
        }

        // Düğme satırı: Yüksekliği içeriğe göre ayarlanır (AutoSize). Böylece ekran ölçeği %150-%200 olsa da yazılar kesilmez.
        var soruAlt = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, Margin = Padding.Empty, AutoSize = true };
        soruAlt.Controls.Add(Kayitli(Buton("Sor  (Ctrl+Enter)", async (_, _) => await SoruSorAsync(), 160)));
        _btnSesli = Kayitli(Buton(SesliSorMetni, async (_, _) => await SesliSorTiklandiAsync(), 130));
        soruAlt.Controls.Add(_btnSesli);
        soruAlt.Controls.Add(Kayitli(Buton("Temizle", (_, _) => _txtSoru.Text = "", 90)));
        _lblKarakter.Dock = DockStyle.None;
        _lblKarakter.AutoSizeMode = DevExpress.XtraEditors.LabelAutoSizeMode.Default;
        _lblKarakter.Margin = new Padding(8, 18, 0, 0);
        soruAlt.Controls.Add(_lblKarakter);
        _kaydedici.KayitBitti += (wav, sure, hata) => _ = KayitBittiAsync(wav, sure, hata);
        Disposed += (_, _) => _kaydedici.Dispose();

        var soruTablo = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(8) };
        soruTablo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));   // Tek sütun: genişliği panele eşit (içeriğe göre taşmasın)
        soruTablo.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        soruTablo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        soruTablo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        soruTablo.Controls.Add(_txtSoru, 0, 0);
        soruTablo.Controls.Add(ornekler, 0, 1);
        soruTablo.Controls.Add(soruAlt, 0, 2);

        // --- Bayi analizi
        _lkpBayi.Properties.NullText = "Bayi seçin";
        _lkpBayi.Properties.SearchMode = SearchMode.AutoFilter;
        _lkpBayi.Properties.ShowHeader = false;
        _lkpBayi.Properties.Appearance.Font = Yazi(10.5F);
        _lkpBayi.Properties.Appearance.Options.UseFont = true;
        _lkpBayi.Dock = DockStyle.Fill;
        _lkpBayi.Margin = new Padding(0, 6, 0, 6);

        var bayiButonlari = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, Margin = Padding.Empty, AutoSize = true };
        bayiButonlari.Controls.Add(Kayitli(Buton("Risk yorumu", async (_, _) => await BayiAnaliziAsync(risk: true), 130)));
        bayiButonlari.Controls.Add(Kayitli(Buton("Sipariş tahmini", async (_, _) => await BayiAnaliziAsync(risk: false), 140)));

        var bayiTablo = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(8) };
        bayiTablo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));   // Tek sütun: genişliği panele eşit (içeriğe göre taşmasın)
        bayiTablo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        bayiTablo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        bayiTablo.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        bayiTablo.Controls.Add(_lkpBayi, 0, 0);
        bayiTablo.Controls.Add(bayiButonlari, 0, 1);
        bayiTablo.Controls.Add(Etiket("Risk yorumu: bakiye, vadesi geçen borç ve son 6 ayın siparişlerine bakar.\n" +
                                      "Sipariş tahmini: son 6 aya bakarak gelecek ay hangi ürünlerden ne kadar alacağını tahmin eder.",
                                      9.5F, FontStyle.Regular, SonukYazi), 0, 2);

        var sol = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
        sol.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));   // Tek sütun: genişliği panele eşit (içeriğe göre taşmasın)
        sol.RowStyles.Add(new RowStyle(SizeType.Percent, 58F));
        sol.RowStyles.Add(new RowStyle(SizeType.Percent, 42F));
        sol.Controls.Add(Grup("Asistana soru sorun", soruTablo), 0, 0);
        sol.Controls.Add(Grup("Bayi analizi", bayiTablo), 0, 1);

        // --- Cevap
        _txtCevap.Properties.ReadOnly = true;
        _txtCevap.Properties.ScrollBars = ScrollBars.Vertical;
        _txtCevap.Properties.WordWrap = true;
        _txtCevap.Properties.Appearance.Font = Yazi(11F);
        _txtCevap.Properties.Appearance.Options.UseFont = true;
        _txtCevap.Dock = DockStyle.Fill;
        _lblDurum = Etiket("Bir soru sorun veya bayi seçip analiz isteyin.", 10F, FontStyle.Italic, SonukYazi);
        _lblDurum.Dock = DockStyle.Top;
        _lblDurum.Padding = new Padding(4, 4, 0, 8);
        var cevapAlt = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 6, 0, 0) };
        cevapAlt.Controls.Add(Buton("Kopyala", (_, _) => { if (_txtCevap.Text.Length > 0) Clipboard.SetText(_txtCevap.Text); }, 100));
        var cevapPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8) };
        cevapPanel.Controls.Add(_txtCevap);
        cevapPanel.Controls.Add(cevapAlt);
        cevapPanel.Controls.Add(_lblDurum);

        var govde = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        govde.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42F));
        govde.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58F));
        govde.Controls.Add(sol, 0, 0);
        govde.Controls.Add(Grup("Cevap", cevapPanel), 1, 0);

        var ust = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, Margin = Padding.Empty, AutoSize = true };
        var baslik = Baslik("Yapay Zeka Asistanı");
        baslik.AutoSizeMode = DevExpress.XtraEditors.LabelAutoSizeMode.Default;   // Yükseklik de yazıya göre (kesilmesin)
        ust.Controls.Add(baslik);
        var uyari = Etiket("Cevaplar yapay zekâ tarafından üretilir; önemli kararlardan önce raporlardan kontrol edin.",
                           9.5F, FontStyle.Regular, SonukYazi);
        uyari.Dock = DockStyle.None;
        uyari.AutoSizeMode = DevExpress.XtraEditors.LabelAutoSizeMode.Default;   // Tam metin görünsün ("Cevaplar ya..." diye kesilmesin)
        uyari.Margin = new Padding(8, 22, 0, 0);
        ust.Controls.Add(uyari);

        var yerlesim = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(18, 10, 18, 12) };
        yerlesim.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));   // Tek sütun: genişliği panele eşit (içeriğe göre taşmasın)
        yerlesim.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        yerlesim.Controls.Add(ust, 0, 0);
        yerlesim.Controls.Add(govde, 0, 1);
        Controls.Add(yerlesim);

        Load += async (_, _) => { if (!DesignMode) await BayileriYukleAsync(); };
    }

    // Yapay zeka çalışırken tıklanmaması gereken butonları listeye ekler.
    private SimpleButton Kayitli(SimpleButton b)
    {
        _butonlar.Add(b);
        return b;
    }

    // ---------- SESLİ SORU ----------
    // 1. basış: Kayıt başlar, düğme "Durdur" olur. 2. basış (veya 30 sn dolunca): Kayıt durur,
    // ses yapay zekayla yazıya çevrilir ve soru kutusuna yazılır. Kullanıcı kontrol edip "Sor"a kendisi basar.
    private Task SesliSorTiklandiAsync()
    {
        if (_kaydedici.KaydediyorMu)
        {
            _btnSesli.Enabled = false;   // Sonuç gelene kadar tekrar basılmasın
            _lblDurum.Text = "Kayıt durduruluyor...";
            _kaydedici.Durdur();
            return Task.CompletedTask;
        }

        string? hata = _kaydedici.Baslat();
        if (hata != null) { Hata(hata); return Task.CompletedTask; }

        // Kayıt sırasında diğer düğmeler kapalı, sadece "Durdur" açık.
        foreach (var b in _butonlar) b.Enabled = b == _btnSesli;
        _btnSesli.Text = DurdurMetni;
        _lblDurum.Text = $"Dinleniyor... Sorunuzu söyleyin, bitince \"Durdur\"a basın (en fazla {SesKurallari.MaksSure.TotalSeconds:0} sn).";
        return Task.CompletedTask;
    }

    // Kayıt bitince (elle veya 30 sn dolunca) çağrılır.
    private async Task KayitBittiAsync(byte[] wav, TimeSpan sure, string? kayitHatasi)
    {
        if (IsDisposed) return;
        _btnSesli.Text = SesliSorMetni;
        try
        {
            if (kayitHatasi != null) { _lblDurum.Text = "Ses kaydı alınamadı."; Hata(kayitHatasi); return; }

            foreach (var b in _butonlar) b.Enabled = false;
            _lblDurum.Text = $"Ses yazıya çevriliyor ({sure.TotalSeconds:N0} sn kayıt)...";
            KapsamiYenile();
            var sonuc = await Servis<YapayZekaAsistani>().SesiYaziyaCevirAsync(wav, sure);
            if (IsDisposed) return;
            if (!sonuc.Basarili) { _lblDurum.Text = "Ses yazıya çevrilemedi."; Hata(sonuc.Mesaj); return; }

            // Otomatik gönderme yok: Metni kutuya yaz, kullanıcı kontrol edip "Sor"a bassın.
            string metin = sonuc.Veri ?? "";
            _txtSoru.Text = metin;
            _txtSoru.Focus();
            _txtSoru.SelectionStart = metin.Length;
            _lblDurum.Text = "Sesiniz yazıya çevrildi. Kontrol edip \"Sor\"a basın.";
        }
        catch (Exception ex)
        {
            if (!IsDisposed) { _lblDurum.Text = "Ses yazıya çevrilemedi."; Hata("Sesli soru çalışmadı:\n" + ex.GetBaseException().Message); }
        }
        finally
        {
            if (!IsDisposed) foreach (var b in _butonlar) b.Enabled = true;
        }
    }

    private async Task BayileriYukleAsync()
    {
        try
        {
            var sonuc = await Servis<BayiServisi>().ListeleAsync();
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            _lkpBayi.Properties.DataSource = sonuc.Veri!
                .OrderBy(b => b.Unvan)
                .Select(b => new Secenek(b.Id, $"{b.Unvan} ({b.BayiKodu})"))
                .ToList();
            _lkpBayi.Properties.DisplayMember = nameof(Secenek.Ad);
            _lkpBayi.Properties.ValueMember = nameof(Secenek.Id);
            _lkpBayi.Properties.Columns.Clear();
            _lkpBayi.Properties.Columns.Add(new LookUpColumnInfo(nameof(Secenek.Ad), "Bayi"));
        }
        catch (Exception ex)
        {
            Hata("Bayi listesi yüklenemedi:\n" + ex.GetBaseException().Message);
        }
    }

    private async Task SoruSorAsync()
    {
        if (_kaydedici.KaydediyorMu) return;   // Ses kaydı sürerken (Ctrl+Enter ile) soru gönderilmesin
        string soru = _txtSoru.Text.Trim();
        if (soru.Length == 0) { Hata("Lütfen bir soru yazın."); return; }
        await CalistirAsync($"Soru: {soru}", () => Servis<YapayZekaAsistani>().SoruSorAsync(soru));
    }

    private async Task BayiAnaliziAsync(bool risk)
    {
        if (_lkpBayi.EditValue is not int bayiId) { Hata("Önce bir bayi seçin."); return; }
        string bayi = _lkpBayi.Text;
        var asistan = Servis<YapayZekaAsistani>();
        await CalistirAsync(risk ? $"Risk yorumu: {bayi}" : $"Sipariş tahmini: {bayi}",
                            () => risk ? asistan.RiskYorumuAsync(bayiId) : asistan.SiparisTahminiAsync(bayiId));
    }

    // Ortak akış: Butonları kapat, "düşünüyor" yaz, cevabı göster, süreyi yaz.
    private async Task CalistirAsync(string baslik, Func<Task<IslemSonucu<string>>> istek)
    {
        foreach (var b in _butonlar) b.Enabled = false;
        _lblDurum.Text = $"{baslik}  •  Yapay zekâ düşünüyor...";
        _txtCevap.Text = "";
        var sure = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            KapsamiYenile();
            var sonuc = await istek();
            sure.Stop();
            if (!sonuc.Basarili)
            {
                _lblDurum.Text = $"{baslik}  •  Cevap alınamadı.";
                Hata(sonuc.Mesaj);
                return;
            }
            _txtCevap.Text = (sonuc.Veri ?? "").Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
            _lblDurum.Text = $"{baslik}  •  {sure.Elapsed.TotalSeconds:N1} sn";
        }
        catch (Exception ex)
        {
            _lblDurum.Text = $"{baslik}  •  Hata oluştu.";
            Hata("Yapay zekâya ulaşılamadı:\n" + ex.GetBaseException().Message);
        }
        finally
        {
            if (!IsDisposed) foreach (var b in _butonlar) b.Enabled = true;
        }
    }

    public sealed record Secenek(int Id, string Ad);
}
