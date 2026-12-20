using Avalonia.Markup.Xaml;
using Avalonia.Styling;

namespace Cubiomes_Viewer.Accents;

/// <summary>The sizes of the compact density, added over the app's styles while it is chosen.</summary>
public sealed partial class CompactStyles : Styles
{
    public CompactStyles() => AvaloniaXamlLoader.Load(this);
}
