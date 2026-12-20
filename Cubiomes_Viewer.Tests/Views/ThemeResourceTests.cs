using System.Text.RegularExpressions;

using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;

namespace Cubiomes_Viewer.Tests.Views;

/// <summary>Every resource the app's markup asks the application for exists in the light and the dark theme.</summary>
public sealed partial class ThemeResourceTests
{
    private const string SolutionFile = "Cubiomes_Viewer.slnx";
    private const string UiProject = "Cubiomes_Viewer";

    [AvaloniaTheory]
    [InlineData("Light")]
    [InlineData("Dark")]
    public void ResourcesNamedInTheMarkup_ResolveInTheTheme(string variantName)
    {
        var variant = variantName == ThemeVariant.Dark.Key.ToString() ? ThemeVariant.Dark : ThemeVariant.Light;
        var application = Application.Current ?? throw new InvalidOperationException("The test application is not running.");

        var missing = ApplicationResourceKeys().Where(key => !application.TryGetResource(key, variant, out _)).ToList();

        Assert.NotEmpty(ApplicationResourceKeys());
        Assert.Empty(missing);
    }

    /// <summary>The keys of the resources the markup names, less those a file defines for itself.</summary>
    private static IEnumerable<string> ApplicationResourceKeys()
    {
        var keys = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(Path.Combine(FindSolutionDirectory(), UiProject), "*.axaml", SearchOption.AllDirectories))
        {
            var markup = File.ReadAllText(file);
            var ownKeys = OwnKey().Matches(markup).Select(match => match.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
            keys.UnionWith(ResourceReference().Matches(markup).Select(match => match.Groups[1].Value).Where(key => !ownKeys.Contains(key)));
        }

        return keys;
    }

    private static string FindSolutionDirectory()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, SolutionFile)))
                return directory.FullName;
        }

        throw new DirectoryNotFoundException($"No folder above {AppContext.BaseDirectory} holds {SolutionFile}.");
    }

    [GeneratedRegex(@"\{(?:Dynamic|Static)Resource\s+([^\s{}]+)\}")]
    private static partial Regex ResourceReference();

    [GeneratedRegex(@"x:Key=""([^""]+)""")]
    private static partial Regex OwnKey();
}
