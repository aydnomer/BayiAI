using System.Globalization;
using BayiAI.Business.Servisler;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace BayiAI.UI.Formlar;

// Ana sayfa (gösterge paneli): Üstte özet kutuları, altta "Vadesi geçen alacaklar" ve "Son işlemler" listeleri.
// Veriyi RaporServisi.AnaEkranOzetiAsync hazırlıyor; bu kontrol sadece gösteriyor.
// Kutular ekranın genişliğine göre büyür (TableLayoutPanel + yüzde genişlik), sabit boyut yok.
// Kutucuklar kodla oluşturuluyor (içerikleri veriye bağlı), o yüzden tasarım dosyası yok.
public class AnaSayfaKontrol : XtraUserControl
{
    // Kutu yüksekliği ve satırdaki kutu sayısı.
    private const int KutuYuksekligi = 140;
    private const int SutunSayisi = 5;

    // Uyarı renkleri: Kırmızı yazı ve açık kırmızı zemin.
    private static readonly Color UyariYazi = Color.Firebrick;
    private static readonly Color UyariZemin = Color.FromArgb(253, 236, 234);
    private static readonly Color SonukYazi = Color.FromArgb(110, 110, 110);

    // Bir kutuya tıklanınca açılacak ekranın anahtarı (AnaForm dinler ve ekranı açar).
    public event Action<string>? EkranIstendi;

