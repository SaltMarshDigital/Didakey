using System.Net;
using LearnGreekAPI.Content.Api;

namespace LearnGreekAPI.Tests.Content.Api;

/// <summary>Plan item C3.1: the content rate-limit partition and bucket (content-api.md 10.2).</summary>
public class ContentRateLimitingTests
{
    [Theory]
    [InlineData("203.0.113.7", "203.0.113.7")]
    [InlineData("::ffff:203.0.113.7", "203.0.113.7")]
    [InlineData("2001:db8:1:2:3:4:5:6", "2001:db8:1:2::/64")]
    [InlineData("2001:db8:1:2:ffff:ffff:ffff:ffff", "2001:db8:1:2::/64")]
    [InlineData("::1", "::/64")]
    public void PartitionKey(string address, string expected)
        => Assert.Equal(expected, ContentRateLimiting.PartitionKey(IPAddress.Parse(address)));

    [Fact]
    public void NoAddress() => Assert.Equal("unknown", ContentRateLimiting.PartitionKey(null));

    [Fact]
    public void DefaultBucketIs600AMinuteWithBurstsOf120()
    {
        var o = new ContentRateLimitSettings(600, 120).ToOptions();
        Assert.Equal(120, o.TokenLimit);
        Assert.Equal(10, o.TokensPerPeriod);
        Assert.Equal(TimeSpan.FromSeconds(1), o.ReplenishmentPeriod);
        Assert.Equal(0, o.QueueLimit);
    }

    [Fact]
    public void LowLimitsRefillOneTokenAtATime()
    {
        var o = new ContentRateLimitSettings(5, 5).ToOptions();
        Assert.Equal(1, o.TokensPerPeriod);
        Assert.Equal(TimeSpan.FromSeconds(12), o.ReplenishmentPeriod);
    }
}
