using Rok.Shared.Enums;
using Rok.Shared.Text;

namespace Rok.ApplicationTests.Shared;

public class TitleCasingTests
{
    [Theory(DisplayName = "title_case_matches_the_spec_table")]
    [InlineData("The Fires of Division", "The Fires of Division")]
    [InlineData("Set the World on Fire", "Set the World on Fire")]
    [InlineData("Too Dumb To Die", "Too Dumb to Die")]
    [InlineData("...And Justice for All", "...And Justice for All")]
    [InlineData("System Of A Down", "System of a Down")]
    [InlineData("I: The Weapon", "I: The Weapon")]
    [InlineData("When I'm Gone", "When I'm Gone")]
    [InlineData("Hey You", "Hey You")]
    [InlineData("Shallow Grave (live)", "Shallow Grave (Live)")]
    [InlineData("Bye Bye (feat. Dizzy Wright)", "Bye Bye (feat. Dizzy Wright)")]
    [InlineData("Nightfall in Middle Earth", "Nightfall in Middle Earth")]
    [InlineData("Uma Thurman", "Uma Thurman")]
    [InlineData("Dear God", "Dear God")]
    [InlineData("j'ai le blues de toi", "J'ai Le Blues De Toi")]
    [InlineData("Les wampas font la gueule", "Les Wampas Font La Gueule")]
    [InlineData("BLOOD, SWEAT & FEAR", "BLOOD, SWEAT & FEAR")]
    public void Apply_TitleCase_MatchesSpecTable(string input, string expected)
    {
        var result = TitleCasing.Apply(input, ETitleCasing.TitleCase);

        Assert.Equal(expected, result);
    }

    [Theory(DisplayName = "sentence_case_matches_the_spec_table")]
    [InlineData("The Fires of Division", "The fires of division")]
    [InlineData("Set the World on Fire", "Set the world on fire")]
    [InlineData("Too Dumb To Die", "Too dumb to die")]
    [InlineData("...And Justice for All", "...And justice for all")]
    [InlineData("System Of A Down", "System of a down")]
    [InlineData("I: The Weapon", "I: The weapon")]
    [InlineData("When I'm Gone", "When I'm gone")]
    [InlineData("Hey You", "Hey you")]
    [InlineData("Shallow Grave (live)", "Shallow grave (live)")]
    [InlineData("Bye Bye (feat. Dizzy Wright)", "Bye bye (feat. Dizzy Wright)")]
    [InlineData("Nightfall in Middle Earth", "Nightfall in middle earth")]
    [InlineData("Uma Thurman", "Uma thurman")]
    [InlineData("Dear God", "Dear god")]
    [InlineData("j'ai le blues de toi", "J'ai le blues de toi")]
    [InlineData("Les wampas font la gueule", "Les wampas font la gueule")]
    [InlineData("BLOOD, SWEAT & FEAR", "BLOOD, SWEAT & FEAR")]
    public void Apply_SentenceCase_MatchesSpecTable(string input, string expected)
    {
        var result = TitleCasing.Apply(input, ETitleCasing.SentenceCase);

        Assert.Equal(expected, result);
    }

    [Theory(DisplayName = "as_tagged_returns_the_same_reference")]
    [InlineData("The Fires of Division")]
    [InlineData("Too Dumb To Die")]
    [InlineData("j'ai le blues de toi")]
    [InlineData("Les wampas font la gueule")]
    [InlineData("BLOOD, SWEAT & FEAR")]
    [InlineData("Bye Bye (feat. Dizzy Wright)")]
    public void Apply_AsTagged_ReturnsSameReference(string input)
    {
        var result = TitleCasing.Apply(input, ETitleCasing.AsTagged);

        Assert.Same(input, result);
    }

    [Theory(DisplayName = "null_empty_and_blank_values_are_returned_untouched")]
    [InlineData(ETitleCasing.SentenceCase)]
    [InlineData(ETitleCasing.TitleCase)]
    public void Apply_NullEmptyOrBlank_ReturnsValueUnchanged(ETitleCasing mode)
    {
        Assert.Null(TitleCasing.Apply(null, mode));
        Assert.Equal(string.Empty, TitleCasing.Apply(string.Empty, mode));
        Assert.Equal("   ", TitleCasing.Apply("   ", mode));
    }

    [Theory(DisplayName = "preserved_words_are_kept_in_sentence_case")]
    [InlineData("Live At A.W.O.L. Tonight", "Live at A.W.O.L. tonight")]
    [InlineData("Back In Black By AC/DC", "Back in black by AC/DC")]
    [InlineData("Some R&B Song", "Some R&B song")]
    [InlineData("The 21st Century", "The 21st century")]
    [InlineData("The iAuthority Report", "The iAuthority report")]
    [InlineData("Meet McCall Today", "Meet McCall today")]
    [InlineData("Chapter XVIII Begins", "Chapter XVIII begins")]
    [InlineData("Part IV Ends", "Part IV ends")]
    [InlineData("A Mix Of Things", "A mix of things")]
    [InlineData("What Did You Do", "What did you do")]
    [InlineData("I'll Be There", "I'll be there")]
    [InlineData("They Said I've Won", "They said I've won")]
    [InlineData("Maybe I'd Go", "Maybe I'd go")]
    public void Apply_SentenceCase_PreservesSpecialWords(string input, string expected)
    {
        var result = TitleCasing.Apply(input, ETitleCasing.SentenceCase);

        Assert.Equal(expected, result);
    }

