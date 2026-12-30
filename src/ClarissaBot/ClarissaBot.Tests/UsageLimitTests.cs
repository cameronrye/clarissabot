namespace ClarissaBot.Tests;

using System.Net;
using ClarissaBot.Api.Middleware;
using Microsoft.AspNetCore.Http;

/// <summary>
/// Tests for the limits that keep the public demo affordable.
/// </summary>
public class UsageLimitTests
{
    [Fact]
    public void ClientIdentifier_IgnoresForwardedForHeader()
    {
        var context = CreateContext("127.0.0.1");
        context.Request.Headers["X-Forwarded-For"] = "1.2.3.4";

        Assert.Equal("127.0.0.1", ClientIdentifier.Get(context));
    }

    [Theory]
    [InlineData("203.0.113.7", "203.0.113.7")]
    [InlineData("::ffff:203.0.113.7", "203.0.113.7")]
    [InlineData("2001:db8:1:2:aaaa::1", "2001:db8:1:2::/64")]
    [InlineData("2001:db8:1:2:bbbb::9", "2001:db8:1:2::/64")]
    [InlineData("not-an-address", "127.0.0.1")]
    public void ClientIdentifier_UsesCloudflareHeader(string header, string expected)
    {
        var context = CreateContext("127.0.0.1");
        context.Request.Headers["CF-Connecting-IP"] = header;

        Assert.Equal(expected, ClientIdentifier.Get(context));
    }

    [Fact]
    public void DailyChatLimit_StopsOneClientWithoutStoppingOthers()
    {
        var limit = new DailyChatLimit(totalLimit: 10, perClientLimit: 2, new FakeClock());

        Assert.True(limit.TryTake("a"));
        Assert.True(limit.TryTake("a"));
        Assert.False(limit.TryTake("a"));
        Assert.True(limit.TryTake("b"));
    }

    [Fact]
    public void DailyChatLimit_StopsEveryoneAtTheTotal_AndResetsTheNextDay()
    {
        var clock = new FakeClock();
        var limit = new DailyChatLimit(totalLimit: 2, perClientLimit: 2, clock);

        Assert.True(limit.TryTake("a"));
        Assert.True(limit.TryTake("b"));
        Assert.False(limit.TryTake("c"));

        clock.Now = clock.Now.AddDays(1);
        Assert.True(limit.TryTake("c"));
    }

    private static DefaultHttpContext CreateContext(string remoteAddress)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(remoteAddress);
        return context;
    }

    private sealed class FakeClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 15, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
