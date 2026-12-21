using Microsoft.UI;
using Microsoft.UI.Xaml.Controls;
using Rok.Application.Features.Albums.Edit;
using Rok.Application.Features.Artists.Merge;
using Rok.Application.Features.Artists.Rename;
using Rok.Application.Features.Tracks.Services;
using Rok.Dialogs;
using Rok.ViewModels.LibraryHealth;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.Text;

namespace Rok.Services;

public sealed class DialogService(ResourceLoader resourceLoader, ITranslateService translateService) : IDialogService
{
    public async Task<AlbumEditValues?> ShowEditAlbumAsync(AlbumEditValues current, AlbumTaggedFieldsMode taggedMode, AlbumEditSuggestions suggestions, Func<AlbumEditValues, Task<string?>> validateAsync)
    {
        EditAlbumDialog dialog = new()
        {
            IsBestOf = current.IsBestOf,
            IsLive = current.IsLive,
            IsCompilation = current.IsCompilation,
            MusicBrainzID = current.MusicBrainzID,
            ReleaseGroupMusicBrainzId = current.ReleaseGroupMusicBrainzID,
            IsLock = current.IsLock,
            Biography = current.Biography,
            LastFmUrl = current.LastFmUrl,
            Label = current.Label,
            ReleaseFormat = current.ReleaseFormat,

            XamlRoot = App.MainWindow.Content.XamlRoot
        };

        dialog.ApplyMode(taggedMode);
        dialog.ApplyGenreLock(current.GenreLocked);
        dialog.SetSuggestions(suggestions);
        dialog.NameText = current.Name ?? string.Empty;
        dialog.ArtistText = current.ArtistName ?? string.Empty;
        dialog.YearText = current.Year ?? string.Empty;
        dialog.GenreText = current.GenreName ?? string.Empty;

        if (taggedMode != AlbumTaggedFieldsMode.Hidden)
        {
            dialog.PrimaryButtonClick += async (_, args) =>
            {
                ContentDialogButtonClickDeferral deferral = args.GetDeferral();

                try
                {
                    dialog.SetBusy(true);

                    string? error = await validateAsync(new AlbumEditValues
                    {
                        Name = dialog.NameText,
                        ArtistName = dialog.ArtistText,
                        Year = dialog.YearText,
                        GenreName = dialog.GenreText
                    });

                    if (error is not null)
                    {
                        args.Cancel = true;
                        dialog.ShowError(error);
                    }
                }
                finally
                {
                    dialog.SetBusy(false);
                    deferral.Complete();
                }
            };
        }

        ContentDialogResult result = await dialog.ShowAsync();

        if (result != ContentDialogResult.Primary)
            return null;

        return new AlbumEditValues
        {
            Name = dialog.NameText,
            ArtistName = dialog.ArtistText,
            Year = dialog.YearText,
            GenreName = dialog.GenreText,
            IsBestOf = dialog.IsBestOf,
            IsLive = dialog.IsLive,
            IsCompilation = dialog.IsCompilation,
            MusicBrainzID = dialog.MusicBrainzID,
            ReleaseGroupMusicBrainzID = dialog.ReleaseGroupMusicBrainzId,
            IsLock = dialog.IsLock,
            Biography = dialog.Biography,
            LastFmUrl = dialog.LastFmUrl,
            Label = dialog.Label,
            ReleaseFormat = dialog.ReleaseFormat
        };
    }

