using Avalonia;
using Avalonia.Controls;
using System;

namespace KuGouMusicAvalonia.Views;

public partial class PlaylistDetailView : UserControl
{
    public PlaylistDetailView()
    {
        InitializeComponent();
        UpdateLayoutMode();
    }

    private void OpenPlaylistEditorMenuItem_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        ClosePlaylistActionsMenu();
        if (DataContext is ViewModels.PlaylistDetailViewModel vm && vm.OpenEditorCommand.CanExecute(null))
            vm.OpenEditorCommand.Execute(null);
    }

    private void OpenCoverEditorMenuItem_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        ClosePlaylistActionsMenu();
        if (DataContext is ViewModels.PlaylistDetailViewModel vm && vm.OpenCoverEditorCommand.CanExecute(null))
            vm.OpenCoverEditorCommand.Execute(null);
    }

    private void BeginDeletePlaylistConfirmation_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (DataContext is ViewModels.PlaylistDetailViewModel vm)
            vm.IsDeletePlaylistConfirmationOpen = true;
    }

    private void CancelDeletePlaylistConfirmation_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        ClosePlaylistActionsMenu();
    }

    private void ConfirmDeletePlaylist_Click(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        if (DataContext is ViewModels.PlaylistDetailViewModel vm && vm.DeletePlaylistCommand.CanExecute(null))
        {
            ClosePlaylistActionsMenu();
            vm.DeletePlaylistCommand.Execute(null);
        }
    }

    private void ClosePlaylistActionsMenu()
    {
        if (DataContext is ViewModels.PlaylistDetailViewModel vm)
        {
            vm.IsPlaylistActionsMenuOpen = false;
            vm.IsDeletePlaylistConfirmationOpen = false;
        }
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        UpdateStorageProvider();
    }

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        UpdateStorageProvider();
    }

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        if (DataContext is ViewModels.PlaylistDetailViewModel vm)
        {
            vm.SetStorageProvider(null);
        }
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BoundsProperty)
        {
            UpdateLayoutMode();
        }
    }

    private void UpdateLayoutMode()
    {
        Classes.Set("compact", Bounds.Width > 0 &&
            (Bounds.Width < 620 || Bounds.Height > Bounds.Width * 1.08));
    }

    private void UpdateStorageProvider()
    {
        if (DataContext is ViewModels.PlaylistDetailViewModel vm)
        {
            vm.SetStorageProvider(TopLevel.GetTopLevel(this)?.StorageProvider);
        }
    }

    private void OnSentinelAttached(object? sender, Avalonia.VisualTreeAttachmentEventArgs e)
    {
        if (DataContext is ViewModels.PlaylistDetailViewModel vm)
        {
            if (vm.LoadNextPageCommand.CanExecute(null))
            {
                vm.LoadNextPageCommand.Execute(null);
            }
        }
    }
}