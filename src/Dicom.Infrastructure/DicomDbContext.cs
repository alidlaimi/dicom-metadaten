using Microsoft.EntityFrameworkCore;

namespace Dicom.Infrastructure;

/// <summary>Maps the entities to SQL Server tables.</summary>
public class DicomDbContext(DbContextOptions<DicomDbContext> options) : DbContext(options)
{
    public DbSet<Study> Studies => Set<Study>();
    public DbSet<Series> Series => Set<Series>();
    public DbSet<Instance> Instances => Set<Instance>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // The lengths are the maximum lengths of the DICOM data types UI (64), CS (16) and LO (64).
        modelBuilder.Entity<Study>(study =>
        {
            study.Property(s => s.StudyInstanceUid).HasMaxLength(64).IsUnicode(false);
            study.Property(s => s.PatientPseudonym).HasMaxLength(64).IsUnicode(false);
            study.HasIndex(s => s.StudyInstanceUid).IsUnique();
        });

        modelBuilder.Entity<Series>(series =>
        {
            series.Property(s => s.SeriesInstanceUid).HasMaxLength(64).IsUnicode(false);
            series.Property(s => s.Modality).HasMaxLength(16).IsUnicode(false);
            series.Property(s => s.BodyPartExamined).HasMaxLength(16).IsUnicode(false);
            series.Property(s => s.Manufacturer).HasMaxLength(64);
            series.HasIndex(s => s.SeriesInstanceUid).IsUnique();
        });

        modelBuilder.Entity<Instance>(instance =>
        {
            instance.Property(i => i.SopInstanceUid).HasMaxLength(64).IsUnicode(false);
            // Stored as float: a fixed decimal precision would fail for extreme values in a file.
            instance.Property(i => i.SliceThickness).HasConversion<double>();
            instance.HasIndex(i => i.SopInstanceUid).IsUnique();
        });
    }
}
