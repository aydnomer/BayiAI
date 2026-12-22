using BayiAI.Business.Servisler;
using BayiAI.Core.Enums;
using BayiAI.UI.Altyapi;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using static BayiAI.UI.Altyapi.Gorunum;

namespace BayiAI.UI.Formlar;

// Sipariş ekranı. Üç menü aynı ekranı açar, sadece başlangıç filtresi farklıdır:
//   Siparişler     → bu ayın tüm siparişleri
//   Sipariş Onayı  → onay bekleyenler
//   Sevkiyat       → onaylanmış, sevk bekleyenler
// Butonlar kullanıcının yetkisine göre görünür, seçili siparişin durumuna göre açılır/kapanır
// (örneğin onaylanmamış sipariş sevk edilemez).
public class SiparisKontrol : TemelKontrol
{
    public enum Mod { Siparisler, Onay, Sevkiyat }

    // Durum filtresindeki bir seçenek. Kod 0: Tümü.
    public sealed record DurumSecenek(int Kod, string Ad);

    private readonly Mod _mod;
    private readonly LookUpEdit _lkpDurum = new() { Width = 160 };
    private readonly DateEdit _dtBaslangic;
    private readonly DateEdit _dtBitis = TarihKutusu(DateTime.Today);
    private readonly GridControl _grid;
    private readonly GridView _gv;
    private readonly GridControl _gridKalemler;
    private readonly GridView _gvKalemler;
    private readonly GroupControl _grpKalemler;
    private readonly LabelControl _lblAdet, _lblTutar, _lblOnayBekleyen, _lblSevkBekleyen;

    private readonly SimpleButton _btnYeni, _btnDuzenle, _btnOnayla, _btnIptal, _btnSevk, _btnTeslim, _btnFatura;
    private bool _hazirlaniyor = true;

    public SiparisKontrol(Mod mod)
    {
        _mod = mod;

        // Onay ve sevkiyat işleri geçmişte kalmış olabilir: Son 90 gün. Siparişler ekranı: Bu ay.
        _dtBaslangic = TarihKutusu(mod == Mod.Siparisler
            ? new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1)
            : DateTime.Today.AddDays(-90));

        // --- 1. satır: Başlık ve filtreler
        _lkpDurum.Margin = new Padding(0, 13, 12, 0);
        _lkpDurum.Properties.Appearance.Font = Yazi(10F);
        _lkpDurum.Properties.Appearance.Options.UseFont = true;
        _lkpDurum.Properties.ShowHeader = false;
        _lkpDurum.Properties.DataSource = DurumSecenekleri();
        _lkpDurum.Properties.DisplayMember = nameof(DurumSecenek.Ad);
        _lkpDurum.Properties.ValueMember = nameof(DurumSecenek.Kod);
        _lkpDurum.Properties.Columns.Add(new LookUpColumnInfo(nameof(DurumSecenek.Ad), "Durum"));
        _lkpDurum.EditValue = mod switch
        {
            Mod.Onay => (int)SiparisDurumu.Beklemede,
            Mod.Sevkiyat => (int)SiparisDurumu.Onaylandi,
            _ => 0
        };
        _lkpDurum.EditValueChanged += async (_, _) => { if (!_hazirlaniyor) await YukleAsync(); };

        string baslik = mod switch { Mod.Onay => "Sipariş Onayı", Mod.Sevkiyat => "Sevkiyat", _ => "Siparişler" };
        var filtre = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
        filtre.Controls.AddRange(new Control[]
        {
            Baslik(baslik),
            FiltreEtiketi("Durum"), _lkpDurum,
            FiltreEtiketi("Başlangıç"), _dtBaslangic,
            FiltreEtiketi("Bitiş"), _dtBitis,
            Buton("Listele", async (_, _) => await YukleAsync(), 90),
            Buton("Excel'e aktar", (_, _) => ExcelAktar(this, _grid, "Siparisler"), 120),
        });