    // cariGorebilir: false ise (ör. depo) para ile ilgili kutular ve listeler gösterilmez.
    public AnaSayfaKontrol(AnaEkranOzeti ozet, string adSoyad, bool cariGorebilir)
    {
        // 1. satır: Herkesin gördüğü kutular.
        var kutular = new List<Control>
        {
            Kutu("Bugünkü siparişler", ozet.BugunSiparisSayisi.ToString(), $"{ozet.BugunSiparisTutari:N2} TL"),
            Kutu("Onay bekleyen", ozet.OnayBekleyen.ToString(), "sipariş", uyari: ozet.OnayBekleyen > 0, ekran: "SiparisOnay"),
            Kutu("Sevk bekleyen", ozet.SevkBekleyen.ToString(), "sipariş", uyari: ozet.SevkBekleyen > 0, ekran: "Sevkiyat"),
            Kutu("Kritik stok", ozet.KritikStokSayisi.ToString(), "ürün", uyari: ozet.KritikStokSayisi > 0,
                 kritik: ozet.KritikStokSayisi > 0, ekran: "Urunler"),
            Kutu("Stok değeri", $"{ozet.StokDegeri:N2}", "TL (liste fiyatıyla)", ekran: "Urunler"),
        };

        // 2. satır: Para ile ilgili kutular (cari yetkisi olanlar).
        if (cariGorebilir)
        {
            kutular.Add(Kutu("Bugünkü tahsilat", $"{ozet.BugunTahsilat:N2}", "TL"));
            kutular.Add(Kutu("Toplam alacak", $"{ozet.ToplamAlacak:N2}", "TL", ekran: "Bayiler"));
            kutular.Add(Kutu("Vadesi geçen alacak", $"{ozet.VadesiGecenAlacak:N2}", "TL",
                             uyari: ozet.VadesiGecenAlacak > 0, ekran: "Bayiler"));
            // Risk limitini aşan bayi varsa kutunun tamamı kırmızı olur.
            kutular.Add(Kutu("Limit aşan bayi", ozet.LimitAsanBayiSayisi.ToString(),
                             ozet.LimitAsanBayiSayisi > 0 ? "bayi risk limitini aştı" : "limit aşımı yok",
                             uyari: ozet.LimitAsanBayiSayisi > 0, kritik: ozet.LimitAsanBayiSayisi > 0, ekran: "Bayiler"));
            kutular.Add(Kutu("Aktif bayi", ozet.AktifBayiSayisi.ToString(), "bayi", ekran: "Bayiler"));
        }

        int satirSayisi = (kutular.Count + SutunSayisi - 1) / SutunSayisi;   // Yukarı yuvarlama
        var kutuTablosu = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = SutunSayisi, RowCount = satirSayisi, Margin = Padding.Empty };
        for (int i = 0; i < SutunSayisi; i++)
            kutuTablosu.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / SutunSayisi));   // Eşit genişlik
        for (int i = 0; i < satirSayisi; i++)
            kutuTablosu.RowStyles.Add(new RowStyle(SizeType.Absolute, KutuYuksekligi));
        foreach (var kutu in kutular) kutuTablosu.Controls.Add(kutu);

        // Ana yerleşim: Başlık / kutular / listeler alt alta.
        var yerlesim = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(18, 12, 18, 12) };
        yerlesim.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, satirSayisi * KutuYuksekligi + 8));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        yerlesim.Controls.Add(BaslikOlustur(adSoyad), 0, 0);
        yerlesim.Controls.Add(kutuTablosu, 0, 1);
        if (cariGorebilir)
            yerlesim.Controls.Add(ListeleriOlustur(ozet), 0, 2);

        Controls.Add(yerlesim);
    }

    // Üst başlık: Solda karşılama, sağda bugünün tarihi.
    private static Control BaslikOlustur(string adSoyad)
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(6, 0, 6, 0) };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));

        var lblHosgeldin = Etiket($"Hoş geldiniz, {adSoyad}", 20F, FontStyle.Bold);
        var tarih = DateTime.Today.ToString("d MMMM yyyy, dddd", new CultureInfo("tr-TR"));   // 2 Aralık 2026, Çarşamba
        var lblTarih = Etiket(tarih, 12F, FontStyle.Regular, SonukYazi);
        lblTarih.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Far;   // Sağa yasla

        panel.Controls.Add(lblHosgeldin, 0, 0);
        panel.Controls.Add(lblTarih, 1, 0);
        return panel;
    }

    // Tek bir özet kutusu: Üstte başlık, ortada büyük değer, altta açıklama.
    // uyari: Değer kırmızı yazılır. kritik: Kutunun zemini de kırmızımsı olur.
    // ekran: Verilirse kutu tıklanabilir olur ve o ekran açılır.
    private Control Kutu(string baslik, string deger, string alt, bool uyari = false, bool kritik = false, string? ekran = null)
    {
        var panel = new PanelControl { Dock = DockStyle.Fill, Margin = new Padding(6) };
        if (kritik)
        {
            panel.Appearance.BackColor = UyariZemin;
            panel.Appearance.Options.UseBackColor = true;
        }

        // Kutunun içi: 3 satır (başlık 30 px, değer kalan alan, açıklama 26 px).
        var ic = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(12, 8, 12, 8), BackColor = Color.Transparent };
        ic.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        ic.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        ic.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));

        var lblBaslik = Etiket(baslik, 11.5F, FontStyle.Bold, kritik ? UyariYazi : SonukYazi);
        var lblDeger = Etiket(deger, 24F, FontStyle.Bold, uyari ? UyariYazi : null);
        var lblAlt = Etiket(alt, 10F, FontStyle.Regular, kritik ? UyariYazi : SonukYazi);

        ic.Controls.Add(lblBaslik, 0, 0);
        ic.Controls.Add(lblDeger, 0, 1);
        ic.Controls.Add(lblAlt, 0, 2);
        panel.Controls.Add(ic);

        if (ekran is not null)
        {
            // Kutunun her yerine tıklanabilsin: Panelin ve içindeki tüm parçaların tıklaması aynı işi yapar.
            void Tikla(object? s, EventArgs e) => EkranIstendi?.Invoke(ekran);
            foreach (Control c in new Control[] { panel, ic, lblBaslik, lblDeger, lblAlt })
            {
                c.Cursor = Cursors.Hand;
                c.Click += Tikla;
            }
        }
        return panel;
    }

    // Alt bölüm: Solda vadesi geçen alacaklar, sağda son işlemler.
    private static Control ListeleriOlustur(AnaEkranOzeti ozet)
    {
        var tablo = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0, 8, 0, 0) };
        tablo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        tablo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));

        // Vadesi geçen alacaklar (en çok geciken üstte, kırmızı yazıyla).
        var (gridVade, gvVade) = Liste(ozet.VadesiGecenBayiler);
        Sutun(gvVade, nameof(BayiRiskSatiri.Unvan), "Bayi");
        Sutun(gvVade, nameof(BayiRiskSatiri.VadesiGecen), "Vadesi geçen (TL)", "N2");
        Sutun(gvVade, nameof(BayiRiskSatiri.Bakiye), "Toplam bakiye (TL)", "N2");
        gvVade.Appearance.Row.ForeColor = UyariYazi;
        gvVade.Appearance.Row.Options.UseForeColor = true;

        // Son işlemler (faturalar, tahsilatlar, iadeler).
        var (gridSon, gvSon) = Liste(ozet.SonIslemler);
        Sutun(gvSon, nameof(SonIslem.Tarih), "Tarih", "dd.MM.yyyy HH:mm", tarihMi: true);
        Sutun(gvSon, nameof(SonIslem.Bayi), "Bayi");
        Sutun(gvSon, nameof(SonIslem.Islem), "İşlem");
        Sutun(gvSon, nameof(SonIslem.Tutar), "Tutar (TL)", "N2");

        tablo.Controls.Add(Grup($"Vadesi geçen alacaklar ({ozet.VadesiGecenBayiler.Count})", gridVade), 0, 0);
        tablo.Controls.Add(Grup("Son işlemler", gridSon), 1, 0);
        return tablo;
    }

    // Başlıklı çerçeve içine bir liste koyar.
    private static Control Grup(string baslik, Control icerik)
    {
        var grup = new GroupControl { Text = baslik, Dock = DockStyle.Fill, Margin = new Padding(6) };
        grup.AppearanceCaption.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
        grup.AppearanceCaption.Options.UseFont = true;
        icerik.Dock = DockStyle.Fill;
        grup.Controls.Add(icerik);
        return grup;
    }

    // Salt okunur, sade bir tablo (DevExpress GridControl) oluşturur.
    private static (GridControl, GridView) Liste(object veri)
    {
        var grid = new GridControl();
        var gv = new GridView(grid);
        grid.MainView = gv;
        grid.ViewCollection.Add(gv);

        gv.OptionsBehavior.Editable = false;          // Hücre düzenlenemez
        gv.OptionsView.ShowGroupPanel = false;        // "Gruplamak için sürükleyin" alanı yok
        gv.OptionsView.ShowIndicator = false;         // Soldaki ok sütunu yok
        gv.OptionsView.ColumnAutoWidth = true;        // Sütunlar genişliğe yayılır
        gv.OptionsSelection.EnableAppearanceFocusedCell = false;
        gv.Appearance.Row.Font = new Font("Segoe UI", 10F);
        gv.Appearance.Row.Options.UseFont = true;
        gv.Appearance.HeaderPanel.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        gv.Appearance.HeaderPanel.Options.UseFont = true;
        gv.RowHeight = 26;

        grid.DataSource = veri;
        return (grid, gv);
    }

    private static void Sutun(GridView gv, string alan, string baslik, string? bicim = null, bool tarihMi = false)
    {
        var s = gv.Columns.AddVisible(alan, baslik);
        if (bicim is null) return;
        s.DisplayFormat.FormatType = tarihMi ? DevExpress.Utils.FormatType.DateTime : DevExpress.Utils.FormatType.Numeric;
        s.DisplayFormat.FormatString = bicim;
    }

    // Yazı tipi ve rengi ayarlanmış, bulunduğu hücreyi dolduran bir etiket üretir.
    // AutoSizeMode.None + Dock.Fill: Yazı kutunun boyutuna uyar, taşmaz; sığmazsa "..." ile kısalır.
    // DevExpress'te Appearance ayarının etkili olması için Options.UseXxx = true yapılmalı.
    private static LabelControl Etiket(string metin, float boyut, FontStyle stil, Color? renk = null)
    {
        var lbl = new LabelControl
        {
            Text = metin,
            AutoSizeMode = LabelAutoSizeMode.None,
            Dock = DockStyle.Fill,
            AutoEllipsis = true
        };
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
