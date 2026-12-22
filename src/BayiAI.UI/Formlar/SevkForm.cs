using BayiAI.Business.Guvenlik;
using BayiAI.Business.Servisler;
using BayiAI.UI.Altyapi;
using DevExpress.XtraEditors;
using static BayiAI.UI.Altyapi.Gorunum;

namespace BayiAI.UI.Formlar;

// Sevkiyat penceresi: Onaylı sipariş yola çıkarken malı götüren kişi veya kargo firması yazılır (biri zorunlu).
// Plaka ve takip no isteğe bağlıdır. Yola çıkaran kişi, programa giriş yapan kullanıcı olarak kaydedilir.
// Kaydedince stok düşer, stok hareketi yazılır ve sipariş "Sevk edildi" olur.
public class SevkForm : TemelForm
{
    private readonly int _siparisId;
    private readonly TextEdit _txtGoturen = new();
    private readonly TextEdit _txtPlaka = new();
    private readonly TextEdit _txtKargo = new();
    private readonly TextEdit _txtTakipNo = new();
    private readonly SimpleButton _btnKaydet;

    public SevkForm(int siparisId, string siparisNo, string bayi)
    {
        _siparisId = siparisId;

        Text = $"Sevk Et: {siparisNo}";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = false;
        ClientSize = new Size(500, 388);
        Font = Yazi(10F);

        _txtGoturen.Properties.MaxLength = 100;
        _txtGoturen.Properties.NullValuePrompt = "Şoförün adı soyadı";
        _txtPlaka.Properties.MaxLength = 15;
        _txtPlaka.Properties.CharacterCasing = CharacterCasing.Upper;
        _txtPlaka.Properties.NullValuePrompt = "Örnek: 23 ABC 123";
        _txtKargo.Properties.MaxLength = 100;
        _txtKargo.Properties.NullValuePrompt = "Kendi aracımızla gidiyorsa boş bırakın";
        _txtTakipNo.Properties.MaxLength = 50;

        var alanlar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 7, Padding = new Padding(20, 14, 20, 0) };
        alanlar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        alanlar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        for (int i = 0; i < 6; i++) alanlar.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        // Boş dolgu satırı: Artan yükseklik son alan satırına eklenip "Takip no" etiketini kutusundan kaydırmasın.
        alanlar.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

        var bilgi = Etiket($"Bayi: {bayi}", 10.5F, FontStyle.Bold);
        alanlar.Controls.Add(bilgi, 0, 0);
        alanlar.SetColumnSpan(bilgi, 2);
        var yolaCikaran = Etiket(Servis<OturumBilgisi>().AdSoyad ?? "", 10.5F, FontStyle.Bold);
        alanlar.Controls.Add(Etiket("Yola çıkaran", 10.5F), 0, 1);
        alanlar.Controls.Add(yolaCikaran, 1, 1);
        Satir(alanlar, 2, "Malı götüren *", _txtGoturen);
        Satir(alanlar, 3, "Araç plakası", _txtPlaka);
        Satir(alanlar, 4, "Kargo firması", _txtKargo);
        Satir(alanlar, 5, "Takip no", _txtTakipNo);

        _btnKaydet = Buton("Sevk et", async (_, _) => await KaydetAsync(), 110);
        var btnVazgec = Buton("Vazgeç", (_, _) => Close(), 110);
        btnVazgec.DialogResult = DialogResult.Cancel;
        var alt = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 60, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 4, 12, 0) };
        alt.Controls.AddRange(new Control[] { btnVazgec, _btnKaydet });

        Controls.Add(alanlar);
        Controls.Add(alt);
        AcceptButton = _btnKaydet;
        CancelButton = btnVazgec;
    }

    private static void Satir(TableLayoutPanel t, int satir, string etiket, BaseEdit kutu)
    {
        kutu.Dock = DockStyle.Fill;
        kutu.Margin = new Padding(0, 8, 0, 8);
        kutu.Properties.Appearance.Font = Yazi(10.5F);
        kutu.Properties.Appearance.Options.UseFont = true;
        t.Controls.Add(Etiket(etiket, 10.5F), 0, satir);
        t.Controls.Add(kutu, 1, satir);
    }

    private static string? Bosluksuz(string metin) => string.IsNullOrWhiteSpace(metin) ? null : metin.Trim();

    private async Task KaydetAsync()
    {
        _btnKaydet.Enabled = false;
        try
        {
            var sonuc = await Servis<SevkiyatServisi>().SevkEtAsync(_siparisId, Bosluksuz(_txtPlaka.Text),
                                                                     Bosluksuz(_txtKargo.Text), Bosluksuz(_txtTakipNo.Text),
                                                                     Bosluksuz(_txtGoturen.Text));
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            Bilgi(sonuc.Mesaj);
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex)
        {
            Hata("Sevkiyat kaydedilemedi:\n" + ex.GetBaseException().Message);
        }
        finally
        {
            if (!IsDisposed) _btnKaydet.Enabled = true;
        }
    }
}
