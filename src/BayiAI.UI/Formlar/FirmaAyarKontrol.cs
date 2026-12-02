using BayiAI.Business.Servisler;
using BayiAI.Core.Entities;
using BayiAI.UI.Altyapi;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using static BayiAI.UI.Altyapi.Gorunum;

namespace BayiAI.UI.Formlar;

// Firma ayarları ekranı (Admin): Fatura ve raporların üstünde çıkan firma bilgileri, logo
// ve yeni kayıtlarda kullanılan varsayılanlar (KDV, vade, kritik stok uyarısı).
public class FirmaAyarKontrol : TemelKontrol
{
    private const int MaksLogoBayt = 1024 * 1024;   // Serviste de aynı sınır var

    private readonly TextEdit _txtUnvan = new();
    private readonly TextEdit _txtVergiNo = new();
    private readonly TextEdit _txtVergiDairesi = new();
    private readonly MemoEdit _txtAdres = new();
    private readonly TextEdit _txtTelefon = new();
    private readonly TextEdit _txtEposta = new();
    private readonly ComboBoxEdit _cmbKdv = new();
    private readonly SpinEdit _spnVade = new();
    private readonly CheckEdit _chkKritikStok = new() { Text = "Ana sayfada kritik stok uyarısı göster" };
    private readonly PictureEdit _picLogo = new();
    private readonly SimpleButton _btnKaydet;
    private byte[]? _logo;

