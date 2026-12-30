using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Dicom.Infrastructure;

/// <summary>Used only by "dotnet ef migrations". No connection is needed, so there is no password here.</summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<DicomDbContext>
{
    public DicomDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<DicomDbContext>().UseSqlServer().Options);
}
