using BayiAI.Business.Guvenlik;
using DevExpress.XtraEditors;
using Microsoft.Extensions.DependencyInjection;

namespace BayiAI.UI.Altyapi;

// Ana ekranın ortasında açılan ekranların (Bayi listesi, Ürünler...) atası.
// TemelForm'un kontrol (UserControl) karşılığı: Her ekranın kendi kapsamı (scope) ve veritabanı bağlantısı olur.
public class TemelKontrol : XtraUserControl
{
    private IServiceScope? _kapsam;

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
