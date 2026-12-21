using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;

using Cubiomes_Viewer.Controls.Map;
using Cubiomes_Viewer.Data;
using Cubiomes_Viewer.Extensions;
using Cubiomes_Viewer.Engine.Data.Settings;
using Cubiomes_Viewer.Engine.Extensions;
using Cubiomes_Viewer.Engine.Service.SearchServ;
using Cubiomes_Viewer.Engine.Service.SettingsServ;
using Cubiomes_Viewer.Service.AppAddressServ;
using Cubiomes_Viewer.Service.BrowserServ;
using Cubiomes_Viewer.Service.ClipboardServ;
using Cubiomes_Viewer.Service.CsvServ;
using Cubiomes_Viewer.Service.DensityServ;
using Cubiomes_Viewer.Service.LifetimeServ;
using Cubiomes_Viewer.Service.LootDescriptionServ;
using Cubiomes_Viewer.Service.MapLinkServ;
using Cubiomes_Viewer.Service.MapStyleServ;
using Cubiomes_Viewer.Service.NotificationServ;
using Cubiomes_Viewer.Service.ProgressServ;
using Cubiomes_Viewer.Service.StorageServ;
using Cubiomes_Viewer.Service.StructureDescriptionServ;
using Cubiomes_Viewer.Service.ThemeServ;
using Cubiomes_Viewer.Service.TileBitmapServ;
using Cubiomes_Viewer.Service.TopLevelServ;
using Cubiomes_Viewer.Service.UiZoomServ;
using Cubiomes_Viewer.Service.UpdateServ;
using Cubiomes_Viewer.Service.ViewHistoryServ;
using Cubiomes_Viewer.Service.WindowServ;
using Cubiomes_Viewer.ViewModels;
using Cubiomes_Viewer.Views;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cubiomes_Viewer;

