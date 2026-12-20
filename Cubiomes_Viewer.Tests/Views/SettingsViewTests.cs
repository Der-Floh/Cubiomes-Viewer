using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;

using Cubiomes_Viewer.Controls;
using Cubiomes_Viewer.Engine.Data.Settings;
using Cubiomes_Viewer.Engine.Service.SettingsServ;
using Cubiomes_Viewer.Service.ThemeServ;
using Cubiomes_Viewer.ViewModels;
using Cubiomes_Viewer.Views;

using Microsoft.Extensions.DependencyInjection;

namespace Cubiomes_Viewer.Tests.Views;

/// <summary>The Settings panel, clicked the way a user does.</summary>
public sealed class SettingsViewTests : IDisposable
{
    private readonly ServiceProvider _services = TestServices.Create();
    private readonly SettingsViewModel _settings;
    private readonly Window _window;

    public SettingsViewTests()
    {
        _settings = _services.GetRequiredService<SettingsViewModel>();
        _window = new Window { Width = 320, Height = 900, Content = new SettingsView { DataContext = _settings } };
        _window.Show();
        HeadlessInput.Render();
    }

    private AppSettings Stored => _services.GetRequiredService<ISettingsService>().Current;

    public void Dispose()
    {
        _services.GetRequiredService<IThemeService>().Apply(AppTheme.System);
        _window.Close();
        _services.Dispose();
    }

    [AvaloniaFact]
    public void ThemeSegment_Clicked_ChoosesThatThemeAndStoresIt()
    {
        HeadlessInput.Click(Segment("Dark"));

        Assert.Equal(AppTheme.Dark, _settings.SelectedTheme?.Value);
        Assert.Equal(AppTheme.Dark, Stored.Appearance.Theme);
    }

    [AvaloniaFact]
    public void ChosenSegment_ClickedAgain_StaysChosen()
    {
        var chosen = _settings.SelectedTheme;

        HeadlessInput.Click(Segment(chosen!.Display));

        Assert.Same(chosen, _settings.SelectedTheme);
        Assert.True(Segment(chosen.Display).IsSelected);
    }

    [AvaloniaFact]
    public void SwitchRow_Clicked_FlipsTheOptionAndStoresIt()
    {
        var relief = _window.GetVisualDescendants().OfType<SettingSwitch>().Single(row => Equals(row.Content, _settings.BiomeReliefLabel));
        var wasOn = _settings.BiomeRelief;

        HeadlessInput.Click(relief);

        Assert.Equal(!wasOn, _settings.BiomeRelief);
        Assert.Equal(!wasOn, Stored.Map.BiomeRelief);
    }

    private ListBoxItem Segment(string label)
        => _window.GetVisualDescendants().OfType<ListBoxItem>().Single(item => item.DataContext?.ToString() == label);
}
