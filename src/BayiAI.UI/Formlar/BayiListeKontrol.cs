using BayiAI.Business.Servisler;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.UI.Altyapi;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid.Views.Grid;

namespace BayiAI.UI.Formlar;

// Bayi listesi ekranı: Arama, bölge filtresi, yeni/düzenle/sil ve Excel'e aktarma.
// Arama için DevExpress tablosunun kendi "Bul" kutusunu kullanıyoruz (yazdıkça anında süzer).
public partial class BayiListeKontrol : TemelKontrol
{
    // Bölgeler bir kez okunur; hem filtrede hem düzenleme penceresinde kullanılır.
    private List<Bolge> _bolgeler = new();

    // Ekran hazırlanırken bölge filtresinin "değişti" olayı listeyi gereksiz yere yüklemesin diye.
    private bool _hazirlaniyor = true;

    // Cari (bakiye) görme yetkisi: Yoksa bakiye ve risk kolonları hiç gösterilmez.
    private bool _cariGorebilir;

    // Tasarım dosyasında olmayan, kodla eklenen butonlar.
    private readonly SimpleButton _btnOzelFiyat = new() { Text = "Özel Fiyatlar", Size = new Size(110, 34) };
    private readonly SimpleButton _btnExcelYukle = new() { Text = "Excel'den Yükle", Size = new Size(120, 34) };

    public BayiListeKontrol()
    {
        InitializeComponent();
    }

    private async void BayiListeKontrol_Load(object sender, EventArgs e)
    {
        if (DesignMode) return;   // Visual Studio tasarım ekranında veritabanına bağlanma.

        _cariGorebilir = Oturum.YetkiVarMi(Yetki.CariGoruntule);
        KolonlariOlustur();

        ButonlariHazirla();

        await BolgeleriYukleAsync();
        _hazirlaniyor = false;
        await ListeyiYukleAsync();
    }

    // Bayi düzenleme yetkisi olmayan (Muhasebe) bayileri görebilir ama değiştiremez: Butonları hiç göstermiyoruz.
    // Özel fiyatları herkes görebilir (değiştirmek yine yetki ister). Butonlar boşluk kalmadan soldan dizilir.
    private void ButonlariHazirla()
    {
        bool duzenleyebilir = Oturum.YetkiVarMi(Yetki.BayiDuzenle);
        btnYeni.Visible = btnDuzenle.Visible = btnSil.Visible = _btnExcelYukle.Visible = duzenleyebilir;

        _btnOzelFiyat.Click += (_, _) => OzelFiyatlariAc();
        _btnExcelYukle.Click += async (_, _) => await ExceldenYukleAsync();
        // Üst çubuk: Sığmayan düğme alt satıra geçer (yüksek ekran ölçeğinde sağdan taşmasın). Gizli düğmeler yer kaplamaz.
        Gorunum.AracCubugu(pnlUst, lblBaslik, lblBolge, lkpBolge, btnYeni, btnDuzenle, btnSil, _btnOzelFiyat, _btnExcelYukle, btnYenile, btnExcel, lblSayi);
        lblBaslik.Appearance.ForeColor = Tema.SayfaBasligiYazi;
        lblBaslik.Appearance.Options.UseForeColor = true;
        lblBaslik.Padding = new Padding(0, 6, 16, 0);
    }

