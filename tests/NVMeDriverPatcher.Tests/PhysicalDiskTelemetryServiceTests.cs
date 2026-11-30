using NVMeDriverPatcher.Services;

namespace NVMeDriverPatcher.Tests;

// The live `Collect()` path requires WMI and a real `root\Microsoft\Windows\Storage`
// namespace — exercising it in unit tests would either be a no-op (no disks) or a
// non-deterministic live-machine test. Instead we test the small pure helpers: the
// per-disk reliability-counter query and the status name maps.
public sealed class PhysicalDiskTelemetryServiceTests
{
    [Fact]
    public void ReliabilityCounterQuery_FollowsTheDiskAssociation()
    {
        // MSFT_StorageReliabilityCounter can't be enumerated on its own: on 26300.9974 the old
        // `SELECT ... WHERE DeviceId=` returned no rows for every disk, so temperature, wear and
        // power-on hours were always blank. Windows only reaches it from the disk. The ObjectId
        // also carries embedded double quotes, so a hand-escaped path came back "Invalid query";
        // the query has to start from the disk's own WMI path.
        const string relativePath =
            "MSFT_PhysicalDisk.ObjectId=\"{1}\\\\\\\\HOST\\\\root/Microsoft/Windows/Storage/Providers_v2\\\\SPACES_PhysicalDisk.ObjectId=\\\"{9a8fc75b}:PD:{b4b6a96b}\\\"\"";

        var query = PhysicalDiskTelemetryService.BuildReliabilityCounterQuery(relativePath);

        Assert.StartsWith("associators of {" + relativePath + "}", query, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("resultclass = MSFT_StorageReliabilityCounter", query, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("DeviceId", query, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void HealthStatusName_HandlesKnownCodes()
    {
        Assert.Equal("Healthy", PhysicalDiskTelemetryService.HealthStatusName((ushort)0));
        Assert.Equal("Warning", PhysicalDiskTelemetryService.HealthStatusName((ushort)1));
        Assert.Equal("Unhealthy", PhysicalDiskTelemetryService.HealthStatusName((ushort)2));
        Assert.Equal("Unknown", PhysicalDiskTelemetryService.HealthStatusName((ushort)5));
    }

    [Fact]
    public void HealthStatusName_FallsBackForUnknownCode()
    {
        // An unknown ushort falls through to the default arm so support can see the raw
        // value instead of a misleading "Healthy" (the previous default was the first switch
        // arm, which would silently lie about a disk in a warning state).
        Assert.Equal("Health(99)", PhysicalDiskTelemetryService.HealthStatusName((ushort)99));
    }

    [Fact]
    public void HealthStatusName_HandlesNullAndWrongType()
    {
        Assert.Equal("Unknown", PhysicalDiskTelemetryService.HealthStatusName(null));
        Assert.Equal("Unknown", PhysicalDiskTelemetryService.HealthStatusName("not a ushort"));
    }

    [Fact]
    public void MediaTypeName_RecognizesCommonTypes()
    {
        Assert.Equal("SSD", PhysicalDiskTelemetryService.MediaTypeName((ushort)4));
        Assert.Equal("HDD", PhysicalDiskTelemetryService.MediaTypeName((ushort)3));
        Assert.Equal("SCM", PhysicalDiskTelemetryService.MediaTypeName((ushort)5));
    }

    [Fact]
    public void BusTypeName_RecognizesNvme()
    {
        Assert.Equal("NVMe", PhysicalDiskTelemetryService.BusTypeName((ushort)17));
        Assert.Equal("SATA", PhysicalDiskTelemetryService.BusTypeName((ushort)11));
        Assert.Equal("USB", PhysicalDiskTelemetryService.BusTypeName((ushort)7));
    }
}
