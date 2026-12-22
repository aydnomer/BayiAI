using BayiAI.Business.Guvenlik;
using BayiAI.Business.Servisler;
using BayiAI.Core.Enums;
using BayiAI.UI.Altyapi;
using DevExpress.XtraBars.Navigation;
using DevExpress.XtraEditors;
using Microsoft.Extensions.DependencyInjection;

namespace BayiAI.UI.Formlar;

// Ana ekran: Solda menü (AccordionControl), üstte kullanıcı bilgisi, ortada seçilen ekranın içeriği.
// Menüde sadece kullanıcının YETKİSİ olan ekranlar görünür (Satış rolü Kullanıcılar menüsünü hiç görmez).
public partial class AnaForm : TemelForm
{
    // Program.cs bunu okur: true ise giriş ekranına geri döner, false ise program kapanır.
    public bool CikisYapildi { get; private set; }

    // Menüdeki bir satır: Görünen ad, açılacak ekranın anahtarı ve gereken yetki (null: herkes görür).
    private record MenuOgesi(string Ad, string Ekran, Yetki? Yetki);

    // Menünün tamamı. Grup adı → o gruptaki satırlar.
    // Yeni bir ekran eklemek için buraya bir satır eklemek ve EkranAc metoduna bir "case" yazmak yeterli.
    private static readonly (string Grup, MenuOgesi[] Ogeler)[] MenuTanimi =
    {
        ("Genel", new[]
        {
            new MenuOgesi("Ana Sayfa", "AnaSayfa", null),
        }),
        ("Satış", new[]
        {
            new MenuOgesi("Siparişler", "Siparisler", Yetki.SiparisGir),
            new MenuOgesi("Sipariş Onayı", "SiparisOnay", Yetki.SiparisOnayla),
            new MenuOgesi("Sevkiyat", "Sevkiyat", Yetki.Sevkiyat),
        }),
        ("Bayiler", new[]
        {
            new MenuOgesi("Bayi Listesi", "Bayiler", Yetki.BayiGoruntule),
            new MenuOgesi("Cari Hesaplar", "Cari", Yetki.CariGoruntule),
        }),
        ("Stok", new[]
        {
            new MenuOgesi("Ürünler", "Urunler", Yetki.UrunGoruntule),
            new MenuOgesi("Stok Girişi ve Sayım", "Stok", Yetki.StokIslem),
        }),
        ("Muhasebe", new[]
        {
            new MenuOgesi("Faturalar", "Faturalar", Yetki.Fatura),
            new MenuOgesi("Tahsilatlar", "Tahsilatlar", Yetki.Tahsilat),
            new MenuOgesi("Kasa ve Bankalar", "KasaBanka", Yetki.Tahsilat),
            new MenuOgesi("Masraflar", "Masraflar", Yetki.Tahsilat),
        }),
        ("Raporlar", new[]
        {
            new MenuOgesi("Raporlar", "Raporlar", Yetki.Raporlar),
            new MenuOgesi("Yapay Zeka Asistanı", "YapayZeka", Yetki.YapayZeka),
        }),
        ("Yönetim", new[]
        {
            new MenuOgesi("Kullanıcılar", "Kullanicilar", Yetki.KullaniciYonetimi),
            new MenuOgesi("Tanımlar (Bölge, Kategori, Kasa)", "Tanimlar", Yetki.Ayarlar),
            new MenuOgesi("Firma Ayarları", "FirmaAyarlari", Yetki.Ayarlar),
            new MenuOgesi("İşlem Kayıtları", "Loglar", Yetki.LogGoruntule),
        }),
    };

    // Menü ikonları (DevExpress'in hazır SVG ikon kütüphanesinden). Anahtar: grup adı veya ekran anahtarı.
    private static readonly Dictionary<string, string> Ikonlar = new()
    {
        ["Genel"] = "icon%20builder/actions_home", ["AnaSayfa"] = "icon%20builder/actions_home",
        ["Satış"] = "business%20objects/bo_sale", ["Siparisler"] = "business%20objects/bo_order",
        ["SiparisOnay"] = "icon%20builder/actions_checkcircled", ["Sevkiyat"] = "icon%20builder/actions_send",
        ["Bayiler"] = "business%20objects/bo_customer", ["Cari"] = "icon%20builder/business_briefcase",
        ["Stok"] = "business%20objects/bo_product", ["Urunler"] = "business%20objects/bo_product",
        ["Muhasebe"] = "icon%20builder/business_calculator", ["Faturalar"] = "business%20objects/bo_invoice",
        ["Tahsilatlar"] = "icon%20builder/business_cash", ["KasaBanka"] = "icon%20builder/business_bank",
        ["Masraflar"] = "icon%20builder/business_creditcard",
        ["Raporlar"] = "icon%20builder/business_report", ["YapayZeka"] = "icon%20builder/business_idea",
        ["Yönetim"] = "icon%20builder/actions_settings", ["Kullanicilar"] = "business%20objects/bo_user",
        ["Tanimlar"] = "business%20objects/bo_category", ["FirmaAyarlari"] = "business%20objects/bo_organization",
        ["Loglar"] = "business%20objects/bo_audit_changehistory",
    };

