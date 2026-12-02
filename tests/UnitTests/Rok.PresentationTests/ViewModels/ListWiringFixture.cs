using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Rok.Application.Features.Playlists.PlaylistMenu;
using Rok.Application.Interfaces;
using Rok.Application.Options;
using Rok.Application.Player;
using Rok.Infrastructure.Files;
using Rok.Services;

namespace Rok.PresentationTests.ViewModels;

/// <summary>
/// The real registrations of <see cref="DependencyInjection.AddLogic"/>, completed with fakes for the services
/// that live in the other layers. Wiring bugs (lifetimes, shared instances) only show on the resolved graph.
/// </summary>
internal sealed class ListWiringFixture : IDisposable
{
    public FakeMediator Mediator { get; } = new();

    public CountingMessenger Messenger { get; } = new();

    public ServiceProvider Provider { get; }

    public ListWiringFixture()
    {
        ServiceCollection services = new();
        services.AddLogging();
        services.AddSingleton<IMediator>(Mediator);
        services.AddSingleton<IMessenger>(Messenger);
        services.AddSingleton(Mock.Of<ITelemetryClient>());
        services.AddSingleton<IAppOptions>(new AppOptions { CachePath = Path.GetTempPath() });
        services.AddSingleton<BackdropPicture>();
        services.AddSingleton(Mock.Of<IResourceService>());
        services.AddSingleton(Mock.Of<IPlayerService>());
        services.AddSingleton(TimeProvider.System);
        services.AddLogic();
        ReplaceWindowsServices(services);
        FakeMissingInterfaces(services);

        Provider = services.BuildServiceProvider();
    }

    public void Dispose() => Provider.Dispose();

    /// <summary>Swaps the services that need the WinUI runtime (unavailable in the test host) for mocks.</summary>
    private static void ReplaceWindowsServices(ServiceCollection services)
    {
        services.AddSingleton(Mock.Of<IStringResourceProvider>());
        services.AddSingleton(Mock.Of<IDialogService>());
        services.AddSingleton(Mock.Of<IBackdropLoader>());
        services.AddSingleton(Mock.Of<IPlaylistMenuService>());
    }

    /// <summary>Registers a loose mock for every interface the registered classes need and nobody provides.</summary>
    private static void FakeMissingInterfaces(ServiceCollection services)
    {
        for (int pass = 0; pass < 4; pass++)
        {
            HashSet<Type> registered = services.Select(d => d.ServiceType).ToHashSet();
            List<Type> missing = services
                .Select(d => d.ImplementationType)
                .OfType<Type>()
                .SelectMany(t => t.GetConstructors())
                .SelectMany(c => c.GetParameters())
                .Select(p => p.ParameterType)
                .Where(t => t.IsInterface && !t.IsGenericType && !registered.Contains(t))
                .Distinct()
                .ToList();

            foreach (Type type in missing)
                services.AddSingleton(type, ((IMocked)Activator.CreateInstance(typeof(MockHolder<>).MakeGenericType(type))!).Object);
        }
    }

    private interface IMocked
    {
        object Object { get; }
    }

    private sealed class MockHolder<T> : IMocked
        where T : class
    {
        public object Object { get; } = new Mock<T>().Object;
    }
}