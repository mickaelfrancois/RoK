using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Rok.Application.Dto;
using Rok.Application.Features.EqualizerPresets.Requests;
using Rok.Application.Interfaces;
using Rok.Domain.Enums;
using Rok.ViewModels.Player;

namespace Rok.PresentationTests.ViewModels.Player;

public class EqualizerViewModelTests
{
    private readonly FakeMediator _mediator = new();
    private readonly Mock<IEqualizerPresetResolver> _resolver = new();

    private EqualizerViewModel BuildViewModel()
        => new(Mock.Of<IPlayerEngine>(), _resolver.Object, _mediator, NullLogger<EqualizerViewModel>.Instance);

    [Fact(DisplayName = "reset_saves_the_flat_curve_as_default_so_the_next_track_does_not_reload_the_old_preset")]
    public async Task ResetAsync_DefaultScope_PersistsFlatDefault()
    {
        // Arrange
        _mediator.Setup<SaveEqualizerPresetRequest, Result<bool>>().Returns(Result<bool>.Ok(true));
        EqualizerViewModel sut = BuildViewModel();
        await sut.ApplyBuiltinPresetAsync(EqualizerBuiltinPresets.Rock);

        // Act
        await sut.ResetAsync();

        // Assert
        SaveEqualizerPresetRequest saved = _mediator.Sent<SaveEqualizerPresetRequest>().Last();
        Assert.Equal(EqualizerScope.Default, saved.Scope);
        Assert.Equal(EqualizerBuiltinPresets.Flat.Key, saved.BuiltinPresetKey);
        Assert.All(saved.Bands, band => Assert.Equal(0f, band));
        Assert.Equal(EqualizerBuiltinPresets.Flat, sut.ActiveBuiltinPreset);
    }

    [Fact(DisplayName = "a_failed_save_does_not_mark_the_scope_as_active")]
    public async Task SavePresetAsync_SaveFails_KeepsPreviousScope()
    {
        // Arrange
        _resolver.Setup(r => r.ResolveAsync(It.IsAny<TrackDto>())).ReturnsAsync((EqualizerPresetDto?)null);
        _mediator.Setup<SaveEqualizerPresetRequest, Result<bool>>().Returns(Result<bool>.Fail(new OperationError("equalizer.save_failed", "boom")));
        EqualizerViewModel sut = BuildViewModel();
        await sut.ApplyPresetAsync(new TrackDto { Id = 3, AlbumId = 5 });

        // Act
        await sut.SavePresetAsync(EqualizerScope.Album);

        // Assert
        Assert.Equal(EqualizerScope.Default, sut.ActivePresetScope);
        Assert.False(sut.CanRemoveActivePreset);
    }

    [Fact(DisplayName = "a_successful_save_marks_the_scope_as_active")]
    public async Task SavePresetAsync_SaveSucceeds_MarksScope()
    {
        // Arrange
        _resolver.Setup(r => r.ResolveAsync(It.IsAny<TrackDto>())).ReturnsAsync((EqualizerPresetDto?)null);
        _mediator.Setup<SaveEqualizerPresetRequest, Result<bool>>().Returns(Result<bool>.Ok(true));
        EqualizerViewModel sut = BuildViewModel();
        await sut.ApplyPresetAsync(new TrackDto { Id = 3, AlbumId = 5 });

        // Act
        await sut.SavePresetAsync(EqualizerScope.Album);

        // Assert
        Assert.Equal(EqualizerScope.Album, sut.ActivePresetScope);
    }
}