    private readonly OturumBilgisi _oturum;
    private MenuTutamaci _tutamak = null!;                  // Sol menünün sürüklenen kenarı (MenuGorunumu'nda kurulur)
    private readonly LabelControl _lblRol = new();          // Üst bardaki rol rozeti ("Yönetici")
    private readonly Panel _ustCizgi = new() { Dock = DockStyle.Bottom, Height = 1, BackColor = Tema.Kenarlik };
    private readonly SimpleButton _btnMenu = new() { Text = "≡", ToolTip = "Menüyü daralt / genişlet" };   // Sol menüyü daraltır

    public AnaForm()
    {
        InitializeComponent();
        // OturumBilgisi program boyunca tek (Singleton), doğrudan ana depodan alınabilir.
        // Tasarım ekranında Program.Servisler boş olduğu için orada çalıştırmıyoruz.
        _oturum = Program.Servisler?.GetRequiredService<OturumBilgisi>() ?? new OturumBilgisi();
        MenuGorunumu();
        UstBarGorunumu();
    }

    private async void AnaForm_Load(object sender, EventArgs e)
    {
        lblKullanici.Text = _oturum.AdSoyad ?? "";
        _lblRol.Text = RolAdi(_oturum.Rol);
        _lblRol.Visible = _lblRol.Text.Length > 0;
        _tutamak.Hazirla();
        UstBarYerlesimi();
        MenuyuOlustur();
        await AnaSayfaGosterAsync();
    }

    // ---------- SOL MENÜ GÖRÜNÜMÜ ----------
    // Koyu lacivert zemin, soluk gri grup başlıkları, kırık beyaz satırlar, seçili satırda solda mavi şerit.
    // Üstteki ≡ düğmesiyle menü daraltılabilir (sadece ikonlar kalır); sağ kenarı fareyle sürüklenerek genişliği değiştirilir.
    private void MenuGorunumu()
    {
        var g = accMenu.Appearance;
        g.AccordionControl.BackColor = Tema.MenuZemin;
        g.AccordionControl.Options.UseBackColor = true;

        Durum(g.Group.Normal, Tema.MenuGrupYazi, Tema.KalinYazi(9F));
        Durum(g.Group.Hovered, Tema.MenuYazi, Tema.KalinYazi(9F));
        Durum(g.Group.Pressed, Tema.MenuYazi, Tema.KalinYazi(9F));
        Durum(g.Item.Normal, Tema.MenuYazi, Tema.Yazi(10.5F));
        Durum(g.Item.Hovered, Color.White, Tema.Yazi(10.5F));
        Durum(g.Item.Pressed, Color.White, Tema.Yazi(10.5F));

        accMenu.AllowItemSelection = true;
        accMenu.ShowGroupExpandButtons = false;   // Koyu zeminde oklar görünmüyordu; grup başlığına tıklamak zaten açıp kapatır
        accMenu.ScrollBarMode = ScrollBarMode.Touch;   // Kaydırma çubuğu sadece gerektiğinde, ince olarak görünsün
        accMenu.OptionsMinimizing.AllowMinimizeMode = DevExpress.Utils.DefaultBoolean.True;
        accMenu.OptionsMinimizing.NormalWidth = accMenu.Width;
        accMenu.CustomDrawElement += MenuOgesiCiz;
        accMenu.MouseLeave += (_, _) => accMenu.Invalidate();

        // Tutamak menünün hemen sağında durur (yerleşim sırası: menü, tutamak, üst bar, içerik).
        _tutamak = new MenuTutamaci(accMenu);
        Controls.Add(_tutamak);
        Controls.SetChildIndex(_tutamak, Controls.GetChildIndex(accMenu));
    }

    private static void Durum(DevExpress.Utils.AppearanceObject a, Color yazi, Font font)
    {
        a.ForeColor = yazi;
        a.Font = font;
        a.Options.UseForeColor = true;
        a.Options.UseFont = true;
    }

