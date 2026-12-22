using BayiAI.Business.Servisler;
using BayiAI.Core.Enums;
using BayiAI.UI.Altyapi;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using static BayiAI.UI.Altyapi.Gorunum;

namespace BayiAI.UI.Formlar;

// Faturalar ekranı: Kesilen faturalar, vadesi geçenler kırmızı. Yanlış kesilen fatura buradan iptal edilir;
// fatura, Siparişler ekranında sevk edilmiş sipariş seçilip "Fatura kes" ile kesilir.
public class FaturaKontrol : TemelKontrol
{
    private readonly DateEdit _dtBaslangic = TarihKutusu(new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1));
    private readonly DateEdit _dtBitis = TarihKutusu(DateTime.Today);
    private readonly CheckEdit _chkVadesiGecen = new() { Text = "Sadece vadesi geçenler", Width = 200 };
    private readonly GridControl _grid;
    private readonly GridView _gv;
    private readonly SimpleButton _btnIptal;
    private readonly LabelControl _lblAdet, _lblToplam, _lblGecenTutar, _lblGecenAdet;

    public FaturaKontrol()
    {
        _chkVadesiGecen.Margin = new Padding(0, 15, 12, 0);
        _chkVadesiGecen.Properties.Appearance.Font = Yazi(10F);
        _chkVadesiGecen.Properties.Appearance.Options.UseFont = true;
        _chkVadesiGecen.CheckedChanged += async (_, _) => await YukleAsync();

        _btnIptal = Buton("İptal et", async (_, _) => await IptalEtAsync(), 100);
        var ust = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
        ust.Controls.AddRange(new Control[]
        {
            Baslik("Faturalar"),
            FiltreEtiketi("Başlangıç"), _dtBaslangic,
            FiltreEtiketi("Bitiş"), _dtBitis,
            _chkVadesiGecen,
            Buton("Listele", async (_, _) => await YukleAsync(), 90),
            Buton("Yazdır / PDF", async (_, _) => await YazdirAsync(), 120),
            _btnIptal,
            Buton("Excel'e aktar", (_, _) => ExcelAktar(this, _grid, "Faturalar"), 120),
        });

        var bilgi = Etiket("Yeni fatura: Siparişler ekranında sevk edilmiş siparişi seçip \"Fatura kes\" butonuna basın. " +
                           "Kesilen fatura bayinin carisine borç olarak yazılır.", 9.5F, FontStyle.Regular, SonukYazi);

        var kutular = KutuSatiri(
            Kutu("Fatura sayısı", out _lblAdet),
            Kutu("Toplam (KDV dahil)", out _lblToplam),
            Kutu("Vadesi geçen tutar", out _lblGecenTutar),
            Kutu("Vadesi geçen fatura", out _lblGecenAdet));

        (_grid, _gv) = Tablo(altToplam: true, aramaKutusu: true);
        Sutun(_gv, nameof(FaturaListeSatiri.FaturaNo), "Fatura No");
        Sutun(_gv, nameof(FaturaListeSatiri.FaturaTarihi), "Tarih", "dd.MM.yyyy", tarihMi: true);
        Sutun(_gv, nameof(FaturaListeSatiri.VadeTarihi), "Vade", "dd.MM.yyyy", tarihMi: true);
        Sutun(_gv, nameof(FaturaListeSatiri.Bayi), "Bayi");
        Sutun(_gv, nameof(FaturaListeSatiri.SiparisNo), "Sipariş No");
        Sutun(_gv, nameof(FaturaListeSatiri.AraToplam), "Ara toplam (TL)", "N2", toplam: true);
        Sutun(_gv, nameof(FaturaListeSatiri.KdvTutari), "KDV (TL)", "N2", toplam: true);
        Sutun(_gv, nameof(FaturaListeSatiri.GenelToplam), "Genel toplam (TL)", "N2", toplam: true);
        Sutun(_gv, nameof(FaturaListeSatiri.GecikmeGun), "Gecikme (gün)", "N0");
        _gv.Columns[nameof(FaturaListeSatiri.Bayi)].Width = 220;
        // Vadesi geçen fatura kırmızı.
        _gv.RowStyle += (_, e) =>
        {
            if (_gv.GetRow(e.RowHandle) is FaturaListeSatiri { GecikmeGun: > 0 })
            {
                e.Appearance.ForeColor = Kirmizi;
                e.Appearance.Options.UseForeColor = true;
            }
        };

        var yerlesim = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(18, 10, 18, 12) };
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 110));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        yerlesim.Controls.Add(ust, 0, 0);
        yerlesim.Controls.Add(bilgi, 0, 1);
        yerlesim.Controls.Add(kutular, 0, 2);
        yerlesim.Controls.Add(Grup("Fatura listesi", _grid), 0, 3);
        Controls.Add(yerlesim);

        Load += async (_, _) =>
        {
            if (DesignMode) return;
            _btnIptal.Visible = Oturum.YetkiVarMi(Yetki.Fatura);   // Cari görebilen satışçı sadece listeyi görür
            await YukleAsync();
        };
    }

    // Seçili faturanın önizlemesini açar; oradan yazıcıya veya "Microsoft Print to PDF" ile PDF'e gönderilir.
    private async Task YazdirAsync()
    {
        if (_gv.GetFocusedRow() is not FaturaListeSatiri satir) { Hata("Önce listeden bir fatura seçin."); return; }
        try
        {
            var sonuc = await Servis<FaturaServisi>().YazdirmaVerisiAsync(satir.Id);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            FaturaYazdirici.Onizle(this, sonuc.Veri!);
        }
        catch (Exception ex)
        {
            Hata("Fatura çıktısı hazırlanamadı:\n" + ex.GetBaseException().Message);
        }
    }

    // Seçili faturayı iptal eder; cari borcu da kalkar.
    private async Task IptalEtAsync()
    {
        if (_gv.GetFocusedRow() is not FaturaListeSatiri satir) { Bilgi("Önce listeden bir fatura seçin."); return; }
        if (!Onayla($"{satir.FaturaNo} ({satir.Bayi}, {satir.GenelToplam:N2} TL) iptal edilsin mi?\n" +
                    "Faturanın bayi carisindeki borcu kalkar, sipariş yeniden faturalanabilir. Bu işlem geri alınamaz.")) return;
        try
        {
            KapsamiYenile();
            var sonuc = await Servis<FaturaServisi>().IptalEtAsync(satir.Id);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            Bilgi(sonuc.Mesaj);
            await YukleAsync();
        }
        catch (Exception ex)
        {
            Hata("Fatura iptal edilemedi:\n" + ex.GetBaseException().Message);
        }
    }

    private async Task YukleAsync()
    {
        DateTime bas = _dtBaslangic.DateTime.Date, bit = _dtBitis.DateTime.Date;
        if (bit < bas) { Hata("Bitiş tarihi başlangıçtan önce olamaz."); return; }
        try
        {
            KapsamiYenile();
            var sonuc = await Servis<FaturaServisi>().ListeSatirlariAsync(bas, bit, sadeceVadesiGecen: _chkVadesiGecen.Checked);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            var liste = sonuc.Veri!;
            var gecen = liste.Where(x => x.GecikmeGun > 0).ToList();

            _grid.DataSource = liste;
            _lblAdet.Text = liste.Count.ToString("N0");
            _lblToplam.Text = $"{liste.Sum(x => x.GenelToplam):N2} TL";
            _lblGecenTutar.Text = $"{gecen.Sum(x => x.GenelToplam):N2} TL";
            _lblGecenAdet.Text = gecen.Count.ToString("N0");
        }
        catch (Exception ex)
        {
            Hata("Faturalar yüklenemedi:\n" + ex.GetBaseException().Message);
        }
    }
}
