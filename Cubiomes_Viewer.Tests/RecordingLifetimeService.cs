using Cubiomes_Viewer.Service.LifetimeServ;

namespace Cubiomes_Viewer.Tests;

/// <summary>Counts the requests to close the app instead of closing the test run.</summary>
internal sealed class RecordingLifetimeService : IAppLifetimeService
{
    public int Shutdowns { get; private set; }

    public void Shutdown() => Shutdowns++;
}
