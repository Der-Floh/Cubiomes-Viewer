using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;

using Cubiomes_Viewer.Data;
using Cubiomes_Viewer.Service.LifetimeServ;
using Cubiomes_Viewer.Service.UpdateServ;
using Cubiomes_Viewer.ViewModels;

using Microsoft.Extensions.DependencyInjection;

namespace Cubiomes_Viewer.Tests.Views;

/// <summary>The notice of a downloaded update as the notification area shows it, clicked the way a user does.</summary>
public sealed class UpdateReadyNoticeViewTests : IDisposable
{
    private static readonly AppRelease _release = new() { Version = "5.2.0", PageUrl = new Uri("https://github.com/Der-Floh/Cubiomes-Viewer/releases/tag/v5.2.0") };

    private readonly ServiceProvider _services = TestServices.Create();
    private readonly WindowNotificationManager _manager = new();
    private readonly Window _window;

    public UpdateReadyNoticeViewTests()
    {
        _window = new Window { Width = 800, Height = 600, Content = new Panel { Children = { _manager } } };
        _window.Show();
        var notice = new UpdateReadyNoticeViewModel(_release, _services.GetRequiredService<IAppUpdater>(), new RecordingNotificationService());
        _manager.Show(notice, NotificationType.Success, TimeSpan.Zero);
        WaitUntilShown();
    }

    public void Dispose()
    {
        _window.Close();
        _services.Dispose();
    }

    private RecordingLifetimeService Lifetime => (RecordingLifetimeService)_services.GetRequiredService<IAppLifetimeService>();

    [AvaloniaFact]
    public void Notice_Shown_SaysTheVersionInstallsWhenTheAppCloses()
        => Assert.Contains(_window.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Cubiomes Viewer 5.2.0 installs when you close the app.");

    [AvaloniaFact]
    public void Buttons_Shown_DrawTheirLabelsInTheirOwnColour()
    {
        foreach (var label in new[] { "Restart now", "Later" })
        {
            var button = FindButton(label);
            var text = button.GetVisualDescendants().OfType<TextBlock>().Single();
            Assert.Equal(button.Foreground, text.Foreground);
        }
    }

    [AvaloniaFact]
    public void RestartNow_Clicked_ClosesTheAppToInstallTheUpdate()
    {
        var card = FindCard();

        HeadlessInput.Click(FindButton("Restart now"));

        Assert.Equal(1, Lifetime.Shutdowns);
        Assert.True(card.IsClosing || card.IsClosed, "The notice stayed open.");
    }

    [AvaloniaFact]
    public void Later_Clicked_ClosesAndKeepsTheAppOpen()
    {
        var card = FindCard();

        HeadlessInput.Click(FindButton("Later"));

        Assert.Equal(0, Lifetime.Shutdowns);
        Assert.True(card.IsClosing || card.IsClosed, "The notice stayed open.");
    }

    /// <summary>Lets the card finish sliding in, since a click while it moves can miss its button on a slow machine.</summary>
    private void WaitUntilShown()
    {
        HeadlessInput.Render();
        var card = FindCard();
        Assert.True(SpinWait.SpinUntil(() =>
        {
            HeadlessInput.Render();
            return card.Opacity >= 1;
        }, TimeSpan.FromSeconds(5)), "The notice did not finish appearing.");
    }

    private NotificationCard FindCard() => _window.GetVisualDescendants().OfType<NotificationCard>().Single();

    private Button FindButton(string label) => _window.GetVisualDescendants().OfType<Button>().Single(button => Equals(button.Content, label));
}
