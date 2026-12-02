using BayiAI.Business.Servisler;
using BayiAI.UI.Altyapi;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using static BayiAI.UI.Altyapi.Gorunum;

namespace BayiAI.UI.Formlar;

// İşlem kayıtları ekranı: Kim, ne zaman, hangi kayıtta ne yaptı. Sadece okuma.
// Satır seçilince alttaki kutuda kaydın önceki ve sonraki hali görünür.
public class LogKontrol : TemelKontrol
{
    private const string TumTablolar = "Tümü";

    private readonly DateEdit _dtBaslangic = TarihKutusu(DateTime.Today.AddDays(-7));
    private readonly DateEdit _dtBitis = TarihKutusu(DateTime.Today);
    private readonly ComboBoxEdit _cmbTablo = new() { Width = 150 };
    private readonly GridControl _grid;
    private readonly GridView _gv;
    private readonly MemoEdit _txtDetay = new();
    private readonly LabelControl _lblAdet, _lblKisi, _lblSilme, _lblSon;

    public LogKontrol()
    {
        _cmbTablo.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        _cmbTablo.Properties.Items.Add(TumTablolar);
        _cmbTablo.SelectedIndex = 0;
        _cmbTablo.Margin = new Padding(0, 12, 12, 0);
        _cmbTablo.Properties.Appearance.Font = Yazi(10F);
        _cmbTablo.Properties.Appearance.Options.UseFont = true;

        var ust = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
        ust.Controls.AddRange(new Control[]
        {
            Baslik("İşlem Kayıtları"),
            FiltreEtiketi("Başlangıç"), _dtBaslangic,
            FiltreEtiketi("Bitiş"), _dtBitis,
            FiltreEtiketi("Tablo"), _cmbTablo,
            Buton("Listele", async (_, _) => await YukleAsync(), 90),
            Buton("Excel'e aktar", (_, _) => ExcelAktar(this, _grid, "IslemKayitlari"), 120),
        });

        var kutular = KutuSatiri(
            Kutu("Kayıt sayısı", out _lblAdet),
            Kutu("İşlem yapan kişi", out _lblKisi),
            Kutu("Silme işlemi", out _lblSilme),
            Kutu("Son işlem", out _lblSon));

        (_grid, _gv) = Tablo(aramaKutusu: true);
        Sutun(_gv, nameof(IslemLogSatiri.Tarih), "Tarih", "dd.MM.yyyy HH:mm:ss", tarihMi: true);
        Sutun(_gv, nameof(IslemLogSatiri.Kullanici), "Kullanıcı");
        Sutun(_gv, nameof(IslemLogSatiri.Tablo), "Tablo");
        Sutun(_gv, nameof(IslemLogSatiri.KayitId), "Kayıt No");
        Sutun(_gv, nameof(IslemLogSatiri.Islem), "İşlem");
        Sutun(_gv, nameof(IslemLogSatiri.YeniDeger), "Yeni değer");
        _gv.Columns[nameof(IslemLogSatiri.YeniDeger)].Width = 320;
        _gv.FocusedRowChanged += (_, _) => DetayGoster();
        // Silme işlemleri kırmızı.
        _gv.RowStyle += (_, e) =>
        {
            if (_gv.GetRow(e.RowHandle) is IslemLogSatiri { Islem: "Sil" })
            {
                e.Appearance.ForeColor = Kirmizi;
                e.Appearance.Options.UseForeColor = true;
            }
        };

        _txtDetay.Properties.ReadOnly = true;
        _txtDetay.Properties.ScrollBars = ScrollBars.Vertical;
        _txtDetay.Properties.Appearance.Font = new Font("Consolas", 10F);
        _txtDetay.Properties.Appearance.Options.UseFont = true;

        var yerlesim = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(18, 10, 18, 12) };
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 110));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Percent, 70F));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Percent, 30F));
        yerlesim.Controls.Add(ust, 0, 0);
        yerlesim.Controls.Add(kutular, 0, 1);
        yerlesim.Controls.Add(Grup("Kayıtlar", _grid), 0, 2);
        yerlesim.Controls.Add(Grup("Seçili kaydın ayrıntısı", _txtDetay), 0, 3);
        Controls.Add(yerlesim);

        Load += async (_, _) => { if (!DesignMode) await YukleAsync(); };
    }

    private async Task YukleAsync()
    {
        DateTime bas = _dtBaslangic.DateTime.Date, bit = _dtBitis.DateTime.Date;
        string? tablo = _cmbTablo.Text is TumTablolar or "" ? null : _cmbTablo.Text;
        try
        {
            KapsamiYenile();
            var sonuc = await Servis<IslemLogServisi>().LogSatirlariAsync(bas, bit, tablo);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            var liste = sonuc.Veri!;

            _grid.DataSource = liste;
            _lblAdet.Text = liste.Count.ToString("N0");
            _lblKisi.Text = liste.Select(x => x.Kullanici).Distinct().Count().ToString("N0");
            _lblSilme.Text = liste.Count(x => x.Islem == "Sil").ToString("N0");
            _lblSon.Text = liste.Count > 0 ? liste[0].Tarih.ToString("dd.MM.yyyy HH:mm") : "-";

            // Tablo listesi, filtresiz yüklemede gelen tablolardan oluşur (seçim korunur).
            if (tablo is null)
            {
                _cmbTablo.Properties.Items.Clear();
                _cmbTablo.Properties.Items.Add(TumTablolar);
                _cmbTablo.Properties.Items.AddRange(liste.Select(x => x.Tablo).Distinct().OrderBy(x => x).ToArray());
                _cmbTablo.SelectedIndex = 0;
            }
            DetayGoster();
        }
        catch (Exception ex)
        {
            Hata("İşlem kayıtları yüklenemedi:\n" + ex.GetBaseException().Message);
        }
    }

    private void DetayGoster()
    {
        if (_gv.GetFocusedRow() is not IslemLogSatiri s) { _txtDetay.Text = ""; return; }
        _txtDetay.Text =
            $"{s.Tarih:dd.MM.yyyy HH:mm:ss}  •  {s.Kullanici}  •  {s.Tablo} #{s.KayitId}  •  {s.Islem}{Environment.NewLine}{Environment.NewLine}" +
            $"Önceki hali : {s.EskiDeger ?? "-"}{Environment.NewLine}" +
            $"Yeni hali   : {s.YeniDeger ?? "-"}";
    }
}