    [Theory(DisplayName = "preserved_words_are_kept_in_title_case")]
    [InlineData("live at A.W.O.L. tonight", "Live at A.W.O.L. Tonight")]
    [InlineData("back in black by AC/DC", "Back in Black by AC/DC")]
    [InlineData("some R&B song", "Some R&B Song")]
    [InlineData("the 21st century", "The 21st Century")]
    [InlineData("the iAuthority report", "The iAuthority Report")]
    [InlineData("meet McCall today", "Meet McCall Today")]
    [InlineData("chapter XVIII begins", "Chapter XVIII Begins")]
    [InlineData("a mix of things", "A Mix of Things")]
    [InlineData("what did you do", "What Did You Do")]
    [InlineData("i'll be there", "I'll Be There")]
    public void Apply_TitleCase_PreservesSpecialWords(string input, string expected)
    {
        var result = TitleCasing.Apply(input, ETitleCasing.TitleCase);

        Assert.Equal(expected, result);
    }

    [Theory(DisplayName = "dash_and_colon_separators_start_a_new_segment")]
    [InlineData(ETitleCasing.SentenceCase, "Intro - the end", "Intro - The end")]
    [InlineData(ETitleCasing.TitleCase, "Intro - the end", "Intro - The End")]
    [InlineData(ETitleCasing.SentenceCase, "Part One: the Beginning", "Part one: The beginning")]
    [InlineData(ETitleCasing.TitleCase, "part one: the beginning", "Part One: The Beginning")]
    public void Apply_Separator_CapitalizesNextWord(ETitleCasing mode, string input, string expected)
    {
        var result = TitleCasing.Apply(input, mode);

        Assert.Equal(expected, result);
    }

    [Theory(DisplayName = "feat_marker_and_everything_after_are_untouched")]
    [InlineData(ETitleCasing.SentenceCase, "Some Song ft. dj SOMEONE and friends", "Some song ft. dj SOMEONE and friends")]
    [InlineData(ETitleCasing.TitleCase, "some song ft. dj SOMEONE and friends", "Some Song ft. dj SOMEONE and friends")]
    [InlineData(ETitleCasing.SentenceCase, "Some Song (FT. someone else)", "Some song (FT. someone else)")]
    [InlineData(ETitleCasing.TitleCase, "some song (Feat. someone else)", "Some Song (Feat. someone else)")]
    [InlineData(ETitleCasing.TitleCase, "some song [ft. someone]", "Some Song [ft. someone]")]
    public void Apply_FeatMarker_LeavesTheRestUntouched(ETitleCasing mode, string input, string expected)
    {
        var result = TitleCasing.Apply(input, mode);

        Assert.Equal(expected, result);
    }

    [Theory(DisplayName = "resolve_effective_follows_choice_then_language")]
    [InlineData(ETitleCasing.AsTagged, "en-US", "en", ETitleCasing.AsTagged)]
    [InlineData(ETitleCasing.SentenceCase, "en-US", "en", ETitleCasing.SentenceCase)]
    [InlineData(ETitleCasing.TitleCase, "fr-FR", "fr", ETitleCasing.TitleCase)]
    [InlineData(null, "en-US", null, ETitleCasing.TitleCase)]
    [InlineData(null, "fr-FR", "en", ETitleCasing.SentenceCase)]
    [InlineData(null, "es-ES", "en", ETitleCasing.SentenceCase)]
    [InlineData(null, "uk-UA", "en", ETitleCasing.SentenceCase)]
    [InlineData(null, "System", "en", ETitleCasing.TitleCase)]
    [InlineData(null, "System", "en-GB", ETitleCasing.TitleCase)]
    [InlineData(null, "System", "fr", ETitleCasing.SentenceCase)]
    [InlineData(null, "System", "de", ETitleCasing.SentenceCase)]
    [InlineData(null, "System", null, ETitleCasing.SentenceCase)]
    [InlineData(null, null, "en", ETitleCasing.TitleCase)]
    [InlineData(null, null, null, ETitleCasing.SentenceCase)]
    public void ResolveEffective_ReturnsExpectedMode(
        ETitleCasing? choice,
        string? optionLanguage,
        string? uiLanguage,
        ETitleCasing expected)
    {
        var result = TitleCasing.ResolveEffective(choice, optionLanguage, uiLanguage);

        Assert.Equal(expected, result);
    }
}