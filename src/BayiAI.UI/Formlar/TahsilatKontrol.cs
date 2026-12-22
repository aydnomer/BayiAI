using BayiAI.Business.Servisler;
using BayiAI.Core.Enums;
using BayiAI.UI.Altyapi;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using static BayiAI.UI.Altyapi.Gorunum;

namespace BayiAI.UI.Formlar;

// Tahsilatlar ekranı: Bayilerden alınan ödemeler. Yeni tahsilat bayinin carisine alacak yazar
// ve seçilen kasa / bankanın bakiyesini artırır.
public class TahsilatKontrol : TemelKontrol
{
    private readonly DateEdit _dtBaslangic = TarihKutusu(new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1));
    private readonly DateEdit _dtBitis = TarihKutusu(DateTime.Today);
    private readonly GridControl _grid;
    private readonly GridView _gv;
    private readonly LabelControl _lblToplam, _lblAdet, _lblNakit, _lblBanka;
    private readonly SimpleButton _btnYeni, _btnIptal;

    public TahsilatKontrol()
    {
        _btnYeni = Buton("Yeni tahsilat", async (_, _) => await YeniAsync(), 130);
        _btnIptal = Buton("İptal et", async (_, _) => await IptalEtAsync(), 100);
        var ust = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
        ust.Controls.AddRange(new Control[]
        {
            Baslik("Tahsilatlar"),
            FiltreEtiketi("Başlangıç"), _dtBaslangic,
            FiltreEtiketi("Bitiş"), _dtBitis,
            Buton("Listele", async (_, _) => await YukleAsync(), 90),
            _btnYeni,
            _btnIptal,
            Buton("Excel'e aktar", (_, _) => ExcelAktar(this, _grid, "Tahsilatlar"), 120),
        });

        var kutular = KutuSatiri(
            Kutu("Toplam tahsilat", out _lblToplam),
            Kutu("Tahsilat sayısı", out _lblAdet),
            Kutu("Nakit", out _lblNakit),
            Kutu("Havale, çek ve kart", out _lblBanka));

        (_grid, _gv) = Tablo(altToplam: true, aramaKutusu: true);
        Sutun(_gv, nameof(TahsilatListeSatiri.Tarih), "Tarih", "dd.MM.yyyy HH:mm", tarihMi: true);
        Sutun(_gv, nameof(TahsilatListeSatiri.Bayi), "Bayi");
        Sutun(_gv, nameof(TahsilatListeSatiri.Hesap), "Hesap");
        Sutun(_gv, nameof(TahsilatListeSatiri.OdemeTipi), "Ödeme tipi");
        Sutun(_gv, nameof(TahsilatListeSatiri.Aciklama), "Açıklama");
        Sutun(_gv, nameof(TahsilatListeSatiri.Tutar), "Tutar (TL)", "N2", toplam: true);
        _gv.Columns[nameof(TahsilatListeSatiri.Bayi)].Width = 220;

        var yerlesim = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(18, 10, 18, 12) };
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 120));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        yerlesim.Controls.Add(ust, 0, 0);
        yerlesim.Controls.Add(kutular, 0, 1);
        yerlesim.Controls.Add(Grup("Tahsilat listesi", _grid), 0, 2);
        Controls.Add(yerlesim);

        Load += async (_, _) =>
        {
            if (DesignMode) return;
            _btnYeni.Visible = _btnIptal.Visible = Oturum.YetkiVarMi(Yetki.Tahsilat);   // Cari görebilen satışçı sadece listeyi görür
            await YukleAsync();
        };
    }

    private async Task YukleAsync()
    {
        DateTime bas = _dtBaslangic.DateTime.Date, bit = _dtBitis.DateTime.Date;
        if (bit < bas) { Hata("Bitiş tarihi başlangıçtan önce olamaz."); return; }
        try
        {
            KapsamiYenile();
            var sonuc = await Servis<TahsilatServisi>().ListeSatirlariAsync(bas, bit);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            var liste = sonuc.Veri!;
            string nakit = TahsilatServisi.OdemeTipiAdi(OdemeTipi.Nakit);

            _grid.DataSource = liste;
            _lblToplam.Text = $"{liste.Sum(x => x.Tutar):N2} TL";
            _lblAdet.Text = liste.Count.ToString("N0");
            _lblNakit.Text = $"{liste.Where(x => x.OdemeTipi == nakit).Sum(x => x.Tutar):N2} TL";
            _lblBanka.Text = $"{liste.Where(x => x.OdemeTipi != nakit).Sum(x => x.Tutar):N2} TL";
        }
        catch (Exception ex)
        {
            Hata("Tahsilatlar yüklenemedi:\n" + ex.GetBaseException().Message);
        }
    }

    // Seçili tahsilatı iptal eder; bayinin borcu ve kasa bakiyesi eski haline döner.
    private async Task IptalEtAsync()
    {
        if (_gv.GetFocusedRow() is not TahsilatListeSatiri satir) { Bilgi("Önce listeden bir tahsilat seçin."); return; }
        if (!Onayla($"{satir.Bayi} firmasından alınan {satir.Tutar:N2} TL tahsilat iptal edilsin mi?\n" +
                    "Bayinin borcu artar, hesap bakiyesi azalır. Bu işlem geri alınamaz.")) return;
        try
        {
            KapsamiYenile();
            var sonuc = await Servis<TahsilatServisi>().IptalEtAsync(satir.Id);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            Bilgi(sonuc.Mesaj);
            await YukleAsync();
        }
        catch (Exception ex)
        {
            Hata("Tahsilat iptal edilemedi:\n" + ex.GetBaseException().Message);
        }
    }

    private async Task YeniAsync()
    {
        using var form = new TahsilatForm();
        if (form.ShowDialog(FindForm()) == DialogResult.OK) await YukleAsync();
    }
}
