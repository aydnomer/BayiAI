using BayiAI.Core.Entities;

namespace BayiAI.Core.Interfaces;

// Siparişe özel depo arayüzü.
// : IRepository<Siparis> → Genel depodaki tüm metotları (GetirAsync, ListeleAsync, KaydetAsync...) miras alır,
// üstüne siparişe özel bir metot ekler (arayüz kalıtımı).
// Neden lazım? SiparisServisi (Business) Data projesini tanımaz, sadece Core'daki arayüzleri tanır.
// Böylece servis "kalemleriyle getir" metodunu bu arayüz üzerinden çağırabilir (Dependency Inversion).
// Testlerde de bu arayüzü uygulayan sahte bir depo verebiliriz.
public interface ISiparisRepository : IRepository<Siparis>
{
    // Siparişi bayisi, kalemleri ve her kalemin ürünüyle birlikte getirir (SQL'deki JOIN).
    // Onay sırasında stok kontrolü için ürünlerin de yüklü olması gerekiyor.
    Task<Siparis?> KalemleriyleGetirAsync(int siparisId);

    // İki tarih arasındaki siparişleri kalemleri ve ürünleriyle getirir (raporlar için, salt okunur).
    // baslangic dahil, bitis HARİÇ: [baslangic, bitis) → Kasım için (1 Kasım, 1 Aralık) verilir.
    Task<List<Siparis>> KalemleriyleListeleAsync(DateTime baslangic, DateTime bitis);
}
