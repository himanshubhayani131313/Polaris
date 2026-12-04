using Car.Api.Security;

namespace Car.Api.Tests;

public class LoginThrottleTests
{
    [Fact]
    public void Five_failures_lock_the_email_for_five_minutes()
    {
        var throttle = new LoginThrottle();
        var now = DateTimeOffset.Parse("2026-12-04T10:00:00Z");

        for (var attempt = 0; attempt < 4; attempt++)
            throttle.RegisterFailure("Himanshu@example.com", now);

        Assert.False(throttle.IsLocked("himanshu@example.com", now, out _));

        throttle.RegisterFailure("himanshu@example.com", now);

        Assert.True(throttle.IsLocked("HIMANSHU@example.com", now.AddMinutes(4), out var remaining));
        Assert.Equal(TimeSpan.FromMinutes(1), remaining);
        Assert.False(throttle.IsLocked("himanshu@example.com", now.AddMinutes(5), out _));
    }

    [Fact]
    public void A_successful_sign_in_clears_the_lock()
    {
        var throttle = new LoginThrottle();
        var now = DateTimeOffset.Parse("2026-12-04T10:00:00Z");
        for (var attempt = 0; attempt < 5; attempt++)
            throttle.RegisterFailure("jana@example.com", now);

        throttle.Reset("jana@example.com");

        Assert.False(throttle.IsLocked("jana@example.com", now, out _));
    }
}
