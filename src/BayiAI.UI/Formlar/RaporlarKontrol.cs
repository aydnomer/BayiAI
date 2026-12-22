using System.Globalization;
using BayiAI.Business.Servisler;
using BayiAI.Core.Enums;
using BayiAI.UI.Altyapi;
using DevExpress.Data;
using DevExpress.XtraCharts;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace BayiAI.UI.Formlar;

// Raporlar ekranı. İki görünümü var:
//  1) Kutucuklar: Her rapor bir kutu. Tıklanınca o rapor açılır.
//  2) Rapor: Üstte filtre (tarih aralığı veya yıl), ortada tablo (aylık satışta grafik de), Excel ve PDF çıktısı.
// Ekran kodla oluşturuluyor (tasarım dosyası yok), yerleşim pencere boyutuna göre büyür.
public class RaporlarKontrol : TemelKontrol
{
    private static readonly Color SonukYazi = Color.FromArgb(110, 110, 110);
    private static readonly Color Vurgu = Color.FromArgb(45, 95, 160);

    // Raporun filtre türü: Hiç yok, tarih aralığı veya yıl.
    private enum Filtre { Yok, TarihAraligi, Yil }

    // Bir raporun tanımı: Anahtar, başlık, açıklama, filtre türü ve görmek için gereken yetki.
    private sealed record RaporTanimi(string Anahtar, string Baslik, string Aciklama, Filtre Filtre, Yetki Yetki);

    private static readonly RaporTanimi[] Raporlar =
    {
        new("EnCokSatan", "En çok satan ürünler", "Seçilen tarihlerde en çok satılan 20 ürün, miktar ve tutarıyla.", Filtre.TarihAraligi, Yetki.Raporlar),
        new("AylikSatis", "Aylık satış", "Seçilen yılın 12 ayının sipariş toplamları, grafikle.", Filtre.Yil, Yetki.Raporlar),
        new("BayiRisk", "Bayi risk raporu", "Her bayinin bakiyesi, risk limiti ve doluluk oranı.", Filtre.Yok, Yetki.Raporlar),
        new("VadesiGecen", "Vadesi geçen alacaklar", "Ödeme vadesi geçmiş borcu olan bayiler.", Filtre.Yok, Yetki.Raporlar),
        new("KritikStok", "Kritik stok", "Stoğu kritik seviyede veya altında olan ürünler.", Filtre.Yok, Yetki.UrunGoruntule),
        new("StokDeger", "Stok değer raporu", "Aktif ürünlerin stok miktarı ve liste fiyatıyla değeri.", Filtre.Yok, Yetki.UrunGoruntule),
        new("KasaBanka", "Kasa ve banka bakiyeleri", "Her kasa ve banka hesabının giriş, çıkış ve bakiyesi.", Filtre.Yok, Yetki.Tahsilat),
        new("GelirGider", "Gelir-gider raporu", "Seçilen tarihlerde tahsilatlar (gelir), masraflar (gider) ve net sonuç.", Filtre.TarihAraligi, Yetki.Tahsilat),
        new("KarUrun", "Kâr raporu", "Ürün bazında satış, maliyet ve kâr; masraflar düşülünce net kâr.", Filtre.TarihAraligi, Yetki.KarGoruntule),
        new("KarBayi", "Bayi kârlılığı", "Hangi bayi ne kadar kazandırdı?", Filtre.TarihAraligi, Yetki.KarGoruntule),
        new("KarAy", "Aylık kâr", "Seçilen yılın aylarına göre satış, maliyet ve brüt kâr, grafikle.", Filtre.Yil, Yetki.KarGoruntule),
    };

    private readonly Panel _pnlKutular = new() { Dock = DockStyle.Fill };
    private readonly Panel _pnlRapor = new() { Dock = DockStyle.Fill, Visible = false };

