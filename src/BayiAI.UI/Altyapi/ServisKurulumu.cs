using BayiAI.Business.Guvenlik;
using BayiAI.Business.Servisler;
using BayiAI.Business.YapayZeka;
using BayiAI.Core.Interfaces;
using BayiAI.Data;
using BayiAI.Data.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace BayiAI.UI.Altyapi;

// DEPENDENCY INJECTION (Bağımlılık Enjeksiyonu) kurulumu.
// Her sınıfın neye ihtiyaç duyduğunu (constructor parametreleri) .NET'in kendisi çözer.
// Örnek: "BayiServisi lazım" deriz → .NET önce Repository<Bayi>, NumaraServisi, OturumBilgisi... üretir, sonra BayiServisi'ni verir.
// Böylece hiçbir formda "new BayiServisi(new Repository<Bayi>(new BayiDbContext(...)), ...)" gibi uzun zincirler yazmayız.
//
// Ömür (lifetime) türleri:
//   Singleton: Program boyunca TEK nesne (oturum bilgisi, saat, yapay zeka bağlantısı).
//   Scoped:    Her form için ayrı nesne. Bir formun tüm servisleri AYNI veritabanı bağlantısını paylaşır,
//              böylece tek KaydetAsync ile hepsi birlikte kaydedilir (transaction).
public static class ServisKurulumu
{
    public static IServiceProvider Olustur(IConfiguration ayarlar)
    {
        var s = new ServiceCollection();

        // ---------- Ortak (Singleton) ----------
        s.AddSingleton(ayarlar);
        s.AddSingleton<OturumBilgisi>();          // Giriş yapan kullanıcı: program boyunca tek
        s.AddSingleton(TimeProvider.System);      // Gerçek saat (testlerde sahte saat kullanıyorduk)

        // Yapay zeka: Gemini. Anahtar ve model appsettings.json'dan gelir.
        s.AddSingleton<IYapayZekaServisi>(_ => new GeminiServisi(
            new HttpClient { Timeout = TimeSpan.FromSeconds(60) },
            ayarlar["YapayZeka:ApiAnahtari"] ?? "",
            ayarlar["YapayZeka:Model"] ?? "gemini-2.5-flash"));

        // ---------- Veritabanı (Scoped) ----------
        string baglanti = ayarlar.GetConnectionString("BayiAI")
            ?? throw new InvalidOperationException("appsettings.json içinde ConnectionStrings:BayiAI bulunamadı.");
        s.AddDbContext<BayiDbContext>(o => o.UseSqlServer(baglanti));

        // typeof(IRepository<>): "Hangi T istenirse istensin Repository<T> ver" (generic kayıt).
        s.AddScoped(typeof(IRepository<>), typeof(Repository<>));
        s.AddScoped<ISiparisRepository, SiparisRepository>();

        // ---------- Servisler (Scoped) ----------
        s.AddScoped<IslemLogServisi>();
        s.AddScoped<NumaraServisi>();
        s.AddScoped<GirisServisi>();
        s.AddScoped<KullaniciServisi>();
        s.AddScoped<AyarServisi>();
        s.AddScoped<TanimServisi>();
        s.AddScoped<BayiServisi>();
        s.AddScoped<UrunServisi>();
        s.AddScoped<SiparisServisi>();
        s.AddScoped<SevkiyatServisi>();
        s.AddScoped<FaturaServisi>();
        s.AddScoped<TahsilatServisi>();
        s.AddScoped<CariServisi>();
        s.AddScoped<RaporServisi>();
        s.AddScoped<MasrafServisi>();
        s.AddScoped<OzelFiyatServisi>();
        s.AddScoped<TopluYuklemeServisi>();
        s.AddScoped<YapayZekaAsistani>();

        // ValidateOnBuild: Eksik kayıt varsa program açılırken hemen hata versin, ekran açılınca değil.
        return s.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }
}
