using CommunityToolkit.Mvvm.ComponentModel;

namespace KuGouMusicAvalonia.ViewModels;

public partial class EqualizerBandViewModel : ObservableObject
{
    public string FrequencyLabel { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(GainText))]
    private double _gainDb;

    public string GainText => $"{GainDb:+0;-0;0} dB";

    public EqualizerBandViewModel(string frequencyLabel, float gainDb)
    {
        FrequencyLabel = frequencyLabel;
        _gainDb = gainDb;
    }
}
