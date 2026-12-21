using Avalonia;

using Cubiomes_Viewer.Service.UpdateServ;

using Microsoft.Extensions.DependencyInjection;

using Velopack;
using Velopack.Locators;

namespace Cubiomes_Viewer.Desktop;

internal sealed class Program
{
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
        VelopackApp.Build().Run();
        App.ConfigurePlatformServices = ConfigurePlatformServices;
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    private static void ConfigurePlatformServices(IServiceCollection services)
    {
        services.AddSingleton<IUpdateService, GitHubUpdateService>();
        if (OperatingSystem.IsWindows() && VelopackLocator.IsCurrentSet && VelopackLocator.Current.CurrentlyInstalledVersion is not null)
        {
            services.AddSingleton(VelopackLocator.Current);
            services.AddSingleton<IAppInstallation, VelopackAppInstallation>();
        }
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace();
}
