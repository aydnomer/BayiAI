using BayiAI.Business.Servisler;
using BayiAI.Business.YapayZeka;
using BayiAI.Core;
using BayiAI.UI.Altyapi;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using static BayiAI.UI.Altyapi.Gorunum;

namespace BayiAI.UI.Formlar;

// Yapay zeka asistanı ekranı.
// Üstte serbest soru (firma verileri, hesaplama, yazı ve genel sorular; önceki soruları hatırlar), altında bayi seçip risk yorumu
// veya gelecek ay sipariş tahmini. Cevap sağdaki kutuda görünür. Yapay zeka hiçbir kaydı değiştiremez.
public class YapayZekaKontrol : TemelKontrol
{
    private static readonly string[] OrnekSorular =
    {
        "En büyük bayimiz kim?",
        "Kimin siparişi azaldı?",
        "Bu ay en çok ne sattık?",
        "Kimin borcu riskli?",
        "Bugünün en önemli 3 işi ne?",
    };

    private readonly MemoEdit _txtSoru = new();
    private readonly LookUpEdit _lkpBayi = new();
    private readonly MemoEdit _txtCevap = new();
    private readonly LabelControl _lblDurum;
    private readonly LabelControl _lblKarakter;
    private readonly List<SimpleButton> _butonlar = new();
    // Bu sohbetin soruları ve cevapları (eskiden yeniye). Ekran kapanınca veya "Yeni sohbet"te silinir.
    private readonly List<SoruCevap> _sohbet = new();

    // Sesli soru: Mikrofon kaydı ve düğmesi.
    private const string SesliSorMetni = "🎤 Sesli sor";
    private const string DurdurMetni = "⏹ Durdur";
    private readonly MikrofonKaydedici _kaydedici = new();
    private readonly SimpleButton _btnSesli;

    public YapayZekaKontrol()
    {
        // --- Serbest soru
        _txtSoru.Properties.MaxLength = YapayZekaAsistani.MaksSoruUzunlugu;
        _txtSoru.Properties.NullValuePrompt = "Soru sorun, hesap yaptırın veya yazı yazdırın. Örnek: 25 koli kola %10 iskontoyla KDV dahil ne tutar?";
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

        // Hazır örnek sorular: Tıklanabilir "çip"ler (açık mavi, yuvarlak hatlı küçük düğmeler).
        var ornekler = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, Margin = new Padding(0, 6, 0, 0) };
        foreach (var ornek in OrnekSorular)
            ornekler.Controls.Add(Cip(ornek, () => { _txtSoru.Text = ornek; _txtSoru.Focus(); }));

