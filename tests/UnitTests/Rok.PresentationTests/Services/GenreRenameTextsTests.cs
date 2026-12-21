using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Genres.Rename;
using Rok.Services;

namespace Rok.PresentationTests.Services;

public class GenreRenameTextsTests
{
    private static string Localize(string key) => key switch
    {
        GenreEditTextKeys.RenameChange => "{0} => {1}",
        GenreEditTextKeys.RenameCounts => "{0} files, {1} albums, {2} tracks",
        GenreEditTextKeys.CollisionHint => "{0} exists",
        GenreEditTextKeys.ResumeIntro => "Finish",
        GenreEditTextKeys.GenericError => "Generic",
        "genreRenameError_Collision" => "Taken",
        "artistRenameBlock_Locked" => "In use",
        _ => string.Empty
    };

    [Fact(DisplayName = "the_rename_prompt_gives_the_change_then_the_counts")]
    public void Prompt_GivesTheChangeThenTheCounts()
    {
        // Arrange
        GenreRenamePreview preview = new(5, "Hip Hop", "Hip-Hop", 12, 3, 40, [], null);

        // Act
        AlbumTagWritePrompt prompt = GenreRenameTexts.Prompt(preview, Localize);

        // Assert
        Assert.Equal(["Hip Hop => Hip-Hop"], prompt.Changes);
        Assert.Equal(["12 files, 3 albums, 40 tracks"], prompt.Notes);
        Assert.Empty(prompt.Blockers);
        Assert.False(prompt.IsResume);
        Assert.True(prompt.CanStart);
    }

    [Fact(DisplayName = "the_rename_prompt_cannot_start_when_a_file_is_blocked")]
    public void Prompt_WithBlockers_CannotStart()
    {
        // Arrange
        GenreRenamePreview preview = new(5, "Hip Hop", "Hip-Hop", 1, 1, 1, [new ArtistRenameBlocker("a.mp3", EArtistRenameBlock.Locked, null)], null);

        // Act
        AlbumTagWritePrompt prompt = GenreRenameTexts.Prompt(preview, Localize);

        // Assert
        Assert.Equal(["a.mp3 — In use"], prompt.Blockers);
        Assert.False(prompt.CanStart);
    }

    [Fact(DisplayName = "the_resume_prompt_only_carries_the_intro")]
    public void ResumePrompt_OnlyCarriesTheIntro()
    {
        // Act
        AlbumTagWritePrompt prompt = GenreRenameTexts.ResumePrompt(Localize);

        // Assert
        Assert.True(prompt.IsResume);
        Assert.Empty(prompt.Changes);
        Assert.Equal(["Finish"], prompt.Notes);
        Assert.True(prompt.CanStart);
    }

    [Fact(DisplayName = "the_collision_hint_gives_the_name_of_the_existing_genre")]
    public void CollisionHint_GivesTheExistingName()
    {
        // Act
        string hint = GenreRenameTexts.CollisionHint(new GenreRenameCollision(9, "Hip-Hop", 30), Localize);

        // Assert
        Assert.Equal("Hip-Hop exists", hint);
    }

    [Theory(DisplayName = "the_error_message_is_the_specific_text_or_the_generic_one")]
    [InlineData("genre.rename.collision", "Taken")]
    [InlineData("genre.rename.unchanged", "Generic")]
    [InlineData("unknown.code", "Generic")]
    [InlineData(null, "Generic")]
    public void ErrorMessage_FallsBackToTheGenericText(string? code, string expected)
    {
        // Act
        string message = GenreRenameTexts.ErrorMessage(code, Localize);

        // Assert
        Assert.Equal(expected, message);
    }
}