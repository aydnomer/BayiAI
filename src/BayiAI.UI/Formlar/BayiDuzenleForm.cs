using BayiAI.Business.Servisler;
using BayiAI.Core.Entities;
using BayiAI.Core.Exceptions;
using BayiAI.UI.Altyapi;
using DevExpress.XtraEditors.Controls;

namespace BayiAI.UI.Formlar;

// Bayi ekleme ve düzenleme penceresi. Aynı pencere iki iş görür:
// new Bayi() verilirse "Yeni Bayi", listeden bir bayi verilirse "Bayi Düzenle" olarak açılır.
// Kuralların hepsi (vergi no, e-posta, tekrar eden kod...) BayiServisi'nde; pencere sadece alanları doldurur.
public partial class BayiDuzenleForm : TemelForm
{
    private readonly Bayi _bayi;

    public BayiDuzenleForm(Bayi bayi, IReadOnlyList<Bolge> bolgeler)
    {
        InitializeComponent();
        _bayi = bayi;

        lkpBolge.Properties.DataSource = bolgeler;
        lkpBolge.Properties.DisplayMember = nameof(Bolge.Ad);
        lkpBolge.Properties.ValueMember = nameof(Bolge.Id);
        lkpBolge.Properties.Columns.Add(new LookUpColumnInfo(nameof(Bolge.Ad), "Bölge"));

        AlanlariDoldur(bolgeler);
    }

    private bool YeniMi => _bayi.Id == 0;

    private void AlanlariDoldur(IReadOnlyList<Bolge> bolgeler)
    {
        Text = YeniMi ? "Yeni Bayi" : $"Bayi Düzenle - {_bayi.Unvan}";

        txtKod.Text = _bayi.BayiKodu;
        txtKod.Properties.ReadOnly = !YeniMi;   // Kod sonradan değişmesin: Belgelerde ve raporlarda bu kod geçiyor.
        txtUnvan.Text = _bayi.Unvan;
        txtVergiNo.Text = _bayi.VergiNo;
        txtVergiDairesi.Text = _bayi.VergiDairesi;
        txtYetkili.Text = _bayi.YetkiliAdSoyad;
        txtTelefon.Text = _bayi.Telefon;
        txtEposta.Text = _bayi.Eposta;
        memAdres.Text = _bayi.Adres;
        spnIskonto.Value = _bayi.IskontoOrani;
        spnRisk.Value = _bayi.RiskLimiti;
        chkAktif.Checked = _bayi.AktifMi;

        // Yeni bayide tek bölge varsa onu hazır seç; yoksa kullanıcı seçsin.
        if (_bayi.BolgeId > 0) lkpBolge.EditValue = _bayi.BolgeId;
        else if (bolgeler.Count == 1) lkpBolge.EditValue = bolgeler[0].Id;
    }

    private async void btnKaydet_Click(object sender, EventArgs e)
    {
        // 1) Ekrandaki değerleri bayi nesnesine aktar.
        // İskonto ve risk limiti Bayi sınıfında korunuyor: Geçersizse IsKuraliException fırlatır.
        try
        {
            _bayi.BayiKodu = txtKod.Text;
            _bayi.Unvan = txtUnvan.Text;
            _bayi.VergiNo = txtVergiNo.Text;
            _bayi.VergiDairesi = BosIseNull(txtVergiDairesi.Text);
            _bayi.YetkiliAdSoyad = BosIseNull(txtYetkili.Text);
            _bayi.Telefon = BosIseNull(txtTelefon.Text);
            _bayi.Eposta = BosIseNull(txtEposta.Text);
            _bayi.Adres = BosIseNull(memAdres.Text);
            _bayi.BolgeId = lkpBolge.EditValue is int bolgeId ? bolgeId : 0;
            _bayi.IskontoOrani = spnIskonto.Value;
            _bayi.RiskLimiti = spnRisk.Value;
            _bayi.AktifMi = chkAktif.Checked;
        }
        catch (IsKuraliException ex)
        {
            Hata(ex.Message);
            return;
        }

        // 2) Servise gönder. Hata varsa pencere açık kalır, kullanıcı düzeltip tekrar dener.
        btnKaydet.Enabled = false;
        try
        {
            var sonuc = await Servis<BayiServisi>().KaydetAsync(_bayi);
            if (!sonuc.Basarili)
            {
                Hata(sonuc.Mesaj);
                return;
            }
            DialogResult = DialogResult.OK;   // Pencereyi kapatır, liste yenilenir.
        }
        catch (Exception ex)
        {
            Hata("Bayi kaydedilemedi:\n" + ex.GetBaseException().Message);
        }
        finally
        {
            if (!IsDisposed) btnKaydet.Enabled = true;
        }
    }

    // Boş veya sadece boşluk girilen isteğe bağlı alanlar veritabanına NULL olarak gitsin.
    private static string? BosIseNull(string? metin) =>
        string.IsNullOrWhiteSpace(metin) ? null : metin.Trim();
}
