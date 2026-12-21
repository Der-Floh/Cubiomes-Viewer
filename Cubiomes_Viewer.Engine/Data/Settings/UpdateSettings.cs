namespace Cubiomes_Viewer.Engine.Data.Settings;

/// <summary>Whether the app points out newer releases, where it can tell, and installs them, where it can.</summary>
public sealed class UpdateSettings
{
    /// <summary>Whether the app looks for a newer release when it starts and tells about it.</summary>
    public bool CheckAtStart { get; set; } = true;

    /// <summary>Whether a copy installed with the Windows setup downloads a newer release by itself and installs it when the app closes.</summary>
    public bool InstallAutomatically { get; set; } = true;
}
