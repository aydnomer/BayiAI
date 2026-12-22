using System.Globalization;
using BayiAI.UI.Altyapi;
using BayiAI.UI.Formlar;
using DevExpress.XtraEditors;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BayiAI.UI;

internal static class Program
{
    // Tüm servislerin "deposu". Formlar ihtiyaç duydukları servisi buradan ister (TemelForm.Servis<T>()).
    // null!: Main başlayınca hemen dolduruluyor, o yüzden "boş kalmayacak" diyoruz.
    public static IServiceProvider Servisler { get; private set; } = null!;

    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

        // Tasarım sistemi: renkler, yazı tipi, DevExpress teması (Altyapi/Tema.cs). Hiçbir pencere açılmadan önce.
        Tema.Uygula();

        // Para ve tarihler Türkçe biçimde görünsün: 1.250,50 ve 01.12.2026
        var tr = new CultureInfo("tr-TR");
        CultureInfo.DefaultThreadCurrentCulture = tr;
        CultureInfo.DefaultThreadCurrentUICulture = tr;
        Thread.CurrentThread.CurrentCulture = tr;
        Thread.CurrentThread.CurrentUICulture = tr;

        // 1) Ayar dosyasını oku (bağlantı dizesi ve yapay zeka anahtarı).
        string ayarDosyasi = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        if (!File.Exists(ayarDosyasi))
        {
            XtraMessageBox.Show(
                "appsettings.json dosyası bulunamadı.\n\n" +
                "BayiAI.UI klasöründeki appsettings.example.json dosyasını kopyalayıp adını appsettings.json yapın, " +
                "sonra programı yeniden derleyin.",
                "Ayar dosyası eksik", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        IConfiguration ayarlar = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .Build();

        // 2) Servisleri kaydet ve depoyu oluştur.
        try
        {
            Servisler = ServisKurulumu.Olustur(ayarlar);
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show("Program başlatılamadı:\n" + ex.GetBaseException().Message,
                "Başlatma hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        // 3) Veritabanı çalışıyor mu? Şifresiz örnek kullanıcılar varsa geçici şifre ver.
        if (!VeritabaniHazirlik.Calistir(Servisler)) return;

        // Yapay zeka servisini şimdiden oluştur: Yerel model (Ollama) arka planda belleğe yüklenmeye başlar.
        Servisler.GetRequiredService<BayiAI.Core.Interfaces.IYapayZekaServisi>();

        // 4) Giriş → Ana ekran döngüsü. Kullanıcı "Çıkış Yap" derse tekrar giriş ekranı açılır.
        while (true)
        {
            using (var giris = new GirisForm())
            {
                // Giriş ekranı kapatıldıysa (Kapat düğmesi) program biter.
                if (giris.ShowDialog() != DialogResult.OK) return;
            }

            var ana = new AnaForm();
            Application.Run(ana);

            // Pencere X ile kapatıldıysa programdan çık. "Çıkış Yap" ile kapatıldıysa döngü başa döner.
            if (!ana.CikisYapildi) return;
        }
    }
}
