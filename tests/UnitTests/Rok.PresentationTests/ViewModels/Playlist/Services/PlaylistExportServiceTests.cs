using CleanArch.DevKit.Mediator.Results;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Dto;
using Rok.Application.Features.Playlists.Requests;
using Rok.Application.Messages;
using Rok.Services;
using Rok.ViewModels.Playlist.Services;

namespace Rok.PresentationTests.ViewModels.Playlist.Services;

public class PlaylistExportServiceTests
{
    private readonly FakeMediator _mediator = new();
    private readonly Mock<IPlaylistExportPrompts> _prompts = new();
    private readonly IMessenger _messenger = new Messenger();

    private readonly Mock<IStringResourceProvider> _strings = new();

    private PlaylistExportService BuildService()
        => new(_mediator, _prompts.Object, _messenger, _strings.Object, NullLogger<PlaylistExportService>.Instance);

    [Fact(DisplayName = "export_notifications_use_resource_strings")]
    public async Task Export_notifications_use_resource_strings()
    {
        // Arrange
        _strings.Setup(s => s.GetString("playlistExportSuccess")).Returns("exported-text");
        _strings.Setup(s => s.GetString("playlistExportFailed")).Returns("failed-text");
        _prompts.Setup(p => p.PickSavePathAsync(It.IsAny<string>())).ReturnsAsync("X:\\out.m3u8");
        List<string> messages = [];
        _messenger.Subscribe<ShowNotificationMessage>(m => messages.Add(m.Message));
        PlaylistHeaderDto playlist = new() { Id = 1, Name = "Mix", Type = 1 };
        PlaylistExportService sut = BuildService();

        // Act
        _mediator.Setup<ExportPlaylistRequest, Result>().Returns(Result.Ok());
        await sut.RunAsync(playlist, CancellationToken.None);
        _mediator.Setup<ExportPlaylistRequest, Result>().Returns(Result.Fail(new Rok.Application.Errors.OperationError("export.failed", "boom")));
        await sut.RunAsync(playlist, CancellationToken.None);

        // Assert
        Assert.Equal(["exported-text", "failed-text"], messages);
    }

    [Fact(DisplayName = "shows_warning_dialog_for_smart_playlist_before_picker")]
    public async Task Shows_warning_dialog_for_smart_playlist_before_picker()
    {
        // Arrange
        _prompts.Setup(p => p.ConfirmSmartPlaylistExportAsync()).ReturnsAsync(true);
        _prompts.Setup(p => p.PickSavePathAsync(It.IsAny<string>())).ReturnsAsync("X:\\out.m3u8");
        _mediator.Setup<ExportPlaylistRequest, Result>().Returns(Result.Ok());

        PlaylistHeaderDto playlist = new() { Id = 1, Name = "Smart", Type = 0 };
        PlaylistExportService sut = BuildService();

        // Act
        await sut.RunAsync(playlist, CancellationToken.None);

        // Assert
        _prompts.Verify(p => p.ConfirmSmartPlaylistExportAsync(), Times.Once);
        _prompts.Verify(p => p.PickSavePathAsync(It.IsAny<string>()), Times.Once);
    }

    [Fact(DisplayName = "does_not_show_warning_for_classic_playlist")]
    public async Task Does_not_show_warning_for_classic_playlist()
    {
        // Arrange
        _prompts.Setup(p => p.PickSavePathAsync(It.IsAny<string>())).ReturnsAsync("X:\\out.m3u8");
        _mediator.Setup<ExportPlaylistRequest, Result>().Returns(Result.Ok());

        PlaylistHeaderDto playlist = new() { Id = 1, Name = "Classic", Type = 1 };
        PlaylistExportService sut = BuildService();

        // Act
        await sut.RunAsync(playlist, CancellationToken.None);

        // Assert
        _prompts.Verify(p => p.ConfirmSmartPlaylistExportAsync(), Times.Never);
    }

    [Fact(DisplayName = "does_not_call_handler_when_dialog_cancelled")]
    public async Task Does_not_call_handler_when_dialog_cancelled()
    {
        // Arrange
        _prompts.Setup(p => p.ConfirmSmartPlaylistExportAsync()).ReturnsAsync(false);

        PlaylistHeaderDto playlist = new() { Id = 1, Name = "Smart", Type = 0 };
        PlaylistExportService sut = BuildService();

        // Act
        await sut.RunAsync(playlist, CancellationToken.None);

        // Assert
        _prompts.Verify(p => p.PickSavePathAsync(It.IsAny<string>()), Times.Never);
        Assert.Empty(_mediator.Sent<ExportPlaylistRequest>());
    }

    [Fact(DisplayName = "does_not_call_handler_when_picker_cancelled")]
    public async Task Does_not_call_handler_when_picker_cancelled()
    {
        // Arrange
        _prompts.Setup(p => p.PickSavePathAsync(It.IsAny<string>())).ReturnsAsync((string?)null);

        PlaylistHeaderDto playlist = new() { Id = 1, Name = "Mix", Type = 1 };
        PlaylistExportService sut = BuildService();

        // Act
        await sut.RunAsync(playlist, CancellationToken.None);

        // Assert
        Assert.Empty(_mediator.Sent<ExportPlaylistRequest>());
    }

    [Fact(DisplayName = "passes_chosen_path_to_export_command")]
    public async Task Passes_chosen_path_to_export_command()
    {
        // Arrange
        _prompts.Setup(p => p.PickSavePathAsync(It.IsAny<string>())).ReturnsAsync("X:\\final.m3u8");
        _mediator.Setup<ExportPlaylistRequest, Result>().Returns(Result.Ok());

        PlaylistHeaderDto playlist = new() { Id = 42, Name = "Mix", Type = 1 };
        PlaylistExportService sut = BuildService();

        // Act
        await sut.RunAsync(playlist, CancellationToken.None);

        // Assert
        ExportPlaylistRequest sent = Assert.Single(_mediator.Sent<ExportPlaylistRequest>());
        Assert.Equal(42, sent.PlaylistId);
        Assert.Equal("X:\\final.m3u8", sent.FilePath);
    }
}