using Microsoft.Win32;
using NVMeDriverPatcher.Models;

namespace NVMeDriverPatcher.Services;

public class PolicyOverlay
{
    public PatchProfile? PatchProfile { get; set; }
    public bool? IncludeServerKey { get; set; }
    public bool? IncludeStandaloneFuture { get; set; }
    public bool? SkipWarnings { get; set; }
    public bool? WatchdogAutoRevert { get; set; }
    public int? WatchdogWindowHours { get; set; }
    // Group Policy or the MSI's DISABLEUPDATECHECK=1 (which writes the same value).
    public bool? CheckForUpdates { get; set; }
    public bool? PersistenceGuardEnabled { get; set; }
    public int? PersistenceGuardMaxReapplies { get; set; }

    public bool AnyApplied =>
        PatchProfile is not null || IncludeServerKey is not null || IncludeStandaloneFuture is not null ||
        SkipWarnings is not null ||
        WatchdogAutoRevert is not null || WatchdogWindowHours is not null ||
        CheckForUpdates is not null || PersistenceGuardEnabled is not null ||
        PersistenceGuardMaxReapplies is not null;
}

// Reads the Group Policy values written by the shipped ADMX template at
// HKLM\SOFTWARE\Policies\SysAdminDoc\NVMeDriverPatcher. Policy values take precedence over
// the user's config.json — if a sysadmin has pinned "PatchProfile = Safe" via GPO, the
// per-user setting becomes advisory.
public static class GpoPolicyService
{
    // The MSI's DISABLEUPDATECHECK component writes under this key too (InstallerContentTests).
    internal const string PolicySubKey = @"SOFTWARE\Policies\SysAdminDoc\NVMeDriverPatcher";

    public static PolicyOverlay Read()
    {
        var overlay = new PolicyOverlay();
        try
        {
            using var hklm = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = hklm.OpenSubKey(PolicySubKey);
            if (key is null) return overlay;

            overlay.PatchProfile = ReadProfile(key, "PatchProfile");
            overlay.IncludeServerKey = ReadBoolDword(key, "IncludeServerKey");
            overlay.IncludeStandaloneFuture = ReadBoolDword(key, "IncludeStandaloneFuture");
            overlay.SkipWarnings = ReadBoolDword(key, "SkipWarnings");
            overlay.WatchdogAutoRevert = ReadBoolDword(key, "WatchdogAutoRevert");
            // Schema bounds (watchdog.schema.json / ADMX): 1–168 hours. Out-of-range or
            // wrapped values from a malformed GPO must not break watchdog timer math.
            overlay.WatchdogWindowHours = ReadIntDword(key, "WatchdogWindowHours", min: 1, max: 168);
            overlay.CheckForUpdates = ReadBoolDword(key, "CheckForUpdates");
            overlay.PersistenceGuardEnabled = ReadBoolDword(key, "PersistenceGuardEnabled");
            // Same bounds as AppConfig's clamp: 0 means detect-but-never-act, and an unbounded
            // value from a malformed GPO must not become a boot-loop generator.
            overlay.PersistenceGuardMaxReapplies = ReadIntDword(key, "PersistenceGuardMaxReapplies", min: 0, max: 10);
        }
        catch
        {
            // Permission denied or hive missing. The overlay stays empty — user config wins.
        }
        return overlay;
    }

    /// <summary>
    /// Apply the policy overlay to a loaded config. Values the policy pins take precedence
    /// over whatever the user set locally; unspecified policy values leave the config alone.
    /// </summary>
    public static WatchdogStateSaveResult? ApplyTo(AppConfig config, PolicyOverlay overlay)
    {
        if (overlay.PatchProfile is PatchProfile profile) config.PatchProfile = profile;
        if (overlay.IncludeServerKey is bool inc) config.IncludeServerKey = inc;
        if (overlay.IncludeStandaloneFuture is bool future) config.IncludeStandaloneFuture = future;
        if (overlay.SkipWarnings is bool skip) config.SkipWarnings = skip;
        if (overlay.CheckForUpdates is bool updates) config.CheckForUpdates = updates;
        if (overlay.PersistenceGuardEnabled is bool guard) config.PersistenceGuardEnabled = guard;
        if (overlay.PersistenceGuardMaxReapplies is int guardMax) config.PersistenceGuardMaxReapplies = guardMax;

        if (overlay.WatchdogAutoRevert is not null || overlay.WatchdogWindowHours is not null)
        {
            return EventLogWatchdogService.UpdateState(config, state =>
                {
                    if (overlay.WatchdogAutoRevert is bool autoRevert) state.AutoRevertEnabled = autoRevert;
                    if (overlay.WatchdogWindowHours is int hours) state.WindowHours = hours;
                });
        }

        return null;
    }

    /// <summary>
    /// Puts back any pinned value that a command-line flag or a local toggle changed after
    /// <see cref="ApplyTo"/> ran, so policy keeps winning for the whole run. Covers the settings
    /// a user can change at run time (profile and the two optional flags). Returns one entry per
    /// setting it had to restore, with the pinned value, so callers can warn once for each.
    /// </summary>
    public static IReadOnlyList<(string Setting, string PinnedValue)> ReapplyPins(AppConfig config, PolicyOverlay overlay)
    {
        var restored = new List<(string, string)>();
        if (overlay.PatchProfile is PatchProfile profile && config.PatchProfile != profile)
        {
            config.PatchProfile = profile;
            restored.Add((nameof(PolicyOverlay.PatchProfile), profile.ToString()));
        }
        if (overlay.IncludeServerKey is bool serverKey && config.IncludeServerKey != serverKey)
        {
            config.IncludeServerKey = serverKey;
            restored.Add((nameof(PolicyOverlay.IncludeServerKey), serverKey ? "on" : "off"));
        }
        if (overlay.IncludeStandaloneFuture is bool future && config.IncludeStandaloneFuture != future)
        {
            config.IncludeStandaloneFuture = future;
            restored.Add((nameof(PolicyOverlay.IncludeStandaloneFuture), future ? "on" : "off"));
        }
        return restored;
    }

    private static PatchProfile? ReadProfile(RegistryKey key, string valueName)
    {
        try
        {
            // The ADMX writes "Safe"/"Full" as REG_SZ via enabledValue/disabledValue.
            var raw = key.GetValue(valueName) as string;
            if (string.IsNullOrWhiteSpace(raw)) return null;
            return Enum.TryParse<PatchProfile>(raw, ignoreCase: true, out var parsed)
                   && Enum.IsDefined(typeof(PatchProfile), parsed)
                ? parsed
                : null;
        }
        catch { return null; }
    }

    private static bool? ReadBoolDword(RegistryKey key, string valueName)
    {
        try
        {
            var raw = key.GetValue(valueName);
            return raw switch
            {
                int i => i != 0,
                long l => l != 0,
                _ => null
            };
        }
        catch { return null; }
    }

    private static int? ReadIntDword(RegistryKey key, string valueName, int min, int max)
    {
        try
        {
            var raw = key.GetValue(valueName);
            // Range-validate instead of blind-casting: a QWORD > int.MaxValue would wrap
            // negative through (int)l, and an out-of-range DWORD is a policy authoring
            // error — both fall back to "no policy value" so defaults apply.
            long? value = raw switch
            {
                int i => i,
                long l => l,
                _ => null
            };
            if (value is not long v) return null;
            return v >= min && v <= max ? (int)v : null;
        }
        catch { return null; }
    }
}
