using System.Globalization;
using BayiAI.Business.Servisler;
using BayiAI.UI.Altyapi;
using DevExpress.XtraEditors;
using static BayiAI.UI.Altyapi.Gorunum;

namespace BayiAI.UI.Formlar;

// Ana sayfa (gösterge paneli).
//   1. satır: 4 büyük renkli KPI kartı (Stok değeri, Toplam alacak, Vadesi geçen alacak, Bugünkü tahsilat).
//   2. satır: 6 küçük beyaz kart, solunda renk şeridi (siparişler, onay/sevk bekleyen, kritik stok, bayiler).
//   Alt bölüm: Solda "Vadesi geçen alacaklar" + altında ilerleme çubuklu "Alacak / Risk özeti"; sağda "Son işlemler".
// Veriyi RaporServisi.AnaEkranOzetiAsync hazırlıyor; bu kontrol sadece gösteriyor.
// Ölçüler %100 ekrana göre yazılır; TemelKontrol ekran ölçeğine (%150, %200) göre büyütür.
public class AnaSayfaKontrol : TemelKontrol
{
    private const int BuyukKartYuksekligi = 132;
    private const int KucukKartYuksekligi = 112;

    // Bir kutuya tıklanınca açılacak ekranın anahtarı (AnaForm dinler ve ekranı açar).
    public event Action<string>? EkranIstendi;

    private static readonly CultureInfo Tr = new("tr-TR");

