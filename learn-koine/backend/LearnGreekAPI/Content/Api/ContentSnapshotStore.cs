using LearnGreekAPI.Models;
using Microsoft.EntityFrameworkCore;

namespace LearnGreekAPI.Content.Api;

/// <summary>
/// Holds the current <see cref="ContentSnapshot"/> (content-api.md 9.2). Singleton.
/// <list type="bullet">
/// <item>The first content request loads it; startup does not wait for it.</item>
/// <item>After <c>Content:SnapshotRefreshSeconds</c> (default 30) the next request re-checks the 4-row
/// <c>ContentAreas</c> table; only when the versions changed are books and the verse index reloaded and the
/// new snapshot swapped in. One request re-checks, the others wait for it.</item>
/// <item>No <c>ContentAreas</c> rows (not seeded): <see cref="GetAsync"/> returns null and the caller answers
/// 503 <c>content-unavailable</c>.</item>
/// <item>Database error during a re-check: the previous snapshot (or null) is kept, a warning logged, and the
/// re-check retried 5 seconds later.</item>
/// </list>
/// </summary>
public sealed class ContentSnapshotStore
{
    public static readonly TimeSpan RetryAfterFailure = TimeSpan.FromSeconds(5);

    private readonly IServiceScopeFactory _scopes;
    private readonly TimeProvider _time;
    private readonly ILogger<ContentSnapshotStore> _logger;
    private readonly TimeSpan _refreshInterval;
    private readonly SemaphoreSlim _gate = new(1, 1);

    private ContentSnapshot? _snapshot;
    private long _nextCheckTicks; // UTC ticks; 0 = check on the next request

    public ContentSnapshotStore(IServiceScopeFactory scopes, IConfiguration configuration, TimeProvider time, ILogger<ContentSnapshotStore> logger)
    {
        _scopes = scopes;
        _time = time;
        _logger = logger;
        _refreshInterval = TimeSpan.FromSeconds(Math.Max(1, configuration.GetValue("Content:SnapshotRefreshSeconds", 30)));
    }

    /// <summary>The snapshot as last loaded, without re-checking; null before the first load or when not seeded.</summary>
    public ContentSnapshot? Current => Volatile.Read(ref _snapshot);

    /// <summary>The current snapshot, re-checked against the database when it is older than the refresh interval.</summary>
    public async ValueTask<ContentSnapshot?> GetAsync(CancellationToken cancellationToken = default)
    {
        if (!IsDue())
        {
            return Current;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (!IsDue())
            {
                return Current; // another request re-checked while this one waited
            }

            try
            {
                await RefreshAsync(cancellationToken);
                ScheduleNextCheck(_refreshInterval);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Could not refresh the content snapshot; serving the previous one ({State}).",
                    Current is null ? "none" : "loaded");
                ScheduleNextCheck(RetryAfterFailure);
            }

            return Current;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Makes the next request re-check the database. Called after a content edit commits (C8).</summary>
    public void Invalidate() => Volatile.Write(ref _nextCheckTicks, 0);

    private bool IsDue() => _time.GetUtcNow().UtcTicks >= Volatile.Read(ref _nextCheckTicks);

    private void ScheduleNextCheck(TimeSpan after) => Volatile.Write(ref _nextCheckTicks, (_time.GetUtcNow() + after).UtcTicks);

    private async Task RefreshAsync(CancellationToken ct)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var areas = await db.ContentAreas.AsNoTracking()
            .Select(a => new { a.Id, a.Version })
            .ToDictionaryAsync(a => a.Id, a => a.Version, StringComparer.Ordinal, ct);

        if (areas.Count == 0)
        {
            Volatile.Write(ref _snapshot, null);
            return;
        }

        var current = Current;
        if (current is not null && SameVersions(current.AreaVersions, areas))
        {
            return;
        }

        var books = await db.Books.AsNoTracking()
            .OrderBy(b => b.SortOrder)
            .Select(b => new BookRow(b.Id, b.UsfmCode, b.OsisCode, b.Name, b.GreekTitle, b.GreekShortTitle, b.SortOrder, b.ChapterCount))
            .ToListAsync(ct);

        var verses = await db.Verses.AsNoTracking()
            .OrderBy(v => v.Ref)
            .Select(v => new VerseIndexEntry(v.Ref, v.BookId, v.Chapter, v.VerseNumber, v.TokenCount))
            .ToListAsync(ct);

        Volatile.Write(ref _snapshot, ContentSnapshot.Create(areas, books, verses));
        _logger.LogInformation("Content snapshot loaded: version {Version}, {Books} books, {Verses} verses.",
            areas.GetValueOrDefault(ContentAreaIds.All), books.Count, verses.Count);
    }

    private static bool SameVersions(IReadOnlyDictionary<string, int> a, IReadOnlyDictionary<string, int> b)
        => a.Count == b.Count && a.All(kv => b.TryGetValue(kv.Key, out var v) && v == kv.Value);
}
