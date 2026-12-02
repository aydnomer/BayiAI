using BayiAI.Business.Servisler;
using BayiAI.Core;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.UI.Altyapi;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;
using static BayiAI.UI.Altyapi.Gorunum;

namespace BayiAI.UI.Formlar;

// Tanımlar ekranı (Admin): Bölgeler, ürün kategorileri, kasa ve banka hesapları.
// Her sekmede solda liste, sağda düzenleme alanı var. Satır seçilince alanlar dolar;
// "Yeni" alanları boşaltır, "Kaydet" ekler veya günceller, "Sil" siler (kurallar serviste).
public class TanimlarKontrol : TemelKontrol
{
    // Düzenleme alanları
    private readonly TextEdit _txtBolgeAd = new();
    private readonly TextEdit _txtKategoriAd = new();
    private readonly LookUpEdit _lkpUstKategori = new();
    private readonly TextEdit _txtHesapAd = new();
    private readonly LookUpEdit _lkpHesapTipi = new();
    private readonly TextEdit _txtIban = new();

    private readonly GridControl _gridBolge, _gridKategori, _gridHesap;
    private readonly GridView _gvBolge, _gvKategori, _gvHesap;
    private readonly GroupControl _grpBolge, _grpKategori, _grpHesap;

    // Seçili kaydın Id'si; 0 = yeni kayıt.
    private int _bolgeId, _kategoriId, _hesapId;
    private bool _yukleniyor;

    public TanimlarKontrol()
    {
        foreach (var e in new BaseEdit[] { _txtBolgeAd, _txtKategoriAd, _lkpUstKategori, _txtHesapAd, _lkpHesapTipi, _txtIban })
        {
            e.Dock = DockStyle.Top;
            e.Properties.Appearance.Font = Yazi(10.5F);
            e.Properties.Appearance.Options.UseFont = true;
        }
        _txtBolgeAd.Properties.MaxLength = 50;
        _txtKategoriAd.Properties.MaxLength = 100;
        _txtHesapAd.Properties.MaxLength = 100;
        _txtIban.Properties.MaxLength = 40;
        _txtIban.Properties.CharacterCasing = CharacterCasing.Upper;
        _txtIban.Properties.NullValuePrompt = "TR.. (sadece banka hesabı için)";

        _lkpUstKategori.Properties.ShowHeader = false;
        _lkpUstKategori.Properties.NullText = "(Ana kategori)";
        _lkpHesapTipi.Properties.ShowHeader = false;
        Doldur(_lkpHesapTipi, new List<Secenek> { new((int)KasaBankaTipi.Kasa, "Kasa"), new((int)KasaBankaTipi.Banka, "Banka") });
        _lkpHesapTipi.EditValueChanged += (_, _) => _txtIban.Enabled = _lkpHesapTipi.EditValue is (int)KasaBankaTipi.Banka;

        // --- Sekme 1: Bölgeler
        (_gridBolge, _gvBolge) = Tablo(aramaKutusu: true);
        Sutun(_gvBolge, nameof(BolgeSatiri.Ad), "Bölge");
        _gvBolge.FocusedRowChanged += (_, _) => BolgeSec();
        _grpBolge = DuzenlemeAlani("Bölge",
            new[] { ("Bölge adı *", (Control)_txtBolgeAd) },
            () => { _bolgeId = 0; _txtBolgeAd.Text = ""; _grpBolge!.Text = "Yeni bölge"; _txtBolgeAd.Focus(); },
            BolgeKaydetAsync, BolgeSilAsync);

        // --- Sekme 2: Kategoriler
        (_gridKategori, _gvKategori) = Tablo(aramaKutusu: true);
        Sutun(_gvKategori, nameof(KategoriSatiri.Yol), "Kategori");
        Sutun(_gvKategori, nameof(KategoriSatiri.Ad), "Ad");
        _gvKategori.FocusedRowChanged += (_, _) => KategoriSec();
        _grpKategori = DuzenlemeAlani("Kategori",
            new[] { ("Kategori adı *", (Control)_txtKategoriAd), ("Üst kategori", _lkpUstKategori) },
            () => { _kategoriId = 0; _txtKategoriAd.Text = ""; _lkpUstKategori.EditValue = 0; _grpKategori!.Text = "Yeni kategori"; _txtKategoriAd.Focus(); },
            KategoriKaydetAsync, KategoriSilAsync);

        // --- Sekme 3: Kasa ve bankalar
        (_gridHesap, _gvHesap) = Tablo(aramaKutusu: true);
        Sutun(_gvHesap, nameof(HesapSatiri.Ad), "Hesap");
        Sutun(_gvHesap, nameof(HesapSatiri.Tur), "Tür");
        Sutun(_gvHesap, nameof(HesapSatiri.Iban), "IBAN");
        _gvHesap.FocusedRowChanged += (_, _) => HesapSec();
        _grpHesap = DuzenlemeAlani("Hesap",
            new[] { ("Hesap adı *", (Control)_txtHesapAd), ("Tür *", _lkpHesapTipi), ("IBAN", _txtIban) },
            () => { _hesapId = 0; _txtHesapAd.Text = ""; _lkpHesapTipi.EditValue = (int)KasaBankaTipi.Kasa; _txtIban.Text = ""; _grpHesap!.Text = "Yeni hesap"; _txtHesapAd.Focus(); },
            HesapKaydetAsync, HesapSilAsync);

        var sekmeler = new XtraTabControl { Dock = DockStyle.Fill };
        sekmeler.AppearancePage.Header.Font = Yazi(10.5F, FontStyle.Bold);
        sekmeler.AppearancePage.Header.Options.UseFont = true;
        sekmeler.TabPages.Add(Sekme("Bölgeler", _gridBolge, _grpBolge));
        sekmeler.TabPages.Add(Sekme("Ürün kategorileri", _gridKategori, _grpKategori));
        sekmeler.TabPages.Add(Sekme("Kasa ve bankalar", _gridHesap, _grpHesap));

        var ust = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
        ust.Controls.Add(Baslik("Tanımlar"));
        ust.Controls.Add(Buton("Yenile", async (_, _) => await YukleAsync(), 90));

        var yerlesim = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(18, 10, 18, 12) };
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        yerlesim.Controls.Add(ust, 0, 0);
        yerlesim.Controls.Add(sekmeler, 0, 1);
        Controls.Add(yerlesim);

