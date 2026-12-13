using CommunityToolkit.Mvvm.ComponentModel;

namespace Rok.Pages.OptionsSections;

/// <summary>One address of the web API as shown in the reference: its text and the state of its test button.</summary>
public sealed class ApiRouteRow : ObservableObject
{
    private bool _canTest;

    /// <summary>Creates a row.</summary>
    /// <param name="title">The method and the full path.</param>
    /// <param name="description">The translated description.</param>
    /// <param name="testPath">The path opened by the test button.</param>
    /// <param name="canTest">Whether the test button is usable.</param>
    public ApiRouteRow(string title, string description, string testPath, bool canTest)
    {
        Title = title;
        Description = description;
        TestPath = testPath;
        _canTest = canTest;
    }

    /// <summary>Gets the method and the full path.</summary>
    public string Title { get; }

    /// <summary>Gets the translated description.</summary>
    public string Description { get; }

    /// <summary>Gets the path opened by the test button.</summary>
    public string TestPath { get; }

    /// <summary>Gets or sets a value indicating whether the test button is usable.</summary>
    public bool CanTest
    {
        get => _canTest;
        set => SetProperty(ref _canTest, value);
    }
}

/// <summary>One command of the command line as shown in the reference.</summary>
/// <param name="Command">The command, as typed.</param>
/// <param name="Description">The translated description.</param>
public sealed record CommandLineRow(string Command, string Description);