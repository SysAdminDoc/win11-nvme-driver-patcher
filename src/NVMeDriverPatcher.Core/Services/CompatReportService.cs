using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using NVMeDriverPatcher.Models;

namespace NVMeDriverPatcher.Services;

public class CompatReport
{
    // 2: the anonymous install ID and the upload path are gone, and submittedAt became createdAt.
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; } = 2;

    [JsonPropertyName("createdAt")]
    public string CreatedAt { get; set; } = DateTime.UtcNow.ToString("o");

    [JsonPropertyName("appVersion")]
    public string AppVersion { get; set; } = AppConfig.AppVersion;

    [JsonPropertyName("osBuild")]
    public string OsBuild { get; set; } = string.Empty;

    [JsonPropertyName("cpu")]
    public string Cpu { get; set; } = string.Empty;

    [JsonPropertyName("controllers")]
    public List<CompatController> Controllers { get; set; } = new();

    [JsonPropertyName("profile")]
    public string Profile { get; set; } = string.Empty;

    [JsonPropertyName("verification")]
    public string Verification { get; set; } = string.Empty;

    [JsonPropertyName("watchdog")]
    public string Watchdog { get; set; } = string.Empty;

    [JsonPropertyName("watchdogEvents")]
    public int WatchdogEvents { get; set; }

    [JsonPropertyName("reliabilityDelta")]
    public double? ReliabilityDelta { get; set; }

    [JsonPropertyName("benchmarkDeltaPercent")]
    public double? BenchmarkDeltaPercent { get; set; }
}

public class CompatController
{
    [JsonPropertyName("model")]
    public string Model { get; set; } = string.Empty;

    [JsonPropertyName("firmware")]
    public string Firmware { get; set; } = string.Empty;

    [JsonPropertyName("migrated")]
    public bool Migrated { get; set; }
}

// Local compatibility report: { controller model/firmware, OS build, CPU, patch profile,
// verification outcome, watchdog counts, reliability delta, benchmark delta } written as JSON to
// the data folder. Nothing is uploaded and there is no install ID. The user reads the file and
// attaches it to an issue if they want to share it. Never includes serials, drive letters,
// machine name, or user name.
public static class CompatReportService
{
    private const string ReportFile = "compat_report.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static CompatReport BuildReport(
        AppConfig config,
        PreflightResult preflight,
        WatchdogReport? watchdog,
        ReliabilityCorrelationReport? reliability,
        VerificationReport? verification,
        double? benchmarkDeltaPercent)
    {
        var report = new CompatReport
        {
            OsBuild = preflight.BuildDetails?.BuildNumber.ToString() + "." + (preflight.BuildDetails?.UBR ?? 0),
            Cpu = SanitizeCpu(Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "unknown"),
            Profile = config.PatchProfile.ToString(),
            Verification = verification?.Outcome.ToString() ?? "Unknown",
            Watchdog = watchdog?.Verdict.ToString() ?? "Idle",
            WatchdogEvents = watchdog?.TotalEvents ?? 0,
            ReliabilityDelta = reliability?.Delta,
            BenchmarkDeltaPercent = benchmarkDeltaPercent
        };

        // Merge firmware versions from the driver details into the per-controller payload.
        // SystemDrive carries only the friendly name; firmware and migration come from
        // other preflight outputs (NVMeDriverDetails.FirmwareVersions + CachedMigration).
        // FirmwareVersions is keyed by disk number (string), not drive name.
        var firmwareMap = preflight.DriverInfo?.FirmwareVersions ?? new Dictionary<string, string>();
        // CachedMigration.Migrated contains PnP device names from Win32_PnPEntity, not
        // the friendly model names from MSFT_Disk. Match on PNPDeviceID instead.
        var migratedSet = preflight.CachedMigration?.Migrated?.ToHashSet(StringComparer.OrdinalIgnoreCase)
                         ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var drive in preflight.CachedDrives ?? Enumerable.Empty<SystemDrive>())
        {
            if (!drive.IsNVMe) continue;
            var driveName = drive.Name ?? string.Empty;
            var diskKey = drive.Number.ToString(System.Globalization.CultureInfo.InvariantCulture);
            firmwareMap.TryGetValue(diskKey, out var firmware);
            bool migrated = migratedSet.Contains(driveName) ||
                            (!string.IsNullOrEmpty(drive.PNPDeviceID) && migratedSet.Contains(drive.PNPDeviceID));
            report.Controllers.Add(new CompatController
            {
                Model = driveName,
                Firmware = firmware ?? string.Empty,
                Migrated = migrated
            });
        }
        return report;
    }

    public static string SaveReport(AppConfig config, CompatReport report)
    {
        var dir = string.IsNullOrWhiteSpace(config.WorkingDir) ? AppConfig.GetWorkingDir() : config.WorkingDir;
        var path = Path.Combine(dir, ReportFile);
        AtomicFile.WriteAllText(path, Serialize(report));
        return path;
    }

    internal static string Serialize(CompatReport report) => JsonSerializer.Serialize(report, JsonOptions);

    // "Intel64 Family 6 Model 154 Stepping 3, GenuineIntel" -> drop the " Stepping N" run.
    // Stepping/revision distinguishes otherwise-identical CPUs, so removing it keeps a shared
    // report from pointing at one specific machine. IgnoreCase covers OEM casing variance.
    private static readonly Regex SteppingRegex =
        new(@"\s+(Stepping|Revision)\s+\w+", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    internal static string SanitizeCpu(string cpu)
    {
        // Keep vendor/family/model only — strip stepping/revision details to reduce entropy.
        if (string.IsNullOrWhiteSpace(cpu)) return "unknown";
        var trimmed = SteppingRegex.Replace(cpu.Trim(), string.Empty);
        if (trimmed.Length > 80) trimmed = trimmed[..80];
        return trimmed;
    }
}
