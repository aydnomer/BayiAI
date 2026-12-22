using BayiAI.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BayiAI.Data.Configurations;

public class UrunConfiguration : IEntityTypeConfiguration<Urun>
{
    public void Configure(EntityTypeBuilder<Urun> b)
    {
        b.ToTable("Urun", t =>
        {
            t.HasCheckConstraint("CK_Urun_Fiyat", "[ListeFiyati] >= 0");
            t.HasCheckConstraint("CK_Urun_AlisFiyati", "[AlisFiyati] >= 0");
            t.HasCheckConstraint("CK_Urun_Stok", "[StokMiktari] >= 0");   // stok eksiye düşemez
        });

        b.Property(x => x.UrunKodu).HasMaxLength(30).IsRequired();
        b.Property(x => x.Ad).HasMaxLength(200).IsRequired();
        b.Property(x => x.Birim).HasMaxLength(20).IsRequired();
        b.Property(x => x.KdvOrani).HasPrecision(5, 2);
        b.Property(x => x.AlisFiyati).HasPrecision(18, 4);   // Ortalama küsuratlı çıkabilir; yuvarlama hatası birikmesin
        b.HasIndex(x => x.UrunKodu).IsUnique().HasFilter("[SilindiMi] = 0");   // Silinen ürünün kodu yeniden kullanılabilsin

        // EŞ ZAMANLILIK: rowversion kolonu her UPDATE'te kendiliğinden değişir. Biz okuduktan sonra başka biri
        // aynı satırı değiştirdiyse kayıt reddedilir; kimse diğerinin değişikliğini farkında olmadan ezmez.
        b.Property<byte[]>("Versiyon").IsRowVersion();

        b.HasOne(x => x.Kategori).WithMany(x => x.Urunler).HasForeignKey(x => x.KategoriId);
    }
}

public class StokHareketConfiguration : IEntityTypeConfiguration<StokHareket>
{
    public void Configure(EntityTypeBuilder<StokHareket> b)
    {
        b.ToTable("StokHareket");
        b.Property(x => x.BirimMaliyet).HasPrecision(18, 4);
        b.Property(x => x.Aciklama).HasMaxLength(300);
        b.Property(x => x.TeslimEden).HasMaxLength(100);
        b.HasOne(x => x.Urun).WithMany().HasForeignKey(x => x.UrunId);
        b.HasOne(x => x.Sevkiyat).WithMany().HasForeignKey(x => x.SevkiyatId);
        b.HasOne<Kullanici>().WithMany().HasForeignKey(x => x.KullaniciId);
    }
}
