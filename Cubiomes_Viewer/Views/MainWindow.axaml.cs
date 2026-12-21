using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

using Cubiomes_Viewer.Engine.Data.Settings;
using Cubiomes_Viewer.Engine.Service.SettingsServ;
using Cubiomes_Viewer.Views.Interop;

namespace Cubiomes_Viewer.Views;

/// <summary>
/// The window of the desktop app. On Windows the world bar takes the place of the title bar: the window draws its caption
/// buttons over the bar's right end, and the bar's free space moves the window.
/// </summary>
public sealed partial class MainWindow : Window
{
    /// <summary>Set while the content reaches into the title bar, so that styles can leave room for the caption buttons.</summary>
    public const string TitleBarClass = "title-bar";

    private readonly ISettingsService _settingsService;
    private WindowPlacement? _normalPlacement;

    /// <param name="container">The content of the window.</param>
    /// <param name="settingsService">Settings that are loaded already, so that the window opens where it was closed.</param>
    public MainWindow(MainContainer container, ISettingsService settingsService)
    {
        InitializeComponent();
        Content = container;
        _settingsService = settingsService;
        ExtendClientAreaToDecorationsHint = OperatingSystem.IsWindows();
        RestorePlacement();
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        RememberNormalPlacement();
        PositionChanged += OnPositionChanged;
        if (OperatingSystem.IsWindows())
            CaptionButtonHandCursor.Attach(this);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        PositionChanged -= OnPositionChanged;

        var session = _settingsService.Current.Session;
        session.Window = session.RememberWindow && _normalPlacement is { } placement
            ? new WindowPlacement { X = placement.X, Y = placement.Y, Width = placement.Width, Height = placement.Height, IsMaximized = WindowState == WindowState.Maximized }
            : null;
    }

    protected override void OnClosed(EventArgs e)
    {
        if (OperatingSystem.IsWindows())
            CaptionButtonHandCursor.Detach(this);
        base.OnClosed(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ClientSizeProperty || change.Property == WindowStateProperty)
            RememberNormalPlacementOnceSettled();
        else if (change.Property == IsExtendedIntoWindowDecorationsProperty)
            Classes.Set(TitleBarClass, IsExtendedIntoWindowDecorations);
    }

    private void OnPositionChanged(object? sender, PixelPointEventArgs e) => RememberNormalPlacementOnceSettled();

    /// <summary>Waits for the window state, as maximizing reports the new size and position before the new state.</summary>
    private void RememberNormalPlacementOnceSettled() => Dispatcher.UIThread.Post(RememberNormalPlacement, DispatcherPriority.Background);

    /// <summary>Keeps the size and position the window has while it is neither maximized nor minimized.</summary>
    private void RememberNormalPlacement()
    {
        if (WindowState != WindowState.Normal || !IsVisible)
            return;

        _normalPlacement = new WindowPlacement { X = Position.X, Y = Position.Y, Width = ClientSize.Width, Height = ClientSize.Height };
    }

    private void RestorePlacement()
    {
        var session = _settingsService.Current.Session;
        if (!session.RememberWindow || session.Window is not { } placement || placement.Width < MinWidth || placement.Height < MinHeight)
            return;

        Width = placement.Width;
        Height = placement.Height;
        var position = new PixelPoint(placement.X, placement.Y);
        if (Screens.ScreenFromPoint(position) is not null)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Position = position;
        }

        if (placement.IsMaximized)
            WindowState = WindowState.Maximized;
    }
}
