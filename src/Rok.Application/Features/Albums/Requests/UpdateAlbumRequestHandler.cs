using Rok.Application.Interfaces;
using Rok.Application.Interfaces.Repositories;
using Rok.Shared;
using Rok.Shared.Extensions;

namespace Rok.Application.Features.Albums.Requests;

public class UpdateAlbumRequest : IRequest<Result<bool>>
{
    public long Id { get; set; }

    public RepositoryConnectionKind Kind { get; init; } = RepositoryConnectionKind.Foreground;

    public PatchField<string?> MusicBrainzID { get; set; } = new();

    public PatchField<string?> ReleaseGroupMusicBrainzID { get; set; } = new();

    public PatchField<string?> Sales { get; set; } = new();

    public PatchField<string?> AudioDbID { get; set; } = new();

    public PatchField<string?> AudioDbArtistID { get; set; } = new();

    public PatchField<string?> AllMusicID { get; set; } = new();

    public PatchField<string?> DiscogsID { get; set; } = new();

    public PatchField<string?> MusicMozID { get; set; } = new();

    public PatchField<string?> LyricWikiID { get; set; } = new();

    public PatchField<string?> GeniusID { get; set; } = new();

    public PatchField<string?> WikipediaID { get; set; } = new();

    public PatchField<string?> WikidataID { get; set; } = new();

    public PatchField<string?> AmazonID { get; set; } = new();

    public PatchField<string?> Label { get; set; } = new();

    public PatchField<DateTime?> ReleaseDate { get; set; } = new();

    public PatchField<string?> Wikipedia { get; set; } = new();

    public PatchField<bool> IsLive { get; set; } = new();

    public PatchField<bool> IsBestOf { get; set; } = new();

    public PatchField<string?> Biography { get; set; } = new();

    public PatchField<bool> IsLock { get; set; } = new();

    public PatchField<string?> LastFmUrl { get; set; } = new();

    public PatchField<string?> ReleaseFormat { get; set; } = new();
}

public sealed class UpdateAlbumRequestValidator : Validator<UpdateAlbumRequest>
{
    public UpdateAlbumRequestValidator()
    {
        Rule(x => x.Id).GreaterThan(0L);
    }
}


public class UpdateAlbumRequestHandler(IAlbumRepository _albumRepository) : IRequestHandler<UpdateAlbumRequest, Result<bool>>
{
    public async Task<Result<bool>> Handle(UpdateAlbumRequest command, CancellationToken cancellationToken)
    {
        AlbumEntity? entity = await _albumRepository.GetByIdAsync(command.Id, command.Kind);
        if (entity is null)
            return Result<bool>.Fail(NotFoundError.ForEntity("Album", command.Id));

        bool identifierChanged = false;

        if (command.MusicBrainzID.TryGetValue(out string? musicBrainzID))
        {
            identifierChanged |= entity.MusicBrainzID.AreDifferent(musicBrainzID);
            entity.MusicBrainzID = musicBrainzID;
        }

        if (command.ReleaseGroupMusicBrainzID.TryGetValue(out string? releaseGroupMusicBrainzID))
        {
            identifierChanged |= entity.ReleaseGroupMusicBrainzID.AreDifferent(releaseGroupMusicBrainzID);
            entity.ReleaseGroupMusicBrainzID = releaseGroupMusicBrainzID;
        }

        if (command.Sales.TryGetValue(out string? sales))
            entity.Sales = sales;

        if (command.AudioDbID.TryGetValue(out string? audioDbID))
            entity.AudioDbID = audioDbID;

        if (command.AudioDbArtistID.TryGetValue(out string? audioDbArtistID))
            entity.AudioDbArtistID = audioDbArtistID;

        if (command.AllMusicID.TryGetValue(out string? allMusicID))
            entity.AllMusicID = allMusicID;

        if (command.DiscogsID.TryGetValue(out string? discogsID))
            entity.DiscogsID = discogsID;

        if (command.MusicMozID.TryGetValue(out string? musicMozID))
            entity.MusicMozID = musicMozID;

        if (command.LyricWikiID.TryGetValue(out string? lyricWikiID))
            entity.LyricWikiID = lyricWikiID;

        if (command.GeniusID.TryGetValue(out string? geniusID))
            entity.GeniusID = geniusID;

        if (command.WikipediaID.TryGetValue(out string? wikipediaID))
            entity.WikipediaID = wikipediaID;

        if (command.WikidataID.TryGetValue(out string? wikidataID))
            entity.WikidataID = wikidataID;

        if (command.AmazonID.TryGetValue(out string? amazonID))
            entity.AmazonID = amazonID;

        if (command.Label.TryGetValue(out string? label))
            entity.Label = label;

        if (command.Wikipedia.TryGetValue(out string? wikipedia))
            entity.Wikipedia = wikipedia;

        if (command.ReleaseDate.TryGetValue(out DateTime? releaseDate))
            entity.ReleaseDate = releaseDate;

        bool countersChanged = false;

        if (command.IsLive.TryGetValue(out bool isLive))
        {
            countersChanged |= entity.IsLive != isLive;
            entity.IsLive = isLive;
        }

        if (command.IsBestOf.TryGetValue(out bool isBestOf))
        {
            countersChanged |= entity.IsBestOf != isBestOf;
            entity.IsBestOf = isBestOf;
        }

        if (command.IsLock.TryGetValue(out bool isLock))
            entity.IsLock = isLock;

        if (command.LastFmUrl.TryGetValue(out string? lastFmUrl))
            entity.LastFmUrl = lastFmUrl;

        if (command.Biography.TryGetValue(out string? biography))
            entity.Biography = biography;

        if (command.ReleaseFormat.TryGetValue(out string? releaseFormat))
            entity.ReleaseFormat = releaseFormat;

        if (identifierChanged)
            entity.GetMetaDataLastAttempt = null;

        bool result = await _albumRepository.UpdateAsync(entity, command.Kind);

        if (!result)
            return Result<bool>.Fail(new OperationError("album.update_failed", "Failed to update album."));

        if (countersChanged)
            await _albumRepository.UpdateLibraryCountersAsync(entity.Id, command.Kind, cancellationToken);

        return Result<bool>.Ok(true);
    }
}