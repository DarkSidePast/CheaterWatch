namespace CheaterWatch.Core.Models;

public sealed record SessionRecord(
    Guid Id,
    string Game,
    string? ExternalSessionId,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? EndedAtUtc)
{
    public string DetectionSource { get; init; } = "Manual";
}
