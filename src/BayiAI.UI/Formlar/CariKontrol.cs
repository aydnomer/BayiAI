using BayiAI.Business.Servisler;
using BayiAI.Core.Enums;
using BayiAI.UI.Altyapi;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraPrinting;
using DevExpress.XtraPrinting.Links;
using static BayiAI.UI.Altyapi.Gorunum;

namespace BayiAI.UI.Formlar;

// Cari hesaplar ekranı: Solda bayiler ve güncel bakiyeleri, sağda seçilen bayinin ekstresi
// (dönem başı devir, borç / alacak hareketleri, yürüyen bakiye). Ekstre Excel'e ve PDF'e aktarılabilir.
public class CariKontrol : TemelKontrol
{
    private readonly DateEdit _dtBaslangic = TarihKutusu(new DateTime(DateTime.Today.Year, 1, 1));
    private readonly DateEdit _dtBitis = TarihKutusu(DateTime.Today);
    private readonly GridControl _gridBayi, _gridEkstre;
    private readonly GridView _gvBayi, _gvEkstre;
    private readonly LabelControl _lblDevir, _lblBorc, _lblAlacak, _lblSonBakiye;
    private readonly GroupControl _grpEkstre;
    private readonly SimpleButton _btnTahsilat, _btnIade;
    private CariEkstre? _ekstre;
    // Aynı ekranın sorguları aynı veritabanı bağlantısını kullanır; üst üste binmesinler diye sıraya alınır.
    private readonly SemaphoreSlim _kilit = new(1, 1);
    private bool _bayilerYukleniyor;   // Liste doldurulurken satır değişimi ekstreyi tetiklemesin

