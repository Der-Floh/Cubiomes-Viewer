using Avalonia.Controls;
using Avalonia.Headless.XUnit;

using Cubiomes_Viewer.Engine.Data.Settings;
using Cubiomes_Viewer.Engine.Service.SettingsServ;
using Cubiomes_Viewer.Service.DensityServ;
using Cubiomes_Viewer.ViewModels;

using Microsoft.Extensions.DependencyInjection;

namespace Cubiomes_Viewer.Tests.Views;

/// <summary>The density setting sizes the controls of the whole interface, and is stored.</summary>
public sealed class DensityTests : IDisposable
{
    private const double CompactFieldHeight = 40;
    private const double CompactButtonHeight = 32;

    private readonly ServiceProvider _services = TestServices.Create();
    private readonly SettingsViewModel _settings;
    private readonly TextBox _field = new() { Text = "262" };
    private readonly Button _button = new() { Content = "Start search" };
    private readonly Window _window;

    public DensityTests()
    {
        _settings = _services.GetRequiredService<SettingsViewModel>();
        _window = new Window { Width = 400, Height = 300, Content = new StackPanel { Children = { _field, _button } } };
        _window.Show();
        HeadlessInput.Render();
    }

    public void Dispose()
    {
        _services.GetRequiredService<IDensityService>().Apply(UiDensity.Roomy);
        _window.Close();
        _services.Dispose();
    }

    [AvaloniaFact]
    public void Compact_Chosen_LowersFieldsAndButtonsAndIsStored()
    {
        var roomy = (Field: _field.Bounds.Height, Button: _button.Bounds.Height);

        Choose(UiDensity.Compact);
        var compact = (Field: _field.Bounds.Height, Button: _button.Bounds.Height);

        Assert.Equal((CompactFieldHeight, CompactButtonHeight), compact);
        Assert.True(roomy.Field > compact.Field && roomy.Button > compact.Button, $"The roomy sizes {roomy} are not larger.");
        Assert.Equal(UiDensity.Compact, _services.GetRequiredService<ISettingsService>().Current.Appearance.Density);
    }

    [AvaloniaFact]
    public void Roomy_ChosenAgain_BringsBackTheFullSizes()
    {
        var roomy = (Field: _field.Bounds.Height, Button: _button.Bounds.Height);
        Choose(UiDensity.Compact);

        Choose(UiDensity.Roomy);

        Assert.Equal(roomy, (_field.Bounds.Height, _button.Bounds.Height));
        Assert.Equal(UiDensity.Roomy, _services.GetRequiredService<ISettingsService>().Current.Appearance.Density);
    }

    private void Choose(UiDensity density)
    {
        _settings.SelectedDensity = _settings.Densities.Single(choice => choice.Value == density);
        HeadlessInput.Render();
    }
}
