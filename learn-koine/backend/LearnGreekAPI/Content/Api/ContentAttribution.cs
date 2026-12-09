using LearnGreekAPI.Content.Dtos;

namespace LearnGreekAPI.Content.Api;

/// <summary>Sources and licences shown by <c>GET /api/v1/content/version</c> (content-api.md 4.1).</summary>
public static class ContentAttribution
{
    public static readonly IReadOnlyList<AttributionDto> All =
    [
        new(
            ContentAreaIds.Text,
            "Statistical Restoration Greek New Testament, Center for New Testament Restoration (2022)",
            "CC BY 4.0",
            "https://greekcntr.org"),
        // The gloss attribution is added when the owner confirms it (open decision in PLAN.md).
    ];
}