    // Tablonun kolonları. AddVisible(alan adı, başlık): BayiSatiri sınıfındaki özelliğe bağlanır.
    private void KolonlariOlustur()
    {
        gvBayiler.Columns.Clear();
        Kolon(nameof(BayiSatiri.BayiKodu), "Kod", 90);
        Kolon(nameof(BayiSatiri.Unvan), "Unvan", 250);
        Kolon(nameof(BayiSatiri.BolgeAdi), "Bölge", 110);
        Kolon(nameof(BayiSatiri.VergiNo), "Vergi / T.C. No", 110);
        Kolon(nameof(BayiSatiri.YetkiliAdSoyad), "Yetkili", 150);
        Kolon(nameof(BayiSatiri.Telefon), "Telefon", 110);
        Kolon(nameof(BayiSatiri.Eposta), "E-posta", 170);
        Kolon(nameof(BayiSatiri.IskontoOrani), "İskonto %", 80, "N2");
        Kolon(nameof(BayiSatiri.RiskLimiti), "Risk Limiti (TL)", 120, "N2");
        if (_cariGorebilir)
        {
            Kolon(nameof(BayiSatiri.AcikBakiye), "Açık Bakiye (TL)", 120, "N2");
            Kolon(nameof(BayiSatiri.RiskDoluluk), "Risk Doluluğu %", 100, "N0");
        }
        Kolon(nameof(BayiSatiri.Durum), "Durum", 70);
    }

    private void Kolon(string alan, string baslik, int genislik, string? sayiBicimi = null)
    {
        var kolon = gvBayiler.Columns.AddVisible(alan, baslik);
        kolon.Width = genislik;
        if (sayiBicimi is not null)
        {
            kolon.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            kolon.DisplayFormat.FormatString = sayiBicimi;   // N2: 12.500,00
        }
    }

    private async Task BolgeleriYukleAsync()
    {
        try
        {
            var sonuc = await Servis<TanimServisi>().BolgeListeleAsync();
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            _bolgeler = sonuc.Veri!.OrderBy(b => b.Ad).ToList();

            // Filtre listesinin başına "Tüm bölgeler" seçeneği (Id = 0) ekleniyor.
            var secenekler = new List<BolgeSecenek> { new(0, "Tüm bölgeler") };
            secenekler.AddRange(_bolgeler.Select(b => new BolgeSecenek(b.Id, b.Ad)));

            lkpBolge.Properties.DataSource = secenekler;
            lkpBolge.Properties.DisplayMember = nameof(BolgeSecenek.Ad);
            lkpBolge.Properties.ValueMember = nameof(BolgeSecenek.Id);
            lkpBolge.Properties.Columns.Clear();
            lkpBolge.Properties.Columns.Add(new LookUpColumnInfo(nameof(BolgeSecenek.Ad), "Bölge"));
            lkpBolge.EditValue = 0;
        }
        catch (Exception ex)
        {
            Hata("Bölgeler yüklenemedi:\n" + ex.GetBaseException().Message);
        }
    }

