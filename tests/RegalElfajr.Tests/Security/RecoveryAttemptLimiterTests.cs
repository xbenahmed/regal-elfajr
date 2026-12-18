using System.Net;
using Microsoft.Extensions.Time.Testing;
using RegalElfajr.Api.Features.Security;

namespace RegalElfajr.Tests.Security;

public class RecoveryAttemptLimiterTests
{
    private static readonly IPAddress IpA = IPAddress.Parse("203.0.113.1");
    private static readonly IPAddress IpB = IPAddress.Parse("203.0.113.2");

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 15, 0, 0, 0, TimeSpan.Zero));
    private readonly RecoveryAttemptLimiter _limiter;

    public RecoveryAttemptLimiterTests() => _limiter = new RecoveryAttemptLimiter(_time);

    private void Fail(string email, IPAddress? ip, int times)
    {
        for (var i = 0; i < times; i++) _limiter.RecordFailure(email, ip);
    }

    [Fact]
    public void Five_failures_block_the_same_email_and_ip_for_up_to_fifteen_minutes()
    {
        Fail("a@example.com", IpA, 4);
        Assert.True(_limiter.Check("a@example.com", IpA).Allowed);

        Fail("a@example.com", IpA, 1);
        var check = _limiter.Check("a@example.com", IpA);
        Assert.False(check.Allowed);
        Assert.InRange(check.RetryAfter, TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(15));
    }

    [Fact]
    public void Another_ip_stays_allowed_until_the_per_email_daily_cap()
    {
        Fail("a@example.com", IpA, 5);
        Assert.True(_limiter.Check("a@example.com", IpB).Allowed);

        // 5 (IpA) + 15 more from other addresses = 20 failures for this email today.
        for (var i = 0; i < 15; i++) _limiter.RecordFailure("a@example.com", IPAddress.Parse($"198.51.100.{i + 1}"));
        var check = _limiter.Check("a@example.com", IpB);
        Assert.False(check.Allowed);
        Assert.InRange(check.RetryAfter, TimeSpan.FromMinutes(1), TimeSpan.FromHours(24));
    }

    [Fact]
    public void The_short_window_expires_after_fifteen_minutes()
    {
        Fail("a@example.com", IpA, 5);
        _time.Advance(TimeSpan.FromMinutes(15) + TimeSpan.FromSeconds(1));
        Assert.True(_limiter.Check("a@example.com", IpA).Allowed);
    }

    [Fact]
    public void A_success_resets_the_counters()
    {
        Fail("a@example.com", IpA, 4);
        _limiter.RecordSuccess("a@example.com", IpA);
        Fail("a@example.com", IpA, 4);
        Assert.True(_limiter.Check("a@example.com", IpA).Allowed);
    }

    [Fact]
    public void A_null_ip_is_fine_and_email_case_and_spaces_are_ignored()
    {
        Fail("A@Example.com ", null, 5);
        Assert.False(_limiter.Check(" a@example.COM", null).Allowed);
    }

    [Fact]
    public void Different_emails_do_not_affect_each_other()
    {
        Fail("a@example.com", IpA, 5);
        Assert.True(_limiter.Check("b@example.com", IpA).Allowed);
    }

    [Fact]
    public void Expired_entries_are_pruned_when_the_table_grows()
    {
        for (var i = 0; i < 10_001; i++) _limiter.RecordFailure($"u{i}@example.com", IpA);
        Assert.True(_limiter.TrackedKeys > 10_000);

        _time.Advance(TimeSpan.FromHours(25));
        _limiter.RecordFailure("fresh@example.com", IpA);
        Assert.True(_limiter.TrackedKeys < 10);
    }
}
