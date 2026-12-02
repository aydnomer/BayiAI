using BayiAI.Business.Servisler;
using BayiAI.Core.Enums;
using BayiAI.UI.Altyapi;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using static BayiAI.UI.Altyapi.Gorunum;

namespace BayiAI.UI.Formlar;

// Yeni tahsilat penceresi: Bayi seçilir, güncel borcu görünür, para hangi hesaba hangi yolla girdi yazılır.
// Kaydedince bayinin carisine alacak yazılır ve seçilen hesabın bakiyesi artar (kurallar serviste).
public class TahsilatForm : TemelForm
{
    private readonly LookUpEdit _lkpBayi = new();
    private readonly LookUpEdit _lkpHesap = new();
    private readonly LookUpEdit _lkpOdemeTipi = new();
    private readonly SpinEdit _spnTutar = new();
    private readonly MemoEdit _txtAciklama = new();
    private readonly LabelControl _lblBakiye;
    private readonly SimpleButton _btnKaydet, _btnTamami;
    private Dictionary<int, decimal> _bakiyeler = new();
    private readonly int? _baslangicBayiId;

    // bayiId verilirse (ör. Cari ekranından açılınca) o bayi seçili gelir.
    public TahsilatForm(int? bayiId = null)
    {
        _baslangicBayiId = bayiId;

        Text = "Yeni Tahsilat";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = false;
        ClientSize = new Size(560, 440);
        Font = Yazi(10F);

        _lkpBayi.Properties.NullText = "Bayi seçin";
        _lkpBayi.Properties.SearchMode = SearchMode.AutoFilter;
        _lkpBayi.Properties.ShowHeader = false;
        _lkpBayi.EditValueChanged += (_, _) => BakiyeGoster();

        _lkpHesap.Properties.NullText = "Hesap seçin";
        _lkpHesap.Properties.ShowHeader = false;

        // Ödeme tipleri sabit listeden gelir; ekranda Türkçe adı görünür.
        var tipler = Enum.GetValues<OdemeTipi>().Select(t => new Secenek((int)t, TahsilatServisi.OdemeTipiAdi(t))).ToList();
        Doldur(_lkpOdemeTipi, tipler);
        _lkpOdemeTipi.EditValue = (int)OdemeTipi.Nakit;

        _spnTutar.Properties.MinValue = 0;
        _spnTutar.Properties.MaxValue = 100_000_000;
        _spnTutar.Properties.Increment = 100;
        _spnTutar.Properties.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
        _spnTutar.Properties.DisplayFormat.FormatString = "N2";
        _spnTutar.Properties.EditFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
        _spnTutar.Properties.EditFormat.FormatString = "N2";

        _txtAciklama.Properties.MaxLength = 300;
        _txtAciklama.Properties.NullValuePrompt = "Örnek: Kasım ayı ödemesi, çek no 123456";

        foreach (var e in new BaseEdit[] { _lkpBayi, _lkpHesap, _lkpOdemeTipi, _spnTutar, _txtAciklama })
        {
            e.Dock = DockStyle.Fill;
            e.Margin = new Padding(0, 6, 0, 6);
            e.Properties.Appearance.Font = Yazi(10.5F);
            e.Properties.Appearance.Options.UseFont = true;
        }

        _lblBakiye = Etiket("", 10F, FontStyle.Bold, SonukYazi);

        // Tutar kutusu + "Borcun tamamı" butonu yan yana.
        _btnTamami = Buton("Borcun tamamı", (_, _) => TamaminiYaz(), 130);
        _btnTamami.Enabled = false;
        var tutarSatiri = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        tutarSatiri.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        tutarSatiri.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 140));
        tutarSatiri.Controls.Add(_spnTutar, 0, 0);
        _btnTamami.Margin = new Padding(8, 4, 0, 4);
        tutarSatiri.Controls.Add(_btnTamami, 1, 0);

        var alanlar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 6, Padding = new Padding(20, 16, 20, 0) };
        alanlar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        alanlar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        alanlar.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        alanlar.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        for (int i = 0; i < 3; i++) alanlar.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        alanlar.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        Satir(alanlar, 0, "Bayi *", _lkpBayi);
        alanlar.Controls.Add(_lblBakiye, 1, 1);
        Satir(alanlar, 2, "Hesap *", _lkpHesap);
        Satir(alanlar, 3, "Ödeme tipi *", _lkpOdemeTipi);
        Satir(alanlar, 4, "Tutar (TL) *", tutarSatiri);
        Satir(alanlar, 5, "Açıklama", _txtAciklama);

        _btnKaydet = Buton("Kaydet", async (_, _) => await KaydetAsync(), 110);
        var btnVazgec = Buton("Vazgeç", (_, _) => Close(), 110);
        btnVazgec.DialogResult = DialogResult.Cancel;
        var alt = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 60, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(0, 4, 12, 0) };
        alt.Controls.AddRange(new Control[] { btnVazgec, _btnKaydet });

        Controls.Add(alanlar);
        Controls.Add(alt);
        AcceptButton = _btnKaydet;
        CancelButton = btnVazgec;

        Load += async (_, _) => { if (!DesignMode) await YukleAsync(); };
    }

    private static void Satir(TableLayoutPanel t, int satir, string etiket, Control kutu)
    {
        var lbl = Etiket(etiket, 10.5F);
        if (satir == 5) lbl.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Top;
        t.Controls.Add(lbl, 0, satir);
        t.Controls.Add(kutu, 1, satir);
    }

    private static void Doldur(LookUpEdit lkp, List<Secenek> secenekler)
    {
        lkp.Properties.DataSource = secenekler;
        lkp.Properties.DisplayMember = nameof(Secenek.Ad);
        lkp.Properties.ValueMember = nameof(Secenek.Id);
        lkp.Properties.Columns.Clear();
        lkp.Properties.Columns.Add(new LookUpColumnInfo(nameof(Secenek.Ad), "Ad"));
    }

    // Bayiler, hesaplar ve bakiyeler yüklenir. Bakiye okunamazsa (yetki yoksa) form yine çalışır.
    private async Task YukleAsync()
    {
        try
        {
            var bayiSonuc = await Servis<BayiServisi>().ListeleAsync();
            if (!bayiSonuc.Basarili) { Hata(bayiSonuc.Mesaj); Close(); return; }
            var hesapSonuc = await Servis<TahsilatServisi>().KasaBakiyeleriAsync();
            if (!hesapSonuc.Basarili) { Hata(hesapSonuc.Mesaj); Close(); return; }
            if (hesapSonuc.Veri!.Count == 0)
            {
                Hata("Önce bir kasa veya banka hesabı tanımlanmalı (Yönetim → Tanımlar).");
                Close();
                return;
            }

            var bakiyeSonuc = await Servis<CariServisi>().TumBakiyelerAsync();
            if (bakiyeSonuc.Basarili) _bakiyeler = bakiyeSonuc.Veri!;

            Doldur(_lkpBayi, bayiSonuc.Veri!.Where(b => b.AktifMi)
                                             .OrderBy(b => b.Unvan)
                                             .Select(b => new Secenek(b.Id, $"{b.Unvan} ({b.BayiKodu})"))
                                             .ToList());
            var hesaplar = hesapSonuc.Veri.Select(h => new Secenek(h.Id, $"{h.Ad} ({h.TipAdi})")).ToList();
            Doldur(_lkpHesap, hesaplar);
            if (hesaplar.Count == 1) _lkpHesap.EditValue = hesaplar[0].Id;

            if (_baslangicBayiId is int id) _lkpBayi.EditValue = id;
        }
        catch (Exception ex)
        {
            Hata("Tahsilat bilgileri yüklenemedi:\n" + ex.GetBaseException().Message);
            Close();
        }
    }

    // Seçilen bayinin güncel borcu. Artı = bize borçlu, eksi = avansı var.
    private void BakiyeGoster()
    {
        if (_lkpBayi.EditValue is not int bayiId) { _lblBakiye.Text = ""; _btnTamami.Enabled = false; return; }
        if (!_bakiyeler.TryGetValue(bayiId, out var bakiye)) bakiye = 0;

        if (bakiye > 0)
        {
            _lblBakiye.Text = $"Güncel borcu: {bakiye:N2} TL";
            _lblBakiye.ForeColor = Kirmizi;
        }
        else
        {
            _lblBakiye.Text = bakiye < 0 ? $"Borcu yok, avansı: {-bakiye:N2} TL" : "Borcu yok.";
            _lblBakiye.ForeColor = Yesil;
        }
        _btnTamami.Enabled = bakiye > 0;
    }

    private void TamaminiYaz()
    {
        if (_lkpBayi.EditValue is int bayiId && _bakiyeler.TryGetValue(bayiId, out var bakiye) && bakiye > 0)
            _spnTutar.Value = bakiye;
    }

    private async Task KaydetAsync()
    {
        if (_lkpBayi.EditValue is not int bayiId) { Hata("Bayi seçilmeli."); return; }
        if (_lkpHesap.EditValue is not int hesapId) { Hata("Hesap seçilmeli."); return; }
        if (_lkpOdemeTipi.EditValue is not int tip) { Hata("Ödeme tipi seçilmeli."); return; }

        _btnKaydet.Enabled = false;
        try
        {
            string? aciklama = string.IsNullOrWhiteSpace(_txtAciklama.Text) ? null : _txtAciklama.Text.Trim();
            var sonuc = await Servis<TahsilatServisi>().AlAsync(bayiId, hesapId, _spnTutar.Value, (OdemeTipi)tip, aciklama);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }

            Bilgi(sonuc.Mesaj);
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex)
        {
            Hata("Tahsilat kaydedilemedi:\n" + ex.GetBaseException().Message);
        }
        finally
        {
            if (!IsDisposed) _btnKaydet.Enabled = true;
        }
    }

    // Açılır listelerdeki bir satır.
    public sealed record Secenek(int Id, string Ad);
}
