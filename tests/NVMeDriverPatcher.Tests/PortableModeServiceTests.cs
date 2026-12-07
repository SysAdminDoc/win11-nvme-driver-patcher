using NVMeDriverPatcher.Services;

namespace NVMeDriverPatcher.Tests;

public sealed class PortableModeServiceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "NVMePatcher_PortableTests_" + Guid.NewGuid().ToString("N"));

    public PortableModeServiceTests()
    {
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    [Fact]
    public void IsPortable_ReturnsFalseWithoutFlag()
    {
        Assert.False(PortableModeService.IsPortable(_dir));
    }

    [Fact]
    public void EnableDisable_TogglesPortableFlag()
    {
        var messages = new List<string>();

        Assert.True(PortableModeService.Enable(_dir, messages.Add));
        Assert.True(PortableModeService.IsPortable(_dir));
        Assert.Contains(messages, m => m.Contains("Portable mode enabled", StringComparison.OrdinalIgnoreCase));

        Assert.True(PortableModeService.Disable(_dir, messages.Add));
        Assert.False(PortableModeService.IsPortable(_dir));
        Assert.Contains(messages, m => m.Contains("Portable mode disabled", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void PortableDataPath_CreatesDataDirectory()
    {
        var path = PortableModeService.PortableDataPath(_dir);

        Assert.Equal(Path.Combine(_dir, "Data"), path);
        Assert.True(Directory.Exists(path));
    }

    [Fact]
    public void PortableDataPathCandidate_NamesTheFolderWithoutCreatingIt()
    {
        var path = PortableModeService.PortableDataPathCandidate(_dir);

        Assert.Equal(Path.Combine(_dir, "Data"), path);
        Assert.False(Directory.Exists(path));
    }

    [Fact]
    public void RuntimeWorkingDirectoryCheck_LeavesNoDataFolderBesideTheExe()
    {
        // From 5.1.0 this check created Data\ beside the exe while only comparing paths, so every
        // elevated run of an installed copy left an empty folder in Program Files and the MSI
        // uninstall left the install folder behind (24H2 rig, 2026-12-07).
        var data = Path.Combine(AppContext.BaseDirectory, "Data");
        if (Directory.Exists(data) && !Directory.EnumerateFileSystemEntries(data).Any())
            Directory.Delete(data);
        Assert.False(Directory.Exists(data), "A non-empty Data folder sits beside the test exe; remove it and rerun.");

        Assert.True(NVMeDriverPatcher.Models.AppConfig.IsRuntimeWorkingDirectory(data));
        Assert.False(Directory.Exists(data));
    }
}
