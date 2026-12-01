using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Dto;
using Rok.Application.Interfaces;
using Rok.Application.Player;
using Rok.Services;
using Rok.ViewModels.Playlist;
using Rok.ViewModels.Playlist.Services;

namespace Rok.PresentationTests.ViewModels.Playlist;

public class PlaylistViewModelTests
{
    private sealed class RecordingNavigationService() : NavigationService(Mock.Of<ITelemetryClient>())
    {
        public List<long?> EditedPlaylists { get; } = [];

        public override void NavigateToSmartPlaylistEditor(long? playlistId) => EditedPlaylists.Add(playlistId);
    }

    private static T Placeholder<T>()
        where T : class => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    private static PlaylistViewModel Build(NavigationService navigation) => new(
        Mock.Of<IBackdropLoader>(),
        navigation,
        Mock.Of<IPlayerService>(),
        Placeholder<Windows.ApplicationModel.Resources.ResourceLoader>(),
        Placeholder<PlaylistDataLoader>(),
        Placeholder<PlaylistPictureService>(),
        Placeholder<PlaylistUpdateService>(),
        Placeholder<PlaylistGenerationService>(),
        Placeholder<PlaylistExportService>(),
        NullLogger<PlaylistViewModel>.Instance);

    [Fact(DisplayName = "edit_rules_command_navigates_to_editor")]
    public void EditRulesCommand_NavigatesToEditorWithPlaylistId()
    {
        RecordingNavigationService navigation = new();
        PlaylistViewModel sut = Build(navigation);
        sut.SetData(new PlaylistHeaderDto { Id = 17 });

        sut.EditRulesCommand.Execute(null);

        Assert.Equal<long?>(17, Assert.Single(navigation.EditedPlaylists));
    }

    [Fact(DisplayName = "edit_rules_command_ignores_an_unsaved_playlist")]
    public void EditRulesCommand_WithoutId_DoesNothing()
    {
        RecordingNavigationService navigation = new();
        PlaylistViewModel sut = Build(navigation);

        sut.EditRulesCommand.Execute(null);

        Assert.Empty(navigation.EditedPlaylists);
    }
}