using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;

namespace Cubiomes_Viewer.Service.LifetimeServ;

public sealed class AppLifetimeService : IAppLifetimeService
{
    public void Shutdown() => (Application.Current?.ApplicationLifetime as IControlledApplicationLifetime)?.Shutdown();
}
