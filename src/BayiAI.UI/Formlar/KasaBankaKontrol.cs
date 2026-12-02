using BayiAI.Business.Servisler;
using BayiAI.UI.Altyapi;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace BayiAI.UI.Formlar;

// Kasa ve banka hesapları ekranı: Üstte toplamlar, ortada hesapların bakiyeleri,
// altta seçilen hesabın hareketleri (tahsilatlar artı, masraflar eksi).
// Sadece okuma yapar; tahsilat girişi Tahsilatlar, masraf girişi Masraflar ekranından.
// Ekran kodla oluşturuluyor (tasarım dosyası yok), yerleşim pencere boyutuna göre büyür.
public class KasaBankaKontrol : TemelKontrol
{
    private static readonly Color SonukYazi = Color.FromArgb(110, 110, 110);

    private readonly GridControl _gridHesaplar;
    private readonly GridView _gvHesaplar;
    private readonly GridControl _gridHareketler;
    private readonly GridView _gvHareketler;
    private readonly GroupControl _grpHareketler;

    // Üstteki toplam kutularının değer etiketleri (veri gelince doldurulur).
    private readonly LabelControl _lblKasaToplam;
    private readonly LabelControl _lblBankaToplam;
    private readonly LabelControl _lblGenelToplam;
    private readonly LabelControl _lblBugun;

    public KasaBankaKontrol()
    {
        // --- Üst çubuk: Başlık ve butonlar
        var ust = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
        var lblBaslik = Etiket("Kasa ve Bankalar", 18F, FontStyle.Bold);
        lblBaslik.AutoSizeMode = LabelAutoSizeMode.Horizontal;
        lblBaslik.Dock = DockStyle.None;
        lblBaslik.Margin = new Padding(6, 10, 24, 0);
        var btnYenile = Buton("Yenile", async (_, _) => await YukleAsync());
        var btnExcel = Buton("Excel'e aktar", (_, _) => ExcelAktar());
        ust.Controls.AddRange(new Control[] { lblBaslik, btnYenile, btnExcel });

        // --- Toplam kutuları
        var kutular = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, Margin = Padding.Empty };
        for (int i = 0; i < 4; i++) kutular.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
        kutular.Controls.Add(Kutu("Kasalardaki para", out _lblKasaToplam), 0, 0);
        kutular.Controls.Add(Kutu("Bankalardaki para", out _lblBankaToplam), 1, 0);
        kutular.Controls.Add(Kutu("Toplam nakit varlık", out _lblGenelToplam), 2, 0);
        kutular.Controls.Add(Kutu("Bugün giren", out _lblBugun), 3, 0);

        // --- Hesaplar tablosu
        (_gridHesaplar, _gvHesaplar) = Liste();
        Sutun(_gvHesaplar, nameof(KasaBakiyeSatiri.Ad), "Hesap");
        Sutun(_gvHesaplar, nameof(KasaBakiyeSatiri.TipAdi), "Tür");
        Sutun(_gvHesaplar, nameof(KasaBakiyeSatiri.Iban), "IBAN");
        Sutun(_gvHesaplar, nameof(KasaBakiyeSatiri.Giris), "Giriş (TL)", "N2");
        Sutun(_gvHesaplar, nameof(KasaBakiyeSatiri.Cikis), "Çıkış (TL)", "N2");
        Sutun(_gvHesaplar, nameof(KasaBakiyeSatiri.Bakiye), "Bakiye (TL)", "N2");
        Sutun(_gvHesaplar, nameof(KasaBakiyeSatiri.IslemSayisi), "İşlem");
        Sutun(_gvHesaplar, nameof(KasaBakiyeSatiri.SonIslem), "Son işlem", "dd.MM.yyyy HH:mm", tarihMi: true);
        // Bakiye sütunu kalın yazılsın.
        _gvHesaplar.Columns[nameof(KasaBakiyeSatiri.Bakiye)].AppearanceCell.Font = new Font("Segoe UI", 10.5F, FontStyle.Bold);
        _gvHesaplar.Columns[nameof(KasaBakiyeSatiri.Bakiye)].AppearanceCell.Options.UseFont = true;
        // Seçili hesap değişince alttaki hareketler yenilenir.
        _gvHesaplar.FocusedRowChanged += async (_, _) => await HareketleriYukleAsync();