    public async Task<AlbumTagWriteOutcome?> ShowAlbumTagWriteAsync(AlbumTagWritePrompt prompt, Func<IProgress<ArtistRenameProgress>, Task<AlbumTagWriteAttempt>> writeAsync)
    {
        AlbumTagWriteDialog dialog = new(prompt, resourceLoader)
        {
            XamlRoot = App.MainWindow.Content.XamlRoot
        };

        AlbumTagWriteOutcome? last = null;

        dialog.PrimaryButtonClick += async (_, args) =>
        {
            ContentDialogButtonClickDeferral deferral = args.GetDeferral();

            try
            {
                dialog.SetRunning(true);

                IProgress<ArtistRenameProgress> progress = new Progress<ArtistRenameProgress>(dialog.ReportProgress);
                AlbumTagWriteAttempt attempt = await writeAsync(progress);

                if (attempt.Outcome?.State is EArtistRenameState.Completed or EArtistRenameState.Partial)
                    last = attempt.Outcome;

                if (attempt.Outcome?.State == EArtistRenameState.Completed)
                    return;

                args.Cancel = true;
                dialog.ShowAttempt(attempt);
            }
            finally
            {
                dialog.SetRunning(false);
                deferral.Complete();
            }
        };

        await dialog.ShowAsync();

        return last;
    }

    public async Task<AlbumTagWriteOutcome?> ShowMergeAlbumsAsync(AlbumMergeDialogRequest request, AlbumMergeDialogActions actions)
    {
        MergeAlbumDialog dialog = new(request, actions, resourceLoader)
        {
            XamlRoot = App.MainWindow.Content.XamlRoot
        };

        AlbumTagWriteOutcome? last = null;

        dialog.PrimaryButtonClick += async (_, args) =>
        {
            ContentDialogButtonClickDeferral deferral = args.GetDeferral();

            try
            {
                (long SourceId, long TargetId)? pair = dialog.CurrentPair();

                if (pair is null)
                {
                    args.Cancel = true;
                    return;
                }

                dialog.SetRunning(true);

                IProgress<ArtistRenameProgress> progress = new Progress<ArtistRenameProgress>(dialog.ReportProgress);
                AlbumTagWriteAttempt attempt = await actions.MergeAsync(pair.Value.SourceId, pair.Value.TargetId, dialog.ShiftDiscs, progress);

                if (attempt.Outcome?.State is EArtistRenameState.Completed or EArtistRenameState.Partial)
                    last = attempt.Outcome;

                if (attempt.Outcome?.State == EArtistRenameState.Completed)
                    return;

                args.Cancel = true;
                dialog.ShowAttempt(attempt);
            }
            finally
            {
                dialog.SetRunning(false);
                deferral.Complete();
            }
        };

        await dialog.ShowAsync();

        return last;
    }

    public async Task ShowReplaceAlbumAsync(ReplaceAlbumDialogViewModel viewModel)
    {
        ReplaceAlbumDialog dialog = new(viewModel)
        {
            XamlRoot = App.MainWindow.Content.XamlRoot
        };

        dialog.PrimaryButtonClick += async (_, args) =>
        {
            ContentDialogButtonClickDeferral deferral = args.GetDeferral();

            try
            {
                if (!await viewModel.ImportAsync())
                    args.Cancel = true;
            }
            finally
            {
                deferral.Complete();
            }
        };

        await dialog.ShowAsync();
    }

    public async Task<ArtistEditValues?> ShowEditArtistAsync(ArtistEditValues current, ArtistNameMode nameMode, ArtistEditSuggestions suggestions, Func<ArtistEditValues, Task<ArtistEditError?>> validateAsync, Func<string, string?> duplicateHint)
    {
        EditArtistDialog dialog = new()
        {
            NameMode = nameMode,
            Countries = suggestions.Countries,
            GenreSuggestions = suggestions.Genres,
            DuplicateHint = duplicateHint,

            XamlRoot = App.MainWindow.Content.XamlRoot
        };

        dialog.Load(current);

        dialog.PrimaryButtonClick += async (_, args) =>
        {
            ContentDialogButtonClickDeferral deferral = args.GetDeferral();

            try
            {
                dialog.SetBusy(true);

                ArtistEditError? error = await validateAsync(dialog.ReadValues());

                if (error is not null)
                {
                    args.Cancel = true;
                    dialog.ShowFieldError(error);
                }
            }
            finally
            {
                dialog.SetBusy(false);
                deferral.Complete();
            }
        };

        ContentDialogResult result = await dialog.ShowAsync();

        if (result != ContentDialogResult.Primary)
            return null;

        return dialog.ReadValues();
    }

