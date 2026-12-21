using Avalonia.Headless.XUnit;

using Cubiomes_Viewer.Engine.Data.Maps;
using Cubiomes_Viewer.ViewModels;

using Microsoft.Extensions.DependencyInjection;

namespace Cubiomes_Viewer.Tests.ViewModels;

public sealed class MapControlsViewModelTests : IDisposable
{
    private readonly ServiceProvider _services = TestServices.Create();
    private readonly MapControlsViewModel _controls;

    public MapControlsViewModelTests()
    {
        _controls = _services.GetRequiredService<MapControlsViewModel>();
    }

    public void Dispose() => _services.Dispose();

    [AvaloniaFact]
    public void GoTo_Coordinates_MovesTheMapCentreAndKeepsTheZoom()
    {
        _controls.GoToX = 1234;
        _controls.GoToZ = -5678;

        _controls.GoToCommand.Execute(null);

        Assert.Equal(new MapCamera(1234, -5678, MapCamera.DefaultBlocksPerPixel), _controls.Map.Camera);
    }
}
