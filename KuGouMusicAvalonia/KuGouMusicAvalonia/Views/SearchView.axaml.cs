using System;
using System.ComponentModel;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using KuGouMusicAvalonia.Controls;
using KuGouMusicAvalonia.Services;
using KuGouMusicAvalonia.ViewModels;

namespace KuGouMusicAvalonia.Views;

public partial class SearchView : UserControl
{
    private SearchViewModel? _viewModel;
    private IInputElement? _focusBeforeSearch;
    private bool _isAttached;

    public SearchView()
    {
        InitializeComponent();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        if (_viewModel != null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        base.OnDataContextChanged(e);
        _viewModel = DataContext as SearchViewModel;
        if (_isAttached && _viewModel != null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _isAttached = true;
        if (_viewModel != null)
        {
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_viewModel != null)
        {
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }
        _isAttached = false;
        _focusBeforeSearch = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!PlatformApplicationService.IsTelevision || e.PropertyName != nameof(SearchViewModel.IsLoading) ||
            _viewModel is not { } viewModel)
        {
            return;
        }

        var focusManager = TopLevel.GetTopLevel(this)?.FocusManager;
        if (viewModel.IsLoading)
        {
            _focusBeforeSearch = IsKeyboardFocusWithin ? focusManager?.GetFocusedElement() : null;
            return;
        }

        var previousFocus = _focusBeforeSearch;
        _focusBeforeSearch = null;
        if (previousFocus == null || !viewModel.IsSongSearch || viewModel.SearchResults.Count == 0)
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            var currentFocus = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
            if (TopLevel.GetTopLevel(this) == null || (currentFocus != null && currentFocus != previousFocus))
            {
                return;
            }

            var firstResult = viewModel.SearchResults.FirstOrDefault();
            if (firstResult == null)
            {
                return;
            }

            SearchResultsList.ScrollIntoView(firstResult);
            Dispatcher.UIThread.Post(() =>
            {
                var focus = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
                if (!_isAttached || (focus != null && focus != previousFocus))
                {
                    return;
                }

                var item = SearchResultsList.GetVisualDescendants().OfType<MusicSongItem>()
                    .FirstOrDefault(song => ReferenceEquals(song.DataContext, firstResult));
                if (item?.FocusPlayButton() == true)
                {
                    item.BringIntoView();
                    return;
                }

                var playAll = this.GetVisualDescendants().OfType<Button>()
                    .FirstOrDefault(button => button.Command == viewModel.PlayAllCommand);
                if (playAll?.Focus(NavigationMethod.Directional) == true)
                {
                    playAll.BringIntoView();
                }
            }, DispatcherPriority.Loaded);
        }, DispatcherPriority.Loaded);
    }

    private void OnSearchKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && DataContext is SearchViewModel vm)
        {
            if (vm.SearchCommand.CanExecute(null))
            {
                vm.SearchCommand.Execute(null);
            }
        }
    }

    private void OnRecordButtonPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is SearchViewModel vm)
        {
            if (sender is Control control)
            {
                e.Pointer.Capture(control);
            }
            if (vm.StartRecordingCommand.CanExecute(null))
            {
                vm.StartRecordingCommand.Execute(null);
            }
        }
    }

    private void OnRecordButtonReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (DataContext is SearchViewModel vm)
        {
            if (sender is Control control)
            {
                e.Pointer.Capture(null);
            }
            if (vm.StopRecordingAndMatchCommand.CanExecute(null))
            {
                vm.StopRecordingAndMatchCommand.Execute(null);
            }
        }
    }
}
