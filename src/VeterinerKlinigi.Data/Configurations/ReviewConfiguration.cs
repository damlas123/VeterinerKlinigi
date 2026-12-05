using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VeterinerKlinigi.Entities;
using VeterinerKlinigi.Entities.Constants;

namespace VeterinerKlinigi.Data.Configurations;

public class ReviewConfiguration : IEntityTypeConfiguration<Review>
{
    public void Configure(EntityTypeBuilder<Review> builder)
    {
        builder.ToTable("Reviews", t =>
        {
            // Veritabanı seviyesinde de puan 1-5 aralığında kalsın.
            t.HasCheckConstraint("CK_Reviews_Rating", "[Rating] BETWEEN 1 AND 5");
        });

        builder.Property(r => r.Comment)
            .IsRequired()
            .HasMaxLength(FieldLengths.ReviewComment);

        builder.Property(r => r.IsPublished)
            .HasDefaultValue(true);

        // Kullanıcı silinirse yorumları da silinir.
        builder.HasOne(r => r.User)
            .WithMany()
            .HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // Hekim kaydı silinemez (arşivlenir); yine de yorum varken silinmeye çalışılırsa engellenir.
        builder.HasOne(r => r.Veterinarian)
            .WithMany()
            .HasForeignKey(r => r.VeterinarianId)
            .OnDelete(DeleteBehavior.Restrict);

        // Yorumlar sayfası: yayındaki yorumlar puana ve tarihe göre listelenir.
        builder.HasIndex(r => new { r.IsPublished, r.Rating });
        builder.HasIndex(r => new { r.UserId, r.VeterinarianId });
    }
}
