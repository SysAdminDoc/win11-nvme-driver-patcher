using System.Diagnostics;
using System.Management;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace NVMeDriverPatcher.Services;

public class ControllerAudit
{
    public string InstanceId { get; set; } = string.Empty;
    public string FriendlyName { get; set; } = string.Empty;
    public string BoundDriver { get; set; } = string.Empty;
    public string BoundDriverVersion { get; set; } = string.Empty;
    public bool IsNative { get; set; }
    public string QueueDepth { get; set; } = "Unknown";
    public string Firmware { get; set; } = string.Empty;

    /// <summary>True for an NVMe controller row. False for a drive bound to nvmedisk.sys: on the
    /// native stack stornvme keeps the controller and nvmedisk binds the disk under it, so the
    /// binding evidence (INF, provider, IDs) lives on the disk.</summary>
    public bool IsController { get; set; }
    /// <summary>The controller a drive row sits under (empty for controller rows).</summary>
    public string ParentInstanceId { get; set; } = string.Empty;
    /// <summary>Controller rows: the driver service on the drive(s) under it, "disk" on the
    /// legacy stack and "nvmedisk" on the native one.</summary>
    public string DiskDriver { get; set; } = string.Empty;
    /// <summary>Row tag for text output: NATIVE or LEGACY for a controller, DRIVE for a drive
    /// on nvmedisk.sys.</summary>
    public string StackLabel => IsController ? (IsNative ? "NATIVE" : "LEGACY") : IsNative ? "DRIVE" : "LEGACY";
    /// <summary>Where the row sits: a controller's drive driver, or a drive's controller.</summary>
    public string StackDetail => IsController
        ? $"drive driver={(string.IsNullOrWhiteSpace(DiskDriver) ? "none found" : DiskDriver)}"
        : string.IsNullOrWhiteSpace(ParentInstanceId) ? string.Empty : $"controller={ParentInstanceId}";

    // PnP driver-method evidence (RD P1). When nvmedisk.sys is bound with no patch
    // breadcrumbs, these fields let a reader tell an official rollout from a forced
    // "driver method" install: a forced install shows a non-Microsoft INF/provider or a
    // GenNvmeDisk compatible ID that the inbox stack would not have matched on its own.
    public string InfName { get; set; } = string.Empty;
    public string DriverProvider { get; set; } = string.Empty;
    public string DeviceClass { get; set; } = string.Empty;
    public string HardwareId { get; set; } = string.Empty;
    public string CompatibleId { get; set; } = string.Empty;
    public List<string> HardwareIds { get; set; } = [];
    public List<string> CompatibleIds { get; set; } = [];
    public DateTimeOffset ObservedAtUtc { get; set; }
    public string DriverCandidateCommand { get; set; } = string.Empty;
    public bool DriverCandidateProbeSucceeded { get; set; }
    public string DriverCandidateProbeError { get; set; } = string.Empty;
    public List<ControllerDriverCandidate> DriverCandidates { get; set; } = [];
}

public sealed class ControllerDriverCandidate
{
    public string InfName { get; set; } = string.Empty;
    public string Provider { get; set; } = string.Empty;
    public string ClassName { get; set; } = string.Empty;
    public string ClassGuid { get; set; } = string.Empty;
    public string DriverVersion { get; set; } = string.Empty;
    public string SignerName { get; set; } = string.Empty;
    public string MatchingDeviceId { get; set; } = string.Empty;
    public string Rank { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public bool IsBestRanked => Status.Contains("BestRanked", StringComparison.OrdinalIgnoreCase);
    public bool IsInstalled => Status.Contains("Installed", StringComparison.OrdinalIgnoreCase);
}

internal sealed record PnpUtilDriverQueryResult(
    int? ExitCode,
    string StandardOutput,
    string StandardError,
    string? ExecutionError = null)
{
    public bool Success => ExitCode == 0 && string.IsNullOrWhiteSpace(ExecutionError);
}

/// <summary>A present storage controller or disk, read from WMI and the PnP tree.</summary>
internal sealed record PnpStorageDevice(
    string DeviceId,
    string Name,
    string PnpClass,
    string ClassGuid,
    string Service,
    IReadOnlyList<string> HardwareIds,
    IReadOnlyList<string> CompatibleIds,
    string InfName,
    string DriverVersion,
    string DriverProvider,
    string ParentDeviceId);

public class PerControllerAuditReport
{
    public List<ControllerAudit> Controllers { get; set; } = new();
    /// <summary>Drives bound to nvmedisk.sys.</summary>
    public int NativeCount => NativeBindings.Count();
    /// <summary>NVMe controllers with no drive on nvmedisk.sys.</summary>
    public int LegacyCount => Controllers.Count(c => c.IsController && !c.IsNative);
    public IEnumerable<ControllerAudit> NativeBindings => Controllers.Where(c => c.IsNative && !c.IsController);
    public int CandidateProbeFailureCount => Controllers.Count(c => !c.DriverCandidateProbeSucceeded);
    public string Summary { get; set; } = string.Empty;
    public DateTimeOffset ObservedAtUtc { get; set; }