    // Menü satırlarını kendimiz çiziyoruz: Tema hangi olursa olsun zemin koyu kalsın, seçili satırda mavi şerit olsun.
    private void MenuOgesiCiz(object? sender, CustomDrawElementEventArgs e)
    {
        var kutu = e.ObjectInfo.HeaderBounds;
        bool secili = e.Element == accMenu.SelectedElement && e.Element.Style == ElementStyle.Item;
        bool uzerinde = kutu.Contains(accMenu.PointToClient(MousePosition));

        Color zemin = secili || (uzerinde && e.Element.Style == ElementStyle.Item) ? Tema.MenuUzerinde : Tema.MenuZemin;
        e.Cache.FillRectangle(zemin, kutu);
        if (secili)
            e.Cache.FillRectangle(Tema.Vurgu, new Rectangle(kutu.X, kutu.Y, Olcekleme.Px(accMenu, 4), kutu.Height));

        e.DrawImage();
        e.DrawText();
        e.DrawExpandCollapseButton();
        e.Handled = true;
    }

    // Menü öğesinin ikonu: Menü yazı rengine boyanır (koyu zeminde net görünsün).
    private static void IkonVer(AccordionControlElement oge, string anahtar)
    {
        if (!Ikonlar.TryGetValue(anahtar, out var yol)) return;
        try
        {
            oge.ImageOptions.SvgImage = DevExpress.Images.ImageResourceCache.Default.GetSvgImage($"svgimages/{yol}.svg");
            oge.ImageOptions.SvgImageSize = new Size(20, 20);
            oge.ImageOptions.SvgImageColorizationMode = DevExpress.Utils.SvgImageColorizationMode.Full;
        }
        catch
        {
            // İkon bulunamazsa menü ikonsuz da çalışır.
        }
    }

    // ---------- ÜST BAR ----------
    // Beyaz zemin, alt kenarda ince çizgi; solda kullanıcı adı + rol rozeti, sağda Şifre Değiştir ve kırmızı Çıkış Yap.
    private void UstBarGorunumu()
    {
        pnlUst.Appearance.BackColor = Tema.Kart;
        pnlUst.Appearance.Options.UseBackColor = true;
        pnlUst.Height = Olcekleme.Px(this, 60);
        pnlUst.Controls.Add(_ustCizgi);

        lblKullanici.Appearance.Font = Tema.KalinYazi(11F);
        lblKullanici.Appearance.ForeColor = Tema.SayfaBasligiYazi;
        lblKullanici.Appearance.Options.UseForeColor = true;

        // Rol rozeti: açık mavi zemin, koyu mavi yazı.
        _lblRol.AutoSizeMode = LabelAutoSizeMode.Default;
        _lblRol.Padding = new Padding(10, 3, 10, 3);
        _lblRol.Appearance.Font = Tema.KalinYazi(9F);
        _lblRol.Appearance.ForeColor = Tema.VurguKoyu;
        _lblRol.Appearance.BackColor = Tema.MaviAcik;
        _lblRol.Appearance.Options.UseFont = true;
        _lblRol.Appearance.Options.UseForeColor = true;
        _lblRol.Appearance.Options.UseBackColor = true;
        pnlUst.Controls.Add(_lblRol);

        // Menü daraltma düğmesi: Basınca menüde sadece ikonlar kalır, içerik alanı genişler.
        _btnMenu.Size = new Size(Olcekleme.Px(this, 40), Olcekleme.Px(this, 36));
        _btnMenu.Appearance.Font = Tema.Yazi(14F);
        _btnMenu.Appearance.Options.UseFont = true;
        _btnMenu.Cursor = Cursors.Hand;
        Gorunum.DugmeRengi(_btnMenu, DugmeTuru.Ikincil);
        _btnMenu.Click += (_, _) => accMenu.OptionsMinimizing.State =
            accMenu.OptionsMinimizing.State == AccordionControlState.Normal ? AccordionControlState.Minimized : AccordionControlState.Normal;
        pnlUst.Controls.Add(_btnMenu);

        foreach (var b in new[] { btnSifreDegistir, btnCikis })
        {
            b.AutoSize = true;
            b.MinimumSize = b.Size;
            b.Padding = Tema.DugmeIcBosluk;
            b.Cursor = Cursors.Hand;
            b.Appearance.Font = Tema.Yazi(10F);
            b.Appearance.Options.UseFont = true;
        }
        Gorunum.DugmeRengi(btnSifreDegistir, DugmeTuru.Ikincil);
        Gorunum.DugmeRengi(btnCikis, DugmeTuru.Tehlike);
        IkonVer(btnSifreDegistir, "Kullanicilar");

        pnlIcerik.Appearance.BackColor = Tema.Zemin;
        pnlIcerik.Appearance.Options.UseBackColor = true;

        pnlUst.Resize += (_, _) => UstBarYerlesimi();
    }

