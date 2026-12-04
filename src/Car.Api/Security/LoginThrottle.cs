using System.Collections.Concurrent;

namespace Car.Api.Security;

public sealed class LoginThrottle
{
    private readonly ConcurrentDictionary<string, Attempt> _attempts = new(StringComparer.OrdinalIgnoreCase);

    public bool IsLocked(string email, DateTimeOffset now, out TimeSpan remaining)
    {
        remaining = TimeSpan.Zero;
        if (!_attempts.TryGetValue(email, out var attempt) || attempt.LockedUntil is null || attempt.LockedUntil <= now)
            return false;
        remaining = attempt.LockedUntil.Value - now;
        return true;
    }

    public void RegisterFailure(string email, DateTimeOffset now)
    {
        _attempts.AddOrUpdate(email,
            _ => new Attempt(1, null),
            (_, current) =>
            {
                var failures = current.Failures + 1;
                var locked = failures >= 5 ? now.AddMinutes(5) : current.LockedUntil;
                return new Attempt(failures, locked);
            });
    }

    public void Reset(string email) => _attempts.TryRemove(email, out _);

    private sealed record Attempt(int Failures, DateTimeOffset? LockedUntil);
}
