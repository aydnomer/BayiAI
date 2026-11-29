using BayiAI.Core.Entities;
using BayiAI.Core.Enums;
using BayiAI.Core.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace BayiAI.Data.Repositories;

// Repository<Siparis>: Genel depo kodunu miras alır.
// ISiparisRepository: Core'daki arayüzü uygular, böylece Business katmanı bu sınıfı arayüz üzerinden kullanır.
public class SiparisRepository : Repository<Siparis>, ISiparisRepository
{
    public SiparisRepository(BayiDbContext db) : base(db) { }

    /// <summary>Siparişi bayisi, kalemleri ve kalemlerin ürünleriyle birlikte getirir (JOIN).</summary>
    public Task<Siparis?> KalemleriyleGetirAsync(int siparisId) =>
        Set.Include(s => s.Bayi)
           .Include(s => s.Kalemler).ThenInclude(k => k.Urun)
           .FirstOrDefaultAsync(s => s.Id == siparisId);

    // Raporlar için: AsNoTracking ile salt okunur, kalemler ve ürünlerle birlikte.
    public Task<List<Siparis>> KalemleriyleListeleAsync(DateTime baslangic, DateTime bitis) =>
        Set.AsNoTracking()
           .Include(s => s.Kalemler).ThenInclude(k => k.Urun)
           .Where(s => s.SiparisTarihi >= baslangic && s.SiparisTarihi < bitis)
           .ToListAsync();

    public Task<List<Siparis>> DurumaGoreListeleAsync(SiparisDurumu durum) =>
        Set.AsNoTracking()
           .Include(s => s.Bayi)
           .Where(s => s.Durum == durum)
           .OrderByDescending(s => s.SiparisTarihi)
           .ToListAsync();
}
