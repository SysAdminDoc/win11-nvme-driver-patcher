using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using NVMeDriverPatcher.Models;
using NVMeDriverPatcher.Services;

namespace NVMeDriverPatcher.Tests;

/// <summary>
/// The ToolTip style caps tooltips at 360 wide, and its ContentPresenter showed a string tooltip in a
/// TextBlock that didn't wrap, so a longer one was cut off mid-word ("rescan hardware invento") in
/// every theme (24H2 rig GUI walk, 2026-12-07).
/// </summary>
[Collection(WpfCollection.Name)]
public sealed class ToolTipWrapTests
{
    // The Refresh button's tooltip, the one the rig capture showed cut off.
    private const string LongTip = "Run readiness checks again and rescan hardware inventory (F5).";

    [Fact]
    public void LongToolTip_WrapsInsideTheWidthCap_InEveryTheme()
    {
        WpfTestHost.Run(() =>
        {
            var app = System.Windows.Application.Current!;
            try
            {
                foreach (var mode in new[] { AppThemeMode.Dark, AppThemeMode.Light, AppThemeMode.HighContrast })
                {
                    ThemeService.ApplyMode(mode);
                    var tip = new ToolTip { Style = (Style)app.FindResource(typeof(ToolTip)), Content = LongTip };
                    tip.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    tip.Arrange(new Rect(tip.DesiredSize));
                    tip.UpdateLayout();

                    var text = FindTextBlock(tip);
                    Assert.True(text is not null, $"{mode}: no TextBlock in the tooltip");
                    Assert.Equal(LongTip, text!.Text);
                    Assert.True(tip.ActualWidth <= tip.MaxWidth, $"{mode}: the tooltip is {tip.ActualWidth} wide");

                    var oneLine = new FormattedText(LongTip, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                        new Typeface(text.FontFamily, text.FontStyle, text.FontWeight, text.FontStretch),
                        text.FontSize, Brushes.Black, 1.0);
                    var room = tip.MaxWidth - tip.Padding.Left - tip.Padding.Right
                        - tip.BorderThickness.Left - tip.BorderThickness.Right;
                    // Only meaningful while the text is wider than the room the cap leaves it.
                    Assert.True(oneLine.WidthIncludingTrailingWhitespace > room,
                        $"{mode}: the text fits on one line ({oneLine.WidthIncludingTrailingWhitespace} in {room})");

                    // Laid out wider than the room, the border clips the end of the text off.
                    Assert.True(text.ActualWidth <= room + 0.5, $"{mode}: the text is laid out {text.ActualWidth} wide in {room}");
                    Assert.Equal(TextWrapping.Wrap, text.TextWrapping);
                    var lineHeight = double.IsNaN(text.LineHeight) ? oneLine.Height : text.LineHeight;
                    Assert.True(text.ActualHeight >= lineHeight * 1.5,
                        $"{mode}: the text is {text.ActualHeight} tall, one line is {lineHeight}");
                }
            }
            finally
            {
                ThemeService.ApplyMode(AppThemeMode.Dark);
            }
        });
    }

    private static TextBlock? FindTextBlock(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is TextBlock text)
                return text;
            if (FindTextBlock(child) is { } nested)
                return nested;
        }
        return null;
    }
}
