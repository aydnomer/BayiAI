using BayiAI.Business.Guvenlik;
using BayiAI.Business.Servisler;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.UI.Altyapi;
using DevExpress.XtraEditors.Controls;

namespace BayiAI.UI.Formlar;

// Ürün kartı ekleme ve düzenleme penceresi. new Urun() verilirse "Yeni Ürün" olarak açılır.
// Stok miktarı burada değiştirilemez (sadece gösterilir): Stok, Stok Girişi ve Sayım pencereleriyle değişir.
public partial class UrunDuzenleForm : TemelForm
{
    // Birim listesi. Listede olmayan bir birim de yazılabilir (örn. "Rulo").
    private static readonly string[] Birimler = { "Adet", "Koli", "Paket", "Kasa", "Kg", "Lt", "Metre" };

    private readonly Urun _urun;
    private readonly bool _maliyetGorur;   // Alış fiyatını sadece yönetici ve muhasebe görür
    private readonly bool _sadeceAlis;     // Muhasebe: kartta yalnızca alış fiyatını değiştirebilir

    public UrunDuzenleForm(Urun urun, IReadOnlyList<KategoriSecenek> kategoriler)
    {
        InitializeComponent();
        _urun = urun;
        _maliyetGorur = Servis<OturumBilgisi>().YetkiVarMi(Yetki.KarGoruntule);
        _sadeceAlis = _maliyetGorur && !Servis<OturumBilgisi>().YetkiVarMi(Yetki.UrunDuzenle);
        // Depo yeni ürünün alış fiyatını yazar; kayıtlı üründe satırı görmez.
        if (!_maliyetGorur && !YeniMi) Gorunum.SatiriGizle(this, lblAlis, spnAlis, cmbKdv);

        lkpKategori.Properties.DataSource = kategoriler;
        lkpKategori.Properties.DisplayMember = nameof(KategoriSecenek.Ad);
        lkpKategori.Properties.ValueMember = nameof(KategoriSecenek.Id);
        lkpKategori.Properties.Columns.Add(new LookUpColumnInfo(nameof(KategoriSecenek.Ad), "Kategori"));

        cmbBirim.Properties.Items.AddRange(Birimler);
        // KDV seçenekleri servisteki geçerli oranlardan gelir: Kural tek yerde (UrunServisi) tanımlı.
        foreach (var oran in UrunServisi.GecerliKdvOranlari)
            cmbKdv.Properties.Items.Add(oran);

        AlanlariDoldur(kategoriler);
        if (_sadeceAlis) DigerAlanlariKilitle();
    }

    // Alış fiyatı dışındaki alanlar okunur ama değiştirilemez; imleç doğrudan alış fiyatında açılır.
    private void DigerAlanlariKilitle()
    {
        Text = $"Alış Fiyatı - {_urun.Ad}";
        foreach (var alan in new DevExpress.XtraEditors.BaseEdit[] { txtKod, txtAd, lkpKategori, cmbBirim, spnFiyat, cmbKdv, spnKritik, chkAktif })
        {
            alan.Properties.ReadOnly = true;
            alan.TabStop = false;
            if (alan != chkAktif) alan.BackColor = txtStok.BackColor;
        }
        ActiveControl = spnAlis;
    }

    private bool YeniMi => _urun.Id == 0;

    private void AlanlariDoldur(IReadOnlyList<KategoriSecenek> kategoriler)
    {
        Text = YeniMi ? "Yeni Ürün" : $"Ürün Düzenle - {_urun.Ad}";

        txtKod.Text = _urun.UrunKodu;
        txtAd.Text = _urun.Ad;
        cmbBirim.Text = _urun.Birim;
        spnFiyat.Value = _urun.ListeFiyati;
        if (_maliyetGorur) spnAlis.Value = Math.Round(_urun.AlisFiyati, 2);
        spnAlis.ToolTip = "Ürünün ortalama alış fiyatı, KDV hariç. Stok girişinde alış fiyatı yazılınca kendiliğinden güncellenir.";
        spnKritik.Value = _urun.KritikStok;
        txtStok.Text = YeniMi ? "" : $"{_urun.StokMiktari:N0} {_urun.Birim}";
        chkAktif.Checked = _urun.AktifMi;

        // Veritabanından 20,00 gelebilir; listedeki 20 seçeneğini seç (değer olarak eşitler).
        cmbKdv.EditValue = cmbKdv.Properties.Items.Cast<object>()
            .FirstOrDefault(o => o is decimal d && d == _urun.KdvOrani);

        if (_urun.KategoriId > 0) lkpKategori.EditValue = _urun.KategoriId;
        else if (kategoriler.Count == 1) lkpKategori.EditValue = kategoriler[0].Id;
    }

    private async void btnKaydet_Click(object sender, EventArgs e)
    {
        if (_sadeceAlis) { await AlisFiyatiKaydetAsync(); return; }

        // Ekrandaki değerleri ürün nesnesine aktar. Kontrollerin hepsi UrunServisi'nde.
        _urun.UrunKodu = txtKod.Text;
        _urun.Ad = txtAd.Text;
        _urun.Birim = string.IsNullOrWhiteSpace(cmbBirim.Text) ? "Adet" : cmbBirim.Text.Trim();
        _urun.ListeFiyati = spnFiyat.Value;
        _urun.KdvOrani = cmbKdv.EditValue is decimal kdv ? kdv : -1;   // Seçilmediyse servis "geçersiz KDV" der.
        _urun.KritikStok = (int)spnKritik.Value;
        _urun.KategoriId = lkpKategori.EditValue is int kategoriId ? kategoriId : 0;
        _urun.AktifMi = chkAktif.Checked;

        btnKaydet.Enabled = false;
        try
        {
            // Alış fiyatı sadece kullanıcı değiştirdiyse gönderilir; pencere açıkken yapılan stok girişinin ortalaması ezilmesin.
            decimal? alis = YeniMi || (_maliyetGorur && spnAlis.Value != Math.Round(_urun.AlisFiyati, 2)) ? spnAlis.Value : null;
            var sonuc = await Servis<UrunServisi>().KaydetAsync(_urun, alis);
            if (!sonuc.Basarili)
            {
                Hata(sonuc.Mesaj);
                return;
            }
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex)
        {
            Hata("Ürün kaydedilemedi:\n" + ex.GetBaseException().Message);
        }
        finally
        {
            if (!IsDisposed) btnKaydet.Enabled = true;
        }
    }

    private async Task AlisFiyatiKaydetAsync()
    {
        // Değişiklik yoksa kaydetme: Yuvarlanmış değer gerçek ortalamanın üzerine yazılmasın.
        if (spnAlis.Value > 0 && spnAlis.Value == Math.Round(_urun.AlisFiyati, 2))
        {
            DialogResult = DialogResult.Cancel;
            return;
        }

        btnKaydet.Enabled = false;
        try
        {
            var sonuc = await Servis<UrunServisi>().AlisFiyatiKaydetAsync(_urun.Id, spnAlis.Value);
            if (!sonuc.Basarili)
            {
                Hata(sonuc.Mesaj);
                return;
            }
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex)
        {
            Hata("Alış fiyatı kaydedilemedi:\n" + ex.GetBaseException().Message);
        }
        finally
        {
            if (!IsDisposed) btnKaydet.Enabled = true;
        }
    }
}