    // Listeyi veritabanından yeniden okur. odakId verilirse o bayinin satırı seçili gelir.
    private async Task ListeyiYukleAsync(int? odakId = null)
    {
        odakId ??= SeciliSatir()?.Id;
        try
        {
            KapsamiYenile();   // Taze bağlantı: Düzenleme penceresinde yapılan değişiklikler de görünür.
            int? bolgeId = lkpBolge.EditValue is int id && id > 0 ? id : null;

            var sonuc = await Servis<BayiServisi>().ListeleAsync(bolgeId: bolgeId);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }

            // Bakiyeler tek sorguda gelir (her bayi için ayrı sorgu atmamak için): BayiId → bakiye.
            Dictionary<int, decimal>? bakiyeler = null;
            if (_cariGorebilir)
            {
                var bakiyeSonuc = await Servis<CariServisi>().TumBakiyelerAsync();
                if (bakiyeSonuc.Basarili) bakiyeler = bakiyeSonuc.Veri;
            }

            // Bölge adını Id'den bulmak için sözlük (Dictionary): Id → Ad.
            var bolgeAdlari = _bolgeler.ToDictionary(b => b.Id, b => b.Ad);
            var satirlar = sonuc.Veri!
                .Select(b => new BayiSatiri(b, bolgeAdlari.GetValueOrDefault(b.BolgeId, ""),
                                            bakiyeler is null ? null : bakiyeler.GetValueOrDefault(b.Id)))
                .ToList();

            gridBayiler.DataSource = satirlar;
            int asan = satirlar.Count(s => s.LimitAsildi);
            lblSayi.Text = asan > 0 ? $"{satirlar.Count} bayi • {asan} limit aşımı" : $"{satirlar.Count} bayi";
            SatiraOdaklan(odakId);
        }
        catch (Exception ex)
        {
            Hata("Bayi listesi yüklenemedi:\n" + ex.GetBaseException().Message);
        }
    }

    private void SatiraOdaklan(int? id)
    {
        if (id is null) return;
        for (int i = 0; i < gvBayiler.DataRowCount; i++)
        {
            if (gvBayiler.GetRow(i) is BayiSatiri s && s.Id == id)
            {
                gvBayiler.FocusedRowHandle = i;
                return;
            }
        }
    }

    private BayiSatiri? SeciliSatir() => gvBayiler.GetFocusedRow() as BayiSatiri;

    // Yeni veya mevcut bayiyi düzenleme penceresinde açar. Pencere kapanınca liste yenilenir.
    private async Task DuzenleAsync(Bayi bayi)
    {
        if (_bolgeler.Count == 0)
        {
            Hata("Önce en az bir bölge tanımlanmalı (Yönetim → Tanımlar).");
            return;
        }

        using (var form = new BayiDuzenleForm(bayi, _bolgeler))
            form.ShowDialog(FindForm());

        // Vazgeçilse bile yeniden okuyoruz: Pencerede değiştirilip kaydedilmeyen alanlar listede kalmasın.
        await ListeyiYukleAsync(bayi.Id > 0 ? bayi.Id : null);
    }

    // Seçili bayinin özel fiyat listesi.
    private void OzelFiyatlariAc()
    {
        if (SeciliSatir() is not BayiSatiri satir) { Bilgi("Önce listeden bir bayi seçin."); return; }
        using var form = new OzelFiyatForm(satir.Id, satir.Unvan, Oturum.YetkiVarMi(Yetki.BayiDuzenle));
        form.ShowDialog(FindForm());
    }

    // Excel'den toplu bayi yükleme. En az bir bayi eklendiyse liste yenilenir.
    private async Task ExceldenYukleAsync()
    {
        if (_bolgeler.Count == 0)
        {
            Hata("Önce en az bir bölge tanımlanmalı (Yönetim → Tanımlar).");
            return;
        }

        bool eklendi;
        using (var form = new TopluYuklemeForm(bayiMi: true))
        {
            form.ShowDialog(FindForm());
            eklendi = form.KayitEklendi;
        }
        if (eklendi) await ListeyiYukleAsync();
    }

    private async void btnYeni_Click(object sender, EventArgs e) => await DuzenleAsync(new Bayi());

    private async void btnDuzenle_Click(object sender, EventArgs e)
    {
        if (SeciliSatir() is not BayiSatiri satir) { Bilgi("Önce listeden bir bayi seçin."); return; }
        await DuzenleAsync(satir.Bayi);
    }

    // Satıra çift tıklanınca düzenleme açılır (yetkisi olanlar için).
    private async void gvBayiler_DoubleClick(object sender, EventArgs e)
    {
        var tiklanan = gvBayiler.CalcHitInfo(gridBayiler.PointToClient(MousePosition));
        if (!tiklanan.InRow || !btnDuzenle.Visible) return;
        if (SeciliSatir() is BayiSatiri satir) await DuzenleAsync(satir.Bayi);
    }

    private async void btnSil_Click(object sender, EventArgs e)
    {
        if (SeciliSatir() is not BayiSatiri satir) { Bilgi("Önce listeden bir bayi seçin."); return; }
        if (!Onayla($"\"{satir.Unvan}\" silinsin mi?")) return;

        try
        {
            var sonuc = await Servis<BayiServisi>().SilAsync(satir.Id);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            Bilgi(sonuc.Mesaj);
            await ListeyiYukleAsync();
        }
        catch (Exception ex)
        {
            Hata("Bayi silinemedi:\n" + ex.GetBaseException().Message);
        }
    }

    private async void btnYenile_Click(object sender, EventArgs e) => await ListeyiYukleAsync();

    private async void lkpBolge_EditValueChanged(object sender, EventArgs e)
    {
        if (!_hazirlaniyor) await ListeyiYukleAsync();
    }

    // Tabloda görünen satırları (filtre ve arama uygulanmış haliyle) Excel dosyasına yazar.
    private void btnExcel_Click(object sender, EventArgs e)
    {
        using var kaydet = new SaveFileDialog
        {
            Filter = "Excel dosyası (*.xlsx)|*.xlsx",
            FileName = $"Bayiler_{DateTime.Now:yyyyMMdd}.xlsx"
        };
        if (kaydet.ShowDialog(FindForm()) != DialogResult.OK) return;

        try
        {
            Gorunum.ExceleYaz(gridBayiler, kaydet.FileName, "Bayiler");
            Bilgi("Liste Excel'e aktarıldı:\n" + kaydet.FileName);
        }
        catch (Exception ex)
        {
            Hata("Excel dosyası yazılamadı (dosya açık olabilir):\n" + ex.GetBaseException().Message);
        }
    }

    // Risk limitini aşan bayi kırmızı, pasif bayi gri görünür. (Kırmızı öncelikli: pasif olsa da borcu takip edilmeli.)
    private void gvBayiler_RowStyle(object sender, RowStyleEventArgs e)
    {
        if (gvBayiler.GetRow(e.RowHandle) is not BayiSatiri satir) return;

        if (satir.LimitAsildi)
        {
            e.Appearance.ForeColor = Tema.Kirmizi;
            e.Appearance.Options.UseForeColor = true;
        }
        else if (!satir.AktifMi)
        {
            e.Appearance.ForeColor = Tema.YardimciYazi;
            e.Appearance.Options.UseForeColor = true;
        }
    }
}

