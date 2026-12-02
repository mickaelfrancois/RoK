using System.Text;
using Rok.Infrastructure.Social;

namespace Rok.Infrastructure.UnitTests.Social;

public class DiscordRichPresenceServiceTests
{
    [Fact(DisplayName = "short_text_is_kept_as_is")]
    public void TruncateUtf8_ShortText_IsKeptAsIs()
    {
        // Arrange
        const string value = "Radio Nova";

        // Act
        string result = DiscordRichPresenceService.TruncateUtf8(value, 128);

        // Assert
        Assert.Equal(value, result);
    }

    [Fact(DisplayName = "multibyte_text_is_cut_to_128_utf8_bytes_on_a_character_boundary")]
    public void TruncateUtf8_MultibyteText_IsCutTo128Utf8BytesOnACharacterBoundary()
    {
        // Arrange
        string value = new('é', 100);

        // Act
        string result = DiscordRichPresenceService.TruncateUtf8(value, 128);

        // Assert
        Assert.Equal(64, result.Length);
        Assert.Equal(128, Encoding.UTF8.GetByteCount(result));
    }

    [Fact(DisplayName = "surrogate_pair_is_never_split")]
    public void TruncateUtf8_SurrogatePair_IsNeverSplit()
    {
        // Arrange
        string value = new string('a', 126) + "\U0001F3B5";

        // Act
        string result = DiscordRichPresenceService.TruncateUtf8(value, 128);

        // Assert
        Assert.Equal(new string('a', 126), result);
    }
}