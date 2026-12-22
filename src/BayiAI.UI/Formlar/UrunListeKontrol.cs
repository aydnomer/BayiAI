using BayiAI.Business.Servisler;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.UI.Altyapi;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid.Views.Grid;

namespace BayiAI.UI.Formlar;

// Ürün listesi ve stok ekranı: Arama, kategori filtresi, ürün kartı, stok girişi, sayım ve Excel'e aktarma.
// Kritik seviyedeki ürünler kırmızı görünür. "Ürünler" ve "Stok Girişi ve Sayım" menüleri bu ekranı açar.
public partial class UrunListeKontrol : TemelKontrol
{
    private List<KategoriSecenek> _kategoriler = new();
    private bool _hazirlaniyor = true;

    // Excel'den toplu ürün yükleme butonu. Tasarım dosyasında yok, kodla ekleniyor.
    private readonly SimpleButton _btnExcelYukle = new() { Text = "Excel Yükle", Size = new Size(100, 34), Visible = false };
    // Seçili ürünün stok geçmişi: Kim getirdi, kim götürdü, kim kaydetti.
    private readonly SimpleButton _btnHareketler = new() { Text = "Hareketler", Size = new Size(100, 34) };

    private readonly SimpleButton _btnSil = new() { Text = "Sil", Size = new Size(60, 34) };

    public UrunListeKontrol()
    {
        InitializeComponent();
    }

    private async void UrunListeKontrol_Load(object sender, EventArgs e)
    {
        if (DesignMode) return;

        KolonlariOlustur();
        YetkileriUygula();

        await KategorileriYukleAsync();
        _hazirlaniyor = false;
        await ListeyiYukleAsync();
    }

    // Kart düzenleme (UrunDuzenle) ve stok işlemleri (StokIslem) ayrı yetkiler. Yetkisi olmayan butonu görmez,
    // kalan butonlar boşluk kalmasın diye sola kayar.
    private void YetkileriUygula()
    {
        // Muhasebe kartı açar ama sadece alış fiyatını değiştirebilir; düğmenin adı da bunu söyler.
        btnDuzenle.Visible = KartAcabilir;
        if (!Oturum.YetkiVarMi(Yetki.UrunDuzenle))
        {
            btnDuzenle.Text = "Alış Fiyatı Gir";
            btnDuzenle.Width = LogicalToDeviceUnits(130);
        }
        btnYeni.Visible = Oturum.YetkiVarMi(Yetki.UrunDuzenle);
        btnStokGiris.Visible = btnSayim.Visible = Oturum.YetkiVarMi(Yetki.StokIslem);

        _btnExcelYukle.Visible = Oturum.YetkiVarMi(Yetki.UrunDuzenle);
        _btnExcelYukle.Click += async (_, _) => await ExceldenYukleAsync();
        _btnHareketler.Click += (_, _) => HareketleriGoster();
        _btnSil.Visible = Oturum.YetkiVarMi(Yetki.UrunDuzenle);
        _btnSil.Click += async (_, _) => await SilAsync();
        btnExcel.Text = "Excel Aktar";
        btnExcel.Width = LogicalToDeviceUnits(100);

        // Üst çubuk: Sığmayan düğme alt satıra geçer (yüksek ekran ölçeğinde sağdan taşmasın). Gizli düğmeler yer kaplamaz.
        Gorunum.AracCubugu(pnlUst, lblBaslik, lblSayi, lblKategori, lkpKategori, btnYeni, btnDuzenle, _btnSil, btnStokGiris, btnSayim, _btnHareketler, _btnExcelYukle, btnYenile, btnExcel);
        lblBaslik.Appearance.ForeColor = Tema.SayfaBasligiYazi;
        lblBaslik.Appearance.Options.UseForeColor = true;
        lblBaslik.Padding = new Padding(0, 6, 16, 0);
    }

    private bool KartAcabilir => Oturum.YetkiVarMi(Yetki.UrunDuzenle) || Oturum.YetkiVarMi(Yetki.KarGoruntule);

    private void KolonlariOlustur()
    {
        gvUrunler.Columns.Clear();
        Kolon(nameof(UrunSatiri.UrunKodu), "Kod", 90);
        Kolon(nameof(UrunSatiri.Ad), "Ürün Adı", 230);
        Kolon(nameof(UrunSatiri.KategoriAdi), "Kategori", 150);
        Kolon(nameof(UrunSatiri.Birim), "Birim", 60);
        Kolon(nameof(UrunSatiri.ListeFiyati), "Liste Fiyatı (TL)", 110, "N2");
        // Alış fiyatını sadece yönetici ve muhasebe görür.
        if (Oturum.YetkiVarMi(Yetki.KarGoruntule))
            Kolon(nameof(UrunSatiri.AlisFiyati), "Alış Fiyatı (TL)", 110, "N2");
        Kolon(nameof(UrunSatiri.KdvOrani), "KDV %", 60, "N0");
        Kolon(nameof(UrunSatiri.StokMiktari), "Stok", 70, "N0");
        Kolon(nameof(UrunSatiri.KritikStok), "Kritik Stok", 80, "N0");
        Kolon(nameof(UrunSatiri.StokDurumu), "Stok Durumu", 90);
        Kolon(nameof(UrunSatiri.Durum), "Durum", 70);
    }

