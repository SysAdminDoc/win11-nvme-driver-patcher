using NVMeDriverPatcher.Models;
using NVMeDriverPatcher.Services;

namespace NVMeDriverPatcher.Tests;

public sealed class CompatReportServiceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "nvme-compat-report-" + Guid.NewGuid().ToString("N"));

    public CompatReportServiceTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    // --- CPU sanitizer: strip stepping/revision entropy as the privacy docs promise ---

    [Fact]
    public void SanitizeCpu_StripsStepping()
    {
        Assert.Equal(
            "Intel64 Family 6 Model 154, GenuineIntel",
            CompatReportService.SanitizeCpu("Intel64 Family 6 Model 154 Stepping 3, GenuineIntel"));
    }

    [Fact]
    public void SanitizeCpu_StripsStepping_Amd()
    {
        Assert.Equal(
            "AMD64 Family 25 Model 33, AuthenticAMD",
            CompatReportService.SanitizeCpu("AMD64 Family 25 Model 33 Stepping 0, AuthenticAMD"));
    }

    [Theory]
    [InlineData("", "unknown")]
    [InlineData("   ", "unknown")]
    // No stepping token — passes through unchanged (trimmed).
    [InlineData("Intel64 Family 6 Model 154, GenuineIntel", "Intel64 Family 6 Model 154, GenuineIntel")]
    public void SanitizeCpu_HandlesEdgeCases(string input, string expected)
    {
        Assert.Equal(expected, CompatReportService.SanitizeCpu(input));
    }

    [Fact]
    public void SanitizeCpu_ResultNeverContainsStepping()
    {
        var sanitized = CompatReportService.SanitizeCpu("Intel64 Family 6 Model 154 Stepping 12, GenuineIntel");
        Assert.DoesNotContain("Stepping", sanitized, StringComparison.OrdinalIgnoreCase);
    }

    // --- No install ID: the report used to mint anon_id.txt and carry it in every report ---

    [Fact]
    public void BuildAndSave_WritesNoInstallIdFileAndTheReportCarriesNone()
    {
        var config = new AppConfig { WorkingDir = _dir };

        var report = CompatReportService.BuildReport(config, new PreflightResult(), null, null, null, null);
        var path = CompatReportService.SaveReport(config, report);

        Assert.False(File.Exists(Path.Combine(_dir, "anon_id.txt")));
        var json = File.ReadAllText(path);
        Assert.DoesNotContain("anonId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("submittedAt", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"schemaVersion\": 2", json);
        Assert.Equal(_dir, Path.GetDirectoryName(path));
    }
}
