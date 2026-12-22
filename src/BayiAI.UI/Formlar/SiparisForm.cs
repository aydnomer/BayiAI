using BayiAI.Business.Servisler;
using BayiAI.UI.Altyapi;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using static BayiAI.UI.Altyapi.Gorunum;

namespace BayiAI.UI.Formlar;

// Yeni sipariş penceresi.
// Bayi seçilir, ürünler miktarıyla eklenir. Her değişiklikte fiyatlar (özel fiyat veya bayi iskontosu),
// KDV, toplamlar ve risk limiti serviste hesaplanıp gösterilir (önizleme; kaydetmez).
// Onay bekleyen bir siparişle açılırsa düzenleme penceresi olur: Bayi kilitli, kalemler dolu gelir.
// "Kaydet" denince aynı kurallar tekrar kontrol edilip sipariş "Onay bekliyor" durumunda kaydedilir.
public class SiparisForm : TemelForm
{
    // Ekranda tutulan taslak: Ürün → miktar. Fiyatlar her zaman servisten gelir.
    private readonly List<SiparisKalemGirdi> _taslak = new();
    private List<UrunSecenek> _urunler = new();
    private List<BayiSecenek> _bayiler = new();

    // Düzenlenen sipariş; yeni siparişte null.
    private readonly SiparisListeSatiri? _duzenlenen;

    private readonly LookUpEdit _lkpBayi = new();
    private readonly LabelControl _lblBayiBilgi;
    private readonly LookUpEdit _lkpUrun = new() { Width = 380 };
    private readonly SpinEdit _spnMiktar = new() { Width = 90 };
    private readonly GridControl _grid;
    private readonly GridView _gv;
    private readonly TextEdit _txtAciklama = new();
    private readonly LabelControl _lblAra, _lblIskonto, _lblKdv, _lblGenel, _lblRisk;
    private readonly SimpleButton _btnKaydet;

    // Kaydedilen siparişin Id'si (liste ekranı bu satıra odaklansın diye).
    public int? KaydedilenId { get; private set; }

    public SiparisForm(SiparisListeSatiri? duzenlenen = null)
    {
        _duzenlenen = duzenlenen;
        Text = duzenlenen is null ? "Yeni Sipariş" : $"Siparişi Düzenle: {duzenlenen.SiparisNo}";
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ClientSize = new Size(1000, 680);
        MinimumSize = new Size(880, 560);
        Font = Yazi(10F);

        // --- Bayi
        _lkpBayi.Properties.NullText = "Bayi seçin";
        _lkpBayi.Properties.SearchMode = SearchMode.AutoFilter;
        _lkpBayi.Properties.ShowHeader = false;
        _lkpBayi.EditValueChanged += async (_, _) => { BayiBilgisiGoster(); await OnizleAsync(); };
        _lblBayiBilgi = Etiket("", 10F, FontStyle.Regular, SonukYazi);

        // --- Ürün ekleme çubuğu
        _lkpUrun.Properties.NullText = "Ürün seçin (kod veya ad yazın)";
        _lkpUrun.Properties.SearchMode = SearchMode.AutoFilter;
        _lkpUrun.Margin = new Padding(0, 13, 12, 0);
        _spnMiktar.Properties.IsFloatValue = false;
        _spnMiktar.Properties.MinValue = 1;
        _spnMiktar.Properties.MaxValue = 1_000_000;
        _spnMiktar.Value = 1;
        _spnMiktar.Margin = new Padding(0, 13, 12, 0);
        foreach (var e in new BaseEdit[] { _lkpBayi, _lkpUrun, _spnMiktar, _txtAciklama })
        {
            e.Properties.Appearance.Font = Yazi(10.5F);
            e.Properties.Appearance.Options.UseFont = true;
        }
        var ekleCubugu = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        ekleCubugu.Controls.AddRange(new Control[]
        {
            FiltreEtiketi("Ürün"), _lkpUrun,
            FiltreEtiketi("Miktar"), _spnMiktar,
            Buton("Ekle", async (_, _) => await EkleAsync(), 90),
            Buton("Seçiliyi çıkar", async (_, _) => await CikarAsync(), 130),
        });

        // --- Kalemler (önizleme)
        (_grid, _gv) = Tablo();
        Sutun(_gv, nameof(SiparisKalemSatiri.UrunKodu), "Kod");
        Sutun(_gv, nameof(SiparisKalemSatiri.UrunAd), "Ürün");
        Sutun(_gv, nameof(SiparisKalemSatiri.Miktar), "Miktar", "N0");
        Sutun(_gv, nameof(SiparisKalemSatiri.BirimFiyat), "Birim fiyat (TL)", "N2");
        Sutun(_gv, nameof(SiparisKalemSatiri.OzelFiyatli), "Özel fiyat");
        Sutun(_gv, nameof(SiparisKalemSatiri.IskontoOrani), "İskonto %", "N2");
        Sutun(_gv, nameof(SiparisKalemSatiri.Tutar), "Tutar (TL)", "N2");
        Sutun(_gv, nameof(SiparisKalemSatiri.KdvOrani), "KDV %", "N0");
        Sutun(_gv, nameof(SiparisKalemSatiri.SatirToplam), "Toplam (TL)", "N2");
        _gv.Columns[nameof(SiparisKalemSatiri.UrunAd)].Width = 240;
        // Satıra çift tıklanınca o ürün ekleme çubuğuna gelir (miktarı değiştirmek için).
        _gv.DoubleClick += (_, _) =>
        {
            if (_gv.GetFocusedRow() is not SiparisKalemSatiri k) return;
            _lkpUrun.EditValue = k.UrunId;
            _spnMiktar.Value = k.Miktar;
        };

        // --- Açıklama ve toplamlar
        _txtAciklama.Properties.MaxLength = 500;
        _txtAciklama.Properties.NullValuePrompt = "Sipariş notu (isteğe bağlı)";
        _txtAciklama.Dock = DockStyle.Fill;

        var toplamlar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 2, Margin = Padding.Empty };
        for (int i = 0; i < 4; i++) toplamlar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        toplamlar.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        toplamlar.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        _lblAra = ToplamKutusu(toplamlar, 0, "Ara toplam");
        _lblIskonto = ToplamKutusu(toplamlar, 1, "İskonto");
        _lblKdv = ToplamKutusu(toplamlar, 2, "KDV");
        _lblGenel = ToplamKutusu(toplamlar, 3, "Genel toplam");
        _lblGenel.Appearance.ForeColor = Vurgu;
        _lblGenel.Appearance.Options.UseForeColor = true;

