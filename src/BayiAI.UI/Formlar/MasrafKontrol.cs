using BayiAI.Business.Servisler;
using BayiAI.UI.Altyapi;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using static BayiAI.UI.Altyapi.Gorunum;

namespace BayiAI.UI.Formlar;

// Masraflar ekranı: Seçilen tarihler arasındaki giderler, özet kutuları, yeni masraf ve silme.
// Masraf, seçilen kasa veya bankanın bakiyesinden düşer (Kasa ve Bankalar ekranında "Çıkış" olarak görünür).
public class MasrafKontrol : TemelKontrol
{
    private readonly DateEdit _dtBaslangic = TarihKutusu(new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1));
    private readonly DateEdit _dtBitis = TarihKutusu(DateTime.Today);
    private readonly GridControl _grid;
    private readonly GridView _gv;
    private readonly LabelControl _lblToplam;
    private readonly LabelControl _lblAdet;
    private readonly LabelControl _lblEnBuyuk;
    private readonly LabelControl _lblOrtalama;

    public MasrafKontrol()
    {
        // --- Üst çubuk: Başlık, tarih aralığı ve butonlar
        var ust = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
        ust.Controls.AddRange(new Control[]
        {
            Baslik("Masraflar"),
            FiltreEtiketi("Başlangıç"), _dtBaslangic,
            FiltreEtiketi("Bitiş"), _dtBitis,
            Buton("Listele", async (_, _) => await YukleAsync(), 90),
            Buton("Yeni masraf", async (_, _) => await YeniAsync(), 120),
            Buton("Sil", async (_, _) => await SilAsync(), 80),
            Buton("Excel'e aktar", (_, _) => ExcelAktar(this, _grid, "Masraflar"), 120),
        });

        // --- Özet kutuları
        var kutular = KutuSatiri(
            Kutu("Dönem toplamı", out _lblToplam),
            Kutu("Masraf sayısı", out _lblAdet),
            Kutu("En büyük kalem", out _lblEnBuyuk),
            Kutu("Günlük ortalama", out _lblOrtalama));

        // --- Liste
        (_grid, _gv) = Tablo(altToplam: true, aramaKutusu: true);
        Sutun(_gv, nameof(MasrafSatiri.Tarih), "Tarih", "dd.MM.yyyy HH:mm", tarihMi: true);
        Sutun(_gv, nameof(MasrafSatiri.Kategori), "Kategori");
        Sutun(_gv, nameof(MasrafSatiri.Aciklama), "Açıklama");
        Sutun(_gv, nameof(MasrafSatiri.Hesap), "Ödendiği hesap");
        Sutun(_gv, nameof(MasrafSatiri.Tutar), "Tutar (TL)", "N2", toplam: true);
        _gv.Columns[nameof(MasrafSatiri.Aciklama)].Width = 260;

        // --- Yerleşim
        var yerlesim = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(18, 10, 18, 12) };
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 120));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        yerlesim.Controls.Add(ust, 0, 0);
        yerlesim.Controls.Add(kutular, 0, 1);
        yerlesim.Controls.Add(Grup("Masraf listesi", _grid), 0, 2);
        Controls.Add(yerlesim);

        Load += async (_, _) => { if (!DesignMode) await YukleAsync(); };
    }

    private async Task YukleAsync()
    {
        DateTime bas = _dtBaslangic.DateTime.Date, bit = _dtBitis.DateTime.Date;
        if (bit < bas) { Hata("Bitiş tarihi başlangıçtan önce olamaz."); return; }

        try
        {
            KapsamiYenile();
            var sonuc = await Servis<MasrafServisi>().ListeleAsync(bas, bit);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            var liste = sonuc.Veri!;

            _grid.DataSource = liste;
            decimal toplam = liste.Sum(x => x.Tutar);
            int gun = (bit - bas).Days + 1;
            var enBuyuk = liste.GroupBy(x => x.Kategori)
                               .Select(g => (Kategori: g.Key, Tutar: g.Sum(x => x.Tutar)))
                               .OrderByDescending(x => x.Tutar)
                               .FirstOrDefault();

            _lblToplam.Text = $"{toplam:N2} TL";
            _lblAdet.Text = liste.Count.ToString("N0");
            _lblEnBuyuk.Text = enBuyuk.Kategori is null ? "-" : $"{enBuyuk.Kategori}: {enBuyuk.Tutar:N0} TL";
            _lblOrtalama.Text = $"{toplam / gun:N2} TL";
        }
        catch (Exception ex)
        {
            Hata("Masraflar yüklenemedi:\n" + ex.GetBaseException().Message);
        }
    }

    private async Task YeniAsync()
    {
        using var form = new MasrafForm();
        if (form.ShowDialog(FindForm()) == DialogResult.OK) await YukleAsync();
    }

    private async Task SilAsync()
    {
        if (_gv.GetFocusedRow() is not MasrafSatiri satir) { Bilgi("Önce listeden bir masraf seçin."); return; }
        if (!Onayla($"{satir.Tarih:dd.MM.yyyy} tarihli {satir.Tutar:N2} TL \"{satir.Kategori}\" masrafı silinsin mi?\n" +
                    $"Tutar {satir.Hesap} hesabına geri eklenir.")) return;

        try
        {
            var sonuc = await Servis<MasrafServisi>().SilAsync(satir.Id);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            await YukleAsync();
        }
        catch (Exception ex)
        {
            Hata("Masraf silinemedi:\n" + ex.GetBaseException().Message);
        }
    }
}
