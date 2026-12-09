using System.Net;
using System.Text;

namespace LearnGreekAPI.IntegrationTests;

/// <summary>Plan item C3.1: the content rate limit (content-api.md 10.2), with its own low-limit API.</summary>
[Collection(ContentApiCollection.Name)]
public class ContentApiRateLimitTests(ContentApiFixture fixture)
{
    [Fact]
    public async Task ExceedingTheContentLimitGives429WithRetryAfter()
    {
        await using var api = new ContentApiFactory(fixture.Database.ConnectionString, new Dictionary<string, string?>
        {
            ["RateLimiting:ContentPermitsPerMinute"] = "5",
            ["RateLimiting:ContentBurst"] = "5",
        });
        var client = api.CreateClient();

        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(i % 2 == 0 ? "/api/v1/books" : "/api/v1/content/version")).StatusCode);
        }

        var rejected = await client.GetAsync("/api/v1/books");
        var problem = await HttpAssert.ProblemAsync(rejected, (HttpStatusCode)429, "rate-limited");
        Assert.Contains("5 a minute", problem.GetProperty("detail").GetString());
        var retryAfter = int.Parse(HttpAssert.Header(rejected, "Retry-After")!);
        Assert.InRange(retryAfter, 1, 12);

        // The fallback counts against the same bucket.
        await HttpAssert.ProblemAsync(await client.GetAsync("/api/v1/nope"), (HttpStatusCode)429, "rate-limited");

        // The auth policy is separate and unchanged: 10 a minute, then an empty 429.
        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await Login(client)).StatusCode);
        }

        var authRejected = await Login(client);
        Assert.Equal((HttpStatusCode)429, authRejected.StatusCode);
        Assert.Empty(await authRejected.Content.ReadAsByteArrayAsync());
        Assert.Null(HttpAssert.Header(authRejected, "Retry-After"));

        static Task<HttpResponseMessage> Login(HttpClient client)
            => client.PostAsync("/api/Auth/login",
                new StringContent("""{"username":"nobody-c31","password":"x"}""", Encoding.UTF8, "application/json"));
    }
}
