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
        _services.GetRequiredService<IDensityService>().Apply(AppearanceSettings.DefaultDensity);
        _window.Close();
        _services.Dispose();
    }

    [AvaloniaFact]
    public void Default_IsCompact()
    {
        Assert.Equal(UiDensity.Compact, _settings.SelectedDensity?.Value);
        Assert.Equal((CompactFieldHeight, CompactButtonHeight), (_field.Bounds.Height, _button.Bounds.Height));
    }

    [AvaloniaFact]
    public void Roomy_Chosen_RaisesFieldsAndButtonsAndIsStored()
    {
        Choose(UiDensity.Roomy);

        Assert.True(_field.Bounds.Height > CompactFieldHeight && _button.Bounds.Height > CompactButtonHeight,
            $"The roomy sizes {(_field.Bounds.Height, _button.Bounds.Height)} are not larger.");
        Assert.Equal(UiDensity.Roomy, _services.GetRequiredService<ISettingsService>().Current.Appearance.Density);
    }

    [AvaloniaFact]
    public void Compact_ChosenAgain_BringsBackTheCompactSizes()
    {
        Choose(UiDensity.Roomy);

        Choose(UiDensity.Compact);

        Assert.Equal((CompactFieldHeight, CompactButtonHeight), (_field.Bounds.Height, _button.Bounds.Height));
        Assert.Equal(UiDensity.Compact, _services.GetRequiredService<ISettingsService>().Current.Appearance.Density);
    }

    private void Choose(UiDensity density)
    {
        _settings.SelectedDensity = _settings.Densities.Single(choice => choice.Value == density);
        HeadlessInput.Render();
    }
}
