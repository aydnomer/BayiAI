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

    private readonly OturumBilgisi _oturum;

    public AnaForm()
    {
        InitializeComponent();
        // OturumBilgisi program boyunca tek (Singleton), doğrudan ana depodan alınabilir.
        // Tasarım ekranında Program.Servisler boş olduğu için orada çalıştırmıyoruz.
        _oturum = Program.Servisler?.GetRequiredService<OturumBilgisi>() ?? new OturumBilgisi();
    }

    private async void AnaForm_Load(object sender, EventArgs e)
    {
        lblKullanici.Text = $"{_oturum.AdSoyad}   •   {RolAdi(_oturum.Rol)}";
        MenuyuOlustur();
        await AnaSayfaGosterAsync();
    }

    // Menüyü yetkilere göre oluşturur. Hiç yetkili satırı olmayan grup gösterilmez.
    private void MenuyuOlustur()
    {
        accMenu.Elements.Clear();
        foreach (var (grupAdi, ogeler) in MenuTanimi)
        {
            var gorunenler = ogeler.Where(o => o.Yetki is null || _oturum.YetkiVarMi(o.Yetki.Value)).ToList();
            if (gorunenler.Count == 0) continue;

            var grup = new AccordionControlElement { Text = grupAdi, Style = ElementStyle.Group, Expanded = true };
            foreach (var oge in gorunenler)
                grup.Elements.Add(new AccordionControlElement { Text = oge.Ad, Style = ElementStyle.Item, Tag = oge });
            accMenu.Elements.Add(grup);
        }
    }

    private async void accMenu_ElementClick(object sender, ElementClickEventArgs e)
    {
        // Sadece satırlara (Item) tıklanınca ekran aç; grup başlığına tıklamak sadece açar/kapatır.
        if (e.Element.Tag is MenuOgesi oge) await EkranAcAsync(oge);
    }

    private async Task EkranAcAsync(MenuOgesi oge)
    {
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
