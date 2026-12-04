using System.Collections.Concurrent;

namespace Car.Infrastructure.Cars;

public sealed class CarIdempotencyStore
{
    private readonly ConcurrentDictionary<string, Guid> ids = new();

    public bool TryGet(Guid userId, string key, out Guid carId) =>
        ids.TryGetValue(Key(userId, key), out carId);

    public void Remember(Guid userId, string key, Guid carId) =>
        ids[Key(userId, key)] = carId;

    private static string Key(Guid userId, string key) => userId + ":" + key.Trim();
}
