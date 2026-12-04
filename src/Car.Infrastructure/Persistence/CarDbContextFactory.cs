using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Car.Infrastructure.Persistence;

public sealed class CarDbContextFactory : IDesignTimeDbContextFactory<CarDbContext>
{
    public const string LocalConnectionString =
        "Server=localhost;Database=CarDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true";

    public CarDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<CarDbContext>()
            .UseSqlServer(LocalConnectionString)
            .Options;
        return new CarDbContext(options);
    }
}
