using BayiAI.Business.Guvenlik;
using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.Data;
using DevExpress.XtraEditors;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BayiAI.UI.Altyapi;

// Program açılırken bir kez çalışır:
//  1) Veritabanı yoksa oluşturur, eksik migration varsa uygular (Update-Database'in yaptığı iş).
//  2) Hiç kullanıcı yoksa "admin" kullanıcısını oluşturur.
//  3) Örnek veri script'i (02_ornek_veri.sql) kullanıcılara gerçek şifre koymaz ("ORNEK_HASH").
//     Bu kullanıcılara geçici şifre verir; ilk girişte şifrelerini değiştirmeleri istenir.
public static class VeritabaniHazirlik
{
    // Geçici şifre. İlk girişte değiştirmek zorunlu olduğu için kalıcı bir güvenlik açığı oluşturmaz.
    public const string GeciciSifre = "Bayi2026";

    public static bool Calistir(IServiceProvider servisler)
    {
        // CreateScope: Bu iş için ayrı bir veritabanı bağlantısı aç, iş bitince (using) kapat.
        using var kapsam = servisler.CreateScope();
        var db = kapsam.ServiceProvider.GetRequiredService<BayiDbContext>();

        List<Kullanici> kullanicilar;
        try
        {
            // Migrate: Veritabanı yoksa kurar, güncel değilse eksik migration'ları uygular; güncelse hiçbir şey yapmaz.
            db.Database.Migrate();

            // Bu sorgu hem bağlantıyı hem de tabloların varlığını test eder.
            kullanicilar = db.Kullanicilar.ToList();
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(
                "Veritabanına bağlanılamadı veya tablolar bulunamadı.\n\n" +
                "Yapılacaklar:\n" +
                "1) appsettings.json içindeki bağlantı dizesini kontrol edin.\n" +
                "2) Visual Studio → Araçlar → NuGet Paket Yöneticisi → Paket Yöneticisi Konsolu'nda\n" +
                "   Varsayılan proje: BayiAI.Data seçip  Update-Database  komutunu çalıştırın.\n\n" +
                "Teknik ayrıntı: " + ex.GetBaseException().Message,
                "Veritabanı hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }

        var bilgi = new List<string>();

        // 2) Hiç kullanıcı yoksa admin oluştur.
        if (kullanicilar.Count == 0)
        {
            var admin = new Kullanici { AdSoyad = "Sistem Yöneticisi", KullaniciAdi = "admin", Rol = KullaniciRolu.Admin };
            admin.SifreAta(SifreHasher.Hashle(GeciciSifre), sonrakiGiristeDegistirsin: true);
            db.Kullanicilar.Add(admin);
            bilgi.Add("admin");
        }

        // 3) Gerçek hash'i olmayan (PBKDF2$ ile başlamayan) kullanıcılara geçici şifre ver.
        foreach (var k in kullanicilar.Where(k => !k.SifreHash.StartsWith("PBKDF2$")))
        {
            k.SifreAta(SifreHasher.Hashle(GeciciSifre), sonrakiGiristeDegistirsin: true);
            bilgi.Add(k.KullaniciAdi);
        }

        if (bilgi.Count > 0)
        {
            db.SaveChanges();
            XtraMessageBox.Show(
                $"Şu kullanıcılara geçici şifre verildi: {string.Join(", ", bilgi)}\n\n" +
                $"Geçici şifre: {GeciciSifre}\n\n" +
                "İlk girişte yeni şifre belirlemeniz istenecek.",
                "İlk kurulum", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        return true;
    }
}