    // Rapor görünümünün parçaları.
    private readonly LabelControl _lblRaporBaslik;
    private readonly FlowLayoutPanel _filtreCubugu;
    private readonly DateEdit _dtBaslangic = new() { Width = 130 };
    private readonly DateEdit _dtBitis = new() { Width = 130 };
    private readonly SpinEdit _spnYil = new() { Width = 90 };
    private readonly Panel _pnlIcerik = new() { Dock = DockStyle.Fill };

    private RaporTanimi? _acikRapor;
    private GridControl? _grid;   // Açık raporun tablosu (Excel / PDF çıktısı bundan alınır)

    public RaporlarKontrol()
    {
        // ---------- Rapor görünümü ----------
        var ust = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        _lblRaporBaslik = Etiket("", 18F, FontStyle.Bold);
        _lblRaporBaslik.AutoSizeMode = LabelAutoSizeMode.Horizontal;
        _lblRaporBaslik.Dock = DockStyle.None;
        _lblRaporBaslik.Margin = new Padding(12, 10, 24, 0);
        ust.Controls.Add(Buton("← Raporlar", (_, _) => KutulariGoster(), 120));
        ust.Controls.Add(_lblRaporBaslik);

        _filtreCubugu = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
        _dtBaslangic.EditValue = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);   // Ayın ilk günü
        _dtBitis.EditValue = DateTime.Today;
        _spnYil.Properties.IsFloatValue = false;
        _spnYil.Properties.MinValue = 2000;
        _spnYil.Properties.MaxValue = 2100;
        _spnYil.Value = DateTime.Today.Year;
        foreach (var e in new BaseEdit[] { _dtBaslangic, _dtBitis, _spnYil })
        {
            e.Margin = new Padding(0, 10, 12, 0);
            e.Properties.Appearance.Font = new Font("Segoe UI", 10F);
            e.Properties.Appearance.Options.UseFont = true;
        }

