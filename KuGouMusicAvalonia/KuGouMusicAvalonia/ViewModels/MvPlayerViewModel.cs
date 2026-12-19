using CommunityToolkit.Mvvm.Input;
using KuGouMusicAvalonia.Services;

namespace KuGouMusicAvalonia.ViewModels;

public sealed partial class MvPlayerViewModel : ViewModelBase
{
    public MvPlaybackService Playback => MvPlaybackService.Instance;

    [RelayCommand]
    private void Close()
    {
        Playback.Stop();
        ShellNavigationService.Instance.GoBack();
    }
}
