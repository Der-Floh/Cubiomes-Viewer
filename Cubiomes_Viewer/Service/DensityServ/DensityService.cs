using Avalonia;

using Cubiomes_Viewer.Accents;
using Cubiomes_Viewer.Engine.Data.Settings;

namespace Cubiomes_Viewer.Service.DensityServ;

public sealed class DensityService : IDensityService
{
    private CompactStyles? _compactStyles;

    public void Apply(UiDensity density)
    {
        if (Application.Current is not { } application)
            return;

        var styles = application.Styles;
        if (density == UiDensity.Compact)
        {
            _compactStyles ??= new CompactStyles();
            if (!styles.Contains(_compactStyles))
                styles.Add(_compactStyles);
        }
        else if (_compactStyles is not null)
        {
            styles.Remove(_compactStyles);
        }
    }
}
