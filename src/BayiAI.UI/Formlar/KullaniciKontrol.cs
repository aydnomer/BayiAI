using BayiAI.Business.Servisler;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.UI.Altyapi;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using static BayiAI.UI.Altyapi.Gorunum;

namespace BayiAI.UI.Formlar;

// Kullanıcılar ekranı (sadece Admin): Liste, yeni kullanıcı, düzenleme, şifre sıfırlama.
// Pasif kullanıcı gri, hatalı girişten kilitlenmiş kullanıcı kırmızı görünür.
public class KullaniciKontrol : TemelKontrol
{
    private readonly GridControl _grid;
    private readonly GridView _gv;
    private readonly LabelControl _lblToplam, _lblAktif, _lblAdmin, _lblKilitli;
    private List<Kullanici> _kullanicilar = new();

    public KullaniciKontrol()
    {
        var ust = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
        ust.Controls.AddRange(new Control[]
        {
            Baslik("Kullanıcılar"),
            Buton("Yeni kullanıcı", async (_, _) => await YeniAsync(), 130),
            Buton("Düzenle", async (_, _) => await DuzenleAsync(), 100),
            Buton("Şifre sıfırla", async (_, _) => await SifreSifirlaAsync(), 120),
            Buton("Yenile", async (_, _) => await YukleAsync(), 90),
            Buton("Excel'e aktar", (_, _) => ExcelAktar(this, _grid, "Kullanicilar"), 120),
        });

        var kutular = KutuSatiri(
            Kutu("Toplam kullanıcı", out _lblToplam),
            Kutu("Aktif", out _lblAktif),
            Kutu("Yönetici", out _lblAdmin),
            Kutu("Kilitli hesap", out _lblKilitli));

        (_grid, _gv) = Tablo(aramaKutusu: true);
        Sutun(_gv, nameof(KullaniciSatiri.AdSoyad), "Ad soyad");
        Sutun(_gv, nameof(KullaniciSatiri.KullaniciAdi), "Kullanıcı adı");
        Sutun(_gv, nameof(KullaniciSatiri.Rol), "Rol");
        Sutun(_gv, nameof(KullaniciSatiri.Eposta), "E-posta");
        Sutun(_gv, nameof(KullaniciSatiri.Telefon), "Telefon");
        Sutun(_gv, nameof(KullaniciSatiri.Durum), "Durum");
        Sutun(_gv, nameof(KullaniciSatiri.SonGiris), "Son giriş", "dd.MM.yyyy HH:mm", tarihMi: true);
        _gv.DoubleClick += async (_, _) => await DuzenleAsync();
        _gv.RowStyle += (_, e) =>
        {
            if (_gv.GetRow(e.RowHandle) is not KullaniciSatiri s) return;
            if (s.Durum == "Kilitli") { e.Appearance.ForeColor = Kirmizi; e.Appearance.Options.UseForeColor = true; }
            else if (s.Durum == "Pasif") { e.Appearance.ForeColor = SonukYazi; e.Appearance.Options.UseForeColor = true; }
        };

        var yerlesim = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(18, 10, 18, 12) };
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 110));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        yerlesim.Controls.Add(ust, 0, 0);
        yerlesim.Controls.Add(kutular, 0, 1);
        yerlesim.Controls.Add(Grup("Kullanıcı listesi", _grid), 0, 2);
        Controls.Add(yerlesim);

        Load += async (_, _) => { if (!DesignMode) await YukleAsync(); };
    }

    public static string RolAdi(KullaniciRolu rol) => rol switch
    {
        KullaniciRolu.Admin => "Yönetici",
        KullaniciRolu.Satis => "Satış",
        KullaniciRolu.Depo => "Depo",
        KullaniciRolu.Muhasebe => "Muhasebe",
        _ => rol.ToString()
    };

    private async Task YukleAsync(int? secilecekId = null)
    {
        try
        {
            KapsamiYenile();
            var sonuc = await Servis<KullaniciServisi>().ListeleAsync();
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            _kullanicilar = sonuc.Veri!;

            var simdi = DateTime.Now;
            var liste = _kullanicilar.Select(k => new KullaniciSatiri(
                k.Id, k.AdSoyad, k.KullaniciAdi, RolAdi(k.Rol), k.Eposta, k.Telefon,
                !k.AktifMi ? "Pasif" : k.KilitliMi(simdi) ? "Kilitli" : "Aktif",
                k.SonGirisTarihi)).ToList();

            _grid.DataSource = liste;
            _lblToplam.Text = liste.Count.ToString("N0");
            _lblAktif.Text = _kullanicilar.Count(k => k.AktifMi).ToString("N0");
            _lblAdmin.Text = _kullanicilar.Count(k => k.AktifMi && k.Rol == KullaniciRolu.Admin).ToString("N0");
            _lblKilitli.Text = liste.Count(s => s.Durum == "Kilitli").ToString("N0");

            if (secilecekId is int id)
            {
                int satir = _gv.LocateByValue(nameof(KullaniciSatiri.Id), id);
                if (satir >= 0) _gv.FocusedRowHandle = satir;
            }
        }
        catch (Exception ex)
        {
            Hata("Kullanıcılar yüklenemedi:\n" + ex.GetBaseException().Message);
        }
    }

    private Kullanici? Secili()
    {
        if (_gv.GetFocusedRow() is not KullaniciSatiri s) { Hata("Önce listeden bir kullanıcı seçin."); return null; }
        return _kullanicilar.FirstOrDefault(k => k.Id == s.Id);
    }

    private async Task YeniAsync()
    {
        using var form = new KullaniciForm(null);
        if (form.ShowDialog(FindForm()) == DialogResult.OK) await YukleAsync(form.KaydedilenId);
    }

    private async Task DuzenleAsync()
    {
        if (Secili() is not Kullanici k) return;
        using var form = new KullaniciForm(k);
        if (form.ShowDialog(FindForm()) == DialogResult.OK) await YukleAsync(k.Id);
    }

    private async Task SifreSifirlaAsync()
    {
        if (Secili() is not Kullanici k) return;
        using var form = new SifreSifirlaForm(k.Id, k.AdSoyad);
        if (form.ShowDialog(FindForm()) == DialogResult.OK) await YukleAsync(k.Id);
    }

    // Listedeki bir satır (ekran için).
    public sealed record KullaniciSatiri(int Id, string AdSoyad, string KullaniciAdi, string Rol, string? Eposta, string? Telefon,
                                        string Durum, DateTime? SonGiris);
}
