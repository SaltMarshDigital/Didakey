using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace LearnGreekAPI.Content.Api;

/// <summary>The <c>content</c> rate-limit policy (content-api.md 10.2).</summary>
public static class ContentRateLimiting
{
    /// <summary>
    /// Per-client token bucket: <c>RateLimiting:ContentBurst</c> tokens (default 120), refilled at
    /// <c>RateLimiting:ContentPermitsPerMinute</c> (default 600, that is 10 a second). No queue.
    /// </summary>
    public static RateLimitPartition<string> Partition(HttpContext context)
    {
        var settings = context.RequestServices.GetRequiredService<ContentRateLimitSettings>();
        return RateLimitPartition.GetTokenBucketLimiter(PartitionKey(context.Connection.RemoteIpAddress), _ => settings.ToOptions());
    }

    /// <summary>The client address after <c>UseForwardedHeaders</c>; IPv6 by its /64 prefix; <c>unknown</c> without one.</summary>
    public static string PartitionKey(IPAddress? address)
    {
        if (address is null)
        {
            return "unknown";
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address.ToString();
        }

        var bytes = address.GetAddressBytes();
        Array.Clear(bytes, 8, 8);
        return new IPAddress(bytes) + "/64";
    }

    /// <summary>
    /// Rejections under <c>/api/v1</c> get a <c>rate-limited</c> problem with <c>Retry-After</c>; other paths keep
    /// the empty 429 the auth policy has always returned.
    /// </summary>
    public static async ValueTask OnRejectedAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        var http = context.HttpContext;
        if (!ContentApiPaths.IsContentPath(http))
        {
            return;
        }

        var detail = "Too many content requests from this address.";
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            var seconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
            http.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
            detail += $" Retry after {seconds} second{(seconds == 1 ? "" : "s")}.";
        }

        var settings = http.RequestServices.GetRequiredService<ContentRateLimitSettings>();
        detail += $" The limit is {settings.PermitsPerMinute} a minute with bursts of {settings.Burst}.";
        await ContentProblems.WriteAsync(http, ContentProblems.RateLimited(detail));
    }
}

/// <summary><c>RateLimiting:ContentPermitsPerMinute</c> and <c>RateLimiting:ContentBurst</c>.</summary>
public sealed record ContentRateLimitSettings(int PermitsPerMinute, int Burst)
{
    public static ContentRateLimitSettings From(IConfiguration configuration) => new(
        Math.Max(1, configuration.GetValue("RateLimiting:ContentPermitsPerMinute", 600)),
        Math.Max(1, configuration.GetValue("RateLimiting:ContentBurst", 120)));

    /// <summary>Whole tokens per period: 600 a minute is 10 every second; 5 a minute is 1 every 12 seconds.</summary>
    public TokenBucketRateLimiterOptions ToOptions()
    {
        var tokensPerPeriod = Math.Max(1, PermitsPerMinute / 60);
        return new TokenBucketRateLimiterOptions
        {
            TokenLimit = Burst,
            TokensPerPeriod = tokensPerPeriod,
            ReplenishmentPeriod = TimeSpan.FromSeconds(60.0 * tokensPerPeriod / PermitsPerMinute),
            QueueLimit = 0,
            AutoReplenishment = true,
        };
    }
}
