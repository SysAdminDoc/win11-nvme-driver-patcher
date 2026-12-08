using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Windows.Media;
using LiveChartsCore.Kernel.Sketches;
using LiveChartsCore.SkiaSharpView.WPF;

namespace NVMeDriverPatcher.Tests;

/// <summary>
/// LiveCharts 2.0 clears each chart to its BackColor before drawing. The WPF chart takes that color
/// from its own Background brush, and without one from the default theme's VirtualBackroundColor,
/// which is white. Since the move to 2.0.4 every chart drew a white box on the dark, light and
/// high-contrast cards (24H2 rig GUI walk, 2026-12-07).
/// </summary>
[Collection(WpfCollection.Name)]
public sealed partial class ChartBackgroundTests
{
    [GeneratedRegex(@"<lvc:CartesianChart\b[^>]*>", RegexOptions.Singleline)]
    private static partial Regex ChartElement();

    private static string RepoRoot([CallerFilePath] string sourceFile = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(sourceFile)!, "..", ".."));

    [Fact]
    public void EveryChart_LetsTheCardBehindItShowThrough()
    {
        var views = Path.Combine(RepoRoot(), "src", "NVMeDriverPatcher", "Views");
        var charts = Directory.GetFiles(views, "*.xaml", SearchOption.AllDirectories)
            .SelectMany(file => ChartElement().Matches(File.ReadAllText(file))
                .Select(match => (File: Path.GetFileName(file), Tag: match.Value)))
            .ToList();

        // The benchmark trend, the temperature trend and the wear trend.
        Assert.True(charts.Count >= 3, $"Expected at least 3 charts, found {charts.Count}.");
        foreach (var (file, tag) in charts)
            Assert.True(tag.Contains("Background=\"Transparent\"", StringComparison.Ordinal), $"{file}: {tag}");
    }

    [Fact]
    public void TransparentBackground_IsTheColorLiveChartsClearsTo()
    {
        WpfTestHost.Run(() =>
        {
            var chart = new CartesianChart { Background = Brushes.Transparent };
            Assert.Equal(0, ((IChartView)chart).BackColor.A);
        });
    }
}
