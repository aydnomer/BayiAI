using BayiAI.Business.Servisler;
using BayiAI.UI.Altyapi;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using static BayiAI.UI.Altyapi.Gorunum;

namespace BayiAI.UI.Formlar;

// Yeni masraf penceresi: Hangi hesaptan, ne zaman, hangi kategoride, ne kadar.
// Hesap listesinde güncel bakiye de görünür; kasadan bakiyesinden fazla para çıkamaz (kural serviste).
public class MasrafForm : TemelForm
{
    private readonly LookUpEdit _lkpHesap = new();
    private readonly DateEdit _dtTarih = new();
    private readonly ComboBoxEdit _cmbKategori = new();
    private readonly SpinEdit _spnTutar = new();
    private readonly MemoEdit _txtAciklama = new();
    private readonly SimpleButton _btnKaydet;

    public MasrafForm()
    {
        Text = "Yeni Masraf";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = false;
        ClientSize = new Size(520, 400);
        Font = Yazi(10F);

        _lkpHesap.Properties.NullText = "Hesap seçin";
        _lkpHesap.Properties.ShowHeader = false;

        _dtTarih.EditValue = DateTime.Today;
        _dtTarih.Properties.MaxValue = DateTime.Today;   // İleri tarih seçilemesin

        // Liste dışında kategori de yazılabilir (Standard: hem seç hem yaz).
        _cmbKategori.Properties.Items.AddRange(MasrafServisi.Kategoriler);
        _cmbKategori.Properties.TextEditStyle = TextEditStyles.Standard;
        _cmbKategori.Properties.MaxLength = 50;

        _spnTutar.Properties.MinValue = 0;
        _spnTutar.Properties.MaxValue = 100_000_000;
        _spnTutar.Properties.Increment = 100;
        _spnTutar.Properties.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
        _spnTutar.Properties.DisplayFormat.FormatString = "N2";
        _spnTutar.Properties.EditFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
        _spnTutar.Properties.EditFormat.FormatString = "N2";

        _txtAciklama.Properties.MaxLength = 300;
        _txtAciklama.Properties.NullValuePrompt = "Örnek: Aralık ayı dükkân kirası";

        foreach (var e in new BaseEdit[] { _lkpHesap, _dtTarih, _cmbKategori, _spnTutar, _txtAciklama })
        {
            e.Dock = DockStyle.Fill;
            e.Margin = new Padding(0, 6, 0, 6);
            e.Properties.Appearance.Font = Yazi(10.5F);
            e.Properties.Appearance.Options.UseFont = true;
        }

        // --- Alanlar: Solda etiket, sağda kutu.
        var alanlar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 5, Padding = new Padding(20, 16, 20, 0) };
        alanlar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        alanlar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        for (int i = 0; i < 4; i++) alanlar.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        alanlar.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        Satir(alanlar, 0, "Hesap *", _lkpHesap);
        Satir(alanlar, 1, "Tarih *", _dtTarih);
        Satir(alanlar, 2, "Kategori *", _cmbKategori);
        Satir(alanlar, 3, "Tutar (TL) *", _spnTutar);
        Satir(alanlar, 4, "Açıklama", _txtAciklama);

        // --- Alt butonlar
        _btnKaydet = Buton("Kaydet", async (_, _) => await KaydetAsync(), 110);
        var btnVazgec = Buton("Vazgeç", (_, _) => Close(), 110);
        btnVazgec.DialogResult = DialogResult.Cancel;
        var alt = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 60, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 4, 12, 0) };
        alt.Controls.AddRange(new Control[] { btnVazgec, _btnKaydet });

        Controls.Add(alanlar);
        Controls.Add(alt);
        AcceptButton = _btnKaydet;
        CancelButton = btnVazgec;

        Load += async (_, _) => { if (!DesignMode) await HesaplariYukleAsync(); };
    }

    private static void Satir(TableLayoutPanel t, int satir, string etiket, Control kutu)
    {
        var lbl = Etiket(etiket, 10.5F);
        if (satir == 4) lbl.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Top;
        t.Controls.Add(lbl, 0, satir);
        t.Controls.Add(kutu, 1, satir);
    }

    // Hesaplar güncel bakiyeleriyle listelenir. Tek hesap varsa otomatik seçilir.
    private async Task HesaplariYukleAsync()
    {
        try
        {
            var sonuc = await Servis<TahsilatServisi>().KasaBakiyeleriAsync();
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); Close(); return; }
            if (sonuc.Veri!.Count == 0)
            {
                Hata("Önce bir kasa veya banka hesabı tanımlanmalı (Yönetim → Tanımlar).");
                Close();
                return;
            }

            var secenekler = sonuc.Veri.Select(h => new HesapSecenek(h.Id, $"{h.Ad} ({h.TipAdi}) • Bakiye: {h.Bakiye:N2} TL")).ToList();
            _lkpHesap.Properties.DataSource = secenekler;
            _lkpHesap.Properties.DisplayMember = nameof(HesapSecenek.Ad);
            _lkpHesap.Properties.ValueMember = nameof(HesapSecenek.Id);
            _lkpHesap.Properties.Columns.Clear();
            _lkpHesap.Properties.Columns.Add(new LookUpColumnInfo(nameof(HesapSecenek.Ad), "Hesap"));
            if (secenekler.Count == 1) _lkpHesap.EditValue = secenekler[0].Id;
        }
        catch (Exception ex)
        {
            Hata("Hesaplar yüklenemedi:\n" + ex.GetBaseException().Message);
            Close();
        }
    }

    private async Task KaydetAsync()
    {
        if (_lkpHesap.EditValue is not int hesapId) { Hata("Hesap seçilmeli."); return; }

        _btnKaydet.Enabled = false;
        try
        {
            var sonuc = await Servis<MasrafServisi>().EkleAsync(hesapId, _dtTarih.DateTime.Date, _cmbKategori.Text,
                                                                 _spnTutar.Value, _txtAciklama.Text);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }

            Bilgi(sonuc.Mesaj);
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex)
        {
            Hata("Masraf kaydedilemedi:\n" + ex.GetBaseException().Message);
        }
        finally
        {
            if (!IsDisposed) _btnKaydet.Enabled = true;
        }
    }

    // Hesap seçim listesindeki bir satır.
    public sealed record HesapSecenek(int Id, string Ad);
}