    private void Kolon(string alan, string baslik, int genislik, string? sayiBicimi = null)
    {
        var kolon = gvUrunler.Columns.AddVisible(alan, baslik);
        kolon.Width = genislik;
        if (sayiBicimi is not null)
        {
            kolon.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            kolon.DisplayFormat.FormatString = sayiBicimi;
        }
    }

    private async Task KategorileriYukleAsync()
    {
        try
        {
            var sonuc = await Servis<TanimServisi>().KategoriListeleAsync();
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }

            // Alt kategoriler "İçecek > Gazlı İçecek" biçiminde gösterilsin.
            var adlar = sonuc.Veri!.ToDictionary(k => k.Id, k => k.Ad);
            _kategoriler = sonuc.Veri!
                .Select(k => new KategoriSecenek(k.Id,
                    k.UstKategoriId is int ust && adlar.TryGetValue(ust, out var ustAd) ? $"{ustAd} > {k.Ad}" : k.Ad))
                .OrderBy(k => k.Ad)
                .ToList();

            var secenekler = new List<KategoriSecenek> { new(0, "Tüm kategoriler") };
            secenekler.AddRange(_kategoriler);

            lkpKategori.Properties.DataSource = secenekler;
            lkpKategori.Properties.DisplayMember = nameof(KategoriSecenek.Ad);
            lkpKategori.Properties.ValueMember = nameof(KategoriSecenek.Id);
            lkpKategori.Properties.Columns.Clear();
            lkpKategori.Properties.Columns.Add(new LookUpColumnInfo(nameof(KategoriSecenek.Ad), "Kategori"));
            lkpKategori.EditValue = 0;
        }
        catch (Exception ex)
        {
            Hata("Kategoriler yüklenemedi:\n" + ex.GetBaseException().Message);
        }
    }

    private async Task ListeyiYukleAsync(int? odakId = null)
    {
        odakId ??= SeciliSatir()?.Id;
        try
        {
            KapsamiYenile();
            int? kategoriId = lkpKategori.EditValue is int id && id > 0 ? id : null;

            var sonuc = await Servis<UrunServisi>().ListeleAsync(kategoriId: kategoriId);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }

            var kategoriAdlari = _kategoriler.ToDictionary(k => k.Id, k => k.Ad);
            var satirlar = sonuc.Veri!
                .Select(u => new UrunSatiri(u, kategoriAdlari.GetValueOrDefault(u.KategoriId, "")))
                .ToList();

            gridUrunler.DataSource = satirlar;
            int kritik = satirlar.Count(s => s.AktifMi && s.KritikMi);
            lblSayi.Text = kritik > 0 ? $"{satirlar.Count} ürün  •  {kritik} kritik" : $"{satirlar.Count} ürün";
            SatiraOdaklan(odakId);
        }
        catch (Exception ex)
        {
            Hata("Ürün listesi yüklenemedi:\n" + ex.GetBaseException().Message);
        }
    }

    private void SatiraOdaklan(int? id)
    {
        if (id is null) return;
        for (int i = 0; i < gvUrunler.DataRowCount; i++)
        {
            if (gvUrunler.GetRow(i) is UrunSatiri s && s.Id == id)
            {
                gvUrunler.FocusedRowHandle = i;
                return;
            }
        }
    }

    private UrunSatiri? SeciliSatir() => gvUrunler.GetFocusedRow() as UrunSatiri;

    private async Task DuzenleAsync(Urun urun)
    {
        if (_kategoriler.Count == 0)
        {
            Hata("Önce en az bir kategori tanımlanmalı (Yönetim → Tanımlar).");
            return;
        }

        using (var form = new UrunDuzenleForm(urun, _kategoriler))
            form.ShowDialog(FindForm());

        await ListeyiYukleAsync(urun.Id > 0 ? urun.Id : null);
    }

    private async Task StokIslemAsync(StokIslemTuru tur)
    {
        if (SeciliSatir() is not UrunSatiri satir) { Bilgi("Önce listeden bir ürün seçin."); return; }

        using (var form = new StokIslemForm(satir.Urun, tur))
            form.ShowDialog(FindForm());

        await ListeyiYukleAsync(satir.Id);
    }

    private async Task SilAsync()
    {
        if (SeciliSatir() is not UrunSatiri satir) { Bilgi("Önce listeden bir ürün seçin."); return; }
        if (!Onayla($"\"{satir.Ad}\" silinsin mi?")) return;

        try
        {
            var sonuc = await Servis<UrunServisi>().SilAsync(satir.Id);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            Bilgi(sonuc.Mesaj);
            await ListeyiYukleAsync();
        }
        catch (Exception ex)
        {
            Hata("Ürün silinemedi:\n" + ex.GetBaseException().Message);
        }
    }

    private void HareketleriGoster()
    {
        if (SeciliSatir() is not UrunSatiri satir) { Bilgi("Önce listeden bir ürün seçin."); return; }
        using var form = new StokHareketForm(satir.Urun);
        form.ShowDialog(FindForm());
    }

    // Excel'den toplu ürün yükleme. En az bir ürün eklendiyse liste yenilenir.
    private async Task ExceldenYukleAsync()
    {
        if (_kategoriler.Count == 0)
        {
            Hata("Önce en az bir kategori tanımlanmalı (Yönetim → Tanımlar).");
            return;
        }

        bool eklendi;
        using (var form = new TopluYuklemeForm(bayiMi: false))
        {
            form.ShowDialog(FindForm());
            eklendi = form.KayitEklendi;
        }
        if (eklendi) await ListeyiYukleAsync();
    }

    private async void btnYeni_Click(object sender, EventArgs e) => await DuzenleAsync(new Urun());

    private async void btnDuzenle_Click(object sender, EventArgs e)
    {
        if (SeciliSatir() is not UrunSatiri satir) { Bilgi("Önce listeden bir ürün seçin."); return; }
        await DuzenleAsync(satir.Urun);
    }

    private async void btnStokGiris_Click(object sender, EventArgs e) => await StokIslemAsync(StokIslemTuru.Giris);

    private async void btnSayim_Click(object sender, EventArgs e) => await StokIslemAsync(StokIslemTuru.Sayim);

    private async void gvUrunler_DoubleClick(object sender, EventArgs e)
    {
        var tiklanan = gvUrunler.CalcHitInfo(gridUrunler.PointToClient(MousePosition));
        if (!tiklanan.InRow || !btnDuzenle.Visible) return;
        if (SeciliSatir() is UrunSatiri satir) await DuzenleAsync(satir.Urun);
    }

    private async void btnYenile_Click(object sender, EventArgs e) => await ListeyiYukleAsync();

    private async void lkpKategori_EditValueChanged(object sender, EventArgs e)
    {
        if (!_hazirlaniyor) await ListeyiYukleAsync();
    }

    private void btnExcel_Click(object sender, EventArgs e)
    {
        using var kaydet = new SaveFileDialog
        {
            Filter = "Excel dosyası (*.xlsx)|*.xlsx",
            FileName = $"Urunler_{DateTime.Now:yyyyMMdd}.xlsx"
        };
        if (kaydet.ShowDialog(FindForm()) != DialogResult.OK) return;

        try
        {
            Gorunum.ExceleYaz(gridUrunler, kaydet.FileName, "Ürünler");
            Bilgi("Liste Excel'e aktarıldı:\n" + kaydet.FileName);
        }
        catch (Exception ex)
        {
            Hata("Excel dosyası yazılamadı (dosya açık olabilir):\n" + ex.GetBaseException().Message);
        }
    }

    // Kritik stoktaki aktif ürünler kırmızı, pasif ürünler gri.
    private void gvUrunler_RowStyle(object sender, RowStyleEventArgs e)
    {
        if (gvUrunler.GetRow(e.RowHandle) is not UrunSatiri satir) return;

        if (!satir.AktifMi)
        {
            e.Appearance.ForeColor = Tema.YardimciYazi;
            e.Appearance.Options.UseForeColor = true;
        }
        else if (satir.KritikMi)
        {
            e.Appearance.ForeColor = Tema.Kirmizi;
            e.Appearance.Options.UseForeColor = true;
        }
    }
}