    public async Task<ArtistRenameOutcome?> ShowRenameArtistAsync(ArtistRenamePreview preview, Func<IProgress<ArtistRenameProgress>, Task<ArtistRenameAttempt>> renameAsync)
    {
        RenameArtistDialog dialog = new(preview, resourceLoader)
        {
            XamlRoot = App.MainWindow.Content.XamlRoot
        };

        ArtistRenameOutcome? last = null;

        dialog.PrimaryButtonClick += async (_, args) =>
        {
            ContentDialogButtonClickDeferral deferral = args.GetDeferral();

            try
            {
                dialog.SetRunning(true);

                IProgress<ArtistRenameProgress> progress = new Progress<ArtistRenameProgress>(dialog.ReportProgress);
                ArtistRenameAttempt attempt = await renameAsync(progress);

                if (attempt.Outcome is not null)
                    last = attempt.Outcome;

                if (attempt.Outcome?.State == EArtistRenameState.Completed)
                    return;

                args.Cancel = true;
                dialog.ShowAttempt(attempt);
            }
            finally
            {
                dialog.SetRunning(false);
                deferral.Complete();
            }
        };

        await dialog.ShowAsync();

        return last;
    }

    public async Task<string?> ShowRenameGenreAsync(string currentName, Func<string, string?> collisionHint, Func<string, Task<string?>> validateAsync)
    {
        RenameGenreDialog dialog = new(currentName, collisionHint)
        {
            XamlRoot = App.MainWindow.Content.XamlRoot
        };

        dialog.PrimaryButtonClick += async (_, args) =>
        {
            ContentDialogButtonClickDeferral deferral = args.GetDeferral();

            try
            {
                dialog.SetBusy(true);

                string? error = await validateAsync(dialog.NameText);

                if (error is not null)
                {
                    args.Cancel = true;
                    dialog.ShowError(error);
                }
            }
            finally
            {
                dialog.SetBusy(false);
                deferral.Complete();
            }
        };

        ContentDialogResult result = await dialog.ShowAsync();

        return result == ContentDialogResult.Primary ? dialog.NameText : null;
    }

    public async Task<GenreMergeChoice?> ShowMergeGenreAsync(IReadOnlyList<GenreMergeChoice> candidates)
    {
        MergeGenreDialog dialog = new(candidates)
        {
            XamlRoot = App.MainWindow.Content.XamlRoot
        };

        ContentDialogResult result = await dialog.ShowAsync();

        return result == ContentDialogResult.Primary ? dialog.Selected : null;
    }

    public async Task<ArtistMergeOutcome?> ShowMergeArtistsAsync(ArtistMergeDialogRequest request, ArtistMergeDialogActions actions)
    {
        MergeArtistDialog dialog = new(request, actions, resourceLoader)
        {
            XamlRoot = App.MainWindow.Content.XamlRoot
        };

        ArtistMergeOutcome? last = null;

        dialog.PrimaryButtonClick += async (_, args) =>
        {
            ContentDialogButtonClickDeferral deferral = args.GetDeferral();

            try
            {
                (long SourceId, long TargetId)? pair = dialog.CurrentPair();

                if (pair is null)
                {
                    args.Cancel = true;
                    return;
                }

                dialog.SetRunning(true);

                IProgress<ArtistRenameProgress> progress = new Progress<ArtistRenameProgress>(dialog.ReportProgress);
                ArtistMergeAttempt attempt = await actions.MergeAsync(pair.Value.SourceId, pair.Value.TargetId, progress);

                if (attempt.Outcome?.State is EArtistRenameState.Completed or EArtistRenameState.Partial)
                    last = attempt.Outcome;

                if (attempt.Outcome?.State == EArtistRenameState.Completed)
                    return;

                args.Cancel = true;
                dialog.ShowAttempt(attempt);
            }
            finally
            {
                dialog.SetRunning(false);
                deferral.Complete();
            }
        };

        await dialog.ShowAsync();

        return last;
    }

