using IncidentIntelligence.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace IncidentIntelligence.PostgresMigrations;

public sealed class IncidentDbContextFactory : IDesignTimeDbContextFactory<IncidentDbContext>
{
    private const string DesignTimeConnectionString =
        "Host=localhost;Port=5432;Database=incident_intelligence_design;Username=design_time;Password=design_time_not_a_secret";

    public IncidentDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<IncidentDbContext>()
            .UseNpgsql(
                DesignTimeConnectionString,
                npgsql => npgsql.MigrationsAssembly("IncidentIntelligence.PostgresMigrations"))
            .Options;

        return new IncidentDbContext(options);
    }
}