    /// <summary>
    /// Pure renderer for support-bundle PnP evidence (RD P1). For every drive bound to
    /// nvmedisk.sys it prints the INF, driver provider, device class, and
    /// hardware/compatible IDs so a triager can distinguish Microsoft's official rollout from a
    /// forced Device Manager/PnPUtil "driver method" install. Returns a short "no native
    /// controllers" line when nothing is bound to the native stack.
    /// </summary>
    public string RenderForcedDriverEvidence()
    {
        var native = NativeBindings.ToList();
        if (native.Count == 0)
            return "No drives bound to nvmedisk.sys. No forced-driver evidence to capture.";

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("nvmedisk.sys is bound on the drives below. A Microsoft INF/provider with");
        sb.AppendLine("no patch breadcrumbs indicates the official rollout; a non-Microsoft provider or a");
        sb.AppendLine("manually-matched compatible ID indicates a forced 'driver method' install that must");
        sb.AppendLine("be rolled back in Device Manager or with pnputil after collecting driver-store evidence.");
        sb.AppendLine("Evidence command: pnputil /enum-drivers /files");
        foreach (var c in native)
        {
            sb.AppendLine($"  {c.FriendlyName}  (id={c.InstanceId})");
            sb.AppendLine($"    INF        : {Blankable(c.InfName)}");
            sb.AppendLine($"    Provider   : {Blankable(c.DriverProvider)}");
            sb.AppendLine($"    Version    : {Blankable(c.BoundDriverVersion)}");
            sb.AppendLine($"    Class      : {Blankable(c.DeviceClass)}");
            sb.AppendLine($"    HardwareID : {Blankable(JoinIds(c.HardwareIds, c.HardwareId))}");
            sb.AppendLine($"    CompatID   : {Blankable(JoinIds(c.CompatibleIds, c.CompatibleId))}");
        }
        return sb.ToString().TrimEnd();
    }

    public string RenderDriverCandidateEvidence()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Observed UTC: {ObservedAtUtc:o}");
        foreach (var controller in Controllers)
        {
            sb.AppendLine($"  {controller.FriendlyName}  (id={controller.InstanceId})");
            sb.AppendLine($"    Bound: inf={Blankable(controller.InfName)} provider={Blankable(controller.DriverProvider)} version={Blankable(controller.BoundDriverVersion)} driver={Blankable(controller.BoundDriver)}");
            sb.AppendLine($"    Query: {Blankable(controller.DriverCandidateCommand)}");
            if (!controller.DriverCandidateProbeSucceeded)
            {
                sb.AppendLine($"    Candidate error: {Blankable(controller.DriverCandidateProbeError)}");
                continue;
            }
            if (controller.DriverCandidates.Count == 0)
            {
                sb.AppendLine("    Candidates: none reported");
                continue;
            }
            foreach (var candidate in controller.DriverCandidates)
            {
                sb.AppendLine($"    Candidate: rank={Blankable(candidate.Rank)} inf={Blankable(candidate.InfName)} provider={Blankable(candidate.Provider)} version={Blankable(candidate.DriverVersion)} match={Blankable(candidate.MatchingDeviceId)} status={Blankable(candidate.Status)}");
            }
        }
        return sb.ToString().TrimEnd();
    }

    private static string Blankable(string value) =>
        string.IsNullOrWhiteSpace(value) ? "(unknown)" : value;

    private static string JoinIds(IReadOnlyCollection<string> allIds, string primary)
    {
        IEnumerable<string> ids = allIds.Count > 0
            ? allIds
            : string.IsNullOrWhiteSpace(primary) ? Array.Empty<string>() : new[] { primary };
        return string.Join("; ", ids.Where(id => !string.IsNullOrWhiteSpace(id)));
    }
}