    // cariGorebilir: false ise (ör. depo) para ile ilgili kartlar ve listeler gösterilmez.
    public AnaSayfaKontrol(AnaEkranOzeti ozet, string adSoyad, bool cariGorebilir)
    {
        // ---------- 1. satır: Büyük renkli KPI kartları ----------
        var buyukler = new List<Control>
        {
            BuyukKart("Stok değeri", TL(ozet.StokDegeri), "Liste fiyatıyla", Tema.Turkuaz, "Urunler"),
        };
        if (cariGorebilir)
        {
            buyukler.Add(BuyukKart("Toplam alacak", TL(ozet.ToplamAlacak), $"{ozet.AktifBayiSayisi} aktif bayi", Tema.Mavi, "Bayiler"));
            buyukler.Add(BuyukKart("Vadesi geçen alacak", TL(ozet.VadesiGecenAlacak),
                                   $"{ozet.VadesiGecenBayiler.Count} bayide gecikme", Tema.Kirmizi, "Bayiler"));
            buyukler.Add(BuyukKart("Bugünkü tahsilat", TL(ozet.BugunTahsilat), DateTime.Today.ToString("d MMMM", Tr), Tema.Yesil, "Tahsilatlar"));
        }

        // ---------- 2. satır: Küçük beyaz kartlar (sol kenarı renk şeritli) ----------
        var kucukler = new List<Control>
        {
            KucukKart("Bugünkü siparişler", ozet.BugunSiparisSayisi.ToString(), TL(ozet.BugunSiparisTutari), Tema.Mavi, "Siparisler"),
            KucukKart("Onay bekleyen", ozet.OnayBekleyen.ToString(), "sipariş", ozet.OnayBekleyen > 0 ? Tema.Turuncu : Tema.Yesil, "SiparisOnay"),
            KucukKart("Sevk bekleyen", ozet.SevkBekleyen.ToString(), "sipariş", ozet.SevkBekleyen > 0 ? Tema.Turuncu : Tema.Turkuaz, "Sevkiyat"),
            KucukKart("Kritik stok", ozet.KritikStokSayisi.ToString(), "ürün", ozet.KritikStokSayisi > 0 ? Tema.Kirmizi : Tema.Yesil, "Urunler"),
        };
        if (cariGorebilir)
        {
            kucukler.Add(KucukKart("Limit aşan bayi", ozet.LimitAsanBayiSayisi.ToString(),
                                   ozet.LimitAsanBayiSayisi > 0 ? "risk limitini aştı" : "limit aşımı yok",
                                   ozet.LimitAsanBayiSayisi > 0 ? Tema.Kirmizi : Tema.Yesil, "Bayiler"));
            kucukler.Add(KucukKart("Aktif bayi", ozet.AktifBayiSayisi.ToString(), "bayi", Tema.Yesil, "Bayiler"));
        }

        // ---------- Ana yerleşim ----------
        var yerlesim = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(18, 12, 18, 12) };
        yerlesim.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, BuyukKartYuksekligi + 12));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, KucukKartYuksekligi + 12));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        yerlesim.Controls.Add(BaslikOlustur(adSoyad), 0, 0);
        yerlesim.Controls.Add(KartSatiri(buyukler, 4), 0, 1);
        yerlesim.Controls.Add(KartSatiri(kucukler, 6), 0, 2);
        if (cariGorebilir)
            yerlesim.Controls.Add(AltBolum(ozet), 0, 3);

        Controls.Add(yerlesim);
    }

    private static string TL(decimal tutar) => tutar.ToString("N2", Tr) + " TL";

    // Üst başlık: Solda karşılama, sağda bugünün tarihi.
    private static Control BaslikOlustur(string adSoyad)
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(6, 0, 6, 0) };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60F));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40F));

        var lblHosgeldin = Etiket($"Hoş geldiniz, {adSoyad}", Tema.SayfaBasligiBoyut + 2, FontStyle.Bold, Tema.SayfaBasligiYazi);
        var tarih = DateTime.Today.ToString("d MMMM yyyy, dddd", Tr);   // 2 Aralık 2026, Çarşamba
        var lblTarih = Etiket(tarih, 11F, FontStyle.Regular, Tema.YardimciYazi);
        lblTarih.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Far;   // Sağa yasla

        panel.Controls.Add(lblHosgeldin, 0, 0);
        panel.Controls.Add(lblTarih, 1, 0);
        return panel;
    }

    // Kartları eşit genişlikte yan yana dizer. sutun: Satırdaki kart sayısı (az kart varsa yine aynı genişlikte kalır).
    private static Control KartSatiri(List<Control> kartlar, int sutun)
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = sutun, RowCount = 1, Margin = Padding.Empty };
        for (int i = 0; i < sutun; i++) t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / sutun));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        for (int i = 0; i < kartlar.Count && i < sutun; i++) t.Controls.Add(kartlar[i], i, 0);
        return t;
    }

    // Büyük renkli KPI kartı: Dolu renkli zemin, beyaz yazılar.
    // Satır yükseklikleri cömert tutuldu: "g, ğ, p, ş, y" ve virgüllerin alt uçları kesilmesin.
    private Control BuyukKart(string baslik, string deger, string alt, Color renk, string? ekran)
    {
        var panel = new Panel { Dock = DockStyle.Fill, Margin = new Padding(6), BackColor = renk };
        var ic = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(18, 12, 16, 12), BackColor = renk };
        ic.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        ic.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        ic.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        ic.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));

        var acikBeyaz = Color.FromArgb(230, 255, 255, 255);
        var lblBaslik = Etiket(baslik, 11F, FontStyle.Bold, acikBeyaz);
        var lblDeger = Etiket(deger, 20F, FontStyle.Bold, Color.White);
        var lblAlt = Etiket(alt, 9.5F, FontStyle.Regular, acikBeyaz);
        foreach (var l in new[] { lblBaslik, lblDeger, lblAlt }) { l.Appearance.BackColor = renk; l.Appearance.Options.UseBackColor = true; }

        ic.Controls.Add(lblBaslik, 0, 0);
        ic.Controls.Add(lblDeger, 0, 1);
        ic.Controls.Add(lblAlt, 0, 2);
        panel.Controls.Add(ic);
        Tiklanabilir(ekran, panel, ic, lblBaslik, lblDeger, lblAlt);
        return panel;
    }

    // Küçük beyaz kart: Solda renk şeridi, başlık, büyük değer ve açıklama.
    private Control KucukKart(string baslik, string deger, string alt, Color serit, string? ekran)
    {
        var panel = KartPaneli();
        panel.Margin = new Padding(6);
        var ic = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(16, 10, 12, 10), BackColor = Tema.Kart };
        ic.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        ic.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        ic.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        ic.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));

        var lblBaslik = Etiket(baslik, 10F, FontStyle.Bold, Tema.YardimciYazi);
        var lblDeger = Etiket(deger, 18F, FontStyle.Bold, Tema.SayfaBasligiYazi);
        var lblAlt = Etiket(alt, 9F, FontStyle.Regular, Tema.YardimciYazi);
        ic.Controls.Add(lblBaslik, 0, 0);
        ic.Controls.Add(lblDeger, 0, 1);
        ic.Controls.Add(lblAlt, 0, 2);

        var renkSeridi = new Panel { Dock = DockStyle.Left, Width = 5, BackColor = serit };
        panel.Controls.Add(ic);
        panel.Controls.Add(renkSeridi);
        Tiklanabilir(ekran, panel, ic, lblBaslik, lblDeger, lblAlt);
        return panel;
    }

    // Kartın her yerine tıklanabilsin: Panelin ve içindeki tüm parçaların tıklaması aynı ekranı açar.
    private void Tiklanabilir(string? ekran, params Control[] parcalar)
    {
        if (ekran is null) return;
        void Tikla(object? s, EventArgs e) => EkranIstendi?.Invoke(ekran);
        foreach (var c in parcalar)
        {
            c.Cursor = Cursors.Hand;
            c.Click += Tikla;
        }
    }

    // ---------- Alt bölüm ----------
    // Sol sütun: Vadesi geçen alacaklar + Alacak / Risk özeti. Sağ sütun: Son işlemler.
    private static Control AltBolum(AnaEkranOzeti ozet)
    {
        var tablo = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 4, 0, 0) };
        tablo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        tablo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        tablo.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        // Vadesi geçen alacaklar (en çok geciken üstte; gecikme tutarı kırmızı).
        var (gridVade, gvVade) = Tablo();
        Sutun(gvVade, nameof(BayiRiskSatiri.Unvan), "Bayi");
        Sutun(gvVade, nameof(BayiRiskSatiri.VadesiGecen), "Vadesi geçen (TL)", "N2");
        Sutun(gvVade, nameof(BayiRiskSatiri.Bakiye), "Toplam bakiye (TL)", "N2");
        gvVade.Columns[nameof(BayiRiskSatiri.VadesiGecen)].AppearanceCell.ForeColor = Tema.Kirmizi;
        gvVade.Columns[nameof(BayiRiskSatiri.VadesiGecen)].AppearanceCell.Options.UseForeColor = true;
        gridVade.DataSource = ozet.VadesiGecenBayiler;

        var sol = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
        sol.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        sol.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        sol.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        sol.Controls.Add(Grup($"Vadesi geçen alacaklar ({ozet.VadesiGecenBayiler.Count})", gridVade), 0, 0);
        sol.Controls.Add(Grup("Alacak / Risk özeti", RiskOzeti(ozet)), 0, 1);

        // Son işlemler (faturalar, tahsilatlar, iadeler).
        var (gridSon, gvSon) = Tablo();
        Sutun(gvSon, nameof(SonIslem.Tarih), "Tarih", "dd.MM.yyyy HH:mm", tarihMi: true);
        Sutun(gvSon, nameof(SonIslem.Bayi), "Bayi");
        Sutun(gvSon, nameof(SonIslem.Islem), "İşlem");
        Sutun(gvSon, nameof(SonIslem.Tutar), "Tutar (TL)", "N2");
        EksiKirmizi(gvSon, nameof(SonIslem.Tutar));
        gridSon.DataSource = ozet.SonIslemler;

        tablo.Controls.Add(sol, 0, 0);
        tablo.Controls.Add(Grup("Son işlemler", gridSon), 1, 0);
        return tablo;
    }

    // Alacak / Risk özeti: Oranları yatay ilerleme çubuklarıyla gösterir.
    //   - Vadesi geçen alacağın toplam alacağa oranı
    //   - Limitini aşan bayilerin aktif bayilere oranı
    //   - En çok geciken 2 bayinin risk limiti doluluğu (fazlası kartın yüksekliğine sığmıyor)
    private static Control RiskOzeti(AnaEkranOzeti ozet)
    {
        var liste = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, AutoScroll = true, Padding = new Padding(8, 6, 8, 6), BackColor = Tema.Kart };
        liste.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));

        decimal vadeOrani = ozet.ToplamAlacak > 0 ? ozet.VadesiGecenAlacak / ozet.ToplamAlacak : 0;
        CubukEkle(liste, "Vadesi geçen / toplam alacak", vadeOrani, $"%{vadeOrani * 100:0.#}  ({TL(ozet.VadesiGecenAlacak)})",
                  vadeOrani > 0.25m ? Tema.Kirmizi : vadeOrani > 0 ? Tema.Turuncu : Tema.Yesil);

        decimal limitOrani = ozet.AktifBayiSayisi > 0 ? (decimal)ozet.LimitAsanBayiSayisi / ozet.AktifBayiSayisi : 0;
        CubukEkle(liste, "Limit aşan bayi oranı", limitOrani, $"{ozet.LimitAsanBayiSayisi} / {ozet.AktifBayiSayisi} bayi",
                  limitOrani > 0 ? Tema.Kirmizi : Tema.Yesil);

        foreach (var b in ozet.VadesiGecenBayiler.Where(b => b.DolulukYuzde.HasValue).Take(2))
        {
            decimal oran = b.DolulukYuzde!.Value / 100m;
            CubukEkle(liste, $"{b.Unvan} – limit doluluğu", oran, $"%{b.DolulukYuzde:0.#}",
                      oran >= 1 ? Tema.Kirmizi : oran >= 0.8m ? Tema.Turuncu : Tema.Mavi);
        }
        // En altta boş satır: Çubuklar yukarıda toplanır, kalan alan boş kalır.
        liste.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        liste.Controls.Add(new Panel { BackColor = Tema.Kart, Dock = DockStyle.Fill });
        return liste;
    }

    // Bir satır: Üstte etiket ve değer, altında renkli ilerleme çubuğu.
    private static void CubukEkle(TableLayoutPanel liste, string etiket, decimal oran, string deger, Color renk)
    {
        var ust = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty, BackColor = Tema.Kart };
        ust.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62F));
        ust.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38F));
        ust.Controls.Add(Etiket(etiket, 9.5F, FontStyle.Regular, Tema.GovdeYazi), 0, 0);
        var lblDeger = Etiket(deger, 9.5F, FontStyle.Bold, renk);
        lblDeger.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Far;
        ust.Controls.Add(lblDeger, 1, 0);

        liste.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        liste.Controls.Add(ust);
        liste.RowStyles.Add(new RowStyle(SizeType.Absolute, 20));
        liste.Controls.Add(new IlerlemeCubugu { Oran = (float)Math.Clamp(oran, 0m, 1m), Renk = renk, Dock = DockStyle.Fill, Margin = new Padding(0, 2, 0, 6) });
    }
}

