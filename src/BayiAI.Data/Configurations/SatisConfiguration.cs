using BayiAI.Core.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BayiAI.Data.Configurations;

public class SiparisConfiguration : IEntityTypeConfiguration<Siparis>
{
    public void Configure(EntityTypeBuilder<Siparis> b)
    {
        b.ToTable("Siparis");
        b.Property(x => x.SiparisNo).HasMaxLength(20).IsRequired();
        b.Property(x => x.Aciklama).HasMaxLength(500);
        b.HasIndex(x => x.SiparisNo).IsUnique();
        b.HasIndex(x => x.SiparisTarihi);

        // EŞ ZAMANLILIK: rowversion kolonu her UPDATE'te kendiliğinden değişir. Biz okuduktan sonra başka biri
        // aynı satırı değiştirdiyse kayıt reddedilir; kimse diğerinin değişikliğini farkında olmadan ezmez.
        b.Property<byte[]>("Versiyon").IsRowVersion();

        b.HasOne(x => x.Bayi).WithMany(x => x.Siparisler).HasForeignKey(x => x.BayiId);
        b.HasOne<Kullanici>().WithMany().HasForeignKey(x => x.KullaniciId);

        // Kalemler dışarıya salt okunur; EF Core listeyi private _kalemler alanı üzerinden doldurur.
        b.Navigation(x => x.Kalemler).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public class SiparisKalemiConfiguration : IEntityTypeConfiguration<SiparisKalemi>
{
    public void Configure(EntityTypeBuilder<SiparisKalemi> b)
    {
        b.ToTable("SiparisKalemi", t => t.HasCheckConstraint("CK_SiparisKalemi_Miktar", "[Miktar] > 0"));
        b.Property(x => x.BirimMaliyet).HasPrecision(18, 4);
        b.Property(x => x.IskontoOrani).HasPrecision(5, 2);
        b.Property(x => x.KdvOrani).HasPrecision(5, 2);

        // Aynı ürün bir siparişte iki kez olamaz.
        b.HasIndex(x => new { x.SiparisId, x.UrunId }).IsUnique();

        b.HasOne(x => x.Urun).WithMany().HasForeignKey(x => x.UrunId);
    }
}

public class SevkiyatConfiguration : IEntityTypeConfiguration<Sevkiyat>
{
    public void Configure(EntityTypeBuilder<Sevkiyat> b)
    {
        b.ToTable("Sevkiyat");
        b.Property(x => x.AracPlaka).HasMaxLength(15);
        b.Property(x => x.KargoFirmasi).HasMaxLength(100);
        b.Property(x => x.TakipNo).HasMaxLength(50);
        b.Property(x => x.Goturen).HasMaxLength(100);
        b.HasOne(x => x.Siparis).WithMany().HasForeignKey(x => x.SiparisId);
        b.HasOne<Kullanici>().WithMany().HasForeignKey(x => x.SevkEdenId);
        b.HasOne<Kullanici>().WithMany().HasForeignKey(x => x.TeslimEdenId);
    }
}
