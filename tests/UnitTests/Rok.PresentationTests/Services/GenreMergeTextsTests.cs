using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Genres.Merge;
using Rok.Application.Features.Genres.Rename;
using Rok.Services;

namespace Rok.PresentationTests.Services;

public class GenreMergeTextsTests
{
    private static string Localize(string key) => key switch
    {
        GenreEditTextKeys.MergeChange => "{0} into {1}",
        GenreEditTextKeys.MergeCounts => "{0} files, {1} tracks, {2} albums, {3} artists",
        GenreEditTextKeys.MergePlaylists => "{0} playlists name them",
        GenreEditTextKeys.MergeCollisionIntro => "{0} exists ({1} tracks), {2} goes into it",
        GenreEditTextKeys.GenericError => "Generic",
        "genreMergeError_SameGenre" => "Same",
        "artistRenameBlock_Locked" => "In use",
        _ => string.Empty
    };

    private static GenreMergePreview Preview(int playlists, params ArtistRenameBlocker[] blockers)
        => new(5, "Hip Hop", 9, "Hip-Hop", 12, 40, 3, 2, playlists, blockers);

    [Fact(DisplayName = "the_merge_prompt_gives_the_change_then_the_counts")]
    public void Prompt_GivesTheChangeThenTheCounts()
    {
        // Act
        AlbumTagWritePrompt prompt = GenreMergeTexts.Prompt(Preview(0), null, Localize);

        // Assert
        Assert.Equal(["Hip Hop into Hip-Hop"], prompt.Changes);
        Assert.Equal(["12 files, 40 tracks, 3 albums, 2 artists"], prompt.Notes);
        Assert.True(prompt.CanStart);
    }

    [Fact(DisplayName = "the_merge_prompt_mentions_the_smart_playlists_that_name_a_genre_without_saying_they_are_modified")]
    public void Prompt_WithPlaylists_AddsTheirCount()
    {
        // Act
        AlbumTagWritePrompt prompt = GenreMergeTexts.Prompt(Preview(2), null, Localize);

        // Assert
        Assert.Equal(["12 files, 40 tracks, 3 albums, 2 artists", "2 playlists name them"], prompt.Notes);
    }

    [Fact(DisplayName = "the_merge_prompt_starts_its_notes_with_the_intro_when_there_is_one")]
    public void Prompt_WithIntro_PutsTheIntroFirst()
    {
        // Act
        AlbumTagWritePrompt prompt = GenreMergeTexts.Prompt(Preview(0), "Because of the name", Localize);

        // Assert
        Assert.Equal("Because of the name", prompt.Notes[0]);
        Assert.Equal(2, prompt.Notes.Count);
    }

    [Fact(DisplayName = "the_merge_prompt_cannot_start_when_a_file_is_blocked")]
    public void Prompt_WithBlockers_CannotStart()
    {
        // Act
        AlbumTagWritePrompt prompt = GenreMergeTexts.Prompt(Preview(0, new ArtistRenameBlocker("a.mp3", EArtistRenameBlock.Locked, null)), null, Localize);

        // Assert
        Assert.Equal(["a.mp3 — In use"], prompt.Blockers);
        Assert.False(prompt.CanStart);
    }

    [Fact(DisplayName = "the_collision_intro_gives_the_existing_name_its_tracks_and_the_merged_genre")]
    public void CollisionIntro_GivesNameTracksAndSource()
    {
        // Act
        string intro = GenreMergeTexts.CollisionIntro(new GenreRenameCollision(9, "Hip-Hop", 30), "Hip Hop", Localize);

        // Assert
        Assert.Equal("Hip-Hop exists (30 tracks), Hip Hop goes into it", intro);
    }

    [Theory(DisplayName = "the_merge_error_message_is_the_specific_text_or_the_generic_one")]
    [InlineData("genre.merge.same_genre", "Same")]
    [InlineData("genre.merge.pending", "Generic")]
    [InlineData(null, "Generic")]
    public void ErrorMessage_FallsBackToTheGenericText(string? code, string expected)
    {
        // Act
        string message = GenreMergeTexts.ErrorMessage(code, Localize);

        // Assert
        Assert.Equal(expected, message);
    }
}