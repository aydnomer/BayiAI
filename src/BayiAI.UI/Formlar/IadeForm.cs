using BayiAI.Business.Servisler;
using BayiAI.UI.Altyapi;
using DevExpress.XtraEditors;
using static BayiAI.UI.Altyapi.Gorunum;

namespace BayiAI.UI.Formlar;

// İade / fiyat farkı penceresi: Bayinin carisine alacak yazar, yani borcunu azaltır.
// Açıklama zorunludur (ekstrede neden düşüldüğü görünsün). Yetki: Fatura (kural serviste).
public class IadeForm : TemelForm
{
    private readonly int _bayiId;
    private readonly SpinEdit _spnTutar = new();
    private readonly MemoEdit _txtAciklama = new();
    private readonly SimpleButton _btnKaydet;

    public IadeForm(int bayiId, string bayiUnvan)
    {
        _bayiId = bayiId;

        Text = "İade / Fiyat Farkı";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = false;
        ClientSize = new Size(500, 300);
        Font = Yazi(10F);

        _spnTutar.Properties.MinValue = 0;
        _spnTutar.Properties.MaxValue = 100_000_000;
        _spnTutar.Properties.Increment = 100;
        _spnTutar.Properties.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
        _spnTutar.Properties.DisplayFormat.FormatString = "N2";
        _spnTutar.Properties.EditFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
        _spnTutar.Properties.EditFormat.FormatString = "N2";
        _txtAciklama.Properties.MaxLength = 300;
        _txtAciklama.Properties.NullValuePrompt = "Örnek: FTR-2026-0012 faturasından 2 koli iade";

        foreach (var e in new BaseEdit[] { _spnTutar, _txtAciklama })
        {
            e.Dock = DockStyle.Fill;
            e.Margin = new Padding(0, 6, 0, 6);
            e.Properties.Appearance.Font = Yazi(10.5F);
            e.Properties.Appearance.Options.UseFont = true;
        }

        var alanlar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, Padding = new Padding(20, 14, 20, 0) };
        alanlar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        alanlar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        alanlar.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        alanlar.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        alanlar.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        var bilgi = Etiket($"Bayi: {bayiUnvan}", 10.5F, FontStyle.Bold);
        alanlar.Controls.Add(bilgi, 0, 0);
        alanlar.SetColumnSpan(bilgi, 2);
        alanlar.Controls.Add(Etiket("Tutar (TL) *", 10.5F), 0, 1);
        alanlar.Controls.Add(_spnTutar, 1, 1);
        var lblAciklama = Etiket("Açıklama *", 10.5F);
        lblAciklama.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Top;
        alanlar.Controls.Add(lblAciklama, 0, 2);
        alanlar.Controls.Add(_txtAciklama, 1, 2);

        _btnKaydet = Buton("Kaydet", async (_, _) => await KaydetAsync(), 110);
        var btnVazgec = Buton("Vazgeç", (_, _) => Close(), 110);
        btnVazgec.DialogResult = DialogResult.Cancel;
        var alt = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 60, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 4, 12, 0) };
        alt.Controls.AddRange(new Control[] { btnVazgec, _btnKaydet });

        Controls.Add(alanlar);
        Controls.Add(alt);
        CancelButton = btnVazgec;   // AcceptButton yok: Açıklamada Enter yeni satır açsın
    }

    private async Task KaydetAsync()
    {
        if (!Onayla($"{_spnTutar.Value:N2} TL bayinin borcundan düşülecek. Emin misiniz?")) return;

        _btnKaydet.Enabled = false;
        try
        {
            var sonuc = await Servis<CariServisi>().IadeAsync(_bayiId, _spnTutar.Value, _txtAciklama.Text.Trim());
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            Bilgi(sonuc.Mesaj);
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex)
        {
            Hata("İade kaydedilemedi:\n" + ex.GetBaseException().Message);
        }
        finally
        {
            if (!IsDisposed) _btnKaydet.Enabled = true;
        }
    }
}
