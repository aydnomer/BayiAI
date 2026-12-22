using BayiAI.Business.Guvenlik;
using DevExpress.XtraEditors;
using Microsoft.Extensions.DependencyInjection;

namespace BayiAI.UI.Altyapi;

// Ana ekranın ortasında açılan ekranların (Bayi listesi, Ürünler...) atası.
// TemelForm'un kontrol (UserControl) karşılığı: Her ekranın kendi kapsamı (scope) ve veritabanı bağlantısı olur.
public class TemelKontrol : XtraUserControl
{
    private IServiceScope? _kapsam;

    // EKRAN ÖLÇEĞİ (DPI): Kodla kurulan ekranlarda ölçüleri %100 ekrana göre yazıyoruz (ör. buton 34 piksel).
    // Bu ekranlar ana pencereye SONRADAN (menüye tıklanınca) eklendiği için Windows'un otomatik ölçeklemesi
    // onlara uygulanmıyordu: %150-%200 ölçekte yazılar büyüyor, kutular büyümüyor, yazılar kesiliyordu.
    // Çözüm: Ekran yüklenirken bir kez tüm ölçüleri (boyut, boşluk, tablo satırları) gerçek ölçeğe göre büyütüyoruz.
    // Tüm ekranların zemini: Göz yormayan buz grisi. Beyaz kartlar bu zeminde öne çıkar.
    public TemelKontrol()
    {
        Appearance.BackColor = Tema.Zemin;
        Appearance.Options.UseBackColor = true;
    }

    protected override void OnLoad(EventArgs e)
    {
        Olcekleme.KodlaKurulanaUygula(this);
        base.OnLoad(e);
        // Ekranın Load olayında kurulan parçalar da dahil: Düğme renkleri ve tablo stili (Designer ekranları dahil).
        if (DesignMode) return;
        Gorunum.Guzellestir(this);
        Gorunum.CubuklariSarmala(this);
    }

    // Giriş yapan kullanıcı. Program boyunca tek (Singleton), doğrudan ana depodan alınır.
    protected OturumBilgisi Oturum => Program.Servisler.GetRequiredService<OturumBilgisi>();

    // Kullanımı: var bayiler = Servis<BayiServisi>();
    protected T Servis<T>() where T : notnull
    {
        _kapsam ??= Program.Servisler.CreateScope();
        return _kapsam.ServiceProvider.GetRequiredService<T>();
    }

    // Eski bağlantıyı kapatıp bir sonraki Servis<T>() çağrısında yenisini açar.
    // Listeyi her yenilediğimizde çağırıyoruz: Böylece başka pencerede yapılan değişiklikler de taze okunur.
    protected void KapsamiYenile()
    {
        _kapsam?.Dispose();
        _kapsam = null;
    }

    // Tek seferlik okuma için ayrı bağlantı. Satır seçimi gibi peş peşe gelen olaylarda kullanılır:
    // Aynı bağlantı (DbContext) aynı anda iki sorgu çalıştıramaz, hızlı satır değiştirmede hata verirdi.
    protected static async Task<TSonuc> AyriBaglantiyla<TServis, TSonuc>(Func<TServis, Task<TSonuc>> oku) where TServis : notnull
    {
        using var kapsam = Program.Servisler.CreateScope();
        return await oku(kapsam.ServiceProvider.GetRequiredService<TServis>());
    }

    // Ekran kapanınca (ana ekranda başka menüye geçilince) bağlantıyı kapat.
    protected override void Dispose(bool disposing)
    {
        if (disposing) KapsamiYenile();
        base.Dispose(disposing);
    }

    // Ortak mesaj kutuları. FindForm(): Bu kontrolün içinde durduğu formu (AnaForm) bulur.
    protected void Hata(string mesaj) =>
        XtraMessageBox.Show(FindForm(), mesaj, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Warning);

    protected void Bilgi(string mesaj) =>
        XtraMessageBox.Show(FindForm(), mesaj, "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);

    protected bool Onayla(string soru) =>
        XtraMessageBox.Show(FindForm(), soru, "Onay", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
}
