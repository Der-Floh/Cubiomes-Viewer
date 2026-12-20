using Cubiomes_Viewer.Engine.Data.Settings;

namespace Cubiomes_Viewer.Service.DensityServ;

/// <summary>Sizes the controls of the whole interface for the chosen density.</summary>
public interface IDensityService
{
    void Apply(UiDensity density);
}
