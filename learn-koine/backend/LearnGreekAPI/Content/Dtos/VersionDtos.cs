using LearnGreekAPI.Content.Api;

namespace LearnGreekAPI.Content.Dtos;

/// <summary><c>GET /api/v1/content/version</c> (content-api.md 4.1).</summary>
public sealed record ContentVersionResponse(int ContentVersion, AreaVersionsDto Areas, IReadOnlyList<AttributionDto> Attribution);

public sealed record AreaVersionsDto(int Text, int Vocabulary, int Grammar)
{
    public static AreaVersionsDto From(ContentSnapshot snapshot) => new(
        snapshot.AreaVersions.GetValueOrDefault(ContentAreaIds.Text),
        snapshot.AreaVersions.GetValueOrDefault(ContentAreaIds.Vocabulary),
        snapshot.AreaVersions.GetValueOrDefault(ContentAreaIds.Grammar));
}

public sealed record AttributionDto(string Area, string Source, string License, string Url);
