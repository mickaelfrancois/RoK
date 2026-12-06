using Rok.Application.Features.LibraryHealth.Replace;

namespace Rok.Services;

/// <summary>What the library health screen gets back when it asks what replacing an album by a rip would do.</summary>
/// <param name="Preview">The preview, or <see langword="null"/> when the request was refused.</param>
/// <param name="ErrorCode">The code of the refusal, or <see langword="null"/> when there is a preview.</param>
/// <param name="ErrorMessage">The detail of the refusal, or <see langword="null"/> when there is a preview.</param>
public sealed record AlbumReplacementPreviewResult(AlbumReplacementPreview? Preview, string? ErrorCode, string? ErrorMessage);

/// <summary>What the library health screen gets back when it replaces an album by a rip.</summary>
/// <param name="Outcome">What was done, or <see langword="null"/> when the request was refused or failed.</param>
/// <param name="ErrorCode">The code of the refusal, or <see langword="null"/> when the album was replaced.</param>
/// <param name="ErrorMessage">The detail of the refusal, or <see langword="null"/> when the album was replaced.</param>
public sealed record AlbumReplacementApplyResult(AlbumReplacementOutcome? Outcome, string? ErrorCode, string? ErrorMessage);