        _lblRisk = Etiket("", 10.5F, FontStyle.Bold, Kirmizi);
        _lblRisk.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;

        // --- Alt butonlar
        _btnKaydet = Buton("Siparişi kaydet", async (_, _) => await KaydetAsync(), 150);
        _btnKaydet.Enabled = false;
        var btnVazgec = Buton("Vazgeç", (_, _) => Close(), 110);
        btnVazgec.DialogResult = DialogResult.Cancel;
        var alt = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, Margin = Padding.Empty };
        alt.Controls.AddRange(new Control[] { btnVazgec, _btnKaydet });

        // --- Bayi satırı: Etiket | seçim | bilgi
        var bayiSatiri = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, Margin = Padding.Empty };
        bayiSatiri.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 60));
        bayiSatiri.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 380));
        bayiSatiri.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        _lkpBayi.Dock = DockStyle.Fill;
        _lkpBayi.Margin = new Padding(0, 12, 12, 0);
        _lblBayiBilgi.Margin = new Padding(6, 0, 0, 0);
        bayiSatiri.Controls.Add(Etiket("Bayi *", 10.5F, FontStyle.Bold), 0, 0);
        bayiSatiri.Controls.Add(_lkpBayi, 1, 0);
        bayiSatiri.Controls.Add(_lblBayiBilgi, 2, 0);

        // --- Ana yerleşim
        var yerlesim = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 7, Padding = new Padding(16, 8, 16, 10) };
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));    // bayi
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));    // ürün ekle
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));   // kalemler
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));    // açıklama
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 70));    // toplamlar
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));    // risk uyarısı
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));    // butonlar
        yerlesim.Controls.Add(bayiSatiri, 0, 0);
        yerlesim.Controls.Add(ekleCubugu, 0, 1);
        yerlesim.Controls.Add(Grup("Sipariş kalemleri", _grid), 0, 2);
        yerlesim.Controls.Add(_txtAciklama, 0, 3);
        yerlesim.Controls.Add(toplamlar, 0, 4);
        yerlesim.Controls.Add(_lblRisk, 0, 5);
        yerlesim.Controls.Add(alt, 0, 6);
        Controls.Add(yerlesim);
        CancelButton = btnVazgec;

        Load += async (_, _) => { if (!DesignMode) await ListeleriYukleAsync(); };
        ToplamlariGoster(null);
    }

    private static LabelControl ToplamKutusu(TableLayoutPanel t, int sutun, string baslik)
    {
        var deger = Etiket("0,00 TL", 15F, FontStyle.Bold);
        t.Controls.Add(Etiket(baslik, 10F, FontStyle.Bold, SonukYazi), sutun, 0);
        t.Controls.Add(deger, sutun, 1);
        return deger;
    }

    // Aktif bayiler ve aktif ürünler (stok bilgisiyle).
    private async Task ListeleriYukleAsync()
    {
        try
        {
            var bayiSonuc = await Servis<BayiServisi>().ListeleAsync();
            if (!bayiSonuc.Basarili) { Hata(bayiSonuc.Mesaj); return; }
            _bayiler = bayiSonuc.Veri!.Where(b => b.AktifMi).OrderBy(b => b.Unvan)
                .Select(b => new BayiSecenek(b.Id, $"{b.Unvan} ({b.BayiKodu})", b.IskontoOrani, b.RiskLimiti))
                .ToList();
            _lkpBayi.Properties.DataSource = _bayiler;
            _lkpBayi.Properties.DisplayMember = nameof(BayiSecenek.Ad);
            _lkpBayi.Properties.ValueMember = nameof(BayiSecenek.Id);
            _lkpBayi.Properties.Columns.Clear();
            _lkpBayi.Properties.Columns.Add(new LookUpColumnInfo(nameof(BayiSecenek.Ad), "Bayi"));

            var urunSonuc = await Servis<UrunServisi>().ListeleAsync();
            if (!urunSonuc.Basarili) { Hata(urunSonuc.Mesaj); return; }
            _urunler = urunSonuc.Veri!.Where(u => u.AktifMi).OrderBy(u => u.UrunKodu)
                .Select(u => new UrunSecenek(u.Id, $"{u.UrunKodu} - {u.Ad}", u.ListeFiyati, u.StokMiktari, u.Birim))
                .ToList();
            _lkpUrun.Properties.DataSource = _urunler;
            _lkpUrun.Properties.DisplayMember = nameof(UrunSecenek.Ad);
            _lkpUrun.Properties.ValueMember = nameof(UrunSecenek.Id);
            _lkpUrun.Properties.Columns.Clear();
            _lkpUrun.Properties.Columns.Add(new LookUpColumnInfo(nameof(UrunSecenek.Ad), "Ürün"));
            _lkpUrun.Properties.Columns.Add(new LookUpColumnInfo(nameof(UrunSecenek.ListeFiyati), "Liste fiyatı")
            { FormatType = DevExpress.Utils.FormatType.Numeric, FormatString = "N2" });
            _lkpUrun.Properties.Columns.Add(new LookUpColumnInfo(nameof(UrunSecenek.Stok), "Stok")
            { FormatType = DevExpress.Utils.FormatType.Numeric, FormatString = "N0" });

            if (_duzenlenen is not null) { await DuzenlemeyiHazirlaAsync(_duzenlenen); return; }
            if (_bayiler.Count == 0) Hata("Sipariş girilebilecek aktif bayi yok.");
        }
        catch (Exception ex)
        {
            Hata("Bayi ve ürün listesi yüklenemedi:\n" + ex.GetBaseException().Message);
        }
    }

    // Düzenleme: Siparişin kalemleri taslağa alınır. Önce taslak, sonra bayi: Bayi seçilince önizleme kendiliğinden çalışır.
    private async Task DuzenlemeyiHazirlaAsync(SiparisListeSatiri siparis)
    {
        var sonuc = await Servis<SiparisServisi>().KalemleriAsync(siparis.Id);
        if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
        if (_bayiler.All(b => b.Id != siparis.BayiId)) { Hata("Siparişin bayisi pasif durumda, sipariş düzenlenemez."); return; }

        _taslak.AddRange(sonuc.Veri!.Select(k => new SiparisKalemGirdi(k.UrunId, k.Miktar)));
        _txtAciklama.Text = siparis.Aciklama ?? "";
        _lkpBayi.EditValue = siparis.BayiId;
        _lkpBayi.Properties.ReadOnly = true;
    }

    private void BayiBilgisiGoster()
    {
        var b = _bayiler.FirstOrDefault(x => Equals(x.Id, _lkpBayi.EditValue));
        _lblBayiBilgi.Text = b is null ? ""
            : $"İskonto: %{b.IskontoOrani:N2}   •   Risk limiti: {(b.RiskLimiti > 0 ? $"{b.RiskLimiti:N2} TL" : "yok")}";
    }

    private async Task EkleAsync()
    {
        if (_lkpBayi.EditValue is not int) { Hata("Önce bayi seçin."); return; }
        if (_lkpUrun.EditValue is not int urunId) { Hata("Ürün seçin."); return; }
        int miktar = (int)_spnMiktar.Value;

        // Aynı ürün tekrar eklenirse satır çoğalmasın: Miktar güncellenir.
        int sira = _taslak.FindIndex(k => k.UrunId == urunId);
        var eski = sira >= 0 ? _taslak[sira] : null;
        if (sira >= 0) _taslak[sira] = new SiparisKalemGirdi(urunId, miktar);
        else _taslak.Add(new SiparisKalemGirdi(urunId, miktar));

        // Stok uyarısı: Sipariş girilebilir (stok onayda kontrol edilir) ama kullanıcı bilsin.
        var urun = _urunler.FirstOrDefault(u => u.Id == urunId);
        if (urun is not null && miktar > urun.Stok)
            Bilgi($"Dikkat: {urun.Ad} için stokta {urun.Stok:N0} {urun.Birim} var, {miktar:N0} isteniyor.\n" +
                  "Sipariş girilebilir ama stok gelmeden onaylanamaz.");

        if (!await OnizleAsync())
        {
            // Hatalı ekleme geri alınır.
            if (eski is null) _taslak.RemoveAll(k => k.UrunId == urunId);
            else _taslak[sira] = eski;
            await OnizleAsync();
            return;
        }
        _lkpUrun.EditValue = null;
        _spnMiktar.Value = 1;
        _lkpUrun.Focus();
    }

    private async Task CikarAsync()
    {
        if (_gv.GetFocusedRow() is not SiparisKalemSatiri k) { Bilgi("Önce listeden bir satır seçin."); return; }
        _taslak.RemoveAll(x => x.UrunId == k.UrunId);
        await OnizleAsync();
    }

    // Taslağı servise hesaplatır. Hata varsa mesaj gösterir ve false döner.
    private async Task<bool> OnizleAsync()
    {
        if (_lkpBayi.EditValue is not int bayiId || _taslak.Count == 0)
        {
            _grid.DataSource = null;
            ToplamlariGoster(null);
            return true;
        }
        try
        {
            var sonuc = await Servis<SiparisServisi>().OnizlemeAsync(bayiId, _taslak.ToList(), _duzenlenen?.Id ?? 0);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return false; }
            _grid.DataSource = sonuc.Veri!.Kalemler;
            ToplamlariGoster(sonuc.Veri);
            return true;
        }
        catch (Exception ex)
        {
            Hata("Hesaplama yapılamadı:\n" + ex.GetBaseException().Message);
            return false;
        }
    }

    private void ToplamlariGoster(SiparisOnizleme? o)
    {
        _lblAra.Text = $"{(o?.AraToplam ?? 0):N2} TL";
        _lblIskonto.Text = $"{(o?.IskontoTutari ?? 0):N2} TL";
        _lblKdv.Text = $"{(o?.KdvTutari ?? 0):N2} TL";
        _lblGenel.Text = $"{(o?.GenelToplam ?? 0):N2} TL";
        _lblRisk.Text = o?.RiskUyarisi ?? "";
        // Risk limiti aşılıyorsa kaydetme kapalı (servis zaten reddeder, kullanıcı baştan görsün).
        _btnKaydet.Enabled = o is not null && o.Kalemler.Count > 0 && o.RiskUyarisi is null;
    }

    private async Task KaydetAsync()
    {
        if (_lkpBayi.EditValue is not int bayiId) { Hata("Bayi seçilmeli."); return; }
        _btnKaydet.Enabled = false;
        try
        {
            var sonuc = _duzenlenen is null
                ? await Servis<SiparisServisi>().OlusturAsync(bayiId, _taslak.ToList(), _txtAciklama.Text)
                : await Servis<SiparisServisi>().GuncelleAsync(_duzenlenen.Id, _taslak.ToList(), _txtAciklama.Text);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            KaydedilenId = sonuc.Veri!.Id;
            Bilgi(sonuc.Mesaj);
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex)
        {
            Hata("Sipariş kaydedilemedi:\n" + ex.GetBaseException().Message);
        }
        finally
        {
            if (!IsDisposed && DialogResult != DialogResult.OK) _btnKaydet.Enabled = true;
        }
    }

    public sealed record BayiSecenek(int Id, string Ad, decimal IskontoOrani, decimal RiskLimiti);
    public sealed record UrunSecenek(int Id, string Ad, decimal ListeFiyati, int Stok, string Birim);
}
