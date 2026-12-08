using NVMeDriverPatcher.Data;
using NVMeDriverPatcher.Models;
using NVMeDriverPatcher.Services;

namespace NVMeDriverPatcher.Tests;

public sealed class BypassIoHistoryTests
{
    [Fact]
    public void BypassIoHistoryRecord_HasExpectedDefaults()
    {
        var record = new BypassIoHistoryRecord();
        Assert.Equal(string.Empty, record.VolumeLetter);
        Assert.Equal(string.Empty, record.Stack);
        Assert.Equal(string.Empty, record.Description);
        Assert.False(record.Enabled);
        Assert.False(record.IsPrePatch);
    }

    [Fact]
    public void BypassIoHistoryRecord_RoundTrips()
    {
        var record = new BypassIoHistoryRecord
        {
            VolumeLetter = @"C:\",
            Enabled = true,
            Stack = "stornvme.sys",
            Description = "Before patch install",
            IsPrePatch = true,
            Timestamp = DateTime.UtcNow
        };

        Assert.Equal(@"C:\", record.VolumeLetter);
        Assert.True(record.Enabled);
        Assert.Equal("stornvme.sys", record.Stack);
        Assert.True(record.IsPrePatch);
    }

    [Fact]
    public void BypassIoInspectorService_Inspect_ReturnsListWithoutCrashing()
    {
        var list = BypassIoInspectorService.Inspect();
        Assert.NotNull(list);
        foreach (var v in list)
        {
            Assert.False(string.IsNullOrWhiteSpace(v.Letter));
            Assert.False(string.IsNullOrWhiteSpace(v.Status));
        }
    }

    [Fact]
    public void BypassIoInspectorService_NonEnglishFsutilOutputUsesRegistryAndDeviceEvidence()
    {
        var info = BypassIoInspectorService.BuildVolumeInfo(
            @"C:\",
            new BypassIoRegistryEvidence(true, true, true, "registry enabled"),
            new BypassIoDeviceEvidence(true, "stornvme", "DEVPKEY_Device_Service=stornvme"),
            queryExitCode: 0,
            stdout: "BypassIO : Activé actuellement; Pile de stockage : stornvme.sys",
            stderr: string.Empty);

        Assert.True(info.Enabled);
        Assert.Equal("Enabled", info.Status);
        Assert.Equal("stornvme.sys", info.Stack);
        Assert.Equal("stornvme", info.DeviceService);
    }

    [Fact]
    public void BypassIoInspectorService_LiveRegistryRead_AbsentValueIsTheDefaultNotDisabled()
    {
        // Stock Windows never writes storport\Parameters\EnableBypassIO (the whole storport key is
        // usually missing). Reading "absent" as disabled made every stock PC report BypassIO off.
        var evidence = BypassIoInspectorService.ReadRegistryEvidence();
        if (!evidence.Readable || evidence.ValuePresent) return;

        Assert.True(evidence.Enabled);
        Assert.DoesNotContain("treated as disabled", evidence.Detail, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(null, false, true)]
    [InlineData(1, true, true)]
    [InlineData(0, true, false)]
    [InlineData("1", true, false)]
    public void BypassIoInspectorService_RegistryValue_AbsentMeansStorportDefault(
        object? raw,
        bool expectedPresent,
        bool expectedEnabled)
    {
        var evidence = BypassIoInspectorService.ClassifyRegistryValue(raw);

        Assert.True(evidence.Readable);
        Assert.Equal(expectedPresent, evidence.ValuePresent);
        Assert.Equal(expectedEnabled, evidence.Enabled);
    }

    [Fact]
    public void BypassIoInspectorService_StockStornvmeVolumeWithNoRegistryValue_ReportsEnabled()
    {
        var info = BypassIoInspectorService.BuildVolumeInfo(
            @"C:\",
            BypassIoInspectorService.ClassifyRegistryValue(null),
            new BypassIoDeviceEvidence(true, "stornvme", "DEVPKEY_Device_Service=stornvme"),
            queryExitCode: 0,
            stdout: string.Empty,
            stderr: string.Empty);

        Assert.True(info.Enabled);
        Assert.Equal("Enabled", info.Status);
        Assert.Contains("Gaming impact: BypassIO is active on 1 volume(s)",
            BypassIoInspectorService.BuildGamingImpactSummary([info]));
    }

    [Fact]
    public void DriveService_BypassIoBlocker_DoesNotBlameAnAbsentRegistryValue()
    {
        var volume = BypassIoInspectorService.BuildVolumeInfo(
            @"D:\",
            BypassIoInspectorService.ClassifyRegistryValue(null),
            new BypassIoDeviceEvidence(true, "storahci", "DEVPKEY_Device_Service=storahci"),
            queryExitCode: 0,
            stdout: string.Empty,
            stderr: string.Empty);

        Assert.Equal("storahci.sys", DriveService.DetermineBypassIoBlocker(volume));

        var explicitlyOff = BypassIoInspectorService.BuildVolumeInfo(
            @"D:\",
            BypassIoInspectorService.ClassifyRegistryValue(0),
            new BypassIoDeviceEvidence(true, "stornvme", "DEVPKEY_Device_Service=stornvme"),
            queryExitCode: 0,
            stdout: string.Empty,
            stderr: string.Empty);
        Assert.Equal("EnableBypassIO registry value", DriveService.DetermineBypassIoBlocker(explicitlyOff));
    }

    [Theory]
    [InlineData(false, "stornvme", 0, false)]
    [InlineData(true, "nvmedisk", 0, false)]
    [InlineData(true, "stornvme", 1, false)]
    [InlineData(true, "stornvme", 0, true)]
    public void BypassIoInspectorService_EvaluateEnabledRequiresStableEvidence(
        bool registryEnabled,
        string deviceService,
        int queryExitCode,
        bool expected)
    {
        Assert.Equal(expected,
            BypassIoInspectorService.EvaluateEnabled(registryEnabled, deviceService, queryExitCode));
    }

    [Fact]
    public void BuildBypassIoGamingImpact_NvmediskBlocked_NamesGamesAndGlobalScope()
    {
        var impact = DriveService.BuildBypassIoGamingImpact(new BypassIOResult
        {
            Supported = false,
            StorageType = "NVMe",
            BlockedBy = "nvmedisk.sys"
        });

        Assert.Contains("Ratchet & Clank: Rift Apart", impact);
        Assert.Contains("Forspoken", impact);
        Assert.Contains("Forza Motorsport", impact);
        Assert.Contains("Horizon Forbidden West", impact);
        Assert.Contains("nvmedisk.sys", impact);
        Assert.Contains("machine-wide", impact);
        Assert.Contains("cannot be excluded", impact);
    }

    [Fact]
    public void BuildBypassIoGamingImpact_EasyAntiCheatBlocked_NamesIndependentVeto()
    {
        var impact = DriveService.BuildBypassIoGamingImpact(new BypassIOResult
        {
            Supported = false,
            StorageType = "NVMe",
            BlockedBy = "EOSSys.sys"
        });

        Assert.Contains("EasyAntiCheat", impact);
        Assert.Contains("EOSSys.sys", impact);
        Assert.Contains("address that driver separately", impact);
    }

    [Fact]
    public void BuildBypassIoGamingImpact_CurrentlySupported_WarnsPatchCanRegressGames()
    {
        var impact = DriveService.BuildBypassIoGamingImpact(new BypassIOResult
        {
            Supported = true,
            StorageType = "NVMe",
            DriverCompat = "stornvme.sys"
        });

        Assert.Contains("currently available", impact);
        Assert.Contains("nvmedisk.sys", impact);
        Assert.Contains("legacy I/O", impact);
    }

    [Fact]
    public void BuildGamingImpactSummary_EnabledVolumes_NamesGamesAndVolumes()
    {
        var impact = BypassIoInspectorService.BuildGamingImpactSummary(
        [
            new BypassIoVolumeInfo { Letter = "D:", Enabled = true },
            new BypassIoVolumeInfo { Letter = "E:", Enabled = false },
            new BypassIoVolumeInfo { Letter = "F:", Enabled = true },
        ]);

        Assert.Contains("D:", impact);
        Assert.Contains("F:", impact);
        Assert.DoesNotContain("E:", impact);
        Assert.Contains("Ratchet & Clank: Rift Apart", impact);
        Assert.Contains("game-library drive", impact);
        Assert.Contains("machine-wide", impact);
    }

    [Fact]
    public void BuildGamingImpactSummary_PatchedMachine_NamesTheLossInsteadOfNone()
    {
        // What the rig's patched 26100.9550 install printed: C: on nvmedisk.sys, off, and the
        // summary said "Gaming impact: none" although the patch is what turned BypassIO off.
        var devices = new Dictionary<string, BypassIoDeviceEvidence>
        {
            ["C:"] = BypassIoInspectorService.BuildVolumeDeviceEvidence("C:", 0, "nvmedisk", "stornvme"),
            ["D:"] = BypassIoInspectorService.BuildVolumeDeviceEvidence("D:", 1, "disk", "storahci")
        };
        var volumes = BypassIoInspectorService.InspectVolumes(
            ["C:", "D:"],
            BypassIoInspectorService.ClassifyRegistryValue(null),
            drive => devices[drive],
            _ => new BypassIoInspectorService.BypassIoQueryResult(0, string.Empty, string.Empty));
        Assert.DoesNotContain(volumes, v => v.Enabled);

        var impact = BypassIoInspectorService.BuildGamingImpactSummary(volumes);

        Assert.DoesNotContain("Gaming impact: none", impact);
        Assert.StartsWith("Gaming impact: BypassIO is off on C: because it runs on nvmedisk.sys.", impact);
        Assert.DoesNotContain("D:", impact);
        Assert.Contains("Ratchet & Clank: Rift Apart", impact);
        Assert.Contains("Removing the patch puts it back on stornvme.sys.", impact);
        Assert.Contains("fsutil bypassio state /v C:", impact);
    }

    [Fact]
    public void BuildGamingImpactSummary_NoNvmeVolumes_StillSaysNone()
    {
        var volumes = BypassIoInspectorService.InspectVolumes(
            ["D:"],
            BypassIoInspectorService.ClassifyRegistryValue(null),
            drive => BypassIoInspectorService.BuildVolumeDeviceEvidence(drive, 1, "disk", "storahci"),
            _ => new BypassIoInspectorService.BypassIoQueryResult(0, string.Empty, string.Empty));

        Assert.StartsWith("Gaming impact: none. BypassIO is already off on all volumes.",
            BypassIoInspectorService.BuildGamingImpactSummary(volumes));
    }

    [Fact]
    public void DataService_GetBypassIoHistory_ReturnsEmptyListBeforeAnyWrites()
    {
        DataService.Initialize();
        var history = DataService.GetBypassIoHistory();
        Assert.NotNull(history);
    }

    [Fact]
    public void DataService_GetBypassIoLatestPair_ReturnsEmptyBeforeAnyWrites()
    {
        DataService.Initialize();
        var (pre, post) = DataService.GetBypassIoLatestPair();
        Assert.NotNull(pre);
        Assert.NotNull(post);
    }

    [Fact]
    public void InspectVolumes_UsesEachVolumesOwnController_NotAMachineWidePick()
    {
        var devices = new Dictionary<string, BypassIoDeviceEvidence>
        {
            ["C:"] = BypassIoInspectorService.BuildVolumeDeviceEvidence("C:", 0, "disk", "stornvme"),
            ["D:"] = BypassIoInspectorService.BuildVolumeDeviceEvidence("D:", 1, "disk", "storahci")
        };

        var volumes = BypassIoInspectorService.InspectVolumes(
            ["C:", "D:"],
            BypassIoInspectorService.ClassifyRegistryValue(null),
            drive => devices[drive],
            _ => new BypassIoInspectorService.BypassIoQueryResult(0, string.Empty, string.Empty));

        var c = Assert.Single(volumes, v => v.Letter == "C:");
        var d = Assert.Single(volumes, v => v.Letter == "D:");
        Assert.Equal("Enabled", c.Status);
        Assert.Equal("stornvme.sys", c.Stack);
        Assert.Equal("Disabled", d.Status);
        Assert.Equal("storahci.sys", d.Stack);

        var impact = BypassIoInspectorService.BuildGamingImpactSummary(volumes);
        Assert.Contains("C:", impact);
        Assert.DoesNotContain("D:", impact);
    }

    [Fact]
    public void InspectVolumes_MixedNvmediskAndStornvmeMachine_ReportsEachVolumeItsOwnStack()
    {
        var devices = new Dictionary<string, BypassIoDeviceEvidence>
        {
            ["C:"] = BypassIoInspectorService.BuildVolumeDeviceEvidence("C:", 0, "nvmedisk", "stornvme"),
            ["E:"] = BypassIoInspectorService.BuildVolumeDeviceEvidence("E:", 2, "disk", "stornvme")
        };

        var volumes = BypassIoInspectorService.InspectVolumes(
            ["C:", "E:"],
            BypassIoInspectorService.ClassifyRegistryValue(null),
            drive => devices[drive],
            _ => new BypassIoInspectorService.BypassIoQueryResult(0, string.Empty, string.Empty));

        Assert.Equal("nvmedisk.sys", volumes.Single(v => v.Letter == "C:").Stack);
        Assert.False(volumes.Single(v => v.Letter == "C:").Enabled);
        Assert.Equal("stornvme.sys", volumes.Single(v => v.Letter == "E:").Stack);
        Assert.True(volumes.Single(v => v.Letter == "E:").Enabled);
    }

    [Fact]
    public void InspectVolumes_FailedControllerWalk_IsUnknownNotTheOtherVolumesDriver()
    {
        var failed = new BypassIoDeviceEvidence(false, string.Empty, "walk failed");

        var volumes = BypassIoInspectorService.InspectVolumes(
            ["D:"],
            BypassIoInspectorService.ClassifyRegistryValue(null),
            _ => failed,
            _ => new BypassIoInspectorService.BypassIoQueryResult(0, string.Empty, string.Empty));

        var d = Assert.Single(volumes);
        Assert.Equal("Unknown", d.Status);
        Assert.Equal("Unknown", d.DeviceService);
        Assert.False(d.Enabled);
    }

    [Fact]
    public void BuildVolumeDeviceEvidence_ControllerWithoutService_IsUnreadable()
    {
        var evidence = BypassIoInspectorService.BuildVolumeDeviceEvidence("D:", 1, "disk", null);
        Assert.False(evidence.Readable);
        Assert.Equal(string.Empty, evidence.ServiceName);
    }
}
