using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Cubiomes_Viewer.ViewModels;

/// <summary>The buttons that float on the map: history, a jump to coordinates or the origin, pin placing and zoom.</summary>
public sealed partial class MapControlsViewModel : ViewModelBase
{
    public string GoToLabel { get; } = "Go to coordinates";
    public string GoToXLabel { get; } = "X";
    public string GoToZLabel { get; } = "Z";
    public string GoLabel { get; } = "Go";
    public string OriginLabel { get; } = "Go to origin";
    public string PlacePinLabel { get; } = "Place a pin: click the map where it goes";
    public string ZoomInLabel { get; } = "Zoom in";
    public string ZoomOutLabel { get; } = "Zoom out";
    public string BackLabel { get; } = "Back to where the map was before the last jump (Alt+Left)";
    public string ForwardLabel { get; } = "Forward again (Alt+Right)";

    [ObservableProperty]
    public partial decimal? GoToX { get; set; } = 0;

    [ObservableProperty]
    public partial decimal? GoToZ { get; set; } = 0;

    public MapViewModel Map { get; }

    public MapControlsViewModel(MapViewModel map)
    {
        Map = map;
    }

    [RelayCommand]
    public void GoTo() => Map.GoTo((double)(GoToX ?? 0), (double)(GoToZ ?? 0));
}
