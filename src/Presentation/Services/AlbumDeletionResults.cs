using Rok.Application.Features.LibraryHealth.Deletion;

namespace Rok.Services;

/// <summary>What the library health screen gets back when it asks what deleting an album would do.</summary>
/// <param name="Preview">The preview, or <see langword="null"/> when the request was refused.</param>
/// <param name="ErrorCode">The code of the refusal, or <see langword="null"/> when there is a preview.</param>
public sealed record AlbumDeletionPreviewResult(AlbumDeletionPreview? Preview, string? ErrorCode);

/// <summary>What the library health screen gets back when it deletes the files of an album.</summary>
/// <param name="Outcome">What was done, or <see langword="null"/> when the request was refused.</param>
/// <param name="ErrorCode">The code of the refusal, or <see langword="null"/> when the request ran.</param>
public sealed record AlbumDeletionResult(AlbumDeletionOutcome? Outcome, string? ErrorCode);