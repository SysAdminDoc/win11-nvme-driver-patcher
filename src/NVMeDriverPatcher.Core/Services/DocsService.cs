using System.Text;

namespace NVMeDriverPatcher.Services;

// Offline doc reference — `NVMeDriverPatcher.Cli docs [topic]` prints a focused section so
// a sysadmin working on a locked-down box without browser access can still answer their
// own questions. Content is curated, not generated — each topic is a short, stable answer
// to one recurring question from the support queue.
public static class DocsService
{
    private static readonly Dictionary<string, string> Topics = new(StringComparer.OrdinalIgnoreCase)
    {
        ["index"] = @"
Available topics:
  overview         What this tool does and why.
  profiles         Safe vs Full patch profiles.
  recovery         How to recover if the system won't boot.
  watchdog         The post-patch stability watchdog + auto-revert.
  bypassio         DirectStorage / BypassIO gaming impact.
  vivetool         The post-block FeatureStore fallback path.
  buildrules       Windows build support matrix.
  firmware         Controller/firmware compatibility hints.
  gpo              Group Policy / ADMX deployment for fleets.
  portable         Portable-mode deployment.
  privacy          What goes online (the update check) and the local compat report.
  featureflags     The native Feature flags page for Experimental-channel Insiders.
  driverworkaround Custom INF / TESTSIGNING native NVMe workarounds.
  uninstall        Removing the app cleanly.
",
        ["overview"] = @"
NVMe Driver Patcher enables the Server 2025 Native NVMe driver (nvmedisk.sys) on
Windows 11 by writing three feature-management override keys and two SafeBoot keys.
The patch swaps the storage stack from the legacy stornvme.sys to the new native path,
which showed its gains at high queue depths (servers, heavy parallel I/O). Ordinary
desktop use may see little or no change, and StorageReview's Windows Server testing
measured 4K random writes slightly slower. BypassIO support is lost in exchange, which
affects DirectStorage-aware games.
",
        ["profiles"] = @"
Safe profile (default)    Writes only the primary feature flag (735209102) + both
                          SafeBoot keys. Community BSOD reports cluster on the two
                          extended flags, and Safe mode avoids them.
Full profile              Adds UxAccOptimization (1853569164). Higher peak performance
                          on some drives, and a higher BSOD correlation per early 2026
                          community threads.
Standalone_Future         156965516 is a separate opt-in on top of Full (the Settings
                          checkbox, or --standalone-future in the CLI). While it's
                          set, DISM /ScanHealth reports component store corruption
                          (seen on 24H2 26100.9550). SFC stays clean, and the report
                          clears once the value is removed and Windows restarts.

Flip via `apply --safe` / `apply --full` or the GUI's Install Mode radio.
",
        ["recovery"] = @"
1. Recovery Kit (recommended). Generate one before applying; copy it to a USB stick.
   Boot to WinRE, run Remove_NVMe_Patch.bat from the USB. See also: CLI `winpe`.
2. Offline reg edit from WinRE. See the README's 'System won't boot' section for the
   full reg load / reg delete / reg unload sequence.
3. Auto-disable. Windows disables the native driver after 2-3 consecutive failed boots.
4. Driver method (force-loaded). If nvmedisk.sys was forced via Device Manager or PnPUtil
    (no registry keys / fallback flags, `status` shows enablement source 'untracked'), the
   .reg/.bat will NOT revert it. Capture evidence first with
   `pnputil /enum-drivers /files`, then revert in Device Manager: Disk drives > your NVMe >
   Update driver > Browse > Let me pick > select the Standard NVM Express Controller /
   stornvme. If an OEM INF is confirmed, remove it with
   `pnputil /delete-driver <oem#.inf> /uninstall` only after rollback proof.
5. WinRE driver hardening. `winre-inject` previews the DISM plan to inject stornvme.inf
   into winre.wim, taking the Driver Store package so the image gets the running system's build. `winre-inject --apply` backs up winre.wim, logs SHA-256 before/after,
   mounts under the app working dir, commits or discards, and runs DISM cleanup on failure.
   A read-only look at the image's driver list comes first: an image that already carries that
   stornvme version or newer is left alone, and a newer package replaces the older injected copy.
   The oldest backup (the image from before the first injection) and the newest stay under the
   working dir's backups folder; the ones between are removed.
   After applying, boot into WinRE once and confirm the system volume is accessible.
6. Windows recovery features. Preflight and `recovery-proof` report Point-in-Time Restore
   availability plus the newest restore point's age when SystemRestore exposes it, and read
   Quick Machine Recovery and automatic remediation state from `reagentc`. They don't count
   toward readiness. The offline Recovery Kit, registry backup and proof gate come first.

If removal reports registry-override ownership residue, do not take ownership of a live
registry key. From WinRE Command Prompt, back up the offline SYSTEM hive, then use the
following last-resort sequence (replace W: and 001 with the Windows volume and control set):
copy W:\Windows\System32\config\SYSTEM W:\Windows\System32\config\SYSTEM.nvme-backup
takeown /f W:\Windows\System32\config\SYSTEM /a
reg load HKLM\NVME_OFFLINE W:\Windows\System32\config\SYSTEM
reg delete HKLM\NVME_OFFLINE\ControlSet001\Policies\Microsoft\FeatureManagement\Overrides /v VALUE_NAME /f
reg unload HKLM\NVME_OFFLINE
Delete only this tool's values that the report still lists; never delete the entire
Overrides key. The report lists any other values there separately, for information. Those
belong to Windows (Known Issue Rollback policies, for example) or another tool, so leave
them alone. If the hive cannot be loaded or edited, stop and use the backup or System Restore.
",
        ["watchdog"] = @"
The post-patch watchdog counts storage-stack distress signals (Storport 129, disk 51/153,
BugCheck 1001, Kernel-Power 41) inside a user-configurable window (default 48h). If the
count crosses the revert threshold AND AutoRevertEnabled is true, the next-boot
AutoRevertService stages an uninstall. Tune via HKLM Policies or the CLI's
`register-tasks` + watchdog.json.

The scheduled tasks run the CLI as SYSTEM, so `register-tasks` only registers them when the
CLI runs from Program Files or the folder the MSI installed to, and only if nobody but
administrators can change that folder or rename the ones above it. A portable copy is
refused. `status` warns about any task already registered against a program someone else
could change.

Storport Event ID 129 means a command timeout / device reset. Treat repeated
command timeout (Storport 129) events as a strong revert signal, especially when paired
with disk 51/153 paging or reset events.
",
["bypassio"] = @"
On nvmedisk.sys, Windows reports the storage stack as not BypassIO compatible, so
DirectStorage titles such as Ratchet & Clank: Rift Apart, Forspoken, Forza Motorsport, and
Horizon Forbidden West can fall back to legacy I/O with higher CPU use or stutter. The
driver's own INF declares BypassIO support, and on 24H2 26100.9550 fsutil names volmgr.sys
as the blocker. Run fsutil bypassio state /v C: to see what your build names.
The native-NVMe mutation is machine-wide; a game-library drive
cannot be excluded independently. Remove the patch or accept that global tradeoff.
EasyAntiCheat's EOSSys.sys can also veto BypassIO
independently, so an EOSSys.sys blocker is separate from the storage-driver choice.
The live verdict uses the non-localized storport EnableBypassIO DWORD and the PnP
DEVPKEY_Device_Service storage binding. Windows doesn't set that DWORD on a stock install, and
a missing value means the default, which allows BypassIO. Any value other than 1 turns it off. fsutil output is retained as diagnostic evidence,
but localized output is never parsed for the Enabled/Disabled decision.
",
        ["vivetool"] = @"
Microsoft silently neutered the FeatureManagement override path on early 2026 Insider
builds. The fallback writes build-specific feature IDs to FeatureStore instead. Native FeatureStore
is primary; ViVeTool is used only as a secondary cross-check if native both-store verification fails.
The trusted ViVeTool release is v0.3.4, published 2025-03-10. Its upstream is dormant and its
feature dictionary may not cover current Windows builds, so it is not a current enablement source.
The directly evidenced 24H2 build 26100.8106 uses 60786016 + 48433719; adjacent 26100
UBRs are NOT inferred from that single report. 25H2 26200 builds below UBR 8524 use
55369237 + 48433719 (49453572 is Always Enabled and probe-only). The reviewed feature_ids.json
catalog resolves the sampled branch and UBR before selecting a set; it does not use a blanket
build-number cutoff. Other 26100 builds, build 26200.8524+, 26201-26299,
and 26300+ have no sourced registry or fallback route that binds GenNvmeDisk; treat
them as verify/monitor/rollback-only. `featurestore` probes whether a fallback has been
applied and reports the candidate second gate 48613417 when the branch exposes it; the
candidate is diagnostic only. `fallback` applies the native-first path only when the build rule permits it.
The ViVeTool path is integrity-pinned to the trusted release above and is a secondary cross-check,
not the primary route.
",
        ["buildrules"] = @"
The app and CLI load windows_build_rules.json at runtime before recommending an enablement
path. Current client buckets:

* 24H2 26100.8106: exact community-evidenced FeatureStore fallback interval.
* Other 24H2 26100/26101-26199 builds: verify/monitor/rollback only; no exact sourced path.
* 25H2 26200.0-26200.8523: registry override is blocked; use the 25H2 FeatureStore fallback.
* 25H2 26200.8524+ and 26201-26299: verify/monitor/rollback only; no known bind path.
* 26H2 (26300.x) and newer builds (26300+): verify/monitor/rollback only; registry
  and fallback routes are not expected to bind. Experimental-channel Insiders: check Settings >
  Windows Update > Windows Insider Program > Feature flags first.
* Pre-24H2 client builds: verify/monitor/rollback only; no sourced working interval.

Server 2025 has a separate official opt-in path. Run `status` or preflight on the target
machine and prefer that result over static docs if Microsoft changes build behavior.
",
        ["firmware"] = @"
compat.json ships a curated `{controller, firmware} -> {Good, Caution, Bad, Unknown}`
map. Preflight surfaces hits. Drop a custom compat.json at
%ProgramData%\NVMePatcher\ to override the shipped defaults. Use `firmware` CLI to
inspect the active DB; `compat-checksum` flags when a local copy differs from shipped.
",
        ["gpo"] = @"
packaging/admx/NVMeDriverPatcher.admx + en-US/*.adml provide Group Policy templates.
Copy the ADMX to C:\Windows\PolicyDefinitions\ (the ADML to the en-US\ subfolder).
Policies land under HKLM\SOFTWARE\Policies\SysAdminDoc\NVMeDriverPatcher and override
shared config.json. Nine policies: PatchProfile, IncludeServerKey, IncludeStandaloneFuture,
SkipWarnings, WatchdogAutoRevert, WatchdogWindowHours, CheckForUpdates,
PersistenceGuardEnabled, PersistenceGuardMaxReapplies.
",
        ["portable"] = @"
Create portable.flag beside the exe (or run `portable-enable`) and the working dir
redirects diagnostics, exports, and user settings to Data\ beside the exe. Boot-critical
mutation/recovery state always remains in the protected ProgramData State directory so a
portable folder cannot replace an elevated rollback baseline. `portable-disable` removes the flag.
`register-tasks` refuses a portable copy, because its tasks run the CLI as SYSTEM.
",
        ["privacy"] = @"
The app collects nothing about you or this PC and never assigns it an ID. It goes online only for:
- The update check: when the GUI opens it asks GitHub's public releases API for the newest
  version. The request carries the app version and nothing else. Turn it off in Settings,
  with the CheckForUpdates Group Policy, or install with `msiexec /i <msi> DISABLEUPDATECHECK=1`.
  The CLI never checks on its own. `update-check` runs only when you type it.
- Downloads you start: DiskSpd for a benchmark, ViVeTool when the built-in apply method fails.
`compat-report` saves compat_report.json (appVersion, osBuild, CPU vendor/family, controllers
with model, firmware and migrated, profile, verification outcome, watchdog counts, reliability
delta, benchmark delta) to the data folder. It is never uploaded. Attach it to a GitHub issue
if you want to share it.
",
        ["featureflags"] = @"
Starting with Insider build 26300.8155, Windows 11 has a built-in 'Feature flags' page
under Settings > Windows Update > Windows Insider Program. It's there for Insiders on the
Experimental channel. A retail 26H2 PC (also build 26300) outside the Insider program
doesn't have it. If you do have it, check there FIRST: Microsoft may expose native NVMe as an official, supported toggle.
An official toggle is always preferable to this tool's overrides. On these builds the
registry and ViVeTool routes do not bind the driver anyway (the GenNvmeDisk compatible ID
was removed). If a native NVMe flag appears on that page, use it and treat this tool as a
verify/monitor/rollback helper rather than the enabler.
",
        ["driverworkaround"] = @"
Some 26200.8524+ community experiments force nvmedisk.sys with a custom/test-signed INF
and BCD TESTSIGNING. That changes driver-store state outside this tool's registry and
FeatureStore rollback model. Preflight and diagnostics flag three evidence types:

* BCD TESTSIGNING is enabled.
* nvmedisk/NvmeDisk is bound through an OEM INF or non-Microsoft provider.
* a controller exposes a custom `SCSI\DiskNVMe____` match.

This app will not automate or remove that route. Capture evidence with
`pnputil /enum-drivers /files`; revert through Device Manager or remove the confirmed OEM
package with `pnputil /delete-driver <oem#.inf> /uninstall` only after you have rollback
proof and know which INF owns the binding.
",
        ["uninstall"] = @"
1. Remove the patch:   `NVMeDriverPatcher.Cli remove`  (restart required)
2. Clean local data:   `NVMeDriverPatcher.Cli clean-data`  (removes logs, ETL, backups, DB;
                       keeps the newest WinRE image backup and tells you where it is)
3. Unregister tasks:   `NVMeDriverPatcher.Cli unregister-tasks`
4. If installed via MSI: use Programs and Features. Otherwise just delete the exe.

Removal checks this tool's values under the FeatureManagement Overrides key. Other values
there, such as Known Issue Rollback policies, belong to Windows or another tool. Removal
lists them for information and leaves them alone, and they never make a removal partial.
If it reports that the current user cannot rewrite one of this tool's values, the owner may
be TrustedInstaller and ViVeTool /fullreset can fail independently. Use the WinRE
ownership-recovery sequence in docs recovery: back up SYSTEM, takeown the offline hive
file, reg load, delete only the reported value with reg delete, then reg unload.
"
    };

    public static string Render(string topic)
    {
        if (string.IsNullOrWhiteSpace(topic)) topic = "index";
        if (Topics.TryGetValue(topic, out var content))
            return "# " + topic + Environment.NewLine + content.TrimEnd();
        var sb = new StringBuilder();
        sb.AppendLine($"Unknown topic '{topic}'. Available topics:");
        sb.AppendLine(Topics["index"].TrimEnd());
        return sb.ToString();
    }
}
