using BayiAI.Business.Servisler;
using BayiAI.UI.Altyapi;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using static BayiAI.UI.Altyapi.Gorunum;

namespace BayiAI.UI.Formlar;

// İade / fiyat farkı penceresi: Bayinin carisine alacak yazar, yani borcunu azaltır.
// Ürün seçilirse mal depoya geri girer (stok artar); seçilmezse sadece fiyat farkıdır, stok değişmez.
// Açıklama zorunludur (ekstrede neden düşüldüğü görünsün). Yetki: Fatura (kural serviste).
public class IadeForm : TemelForm
{
    private readonly int _bayiId;
    private readonly LookUpEdit _lkpUrun = new();
    private readonly SpinEdit _spnMiktar = new();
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
        ClientSize = new Size(560, 410);
        Font = Yazi(10F);

        _lkpUrun.Properties.NullText = "Ürün yok (sadece fiyat farkı)";
        _lkpUrun.Properties.AllowNullInput = DevExpress.Utils.DefaultBoolean.True;   // Ctrl+Del ile seçim silinir
        _lkpUrun.Properties.Buttons.Add(new EditorButton(ButtonPredefines.Clear));   // X düğmesi: Seçimi temizle
        _lkpUrun.ButtonClick += (_, e) => { if (e.Button.Kind == ButtonPredefines.Clear) _lkpUrun.EditValue = null; };
        _lkpUrun.EditValueChanged += (_, _) => UrunSecildi();
        _spnMiktar.Properties.IsFloatValue = false;
        _spnMiktar.Properties.MinValue = 0;
        _spnMiktar.Enabled = false;

        _spnTutar.Properties.MinValue = 0;
        _spnTutar.Properties.MaxValue = 100_000_000;
        _spnTutar.Properties.Increment = 100;
        _spnTutar.Properties.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
        _spnTutar.Properties.DisplayFormat.FormatString = "N2";
        _spnTutar.Properties.EditFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
        _spnTutar.Properties.EditFormat.FormatString = "N2";
        _txtAciklama.Properties.MaxLength = 300;
        _txtAciklama.Properties.NullValuePrompt = "Örnek: FTR-2026-0012 faturasından 2 koli iade";

        foreach (var e in new BaseEdit[] { _lkpUrun, _spnMiktar, _spnTutar, _txtAciklama })
        {
            e.Dock = DockStyle.Fill;
            e.Margin = new Padding(0, 6, 0, 6);
            e.Properties.Appearance.Font = Yazi(10.5F);
            e.Properties.Appearance.Options.UseFont = true;
        }

        var alanlar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 5, Padding = new Padding(20, 14, 20, 0) };
        alanlar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
        alanlar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        alanlar.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        for (int i = 0; i < 3; i++) alanlar.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        alanlar.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        var bilgi = Etiket($"Bayi: {bayiUnvan}", 10.5F, FontStyle.Bold);
        alanlar.Controls.Add(bilgi, 0, 0);
        alanlar.SetColumnSpan(bilgi, 2);
        alanlar.Controls.Add(Etiket("İade edilen ürün", 10.5F), 0, 1);
        alanlar.Controls.Add(_lkpUrun, 1, 1);
        alanlar.Controls.Add(Etiket("Miktar", 10.5F), 0, 2);
        alanlar.Controls.Add(_spnMiktar, 1, 2);
        alanlar.Controls.Add(Etiket("Tutar (KDV dahil) *", 10.5F), 0, 3);
        alanlar.Controls.Add(_spnTutar, 1, 3);
        var lblAciklama = Etiket("Açıklama *", 10.5F);
        lblAciklama.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Top;
        alanlar.Controls.Add(lblAciklama, 0, 4);
        alanlar.Controls.Add(_txtAciklama, 1, 4);

        _btnKaydet = Buton("Kaydet", async (_, _) => await KaydetAsync(), 110);
        var btnVazgec = Buton("Vazgeç", (_, _) => Close(), 110);
        btnVazgec.DialogResult = DialogResult.Cancel;
        var alt = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 60, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 4, 12, 0) };
        alt.Controls.AddRange(new Control[] { btnVazgec, _btnKaydet });

        Controls.Add(alanlar);
        Controls.Add(alt);
        CancelButton = btnVazgec;   // AcceptButton yok: Açıklamada Enter yeni satır açsın

        Load += async (_, _) => { if (!DesignMode) await UrunleriYukleAsync(); };
    }

    // Sadece bu bayiye sevk edilmiş ve henüz iade edilmemiş ürünler listelenir.
    private async Task UrunleriYukleAsync()
    {
        try
        {
            var sonuc = await Servis<CariServisi>().IadeEdilebilirUrunlerAsync(_bayiId);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            _lkpUrun.Properties.DataSource = sonuc.Veri;
            _lkpUrun.Properties.DisplayMember = nameof(IadeUrunu.Ad);
            _lkpUrun.Properties.ValueMember = nameof(IadeUrunu.UrunId);
            _lkpUrun.Properties.Columns.Clear();
            _lkpUrun.Properties.Columns.Add(new LookUpColumnInfo(nameof(IadeUrunu.Ad), "Ürün"));
            _lkpUrun.Properties.Columns.Add(new LookUpColumnInfo(nameof(IadeUrunu.Kalan), "En fazla"));
        }
        catch (Exception ex)
        {
            Hata("Ürünler yüklenemedi:\n" + ex.GetBaseException().Message);
        }
    }

    // Ürün seçilince miktar kutusu açılır ve en fazla iade edilebilecek miktarla sınırlanır.
    private void UrunSecildi()
    {
        var secilen = _lkpUrun.GetSelectedDataRow() as IadeUrunu;
        _spnMiktar.Enabled = secilen != null;
        _spnMiktar.Properties.MaxValue = secilen?.Kalan ?? 0;
        _spnMiktar.Value = secilen is null ? 0 : 1;
    }

    private async Task KaydetAsync()
    {
        // Eksik bilgi varsa onay sorulmadan önce söylenir.
        if (_spnTutar.Value <= 0) { Hata("Tutar sıfırdan büyük olmalı."); return; }
        if (string.IsNullOrWhiteSpace(_txtAciklama.Text)) { Hata("İade açıklaması yazılmalı."); return; }

        var urun = _lkpUrun.GetSelectedDataRow() as IadeUrunu;
        int miktar = (int)_spnMiktar.Value;
        string stokNotu = urun is null ? "Stok değişmeyecek (fiyat farkı)." : $"{miktar} {urun.Birim} {urun.Ad} depoya geri girecek.";
        if (!Onayla($"{_spnTutar.Value:N2} TL bayinin borcundan düşülecek.\n{stokNotu}\n\nEmin misiniz?")) return;

        _btnKaydet.Enabled = false;
        try
        {
            var sonuc = await Servis<CariServisi>().IadeAsync(_bayiId, _spnTutar.Value, _txtAciklama.Text.Trim(), urun?.UrunId, miktar);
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