    private static void IkonVer(SimpleButton b, string anahtar)
    {
        if (!Ikonlar.TryGetValue(anahtar, out var yol)) return;
        try
        {
            b.ImageOptions.SvgImage = DevExpress.Images.ImageResourceCache.Default.GetSvgImage($"svgimages/{yol}.svg");
            b.ImageOptions.SvgImageSize = new Size(16, 16);
        }
        catch { }
    }

    // Üst bardaki parçaları dikeyde ortalar: Kullanıcı adı ve rozet solda, düğmeler sağda.
    private void UstBarYerlesimi()
    {
        int bosluk = Olcekleme.Px(this, 12);
        int orta(Control c) => Math.Max(0, (pnlUst.Height - _ustCizgi.Height - c.Height) / 2);

        _btnMenu.Location = new Point(Olcekleme.Px(this, 12), orta(_btnMenu));
        lblKullanici.Location = new Point(_btnMenu.Right + bosluk, orta(lblKullanici));
        _lblRol.Location = new Point(lblKullanici.Right + bosluk, orta(_lblRol));

        btnCikis.Location = new Point(pnlUst.Width - btnCikis.Width - Olcekleme.Px(this, 16), orta(btnCikis));
        btnSifreDegistir.Location = new Point(btnCikis.Left - btnSifreDegistir.Width - Olcekleme.Px(this, 8), orta(btnSifreDegistir));
    }

    // Menüyü yetkilere göre oluşturur. Hiç yetkili satırı olmayan grup gösterilmez.
    private void MenuyuOlustur()
    {
        accMenu.Elements.Clear();
        var tr = new System.Globalization.CultureInfo("tr-TR");
        foreach (var (grupAdi, ogeler) in MenuTanimi)
        {
            var gorunenler = ogeler.Where(o => o.Yetki is null || _oturum.YetkiVarMi(o.Yetki.Value)).ToList();
            if (gorunenler.Count == 0) continue;

            // Grup başlıkları büyük harfle (SATIŞ, STOK...): Bölümler satırlardan net ayrılsın.
            var grup = new AccordionControlElement { Text = grupAdi.ToUpper(tr), Style = ElementStyle.Group, Expanded = true, Hint = grupAdi };
            IkonVer(grup, grupAdi);
            foreach (var oge in gorunenler)
            {
                var satir = new AccordionControlElement { Text = oge.Ad, Style = ElementStyle.Item, Tag = oge, Hint = oge.Ad };
                IkonVer(satir, oge.Ekran);
                grup.Elements.Add(satir);
            }
            accMenu.Elements.Add(grup);
        }
        MenuSec("AnaSayfa");
    }

    // Açık ekranın menü satırını seçili (mavi şeritli) gösterir.
    private void MenuSec(string ekran)
    {
        var satir = accMenu.Elements.SelectMany(g => g.Elements).FirstOrDefault(s => s.Tag is MenuOgesi o && o.Ekran == ekran);
        if (satir != null) accMenu.SelectedElement = satir;
        accMenu.Invalidate();
    }

    private async void accMenu_ElementClick(object sender, ElementClickEventArgs e)
    {
        // Sadece satırlara (Item) tıklanınca ekran aç; grup başlığına tıklamak sadece açar/kapatır.
        if (e.Element.Tag is MenuOgesi oge) await EkranAcAsync(oge);
    }

