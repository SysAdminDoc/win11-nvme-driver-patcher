using System.Xml;
using NVMeDriverPatcher.Services;

namespace NVMeDriverPatcher.Tests;

public sealed class PerControllerAuditServiceTests
{
    [Fact]
    public void RenderForcedDriverEvidence_NoNativeControllers_SaysNothingToCapture()
    {
        var report = new PerControllerAuditReport
        {
            Controllers =
            {
                new ControllerAudit { FriendlyName = "Samsung SSD", BoundDriver = "stornvme.sys", IsNative = false },
            }
        };

        var text = report.RenderForcedDriverEvidence();

        Assert.Contains("No drives bound to nvmedisk.sys", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void RenderForcedDriverEvidence_NativeController_IncludesAllPnPEvidenceFields()
    {
        var report = new PerControllerAuditReport
        {
            Controllers =
            {
                new ControllerAudit
                {
                    FriendlyName = "WD SN850X",
                    InstanceId = "SCSI\\DISK&VEN_NVME&PROD_WD",
                    BoundDriver = "nvmedisk.sys",
                    IsNative = true,
                    InfName = "nvmedisk.inf",
                    DriverProvider = "Microsoft",
                    BoundDriverVersion = "10.0.26100.8521",
                    DeviceClass = "DiskDrive",
                    HardwareId = "SCSI\\DiskNVMe____",
                    CompatibleId = "GenNvmeDisk",
                },
            }
        };

        var text = report.RenderForcedDriverEvidence();

        Assert.Contains("nvmedisk.inf", text);
        Assert.Contains("Microsoft", text);
        Assert.Contains("10.0.26100.8521", text);
        Assert.Contains("DiskDrive", text);
        Assert.Contains("GenNvmeDisk", text);
        Assert.Contains("WD SN850X", text);
        // The note must steer a forced install to Device Manager, not registry cleanup.
        Assert.Contains("Device Manager", text);
        Assert.Contains("pnputil /enum-drivers /files", text);
    }

    [Fact]
    public void RenderForcedDriverEvidence_MissingFields_RenderUnknownPlaceholder()
    {
        var report = new PerControllerAuditReport
        {
            Controllers =
            {
                new ControllerAudit { FriendlyName = "Generic NVMe", BoundDriver = "nvmedisk.sys", IsNative = true },
            }
        };

        var text = report.RenderForcedDriverEvidence();

        Assert.Contains("(unknown)", text);
    }

    [Fact]
    public void RenderForcedDriverEvidence_OnlyNativeControllersAppear()
    {
        var report = new PerControllerAuditReport
        {
            Controllers =
            {
                new ControllerAudit { FriendlyName = "Legacy Drive", BoundDriver = "stornvme.sys", IsNative = false },
                new ControllerAudit { FriendlyName = "Native Drive", BoundDriver = "nvmedisk.sys", IsNative = true },
            }
        };

        var text = report.RenderForcedDriverEvidence();

        Assert.Contains("Native Drive", text);
        Assert.DoesNotContain("Legacy Drive", text);
    }

    [Fact]
    public void FindCustomNativeWorkaroundEvidence_FlagsOemNativeInf()
    {
        var controller = new ControllerAudit
        {
            FriendlyName = "Custom Native",
            BoundDriver = "nvmedisk.sys",
            IsNative = true,
            InfName = "oem42.inf",
            DriverProvider = "Community Test"
        };

        var evidence = PerControllerAuditService.FindCustomNativeWorkaroundEvidence([controller]);

        Assert.Single(evidence);
        Assert.True(PerControllerAuditService.HasNonMicrosoftNativeInf(controller));
    }

    [Fact]
    public void FindCustomNativeWorkaroundEvidence_FlagsScsiDiskNvmeCustomMatch()
    {
        var controller = new ControllerAudit
        {
            FriendlyName = "Custom Match",
            BoundDriver = "nvmedisk.sys",
            IsNative = true,
            InfName = "nvmedisk.inf",
            DriverProvider = "Microsoft",
            HardwareIds = ["SCSI\\DiskNVMe____Custom_Model"]
        };

        var evidence = PerControllerAuditService.FindCustomNativeWorkaroundEvidence([controller]);

        Assert.Single(evidence);
        Assert.True(PerControllerAuditService.HasScsiDiskNvmeCustomMatch(controller));
    }

    [Fact]
    public void FindCustomNativeWorkaroundEvidence_IgnoresInboxNativeBinding()
    {
        var controller = new ControllerAudit
        {
            FriendlyName = "Inbox Native",
            BoundDriver = "nvmedisk.sys",
            IsNative = true,
            InfName = "nvmedisk.inf",
            DriverProvider = "Microsoft",
            CompatibleId = "GenNvmeDisk"
        };

        var evidence = PerControllerAuditService.FindCustomNativeWorkaroundEvidence([controller]);

        Assert.Empty(evidence);
    }

    [Fact]
    public void ParseDriverCandidatesXml_UsesExactDeviceAndSortsByHexRank()
    {
        const string instanceId = @"PCI\VEN_1234&DEV_5678\1";
        var xml = """
            <?xml version="1.0" encoding="utf-8"?>
            <PnpUtil Version="10.0.26100">
              <Device InstanceId="PCI\VEN_1234&amp;DEV_5678\1">
                <DriverName>oem42.inf</DriverName>
                <MatchingDrivers>
                  <DriverName DriverName="oem42.inf">
                    <ProviderName>Vendor Corp</ProviderName>
                    <ClassName>SCSIAdapter</ClassName>
                    <ClassGuid>{4d36e97b-e325-11ce-bfc1-08002be10318}</ClassGuid>
                    <DriverVersion>07/01/2026 20.1.2.3</DriverVersion>
                    <SignerName>Vendor Publisher</SignerName>
                    <MatchingDeviceId>PCI\VEN_1234&amp;DEV_5678</MatchingDeviceId>
                    <Rank>00FF1001</Rank>
                    <Status>BestRanked/Installed</Status>
                  </DriverName>
                  <DriverName DriverName="stornvme.inf">
                    <ProviderName>Microsoft</ProviderName>
                    <ClassName>SCSIAdapter</ClassName>
                    <DriverVersion>06/21/2006 10.0.26100.8521</DriverVersion>
                    <MatchingDeviceId>PCI\CC_010802</MatchingDeviceId>
                    <Rank>00FF2006</Rank>
                    <Status></Status>
                  </DriverName>
                </MatchingDrivers>
              </Device>
            </PnpUtil>
            """;

        var candidates = PerControllerAuditService.ParseDriverCandidatesXml(xml, instanceId);

        Assert.Equal(2, candidates.Count);
        Assert.Equal("oem42.inf", candidates[0].InfName);
        Assert.Equal("00FF1001", candidates[0].Rank);
        Assert.True(candidates[0].IsBestRanked);
        Assert.True(candidates[0].IsInstalled);
        Assert.Equal("Vendor Corp", candidates[0].Provider);
        Assert.Equal("stornvme.inf", candidates[1].InfName);
    }

    [Fact]
    public void ParseDriverCandidatesXml_RejectsNonMatchingDeviceAndDtd()
    {
        const string otherDevice = "<PnpUtil><Device InstanceId=\"PCI\\OTHER\"><MatchingDrivers /></Device></PnpUtil>";
        Assert.Throws<InvalidDataException>(() =>
            PerControllerAuditService.ParseDriverCandidatesXml(otherDevice, @"PCI\EXPECTED"));

        const string dtd = "<!DOCTYPE x [<!ENTITY test 'value'>]><PnpUtil />";
        Assert.ThrowsAny<XmlException>(() =>
            PerControllerAuditService.ParseDriverCandidatesXml(dtd, @"PCI\EXPECTED"));
    }

    [Fact]
    public void PopulateDriverCandidates_RecordsCommandFailureWithoutInventingCandidates()
    {
        var controller = new ControllerAudit { InstanceId = @"PCI\VEN_1234&DEV_5678\1" };
        var query = new PnpUtilDriverQueryResult(
            259,
            string.Empty,
            "Failed to enumerate matching drivers");

        PerControllerAuditService.PopulateDriverCandidates(controller, query);

        Assert.False(controller.DriverCandidateProbeSucceeded);
        Assert.Contains("exited 259", controller.DriverCandidateProbeError, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("/drivers /format xml", controller.DriverCandidateCommand, StringComparison.Ordinal);
        Assert.Empty(controller.DriverCandidates);
    }

    [Fact]
    public void RenderDriverCandidateEvidence_IncludesBoundSelectionRankAndProbeErrors()
    {
        var report = new PerControllerAuditReport
        {
            ObservedAtUtc = new DateTimeOffset(2026, 7, 14, 15, 0, 0, TimeSpan.Zero),
            Controllers =
            {
                new ControllerAudit
                {
                    FriendlyName = "VMD Controller",
                    InstanceId = @"PCI\VMD",
                    BoundDriver = "iaStorVD.sys",
                    InfName = "oem42.inf",
                    DriverProvider = "Intel",
                    BoundDriverVersion = "20.1.2.3",
                    DriverCandidateProbeSucceeded = true,
                    DriverCandidateCommand = "pnputil.exe /enum-devices ... /drivers /format xml",
                    DriverCandidates =
                    {
                        new ControllerDriverCandidate
                        {
                            InfName = "oem42.inf",
                            Provider = "Intel",
                            DriverVersion = "07/01/2026 20.1.2.3",
                            MatchingDeviceId = @"PCI\VEN_8086",
                            Rank = "00FF1001",
                            Status = "BestRanked/Installed"
                        }
                    }
                },
                new ControllerAudit
                {
                    FriendlyName = "Second Controller",
                    InstanceId = @"PCI\SECOND",
                    DriverCandidateProbeError = "PnPUtil timed out after 15 seconds."
                }
            }
        };

        var evidence = report.RenderDriverCandidateEvidence();

        Assert.Contains("2026-07-14T15:00:00", evidence, StringComparison.Ordinal);
        Assert.Contains("oem42.inf", evidence, StringComparison.Ordinal);
        Assert.Contains("rank=00FF1001", evidence, StringComparison.Ordinal);
        Assert.Contains("Candidate error: PnPUtil timed out", evidence, StringComparison.Ordinal);
    }

    // Issue #20 and a 26300.9974 desktop: Win32_PnPSignedDriver leaves DriverName blank on
    // current Windows, so every row was skipped and the audit said "No NVMe controllers detected"
    // next to two NVMe SSDs. These rows mirror what WMI returned on that desktop.
    private const string SamsungController = @"PCI\VEN_144D&DEV_A80D&SUBSYS_A801144D&REV_00\4&29ED5469&0&00D8";
    private const string KioxiaController = @"PCI\VEN_1E0F&DEV_001A&SUBSYS_001A1E0F&REV_01\4&1FF18CEE&0&00DC";

    private static PnpStorageDevice Device(
        string id, string name, string pnpClass, string service, string inf,
        string parent = "", string classGuid = "", string[]? compat = null, string provider = "Microsoft") =>
        new(id, name, pnpClass, classGuid, service, [], compat ?? [], inf, "10.0.26100.9974", provider, parent);

    private static PnpStorageDevice NvmeController(string id, string service = "stornvme", string inf = "stornvme.inf", string provider = "Microsoft") =>
        Device(id, "Standard NVM Express Controller", "SCSIAdapter", service, inf,
            compat: [@"PCI\VEN_144D&DEV_A80D", @"PCI\VEN_144D&CC_010802", @"PCI\CC_010802"], provider: provider);

    private static List<PnpStorageDevice> LegacyDesktop() =>
    [
        NvmeController(SamsungController),
        NvmeController(KioxiaController),
        Device(@"SCSI\DISK&VEN_NVME&PROD_PM9C1B_SAMSUNG_1\5&1A46E66&0&000000", "PM9C1b Samsung 1024GB", "DiskDrive", "disk", "disk.inf", parent: SamsungController),
        Device(@"SCSI\DISK&VEN_NVME&PROD_BG6_KIOXIA_1024G\5&134C7E3E&0&000000", "BG6 KIOXIA 1024GB", "DiskDrive", "disk", "disk.inf", parent: KioxiaController),
        Device(@"SCSI\DISK&VEN_SAMSUNG&PROD_SSD_870_EVO_4TB\4&22225783&0&020000", "Samsung SSD 870 EVO 4TB", "DiskDrive", "disk", "disk.inf", parent: @"PCI\VEN_1022&DEV_43F6\SATA"),
        Device(@"ROOT\SPACEPORT\0000", "Microsoft Storage Spaces Controller", "SCSIAdapter", "spaceport", "spaceport.inf"),
        Device(@"{8E7BD593-6E6C-4C52-86A6-77175494DD8E}\MSVHDHBA\1&3030E83&0&01", "Microsoft VHD Loopback Controller", "SCSIAdapter", "vhdmp", "vhdmp.inf"),
    ];

    [Fact]
    public void BuildControllerAudits_ListsNvmeControllersWhenWindowsLeavesDriverNameBlank()
    {
        var report = new PerControllerAuditReport
        {
            Controllers = PerControllerAuditService.BuildControllerAudits(LegacyDesktop(), DateTimeOffset.UnixEpoch)
        };

        Assert.Equal(2, report.Controllers.Count);
        Assert.All(report.Controllers, c =>
        {
            Assert.True(c.IsController);
            Assert.False(c.IsNative);
            Assert.Equal("stornvme", c.BoundDriver);
            Assert.Equal("disk", c.DiskDriver);
        });
        Assert.Contains(report.Controllers, c => c.FriendlyName == "Standard NVM Express Controller (PM9C1b Samsung 1024GB)");
        Assert.Contains(report.Controllers, c => c.FriendlyName == "Standard NVM Express Controller (BG6 KIOXIA 1024GB)");
        Assert.Equal(0, report.NativeCount);
        Assert.Equal(2, report.LegacyCount);
    }

    [Fact]
    public void BuildControllerAudits_NativeDriveCountsOnceAndMarksItsController()
    {
        // On the native stack stornvme keeps the controller; the disk under it moves to the
        // Storage disks class on nvmedisk (seen on the 24H2 rig). That's one native drive, not
        // one native plus one legacy.
        var devices = new List<PnpStorageDevice>
        {
            NvmeController(SamsungController),
            Device(@"SCSI\DISK&VEN_NVME&PROD_PM9C1B_SAMSUNG_1\5&1A46E66&0&000000", "PM9C1b Samsung 1024GB", "NvmeDisk", "nvmedisk", "nvmedisk.inf",
                parent: SamsungController, classGuid: "{75416e63-5912-4dfa-ae8f-3efaccaffb14}", compat: ["GenNvmeDisk"]),
            NvmeController(KioxiaController),
            Device(@"SCSI\DISK&VEN_NVME&PROD_BG6_KIOXIA_1024G\5&134C7E3E&0&000000", "BG6 KIOXIA 1024GB", "DiskDrive", "disk", "disk.inf", parent: KioxiaController),
        };

        var report = new PerControllerAuditReport
        {
            Controllers = PerControllerAuditService.BuildControllerAudits(devices, DateTimeOffset.UnixEpoch)
        };

        Assert.Equal(1, report.NativeCount);
        Assert.Equal(1, report.LegacyCount);
        var samsung = Assert.Single(report.Controllers, c => c.IsController && c.InstanceId == SamsungController);
        Assert.True(samsung.IsNative);
        Assert.Equal("nvmedisk", samsung.DiskDriver);
        var binding = Assert.Single(report.Controllers, c => !c.IsController);
        Assert.Equal(SamsungController, binding.ParentInstanceId);
        Assert.Equal("nvmedisk", binding.BoundDriver);

        var evidence = report.RenderForcedDriverEvidence();
        Assert.Contains("nvmedisk.inf", evidence, StringComparison.Ordinal);
        Assert.DoesNotContain("stornvme.inf", evidence, StringComparison.Ordinal);
        Assert.Empty(PerControllerAuditService.FindCustomNativeWorkaroundEvidence(report.Controllers));
    }

    [Fact]
    public void BuildControllerAudits_KeepsAnOemNvmeControllerByItsClassCode()
    {
        // A vendor NVMe miniport has an oemNN.inf and its own service, so only the PCI class
        // code (01 08 02) says it's NVMe. Its row is a controller, never forced-driver evidence.
        var devices = new List<PnpStorageDevice>
        {
            NvmeController(SamsungController, service: "secnvme", inf: "oem12.inf", provider: "Samsung Electronics Co., Ltd"),
            Device(@"SCSI\DISK&VEN_NVME&PROD_SAMSUNG\5&1&0&000000", "Samsung SSD 990 PRO 2TB", "DiskDrive", "disk", "disk.inf", parent: SamsungController),
        };

        var audits = PerControllerAuditService.BuildControllerAudits(devices, DateTimeOffset.UnixEpoch);

        var controller = Assert.Single(audits);
        Assert.Equal("secnvme", controller.BoundDriver);
        Assert.False(controller.IsNative);
        Assert.Empty(PerControllerAuditService.FindCustomNativeWorkaroundEvidence(audits));
    }

    [Fact]
    public void DescribeSummary_TellsAFailedQueryApartFromNoControllers()
    {
        Assert.Equal("No NVMe controllers detected.",
            PerControllerAuditService.DescribeSummary(new PerControllerAuditReport(), enumerationError: null));

        var failed = PerControllerAuditService.DescribeSummary(new PerControllerAuditReport(), "ManagementException: Access denied");
        Assert.StartsWith("NVMe controllers could not be read", failed, StringComparison.Ordinal);
        Assert.Contains("Access denied", failed, StringComparison.Ordinal);

        var legacy = new PerControllerAuditReport
        {
            Controllers = PerControllerAuditService.BuildControllerAudits(LegacyDesktop(), DateTimeOffset.UnixEpoch)
        };
        foreach (var c in legacy.Controllers) c.DriverCandidateProbeSucceeded = true;
        Assert.StartsWith("NVMe controllers: 2 (0 with a drive on nvmedisk.sys, 2 on the legacy stack).",
            PerControllerAuditService.DescribeSummary(legacy, enumerationError: null), StringComparison.Ordinal);
    }
}