// Per-controller version of PatchVerificationService. Enumerates every NVMe PnP instance
// and reports which driver is bound at that instance, so a user with multiple NVMe drives
// can see exactly which ones migrated and which didn't. Closes ROADMAP §2.1.
public static class PerControllerAuditService
{
    private const int MaxPnPUtilXmlCharacters = 4 * 1024 * 1024;
    private const int MaxDriverCandidatesPerController = 512;

    public static PerControllerAuditReport Audit()
    {
        var report = new PerControllerAuditReport { ObservedAtUtc = DateTimeOffset.UtcNow };
        string? enumerationError = null;

        try
        {
            report.Controllers = BuildControllerAudits(ReadStorageDevices(), report.ObservedAtUtc);
        }
        catch (Exception ex)
        {
            enumerationError = $"{ex.GetType().Name}: {ex.Message}";
        }

        Parallel.ForEach(
            report.Controllers,
            new ParallelOptions { MaxDegreeOfParallelism = 4 },
            controller => PopulateDriverCandidates(
                controller,
                QueryDriverCandidates(controller.InstanceId)));

        report.Summary = DescribeSummary(report, enumerationError);
        return report;
    }

    internal static string DescribeSummary(PerControllerAuditReport report, string? enumerationError)
    {
        if (!string.IsNullOrWhiteSpace(enumerationError))
            return $"NVMe controllers could not be read from WMI ({enumerationError}).";
        var controllers = report.Controllers.Count(c => c.IsController);
        if (controllers == 0 && report.NativeCount == 0)
            return "No NVMe controllers detected.";
        return $"NVMe controllers: {controllers} ({controllers - report.LegacyCount} with a drive on nvmedisk.sys, {report.LegacyCount} on the legacy stack)." +
               (report.CandidateProbeFailureCount == 0
                   ? " Driver candidate/rank evidence captured for every device."
                   : $" Driver candidate/rank evidence unavailable for {report.CandidateProbeFailureCount} device(s).");
    }

    /// <summary>
    /// Turns the present storage devices into audit rows: one per NVMe controller, plus one per
    /// drive bound to nvmedisk.sys. On the native stack stornvme keeps the controller and the
    /// disk under it moves to the Storage disks class on nvmedisk, so a controller counts as
    /// native when a drive under it is, and that drive's row carries the binding evidence.
    /// </summary>
    internal static List<ControllerAudit> BuildControllerAudits(
        IReadOnlyList<PnpStorageDevice> devices,
        DateTimeOffset observedAtUtc)
    {
        var audits = new List<ControllerAudit>();
        foreach (var controller in devices.Where(IsNvmeController))
        {
            var children = devices
                .Where(d => !IsNvmeController(d) &&
                            string.Equals(d.ParentDeviceId, controller.DeviceId, StringComparison.OrdinalIgnoreCase))
                .ToList();
            var driveNames = children.Select(c => c.Name)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            var audit = ToAudit(controller, observedAtUtc);
            audit.IsController = true;
            audit.IsNative = children.Any(IsNativeNvmeDisk);
            audit.DiskDriver = string.Join(", ", children.Select(DriverOf)
                .Where(d => !string.IsNullOrWhiteSpace(d))
                .Distinct(StringComparer.OrdinalIgnoreCase));
            if (driveNames.Count > 0)
                audit.FriendlyName = $"{audit.FriendlyName} ({string.Join(", ", driveNames)})";
            audits.Add(audit);
        }
        foreach (var disk in devices.Where(IsNativeNvmeDisk))
        {
            var audit = ToAudit(disk, observedAtUtc);
            audit.IsNative = true;
            audit.ParentInstanceId = disk.ParentDeviceId;
            audits.Add(audit);
        }
        return audits;
    }

    // An NVMe controller is a storage controller whose PCI class code is 01 08 02 (NVM Express),
    // which also catches vendor miniports with an oemNN.inf, or one an NVMe driver serves.
    private static bool IsNvmeController(PnpStorageDevice device) =>
        string.Equals(device.PnpClass, "SCSIAdapter", StringComparison.OrdinalIgnoreCase) &&
        !IsNativeNvmeDisk(device) &&
        (device.CompatibleIds.Concat(device.HardwareIds).Any(id => id.Contains("CC_010802", StringComparison.OrdinalIgnoreCase)) ||
         device.Service.Contains("nvme", StringComparison.OrdinalIgnoreCase) ||
         device.InfName.Contains("nvme", StringComparison.OrdinalIgnoreCase));