    public async Task<TrackEditSaved?> ShowEditTrackAsync(TrackEditValues current, Func<TrackTagsEdit, Task<TrackEditAttempt>> trySaveAsync)
    {
        EditTrackDialog dialog = new(current, resourceLoader)
        {
            XamlRoot = App.MainWindow.Content.XamlRoot
        };

        TrackEditSaved? saved = null;

        dialog.PrimaryButtonClick += async (_, args) =>
        {
            ContentDialogButtonClickDeferral deferral = args.GetDeferral();

            try
            {
                dialog.SetBusy(true);

                TrackEditEvaluation evaluation = TrackEditRules.Evaluate(current, dialog.Input);

                if (!evaluation.CanSave)
                {
                    args.Cancel = true;
                    return;
                }

                TrackEditAttempt attempt = await trySaveAsync(evaluation.Edit);

                if (attempt.Saved is not null)
                {
                    saved = attempt.Saved;
                    return;
                }

                args.Cancel = true;
                dialog.ShowError(attempt.Error ?? string.Empty);
            }
            finally
            {
                dialog.SetBusy(false);
                deferral.Complete();
            }
        };

        await dialog.ShowAsync();

        return saved;
    }

    public Task ShowTextAsync(string title, string content, bool showTranslateButton = false, string targetLanguage = "fr")
    {
        string closeButtonText = resourceLoader.GetString("Close");
        string translateButtonText = resourceLoader.GetString("Translate");
        string originalButtonText = resourceLoader.GetString("Original");

        Func<Task> show = async () =>
        {
            FrameworkElement? root = App.MainWindow.Content as FrameworkElement;
            ElementTheme theme = root?.ActualTheme ?? ElementTheme.Default;

            string originalText = content ?? string.Empty;
            string? translatedText = null;
            bool isShowingTranslated = false;
            bool translating = false;

            TextBlock textBlock = CreateMainTextBlock(originalText);
            ScrollViewer scrollViewer = CreateScrollViewer(textBlock);

            Grid contentGrid = new();
            contentGrid.Children.Add(scrollViewer);

            (Grid? overlay, ProgressRing? progressRing) = CreateOverlay(resourceLoader.GetString("Translating") ?? "Translating...");
            contentGrid.Children.Add(overlay);

            ContentDialog dialog = CreateDialog(root, theme, title, contentGrid, closeButtonText);

            contentGrid.MinWidth = dialog.MinWidth;
            contentGrid.MinHeight = dialog.MinHeight;
            scrollViewer.HorizontalAlignment = Microsoft.UI.Xaml.HorizontalAlignment.Stretch;
            scrollViewer.MinWidth = contentGrid.MinWidth;

            TypedEventHandler<ContentDialog, ContentDialogButtonClickEventArgs>? secondaryHandler = null;

            void ShowOverlay()
            {
                overlay.Visibility = Visibility.Visible;
                progressRing.IsActive = true;
            }

            void HideOverlay()
            {
                progressRing.IsActive = false;
                overlay.Visibility = Visibility.Collapsed;
            }

            if (showTranslateButton)
            {
                string translateLabel = translateButtonText;
                string originalLabel = originalButtonText;

                dialog.SecondaryButtonText = translateLabel;
                dialog.IsSecondaryButtonEnabled = true;

                secondaryHandler = async (ContentDialog sender, ContentDialogButtonClickEventArgs args) =>
                {
                    if (translating)
                    {
                        args.Cancel = true;
                        return;
                    }

                    if (translatedText != null)
                    {
                        args.Cancel = true;

                        if (isShowingTranslated)
                        {
                            RunOnUi(() =>
                            {
                                textBlock.Text = originalText;
                                dialog.SecondaryButtonText = translateLabel;
                            });

                            isShowingTranslated = false;
                            return;
                        }

                        RunOnUi(() =>
                        {
                            textBlock.Text = translatedText!;
                            dialog.SecondaryButtonText = originalLabel;
                        });

                        isShowingTranslated = true;
                        return;
                    }

                    if (!translateService.IsEnable)
                    {
                        args.Cancel = true;
                        return;
                    }

                    translating = true;
                    args.Cancel = true;

                    try
                    {
                        RunOnUi(() =>
                        {
                            ShowOverlay();
                            dialog.IsSecondaryButtonEnabled = false;
                        });

                        string? result = await translateService.TranslateAsync(originalText, targetLanguage).ConfigureAwait(false);

                        if (!string.IsNullOrEmpty(result))
                        {
                            translatedText = result;

                            RunOnUi(() =>
                            {
                                textBlock.Text = translatedText;
                                dialog.SecondaryButtonText = originalLabel;
                            });

                            isShowingTranslated = true;
                        }
                        else
                        {
                            RunOnUi(() => dialog.IsSecondaryButtonEnabled = true);
                        }
                    }
                    catch
                    {
                        RunOnUi(() => dialog.IsSecondaryButtonEnabled = true);
                    }
                    finally
                    {
                        RunOnUi(() =>
                        {
                            HideOverlay();
                            dialog.IsSecondaryButtonEnabled = true;
                        });

                        translating = false;
                    }
                };

                dialog.SecondaryButtonClick += secondaryHandler;
            }

            try
            {
                await dialog.ShowAsync();
            }
            finally
            {
                if (secondaryHandler != null)
                    dialog.SecondaryButtonClick -= secondaryHandler;
            }
        };

        return RunOnUiAsync(show);
    }