    public FirmaAyarKontrol()
    {
        _txtUnvan.Properties.MaxLength = 200;
        _txtVergiNo.Properties.MaxLength = 11;
        _txtVergiNo.Properties.NullValuePrompt = "10 haneli VKN veya 11 haneli T.C. kimlik no";
        _txtVergiDairesi.Properties.MaxLength = 100;
        _txtAdres.Properties.MaxLength = 500;
        _txtTelefon.Properties.MaxLength = 20;
        _txtEposta.Properties.MaxLength = 100;

        _cmbKdv.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;
        _cmbKdv.Properties.Items.AddRange(UrunServisi.GecerliKdvOranlari.Select(k => (object)$"%{k:0}").ToArray());

        _spnVade.Properties.MinValue = 0;
        _spnVade.Properties.MaxValue = 365;
        _spnVade.Properties.IsFloatValue = false;

        _picLogo.Properties.SizeMode = PictureSizeMode.Zoom;
        _picLogo.Properties.ShowMenu = false;
        _picLogo.Properties.NullText = "Logo yok";

        var alanlar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 10, Padding = new Padding(14, 10, 14, 0) };
        alanlar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
        alanlar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        void Satir(int satir, string etiket, BaseEdit kutu, int yukseklik = 44)
        {
            alanlar.RowStyles.Add(new RowStyle(SizeType.Absolute, yukseklik));
            kutu.Dock = DockStyle.Fill;
            kutu.Margin = new Padding(0, 6, 0, 6);
            kutu.Properties.Appearance.Font = Yazi(10.5F);
            kutu.Properties.Appearance.Options.UseFont = true;
            var lbl = Etiket(etiket, 10.5F);
            if (yukseklik > 44) lbl.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Top;
            alanlar.Controls.Add(lbl, 0, satir);
            alanlar.Controls.Add(kutu, 1, satir);
        }
        Satir(0, "Firma unvanı *", _txtUnvan);
        Satir(1, "Vergi / T.C. no", _txtVergiNo);
        Satir(2, "Vergi dairesi", _txtVergiDairesi);
        Satir(3, "Adres", _txtAdres, 84);
        Satir(4, "Telefon", _txtTelefon);
        Satir(5, "E-posta", _txtEposta);
        Satir(6, "Varsayılan KDV", _cmbKdv);
        Satir(7, "Varsayılan vade (gün)", _spnVade);
        Satir(8, "Stok uyarısı", _chkKritikStok);
        alanlar.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        // --- Sağ: Logo
        var logoButonlari = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 52, Padding = new Padding(0, 8, 0, 0) };
        logoButonlari.Controls.Add(Buton("Logo seç", (_, _) => LogoSec(), 110));
        logoButonlari.Controls.Add(Buton("Kaldır", (_, _) => { _logo = null; _picLogo.Image = null; }, 90));
        var logoPanel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10) };
        _picLogo.Dock = DockStyle.Fill;
        logoPanel.Controls.Add(_picLogo);
        logoPanel.Controls.Add(logoButonlari);
        var logoNotu = Etiket("PNG veya JPG, en fazla 1 MB. Faturaların ve raporların üstünde çıkar.", 9.5F, FontStyle.Regular, SonukYazi);
        logoNotu.Dock = DockStyle.Top;
        logoPanel.Controls.Add(logoNotu);

        var govde = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        govde.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62F));
        govde.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38F));
        govde.Controls.Add(Grup("Firma bilgileri", alanlar), 0, 0);
        govde.Controls.Add(Grup("Logo", logoPanel), 1, 0);

        _btnKaydet = Buton("Kaydet", async (_, _) => await KaydetAsync(), 110);
        var ust = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
        ust.Controls.AddRange(new Control[]
        {
            Baslik("Firma Ayarları"),
            _btnKaydet,
            Buton("Geri al", async (_, _) => await YukleAsync(), 100),
        });

        var yerlesim = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(18, 10, 18, 12) };
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        yerlesim.Controls.Add(ust, 0, 0);
        yerlesim.Controls.Add(govde, 0, 1);
        Controls.Add(yerlesim);

        Load += async (_, _) => { if (!DesignMode) await YukleAsync(); };
    }

    private async Task YukleAsync()
    {
        try
        {
            KapsamiYenile();
            var sonuc = await Servis<AyarServisi>().GetirAsync();
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            var a = sonuc.Veri!;

            _txtUnvan.Text = a.Unvan;
            _txtVergiNo.Text = a.VergiNo ?? "";
            _txtVergiDairesi.Text = a.VergiDairesi ?? "";
            _txtAdres.Text = a.Adres ?? "";
            _txtTelefon.Text = a.Telefon ?? "";
            _txtEposta.Text = a.Eposta ?? "";
            _cmbKdv.SelectedIndex = Math.Max(0, Array.IndexOf(UrunServisi.GecerliKdvOranlari, a.VarsayilanKdvOrani));
            _spnVade.Value = a.VarsayilanVadeGun;
            _chkKritikStok.Checked = a.KritikStokUyarisi;
            LogoGoster(a.Logo);
        }
        catch (Exception ex)
        {
            Hata("Firma ayarları yüklenemedi:\n" + ex.GetBaseException().Message);
        }
    }

    private void LogoGoster(byte[]? logo)
    {
        _logo = logo;
        _picLogo.Image = null;
        if (logo is null) return;
        try
        {
            // Image.FromStream akışın açık kalmasını ister; kopyası alınıp akış kapatılır.
            using var akis = new MemoryStream(logo);
            using var gecici = Image.FromStream(akis);
            _picLogo.Image = new Bitmap(gecici);
        }
        catch
        {
            // Bozuk resim: Ekranda gösterme ama veriyi silme; kullanıcı yeni logo seçebilir.
        }
    }

    private void LogoSec()
    {
        using var ac = new OpenFileDialog { Filter = "Resim dosyası (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg" };
        if (ac.ShowDialog(FindForm()) != DialogResult.OK) return;

        var bilgi = new FileInfo(ac.FileName);
        if (bilgi.Length > MaksLogoBayt) { Hata("Logo en fazla 1 MB olabilir. Daha küçük bir resim seçin."); return; }
        try
        {
            var veri = File.ReadAllBytes(ac.FileName);
            using (var akis = new MemoryStream(veri))
            using (Image.FromStream(akis)) { }   // Gerçekten resim mi? Değilse hata verir.
            LogoGoster(veri);
        }
        catch (Exception ex)
        {
            Hata("Resim okunamadı:\n" + ex.GetBaseException().Message);
        }
    }

    private async Task KaydetAsync()
    {
        _btnKaydet.Enabled = false;
        try
        {
            var yeni = new FirmaAyar
            {
                Unvan = _txtUnvan.Text,
                VergiNo = _txtVergiNo.Text,
                VergiDairesi = _txtVergiDairesi.Text,
                Adres = _txtAdres.Text,
                Telefon = _txtTelefon.Text,
                Eposta = _txtEposta.Text,
                VarsayilanKdvOrani = UrunServisi.GecerliKdvOranlari[Math.Max(0, _cmbKdv.SelectedIndex)],
                VarsayilanVadeGun = (int)_spnVade.Value,
                KritikStokUyarisi = _chkKritikStok.Checked,
                Logo = _logo
            };
            KapsamiYenile();
            var sonuc = await Servis<AyarServisi>().KaydetAsync(yeni);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            Bilgi(sonuc.Mesaj);
            await YukleAsync();
        }
        catch (Exception ex)
        {
            Hata("Firma ayarları kaydedilemedi:\n" + ex.GetBaseException().Message);
        }
        finally
        {
            if (!IsDisposed) _btnKaydet.Enabled = true;
        }
    }
}