// Yuvarlak uçlu, düz renkli yatay ilerleme çubuğu (0-1 arası oran).
public class IlerlemeCubugu : Control
{
    // Tasarım ekranında kullanılmaz; kodla atanır (Designer bu değerleri dosyaya yazmasın).
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public float Oran { get; set; }
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color Renk { get; set; } = Tema.Vurgu;

    public IlerlemeCubugu()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Tema.Kart;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        int yukseklik = Math.Max(2, Math.Min(Height, Olcekleme.Px(this, 8)));
        var zemin = new Rectangle(0, (Height - yukseklik) / 2, Width - 1, yukseklik);
        using (var firca = new SolidBrush(Tema.GriAcik)) DoldurYuvarlak(g, firca, zemin);
        int dolu = (int)(zemin.Width * Oran);
        if (dolu > 0)
            using (var firca = new SolidBrush(Renk)) DoldurYuvarlak(g, firca, zemin with { Width = Math.Max(dolu, yukseklik) });
    }

    private static void DoldurYuvarlak(Graphics g, Brush firca, Rectangle r)
    {
        using var yol = new System.Drawing.Drawing2D.GraphicsPath();
        int cap = r.Height;
        yol.AddArc(r.X, r.Y, cap, cap, 90, 180);
        yol.AddArc(r.Right - cap, r.Y, cap, cap, 270, 180);
        yol.CloseFigure();
        g.FillPath(firca, yol);
    }
}