        // Aksiyon satırı: Solda karakter sayacı; sağda Temizle, Sesli sor ve birincil (mavi) Gönder.
        // Düğmeler yazıya göre büyür; dar alanda alt satıra geçer (kesilmez, üst üste binmez).
        var dugmeler = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, Margin = Padding.Empty, FlowDirection = FlowDirection.RightToLeft };
        dugmeler.Controls.Add(Kayitli(Buton("Gönder  (Ctrl+Enter)", async (_, _) => await SoruSorAsync(), 150, DugmeTuru.Birincil)));
        _btnSesli = Kayitli(Buton(SesliSorMetni, async (_, _) => await SesliSorTiklandiAsync(), 110));
        dugmeler.Controls.Add(_btnSesli);
        dugmeler.Controls.Add(Kayitli(Buton("Temizle", (_, _) => _txtSoru.Text = "", 90)));
        // Sayaç, düğmelerin ilk satırıyla aynı hizada (üstte) dursun.
        _lblKarakter.Margin = new Padding(4, 8, 0, 0);
        _lblKarakter.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Top;
        _lblKarakter.Padding = new Padding(0, 10, 0, 0);

        var soruAlt = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        soruAlt.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80));
        soruAlt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        soruAlt.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        soruAlt.Controls.Add(_lblKarakter, 0, 0);
        soruAlt.Controls.Add(dugmeler, 1, 0);
        _kaydedici.KayitBitti += (wav, sure, hata) => _ = KayitBittiAsync(wav, sure, hata);
        Disposed += (_, _) => _kaydedici.Dispose();

        var soruTablo = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(8) };
        soruTablo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));   // Tek sütun: genişliği panele eşit (içeriğe göre taşmasın)
        soruTablo.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        var orneklerSatiri = new RowStyle(SizeType.Absolute, 40);
        var dugmeSatiri = new RowStyle(SizeType.Absolute, 48);
        soruTablo.RowStyles.Add(orneklerSatiri);
        soruTablo.RowStyles.Add(dugmeSatiri);
        soruTablo.Controls.Add(_txtSoru, 0, 0);
        soruTablo.Controls.Add(ornekler, 0, 1);
        soruTablo.Controls.Add(soruAlt, 0, 2);
        // Çip ve düğme satırlarının yüksekliği, içerik kaç satıra sarıldıysa ona göre ayarlanır.
        SatiriIcerigeUydur(orneklerSatiri, ornekler);
        SatiriIcerigeUydur(dugmeSatiri, dugmeler, soruAlt);

        // --- Bayi analizi
        _lkpBayi.Properties.NullText = "Bayi seçin";
        _lkpBayi.Properties.SearchMode = SearchMode.AutoFilter;
        _lkpBayi.Properties.ShowHeader = false;
        _lkpBayi.Properties.Appearance.Font = Yazi(10.5F);
        _lkpBayi.Properties.Appearance.Options.UseFont = true;
        _lkpBayi.Dock = DockStyle.Fill;
        _lkpBayi.Margin = new Padding(0, 6, 0, 6);

        // Analiz düğmeleri: Yan yana, eşit genişlikte (her biri satırın yarısı).
        var bayiButonlari = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 4, 0, 4), AutoSize = true };
        bayiButonlari.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        bayiButonlari.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        bayiButonlari.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        bayiButonlari.Controls.Add(EsitGenislik(Kayitli(Buton("Risk Yorumu", async (_, _) => await BayiAnaliziAsync(risk: true), 130, DugmeTuru.Birincil)), sag: 4), 0, 0);
        bayiButonlari.Controls.Add(EsitGenislik(Kayitli(Buton("Satış Tahmini", async (_, _) => await BayiAnaliziAsync(risk: false), 130, DugmeTuru.Birincil)), sol: 4), 1, 0);

        var bayiTablo = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(8) };
        bayiTablo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));   // Tek sütun: genişliği panele eşit (içeriğe göre taşmasın)
        bayiTablo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        bayiTablo.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        bayiTablo.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        bayiTablo.Controls.Add(_lkpBayi, 0, 0);
        bayiTablo.Controls.Add(bayiButonlari, 0, 1);
        bayiTablo.Controls.Add(BilgiKutusu("Risk Yorumu: bakiye, vadesi geçen borç ve son 6 ayın siparişlerine bakar.\n" +
                                           "Satış Tahmini: son 6 aya bakarak bayinin gelecek ay hangi ürünlerden ne kadar alacağını tahmin eder."), 0, 2);

        var sol = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
        sol.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));   // Tek sütun: genişliği panele eşit (içeriğe göre taşmasın)
        sol.RowStyles.Add(new RowStyle(SizeType.Percent, 64F));
        sol.RowStyles.Add(new RowStyle(SizeType.Percent, 36F));
        sol.Controls.Add(Grup("Asistana soru sorun", soruTablo), 0, 0);
        sol.Controls.Add(Grup("Bayi analizi", bayiTablo), 0, 1);

        // --- Cevap
        _txtCevap.Properties.ReadOnly = true;
        _txtCevap.Properties.ScrollBars = ScrollBars.Vertical;
        _txtCevap.Properties.WordWrap = true;
        _txtCevap.Properties.Appearance.Font = Yazi(11F);
        _txtCevap.Properties.Appearance.Options.UseFont = true;
        _txtCevap.Dock = DockStyle.Fill;
        // Soru özeti bandı: Hangi soruya / analize cevap verildiği ve süresi (açık gri zeminli, yazı kesilmez).
        _lblDurum = Etiket("Bir soru sorun veya bayi seçip analiz isteyin.", 10F, FontStyle.Italic, SonukYazi);
        _lblDurum.Dock = DockStyle.Top;
        _lblDurum.AutoSizeMode = DevExpress.XtraEditors.LabelAutoSizeMode.Vertical;
        _lblDurum.AutoEllipsis = false;
        _lblDurum.Padding = new Padding(10, 8, 10, 8);
        _lblDurum.Appearance.BackColor = Tema.TabloBaslik;
        _lblDurum.Appearance.Options.UseBackColor = true;
        _lblDurum.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        var cevapAlt = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 6, 0, 0) };
        cevapAlt.Controls.Add(Buton("Kopyala", (_, _) => { if (_txtCevap.Text.Length > 0) Clipboard.SetText(_txtCevap.Text); }, 100));
        cevapAlt.Controls.Add(Kayitli(Buton("Yeni sohbet", (_, _) => YeniSohbet(), 120)));
        var cevapPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(8) };
        cevapPanel.Controls.Add(_txtCevap);
        cevapPanel.Controls.Add(cevapAlt);
        cevapPanel.Controls.Add(_lblDurum);

        var govde = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        govde.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        govde.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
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

    // Örnek soru çipi: Açık mavi zemin, koyu mavi yazı; yazıya göre genişler.
    private static SimpleButton Cip(string metin, Action tikla)
    {
        var c = new SimpleButton { Text = metin, AutoSize = true, Cursor = Cursors.Hand, Margin = new Padding(0, 4, 8, 4), Padding = new Padding(10, 3, 10, 3) };
        c.Appearance.Font = Yazi(9.5F);
        c.Appearance.BackColor = Tema.MaviAcik;
        c.Appearance.ForeColor = Tema.VurguKoyu;
        c.Appearance.BorderColor = Tema.MaviAcik;
        c.Appearance.Options.UseFont = true;
        c.Appearance.Options.UseBackColor = true;
        c.Appearance.Options.UseForeColor = true;
        c.Appearance.Options.UseBorderColor = true;
        c.AppearanceHovered.BackColor = Color.FromArgb(191, 219, 254);
        c.AppearanceHovered.Options.UseBackColor = true;
        c.Click += (_, _) => tikla();
        return c;
    }

    // Akış panelinin (FlowLayoutPanel) içeriği genişliğe göre kaç satıra sarıldıysa, tablodaki satırını o kadar yükseltir.
    // (AutoSize akış panelleri tablo içinde kendini daraltıp her öğeyi ayrı satıra diziyordu; bu yöntem o sorunu önler.)
    // dis: Akış paneli başka bir panelin içindeyse (boşluksuz), satır yüksekliği o dış panelin satırıdır.
    // Yükseklik, panelin o anki GENİŞLİĞİNDE kaç satıra sarılacağı hesaplanarak bulunur.
    private void SatiriIcerigeUydur(RowStyle satir, FlowLayoutPanel akis, Control? dis = null)
    {
        // Ekran ölçeklendikten sonra (Load) bir kez daha hesapla: Ölçekleme sabit satır yüksekliklerini de büyütüyor.
        Load += (_, _) => BeginInvoke(Uydur);
        void Uydur()
        {
            // Sarmayı kendimiz hesaplıyoruz (Gorunum.AkisYuksekligi): Öğeler sırayla dizilir, sığmayan alt satıra geçer.
            int yukseklik = AkisYuksekligi(akis);
            if (yukseklik <= 0) return;
            float yeni = yukseklik + akis.Margin.Vertical + (dis?.Margin.Vertical ?? 0);
            if (Math.Abs(satir.Height - yeni) <= 1) return;
            satir.Height = yeni;
            // Satır yüksekliği değişince tablo kendiliğinden yeniden dizilmiyor: Satırın sahibi olan tabloyu bulup dizdir.
            for (Control? c = akis.Parent; c != null; c = c.Parent)
                if (c is TableLayoutPanel t && t.RowStyles.Contains(satir))
                {
                    // Pencere henüz oluşmadıysa bekle; Load sonrası hesaplama zaten tekrar yapılıyor.
                    if (t.IsHandleCreated) t.BeginInvoke(t.PerformLayout);
                    break;
                }
        }
        akis.SizeChanged += (_, _) => Uydur();
        akis.Layout += (_, _) => Uydur();
    }

    // Düğmeyi bulunduğu hücreyi yatayda dolduracak hale getirir (eşit genişlikli düğmeler için).
    private static SimpleButton EsitGenislik(SimpleButton b, int sol = 0, int sag = 0)
    {
        b.Dock = DockStyle.Fill;
        b.Margin = new Padding(sol, 4, sag, 4);
        return b;
    }

    // Açık mavi zeminli, madde işaretli bilgi kutusu (açıklama metinleri için). Uzun metin alt satıra geçer.
    private static Control BilgiKutusu(string metin)
    {
        var panel = new Panel { Dock = DockStyle.Top, Margin = new Padding(0, 8, 0, 0), BackColor = Tema.MaviAcik, Padding = new Padding(12, 10, 12, 10) };
        var lbl = Etiket("• " + metin.Replace("\n", "\n• "), 9.5F, FontStyle.Regular, Tema.KartBasligiYazi);
        lbl.AutoSizeMode = DevExpress.XtraEditors.LabelAutoSizeMode.Vertical;
        lbl.AutoEllipsis = false;
        lbl.Dock = DockStyle.Top;
        lbl.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        lbl.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Top;
        lbl.Appearance.BackColor = Tema.MaviAcik;
        lbl.Appearance.Options.UseBackColor = true;
        panel.Controls.Add(lbl);
        // Panel yüksekliği yazıya göre: etiket büyüdükçe panel de büyüsün.
        lbl.SizeChanged += (_, _) => panel.Height = lbl.Height + panel.Padding.Vertical;
        return panel;
    }

    // Yapay zeka çalışırken tıklanmaması gereken butonları listeye ekler.
    private SimpleButton Kayitli(SimpleButton b)
    {
        _butonlar.Add(b);
        return b;
    }

    // ---------- SESLİ SORU ----------
    // 1. basış: Kayıt başlar, düğme "Durdur" olur. 2. basış (veya 30 sn dolunca): Kayıt durur,
    // ses yapay zekayla yazıya çevrilir ve soru kutusuna yazılır. Kullanıcı kontrol edip "Gönder"e kendisi basar.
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

            // Otomatik gönderme yok: Metni kutuya yaz, kullanıcı kontrol edip "Gönder"e bassın.
            string metin = sonuc.Veri ?? "";
            _txtSoru.Text = metin;
            _txtSoru.Focus();
            _txtSoru.SelectionStart = metin.Length;
            _lblDurum.Text = "Sesiniz yazıya çevrildi. Kontrol edip \"Gönder\"e basın.";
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
        // Önceki sorular da gönderilir: "Peki borcu ne kadar?" gibi devam soruları anlaşılsın.
        bool oldu = await CalistirAsync(soru, () => Servis<YapayZekaAsistani>().SoruSorAsync(soru, _sohbet.ToList()));
        // Cevap geldiyse kutu yeni soruya hazır olsun; hata olduysa soru kalsın, tekrar gönderilebilsin.
        if (oldu && !IsDisposed) { _txtSoru.Text = ""; _txtSoru.Focus(); }
    }

    // Sohbeti sıfırlar: Yapay zeka önceki soruları artık dikkate almaz.
    private void YeniSohbet()
    {
        _sohbet.Clear();
        _txtCevap.Text = "";
        _lblDurum.Text = "Bir soru sorun veya bayi seçip analiz isteyin.";
        _txtSoru.Focus();
    }

    // Sohbetin tamamını yazar ve son sorunun başına kaydırır.
    private void SohbetiGoster()
    {
        string Metin(SoruCevap s) => $"SORU: {s.Soru}\n\n{s.Cevap}";
        string Satirla(string m) => m.Replace("\r\n", "\n").Replace("\n", Environment.NewLine);
        const string ayrac = "\n\n────────────────────\n\n";
        string oncekiler = Satirla(string.Concat(_sohbet.SkipLast(1).Select(s => Metin(s) + ayrac)));
        _txtCevap.Text = oncekiler + Satirla(Metin(_sohbet[^1]));
        // Önce en sona, sonra son sorunun başına git: Uzun cevabın başı görünür kalsın.
        _txtCevap.SelectionStart = _txtCevap.Text.Length;
        _txtCevap.ScrollToCaret();
        _txtCevap.SelectionStart = oncekiler.Length;
        _txtCevap.SelectionLength = 0;
        _txtCevap.ScrollToCaret();
    }

    private async Task BayiAnaliziAsync(bool risk)
    {
        if (_lkpBayi.EditValue is not int bayiId) { Hata("Önce bir bayi seçin."); return; }
        string bayi = _lkpBayi.Text;
        // Asistan burada değil, istek çalışırken alınır: CalistirAsync önce veritabanı bağlantısını yeniler,
        // önceden alınan asistan kapatılmış bağlantıyla kalır ve hata verirdi.
        await CalistirAsync(risk ? $"Risk yorumu: {bayi}" : $"Satış tahmini: {bayi}",
                            () => risk ? Servis<YapayZekaAsistani>().RiskYorumuAsync(bayiId) : Servis<YapayZekaAsistani>().SiparisTahminiAsync(bayiId));
    }

    // Ortak akış: Butonları kapat, "düşünüyor" yaz, cevabı sohbete ekle, süreyi yaz. Cevap geldiyse true döner.
    private async Task<bool> CalistirAsync(string baslik, Func<Task<IslemSonucu<string>>> istek)
    {
        foreach (var b in _butonlar) b.Enabled = false;
        _lblDurum.Text = $"{baslik}  •  Yapay zekâ düşünüyor...";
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
                return false;
            }
            _sohbet.Add(new SoruCevap(baslik, sonuc.Veri ?? ""));
            SohbetiGoster();
            // Cevabın hangi yapay zekadan geldiği de yazılır: "• Gemini" veya "• Yerel model (Ollama)".
            _lblDurum.Text = $"{baslik}  •  {sure.Elapsed.TotalSeconds:N1} sn  •  {Servis<YapayZekaAsistani>().SonKaynak}";
            return true;
        }
        catch (Exception ex)
        {
            _lblDurum.Text = $"{baslik}  •  Hata oluştu.";
            Hata("Yapay zekâya ulaşılamadı:\n" + ex.GetBaseException().Message);
            return false;
        }
        finally
        {
            if (!IsDisposed) foreach (var b in _butonlar) b.Enabled = true;
        }
    }

    public sealed record Secenek(int Id, string Ad);
}
