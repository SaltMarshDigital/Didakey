using System.Net;
using LearnGreekAPI.Content;
using LearnGreekAPI.Content.Api;
using LearnGreekAPI.Models.Data.Content;
using LearnGreekAPI.Models;
using Microsoft.Extensions.DependencyInjection;

namespace LearnGreekAPI.IntegrationTests;

/// <summary>Plan item C3.1: content endpoints before any seed, and with no database (content-api.md 9.2).</summary>
public class ContentApiAvailabilityTests
{
    [Fact]
    public async Task UnseededDatabaseGives503UntilContentArrives()
    {
        await using var db = await TemporaryDatabase.CreateAsync("unseeded");
        await using var api = new ContentApiFactory(db.ConnectionString);
        var client = api.CreateClient();

        await HttpAssert.ProblemAsync(await client.GetAsync("/api/v1/books"), HttpStatusCode.ServiceUnavailable, "content-unavailable");
        await HttpAssert.ProblemAsync(await client.GetAsync("/api/v1/content/version"), HttpStatusCode.ServiceUnavailable, "content-unavailable");
        await HttpAssert.ProblemAsync(await client.GetAsync("/api/v1/nope"), HttpStatusCode.NotFound, "not-found");

        var health = await client.GetAsync("/api/health");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal("""{"status":"ok"}""", await health.Content.ReadAsStringAsync());

        // Content arrives (a seed in another process); the next re-check (forced here) picks it up.
        await using (var services = TestPostgres.CreateServices(db.ConnectionString))
        {
            var ctx = services.GetRequiredService<AppDbContext>();
            ctx.ContentReleases.Add(new ContentRelease { Kind = "seed" });
            ctx.ContentAreas.AddRange(ContentVocabulary.AreaIds.Select(a => new ContentArea { Id = a, Version = 7 }));
            ctx.Books.Add(new Book { Id = 64, UsfmCode = "3JN", OsisCode = "3John", Name = "3 John", GreekTitle = "Ἰωάννου γʹ", GreekShortTitle = "Ἰωάννου γʹ", SortOrder = 25, ChapterCount = 1 });
            ctx.Verses.AddRange(
                new Verse { BookId = 64, Chapter = 1, VerseNumber = 1, Ref = 64001001, Text = "a" },
                new Verse { BookId = 64, Chapter = 1, VerseNumber = 3, Ref = 64001003, Text = "c" });
            await ctx.SaveChangesAsync();
        }

        api.Services.GetRequiredService<ContentSnapshotStore>().Invalidate();
        var json = await HttpAssert.JsonAsync(await client.GetAsync("/api/v1/books"));
        Assert.Equal(7, json.GetProperty("contentVersion").GetInt32());
        var book = Assert.Single(json.GetProperty("books").EnumerateArray());
        Assert.Equal("[3]", book.GetProperty("chapterLastVerses").GetRawText());
        Assert.Equal("""{"1":[2]}""", book.GetProperty("missingVerses").GetRawText());
    }

    [Fact]
    public async Task UnreachableDatabaseGives503()
    {
        await using var api = new ContentApiFactory(TestPostgres.For("didakey_test_missing_" + Guid.NewGuid().ToString("N")[..8]));
        var client = api.CreateClient();
        await HttpAssert.ProblemAsync(await client.GetAsync("/api/v1/books"), HttpStatusCode.ServiceUnavailable, "content-unavailable");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/api/health")).StatusCode);
    }
}