    public CariKontrol()
    {
        _btnTahsilat = Buton("Tahsilat al", async (_, _) => await TahsilatAsync(), 120);
        _btnIade = Buton("İade / fiyat farkı", async (_, _) => await IadeAsync(), 140);
        var ust = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
        ust.Controls.AddRange(new Control[]
        {
            Baslik("Cari Hesaplar"),
            FiltreEtiketi("Başlangıç"), _dtBaslangic,
            FiltreEtiketi("Bitiş"), _dtBitis,
            Buton("Ekstre getir", async (_, _) => await EkstreGetirAsync(), 110),
            _btnTahsilat,
            _btnIade,
            Buton("Excel'e aktar", (_, _) => ExcelAktar(this, _gridEkstre, DosyaOneki()), 120),
            Buton("PDF'e aktar", (_, _) => PdfAktar(), 110),
        });

        // --- Sol: Bayiler ve bakiyeleri. Satır seçilince ekstre gelir.
        (_gridBayi, _gvBayi) = Tablo(altToplam: true, aramaKutusu: true);
        Sutun(_gvBayi, nameof(BayiBakiyeSatiri.Kod), "Kod");
        Sutun(_gvBayi, nameof(BayiBakiyeSatiri.Unvan), "Bayi");
        Sutun(_gvBayi, nameof(BayiBakiyeSatiri.Bakiye), "Bakiye (TL)", "N2", toplam: true);
        _gvBayi.Columns[nameof(BayiBakiyeSatiri.Kod)].Width = 70;
        _gvBayi.Columns[nameof(BayiBakiyeSatiri.Unvan)].Width = 160;
        _gvBayi.Columns[nameof(BayiBakiyeSatiri.Bakiye)].Width = 115;   // Milyonluk tutar da sığsın
        _gvBayi.FocusedRowChanged += async (_, _) => { if (!_bayilerYukleniyor) await EkstreYukleAsync(); };
        // Borçlu bayi kırmızı, avanslı (eksi bakiye) yeşil.
        _gvBayi.RowCellStyle += (_, e) =>
        {
            if (e.Column.FieldName != nameof(BayiBakiyeSatiri.Bakiye) || e.CellValue is not decimal d || d == 0) return;
            e.Appearance.ForeColor = d > 0 ? Kirmizi : Yesil;
            e.Appearance.Options.UseForeColor = true;
        };

        // --- Sağ: Özet kutuları + ekstre tablosu.
        var kutular = KutuSatiri(
            Kutu("Dönem başı devir", out _lblDevir),
            Kutu("Dönem borcu", out _lblBorc),
            Kutu("Dönem alacağı", out _lblAlacak),
            Kutu("Dönem sonu bakiye", out _lblSonBakiye));

        (_gridEkstre, _gvEkstre) = Tablo(altToplam: true);
        Sutun(_gvEkstre, nameof(EkstreSatiri.Tarih), "Tarih", "dd.MM.yyyy HH:mm", tarihMi: true);
        Sutun(_gvEkstre, nameof(EkstreSatiri.Islem), "İşlem");
        Sutun(_gvEkstre, nameof(EkstreSatiri.Aciklama), "Açıklama");
        Sutun(_gvEkstre, nameof(EkstreSatiri.Borc), "Borç (TL)", "N2", toplam: true);
        Sutun(_gvEkstre, nameof(EkstreSatiri.Alacak), "Alacak (TL)", "N2", toplam: true);
        Sutun(_gvEkstre, nameof(EkstreSatiri.Bakiye), "Bakiye (TL)", "N2");
        _gvEkstre.Columns[nameof(EkstreSatiri.Tarih)].Width = 125;   // Saat de sığsın
        _gvEkstre.Columns[nameof(EkstreSatiri.Aciklama)].Width = 210;
        _gvEkstre.OptionsCustomization.AllowSort = false;   // Yürüyen bakiye tarih sırasıyla anlamlı
        EksiKirmizi(_gvEkstre, nameof(EkstreSatiri.Bakiye));

        var sag = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
        sag.RowStyles.Add(new RowStyle(SizeType.Absolute, 110));
        sag.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        sag.Controls.Add(kutular, 0, 0);
        _grpEkstre = Grup("Ekstre", _gridEkstre);
        sag.Controls.Add(_grpEkstre, 0, 1);

        var govde = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        govde.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36F));
        govde.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 64F));
        govde.Controls.Add(Grup("Bayiler", _gridBayi), 0, 0);
        govde.Controls.Add(sag, 1, 0);

        var yerlesim = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(18, 10, 18, 12) };
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        yerlesim.Controls.Add(ust, 0, 0);
        yerlesim.Controls.Add(govde, 0, 1);
        Controls.Add(yerlesim);

        Load += async (_, _) =>
        {
            if (DesignMode) return;
            _btnTahsilat.Visible = Oturum.YetkiVarMi(Yetki.Tahsilat);
            _btnIade.Visible = Oturum.YetkiVarMi(Yetki.Fatura);
            await BayileriYukleAsync();
        };
    }

    private int? SeciliBayiId => (_gvBayi.GetFocusedRow() as BayiBakiyeSatiri)?.Id;

    // Bayiler bakiyeleriyle. Yenilemeden sonra aynı bayi seçili kalır.
    private async Task BayileriYukleAsync(int? secilecekId = null)
    {
        await _kilit.WaitAsync();
        _bayilerYukleniyor = true;
        try
        {
            KapsamiYenile();
            var bayiSonuc = await Servis<BayiServisi>().ListeleAsync();
            if (!bayiSonuc.Basarili) { Hata(bayiSonuc.Mesaj); return; }
            var bakiyeSonuc = await Servis<CariServisi>().TumBakiyelerAsync();
            if (!bakiyeSonuc.Basarili) { Hata(bakiyeSonuc.Mesaj); return; }
            var bakiyeler = bakiyeSonuc.Veri!;

            var liste = bayiSonuc.Veri!
                .Select(b => new BayiBakiyeSatiri(b.Id, b.BayiKodu, b.Unvan, bakiyeler.GetValueOrDefault(b.Id)))
                .OrderByDescending(x => x.Bakiye)       // En çok borçlu en üstte
                .ThenBy(x => x.Unvan)
                .ToList();
            _gridBayi.DataSource = liste;

            if (secilecekId is int id)
            {
                int satir = _gvBayi.LocateByValue(nameof(BayiBakiyeSatiri.Id), id);
                if (satir >= 0) _gvBayi.FocusedRowHandle = satir;
            }
        }
        catch (Exception ex)
        {
            Hata("Cari hesaplar yüklenemedi:\n" + ex.GetBaseException().Message);
            return;
        }
        finally
        {
            _bayilerYukleniyor = false;
            _kilit.Release();
        }
        await EkstreYukleAsync();
    }

    // "Ekstre getir" düğmesi: Liste değişmese bile yenilendiği belli olsun diye başlığa saat yazılır.
    private async Task EkstreGetirAsync()
    {
        if (SeciliBayiId is null) { Hata("Önce listeden bir bayi seçin."); return; }
        if (await EkstreYukleAsync()) _grpEkstre.Text += $"  •  Yenilendi: {DateTime.Now:HH:mm:ss}";
    }

    // Seçili bayinin ekstresini yükler. Ekstre geldiyse true döner.
    private async Task<bool> EkstreYukleAsync()
    {
        DateTime bas = _dtBaslangic.DateTime.Date, bit = _dtBitis.DateTime.Date;
        if (bit < bas) { Hata("Bitiş tarihi başlangıçtan önce olamaz."); return false; }

        await _kilit.WaitAsync();
        try
        {
            // Sıra beklerken seçim değişmiş olabilir: Her zaman o anki seçili bayi okunur.
            if (SeciliBayiId is not int bayiId) { EkstreTemizle(); return false; }
            var sonuc = await Servis<CariServisi>().EkstreAsync(bayiId, bas, bit);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return false; }
            _ekstre = sonuc.Veri!;

            _gridEkstre.DataSource = _ekstre.Satirlar
                .Select(s => new EkstreSatiri(s.Tarih, IslemAdi(s.IslemTipi), s.Aciklama, s.Borc, s.Alacak, s.Bakiye))
                .ToList();
            _grpEkstre.Text = $"Ekstre: {_ekstre.BayiUnvan} ({bas:dd.MM.yyyy} - {bit:dd.MM.yyyy})";
            _lblDevir.Text = $"{_ekstre.Devir:N2} TL";
            _lblBorc.Text = $"{_ekstre.ToplamBorc:N2} TL";
            _lblAlacak.Text = $"{_ekstre.ToplamAlacak:N2} TL";
            _lblSonBakiye.Text = $"{_ekstre.SonBakiye:N2} TL";
            _lblSonBakiye.ForeColor = _ekstre.SonBakiye > 0 ? Kirmizi : Yesil;
            return true;
        }
        catch (Exception ex)
        {
            Hata("Ekstre yüklenemedi:\n" + ex.GetBaseException().Message);
            return false;
        }
        finally
        {
            _kilit.Release();
        }
    }

    private void EkstreTemizle()
    {
        _ekstre = null;
        _gridEkstre.DataSource = null;
        _grpEkstre.Text = "Ekstre";
        foreach (var l in new[] { _lblDevir, _lblBorc, _lblAlacak, _lblSonBakiye }) l.Text = "-";
    }

    public static string IslemAdi(CariIslemTipi tip) => tip switch
    {
        CariIslemTipi.Fatura => "Fatura",
        CariIslemTipi.Tahsilat => "Tahsilat",
        CariIslemTipi.Iade => "İade",
        CariIslemTipi.Duzeltme => "Düzeltme",
        _ => tip.ToString()
    };

    private string DosyaOneki() =>
        _ekstre is null ? "CariEkstre" : "CariEkstre_" + string.Concat(_ekstre.BayiUnvan.Where(char.IsLetterOrDigit).Take(30));

    private async Task TahsilatAsync()
    {
        int? bayiId = SeciliBayiId;
        using var form = new TahsilatForm(bayiId);
        if (form.ShowDialog(FindForm()) == DialogResult.OK) await BayileriYukleAsync(bayiId);
    }

    private async Task IadeAsync()
    {
        if (_gvBayi.GetFocusedRow() is not BayiBakiyeSatiri bayi) { Hata("Önce listeden bir bayi seçin."); return; }
        using var form = new IadeForm(bayi.Id, bayi.Unvan);
        if (form.ShowDialog(FindForm()) == DialogResult.OK) await BayileriYukleAsync(bayi.Id);
    }

    // Ekstreyi PDF'e aktarır. Sayfanın üstünde bayi, dönem ve devir / son bakiye yazar.
    private void PdfAktar()
    {
        if (_ekstre is null) { Hata("Önce listeden bir bayi seçin."); return; }

        using var kaydet = new SaveFileDialog
        {
            Filter = "PDF dosyası (*.pdf)|*.pdf",
            FileName = $"{DosyaOneki()}_{DateTime.Now:yyyyMMdd}.pdf"
        };
        if (kaydet.ShowDialog(FindForm()) != DialogResult.OK) return;

        try
        {
            EkstrePdfYaz(_ekstre, kaydet.FileName);
            Bilgi("Ekstre PDF'e aktarıldı:\n" + kaydet.FileName);
        }
        catch (Exception ex)
        {
            Hata("PDF dosyası yazılamadı (dosya açık olabilir):\n" + ex.GetBaseException().Message);
        }
    }

    // Ekstre tablosunu, üstünde bayi ve dönem özetiyle PDF dosyasına yazar.
    private void EkstrePdfYaz(CariEkstre ekstre, string dosyaYolu)
    {
        using var sistem = new PrintingSystem();
        using var link = new PrintableComponentLink(sistem) { Component = _gridEkstre, Landscape = true };
        link.CreateReportHeaderArea += (_, e) =>
        {
            float genislik = e.Graph.ClientPageSize.Width;
            float y = 0;
            e.Graph.StringFormat = new BrickStringFormat(DevExpress.Drawing.DXStringAlignment.Near, DevExpress.Drawing.DXStringAlignment.Near);

            // Satırı yazar ve altına geçer. Yükseklik sabit değil, yazıdan ölçülür:
            // Sabit yükseklikte yazı, ekran ölçeği %100'den büyük bilgisayarlarda yarım çıkıyordu.
            void Satir(string metin, Font font, Color renk)
            {
                e.Graph.Font = font;
                float yukseklik = (float)Math.Ceiling(e.Graph.MeasureString(metin, (int)genislik).Height * 1.15F);
                e.Graph.DrawString(metin, renk, new RectangleF(0, y, genislik, yukseklik), BorderSide.None);
                y += yukseklik;
            }

            Satir($"Cari Hesap Ekstresi: {ekstre.BayiUnvan}", Yazi(14F, FontStyle.Bold), Color.Black);
            Satir($"Dönem: {ekstre.Baslangic:dd.MM.yyyy} - {ekstre.Bitis:dd.MM.yyyy}     " +
                  $"Devir: {ekstre.Devir:N2} TL     Borç: {ekstre.ToplamBorc:N2} TL     " +
                  $"Alacak: {ekstre.ToplamAlacak:N2} TL     Son bakiye: {ekstre.SonBakiye:N2} TL", Yazi(10F), Color.Black);
            Satir($"Düzenlenme: {DateTime.Now:dd.MM.yyyy HH:mm}", Yazi(10F), Color.DimGray);
        };
        link.CreateDocument();
        link.ExportToPdf(dosyaYolu);
    }

    // Sol listedeki bir bayi.
    public sealed record BayiBakiyeSatiri(int Id, string Kod, string Unvan, decimal Bakiye);

    // Ekstre tablosundaki bir satır (işlem tipi Türkçe adıyla).
    public sealed record EkstreSatiri(DateTime Tarih, string Islem, string? Aciklama, decimal Borc, decimal Alacak, decimal Bakiye);
}
