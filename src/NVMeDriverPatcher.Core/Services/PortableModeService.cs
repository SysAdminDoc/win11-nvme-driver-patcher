using System.IO;

namespace NVMeDriverPatcher.Services;

// Portable mode — when `portable.flag` sits next to the exe OR `--portable` is passed,
// redirect all writable state to a `Data\` folder beside the exe. Lets sysadmins drop the
// binary on a USB stick and keep config/watchdog/etl/backups self-contained.
public static class PortableModeService
{
    private const string FlagFile = "portable.flag";
    private const string PortableDataDir = "Data";

    public static bool IsPortable()
    {
        try { return IsPortable(AppContext.BaseDirectory); }
        catch { return false; }
    }

    internal static bool IsPortable(string exeDir)
    {
        try
        {
            if (string.IsNullOrEmpty(exeDir)) return false;
            return File.Exists(Path.Combine(exeDir, FlagFile));
        }
        catch { return false; }
    }

    public static string? PortableDataPath()
    {
        try { return PortableDataPath(AppContext.BaseDirectory); }
        catch { return null; }
    }

    internal static string? PortableDataPath(string exeDir)
    {
        try
        {
            var dir = PortableDataPathCandidate(exeDir);
            if (dir is null) return null;
            Directory.CreateDirectory(dir);
            return dir;
        }
        catch { return null; }
    }

    /// <summary>
    /// Where portable mode keeps its state, without creating the folder. Use it for path
    /// comparisons: an installed copy lives in Program Files, and a Data folder made there outside
    /// portable mode is left behind by the MSI uninstall.
    /// </summary>
    public static string? PortableDataPathCandidate()
    {
        try { return PortableDataPathCandidate(AppContext.BaseDirectory); }
        catch { return null; }
    }

    internal static string? PortableDataPathCandidate(string exeDir) =>
        string.IsNullOrEmpty(exeDir) ? null : Path.Combine(exeDir, PortableDataDir);

    /// <summary>
    /// Creates portable.flag beside the exe. After the next launch the app writes state to
    /// `Data\` beside the exe instead of the shared ProgramData directory.
    /// </summary>
    public static bool Enable(Action<string>? log = null)
    {
        try { return Enable(AppContext.BaseDirectory, log); }
        catch (Exception ex)
        {
            log?.Invoke($"[ERROR] Could not enable portable mode: {ex.Message}");
            return false;
        }
    }

    internal static bool Enable(string exeDir, Action<string>? log = null)
    {
        try
        {
            var flag = Path.Combine(exeDir, FlagFile);
            File.WriteAllText(flag, $"Portable mode enabled at {DateTime.UtcNow:O}. Delete this file to return to shared ProgramData mode.");
            log?.Invoke($"[OK] Portable mode enabled. Data directory: {Path.Combine(exeDir, PortableDataDir)}");
            return true;
        }
        catch (Exception ex)
        {
            log?.Invoke($"[ERROR] Could not enable portable mode: {ex.Message}");
            return false;
        }
    }

    public static bool Disable(Action<string>? log = null)
    {
        try { return Disable(AppContext.BaseDirectory, log); }
        catch (Exception ex)
        {
            log?.Invoke($"[ERROR] Could not disable portable mode: {ex.Message}");
            return false;
        }
    }

    internal static bool Disable(string exeDir, Action<string>? log = null)
    {
        try
        {
            var flag = Path.Combine(exeDir, FlagFile);
            if (File.Exists(flag)) File.Delete(flag);
            log?.Invoke("[OK] Portable mode disabled. Data returns to %ProgramData%\\NVMePatcher on next launch.");
            return true;
        }
        catch (Exception ex)
        {
            log?.Invoke($"[ERROR] Could not disable portable mode: {ex.Message}");
            return false;
        }
    }
}