public sealed partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    /// <summary>
    /// Set by a platform head before the application starts to replace or add platform-specific services.
    /// </summary>
    public static Action<IServiceCollection>? ConfigurePlatformServices { get; set; }

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        var services = new ServiceCollection();
        ConfigureServices(services);
        Services = services.BuildServiceProvider();
        Services.GetRequiredService<IDensityService>().Apply(AppearanceSettings.DefaultDensity);

        SetupGlobalExceptionHandlers();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            LoadSettingsBeforeTheWindowOpens();
            desktop.MainWindow = Services.GetRequiredService<MainWindow>();
            desktop.Exit += (_, _) =>
            {
                FlushStoredStateAsync().GetAwaiter().GetResult();
                Services.GetRequiredService<IAppUpdater>().InstallIfReady();
            };
        }
        else if (ApplicationLifetime is IActivityApplicationLifetime activity)
        {
            activity.MainViewFactory = () => Services.GetRequiredService<MainContainer>();
        }
        else if (ApplicationLifetime is ISingleViewApplicationLifetime singleView)
        {
            singleView.MainView = Services.GetRequiredService<MainContainer>();
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>
    /// Reads the settings off the UI thread and waits for them, so that the main window opens where it was closed
    /// instead of jumping there; the desktop reads a small local file.
    /// </summary>
    private static void LoadSettingsBeforeTheWindowOpens()
    {
        var settings = Services.GetRequiredService<ISettingsService>();
        Task.Run(() => settings.LoadAsync()).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Writes what is waiting to be stored, as the app can end before delayed saves would run. A store that cannot be
    /// written does not keep the others from being written.
    /// </summary>
    public static async Task FlushStoredStateAsync()
    {
        if (Services is null)
            return;

        var logger = Services.GetRequiredService<ILogger<App>>();
        await FlushAsync(Services.GetRequiredService<ISettingsService>().FlushAsync, "settings", logger).ConfigureAwait(false);
        await FlushAsync(Services.GetRequiredService<ISearchSessionService>().FlushAsync, "search session", logger).ConfigureAwait(false);
    }

    private static async Task FlushAsync(Func<CancellationToken, Task> flushAsync, string store, ILogger logger)
    {
        try
        {
            await flushAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogError(ex, "The {Store} could not be stored", store);
        }
    }

    private static void SetupGlobalExceptionHandlers()
    {
        var logger = Services.GetRequiredService<ILogger<App>>();

        Dispatcher.UIThread.UnhandledException += (_, e) =>
        {
            logger.LogError(e.Exception, "Unhandled exception on the UI thread");
            Services.GetService<INotificationService>()?.ShowError(e.Exception.Message);
            e.Handled = true;
        };

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is not Exception ex)
                return;

            logger.LogError(ex, "Unhandled exception");
            Services.GetService<INotificationService>()?.ShowError(ex.Message);
        };

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            logger.LogError(e.Exception, "Unobserved task exception");
            Services.GetService<INotificationService>()?.ShowError(e.Exception.InnerException?.Message ?? e.Exception.Message);
            e.SetObserved();
        };
    }

    internal static void ConfigureServices(IServiceCollection services)
    {
#if DEBUG
        var minLevel = LogLevel.Debug;
#else
        var minLevel = LogLevel.Warning;
#endif
        services.AddLogging(builder =>
        {
            // AddConsole() uses a background thread queue which throws PlatformNotSupportedException
            // in single-threaded WASM. Use a simple synchronous console logger for Browser instead.
            if (OperatingSystem.IsBrowser())
                builder.AddProvider(new SyncConsoleLoggerProvider());
            else
                builder.AddConsole();

            builder.SetMinimumLevel(minLevel);
        });

        services.AddCubiomesEngine();

        // services
        services.AddSingleton<ITopLevelProvider, TopLevelProvider>();
        services.AddSingleton<IStorageService, StorageService>();
        services.AddSingleton<ICsvService, CsvService>();
        services.AddSingleton<INotificationService, NotificationService>();
        services.AddSingleton<IProgressService, ProgressService>();
        services.AddSingleton<IThemeService, ThemeService>();
        services.AddSingleton<IDensityService, DensityService>();
        services.AddSingleton<IUiZoomService, UiZoomService>();
        services.AddSingleton<ITileBitmapService, TileBitmapService>();
        services.AddSingleton<IMapStyleService, MapStyleService>();
        services.AddSingleton<IClipboardService, ClipboardService>();
        services.AddSingleton<IBrowserService, BrowserService>();
        services.AddSingleton<IStructureDescriptionService, StructureDescriptionService>();
        services.AddSingleton<ILootDescriptionService, LootDescriptionService>();
        services.AddSingleton<IWindowService, WindowService>();
        services.AddSingleton<IUpdateService, NoUpdateService>();
        services.AddSingleton<IAppInstallation, StandaloneAppInstallation>();
        services.AddSingleton<IAppUpdater, AppUpdater>();
        services.AddSingleton<IAppLifetimeService, AppLifetimeService>();
        services.AddSingleton<IAppAddressService, NoAddressBarService>();
        services.AddSingleton<IViewHistoryService, ViewHistoryService>();
        services.AddSingleton<IMapLinkService, MapLinkService>();
        services.AddSingleton<WorldSession>();

        // map layers
        services.AddTransient<TileLayer>();
        services.AddTransient<SlimeChunkLayer>();
        services.AddTransient<GridLayer>();
        services.AddTransient<StructureLayer>();
        services.AddTransient<LandmarkLayer>();
        services.AddTransient<MeasurePainter>();
        services.AddTransient<MeasurementLayer>();
        services.AddTransient<PinLayer>();
        services.AddTransient<MeasureLayer>();
        services.AddTransient<SelectionLayer>();
        services.AddTransient<GatewayLayer>();
        services.AddTransient<MapLayerSet>();

        // views
        services.AddTransient<MainWindow>();
        services.AddTransient<MainContainer>();
        services.AddTransient<DesktopShellView>();
        services.AddTransient<MobileShellView>();
        services.AddTransient<MapHostView>();
        services.AddView<LayersPanelViewModel, LayersPanelView>();
        services.AddView<SearchPanelViewModel, SearchPanelView>();
        services.AddView<AnalysisPanelViewModel, AnalysisPanelView>();
        services.AddView<ExportViewModel, ExportView>();
        services.AddView<SettingsViewModel, SettingsView>();
        services.AddView<UpdateNoticeViewModel, UpdateNoticeView>();
        services.AddView<UpdateReadyNoticeViewModel, UpdateReadyNoticeView>();

        // view models
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<WorldBarViewModel>();
        services.AddSingleton<MapViewModel>();
        services.AddSingleton<StatusBarViewModel>();
        services.AddSingleton<NearestSearchViewModel>();
        services.AddSingleton<MapControlsViewModel>();
        services.AddSingleton<MapMenuViewModel>();
        services.AddSingleton<ChestLootViewModel>();
        services.AddSingleton<SelectionViewModel>();
        services.AddSingleton<LegendViewModel>();
        services.AddSingleton<MapHostViewModel>();
        services.AddSingleton<BiomeColorsViewModel>();
        services.AddSingleton<LayersPanelViewModel>();
        services.AddSingleton<SearchConditionFactory>();
        services.AddSingleton<SeedSourceViewModel>();
        services.AddSingleton<SearchSetupViewModel>();
        services.AddSingleton<SearchRunViewModel>();
        services.AddSingleton<SearchResultsViewModel>();
        services.AddSingleton<SearchPresetsViewModel>();
        services.AddSingleton<SearchPanelViewModel>();
        services.AddSingleton<AnalysisScopeViewModel>();
        services.AddSingleton<BiomeAnalysisViewModel>();
        services.AddSingleton<StructureAnalysisViewModel>();
        services.AddSingleton<LocationAnalysisViewModel>();
        services.AddSingleton<AnalysisPanelViewModel>();
        services.AddSingleton<ExportViewModel>();
        services.AddSingleton<WorldSettingsViewModel>();
        services.AddSingleton<UpdateViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddTransient<SelfTestViewModel>();

        ConfigurePlatformServices?.Invoke(services);
    }

    private sealed class SyncConsoleLoggerProvider : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new SyncConsoleLogger(categoryName);
        public void Dispose() { }
    }

    private sealed class SyncConsoleLogger(string categoryName) : ILogger
    {
        public bool IsEnabled(LogLevel logLevel) => true;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Console.WriteLine($"[{logLevel}] {categoryName}: {formatter(state, exception)}");
            if (exception is not null)
                Console.WriteLine(exception.ToString());
        }
    }
}