        // --- Seçili hesabın hareketleri
        (_gridHareketler, _gvHareketler) = Liste();
        Sutun(_gvHareketler, nameof(KasaHareketSatiri.Tarih), "Tarih", "dd.MM.yyyy HH:mm", tarihMi: true);
        Sutun(_gvHareketler, nameof(KasaHareketSatiri.Bayi), "Bayi / Masraf");
        Sutun(_gvHareketler, nameof(KasaHareketSatiri.OdemeTipi), "Ödeme tipi");
        Sutun(_gvHareketler, nameof(KasaHareketSatiri.Aciklama), "Açıklama");
        Sutun(_gvHareketler, nameof(KasaHareketSatiri.Tutar), "Tutar (TL)", "N2");
        // Masraflar (çıkış) eksi tutarla gelir, kırmızı görünsün.
        _gvHareketler.RowCellStyle += (_, e) =>
        {
            if (e.Column.FieldName == nameof(KasaHareketSatiri.Tutar) && e.CellValue is decimal tutar && tutar < 0)
            {
                e.Appearance.ForeColor = Color.Firebrick;
                e.Appearance.Options.UseForeColor = true;
            }
        };
        _grpHareketler = Grup("Hareketler", _gridHareketler);

        // --- Ana yerleşim: Üst çubuk / kutular / hesaplar / hareketler alt alta.
        var yerlesim = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(18, 10, 18, 12) };
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 120));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Percent, 45F));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Percent, 55F));
        yerlesim.Controls.Add(ust, 0, 0);
        yerlesim.Controls.Add(kutular, 0, 1);
        yerlesim.Controls.Add(Grup("Hesaplar", _gridHesaplar), 0, 2);
        yerlesim.Controls.Add(_grpHareketler, 0, 3);
        Controls.Add(yerlesim);

        Load += async (_, _) => { if (!DesignMode) await YukleAsync(); };
    }

    // Hesapları ve toplamları yeniden okur.
    private async Task YukleAsync()
    {
        try
        {
            KapsamiYenile();   // Taze bağlantı: Yeni tahsilatlar da görünsün.
            var sonuc = await Servis<TahsilatServisi>().KasaBakiyeleriAsync();
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            var liste = sonuc.Veri!;

            _gridHesaplar.DataSource = liste;
            _lblKasaToplam.Text = $"{liste.Where(x => x.TipAdi == "Kasa").Sum(x => x.Bakiye):N2} TL";
            _lblBankaToplam.Text = $"{liste.Where(x => x.TipAdi == "Banka").Sum(x => x.Bakiye):N2} TL";
            _lblGenelToplam.Text = $"{liste.Sum(x => x.Bakiye):N2} TL";
            _lblBugun.Text = $"{liste.Sum(x => x.BugunGiris):N2} TL";

            await HareketleriYukleAsync();
        }
        catch (Exception ex)
        {
            Hata("Kasa ve banka bilgileri yüklenemedi:\n" + ex.GetBaseException().Message);
        }
    }

    // Seçili hesabın hareketlerini alttaki tabloya getirir.
    private async Task HareketleriYukleAsync()
    {
        if (_gvHesaplar.GetFocusedRow() is not KasaBakiyeSatiri hesap)
        {
            _gridHareketler.DataSource = null;
            _grpHareketler.Text = "Hareketler";
            return;
        }

        try
        {
            var sonuc = await Servis<TahsilatServisi>().KasaHareketleriAsync(hesap.Id);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            _gridHareketler.DataSource = sonuc.Veri;
            _grpHareketler.Text = $"Hareketler: {hesap.Ad} ({sonuc.Veri!.Count} işlem)";
        }
        catch (Exception ex)
        {
            Hata("Hareketler yüklenemedi:\n" + ex.GetBaseException().Message);
        }
    }

    // Hesaplar tablosunu Excel dosyasına yazar.
    private void ExcelAktar()
    {
        using var kaydet = new SaveFileDialog
        {
            Filter = "Excel dosyası (*.xlsx)|*.xlsx",
            FileName = $"KasaBanka_{DateTime.Now:yyyyMMdd}.xlsx"
        };
        if (kaydet.ShowDialog(FindForm()) != DialogResult.OK) return;
        try
        {
            _gridHesaplar.ExportToXlsx(kaydet.FileName);
            Bilgi("Liste Excel'e aktarıldı:\n" + kaydet.FileName);
        }
        catch (Exception ex)
        {
            Hata("Excel dosyası yazılamadı (dosya açık olabilir):\n" + ex.GetBaseException().Message);
        }
    }

    // ---------------- Görsel yardımcılar ----------------

    private static SimpleButton Buton(string metin, EventHandler tikla)
    {
        var b = new SimpleButton { Text = metin, Size = new Size(130, 34), Margin = new Padding(0, 9, 8, 0) };
        b.Appearance.Font = new Font("Segoe UI", 10F);
        b.Appearance.Options.UseFont = true;
        b.Click += tikla;
        return b;
    }

    // Başlık + büyük değer kutusu. deger: Sonradan doldurulacak etiket dışarı verilir.
    private static Control Kutu(string baslik, out LabelControl deger)
    {
        var panel = new PanelControl { Dock = DockStyle.Fill, Margin = new Padding(6) };
        var ic = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, Padding = new Padding(12, 8, 12, 8), BackColor = Color.Transparent };
        ic.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        ic.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        deger = Etiket("-", 22F, FontStyle.Bold);
        ic.Controls.Add(Etiket(baslik, 11.5F, FontStyle.Bold, SonukYazi), 0, 0);
        ic.Controls.Add(deger, 0, 1);
        panel.Controls.Add(ic);
        return panel;
    }

    private static GroupControl Grup(string baslik, Control icerik)
    {
        var grup = new GroupControl { Text = baslik, Dock = DockStyle.Fill, Margin = new Padding(6) };
        grup.AppearanceCaption.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
        grup.AppearanceCaption.Options.UseFont = true;
        icerik.Dock = DockStyle.Fill;
        grup.Controls.Add(icerik);
        return grup;
    }

    // Salt okunur, sade tablo. Arama kutusu açık (yazdıkça süzer).
    private static (GridControl, GridView) Liste()
    {
        var grid = new GridControl();
        var gv = new GridView(grid);
        grid.MainView = gv;
        grid.ViewCollection.Add(gv);
        gv.OptionsBehavior.Editable = false;
        gv.OptionsView.ShowGroupPanel = false;
        gv.OptionsView.ShowIndicator = false;
        gv.OptionsView.ColumnAutoWidth = true;
        gv.OptionsSelection.EnableAppearanceFocusedCell = false;
        gv.Appearance.Row.Font = new Font("Segoe UI", 10F);
        gv.Appearance.Row.Options.UseFont = true;
        gv.Appearance.HeaderPanel.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        gv.Appearance.HeaderPanel.Options.UseFont = true;
        gv.RowHeight = 26;
        return (grid, gv);
    }

    private static void Sutun(GridView gv, string alan, string baslik, string? bicim = null, bool tarihMi = false)
    {
        var s = gv.Columns.AddVisible(alan, baslik);
        if (bicim is null) return;
        s.DisplayFormat.FormatType = tarihMi ? DevExpress.Utils.FormatType.DateTime : DevExpress.Utils.FormatType.Numeric;
        s.DisplayFormat.FormatString = bicim;
    }

    private static LabelControl Etiket(string metin, float boyut, FontStyle stil, Color? renk = null)
    {
        var lbl = new LabelControl { Text = metin, AutoSizeMode = LabelAutoSizeMode.None, Dock = DockStyle.Fill, AutoEllipsis = true };
        lbl.Appearance.Font = new Font("Segoe UI", boyut, stil);
        lbl.Appearance.Options.UseFont = true;
        lbl.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
        lbl.Appearance.Options.UseTextOptions = true;
        if (renk is Color r)
        {
            lbl.Appearance.ForeColor = r;
            lbl.Appearance.Options.UseForeColor = true;
        }
        return lbl;
    }
}
