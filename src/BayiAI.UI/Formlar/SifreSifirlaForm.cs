using System.Security.Cryptography;
using BayiAI.Business.Servisler;
using BayiAI.UI.Altyapi;
using DevExpress.XtraEditors;
using static BayiAI.UI.Altyapi.Gorunum;

namespace BayiAI.UI.Formlar;

// Admin, şifresini unutan kullanıcıya yeni geçici şifre verir. Hesap kilidi de açılır;
// kullanıcı bir sonraki girişte kendi şifresini belirler.
public class SifreSifirlaForm : TemelForm
{
    private readonly int _kullaniciId;
    private readonly TextEdit _txtSifre = new();
    private readonly SimpleButton _btnKaydet;

    public SifreSifirlaForm(int kullaniciId, string adSoyad)
    {
        _kullaniciId = kullaniciId;

        Text = "Şifre Sıfırla";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = false;
        ClientSize = new Size(500, 230);
        Font = Yazi(10F);

        _txtSifre.Properties.MaxLength = 64;
        _txtSifre.Properties.NullValuePrompt = "En az 8 karakter, harf ve rakam";
        _txtSifre.Properties.Appearance.Font = Yazi(10.5F);
        _txtSifre.Properties.Appearance.Options.UseFont = true;
        _txtSifre.Dock = DockStyle.Fill;
        _txtSifre.Margin = new Padding(0, 6, 8, 6);
        _txtSifre.Text = RastgeleSifre();

        var alanlar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 3, Padding = new Padding(20, 14, 20, 0) };
        alanlar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        alanlar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        alanlar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        alanlar.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        alanlar.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        alanlar.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        var bilgi = Etiket($"Kullanıcı: {adSoyad}", 10.5F, FontStyle.Bold);
        alanlar.Controls.Add(bilgi, 0, 0);
        alanlar.SetColumnSpan(bilgi, 3);
        alanlar.Controls.Add(Etiket("Yeni geçici şifre", 10.5F), 0, 1);
        alanlar.Controls.Add(_txtSifre, 1, 1);
        alanlar.Controls.Add(Buton("Oluştur", (_, _) => _txtSifre.Text = RastgeleSifre(), 90), 2, 1);
        var not = Etiket("Kullanıcı bu şifreyle girince kendi şifresini belirlemesi istenir. Hesap kilitliyse kilit de açılır.",
                         9.5F, FontStyle.Regular, SonukYazi);
        // Uzun açıklama "..." ile kesilmesin, alt satıra geçsin.
        not.AutoEllipsis = false;
        not.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        not.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Top;
        not.Padding = new Padding(0, 8, 0, 0);
        alanlar.Controls.Add(not, 0, 2);
        alanlar.SetColumnSpan(not, 3);

        _btnKaydet = Buton("Sıfırla", async (_, _) => await KaydetAsync(), 110);
        var btnVazgec = Buton("Vazgeç", (_, _) => Close(), 110);
        btnVazgec.DialogResult = DialogResult.Cancel;
        var alt = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 60, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 4, 12, 0) };
        alt.Controls.AddRange(new Control[] { btnVazgec, _btnKaydet });

        Controls.Add(alanlar);
        Controls.Add(alt);
        AcceptButton = _btnKaydet;
        CancelButton = btnVazgec;
    }

    // Şifre kuralına uyan (harf + rakam, 10 karakter) rastgele geçici şifre.
    // Karışabilecek karakterler (0/O, 1/l/I) kullanılmaz; kullanıcı telefonda okurken yanılmasın.
    public static string RastgeleSifre()
    {
        const string harfler = "abcdefghjkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ";
        const string rakamlar = "23456789";
        var karakterler = new char[10];
        for (int i = 0; i < karakterler.Length; i++)
        {
            string havuz = i % 3 == 2 ? rakamlar : harfler;   // Her üç karakterden biri rakam
            karakterler[i] = havuz[RandomNumberGenerator.GetInt32(havuz.Length)];
        }
        return new string(karakterler);
    }

    private async Task KaydetAsync()
    {
        _btnKaydet.Enabled = false;
        try
        {
            var sonuc = await Servis<KullaniciServisi>().SifreSifirlaAsync(_kullaniciId, _txtSifre.Text);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            Bilgi(sonuc.Mesaj + "\n\nGeçici şifreyi kullanıcıya güvenli bir yolla iletin.");
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex)
        {
            Hata("Şifre sıfırlanamadı:\n" + ex.GetBaseException().Message);
        }
        finally
        {
            if (!IsDisposed) _btnKaydet.Enabled = true;
        }
    }
}
