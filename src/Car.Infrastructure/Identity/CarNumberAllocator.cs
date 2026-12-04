using Car.Application.Abstractions;
using Car.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Car.Infrastructure.Identity;

public sealed class CarNumberAllocator(CarDbContext db, TimeProvider clock) : ICarNumberAllocator
{
    public async Task<string> NextAsync(CancellationToken cancellationToken)
    {
        var connection = db.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
            await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT NEXT VALUE FOR CarNumberSequence";
        var value = (int)(await command.ExecuteScalarAsync(cancellationToken) ?? 0);
        var year = clock.GetUtcNow().Year;
        return $"CAR-{year}-{value:0000}";
    }
}
