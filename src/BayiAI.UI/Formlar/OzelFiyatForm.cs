using BayiAI.Business.Servisler;
using BayiAI.UI.Altyapi;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using static BayiAI.UI.Altyapi.Gorunum;

namespace BayiAI.UI.Formlar;

// Bir bayinin özel fiyat listesi. Siparişte bu ürünler liste fiyatı yerine buradaki fiyattan (iskontosuz) gelir.
// Bayi düzenleme yetkisi olmayan kullanıcı listeyi sadece görür; ekleme alanı gizlenir.
public class OzelFiyatForm : TemelForm
{
    private readonly int _bayiId;
    private readonly bool _duzenleyebilir;
    private readonly GridControl _grid;
    private readonly GridView _gv;
    private readonly LookUpEdit _lkpUrun = new() { Width = 340 };
    private readonly SpinEdit _spnFiyat = new() { Width = 140 };
    private readonly LabelControl _lblListeFiyati;
    private List<UrunSecenek> _urunler = new();

    public OzelFiyatForm(int bayiId, string unvan, bool duzenleyebilir)
    {
        _bayiId = bayiId;
        _duzenleyebilir = duzenleyebilir;

        Text = $"Özel Fiyatlar: {unvan}";
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = false;
        ClientSize = new Size(900, 560);
        MinimumSize = new Size(760, 420);

        // --- Açıklama
        var bilgi = Etiket("Bu bayiye özel fiyatı olan ürünlerde siparişte liste fiyatı yerine özel fiyat kullanılır " +
                           "ve bayinin genel iskontosu bu ürünlere ayrıca uygulanmaz. Fiyatlar KDV hariçtir.",
                           10F, FontStyle.Regular, SonukYazi);
        bilgi.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;

        // --- Liste
        (_grid, _gv) = Tablo(aramaKutusu: true);
        Sutun(_gv, nameof(OzelFiyatSatiri.UrunKodu), "Kod");
        Sutun(_gv, nameof(OzelFiyatSatiri.UrunAd), "Ürün");
        Sutun(_gv, nameof(OzelFiyatSatiri.ListeFiyati), "Liste fiyatı (TL)", "N2");
        Sutun(_gv, nameof(OzelFiyatSatiri.OzelFiyat), "Özel fiyat (TL)", "N2");
        Sutun(_gv, nameof(OzelFiyatSatiri.IndirimYuzde), "İndirim %", "N1");
        _gv.Columns[nameof(OzelFiyatSatiri.UrunAd)].Width = 260;
        // Liste fiyatından pahalı özel fiyat kırmızı (indirim eksi).
        EksiKirmizi(_gv, nameof(OzelFiyatSatiri.IndirimYuzde));
        // Satıra tıklanınca alttaki kutular o ürünle dolar (fiyatı değiştirmek kolay olsun).
        _gv.FocusedRowChanged += (_, _) =>
        {
            if (_gv.GetFocusedRow() is OzelFiyatSatiri s && _duzenleyebilir)
            {
                _lkpUrun.EditValue = s.UrunId;
                _spnFiyat.Value = s.OzelFiyat;
            }
        };

        // --- Ekleme çubuğu (sadece yetkisi olana)
        _lkpUrun.Properties.NullText = "Ürün seçin";
        _lkpUrun.Properties.SearchMode = SearchMode.AutoFilter;   // Yazdıkça süzer
        _lkpUrun.Margin = new Padding(0, 13, 12, 0);
        _lkpUrun.EditValueChanged += (_, _) => ListeFiyatiGoster();
        _spnFiyat.Properties.MinValue = 0;
        _spnFiyat.Properties.MaxValue = 100_000_000;
        _spnFiyat.Properties.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
        _spnFiyat.Properties.DisplayFormat.FormatString = "N2";
        _spnFiyat.Properties.EditFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
        _spnFiyat.Properties.EditFormat.FormatString = "N2";
        _spnFiyat.Margin = new Padding(0, 13, 12, 0);
        foreach (var e in new BaseEdit[] { _lkpUrun, _spnFiyat })
        {
            e.Properties.Appearance.Font = Yazi(10F);
            e.Properties.Appearance.Options.UseFont = true;
        }
        _lblListeFiyati = FiltreEtiketi("");
        _lblListeFiyati.Appearance.ForeColor = SonukYazi;
        _lblListeFiyati.Appearance.Options.UseForeColor = true;

        var ekle = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        ekle.Controls.AddRange(new Control[]
        {
            FiltreEtiketi("Ürün"), _lkpUrun,
            FiltreEtiketi("Özel fiyat"), _spnFiyat,
            Buton("Kaydet", async (_, _) => await KaydetAsync(), 100),
            Buton("Seçiliyi sil", async (_, _) => await SilAsync(), 110),
            _lblListeFiyati
        });

        // --- Yerleşim
        var yerlesim = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(14, 8, 14, 10) };
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, duzenleyebilir ? 58 : 0));
        yerlesim.Controls.Add(bilgi, 0, 0);
        yerlesim.Controls.Add(_grid, 0, 1);
        yerlesim.Controls.Add(ekle, 0, 2);
        ekle.Visible = duzenleyebilir;
        Controls.Add(yerlesim);

        Load += async (_, _) => { if (!DesignMode) await IlkYuklemeAsync(); };
    }

    private async Task IlkYuklemeAsync()
    {
        if (_duzenleyebilir) await UrunleriYukleAsync();
        await ListeyiYukleAsync();
    }

    // Aktif ürünler (pasif ürüne özel fiyat vermenin anlamı yok).
    private async Task UrunleriYukleAsync()
    {
        try
        {
            var sonuc = await Servis<UrunServisi>().ListeleAsync();
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            _urunler = sonuc.Veri!.Where(u => u.AktifMi).OrderBy(u => u.UrunKodu)
                                  .Select(u => new UrunSecenek(u.Id, $"{u.UrunKodu} - {u.Ad}", u.ListeFiyati))
                                  .ToList();
            _lkpUrun.Properties.DataSource = _urunler;
            _lkpUrun.Properties.DisplayMember = nameof(UrunSecenek.Ad);
            _lkpUrun.Properties.ValueMember = nameof(UrunSecenek.Id);
            _lkpUrun.Properties.Columns.Clear();
            _lkpUrun.Properties.Columns.Add(new LookUpColumnInfo(nameof(UrunSecenek.Ad), "Ürün"));
            _lkpUrun.Properties.Columns.Add(new LookUpColumnInfo(nameof(UrunSecenek.ListeFiyati), "Liste fiyatı")
            {
                FormatType = DevExpress.Utils.FormatType.Numeric,
                FormatString = "N2"
            });
        }
        catch (Exception ex)
        {
            Hata("Ürünler yüklenemedi:\n" + ex.GetBaseException().Message);
        }
    }

    private async Task ListeyiYukleAsync()
    {
        try
        {
            var sonuc = await Servis<OzelFiyatServisi>().ListeleAsync(_bayiId);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            _grid.DataSource = sonuc.Veri;
        }
        catch (Exception ex)
        {
            Hata("Özel fiyatlar yüklenemedi:\n" + ex.GetBaseException().Message);
        }
    }

    private void ListeFiyatiGoster()
    {
        var urun = _urunler.FirstOrDefault(u => Equals(u.Id, _lkpUrun.EditValue));
        _lblListeFiyati.Text = urun is null ? "" : $"Liste fiyatı: {urun.ListeFiyati:N2} TL";
    }

    private async Task KaydetAsync()
    {
        if (_lkpUrun.EditValue is not int urunId) { Hata("Ürün seçilmeli."); return; }
        try
        {
            var sonuc = await Servis<OzelFiyatServisi>().KaydetAsync(_bayiId, urunId, _spnFiyat.Value);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            if (sonuc.Mesaj.Contains("Dikkat")) Bilgi(sonuc.Mesaj);   // Liste fiyatından yüksekse kullanıcı bilsin
            await ListeyiYukleAsync();
        }
        catch (Exception ex)
        {
            Hata("Özel fiyat kaydedilemedi:\n" + ex.GetBaseException().Message);
        }
    }

    private async Task SilAsync()
    {
        if (_gv.GetFocusedRow() is not OzelFiyatSatiri satir) { Bilgi("Önce listeden bir ürün seçin."); return; }
        if (!Onayla($"{satir.UrunAd} için özel fiyat silinsin mi? Bu üründe tekrar liste fiyatı geçerli olur.")) return;
        try
        {
            var sonuc = await Servis<OzelFiyatServisi>().SilAsync(satir.Id);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            await ListeyiYukleAsync();
        }
        catch (Exception ex)
        {
            Hata("Özel fiyat silinemedi:\n" + ex.GetBaseException().Message);
        }
    }

    // Ürün seçim listesindeki bir satır.
    public sealed record UrunSecenek(int Id, string Ad, decimal ListeFiyati);
}
