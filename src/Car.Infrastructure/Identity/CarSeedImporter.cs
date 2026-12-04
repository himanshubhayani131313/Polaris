using System.Globalization;
using Car.Domain.Audit;
using Car.Domain.Cars;
using Car.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Car.Infrastructure.Identity;

public static class CarSeedImporter
{
    private static readonly Dictionary<string, CarSource> Sources = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Internal Audit"] = CarSource.InternalAudit,
        ["Customer Complaint"] = CarSource.CustomerComplaint,
        ["Production Nonconformance"] = CarSource.ProductionNonconformance,
        ["Supplier"] = CarSource.Supplier
    };

    public static async Task ImportAsync(CarDbContext db, string csvPath, ILogger logger, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(csvPath))
        {
            logger.LogWarning("Sample CAR file was not found at {Path}.", csvPath);
            return;
        }

        if (await db.Cars.AnyAsync(car => car.Number == "CAR-2026-0001", cancellationToken))
            return;

        var users = await db.Users.AsNoTracking().ToDictionaryAsync(user => user.Email, user => user.Id, cancellationToken);
        foreach (var row in Read(csvPath))
        {
            if (!users.TryGetValue(row[8], out var initiatorId))
                throw new InvalidOperationException($"Sample CAR {row[0]} has no initiator {row[8]}.");

            var status = Enum.Parse<CarStatus>(row[16]);
            var createdAt = DateTimeOffset.Parse(row[17], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
            var car = new CorrectiveActionRequest
            {
                Id = Guid.NewGuid(),
                Number = row[0],
                Title = row[1],
                Description = row[2],
                Source = Sources[row[3]],
                Severity = Enum.Parse<CarSeverity>(row[4]),
                Plant = row[5],
                Line = Empty(row[6]),
                PartNumber = Empty(row[7]),
                InitiatorId = initiatorId,
                OwnerId = Lookup(users, row[9]),
                ApproverId = Lookup(users, row[10]),
                DueDate = string.IsNullOrWhiteSpace(row[11]) ? null : DateOnly.Parse(row[11], CultureInfo.InvariantCulture),
                ContainmentAction = Empty(row[12]),
                RootCause = Empty(row[13]),
                CorrectiveActionPlan = Empty(row[14]),
                VerificationNotes = Empty(row[15]),
                Status = status,
                CreatedAt = createdAt,
                ClosedAt = string.IsNullOrWhiteSpace(row[18])
                    ? null
                    : DateTimeOffset.Parse(row[18], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
            };
            db.Cars.Add(car);
            db.CarHistory.Add(Entry(car.Id, initiatorId, createdAt, "SeedImport", null, null, null));
            if (status == CarStatus.Cancelled && !string.IsNullOrWhiteSpace(row[19]) && Lookup(users, row[10]) is Guid approverId)
                db.CarHistory.Add(Entry(car.Id, approverId, createdAt, "Cancelled", null, CarStatus.Cancelled.ToString(), row[19]));
        }

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Imported the sample CARs.");
    }

    private static Guid? Lookup(IReadOnlyDictionary<string, Guid> users, string email) =>
        string.IsNullOrWhiteSpace(email) ? null : users[email];

    private static string? Empty(string value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static CarHistoryEntry Entry(Guid carId, Guid userId, DateTimeOffset at, string action, string? from, string? to, string? comment) =>
        new()
        {
            Id = Guid.NewGuid(),
            CarId = carId,
            UserId = userId,
            Timestamp = at,
            Action = action,
            FromStatus = from,
            ToStatus = to,
            Comment = comment
        };

    private static IEnumerable<string[]> Read(string path)
    {
        var lines = File.ReadAllLines(path);
        foreach (var line in lines.Skip(1))
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;
            var fields = line.Split("\",\"", StringSplitOptions.None);
            fields[0] = fields[0].TrimStart('"');
            fields[^1] = fields[^1].TrimEnd('"');
            yield return fields;
        }
    }
}