    private async Task EkranAcAsync(MenuOgesi oge)
    {
        MenuSec(oge.Ekran);   // Ana sayfadaki bir kutudan açılsa da menüde doğru satır seçili görünsün
        switch (oge.Ekran)
        {
            case "AnaSayfa":
                await AnaSayfaGosterAsync();
                break;

            // Üç sipariş menüsü aynı ekranı farklı başlangıç filtresiyle açar.
            case "Siparisler":
                IcerikGoster(new SiparisKontrol(SiparisKontrol.Mod.Siparisler));
                break;

            case "SiparisOnay":
                IcerikGoster(new SiparisKontrol(SiparisKontrol.Mod.Onay));
                break;

            case "Sevkiyat":
                IcerikGoster(new SiparisKontrol(SiparisKontrol.Mod.Sevkiyat));
                break;

            case "Bayiler":
                IcerikGoster(new BayiListeKontrol());
                break;

            // "Ürünler" ve "Stok Girişi ve Sayım" aynı ekranı açar; butonlar kullanıcının yetkisine göre görünür.
            case "Urunler":
            case "Stok":
                IcerikGoster(new UrunListeKontrol());
                break;

            case "Raporlar":
                IcerikGoster(new RaporlarKontrol());
                break;

            case "KasaBanka":
                IcerikGoster(new KasaBankaKontrol());
                break;

            case "Masraflar":
                IcerikGoster(new MasrafKontrol());
                break;

            case "Cari":
                IcerikGoster(new CariKontrol());
                break;

            case "Faturalar":
                IcerikGoster(new FaturaKontrol());
                break;

            case "Tahsilatlar":
                IcerikGoster(new TahsilatKontrol());
                break;

            case "Kullanicilar":
                IcerikGoster(new KullaniciKontrol());
                break;

            case "Tanimlar":
                IcerikGoster(new TanimlarKontrol());
                break;

            case "FirmaAyarlari":
                IcerikGoster(new FirmaAyarKontrol());
                break;

            case "YapayZeka":
                IcerikGoster(new YapayZekaKontrol());
                break;

            case "Loglar":
                IcerikGoster(new LogKontrol());
                break;

            // Diğer ekranlar sırayla buraya eklenecek. Şimdilik bilgi yazısı gösteriyoruz.
            default:
                var bilgi = new LabelControl
                {
                    Text = $"\"{oge.Ad}\" ekranı bir sonraki adımda eklenecek.",
                    AutoSizeMode = LabelAutoSizeMode.None
                };
                bilgi.Appearance.Font = new Font("Segoe UI", 12F);
                // Yazıyı alanın tam ortasına hizala.
                bilgi.Appearance.TextOptions.HAlignment = DevExpress.Utils.HorzAlignment.Center;
                bilgi.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Center;
                bilgi.Appearance.Options.UseFont = true;
                bilgi.Appearance.Options.UseTextOptions = true;
                IcerikGoster(bilgi);
                break;
        }
    }

    // Anahtarı verilen ekranı açar (ana sayfadaki kutulardan). Yetkisi olmayan ekran açılmaz.
    private async Task EkranAcAsync(string ekran)
    {
        var oge = MenuTanimi.SelectMany(g => g.Ogeler).FirstOrDefault(o => o.Ekran == ekran);
        if (oge is null) return;
        if (oge.Yetki is Yetki y && !_oturum.YetkiVarMi(y)) return;
        await EkranAcAsync(oge);
    }

    private async Task AnaSayfaGosterAsync()
    {
        try
        {
            var sonuc = await Servis<RaporServisi>().AnaEkranOzetiAsync();
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            var kontrol = new AnaSayfaKontrol(sonuc.Veri!, _oturum.AdSoyad ?? "", _oturum.YetkiVarMi(Yetki.CariGoruntule));
            // Kutuya tıklanınca ilgili ekran açılır. BeginInvoke: Tıklama olayı bitsin, sonra ana sayfa kapatılsın.
            kontrol.EkranIstendi += ekran => BeginInvoke(new Action(async () => await EkranAcAsync(ekran)));
            IcerikGoster(kontrol);
        }
        catch (Exception ex)
        {
            Hata("Ana sayfa yüklenemedi:\n" + ex.GetBaseException().Message);
        }
    }

    // Ortadaki alanı temizleyip yeni içeriği koyar.
    private void IcerikGoster(Control icerik)
    {
        // Eski içerikleri bellekten de temizle (Dispose), yoksa her tıklamada birikirler.
        foreach (Control eski in pnlIcerik.Controls.Cast<Control>().ToList())
            eski.Dispose();
        pnlIcerik.Controls.Clear();

        icerik.Dock = DockStyle.Fill;
        pnlIcerik.Controls.Add(icerik);
    }

    private void btnSifreDegistir_Click(object sender, EventArgs e)
    {
        using var form = new SifreDegistirForm(zorunlu: false, mevcutSifre: null);
        form.ShowDialog(this);
    }

    private async void btnCikis_Click(object sender, EventArgs e)
    {
        if (!Onayla("Oturumu kapatmak istiyor musunuz?")) return;
        await Servis<GirisServisi>().CikisYapAsync();
        CikisYapildi = true;
        Close();
    }

    private static string RolAdi(KullaniciRolu? rol) => rol switch
    {
        KullaniciRolu.Admin => "Yönetici",
        KullaniciRolu.Satis => "Satış",
        KullaniciRolu.Depo => "Depo",
        KullaniciRolu.Muhasebe => "Muhasebe",
        _ => ""
    };
}
