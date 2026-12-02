using BayiAI.Business.Servisler;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.UI.Altyapi;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using static BayiAI.UI.Altyapi.Gorunum;

namespace BayiAI.UI.Formlar;

// Kullanıcı ekleme / düzenleme penceresi.
// Yeni kullanıcıda geçici şifre girilir; kullanıcı ilk girişte kendi şifresini belirler.
// Düzenlemede kullanıcı adı değişmez (loglar ona bağlı), şifre ayrı "Şifre sıfırla" ile verilir.
public class KullaniciForm : TemelForm
{
    private readonly Kullanici? _mevcut;
    private readonly TextEdit _txtAdSoyad = new();
    private readonly TextEdit _txtKullaniciAdi = new();
    private readonly LookUpEdit _lkpRol = new();
    private readonly TextEdit _txtEposta = new();
    private readonly TextEdit _txtTelefon = new();
    private readonly TextEdit _txtSifre = new();
    private readonly CheckEdit _chkAktif = new() { Text = "Aktif (giriş yapabilir)" };
    private readonly SimpleButton _btnKaydet;

    public int? KaydedilenId { get; private set; }

    public KullaniciForm(Kullanici? mevcut)
    {
        _mevcut = mevcut;
        bool yeni = mevcut is null;

        Text = yeni ? "Yeni Kullanıcı" : $"Kullanıcı Düzenle: {mevcut!.KullaniciAdi}";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = false;
        ClientSize = new Size(540, 430);
        Font = Yazi(10F);

        _txtAdSoyad.Properties.MaxLength = 100;
        _txtKullaniciAdi.Properties.MaxLength = 50;
        _txtKullaniciAdi.Properties.CharacterCasing = CharacterCasing.Lower;
        _txtKullaniciAdi.Properties.NullValuePrompt = "Örnek: ali.yilmaz";
        _txtEposta.Properties.MaxLength = 100;
        _txtEposta.Properties.NullValuePrompt = "İsteğe bağlı";
        _txtTelefon.Properties.MaxLength = 20;
        _txtTelefon.Properties.NullValuePrompt = "İsteğe bağlı, örnek: 0532 123 45 67";
        _txtSifre.Properties.MaxLength = 64;
        _txtSifre.Properties.NullValuePrompt = "En az 8 karakter, harf ve rakam";

        var roller = Enum.GetValues<KullaniciRolu>().Select(r => new Secenek((int)r, KullaniciKontrol.RolAdi(r))).ToList();
        _lkpRol.Properties.DataSource = roller;
        _lkpRol.Properties.DisplayMember = nameof(Secenek.Ad);
        _lkpRol.Properties.ValueMember = nameof(Secenek.Id);
        _lkpRol.Properties.Columns.Clear();
        _lkpRol.Properties.Columns.Add(new LookUpColumnInfo(nameof(Secenek.Ad), "Rol"));
        _lkpRol.Properties.ShowHeader = false;
        _lkpRol.Properties.NullText = "Rol seçin";

        foreach (var e in new BaseEdit[] { _txtAdSoyad, _txtKullaniciAdi, _lkpRol, _txtEposta, _txtTelefon, _txtSifre, _chkAktif })
        {
            e.Dock = DockStyle.Fill;
            e.Margin = new Padding(0, 6, 0, 6);
            e.Properties.Appearance.Font = Yazi(10.5F);
            e.Properties.Appearance.Options.UseFont = true;
        }

        // Şifre kutusu + "Oluştur" butonu: Kurala uyan rastgele geçici şifre yazar.
        var btnOlustur = Buton("Oluştur", (_, _) => _txtSifre.Text = SifreSifirlaForm.RastgeleSifre(), 90);
        btnOlustur.Margin = new Padding(8, 4, 0, 4);
        var sifreSatiri = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        sifreSatiri.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        sifreSatiri.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        sifreSatiri.Controls.Add(_txtSifre, 0, 0);
        sifreSatiri.Controls.Add(btnOlustur, 1, 0);

        var alanlar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 7, Padding = new Padding(20, 16, 20, 0) };
        alanlar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
        alanlar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        for (int i = 0; i < 6; i++) alanlar.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        alanlar.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        Satir(alanlar, 0, "Ad soyad *", _txtAdSoyad);
        Satir(alanlar, 1, "Kullanıcı adı *", _txtKullaniciAdi);
        Satir(alanlar, 2, "Rol *", _lkpRol);
        Satir(alanlar, 3, "E-posta", _txtEposta);
        Satir(alanlar, 4, "Telefon", _txtTelefon);
        if (yeni) Satir(alanlar, 5, "Geçici şifre *", sifreSatiri);
        else Satir(alanlar, 5, "Durum", _chkAktif);

        if (mevcut is not null)
        {
            _txtAdSoyad.Text = mevcut.AdSoyad;
            _txtKullaniciAdi.Text = mevcut.KullaniciAdi;
            _txtKullaniciAdi.Properties.ReadOnly = true;
            _lkpRol.EditValue = (int)mevcut.Rol;
            _txtEposta.Text = mevcut.Eposta ?? "";
            _txtTelefon.Text = mevcut.Telefon ?? "";
            _chkAktif.Checked = mevcut.AktifMi;
        }
        else
        {
            _lkpRol.EditValue = (int)KullaniciRolu.Satis;
        }

        _btnKaydet = Buton("Kaydet", async (_, _) => await KaydetAsync(), 110);
        var btnVazgec = Buton("Vazgeç", (_, _) => Close(), 110);
        btnVazgec.DialogResult = DialogResult.Cancel;
        var alt = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 60, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 4, 12, 0) };
        alt.Controls.AddRange(new Control[] { btnVazgec, _btnKaydet });

        Controls.Add(alanlar);
        Controls.Add(alt);
        AcceptButton = _btnKaydet;
        CancelButton = btnVazgec;
    }

    private static void Satir(TableLayoutPanel t, int satir, string etiket, Control kutu)
    {
        t.Controls.Add(Etiket(etiket, 10.5F), 0, satir);
        t.Controls.Add(kutu, 1, satir);
    }

    private async Task KaydetAsync()
    {
        if (_lkpRol.EditValue is not int rol) { Hata("Rol seçilmeli."); return; }

        _btnKaydet.Enabled = false;
        try
        {
            var servis = Servis<KullaniciServisi>();
            // Boş e-posta / telefon "" olarak gider: Düzenlemede eski değer silinsin.
            var sonuc = _mevcut is null
                ? await servis.EkleAsync(_txtAdSoyad.Text, _txtKullaniciAdi.Text, (KullaniciRolu)rol, _txtSifre.Text,
                                         _txtEposta.Text, _txtTelefon.Text)
                : await servis.GuncelleAsync(_mevcut.Id, _txtAdSoyad.Text, (KullaniciRolu)rol, _chkAktif.Checked,
                                             _txtEposta.Text, _txtTelefon.Text);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }

            KaydedilenId = sonuc.Veri!.Id;
            string mesaj = sonuc.Mesaj;
            if (_mevcut is null) mesaj += "\n\nGeçici şifreyi kullanıcıya güvenli bir yolla iletin.";
            Bilgi(mesaj);
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex)
        {
            Hata("Kullanıcı kaydedilemedi:\n" + ex.GetBaseException().Message);
        }
        finally
        {
            if (!IsDisposed) _btnKaydet.Enabled = true;
        }
    }

    // Açılır listedeki bir satır.
    public sealed record Secenek(int Id, string Ad);
}
