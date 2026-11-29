using System.Linq.Expressions;
using BayiAI.Core.Entities;
using BayiAI.Core.Interfaces;

namespace BayiAI.Tests;

// SAHTE REPOSITORY: Gerçek veritabanı yerine bellekteki bir List<T> kullanır.
// Servislerimiz sadece IRepository arayüzünü tanıdığı için gerçeğinin yerine bunu verebiliyoruz.
// "Arayüze göre programlama" ve "bağımlılık enjeksiyonu"nun faydası tam olarak bu:
// Test hızlı çalışır, veritabanına dokunmaz, her seferinde temiz başlar.
public class SahteRepository<T> : IRepository<T> where T : BaseEntity
{
    // Veritabanı tablosu yerine geçen liste.
    public List<T> Kayitlar { get; } = new();

    // KaydetAsync kaç kez çağrıldı? (Gerekirse testte kontrol etmek için.)
    public int KaydetSayisi { get; private set; }

    // Task.FromResult: Async metot gibi davranan ama hemen sonuç veren görev.
    // Gerçek veritabanında silinmiş (SilindiMi = true) kayıtlar sorgulara gelmez (DbContext'teki global filtre).
    // Sahte depoda da aynısını yapıyoruz: Sorgular sadece silinmemiş kayıtlara bakar.
    private IEnumerable<T> Aktifler => Kayitlar.Where(x => !x.SilindiMi);

    public Task<T?> GetirAsync(int id) => Task.FromResult(Aktifler.FirstOrDefault(x => x.Id == id));

    // filtre.Compile(): Expression'ı (SQL'e çevrilecek ifade) normal C# fonksiyonuna çevirir, listede çalıştırabilelim diye.
    public Task<List<T>> ListeleAsync(Expression<Func<T, bool>>? filtre = null) =>
        Task.FromResult(filtre is null ? Aktifler.ToList() : Aktifler.Where(filtre.Compile()).ToList());

    public Task<T?> BulAsync(Expression<Func<T, bool>> filtre) =>
        Task.FromResult(Aktifler.FirstOrDefault(filtre.Compile()));

    public Task<bool> VarMiAsync(Expression<Func<T, bool>> filtre) =>
        Task.FromResult(Aktifler.Any(filtre.Compile()));

    public Task EkleAsync(T entity)
    {
        // Gerçek veritabanı yeni kayda otomatik Id verir (IDENTITY). Sahte depoda bunu biz taklit ediyoruz:
        // Id'si 0 olan kayda "en büyük Id + 1" veriyoruz.
        if (entity.Id == 0)
            TestYardimci.IdVer(entity, Kayitlar.Count == 0 ? 1 : Kayitlar.Max(x => x.Id) + 1);
        Kayitlar.Add(entity);
        return Task.CompletedTask;   // "İş bitti" anlamında boş görev
    }

    // Bellekteki nesne zaten güncel, yapacak bir şey yok.
    public void Guncelle(T entity) { }

    public void Sil(T entity) => entity.Sil();

    public Task<int> KaydetAsync()
    {
        KaydetSayisi++;
        return Task.FromResult(1);
    }
}

// SAHTE SAAT: Testte zamanı biz kontrol ederiz. "15 dakika bekle" testini gerçekten
// 15 dakika beklemeden, saati ileri alarak yaparız.
// : TimeProvider → .NET'in saat sınıfından miras alır, metotlarını ezer (override).
public class SabitSaat : TimeProvider
{
    private DateTimeOffset _simdi;

    // Başlangıç zamanını biz veririz.
    // SpecifyKind(..., Unspecified): DateTime.Today / DateTime.Now "yerel saat" (Local) işaretli gelir.
    // Local işaretli bir tarihe +00:00 dilimi verilirse .NET hata fırlatır (Türkiye +03:00).
    // İşareti kaldırınca tarih "olduğu gibi" kabul edilir, hata olmaz.
    public SabitSaat(DateTime baslangic) =>
        _simdi = new DateTimeOffset(DateTime.SpecifyKind(baslangic, DateTimeKind.Unspecified), TimeSpan.Zero);

    // override: Üst sınıftaki metodu kendi versiyonumuzla değiştiriyoruz. Her zaman bizim saatimizi döndür.
    public override DateTimeOffset GetUtcNow() => _simdi;
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    // Saati ileri al.
    public void Ilerlet(TimeSpan sure) => _simdi = _simdi.Add(sure);
}

// SAHTE SİPARİŞ DEPOSU: SahteRepository<Siparis>'in her şeyini miras alır,
// üstüne ISiparisRepository'nin istediği KalemleriyleGetirAsync metodunu ekler.
public class SahteSiparisRepository : SahteRepository<Siparis>, ISiparisRepository
{
    // Gerçek depo bayiyi Include ile JOIN yaparak getirir. Sahtede bayiyi bayi listesinden biz buluruz.
    private readonly SahteRepository<Bayi> _bayiler;

    public SahteSiparisRepository(SahteRepository<Bayi> bayiler) => _bayiler = bayiler;

    public Task<Siparis?> KalemleriyleGetirAsync(int siparisId)
    {
        var siparis = Kayitlar.FirstOrDefault(x => x.Id == siparisId);
        // Sipariş bulunduysa Bayi alanını doldur. Kalemlerin Urun alanı zaten KalemEkle sırasında dolduruldu.
        if (siparis != null)
            siparis.Bayi = _bayiler.Kayitlar.FirstOrDefault(b => b.Id == siparis.BayiId);
        return Task.FromResult(siparis);
    }

    public Task<List<Siparis>> KalemleriyleListeleAsync(DateTime baslangic, DateTime bitis) =>
        ListeleAsync(x => x.SiparisTarihi >= baslangic && x.SiparisTarihi < bitis);
}

// Testlerde ortak kullanılan küçük yardımcı metotlar.
// static class: Nesnesi oluşturulmaz, metotları doğrudan TestYardimci.IdVer(...) diye çağrılır.
public static class TestYardimci
{
    // BaseEntity'de Id "protected set": Dışarıdan atanamaz (normalde veritabanı verir).
    // Testte Id lazım olduğu için Reflection ile (sınıfın özelliğine çalışma anında erişerek) atıyoruz.
    // Bu yöntem SADECE testlerde kullanılır, gerçek kodda kullanılmaz.
    public static T IdVer<T>(T entity, int id) where T : BaseEntity
    {
        typeof(BaseEntity).GetProperty(nameof(BaseEntity.Id))!.SetValue(entity, id);
        return entity;   // Zincirleme kullanım için nesneyi geri döndürür: var b = IdVer(new Bayi{...}, 1);
    }
}