        // --- 2. satır: İşlem butonları
        _btnYeni = Buton("Yeni sipariş", async (_, _) => await YeniAsync(), 120);
        _btnDuzenle = Buton("Düzenle", async (_, _) => await DuzenleAsync(), 100);
        _btnOnayla = Buton("Onayla", async (_, _) => await IslemAsync("onay"), 100);
        _btnIptal = Buton("İptal et", async (_, _) => await IslemAsync("iptal"), 100);
        _btnSevk = Buton("Sevk et", async (_, _) => await SevkEtAsync(), 100);
        _btnTeslim = Buton("Teslim edildi", async (_, _) => await IslemAsync("teslim"), 120);
        _btnFatura = Buton("Fatura kes", async (_, _) => await IslemAsync("fatura"), 110);
        var islemler = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty, Padding = new Padding(6, 0, 0, 0) };
        islemler.Controls.AddRange(new Control[] { _btnYeni, _btnDuzenle, _btnOnayla, _btnIptal, _btnSevk, _btnTeslim, _btnFatura });

        // --- Özet kutuları
        var kutular = KutuSatiri(
            Kutu("Listelenen sipariş", out _lblAdet),
            Kutu("Toplam tutar (KDV dahil)", out _lblTutar),
            Kutu("Onay bekleyen", out _lblOnayBekleyen),
            Kutu("Sevk bekleyen", out _lblSevkBekleyen));

        // --- Sipariş listesi
        (_grid, _gv) = Tablo(altToplam: true, aramaKutusu: true);
        Sutun(_gv, nameof(SiparisListeSatiri.SiparisNo), "Sipariş No");
        Sutun(_gv, nameof(SiparisListeSatiri.Tarih), "Tarih", "dd.MM.yyyy HH:mm", tarihMi: true);
        Sutun(_gv, nameof(SiparisListeSatiri.Bayi), "Bayi");
        // Sevkiyatta tutar ayrıntısı yerine malın kimde olduğu önemli.
        if (mod == Mod.Sevkiyat)
        {
            Sutun(_gv, nameof(SiparisListeSatiri.YolaCikaran), "Yola çıkaran");
            Sutun(_gv, nameof(SiparisListeSatiri.Goturen), "Malı götüren");
            Sutun(_gv, nameof(SiparisListeSatiri.TeslimEden), "Teslimi kaydeden");
        }
        else
        {
            Sutun(_gv, nameof(SiparisListeSatiri.IskontoTutari), "İskonto (TL)", "N2");
            Sutun(_gv, nameof(SiparisListeSatiri.KdvTutari), "KDV (TL)", "N2");
        }
        Sutun(_gv, nameof(SiparisListeSatiri.GenelToplam), "Genel toplam (TL)", "N2", toplam: true);
        Sutun(_gv, nameof(SiparisListeSatiri.DurumAdi), "Durum");
        if (mod != Mod.Sevkiyat)
        {
            Sutun(_gv, nameof(SiparisListeSatiri.FaturaNo), "Fatura No");
            Sutun(_gv, nameof(SiparisListeSatiri.Aciklama), "Açıklama");
        }
        _gv.Columns[nameof(SiparisListeSatiri.Bayi)].Width = mod == Mod.Sevkiyat ? 130 : 220;
        _gv.FocusedRowChanged += async (_, _) => { ButonlariAyarla(); await KalemleriYukleAsync(); };
        // İptal edilen sipariş gri, onay bekleyen kalın.
        _gv.RowStyle += (_, e) =>
        {
            if (_gv.GetRow(e.RowHandle) is not SiparisListeSatiri s) return;
            if (s.Durum == SiparisDurumu.Iptal)
            {
                e.Appearance.ForeColor = Tema.YardimciYazi;
                e.Appearance.Options.UseForeColor = true;
            }
            else if (s.Durum == SiparisDurumu.Beklemede)
            {
                e.Appearance.Font = Yazi(10F, FontStyle.Bold);
                e.Appearance.Options.UseFont = true;
            }
        };

        // --- Seçili siparişin kalemleri
        (_gridKalemler, _gvKalemler) = Tablo(altToplam: true);
        Sutun(_gvKalemler, nameof(SiparisKalemSatiri.UrunKodu), "Kod");
        Sutun(_gvKalemler, nameof(SiparisKalemSatiri.UrunAd), "Ürün");
        Sutun(_gvKalemler, nameof(SiparisKalemSatiri.Miktar), "Miktar", "N0", toplam: true);
        Sutun(_gvKalemler, nameof(SiparisKalemSatiri.BirimFiyat), "Birim fiyat (TL)", "N2");
        Sutun(_gvKalemler, nameof(SiparisKalemSatiri.OzelFiyatli), "Özel fiyat");
        Sutun(_gvKalemler, nameof(SiparisKalemSatiri.IskontoOrani), "İskonto %", "N2");
        Sutun(_gvKalemler, nameof(SiparisKalemSatiri.Tutar), "Tutar (TL)", "N2", toplam: true);
        Sutun(_gvKalemler, nameof(SiparisKalemSatiri.KdvOrani), "KDV %", "N0");
        Sutun(_gvKalemler, nameof(SiparisKalemSatiri.KdvTutari), "KDV (TL)", "N2", toplam: true);
        Sutun(_gvKalemler, nameof(SiparisKalemSatiri.SatirToplam), "Toplam (TL)", "N2", toplam: true);
        _gvKalemler.Columns[nameof(SiparisKalemSatiri.UrunAd)].Width = 220;
        _grpKalemler = Grup("Sipariş kalemleri", _gridKalemler);

        // --- Yerleşim
        var yerlesim = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Padding = new Padding(18, 6, 18, 12) };
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 110));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Percent, 58F));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Percent, 42F));
        yerlesim.Controls.Add(filtre, 0, 0);
        yerlesim.Controls.Add(islemler, 0, 1);
        yerlesim.Controls.Add(kutular, 0, 2);
        yerlesim.Controls.Add(Grup("Sipariş listesi", _grid), 0, 3);
        yerlesim.Controls.Add(_grpKalemler, 0, 4);
        Controls.Add(yerlesim);

        Load += async (_, _) =>
        {
            if (DesignMode) return;
            YetkileriUygula();
            _hazirlaniyor = false;
            await YukleAsync();
        };
    }

    private static List<DurumSecenek> DurumSecenekleri()
    {
        var liste = new List<DurumSecenek> { new(0, "Tümü") };
        liste.AddRange(Enum.GetValues<SiparisDurumu>().Select(d => new DurumSecenek((int)d, SiparisServisi.DurumAdi(d))));
        return liste;
    }

    // Yetkisi olmayan butonu hiç görmez.
    private void YetkileriUygula()
    {
        _btnYeni.Visible = _btnDuzenle.Visible = Oturum.YetkiVarMi(Yetki.SiparisGir);
        _btnOnayla.Visible = _btnIptal.Visible = Oturum.YetkiVarMi(Yetki.SiparisOnayla);
        _btnSevk.Visible = _btnTeslim.Visible = Oturum.YetkiVarMi(Yetki.Sevkiyat);
        _btnFatura.Visible = Oturum.YetkiVarMi(Yetki.Fatura);
        ButonlariAyarla();
    }

    // Seçili siparişin durumuna göre hangi işlem yapılabilir?
    private void ButonlariAyarla()
    {
        var s = Secili();
        _btnDuzenle.Enabled = s?.Durum == SiparisDurumu.Beklemede;
        _btnOnayla.Enabled = s?.Durum == SiparisDurumu.Beklemede;
        _btnIptal.Enabled = s?.Durum is SiparisDurumu.Beklemede or SiparisDurumu.Onaylandi;
        _btnSevk.Enabled = s?.Durum == SiparisDurumu.Onaylandi;
        _btnTeslim.Enabled = s?.Durum == SiparisDurumu.SevkEdildi;
        _btnFatura.Enabled = s is { FaturaNo: null, Durum: SiparisDurumu.SevkEdildi or SiparisDurumu.TeslimEdildi };
    }

    private SiparisListeSatiri? Secili() => _gv.GetFocusedRow() as SiparisListeSatiri;

    private async Task YukleAsync(int? odakId = null)
    {
        DateTime bas = _dtBaslangic.DateTime.Date, bit = _dtBitis.DateTime.Date;
        if (bit < bas) { Hata("Bitiş tarihi başlangıçtan önce olamaz."); return; }
        odakId ??= Secili()?.Id;

        try
        {
            KapsamiYenile();
            SiparisDurumu? durum = _lkpDurum.EditValue is int kod && kod > 0 ? (SiparisDurumu)kod : null;
            var sonuc = await Servis<SiparisServisi>().ListeSatirlariAsync(durum, bas, bit);
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            var liste = sonuc.Veri!;

            _grid.DataSource = liste;
            var gecerli = liste.Where(x => x.Durum != SiparisDurumu.Iptal).ToList();
            _lblAdet.Text = liste.Count.ToString("N0");
            _lblTutar.Text = $"{gecerli.Sum(x => x.GenelToplam):N2} TL";
            _lblOnayBekleyen.Text = liste.Count(x => x.Durum == SiparisDurumu.Beklemede).ToString("N0");
            _lblSevkBekleyen.Text = liste.Count(x => x.Durum == SiparisDurumu.Onaylandi).ToString("N0");

            SatiraOdaklan(odakId);
            ButonlariAyarla();
            await KalemleriYukleAsync();
        }
        catch (Exception ex)
        {
            Hata("Siparişler yüklenemedi:\n" + ex.GetBaseException().Message);
        }
    }

    private void SatiraOdaklan(int? id)
    {
        if (id is null) return;
        for (int i = 0; i < _gv.DataRowCount; i++)
        {
            if (_gv.GetRow(i) is SiparisListeSatiri s && s.Id == id)
            {
                _gv.FocusedRowHandle = i;
                return;
            }
        }
    }

    private async Task KalemleriYukleAsync()
    {
        if (Secili() is not SiparisListeSatiri s)
        {
            _gridKalemler.DataSource = null;
            _grpKalemler.Text = "Sipariş kalemleri";
            return;
        }
        try
        {
            var sonuc = await AyriBaglantiyla((SiparisServisi x) => x.KalemleriAsync(s.Id));
            if (IsDisposed || Secili()?.Id != s.Id) return;   // Beklerken başka satıra geçildi: Eski cevabı gösterme
            if (!sonuc.Basarili) { Hata(sonuc.Mesaj); return; }
            _gridKalemler.DataSource = sonuc.Veri;
            _grpKalemler.Text = s.SevkTarihi is null ? $"Sipariş kalemleri: {s.SiparisNo} • {s.Bayi}" : $"{s.SiparisNo}{SevkBilgisi(s)}";
        }
        catch (Exception ex)
        {
            Hata("Sipariş kalemleri yüklenemedi:\n" + ex.GetBaseException().Message);
        }
    }

    // Seçili sipariş sevk edildiyse: Kim, ne zaman yola çıkardı, kim götürdü, teslimi kim kaydetti?
    private static string SevkBilgisi(SiparisListeSatiri s)
    {
        if (s.SevkTarihi is not DateTime sevk) return "";
        string metin = $" • Yola çıkaran: {s.YolaCikaran ?? "-"} ({sevk:dd.MM.yyyy})";
        if (s.Goturen is not null) metin += $" • Götüren: {s.Goturen}";
        if (s.TeslimTarihi is DateTime teslim) metin += $" • Teslimi kaydeden: {s.TeslimEden ?? "-"} ({teslim:dd.MM.yyyy})";
        return metin;
    }

    private async Task YeniAsync()
    {
        using var form = new SiparisForm();
        if (form.ShowDialog(FindForm()) == DialogResult.OK) await YukleAsync(form.KaydedilenId);
    }

    private async Task DuzenleAsync()
    {
        if (Secili() is not SiparisListeSatiri s) { Bilgi("Önce listeden bir sipariş seçin."); return; }
        using var form = new SiparisForm(s);
        if (form.ShowDialog(FindForm()) == DialogResult.OK) await YukleAsync(s.Id);
    }

    private async Task SevkEtAsync()
    {
        if (Secili() is not SiparisListeSatiri s) { Bilgi("Önce listeden bir sipariş seçin."); return; }
        using var form = new SevkForm(s.Id, s.SiparisNo, s.Bayi);
        if (form.ShowDialog(FindForm()) == DialogResult.OK) await YukleAsync(s.Id);
    }

    // Onay, iptal, teslim ve fatura: Hepsi "emin misin? → servis → mesaj → yenile" akışında.
    private async Task IslemAsync(string islem)
    {
        if (Secili() is not SiparisListeSatiri s) { Bilgi("Önce listeden bir sipariş seçin."); return; }

        string soru = islem switch
        {
            "onay" => $"{s.SiparisNo} ({s.Bayi}, {s.GenelToplam:N2} TL) onaylansın mı?\nStok ve risk limiti tekrar kontrol edilir.",
            "iptal" => $"{s.SiparisNo} iptal edilsin mi? Bu işlem geri alınamaz.",
            "teslim" => $"{s.SiparisNo} bayiye teslim edildi olarak işaretlensin mi?",
            "fatura" => $"{s.SiparisNo} için {s.GenelToplam:N2} TL fatura kesilsin mi?\nTutar bayinin carisine borç olarak yazılır.",
            _ => ""
        };
        if (!Onayla(soru)) return;

        try
        {
            KapsamiYenile();
            var (basarili, mesaj) = islem switch
            {
                "onay" => Sonuc(await Servis<SiparisServisi>().OnaylaAsync(s.Id)),
                "iptal" => Sonuc(await Servis<SiparisServisi>().IptalEtAsync(s.Id)),
                "teslim" => Sonuc(await Servis<SevkiyatServisi>().TeslimEtAsync(s.Id)),
                "fatura" => Sonuc(await Servis<FaturaServisi>().KesAsync(s.Id)),
                _ => (false, "Bilinmeyen işlem.")
            };
            if (!basarili) { Hata(mesaj); return; }
            Bilgi(mesaj);
            await YukleAsync(s.Id);
        }
        catch (Exception ex)
        {
            Hata("İşlem yapılamadı:\n" + ex.GetBaseException().Message);
        }
    }

    private static (bool, string) Sonuc<T>(BayiAI.Core.IslemSonucu<T> s) => (s.Basarili, s.Mesaj);
}