// Tablodaki bir ürün satırı.
public sealed class UrunSatiri
{
    public UrunSatiri(Urun urun, string kategoriAdi)
    {
        Urun = urun;
        KategoriAdi = kategoriAdi;
    }

    public Urun Urun { get; }
    public int Id => Urun.Id;
    public string UrunKodu => Urun.UrunKodu;
    public string Ad => Urun.Ad;
    public string KategoriAdi { get; }
    public string Birim => Urun.Birim;
    public decimal ListeFiyati => Urun.ListeFiyati;
    public decimal? AlisFiyati => Urun.AlisFiyati > 0 ? Urun.AlisFiyati : null;   // Girilmemişse hücre boş kalsın
    public decimal KdvOrani => Urun.KdvOrani;
    public int StokMiktari => Urun.StokMiktari;
    public int KritikStok => Urun.KritikStok;
    public bool KritikMi => Urun.KritikSeviyedeMi;
    public bool AktifMi => Urun.AktifMi;
    public string StokDurumu => Urun.StokMiktari == 0 ? "Tükendi" : Urun.KritikSeviyedeMi ? "Kritik" : "Yeterli";
    public string Durum => Urun.AktifMi ? "Aktif" : "Pasif";
}

// Kategori seçeneği. Id = 0: "Tüm kategoriler". Ad: Alt kategorilerde "Üst > Alt" biçiminde.
public sealed record KategoriSecenek(int Id, string Ad);