    private static bool IsNativeNvmeDisk(PnpStorageDevice device) =>
        string.Equals(device.ClassGuid, Models.AppConfig.SafeBootGuid, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(device.PnpClass, "NvmeDisk", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(device.Service, "nvmedisk", StringComparison.OrdinalIgnoreCase) ||
        device.InfName.Contains("nvmedisk", StringComparison.OrdinalIgnoreCase);

    private static string DriverOf(PnpStorageDevice device) =>
        !string.IsNullOrWhiteSpace(device.Service)
            ? device.Service
            : Path.GetFileNameWithoutExtension(device.InfName);

    private static ControllerAudit ToAudit(PnpStorageDevice device, DateTimeOffset observedAtUtc) => new()
    {
        InstanceId = device.DeviceId,
        FriendlyName = device.Name,
        BoundDriver = DriverOf(device),
        BoundDriverVersion = device.DriverVersion,
        InfName = device.InfName,
        DriverProvider = device.DriverProvider,
        DeviceClass = device.PnpClass,
        HardwareId = device.HardwareIds.FirstOrDefault() ?? string.Empty,
        CompatibleId = device.CompatibleIds.FirstOrDefault() ?? string.Empty,
        HardwareIds = [.. device.HardwareIds],
        CompatibleIds = [.. device.CompatibleIds],
        ObservedAtUtc = observedAtUtc,
    };

    /// <summary>
    /// Storage controllers and disks as Windows reports them. Win32_PnPSignedDriver leaves
    /// DriverName blank on current Windows (26100 and 26300 alike) and returns only the first
    /// hardware and compatible ID, so the service, class and full ID lists come from
    /// Win32_PnPEntity, and the INF, version and provider from Win32_PnPSignedDriver.
    /// </summary>
    private static List<PnpStorageDevice> ReadStorageDevices()
    {
        var signed = new Dictionary<string, (string Inf, string Version, string Provider)>(StringComparer.OrdinalIgnoreCase);
        using (var driverSearch = new ManagementObjectSearcher(
                   "SELECT DeviceID, InfName, DriverVersion, DriverProviderName FROM Win32_PnPSignedDriver " +
                   "WHERE DeviceClass='SCSIAdapter' OR DeviceClass='DiskDrive' OR DeviceClass='NvmeDisk' " +
                   $"OR ClassGuid='{Models.AppConfig.SafeBootGuid.ToLowerInvariant()}'"))
        using (var drivers = WmiQueryHelper.ExecuteWithTimeout(driverSearch))
        {
            foreach (var raw in drivers)
            {
                if (raw is not ManagementObject mo) continue;
                using (mo)
                {
                    if (mo["DeviceID"] is not string id || string.IsNullOrWhiteSpace(id)) continue;
                    signed[id] = ((mo["InfName"] as string) ?? string.Empty,
                                  (mo["DriverVersion"] as string) ?? string.Empty,
                                  (mo["DriverProviderName"] as string) ?? string.Empty);
                }
            }
        }

        var devices = new List<PnpStorageDevice>();
        using var search = new ManagementObjectSearcher(
            "SELECT DeviceID, Name, PNPClass, ClassGuid, Service, HardwareID, CompatibleID FROM Win32_PnPEntity " +
            "WHERE PNPClass='SCSIAdapter' OR PNPClass='DiskDrive' OR PNPClass='NvmeDisk' " +
            $"OR ClassGuid='{Models.AppConfig.SafeBootGuid.ToLowerInvariant()}'");
        using var collection = WmiQueryHelper.ExecuteWithTimeout(search);
        foreach (var raw in collection)
        {
            if (raw is not ManagementObject mo) continue;
            using (mo)
            {
                if (mo["DeviceID"] is not string id || string.IsNullOrWhiteSpace(id)) continue;
                signed.TryGetValue(id, out var driver);
                devices.Add(new PnpStorageDevice(
                    DeviceId: id,
                    Name: (mo["Name"] as string) ?? string.Empty,
                    PnpClass: (mo["PNPClass"] as string) ?? string.Empty,
                    ClassGuid: (mo["ClassGuid"] as string) ?? string.Empty,
                    Service: (mo["Service"] as string) ?? string.Empty,
                    HardwareIds: AllOf(mo["HardwareID"]),
                    CompatibleIds: AllOf(mo["CompatibleID"]),
                    InfName: driver.Inf ?? string.Empty,
                    DriverVersion: driver.Version ?? string.Empty,
                    DriverProvider: driver.Provider ?? string.Empty,
                    ParentDeviceId: PnpDeviceTreeService.GetParentDeviceId(id) ?? string.Empty));
            }
        }
        return devices;
    }

    internal static void PopulateDriverCandidates(
        ControllerAudit controller,
        PnpUtilDriverQueryResult query)
    {
        controller.DriverCandidateCommand =
            $"pnputil.exe /enum-devices /instanceid \"{controller.InstanceId}\" /drivers /format xml";
        controller.DriverCandidates = [];
        if (!query.Success)
        {
            controller.DriverCandidateProbeSucceeded = false;
            controller.DriverCandidateProbeError = BuildQueryError(query);
            return;
        }

        try
        {
            controller.DriverCandidates = ParseDriverCandidatesXml(
                query.StandardOutput,
                controller.InstanceId);
            controller.DriverCandidateProbeSucceeded = true;
            controller.DriverCandidateProbeError = string.Empty;
        }
        catch (Exception ex)
        {
            controller.DriverCandidateProbeSucceeded = false;
            controller.DriverCandidateProbeError =
                $"PnPUtil candidate output could not be parsed ({ex.GetType().Name}: {ex.Message}).";
        }
    }

    internal static List<ControllerDriverCandidate> ParseDriverCandidatesXml(
        string xml,
        string expectedInstanceId)
    {
        if (string.IsNullOrWhiteSpace(xml))
            throw new InvalidDataException("PnPUtil returned empty XML.");
        if (xml.Length > MaxPnPUtilXmlCharacters)
            throw new InvalidDataException("PnPUtil XML exceeds the supported size limit.");

        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = MaxPnPUtilXmlCharacters,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true
        };
        using var text = new StringReader(xml);
        using var reader = XmlReader.Create(text, settings);
        var document = XDocument.Load(reader, LoadOptions.None);
        if (document.Root?.Name.LocalName != "PnpUtil")
            throw new InvalidDataException("PnPUtil XML root is missing.");
        var devices = document.Root?.Elements("Device")
            .Where(device => string.Equals(
                (string?)device.Attribute("InstanceId"),
                expectedInstanceId,
                StringComparison.OrdinalIgnoreCase))
            .ToArray() ?? [];
        if (devices.Length != 1)
            throw new InvalidDataException(
                $"Expected one exact device record; found {devices.Length}.");

        var candidateElements = devices[0].Element("MatchingDrivers")?.Elements("DriverName").ToArray()
                                ?? [];
        if (candidateElements.Length > MaxDriverCandidatesPerController)
            throw new InvalidDataException(
                $"PnPUtil returned {candidateElements.Length} candidates; limit is {MaxDriverCandidatesPerController}.");

        var candidates = candidateElements.Select(candidate => new ControllerDriverCandidate
            {
                InfName = (string?)candidate.Attribute("DriverName") ?? string.Empty,
                Provider = Element(candidate, "ProviderName"),
                ClassName = Element(candidate, "ClassName"),
                ClassGuid = Element(candidate, "ClassGuid"),
                DriverVersion = Element(candidate, "DriverVersion"),
                SignerName = Element(candidate, "SignerName"),
                MatchingDeviceId = Element(candidate, "MatchingDeviceId"),
                Rank = Element(candidate, "Rank"),
                Status = Element(candidate, "Status")
            }).ToList();
        foreach (var candidate in candidates)
        {
            if (string.IsNullOrWhiteSpace(candidate.InfName) ||
                !ulong.TryParse(candidate.Rank, System.Globalization.NumberStyles.HexNumber,
                    System.Globalization.CultureInfo.InvariantCulture, out _))
                throw new InvalidDataException(
                    "PnPUtil returned a candidate without a valid INF name and hexadecimal rank.");
        }
        return candidates
            .OrderBy(candidate => ParseRank(candidate.Rank))
            .ThenBy(candidate => candidate.InfName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static PnpUtilDriverQueryResult QueryDriverCandidates(string instanceId)
    {
        try
        {
            var startInfo = new ProcessStartInfo(SystemToolPathService.Resolve("pnputil.exe"))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            foreach (var argument in new[]
                     {
                         "/enum-devices", "/instanceid", instanceId, "/drivers", "/format", "xml"
                     })
                startInfo.ArgumentList.Add(argument);

            using var process = Process.Start(startInfo)
                                ?? throw new InvalidOperationException("PnPUtil did not start.");
            var stdout = process.StandardOutput.ReadToEndAsync();
            var stderr = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(15_000))
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                try { process.WaitForExit(5_000); } catch { }
                Task.WhenAll(stdout, stderr).GetAwaiter().GetResult();
                return new(null, stdout.Result, stderr.Result, "PnPUtil timed out after 15 seconds.");
            }
            Task.WhenAll(stdout, stderr).GetAwaiter().GetResult();
            return new(process.ExitCode, stdout.Result, stderr.Result);
        }
        catch (Exception ex)
        {
            return new(null, string.Empty, string.Empty,
                $"PnPUtil execution failed ({ex.GetType().Name}: {ex.Message}).");
        }
    }

    private static string BuildQueryError(PnpUtilDriverQueryResult query)
    {
        if (!string.IsNullOrWhiteSpace(query.ExecutionError)) return query.ExecutionError;
        var output = string.IsNullOrWhiteSpace(query.StandardError)
            ? query.StandardOutput
            : query.StandardError;
        output = string.Join(' ', output.Split(
            ['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        if (output.Length > 512) output = output[..512] + "...";
        return $"PnPUtil exited {query.ExitCode?.ToString() ?? "without an exit code"}: " +
               (string.IsNullOrWhiteSpace(output) ? "no error text" : output);
    }

    private static string Element(XElement parent, string name) =>
        parent.Element(name)?.Value?.Trim() ?? string.Empty;

    private static ulong ParseRank(string rank) =>
        ulong.TryParse(rank, System.Globalization.NumberStyles.HexNumber,
            System.Globalization.CultureInfo.InvariantCulture, out var value)
            ? value
            : ulong.MaxValue;

    internal static List<ControllerAudit> FindCustomNativeWorkaroundEvidence(IEnumerable<ControllerAudit> controllers) =>
        controllers.Where(HasCustomNativeWorkaroundEvidence).ToList();

    internal static bool HasCustomNativeWorkaroundEvidence(ControllerAudit controller)
    {
        // A controller row keeps its own miniport (a vendor one has an oemNN.inf) even when a
        // drive under it is native; the forced-install evidence is on the drive's row.
        if (controller.IsController || !MentionsNativeDriver(controller))
            return false;

        return HasNonMicrosoftNativeInf(controller) || HasScsiDiskNvmeCustomMatch(controller);
    }

    internal static bool HasNonMicrosoftNativeInf(ControllerAudit controller)
    {
        var oemInf = controller.InfName.StartsWith("oem", StringComparison.OrdinalIgnoreCase) &&
                     controller.InfName.EndsWith(".inf", StringComparison.OrdinalIgnoreCase);
        var nonMicrosoftProvider =
            !string.IsNullOrWhiteSpace(controller.DriverProvider) &&
            controller.DriverProvider.IndexOf("Microsoft", StringComparison.OrdinalIgnoreCase) < 0;
        return oemInf || nonMicrosoftProvider;
    }

    internal static bool HasScsiDiskNvmeCustomMatch(ControllerAudit controller) =>
        AllControllerIds(controller).Any(id =>
            id.StartsWith(@"SCSI\DiskNVMe____", StringComparison.OrdinalIgnoreCase));

    private static bool MentionsNativeDriver(ControllerAudit controller) =>
        controller.IsNative ||
        controller.BoundDriver.IndexOf("nvmedisk", StringComparison.OrdinalIgnoreCase) >= 0 ||
        controller.InfName.IndexOf("nvmedisk", StringComparison.OrdinalIgnoreCase) >= 0;

    private static IEnumerable<string> AllControllerIds(ControllerAudit controller)
    {
        foreach (var id in IdsOrPrimary(controller.HardwareIds, controller.HardwareId))
            if (!string.IsNullOrWhiteSpace(id)) yield return id;
        foreach (var id in IdsOrPrimary(controller.CompatibleIds, controller.CompatibleId))
            if (!string.IsNullOrWhiteSpace(id)) yield return id;
    }

    private static IEnumerable<string> IdsOrPrimary(IReadOnlyCollection<string> ids, string primary) =>
        ids.Count > 0
            ? ids
            : string.IsNullOrWhiteSpace(primary) ? Array.Empty<string>() : new[] { primary };

    // Win32_PnPEntity's HardwareID and CompatibleID arrive as string[]; Win32_PnPSignedDriver's
    // HardWareID and CompatID are a bare string holding only the first entry.
    private static List<string> AllOf(object? value) => value switch
    {
        string[] arr => arr.Where(s => !string.IsNullOrWhiteSpace(s)).ToList(),
        string s when !string.IsNullOrWhiteSpace(s) => [s],
        _ => [],
    };
}