    private static TextBlock CreateMainTextBlock(string text)
    {
        return new TextBlock
        {
            Text = text ?? string.Empty,
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
            FontStyle = FontStyle.Normal
        };
    }


    private static ScrollViewer CreateScrollViewer(UIElement content)
    {
        return new ScrollViewer
        {
            Content = content,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            MaxHeight = 500,
            MinWidth = 760
        };
    }


    private static (Grid overlay, ProgressRing progressRing) CreateOverlay(string translatingLabelText)
    {
        ProgressRing progressRing = new()
        {
            IsActive = false,
            Width = 36,
            Height = 36,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        TextBlock translatingLabel = new()
        {
            Text = translatingLabelText,
            Margin = new Thickness(8, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = new SolidColorBrush(Colors.White)
        };

        StackPanel overlayContent = new()
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        overlayContent.Children.Add(progressRing);
        overlayContent.Children.Add(translatingLabel);

        Grid overlay = new()
        {
            Background = new SolidColorBrush(Color.FromArgb(96, 0, 0, 0)),
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = true
        };
        overlay.Children.Add(overlayContent);

        return (overlay, progressRing);
    }


    private static ContentDialog CreateDialog(FrameworkElement? root, ElementTheme theme, string title, object contentGrid, string closeButtonText)
    {
        return new ContentDialog
        {
            XamlRoot = root?.XamlRoot ?? App.MainWindow.Content.XamlRoot,
            RequestedTheme = theme,
            Title = title,
            MinHeight = 300,
            MinWidth = 300,
            Content = contentGrid,
            CloseButtonText = closeButtonText,
            DefaultButton = ContentDialogButton.Close
        };
    }


    private static void RunOnUi(Action action)
    {
        if (App.MainWindow.DispatcherQueue.HasThreadAccess)
        {
            action();
            return;
        }

        _ = App.MainWindow.DispatcherQueue.TryEnqueue(() => action());
    }

    private static Task RunOnUiAsync(Func<Task> func)
    {
        if (App.MainWindow.DispatcherQueue.HasThreadAccess)
            return func();

        TaskCompletionSource<object?> tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

        bool enqueued = App.MainWindow.DispatcherQueue.TryEnqueue(() =>
        {
            Task task = func();
            _ = task.ContinueWith(t =>
            {
                if (t.IsFaulted)
                    tcs.SetException(t.Exception!.Flatten());
                else if (t.IsCanceled)
                    tcs.SetCanceled();
                else
                    tcs.SetResult(null);
            }, TaskScheduler.Default);
        });

        if (!enqueued)
            tcs.SetCanceled();

        return tcs.Task;
    }
}