        Load += async (_, _) => { if (!DesignMode) await YukleAsync(); };
    }

    // ==================== YERLEŞİM YARDIMCILARI ====================

    private static XtraTabPage Sekme(string baslik, GridControl grid, GroupControl duzenleme)
    {
        var tablo = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Padding = new Padding(6) };
        tablo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62F));
        tablo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38F));
        tablo.Controls.Add(Grup("Liste", grid), 0, 0);
        tablo.Controls.Add(duzenleme, 1, 0);
        var sayfa = new XtraTabPage { Text = baslik };
        sayfa.Controls.Add(tablo);
        return sayfa;
    }

    // Sağdaki düzenleme alanı: Etiket + kutu çiftleri alt alta, altta Yeni / Kaydet / Sil.
    private static GroupControl DuzenlemeAlani(string baslik, (string Etiket, Control Kutu)[] alanlar,
                                               Action yeni, Func<Task> kaydet, Func<Task> sil)
    {
        var icerik = new Panel { Dock = DockStyle.Fill, Padding = new Padding(14, 10, 14, 10) };

        var butonlar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 52, Padding = new Padding(0, 10, 0, 0) };
        butonlar.Controls.Add(Buton("Yeni", (_, _) => yeni(), 90));
        butonlar.Controls.Add(Buton("Kaydet", async (_, _) => await kaydet(), 90));
        butonlar.Controls.Add(Buton("Sil", async (_, _) => await sil(), 90));

        // Dock = Top sırası tersten eklenir: Son eklenen en üstte durur.
        icerik.Controls.Add(butonlar);
        for (int i = alanlar.Length - 1; i >= 0; i--)
        {
            var bosluk = new Panel { Dock = DockStyle.Top, Height = 10 };
            icerik.Controls.Add(bosluk);
            icerik.Controls.Add(alanlar[i].Kutu);
            var lbl = Etiket(alanlar[i].Etiket, 10F);
            lbl.Dock = DockStyle.Top;
            icerik.Controls.Add(lbl);
        }
        return Grup(baslik, icerik);
    }

    private static void Doldur(LookUpEdit lkp, List<Secenek> secenekler)
    {
        lkp.Properties.DataSource = secenekler;
        lkp.Properties.DisplayMember = nameof(Secenek.Ad);
        lkp.Properties.ValueMember = nameof(Secenek.Id);
        lkp.Properties.Columns.Clear();
        lkp.Properties.Columns.Add(new LookUpColumnInfo(nameof(Secenek.Ad), "Ad"));
    }

    // ==================== YÜKLEME ====================

    private async Task YukleAsync()
    {
        _yukleniyor = true;
        try
        {
            KapsamiYenile();
            var tanim = Servis<TanimServisi>();
            var bolgeler = await tanim.BolgeListeleAsync();
            var kategoriler = await tanim.KategoriListeleAsync();
            var hesaplar = await tanim.KasaBankaListeleAsync();
            if (!bolgeler.Basarili) { Hata(bolgeler.Mesaj); return; }
            if (!kategoriler.Basarili) { Hata(kategoriler.Mesaj); return; }
            if (!hesaplar.Basarili) { Hata(hesaplar.Mesaj); return; }

            _gridBolge.DataSource = bolgeler.Veri!.OrderBy(b => b.Ad).Select(b => new BolgeSatiri(b.Id, b.Ad)).ToList();

            var kategoriListe = kategoriler.Veri!;
            var yollar = kategoriListe.ToDictionary(k => k.Id, k => KategoriYolu(k, kategoriListe));
            _gridKategori.DataSource = kategoriListe
                .Select(k => new KategoriSatiri(k.Id, k.Ad, k.UstKategoriId, yollar[k.Id]))
                .OrderBy(k => k.Yol).ToList();
            var ustSecenekler = new List<Secenek> { new(0, "(Ana kategori)") };
            ustSecenekler.AddRange(kategoriListe.Select(k => new Secenek(k.Id, yollar[k.Id])).OrderBy(s => s.Ad));
            Doldur(_lkpUstKategori, ustSecenekler);

            _gridHesap.DataSource = hesaplar.Veri!
                .Select(h => new HesapSatiri(h.Id, h.Ad, h.Tip == KasaBankaTipi.Kasa ? "Kasa" : "Banka", h.Tip, h.Iban)).ToList();
        }
        catch (Exception ex)
        {
            Hata("Tanımlar yüklenemedi:\n" + ex.GetBaseException().Message);
        }
        finally
        {
            _yukleniyor = false;
        }
        BolgeSec();
        KategoriSec();
        HesapSec();
    }

    // "İçecek > Su > Pet şişe" gibi tam yol. Bozuk veride sonsuz döngüye girmemek için en fazla 20 seviye.
    private static string KategoriYolu(Kategori k, List<Kategori> hepsi)
    {
        var parcalar = new List<string> { k.Ad };
        int? ust = k.UstKategoriId;
        for (int i = 0; ust is int id && i < 20; i++)
        {
            var u = hepsi.FirstOrDefault(x => x.Id == id);
            if (u is null) break;
            parcalar.Insert(0, u.Ad);
            ust = u.UstKategoriId;
        }
        return string.Join(" > ", parcalar);
    }

    // Sonuçtan sonra listeyi yenileyip aynı kaydı seçer.
    private async Task SonucIsleAsync<T>(IslemSonucu<T> sonuc, GridView gv, int? secilecekId)
    {
        if (!sonuc.Basarili) { Hata(sonuc.Mesaj); KapsamiYenile(); return; }
        await YukleAsync();
        if (secilecekId is int id)
        {
            int satir = gv.LocateByValue("Id", id);
            if (satir >= 0) gv.FocusedRowHandle = satir;
        }
    }

    // ==================== BÖLGE ====================

    private void BolgeSec()
    {
        if (_yukleniyor) return;
        var s = _gvBolge.GetFocusedRow() as BolgeSatiri;
        _bolgeId = s?.Id ?? 0;
        _txtBolgeAd.Text = s?.Ad ?? "";
        _grpBolge.Text = s is null ? "Yeni bölge" : $"Bölge: {s.Ad}";
    }

    private async Task BolgeKaydetAsync()
    {
        try
        {
            // Taze kapsamda kaydı yeniden okuyup değiştiriyoruz: Hata olursa ekrandaki liste bozulmaz.
            KapsamiYenile();
            var servis = Servis<TanimServisi>();
            Bolge bolge = new();
            if (_bolgeId != 0)
            {
                var liste = await servis.BolgeListeleAsync();
                bolge = liste.Veri?.FirstOrDefault(x => x.Id == _bolgeId) ?? bolge;
            }
            bolge.Ad = _txtBolgeAd.Text;
            var sonuc = await servis.BolgeKaydetAsync(bolge);
            await SonucIsleAsync(sonuc, _gvBolge, sonuc.Veri?.Id);
        }
        catch (Exception ex) { Hata("Bölge kaydedilemedi:\n" + ex.GetBaseException().Message); }
    }

    private async Task BolgeSilAsync()
    {
        if (_bolgeId == 0) { Hata("Önce listeden bir bölge seçin."); return; }
        if (!Onayla($"'{_txtBolgeAd.Text}' bölgesi silinsin mi?")) return;
        try
        {
            var sonuc = await Servis<TanimServisi>().BolgeSilAsync(_bolgeId);
            await SonucIsleAsync(sonuc, _gvBolge, null);
        }
        catch (Exception ex) { Hata("Bölge silinemedi:\n" + ex.GetBaseException().Message); }
    }

    // ==================== KATEGORİ ====================

    private void KategoriSec()
    {
        if (_yukleniyor) return;
        var s = _gvKategori.GetFocusedRow() as KategoriSatiri;
        _kategoriId = s?.Id ?? 0;
        _txtKategoriAd.Text = s?.Ad ?? "";
        _lkpUstKategori.EditValue = s?.UstKategoriId ?? 0;
        _grpKategori.Text = s is null ? "Yeni kategori" : $"Kategori: {s.Ad}";
    }

    private async Task KategoriKaydetAsync()
    {
        try
        {
            KapsamiYenile();
            var servis = Servis<TanimServisi>();
            Kategori kategori = new();
            if (_kategoriId != 0)
            {
                var liste = await servis.KategoriListeleAsync();
                kategori = liste.Veri?.FirstOrDefault(x => x.Id == _kategoriId) ?? kategori;
            }
            kategori.Ad = _txtKategoriAd.Text;
            kategori.UstKategoriId = _lkpUstKategori.EditValue is int ust && ust != 0 ? ust : null;
            var sonuc = await servis.KategoriKaydetAsync(kategori);
            await SonucIsleAsync(sonuc, _gvKategori, sonuc.Veri?.Id);
        }
        catch (Exception ex) { Hata("Kategori kaydedilemedi:\n" + ex.GetBaseException().Message); }
    }

    private async Task KategoriSilAsync()
    {
        if (_kategoriId == 0) { Hata("Önce listeden bir kategori seçin."); return; }
        if (!Onayla($"'{_txtKategoriAd.Text}' kategorisi silinsin mi?")) return;
        try
        {
            var sonuc = await Servis<TanimServisi>().KategoriSilAsync(_kategoriId);
            await SonucIsleAsync(sonuc, _gvKategori, null);
        }
        catch (Exception ex) { Hata("Kategori silinemedi:\n" + ex.GetBaseException().Message); }
    }

    // ==================== KASA / BANKA ====================

    private void HesapSec()
    {
        if (_yukleniyor) return;
        var s = _gvHesap.GetFocusedRow() as HesapSatiri;
        _hesapId = s?.Id ?? 0;
        _txtHesapAd.Text = s?.Ad ?? "";
        _lkpHesapTipi.EditValue = (int)(s?.Tip ?? KasaBankaTipi.Kasa);
        _txtIban.Text = s?.Iban ?? "";
        _grpHesap.Text = s is null ? "Yeni hesap" : $"Hesap: {s.Ad}";
    }

    private async Task HesapKaydetAsync()
    {
        if (_lkpHesapTipi.EditValue is not int tip) { Hata("Tür seçilmeli."); return; }
        try
        {
            KapsamiYenile();
            var servis = Servis<TanimServisi>();
            KasaBanka hesap = new();
            if (_hesapId != 0)
            {
                var liste = await servis.KasaBankaListeleAsync();
                hesap = liste.Veri?.FirstOrDefault(x => x.Id == _hesapId) ?? hesap;
            }
            hesap.Ad = _txtHesapAd.Text;
            hesap.Tip = (KasaBankaTipi)tip;
            hesap.Iban = _txtIban.Text;
            var sonuc = await servis.KasaBankaKaydetAsync(hesap);
            await SonucIsleAsync(sonuc, _gvHesap, sonuc.Veri?.Id);
        }
        catch (Exception ex) { Hata("Hesap kaydedilemedi:\n" + ex.GetBaseException().Message); }
    }

    private async Task HesapSilAsync()
    {
        if (_hesapId == 0) { Hata("Önce listeden bir hesap seçin."); return; }
        if (!Onayla($"'{_txtHesapAd.Text}' hesabı silinsin mi?")) return;
        try
        {
            var sonuc = await Servis<TanimServisi>().KasaBankaSilAsync(_hesapId);
            await SonucIsleAsync(sonuc, _gvHesap, null);
        }
        catch (Exception ex) { Hata("Hesap silinemedi:\n" + ex.GetBaseException().Message); }
    }

    // ==================== SATIR TİPLERİ ====================

    public sealed record Secenek(int Id, string Ad);
    public sealed record BolgeSatiri(int Id, string Ad);
    public sealed record KategoriSatiri(int Id, string Ad, int? UstKategoriId, string Yol);
    public sealed record HesapSatiri(int Id, string Ad, string Tur, KasaBankaTipi Tip, string? Iban);
}