// Tablodaki bir satır. Bayi'yi doğrudan vermek yerine ekrana uygun bir sınıf veriyoruz (bölge adı, "Aktif/Pasif" yazısı).
// public: DevExpress tablosu özellikleri okuyabilsin diye.
public sealed class BayiSatiri
{
    // acikBakiye: null ise kullanıcının cari görme yetkisi yok demektir.
    public BayiSatiri(Bayi bayi, string bolgeAdi, decimal? acikBakiye = null)
    {
        Bayi = bayi;
        BolgeAdi = bolgeAdi;
        AcikBakiye = acikBakiye;
    }

    public Bayi Bayi { get; }
    public int Id => Bayi.Id;
    public string BayiKodu => Bayi.BayiKodu;
    public string Unvan => Bayi.Unvan;
    public string BolgeAdi { get; }
    public string VergiNo => Bayi.VergiNo;
    public string? YetkiliAdSoyad => Bayi.YetkiliAdSoyad;
    public string? Telefon => Bayi.Telefon;
    public string? Eposta => Bayi.Eposta;
    public decimal IskontoOrani => Bayi.IskontoOrani;
    public decimal RiskLimiti => Bayi.RiskLimiti;
    public bool AktifMi => Bayi.AktifMi;
    public string Durum => Bayi.AktifMi ? "Aktif" : "Pasif";

    // Artı: bayi bize borçlu. Eksi: bayi fazla ödemiş (avans).
    public decimal? AcikBakiye { get; }

    // Risk limitinin yüzde kaçı dolu. Limit 0 ise (limitsiz) hesaplanmaz.
    public decimal? RiskDoluluk =>
        AcikBakiye is decimal b && RiskLimiti > 0 ? Math.Round(b / RiskLimiti * 100, 0) : null;

    public bool LimitAsildi => AcikBakiye is decimal b && RiskLimiti > 0 && b > RiskLimiti;
}

// Bölge filtresindeki bir seçenek. Id = 0: "Tüm bölgeler".
public sealed record BolgeSecenek(int Id, string Ad);
