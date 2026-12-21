using Avalonia;

using Cubiomes_Viewer.Accents;
using Cubiomes_Viewer.Engine.Data.Settings;

namespace Cubiomes_Viewer.Service.DensityServ;

public sealed class DensityService : IDensityService
{
    public void Apply(UiDensity density)
    {
        if (Application.Current is not { } application)
            return;

        var styles = application.Styles;
        var compactStyles = styles.OfType<CompactStyles>().FirstOrDefault();
        if (density == UiDensity.Compact && compactStyles is null)
            styles.Add(new CompactStyles());
        else if (density != UiDensity.Compact && compactStyles is not null)
            styles.Remove(compactStyles);
    }
}