        var rapor = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(18, 10, 18, 12) };
        rapor.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        rapor.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        rapor.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        rapor.Controls.Add(ust, 0, 0);
        rapor.Controls.Add(_filtreCubugu, 0, 1);
        rapor.Controls.Add(_pnlIcerik, 0, 2);
        _pnlRapor.Controls.Add(rapor);

        Controls.Add(_pnlRapor);
        Controls.Add(_pnlKutular);

        Load += (_, _) => { if (!DesignMode) KutulariOlustur(); };
    }

    // ---------- Kutucuklar ----------

    // Kullanıcının yetkisi olan raporlar için kutular (4 sütun, pencereyle büyür).
    private void KutulariOlustur()
    {
        var gorunenler = Raporlar.Where(r => Oturum.YetkiVarMi(r.Yetki)).ToList();
        const int sutun = 4;
        int satir = (gorunenler.Count + sutun - 1) / sutun;

        var tablo = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = sutun, RowCount = satir, Height = satir * 150 };
        for (int i = 0; i < sutun; i++) tablo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / sutun));
        for (int i = 0; i < satir; i++) tablo.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));
        foreach (var r in gorunenler) tablo.Controls.Add(RaporKutusu(r));

        var baslik = Etiket("Raporlar", 20F, FontStyle.Bold);
        baslik.Dock = DockStyle.Top;
        baslik.Height = 56;

        var dis = new Panel { Dock = DockStyle.Fill, Padding = new Padding(18, 12, 18, 12), AutoScroll = true };
        dis.Controls.Add(tablo);    // Sıra: Önce alttaki, sonra üstteki (Dock = Top yığılır).
        dis.Controls.Add(baslik);
        // Kutular ekran yüklendikten sonra kuruluyor: Ekran ölçeğine (%125, %150...) göre ayrıca büyütülmeli.
        Olcekleme.SonradanEklenene(this, dis);
        _pnlKutular.Controls.Add(dis);
    }

    private Control RaporKutusu(RaporTanimi r)
    {
        // Beyaz, ince çerçeveli kart (ortak tasarım).
        var panel = Gorunum.KartPaneli();
        panel.Margin = new Padding(6);
        var ic = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, Padding = new Padding(14, 10, 14, 10), BackColor = Tema.Kart };
        ic.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        ic.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        var lblBaslik = Etiket(r.Baslik, 14F, FontStyle.Bold, Vurgu);
        var lblAciklama = Etiket(r.Aciklama, 10F, FontStyle.Regular, SonukYazi);
        lblAciklama.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Top;
        lblAciklama.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;   // Uzun açıklama alt satıra geçsin
        ic.Controls.Add(lblBaslik, 0, 0);
        ic.Controls.Add(lblAciklama, 0, 1);
        panel.Controls.Add(ic);

        // Kutunun her yerine tıklanabilsin.
        async void Tikla(object? s, EventArgs e) => await RaporAcAsync(r);
        foreach (Control c in new Control[] { panel, ic, lblBaslik, lblAciklama })
        {
            c.Cursor = Cursors.Hand;
            c.Click += Tikla;
        }
        return panel;
    }

    private void KutulariGoster()
    {
        _pnlRapor.Visible = false;
        _pnlKutular.Visible = true;
    }

    // ---------- Rapor görünümü ----------

    private async Task RaporAcAsync(RaporTanimi r)
    {
        _acikRapor = r;
        _lblRaporBaslik.Text = r.Baslik;

        // Filtre çubuğunu raporun türüne göre kur.
        _filtreCubugu.Controls.Clear();
        if (r.Filtre == Filtre.TarihAraligi)
            _filtreCubugu.Controls.AddRange(new Control[] { FiltreEtiketi("Başlangıç"), _dtBaslangic, FiltreEtiketi("Bitiş"), _dtBitis });
        else if (r.Filtre == Filtre.Yil)
            _filtreCubugu.Controls.AddRange(new Control[] { FiltreEtiketi("Yıl"), _spnYil });
        if (r.Filtre != Filtre.Yok)
            _filtreCubugu.Controls.Add(Buton("Getir", async (_, _) => await RaporuYukleAsync(), 90));
        _filtreCubugu.Controls.Add(Buton("Excel'e aktar", (_, _) => Disari("xlsx"), 120));
        _filtreCubugu.Controls.Add(Buton("PDF'e aktar", (_, _) => Disari("pdf"), 120));

        _pnlKutular.Visible = false;
        _pnlRapor.Visible = true;
        await RaporuYukleAsync();
    }

    // Açık raporun verisini okur ve tabloyu (gerekirse grafiği) yeniden çizer.
    private async Task RaporuYukleAsync()
    {
        if (_acikRapor is null) return;
        try
        {
            KapsamiYenile();   // Taze veri
            switch (_acikRapor.Anahtar)
            {
                case "EnCokSatan": await EnCokSatanAsync(); break;
                case "AylikSatis": await AylikSatisAsync(); break;
                case "BayiRisk": await BayiRiskAsync(sadeceVadesiGecen: false); break;
                case "VadesiGecen": await BayiRiskAsync(sadeceVadesiGecen: true); break;
                case "KritikStok": await StokAsync(sadeceKritik: true); break;
                case "StokDeger": await StokAsync(sadeceKritik: false); break;
                case "KasaBanka": await KasaBankaAsync(); break;
                case "GelirGider": await GelirGiderAsync(); break;
                case "KarUrun": case "KarBayi": case "KarAy": await KarAsync(_acikRapor.Anahtar); break;
            }
        }
        catch (Exception ex)
        {
            Hata("Rapor hazırlanamadı:\n" + ex.GetBaseException().Message);
        }
    }

    private async Task EnCokSatanAsync()
    {
        DateTime bas = _dtBaslangic.DateTime.Date, bit = _dtBitis.DateTime.Date;
        if (bit < bas) { Hata("Bitiş tarihi başlangıçtan önce olamaz."); return; }

        var sonuc = await Servis<RaporServisi>().EnCokSatanUrunlerAsync(bas, bit, adet: 20);
        if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }

        var gv = TabloGoster(sonuc.Veri!);
        Sutun(gv, nameof(UrunSatisOzeti.UrunKodu), "Kod");
        Sutun(gv, nameof(UrunSatisOzeti.UrunAd), "Ürün");
        Sutun(gv, nameof(UrunSatisOzeti.Miktar), "Miktar", "N0", toplam: true);
        Sutun(gv, nameof(UrunSatisOzeti.Tutar), "Tutar (TL, KDV hariç)", "N2", toplam: true);
    }

    private async Task AylikSatisAsync()
    {
        int yil = (int)_spnYil.Value;
        var sonuc = await Servis<RaporServisi>().AylikSatisAsync(yil);
        if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }

        var tr = new CultureInfo("tr-TR");
        var liste = sonuc.Veri!.Select(a => new AySatiri(tr.DateTimeFormat.GetMonthName(a.Ay), a.Tutar)).ToList();

        // Üstte grafik, altta tablo.
        var chart = new ChartControl { Dock = DockStyle.Fill };
        var seri = new Series($"{yil} satış", ViewType.Bar)
        {
            ArgumentDataMember = nameof(AySatiri.Ay),
            ArgumentScaleType = ScaleType.Qualitative   // Ay adları sırasıyla, metin olarak
        };
        seri.ValueDataMembers.AddRange(nameof(AySatiri.Tutar));
        chart.Series.Add(seri);
        chart.DataSource = liste;
        chart.Legend.Visibility = DevExpress.Utils.DefaultBoolean.False;

        var gv = TabloGoster(liste, ustKontrol: chart);
        Sutun(gv, nameof(AySatiri.Ay), "Ay");
        Sutun(gv, nameof(AySatiri.Tutar), "Satış (TL, KDV dahil)", "N2", toplam: true);
    }

    private async Task BayiRiskAsync(bool sadeceVadesiGecen)
    {
        var sonuc = await Servis<RaporServisi>().BayiRiskListesiAsync();
        if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }

        var liste = sadeceVadesiGecen
            ? sonuc.Veri!.Where(x => x.VadesiGecen > 0).OrderByDescending(x => x.VadesiGecen).ToList()
            : sonuc.Veri!;

        var gv = TabloGoster(liste);
        Sutun(gv, nameof(BayiRiskSatiri.Unvan), "Bayi");
        Sutun(gv, nameof(BayiRiskSatiri.Bakiye), "Bakiye (TL)", "N2", toplam: true);
        Sutun(gv, nameof(BayiRiskSatiri.VadesiGecen), "Vadesi geçen (TL)", "N2", toplam: true);
        Sutun(gv, nameof(BayiRiskSatiri.RiskLimiti), "Risk limiti (TL)", "N2");
        Sutun(gv, nameof(BayiRiskSatiri.DolulukYuzde), "Doluluk %", "N1");

        // Limiti aşan bayi kırmızı.
        gv.RowStyle += (_, e) =>
        {
            if (gv.GetRow(e.RowHandle) is BayiRiskSatiri { DolulukYuzde: > 100m })
            {
                e.Appearance.ForeColor = Tema.Kirmizi;
                e.Appearance.Options.UseForeColor = true;
            }
        };
    }

    private async Task StokAsync(bool sadeceKritik)
    {
        var sonuc = await Servis<UrunServisi>().ListeleAsync();
        if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }

        var liste = sonuc.Veri!
            .Where(u => u.AktifMi && (!sadeceKritik || u.KritikSeviyedeMi))
            .OrderBy(u => u.UrunKodu)
            .Select(u => new StokRaporSatiri(u.UrunKodu, u.Ad, u.Birim, u.StokMiktari, u.KritikStok,
                                             u.ListeFiyati, u.StokMiktari * u.ListeFiyati,
                                             u.StokMiktari <= 0 ? "Tükendi" : u.KritikSeviyedeMi ? "Kritik" : "Yeterli"))
            .ToList();

        var gv = TabloGoster(liste);
        Sutun(gv, nameof(StokRaporSatiri.UrunKodu), "Kod");
        Sutun(gv, nameof(StokRaporSatiri.Ad), "Ürün");
        Sutun(gv, nameof(StokRaporSatiri.Birim), "Birim");
        Sutun(gv, nameof(StokRaporSatiri.Stok), "Stok", "N0", toplam: !sadeceKritik);
        Sutun(gv, nameof(StokRaporSatiri.KritikStok), "Kritik seviye", "N0");
        Sutun(gv, nameof(StokRaporSatiri.ListeFiyati), "Liste fiyatı (TL)", "N2");
        Sutun(gv, nameof(StokRaporSatiri.StokDegeri), "Stok değeri (TL)", "N2", toplam: true);
        Sutun(gv, nameof(StokRaporSatiri.Durum), "Durum");
    }

    private async Task KasaBankaAsync()
    {
        var sonuc = await Servis<TahsilatServisi>().KasaBakiyeleriAsync();
        if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }

        var gv = TabloGoster(sonuc.Veri!);
        Sutun(gv, nameof(KasaBakiyeSatiri.Ad), "Hesap");
        Sutun(gv, nameof(KasaBakiyeSatiri.TipAdi), "Tür");
        Sutun(gv, nameof(KasaBakiyeSatiri.Iban), "IBAN");
        Sutun(gv, nameof(KasaBakiyeSatiri.Giris), "Giriş (TL)", "N2", toplam: true);
        Sutun(gv, nameof(KasaBakiyeSatiri.Cikis), "Çıkış (TL)", "N2", toplam: true);
        Sutun(gv, nameof(KasaBakiyeSatiri.Bakiye), "Bakiye (TL)", "N2", toplam: true);
    }

    // Gelir (tahsilat) ve gider (masraf) kalemleri. Alt satırdaki toplam = net sonuç.
    private async Task GelirGiderAsync()
    {
        DateTime bas = _dtBaslangic.DateTime.Date, bit = _dtBitis.DateTime.Date;
        if (bit < bas) { Hata("Bitiş tarihi başlangıçtan önce olamaz."); return; }

        var sonuc = await Servis<MasrafServisi>().GelirGiderAsync(bas, bit);
        if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
        var r = sonuc.Veri!;
        _lblRaporBaslik.Text = $"Gelir-gider raporu   •   Gelir {r.Gelir:N2}  −  Gider {r.Gider:N2}  =  Net {r.Net:N2} TL";

        var gv = TabloGoster(r.Satirlar);
        Sutun(gv, nameof(GelirGiderSatiri.Grup), "Grup");
        Sutun(gv, nameof(GelirGiderSatiri.Kalem), "Kalem");
        Sutun(gv, nameof(GelirGiderSatiri.Tutar), "Tutar (TL)", "N2", toplam: true);

        // Gider satırları kırmızı.
        gv.RowStyle += (_, e) =>
        {
            if (gv.GetRow(e.RowHandle) is GelirGiderSatiri { Tutar: < 0 })
            {
                e.Appearance.ForeColor = Tema.Kirmizi;
                e.Appearance.Options.UseForeColor = true;
            }
        };
    }

    // Kâr raporları: ürün, bayi veya ay bazında. Üst satırda brüt kâr, masraf ve net kâr; alış fiyatı eksikse uyarı.
    private async Task KarAsync(string tur)
    {
        DateTime bas = _dtBaslangic.DateTime.Date, bit = _dtBitis.DateTime.Date;
        if (tur == "KarAy")
        {
            bas = new DateTime((int)_spnYil.Value, 1, 1);
            bit = bas.AddYears(1).AddDays(-1);
        }
        var sonuc = await Servis<KarServisi>().RaporAsync(bas, bit);
        if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
        var r = sonuc.Veri!;

        var satirlar = tur switch { "KarBayi" => r.Bayiler, "KarAy" => r.Aylar, _ => r.Urunler };
        string ozet = $"Satış {r.Satis:N2}  −  Ürün maliyeti {r.Maliyet:N2}  =  Brüt kâr {r.BrutKar:N2} TL\n" +
                      $"Brüt kâr {r.BrutKar:N2}  −  Masraflar {r.Masraf:N2}  =  Net kâr {r.NetKar:N2} TL\n" +
                      (r.Iade > 0 ? $"KDV hariç, sevk edilen siparişler. {r.Iade:N2} TL iade satıştan düşüldü." : "KDV hariç, sevk edilen siparişler. Bu dönemde iade yok.");
        bool eksik = r.MaliyetsizSatis > 0;
        if (eksik)
            ozet += $"\nDikkat: Alış fiyatı girilmemiş {r.MaliyetsizUrunler.Count} ürünün {r.MaliyetsizSatis:N2} TL satışı hesaba katılmadı. Ürün kartından alış fiyatını girin.";
        var lblOzet = Etiket(ozet, 11F, FontStyle.Regular, eksik ? Tema.Kirmizi : (Color?)null);
        lblOzet.AutoSizeMode = LabelAutoSizeMode.Vertical;
        lblOzet.AutoEllipsis = false;
        lblOzet.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        lblOzet.Padding = new Padding(4, 2, 4, 10);
        lblOzet.Dock = DockStyle.Top;

        ChartControl? chart = null;
        if (tur == "KarAy")
        {
            chart = new ChartControl { Dock = DockStyle.Fill, DataSource = satirlar };
            foreach (var (ad, alan) in new[] { ("Satış", nameof(KarSatiri.Satis)), ("Ürün maliyeti", nameof(KarSatiri.Maliyet)), ("Brüt kâr", nameof(KarSatiri.Kar)) })
            {
                var seri = new Series(ad, ViewType.Bar) { ArgumentDataMember = nameof(KarSatiri.Ad), ArgumentScaleType = ScaleType.Qualitative };
                seri.ValueDataMembers.AddRange(alan);
                seri.View.Color = alan == nameof(KarSatiri.Satis) ? Color.FromArgb(37, 99, 235)
                    : alan == nameof(KarSatiri.Maliyet) ? Color.FromArgb(234, 88, 12) : Color.FromArgb(22, 163, 74);
                chart.Series.Add(seri);
            }
        }

        var gv = TabloGoster(satirlar, chart);
        if (tur != "KarAy") Sutun(gv, nameof(KarSatiri.Kod), "Kod");
        Sutun(gv, nameof(KarSatiri.Ad), tur switch { "KarBayi" => "Bayi", "KarAy" => "Ay", _ => "Ürün" });
        Sutun(gv, nameof(KarSatiri.Miktar), "Miktar", "N0", toplam: true);
        Sutun(gv, nameof(KarSatiri.Satis), "Satış (TL)", "N2", toplam: true);
        Sutun(gv, nameof(KarSatiri.Maliyet), "Maliyet (TL)", "N2", toplam: true);
        Sutun(gv, nameof(KarSatiri.Kar), "Brüt kâr (TL)", "N2", toplam: true);
        Sutun(gv, nameof(KarSatiri.MarjYuzde), "Kâr oranı %", "N1");
        // Zararına satılan satır kırmızı.
        gv.RowStyle += (_, e) =>
        {
            if (gv.GetRow(e.RowHandle) is KarSatiri { Kar: < 0 })
            {
                e.Appearance.ForeColor = Tema.Kirmizi;
                e.Appearance.Options.UseForeColor = true;
            }
        };
        _pnlIcerik.Controls.Add(lblOzet);   // En son eklenen Top paneli, tablonun üstünde yer açar
    }

    // İçerik alanını temizler, yeni bir tablo koyar ve tablonun görünümünü döndürür.
    // ustKontrol verilirse (grafik) üst yarıda o, alt yarıda tablo durur.
    private GridView TabloGoster(object veri, Control? ustKontrol = null)
    {
        foreach (Control eski in _pnlIcerik.Controls.Cast<Control>().ToList()) eski.Dispose();
        _pnlIcerik.Controls.Clear();

        var grid = new GridControl { Dock = DockStyle.Fill };
        var gv = new GridView(grid);
        grid.MainView = gv;
        grid.ViewCollection.Add(gv);
        gv.OptionsBehavior.Editable = false;
        gv.OptionsView.ShowGroupPanel = false;
        gv.OptionsView.ShowIndicator = false;
        gv.OptionsView.ShowFooter = true;           // Alt toplam satırı
        gv.OptionsView.ColumnAutoWidth = true;
        gv.OptionsFind.AlwaysVisible = true;        // Arama kutusu
        // Ortak tablo stili: ferah satırlar, sağa hizalı tutarlar, Durum sütunlarında renkli rozet.
        Gorunum.TabloyuGuzellestir(gv);
        grid.DataSource = veri;
        _grid = grid;

        if (ustKontrol is null)
        {
            _pnlIcerik.Controls.Add(grid);
        }
        else
        {
            var bolme = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2 };
            bolme.RowStyles.Add(new RowStyle(SizeType.Percent, 55F));
            bolme.RowStyles.Add(new RowStyle(SizeType.Percent, 45F));
            ustKontrol.Dock = DockStyle.Fill;
            bolme.Controls.Add(ustKontrol, 0, 0);
            bolme.Controls.Add(grid, 0, 1);
            _pnlIcerik.Controls.Add(bolme);
        }
        return gv;
    }

    // Tablonun görünen halini (arama uygulanmış) Excel veya PDF dosyasına yazar.
    private void Disari(string uzanti)
    {
        if (_grid is null || _acikRapor is null) return;
        using var kaydet = new SaveFileDialog
        {
            Filter = uzanti == "pdf" ? "PDF dosyası (*.pdf)|*.pdf" : "Excel dosyası (*.xlsx)|*.xlsx",
            FileName = $"{_acikRapor.Anahtar}_{DateTime.Now:yyyyMMdd}.{uzanti}"
        };
        if (kaydet.ShowDialog(FindForm()) != DialogResult.OK) return;
        try
        {
            if (uzanti == "pdf") _grid.ExportToPdf(kaydet.FileName);
            else Gorunum.ExceleYaz(_grid, kaydet.FileName, "Rapor");
            Bilgi("Rapor kaydedildi:\n" + kaydet.FileName);
        }
        catch (Exception ex)
        {
            Hata("Dosya yazılamadı (dosya açık olabilir):\n" + ex.GetBaseException().Message);
        }
    }

    // ---------- Görsel yardımcılar ----------

    // toplam: true ise sütunun altına toplamı yazılır.
    private static void Sutun(GridView gv, string alan, string baslik, string? bicim = null, bool toplam = false)
    {
        var s = gv.Columns.AddVisible(alan, baslik);
        if (bicim is null) return;
        s.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
        s.DisplayFormat.FormatString = bicim;
        if (toplam) s.Summary.Add(SummaryItemType.Sum, alan, "{0:" + bicim + "}");
    }

    private static LabelControl FiltreEtiketi(string metin)
    {
        var lbl = Etiket(metin, 10F, FontStyle.Regular, SonukYazi);
        lbl.AutoSizeMode = LabelAutoSizeMode.Horizontal;
        lbl.Dock = DockStyle.None;
        lbl.Margin = new Padding(0, 14, 6, 0);
        return lbl;
    }

    // Ortak düğme (yazıya göre büyür, türüne göre renklenir).
    private static SimpleButton Buton(string metin, EventHandler tikla, int genislik) => Gorunum.Buton(metin, tikla, genislik);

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

// Rapor tablolarının satırları. public: DevExpress tablosu özellikleri okuyabilsin diye.
public sealed record AySatiri(string Ay, decimal Tutar);

public sealed record StokRaporSatiri(string UrunKodu, string Ad, string Birim, int Stok, int KritikStok,
                                     decimal ListeFiyati, decimal StokDegeri, string Durum);
