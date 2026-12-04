using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace Car.Infrastructure.Persistence;

public sealed class CarDbContextFactory : IDesignTimeDbContextFactory<CarDbContext>
{
    public CarDbContext CreateDbContext(string[] args)
    {
        var currentDir = Directory.GetCurrentDirectory();
        var candidates = new[]
        {
            currentDir,
            Path.Combine(currentDir, "..", "Car.Api"),
            Path.Combine(currentDir, "src", "Car.Api")
        };
        var basePath = candidates.FirstOrDefault(path =>
            File.Exists(Path.Combine(path, "appsettings.json"))) ?? currentDir;

        var configuration = new ConfigurationBuilder()
            .SetBasePath(basePath)
            .AddJsonFile("appsettings.json", optional: false)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddJsonFile("appsettings.Local.json", optional: true)
            .Build();

        var connection = configuration.GetConnectionString("CarDb")
            ?? throw new InvalidOperationException("ConnectionStrings:CarDb is required.");

        var options = new DbContextOptionsBuilder<CarDbContext>()
            .UseSqlServer(connection)
            .Options;
        return new CarDbContext(options);
    }
}
