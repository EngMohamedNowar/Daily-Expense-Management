using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Masrofy.Data;

/// <summary>
/// Used only by the EF Core CLI (migrations). It lets tooling build the model
/// without starting the web host (and therefore without touching a real database).
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("MASROFY_DESIGN_CONNECTION")
            ?? "Server=(localdb)\\MSSQLLocalDB;Database=MasrofyDesign;Trusted_Connection=True;TrustServerCertificate=True";
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(connection)
            .Options;
        return new AppDbContext(options);
    }
}
