using Rok.Application.Features.LibraryHealth.Requests;

namespace Rok.ApplicationTests.Features.LibraryHealth.Replace;

public class AlbumReplacementRequestValidatorTests
{
    private static readonly IReadOnlyDictionary<long, string?> NoForced = new Dictionary<long, string?>();

    private static async Task<bool> IsValidPreviewAsync(long id, string folder)
    {
        ValidationResult result = await new PreviewAlbumReplacementRequestValidator().ValidateAsync(new PreviewAlbumReplacementRequest(id, folder, NoForced), CancellationToken.None);

        return result.IsValid;
    }

    private static async Task<bool> IsValidReplaceAsync(long id, string folder)
    {
        ValidationResult result = await new ReplaceAlbumFromRipRequestValidator().ValidateAsync(new ReplaceAlbumFromRipRequest(id, folder, NoForced, null, "key"), CancellationToken.None);

        return result.IsValid;
    }

    [Fact(DisplayName = "replacement_requests_accept_a_positive_id_and_a_folder")]
    public async Task Validate_ValidValues_Succeeds()
    {
        Assert.True(await IsValidPreviewAsync(1, "D:\\Rips\\Album"));
        Assert.True(await IsValidReplaceAsync(1, "D:\\Rips\\Album"));
    }

    [Theory(DisplayName = "replacement_requests_fail_when_the_album_id_is_not_positive")]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Validate_IdNotPositive_Fails(long id)
    {
        Assert.False(await IsValidPreviewAsync(id, "D:\\Rips\\Album"));
        Assert.False(await IsValidReplaceAsync(id, "D:\\Rips\\Album"));
    }

    [Theory(DisplayName = "replacement_requests_fail_when_the_rip_folder_is_blank")]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Validate_BlankFolder_Fails(string folder)
    {
        Assert.False(await IsValidPreviewAsync(1, folder));
        Assert.False(await IsValidReplaceAsync(1, folder));
    }
}