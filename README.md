<p align="center">
  <img src="https://github.com/user-attachments/assets/68963fd7-fc98-4d91-bd83-b13768fff161" alt="NVMe Driver Patcher" width="300">
</p>

# NVMe Driver Patcher for Windows 11

A GUI + CLI tool to enable the experimental Windows Server 2025 Native NVMe driver (nvmedisk.sys) on Windows 11, replacing the legacy SCSI translation layer for improved NVMe performance.

> **Before you try it:** the measured gains show up at high queue depths, the kind of load servers and heavy parallel I/O create. Ordinary desktop use may see little or no change. [Details below](#what-does-this-do).

![Version](https://img.shields.io/badge/Version-5.7.0-blue)
![.NET](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)
![Windows 11](https://img.shields.io/badge/Windows-11-0078D4?logo=windows11)
![License](https://img.shields.io/badge/License-MIT-green)

<p align="center">
  <a href="https://ko-fi.com/X8K126YVER">
    <img height="42" src="https://storage.ko-fi.com/cdn/kofi2.png?v=3" alt="Buy me a coffee on Ko-fi" />
  </a>
</p>

<p align="center">
  <sub><em>If NVMe Driver Patcher helps your system, a coffee helps me keep its safety checks and recovery tools current.</em></sub>
</p>

## Quick Start

**GUI (recommended)**: download [`NVMeDriverPatcher.exe`](https://github.com/SysAdminDoc/win11-nvme-driver-patcher/releases/latest/download/NVMeDriverPatcher.exe) from the latest release and run it. Administrator elevation is automatic; no install or prerequisites needed (self-contained single file).

**CLI (automation/fleets)**: download [`NVMeDriverPatcher.Cli.exe`](https://github.com/SysAdminDoc/win11-nvme-driver-patcher/releases/latest/download/NVMeDriverPatcher.Cli.exe):

```powershell
.\NVMeDriverPatcher.Cli.exe status
.\NVMeDriverPatcher.Cli.exe apply --safe
```

**Windows on ARM** releases also ship `*-win-arm64.exe` portable builds for GUI, CLI, tray,
and watchdog. These are diagnostic/status builds until Microsoft ships an ARM64 `nvmedisk.sys`;
use the x64 assets under emulation if you need the current native-NVMe enablement path.

**MSI (managed deployment)**: `NVMeDriverPatcher-<version>.msi` from the release installs GUI + CLI + tray per-machine under Program Files (it refuses any other folder, since a standard user can often rename a folder elsewhere and swap in their own programs). The real-time watchdog service is an opt-in feature: `ADDLOCAL=ALL` on a fresh install, or `ADDLOCAL=WatchdogService` to add it to an existing one.

<details>
<summary><b>Legacy PowerShell script (deprecated)</b></summary>

Download [`NVMe_Driver_Patcher.ps1`](https://github.com/SysAdminDoc/win11-nvme-driver-patcher/releases/latest/download/NVMe_Driver_Patcher.ps1), read it, then run it from the folder you saved it to:

```powershell
.\NVMe_Driver_Patcher.ps1
```

> **Deprecated: read/recover-only on every build.** The script's unsafe registry-only apply
> path has been retired because it could report success without a driver bind and bypassed the
> maintained app's build policy and recovery ledger. `-Apply` now exits 5 before elevation or
> any machine change and points to the current GUI/CLI. These capabilities remain:
>
> | Capability | Legacy script | GUI / CLI |
> |---|---|---|
> | Status, patch removal, diagnostics, verification/recovery exports | ✅ | ✅ |
> | Apply/reinstall + Safe Boot provisioning | ❌ | ✅ |
> | Native FeatureStore fallback for post-block builds (ViVeTool only after native failure) | ❌ | ✅ |
> | Post-reboot bind verification (honest status) | ❌ | ✅ |
> | Watchdog auto-revert, minidump triage, reliability correlation | ❌ | ✅ |
> | Global-scope warning, dry-run preview, recovery USB builder | ❌ | ✅ |
>
> It remains in releases for air-gapped status, removal, diagnostics, and recovery/export use.
</details>

### If Windows blocks it

The release files aren't code-signed yet (see the [code signing policy](#code-signing-policy)). The first time you run one, SmartScreen may say "Windows
protected your PC". Click **More info**, then **Run anyway**.

Smart App Control is stricter. When it's on, Windows blocks unsigned apps it has no reputation
for, and Microsoft doesn't offer an exception for a single app. That can hit the exes, the MSI
and the PowerShell module. Check it under Windows Security > App & browser control > Smart App
Control settings:

- **Evaluation** doesn't block anything, though Windows may switch it on later.
- **On** leaves one way through: turn Smart App Control off on that page, then run the tool.
  Windows 11 25H2 with the April 2026 Windows Security update lets you turn it back on later.
  Older builds can't, so decide before you switch it off.

The support bundle records which state your PC is in, and the update badge and the CLI's
`update-check` warn when it's on and a new version is out.

### Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

Signing for the Windows release files is being set up, so until the first signed release they're unsigned and the steps above still apply. After that, every signed file is built from this repository by GitHub Actions ([the release workflow](.github/workflows/release-signed.yml), with the signing rules in [packaging/signpath](packaging/signpath/release.xml)), and each release is approved by hand before it's signed.

- Committers and reviewers: [SysAdminDoc](https://github.com/SysAdminDoc)
- Approvers: [SysAdminDoc](https://github.com/SysAdminDoc)

**Privacy.** NVMe Driver Patcher doesn't collect telemetry or analytics, and it never gives your PC an ID. When its window opens, it asks GitHub whether a newer release is out so it can show an update badge, and that request carries only the app version. You can turn that off in Settings, with the `CheckForUpdates` Group Policy, or with the box on the installer's privacy page (`DISABLEUPDATECHECK=1` for a silent install). The command-line tool never checks on its own. The app downloads Microsoft's DiskSpd only when you run a benchmark, and ViVeTool only if the built-in method fails while it applies the patch. Compatibility reports stay on your PC as a file you can attach to an issue yourself. Nothing else is sent anywhere.

### Verify the download (recommended)

Every release also carries a combined [`SHA256SUMS.txt`](https://github.com/SysAdminDoc/win11-nvme-driver-patcher/releases/latest/download/SHA256SUMS.txt) listing every asset's hash.
Download it into the same folder as whatever you saved, then verify locally before running
anything. This catches a tampered CDN, a corrupted download, or a masquerading file under the
same name:

```powershell
# Verify any single artifact against SHA256SUMS.txt
$file = 'NVMe_Driver_Patcher.ps1'
$expected = ((Get-Content .\SHA256SUMS.txt | Select-String -Pattern ([regex]::Escape($file))) -split '\s+')[0]
$actual = (Get-FileHash -Algorithm SHA256 -Path $file).Hash.ToLower()
if ($expected -eq $actual) { "OK: $file" } else { "MISMATCH: expected $expected, got $actual" }
```

When a newer release is out, the app shows a version badge in its title bar that opens the
release page. It doesn't download or replace itself, so check what you download the same way as
above.

### Update signing

Releases newer than v5.6.0 carry `update-manifest.json` and `update-manifest.json.sig`. The manifest
lists the release version, the oldest version allowed to update straight to it, an expiry date
and the SHA-256 of every release file. It's signed with an ECDSA P-256 key that never leaves the
maintainer's machine, and the app ships the public half. This isn't code signing (the exes stay
unsigned). It's a check the app runs itself.

`NVMeDriverPatcher.Cli.exe update-check` reads the latest release's manifest and says whether it
verifies: the signature matches a key the app ships with, the manifest names that release and a
newer version than the one installed, and it hasn't expired. When it does, it prints the SHA-256
the GUI exe has to have, so you can compare it with `Get-FileHash` after downloading. Replacing an
exe and its `.sha256` file on GitHub doesn't change that hash. A release without a manifest
(v5.6.0 and older) says so instead.

**Key rotation.** Each version trusts two public keys. Releases are signed with the first. To
rotate, a release moves the second key into first place, adds a fresh second key, and is signed
with the key every installed copy already trusts. Copies from before the rotation accept it, and
the retired key is gone from then on. If a signing key ever leaked, the same step drops it, and
the CHANGELOG would say so.

## What Does This Do?

**Set your expectations first.** The improvements people measured show up at high queue depths, which is what servers and heavy parallel I/O produce. Ordinary desktop use may see little or no change. StorageReview's [Windows Server native NVMe testing](https://www.storagereview.com/review/windows-server-native-nvme) also measured 4K random writes slightly slower. The built-in benchmark has a desktop QD1 profile, so you can check your own drive before and after (see [Performance Benchmarks](#performance-benchmarks)).

Windows Server 2025 introduced a new **Native NVMe driver** that eliminates the legacy SCSI translation layer, allowing direct communication with NVMe drives. This driver is available in Windows 11 (24H2+) but disabled by default. Microsoft has stated they are ["absolutely exploring"](https://techcommunity.microsoft.com/blog/windowsservernewsandbestpractices/announcing-native-nvme-in-windows-server-2025-ushering-in-a-new-era-of-storage-p/4477353) bringing it broadly to the entire Windows codebase.

**The maintained registry route writes 5 components:**

| Component | Purpose |
|-----------|---------|
| Registry override `735209102` | NativeNVMeStackForGeClient (primary driver enable) |
| Registry override `1853569164` | UxAccOptimization (extended functionality) |
| Registry override `156965516` | Standalone_Future (performance optimizations) |
| Safe Boot Minimal Key | Prevents INACCESSIBLE_BOOT_DEVICE BSOD in Safe Mode |
| Safe Boot Network Key | Safe Mode with Networking support |

The Safe profile (the default) writes `735209102` and the two Safe Boot keys. The Full profile adds `1853569164`. `156965516` is a separate opt-in on top of Full (the "Also write 156965516" box in Settings, or `--standalone-future` in the CLI) because while it's set, `DISM /ScanHealth` reports component store corruption on 24H2 (see [Troubleshooting](#dism-scanhealth-reports-component-store-corruption)). Remove always clears all three.

Optional: Feature Flag `1176759950` (Microsoft Official Server 2025 key) can be included via checkbox. **Recommended**: without it, the new I/O scheduler may not activate and results can be inconsistent.

The three registry override IDs above are policy override value names. They use a separate
numbering from the FeatureStore feature IDs in the velocity dumps, so the two never match.
`status` and the dry-run preview identify the running build branch and list each registry ID
beside that branch's FeatureStore ID for the same feature. That listing is information only and
never changes the registry payload.

The FeatureStore fallback is resolved from the reviewed `src/NVMeDriverPatcher.Core/feature_ids.json`
catalog, not from a blanket build-number cutoff. It records the sampled branch, UBR range, feature
ID, source URL, and velocity-dump default-state class. `Disabled By Default` rows may be selected
only when the curated row explicitly permits application; `Always Enabled` rows stay probe-only,
and an `Always Disabled` row is reported as a known no-route result rather than as unknown data.

Since v4.6.1 the patch also writes two **service-name** Safe Boot entries for KB5079391 / 25H2
(`SafeBoot\Minimal\nvmedisk` and `SafeBoot\Network\nvmedisk`). They are not counted in the five
components above, but removal must delete them too. The Recovery Kit and `remove` both do.
`NVMeDriverPatcher.Cli upgrade-safeboot` adds them to a machine patched before v4.6.1.

Some builds ship the two GUID Safe Boot keys themselves. On 24H2 26100.9550 and 25H2 26200 they're owned by TrustedInstaller with `NvmeDisk` as the value, and not even SYSTEM can write them. Windows already registers the driver for Safe Mode there, so the patch leaves those keys as they are and counts them as done. Preflight and `dry-run` say when that's the case, and `remove` leaves them alone too.

> **Important:** The Safe Boot keys are critical. Without them, your system cannot boot into Safe Mode after enabling Native NVMe. Many manual guides omit these keys; this tool includes them automatically.

## Features

**Safety & Compatibility**
- **VeraCrypt hard block**: detects system encryption and refuses to patch ([breaks boot entirely](https://github.com/veracrypt/VeraCrypt/issues/1640))
- **Typed critical environment gate**: administrator, VeraCrypt, Intel RST/VMD, BitLocker, and Safe Boot probes return `Pass`, `Fail`, or `Unknown` with reason code, native error, evidence, and timestamp; `Fail`/`Unknown` cannot be forced past
- **Proved BitLocker recovery + suspension**: requires a numerical recovery-password protector, surfaces only its safe-to-match ID, refreshes AD/Entra escrow on joined devices, and WMI-confirms an exact one-reboot suspension before mutation
- **Crash-consistent, access-controlled mutation ledger**: durably captures the first clean registry, Safe Boot, and FeatureStore baseline before mutation under `%ProgramData%\NVMePatcher\State`; the protected administrator/SYSTEM-only DACL, owner/reparse/hard-link checks, and atomic publication prevent standard-user pre-creation or replacement. Interrupted work and uninstall restore that exact state, and restart is not offered until the reboot checkpoint is durable
- **Fail-closed startup recovery**: an incomplete interrupted-ledger restore, FeatureStore recovery, or watchdog auto-revert disables Apply, reinstall, fallback, Safe Boot upgrade, and hot-swap for the rest of the process. Removal, recovery exports, verification, and diagnostics remain available with the exact failure recorded in support evidence
- **Durable registry commit proof**: every feature override and Safe Boot value must complete `SetValue`, a successful `Flush`, and readback through a newly opened HKLM64 handle before the ledger can advance to Applied or a restart can be offered; any failed key restores the exact baseline
- **Versioned history database upgrades**: legacy v1 and formerly-unversioned v2 SQLite files are detected from their real schema, quick-checked, copied through SQLite Online Backup, upgraded transactionally, and revalidated before history is served. Corrupt, incomplete, or newer schemas remain untouched and surface an exact backup/recovery path instead of appearing as empty history
- **Durable shared configuration**: GUI, CLI, Tray, and Watchdog configuration access fails closed on cross-process lock contention; validated, flushed staging files publish atomically while retaining a validated `config.json.bak`, and corrupt primary/backup evidence is preserved before safe defaults are used
- **Authenticated ViVeTool fallback**: the native FeatureStore path is primary and ViVeTool is a secondary cross-check only; the signed app embeds exact v0.3.4 x64/ARM64 archive and member hashes. That trusted upstream release was published on 2025-03-10 and is dormant, so its dictionary may not cover current Windows builds. An unlisted release, wrong architecture, missing/extra/nested file, modified companion DLL/data file, or tampered cache is rejected before installation and rechecked before every elevated launch
- **Verified non-boot hot-swap transaction**: a live swap aborts before dismount if any volume flush fails, uses the controller's documented SetupAPI property-state change, honors restart flags, and reports success only after the exact controller driver/service and every original volume mount are independently proved
- **Comprehensive software detection**: warns about Intel RST (BSOD risk), Intel VMD (boot failures), Hyper-V/WSL2 (40% I/O regression), Storage Spaces (array degradation), Veeam, Acronis, Macrium, UrBackup, NinjaOne, Paragon, Samsung Magician, WD Dashboard, Crucial Storage Executive, CrystalDiskInfo, Data Deduplication
- **Laptop/power warning**: detects laptops and warns that battery life after patching isn't known. Under stornvme, Windows idles the drive through the power plan, and Microsoft doesn't document how nvmedisk does it
- **Rollback on partial failure**: restores pre-existing values from the durable baseline instead of assuming every touched value was absent
- **Registry backup** export + system restore point creation before any changes
- **Windows recovery features**: preflight reports whether the Windows build offers Point-in-Time Restore, how old the newest restore point is when Windows says, and the Quick Machine Recovery and remediation state. They're there for reference and don't count toward readiness. The offline Recovery Kit and the recovery gate are still the main way back.
- **Third-party driver detection** (Samsung, WD, Intel RST, AMD, SK Hynix, Crucial, Phison)
- **Custom INF / TESTSIGNING warning**: flags test-signed native NVMe driver-store workarounds that the registry rollback cannot remove
- **Recovery Kit generation**: creates .reg + .bat files for offline WinRE recovery (auto-detects WinRE, loads offline registry hive)

**Diagnostics & Benchmarking**
- **Automated verification**: 1,000+ discovered test cases cover mutation safety, recovery, packaging, CLI, accessibility, and update integrity; release validation derives the live count from the test project
- **Built-in DiskSpd benchmark**: high-QD (t4/o16 ≈ QD64) plus desktop QD1 4K random read/write profiles with before/after comparison (auto-downloads [Microsoft DiskSpd](https://github.com/microsoft/diskspd))
- **Up to 29 preflight checks** run on a background thread without freezing the GUI. Some only show up when they apply, like a pending reboot or a laptop on Modern Standby
- **Windows recovery status in every report**: the readiness summary, CLI JSON, GUI recovery tab, diagnostics report and support bundle all carry the Point-in-Time Restore and Quick Machine Recovery snapshot, and missing data from Windows never becomes a new hard block
- **NVMe health badges**: temperature, wear %, firmware, power-on hours, media errors (hover for SMART details)
- **Per-drive NATIVE/LEGACY badges**: shows whether each NVMe drive migrated to `nvmedisk.sys` or remains on `stornvme.sys`
- **Post-reboot drive migration verification**: per-drive confirmation of which drives moved to "Storage disks"
- **BypassIO/DirectStorage** status check with named-game gaming impact warning; the verdict
  uses the non-localized storport registry switch and PnP service binding rather than localized
  `fsutil` prose. A missing switch counts as Windows' default (BypassIO allowed), since a stock
  install never sets it
- **Before/after comparison**: shows exactly what changed after patch/unpatch
- **Diagnostics export**: full system report with SMART health, compat software, migration status, benchmark history, and rules/feature-ID/compat DB provenance (source, schema, SHA-256, review freshness)
- **GitHub update check** with clickable badge in title bar
- **Windows Event Log** integration for audit trails

**UI/UX**
- **Storage control-center shell**: persistent left navigation, page-specific headers, an at-a-glance native NVMe status hero, Windows/drive/recovery metrics, and dedicated driver-path and rollback-health panels
- **Light, dark, and high-contrast themes**: shared WPF surfaces and controls retain the same information hierarchy across every palette
- **Live reduced-motion support**: honors Windows client-area animation settings without a restart, replacing repeating and transitional motion with stable status states
- **Responsive workspace**: the activity rail moves below the active tool on narrow windows instead of compressing safety-critical controls; the window remains clamped to the work area at high DPI
- **Toast notifications**: Windows balloon tips for patch results
- **Activity log** with right-click context menu (Copy Selection, Select All, Copy All, Clear)
- **Collapsible Settings panel**: Auto-save, Toasts, Event Log, Restart Delay, Open Data Folder
- **Benchmark IOPS display** in patch status card
- **Refresh button**: re-run all preflight checks without restarting
- **Skip warnings checkbox**: for experienced users who don't need confirmation dialogs
- **Silent/CLI mode** for scripting and automation

**v4.4: stability, correlation, enterprise (new)**
- **Post-patch event-log watchdog**: scans `System` channel for Storport ID 129 command timeouts, disk ID 51/153, Kernel-Power 41, and BugCheck 1001 inside a configurable window (default 48h). Crosses the revert threshold? Stages an auto-revert on next boot. Missing state or Event Log evidence is reported as unavailable rather than healthy; the optional LocalService restarts after its first two failures and runs with only the state-directory and System-log access it needs.
- **Separated privileged/service state**: standard users receive read-only access to shared status/configuration, boot-critical state remains administrator/SYSTEM-only even in portable mode, and the restricted LocalService watchdog can modify only `%ProgramData%\NVMePatcher\Watchdog`.
- **Reliability Monitor correlation**: pulls `Win32_ReliabilityStabilityMetrics`, overlays the patch-apply timestamp, reports pre/post stability averages with delta.
- **Minidump triage**: scans `C:\Windows\Minidump` for dumps newer than the patch and flags any that reference `nvmedisk.sys`, `stornvme.sys`, `storport.sys`, `disk.sys`.
- **Firmware + controller compat JSON**: shipped `compat.json` maps `{controller, firmware}` → `{Good, Caution, Bad}` and flags power-loss-risk entries such as Phison E18/E26. Preflight consults it before proceeding.
- **Honest machine-wide scope**: the registry and FeatureStore routes affect Windows driver selection for every eligible NVMe drive/controller. Legacy `drive_scope.json` preferences are detected and reported as unenforced; the tool does not claim a drive can stay independently on `stornvme.sys`.
- **Dry-run preview** (`--dry-run` / "Preview Changes"): prints every registry write the patch would perform, without touching the registry.
- **ETW storage trace** (`etw`): wraps `wpr.exe` for 60-second pre/post captures; ETL files land in `%ProgramData%\NVMePatcher\etl\`. Post-patch captures add Microsoft's `Microsoft-Windows-NvmeDisk` provider (`{9799276c-fb04-47e8-845e-36946045c218}`) when `nvmedisk.sys` is bound, and support bundles record whether WPR reported that provider as active.
- **Controller-complete WinPE recovery USB builder** (`winpe`): detects the Windows ADK + WinPE add-on, inventories every present hardware-backed storage controller, exports each bound OEM package once, injects signed packages into `boot.wim`, and retains the same INFs for manual `drvload`. The published tree/ISO includes a verified Recovery Kit, controller coverage report, custom `startnet.cmd`, and final SHA-256 inventory. `winpe-freshness` verifies that media and reports stale when the app, Recovery Kit, rollback script, WinRE image, or controller INF/version has changed.
- **Local compatibility report** (`compat-report`): saves `{controller, firmware, OS build, profile, verification, watchdog, reliability delta}` as JSON in the data folder so you can attach it to an issue. It's never uploaded, and it carries no serials, machine names, drive letters, user names or install IDs.
- **Driver Verifier harness** (`verifier-on` / `-off` / `-status`): dev/tester-mode wrapper around `verifier.exe` for kernel-level stress checks on the NVMe stack.
- **GPO / ADMX templates** (`packaging/admx/`): pin Safe/Full profile, IncludeServerKey, IncludeStandaloneFuture, SkipWarnings, watchdog behavior, the persistence guard and the startup update check across a fleet via `HKLM\SOFTWARE\Policies\SysAdminDoc\NVMeDriverPatcher`. Policy overrides local config.
- **Intune source bundle** (`NVMeDriverPatcher.Intune-<version>.zip`): release builds package the MSI, the Win32 detection script and the Check/Remediate remediation pair with a versioned, per-file SHA-256 manifest before upload or `.intunewin` wrapping.
- **Non-admin status tray agent** (`NVMeDriverPatcher.Tray`): separate exe, no UAC. Shows patch state + watchdog verdict from the system tray; right-click → "Open Main App (elevated)" for the admin GUI.
- **Rotating logs**: `crash.log`, `activity.log`, `watchdog.log`, `diagnostics.log` rotate at 5MB each with 5 generations retained.

## CLI Usage

CLI operations use the product-wide Administrator manifest. DLL-hosted `verify-payload` and
`update-check` are read-only and do not initialize application config, mutation recovery, policy,
or Event Log state.

```powershell
# Check patch status (exit code: 0=applied, 1=not applied, 2=partial)
# Shows driver status, migration, compat warnings, laptop detection
.\NVMe_Driver_Patcher.ps1 -Silent -Status

# Retired mutation probe: exits 5 before elevation and prints the maintained replacement
.\NVMe_Driver_Patcher.ps1 -Silent -Apply -NoRestart

# Apply with the maintained transactional CLI instead
NVMeDriverPatcher.Cli.exe apply --safe

# Remove the patch silently
.\NVMe_Driver_Patcher.ps1 -Silent -Remove

# Export system diagnostics report
.\NVMe_Driver_Patcher.ps1 -ExportDiagnostics

# Generate post-reboot verification script
.\NVMe_Driver_Patcher.ps1 -GenerateVerifyScript

# Generate WinRE-compatible recovery kit
.\NVMe_Driver_Patcher.ps1 -ExportRecoveryKit
```

### Extended CLI (C# binary, 62 commands)

Run `NVMeDriverPatcher.Cli help` for the full grouped command reference.

```powershell
# Lifecycle
NVMeDriverPatcher.Cli status                              # Patch state + build rule (exit: 0/1/2)
NVMeDriverPatcher.Cli apply --safe                         # Apply with Safe Mode profile
NVMeDriverPatcher.Cli apply --full --standalone-future     # Full profile plus 156965516 (trips DISM /ScanHealth)
NVMeDriverPatcher.Cli apply --dry-run                      # Preview registry changes only
NVMeDriverPatcher.Cli remove                               # Undo the patch
NVMeDriverPatcher.Cli persistence-guard                    # Show the boot-time persistence guard
NVMeDriverPatcher.Cli persistence-guard --on --max=2       # Restore a patch Windows removed on its own

# Recovery
NVMeDriverPatcher.Cli recovery-kit                         # Generate WinRE recovery kit
NVMeDriverPatcher.Cli verify-payload --input=<dir-or-zip> [--json]  # Verify the complete generated payload
NVMeDriverPatcher.Cli winpe-freshness [--input=<tree>]     # Media integrity/freshness (exit: 0 fresh, 1 stale/missing, 2 unknown)
NVMeDriverPatcher.Cli recovery-proof [--json]              # Prove recovery infrastructure + Windows recovery features
NVMeDriverPatcher.Cli upgrade-safeboot                     # Add KB5079391 Safe Boot entries

# Diagnostics
NVMeDriverPatcher.Cli preflight [--json]                   # Typed critical probes + Windows recovery features
NVMeDriverPatcher.Cli watchdog                             # Stability verdict (exit: 0/1/2)
NVMeDriverPatcher.Cli watchdog-service                     # Real-time service state
NVMeDriverPatcher.Cli reliability                          # Reliability Monitor correlation
NVMeDriverPatcher.Cli minidump                             # NVMe-stack crash scan
NVMeDriverPatcher.Cli controllers [--json]                 # Bound driver plus read-only candidate/rank evidence
NVMeDriverPatcher.Cli bypassio                             # Per-volume BypassIO + named-game gaming impact
NVMeDriverPatcher.Cli bypassio --history [--json]          # Pre/post patch BypassIO comparison
NVMeDriverPatcher.Cli apst                                 # how Windows idles the drive + battery estimate
NVMeDriverPatcher.Cli identify                             # NVMe Identify Controller dump
NVMeDriverPatcher.Cli bundle                               # Export support bundle (.zip)
NVMeDriverPatcher.Cli diagnostics                          # Export diagnostics report (.txt)

# Storage & Performance
NVMeDriverPatcher.Cli etw                                  # 60s ETW trace + native NvmeDisk provider verdict when applicable
NVMeDriverPatcher.Cli firmware                             # Compat.json entries
NVMeDriverPatcher.Cli benchmark [--json]                   # High-QD + desktop QD1 DiskSpd benchmark; the first run becomes the baseline
NVMeDriverPatcher.Cli compare-benchmarks --threshold=15    # Latest (or --current=<file>) benchmark against that baseline

# Fleet & Admin
NVMeDriverPatcher.Cli update-check                         # Newer/current vs typed network/API failure
NVMeDriverPatcher.Cli compat-report                        # Save a local compat report to attach to an issue
NVMeDriverPatcher.Cli dashboard                            # Generate HTML dashboard
NVMeDriverPatcher.Cli winpe --output=E:\                   # WinPE recovery USB
NVMeDriverPatcher.Cli config-export --export=<path>        # Export config bundle
NVMeDriverPatcher.Cli config-import --import=<path>        # Import config bundle
NVMeDriverPatcher.Cli register-tasks                       # Startup watchdog check + hourly sweep as SYSTEM tasks (installed copy only)
NVMeDriverPatcher.Cli unregister-tasks                     # Remove those scheduled tasks
```

`register-tasks` sets up two scheduled tasks that run the CLI as SYSTEM, a startup watchdog check with auto-revert and an hourly watchdog sweep. Since whoever can swap that exe gets SYSTEM, the tasks are only registered when the CLI runs from Program Files or from the folder the MSI installed to, and only if nobody but administrators can change the exe or its folder, or rename the folders above it. A portable copy (Downloads, the desktop, a USB stick) is refused, and so is a copy sitting in a Program Files folder another app left writable. The error names the folder that failed and why. If tasks were registered earlier against a program someone else could change, `status` and `status --json` warn about it. Run `unregister-tasks`, then `register-tasks` from the installed CLI to fix that.

When you redirect the CLI's output to a file or a pipe, it's written as UTF-8 without a BOM, so `NVMeDriverPatcher.Cli dry-run > plan.md` from cmd or PowerShell 7.4+ keeps the arrows in the "Before → After" column. Output to the console itself is unchanged, and the CLI never changes your console's code page. Windows PowerShell 5.1 decodes a program's output with the console code page and writes `>` files as UTF-16, so run `[Console]::OutputEncoding = [Text.Encoding]::UTF8` first there, and pipe to `Out-File -Encoding utf8` if you need a UTF-8 file. The PowerShell module and the Intune remediation script already decode it as UTF-8.

**Exit Codes (Silent Mode):**

| Code | Meaning |
|------|---------|
| 0 | Success / Patch Applied |
| 1 | Failure / Patch Not Applied |
| 2 | Partial / No NVMe drives |
| 3 | Invalid parameters |
| 4 | Elevation required |

## Requirements

| Requirement | Details |
|-------------|---------|
| **OS** | Windows 11 Build 22000+ (24H2 or 25H2 recommended when the bundled build-rule check reports a working path) |
| **Privileges** | Administrator (auto-elevation prompt) |
| **Hardware** | NVMe SSD using Windows inbox driver (`StorNVMe.sys`) |
| **Update** | KB5066835 (October 2025 cumulative update) or newer |

## Windows Version Compatibility

| Windows 11 Version | Build | Support |
|--------------------|-------|---------|
| 25H2 pre-26200.8524 | 26200.0-26200.8523 | Registry override is blocked; the build-specific FeatureStore fallback is the expected path. |
| 25H2 26200.8524+ | 26200.8524+ | Verify / monitor / rollback only. No known registry or fallback route binds `GenNvmeDisk` on this branch. |
| 24H2 evidenced fallback | 26100.8106 | Exact community-evidenced FeatureStore fallback interval; adjacent UBRs are not inferred. |
| Other 24H2 builds | 26100.x / 26101-26199 | Verify / monitor / rollback only until the exact build and UBR have a sourced working path. |
| 26H2 and newer | 26300+ | Verify / monitor / rollback only. Registry and fallback routes are not expected to bind. Experimental-channel Insiders should check the Feature flags page first. |
| Pre-24H2 client | 26099 and below | Verify / monitor / rollback only; no sourced working enablement interval. |

> The app and CLI use `src/NVMeDriverPatcher.Core/windows_build_rules.json` and the reviewed
> `feature_ids.json` catalog at runtime. Trust `status` and preflight output over this static table
> when Microsoft changes Insider or cumulative-update behavior.

## Hardware Compatibility

The patch works with any NVMe drive using the Windows inbox `StorNVMe.sys` driver. Drives using vendor-specific drivers are unaffected.

**Confirmed working:**

| Brand | Models |
|-------|--------|
| Samsung | 970 Evo/Plus, 980, 980 Pro, 990 Pro on known-good firmware (when using inbox driver) |
| WD | SN570 and compat-cleared SN580/SN770/SN850X firmware (when using inbox driver) |
| Crucial | P3, P3 Plus, P5, P5 Plus, T705 |
| SK Hynix | Gold P31, Platinum P41 with preflight performance caution |
| Kingston | NV2, KC3000 with Phison E18 power-loss caution |
| Sabrent | Rocket 4 Plus with Phison power-loss caution |
| Solidigm | P5316 (enterprise, Server 2025 tested) |
| Generic/OEM | Any drive using StorNVMe.sys |

Run preflight before enabling the patch. The bundled `compat.json` flags known risky controller/firmware combinations including WD/SanDisk 2TB HMB BSOD firmware, WD SN850X Critical Failure reports, Samsung 990 Pro firmware older than `7B2QJXD7`, SK hynix Platinum P41 mixed performance, and Phison E18/E26 power-loss risk.

**Not compatible (uses vendor driver by default):**

| Brand | Notes |
|-------|-------|
| Samsung (with Samsung NVMe Driver) | Uses `samsungnvmedriver.sys`; patch has no effect |
| WD (with WD Dashboard driver) | Uses proprietary driver |

To check which driver your drive uses: **Device Manager > Disk drives > [Your NVMe] > Properties > Driver > Driver Files**

## Performance Benchmarks

The native NVMe driver delivers significant gains by eliminating the SCSI translation layer. Results vary by SSD model, controller, and workload type.

### Independent Benchmark Results

| Source | Test | Improvement |
|--------|------|-------------|
| [Tom's Hardware](https://www.tomshardware.com/pc-components/ssds/new-windows-native-nvme-driver-benchmarks-reveal-transformative-performance-gains-up-to-64-89-percent-lightning-fast-random-reads-and-breakthrough-cpu-efficiency) | 4K random read (StorageReview) | **+64.89%** |
| [Tom's Hardware](https://www.tomshardware.com/pc-components/ssds/windows-11-rockets-ssd-performance-to-new-heights-with-hacked-native-nvme-driver-up-to-85-percent-higher-random-workload-performance-in-some-tests) | Random workloads (consumer SSD) | **Up to +85%** |
| [StorageReview](https://www.storagereview.com/review/windows-server-native-nvme) | 64K random read latency | **-38.46%** (faster) |
| [NotebookCheck](https://www.notebookcheck.net/Windows-11-hack-Higher-SSD-speeds-with-new-Microsoft-NVMe-driver.1190489.0.html) | Sequential read / write (PCIe 4.0) | +23% / +30% |
| [Microsoft](https://techcommunity.microsoft.com/blog/windowsservernewsandbestpractices/announcing-native-nvme-in-windows-server-2025-ushering-in-a-new-era-of-storage-p/4477353) | 4K random read IOPS (Server) | **+80%**, -45% CPU |
| [Overclock.net](https://www.overclock.net/threads/enable-native-nvme-driver-in-windows-11-24h2-25h2-with-last-update.1818467/) | IOPS 512b-8KB (Samsung OEM) | **+167%** |
| CrystalDiskMark (Reddit) | 4K-64Thrd random read/write | +22% / +85% |

### What to Expect

| Workload | Expected Gains |
|----------|---------------|
| Random 4K read/write (high queue depth) | **+20% to +85%**: biggest wins |
| Sequential read/write | +10% to +30% |
| Desktop responsiveness (app launches, boot) | Single-digit % (desktop I/O runs at QD1-2) |
| Gaming (load times) | Minimal difference |
| DirectStorage games | **May be worse** (BypassIO not supported) |

> The biggest gains are in high-queue-depth random I/O. Sequential transfers and gaming see more modest improvements. Desktop usage operates at QD1-2 where gains are ~2%. Run your own benchmarks with the built-in DiskSpd or [CrystalDiskMark](https://crystaldiskmark.org/) before and after.

## Known Compatibility Issues

The tool automatically detects and warns about all of these. VeraCrypt is a hard block.

| Software | Issue | Severity | Auto-Detected |
|----------|-------|----------|---------------|
| **VeraCrypt** (system encryption) | [Breaks boot entirely](https://github.com/veracrypt/VeraCrypt/issues/1640) | **Critical** | Yes (blocks patch) |
| **BitLocker** | May trigger recovery key prompt | High | Yes (requires recovery-password protector, refreshes directory escrow, verifies one-reboot suspension) |
| **Intel RST** | Conflicts with nvmedisk.sys, BSOD risk | High | Yes (warns) |
| **Intel VMD** | Boot failures on VMD-configured systems | High | Yes (warns) |
| **Hyper-V / WSL2** | WSL2 disk I/O ~40% slower (no paravirt) | Medium | Yes (warns) |
| **Storage Spaces** | Arrays may degrade or disappear | High | Yes (warns) |
| **Acronis True Image** | Disk-ID change moves the drive under Storage disks, so backup jobs lose it; re-register after the swap | High | Yes (warns) |
| **Veeam Backup** | Disk-ID change → agent stops detecting the drive; re-add it to the job after the swap | High | Yes (warns) |
| **Macrium Reflect** | May need update for compatibility | Medium | Yes (warns) |
| **UrBackup / NinjaOne / Paragon** | Backup image-mount driver may be blocked by Windows CodeIntegrity after KB5083769 | Medium | Yes (service + event-log evidence) |
| **Samsung Magician** | Cannot detect drives (SCSI pass-through) | Low | Yes (warns) |
| **WD Dashboard** | Cannot detect drives (SCSI pass-through) | Low | Yes (warns) |
| **Crucial Storage Executive** | Cannot detect drives (SCSI pass-through) | Low | Yes (warns) |
| **CrystalDiskInfo** | SMART monitoring may stop reading NVMe health (SCSI pass-through) | Medium | Yes (warns) |
| **Data Deduplication** | Microsoft confirms incompatibility | High | Yes (warns) |
| **Laptop / Battery** | Idle behavior under nvmedisk isn't documented, so battery life may change | Medium | Yes (warns) |
| DirectStorage games | BypassIO not supported, higher CPU | Low-Medium | Yes (warns) |

If you experience problems, use the **Remove Patch** button (or `-Silent -Remove`) and restart.

## Recovery Kit

The tool can generate a **WinRE-compatible Recovery Kit**: a folder containing:

- **`Remove_NVMe_Patch.bat`**: canonical entry point; verifies exact file count, byte lengths, and SHA-256 before any registry mutation
- **`Apply_Recovery_Mutation.bat`**: guarded removal logic that auto-detects WinRE vs Windows, loads the offline SYSTEM hive, and removes the patch from all ControlSets
- **`NVMe_Remove_Patch.reg`**: manual fallback after independent payload verification
- **`ARTIFACT-MANIFEST.json`**: schema/tool version plus role, byte length, and SHA-256 for every required file
- **`README.txt`**: step-by-step instructions for both Windows and WinRE recovery

A recovery kit is **automatically generated** after each successful patch installation. You can also create one manually via the **RECOVERY KIT** button or `.\NVMe_Driver_Patcher.ps1 -ExportRecoveryKit`.

The readiness scan also reports what Windows itself offers for recovery. That's Point-in-Time Restore and the age of its newest restore point where Windows exposes it, plus the Quick Machine Recovery and automatic remediation state from `reagentc`. It's for reference only and never stands in for the Recovery Kit, the registry backup or the pre-apply recovery proof gate.

**Copy this folder to a USB drive** before rebooting to have an offline recovery option if the system won't boot. Run `NVMeDriverPatcher.Cli verify-payload --input=<copied-folder>` after copying when a Windows support station is available; the recovery batch also fails closed on missing, extra, truncated, or modified required files.

Advanced hardening: `NVMeDriverPatcher.Cli.exe winre-inject` previews the DISM plan to inject `stornvme.inf` into the local WinRE image. The driver comes from the Driver Store package, so the recovery image gets the same stornvme build the running system has. `winre-inject --apply` backs up `winre.wim`, logs original/backup/final SHA-256 hashes, mounts to an app-owned temp folder, injects the driver, and commits or discards cleanly. It reads the image's own driver list first (a read-only mount), so when the image already carries that stornvme version or newer it stops there with no backup and no commit, and a newer package replaces the older injected copy instead of sitting beside it. After applying, boot into WinRE once and confirm the system volume is accessible. Each backup is a full copy of the image (0.5 to 1 GB), so only two stay in the `backups` folder of the data directory: the oldest, which is the recovery image from before the first injection, and the newest, from before the last. `clean-data` applies the same rule and tells you which files it kept.

## Scope

**This patch affects ALL NVMe drives** in your system that use the Windows inbox driver (`StorNVMe.sys`), not just the OS drive.

**Exception:** Drives using vendor-specific drivers (e.g., Samsung's proprietary driver) are not affected.

## Troubleshooting

### "No NVMe drives detected"
- Your drives may use vendor-specific drivers
- Check Device Manager > Disk drives > Properties > Driver
- If using Samsung/WD proprietary drivers, this patch won't help

### Switching from another NVMe script
Readiness flags what other NVMe scripts leave behind under **ThirdPartyResidue** in the activity log. Override `3244671118` comes from scripts such as FR33THY Ultimate. This tool doesn't write it, so Remove leaves it alone, and you can delete it yourself if you want it gone.

Safe Boot entries with no NVMe override behind them mean something removed the overrides and left the entries. They do nothing on their own, and Remove clears them. If the whole `HKLM\SYSTEM\CurrentControlSet\Policies\Microsoft` key is gone as well, a script's revert deleted it. Run `gpupdate /force` if Group Policy puts Known Issue Rollback settings there.

### System won't boot after patch

**Option 1: Use the Recovery Kit (recommended)**
1. If you saved the Recovery Kit to USB before rebooting:
2. Boot to WinRE (hold Shift + Restart, or use Windows install USB > "Repair")
3. Open Command Prompt
4. Navigate to USB (try `D:`, `E:`, `F:`)
5. Run `NVMe_Recovery_Kit\Remove_NVMe_Patch.bat`
6. Restart

**Option 2: Manual WinRE removal**
1. Boot to WinRE > Troubleshoot > Advanced options > Command Prompt
2. Load the offline registry:
```cmd
reg load HKLM\OFFLINE C:\Windows\System32\config\SYSTEM
```
(If C: doesn't work, try D: or E:. Drive letters differ in WinRE.)
3. Remove the patch:
```cmd
for /L %N in (1,1,9) do reg delete "HKLM\OFFLINE\ControlSet00%N\Policies\Microsoft\FeatureManagement\Overrides" /v 735209102 /f
for /L %N in (1,1,9) do reg delete "HKLM\OFFLINE\ControlSet00%N\Policies\Microsoft\FeatureManagement\Overrides" /v 1853569164 /f
for /L %N in (1,1,9) do reg delete "HKLM\OFFLINE\ControlSet00%N\Policies\Microsoft\FeatureManagement\Overrides" /v 156965516 /f
for /L %N in (1,1,9) do reg delete "HKLM\OFFLINE\ControlSet00%N\Policies\Microsoft\FeatureManagement\Overrides" /v 1176759950 /f
for /L %N in (1,1,9) do reg delete "HKLM\OFFLINE\ControlSet00%N\Control\SafeBoot\Minimal\{75416E63-5912-4DFA-AE8F-3EFACCAFFB14}" /ve /f
for /L %N in (1,1,9) do reg delete "HKLM\OFFLINE\ControlSet00%N\Control\SafeBoot\Network\{75416E63-5912-4DFA-AE8F-3EFACCAFFB14}" /ve /f
for /L %N in (1,1,9) do reg delete "HKLM\OFFLINE\ControlSet00%N\Control\SafeBoot\Minimal\nvmedisk" /ve /f
for /L %N in (1,1,9) do reg delete "HKLM\OFFLINE\ControlSet00%N\Control\SafeBoot\Network\nvmedisk" /ve /f
reg unload HKLM\OFFLINE
```
4. Restart

> The Safe Boot lines use `/ve`, which clears only the key's default value (the one this tool writes)
> and leaves the key itself alone. Recent Windows builds (26200.8737 and later, and current 24H2 builds
> such as 26100.9550) create that same `{75416E63-...}` key themselves, and deleting the whole key
> takes Windows' Safe Mode disk registration with it. On 24H2, Windows keeps its own `NvmeDisk` text
> in that default value and locks the key so only TrustedInstaller can change it, so expect "Access
> is denied" from the two GUID lines there. That's fine, and Windows' value stays. The last two lines clear the
> KB5079391-era **service-name** Safe Boot entries that every patch has written since v4.6.1. The
> Recovery Kit clears all four the same way; clear only the two GUID keys and the patch isn't
> fully reverted.
>
> **If you enabled the patch through the FeatureStore fallback**, these registry deletions are not
> enough on their own. The fallback writes FeatureStore configuration that the overrides above do
> not touch, so `nvmedisk` can still bind after reboot. Use the Recovery Kit, or run
> `NVMeDriverPatcher.Cli remove` once Windows boots, which resets the fallback as well.

**Option 3: Wait for auto-recovery**
Windows automatically disables the native NVMe driver after 2-3 consecutive failed boots and reverts to the legacy stack.

### DISM /ScanHealth reports component store corruption

This comes from feature override `156965516` (Standalone_Future), which the community 24H2 override sets use and which this tool writes only when you ask for it on top of the Full profile. On a test install of 24H2 26100.9550, setting it made `DISM /Online /Cleanup-Image /ScanHealth` report 192 corrupt payloads ("The component store is repairable") whether or not the native driver was bound. Every flagged file was a reverse-delta copy in WinSxS (the `\r\` folders servicing keeps for rolling a file back), not a live system file, and `sfc /verifyonly` stayed clean the whole time. Removing the value and restarting made the next scan come back clean.

If you need a clean DISM result, for example before a feature update or when someone asks you to run it for support, remove the patch, restart, and scan again. You can then re-apply without the 156965516 opt-in. The Safe profile's `735209102` alone didn't trigger the report, and a patch from an earlier version that wrote all three flags clears it the same way.

### Custom/test-signed native NVMe workaround detected
Some community workarounds force `nvmedisk.sys` with a custom OEM INF and BCD TESTSIGNING. This tool warns on that evidence but will not automate or remove the route because it changes driver-store state outside the registry/FeatureStore rollback model. Capture evidence with `pnputil /enum-drivers /files`, then revert through Device Manager or remove the confirmed package with `pnputil /delete-driver <oem#.inf> /uninstall` only after you know which INF owns the binding.

### Can't boot into Safe Mode
This shouldn't happen if you used this tool (Safe Boot keys are included). If it does, follow the WinRE steps above.

### SSD vendor tools stopped working
Samsung Magician, WD Dashboard, Crucial Storage Executive, and CrystalDiskInfo use legacy SCSI pass-through to communicate with drives. The native NVMe driver doesn't implement this interface. Use Windows built-in tools (Device Manager, `Get-PhysicalDisk`, `Get-StorageReliabilityCounter`) for health monitoring instead, or remove the patch to restore compatibility.

## Credits & Sources

- **Microsoft TechCommunity**: [Announcing Native NVMe in Windows Server 2025](https://techcommunity.microsoft.com/blog/windowsservernewsandbestpractices/announcing-native-nvme-in-windows-server-2025-ushering-in-a-new-era-of-storage-p/4477353)
- **Tom's Hardware**: [Native NVMe Driver Benchmarks: Up to 64.89% Gains](https://www.tomshardware.com/pc-components/ssds/new-windows-native-nvme-driver-benchmarks-reveal-transformative-performance-gains-up-to-64-89-percent-lightning-fast-random-reads-and-breakthrough-cpu-efficiency)
- **Tom's Hardware**: [Up to 85% Higher Random Workload Performance](https://www.tomshardware.com/pc-components/ssds/windows-11-rockets-ssd-performance-to-new-heights-with-hacked-native-nvme-driver-up-to-85-percent-higher-random-workload-performance-in-some-tests)
- **StorageReview**: [Windows Server 2025 Native NVMe Benchmarks](https://www.storagereview.com/review/windows-server-native-nvme)
- **NotebookCheck**: [Higher SSD Speeds with New Microsoft NVMe Driver](https://www.notebookcheck.net/Windows-11-hack-Higher-SSD-speeds-with-new-Microsoft-NVMe-driver.1190489.0.html)
- **Ghacks**: [This Registry Hack Unlocks a Faster NVMe Driver in Windows 11](https://www.ghacks.net/2025/12/26/this-registry-hack-unlocks-a-faster-nvme-driver-in-windows-11/)
- **XDA Developers**: [Windows 11 Free NVMe Speed Boost](https://www.xda-developers.com/windows-11-nvme-owners-free-speed-boost-enable/)
- **Overclock.net**: [Community Testing Thread](https://www.overclock.net/threads/enable-native-nvme-driver-in-windows-11-24h2-25h2-with-last-update.1818467/)
- **Win-Raid Level1Techs**: [Native NVMe Discussion](https://winraid.level1techs.com/t/discussion-microsofts-native-nvme-disk-drive-support/113111)
- **VeraCrypt**: [Issue #1640: Breaks boot with native NVMe driver](https://github.com/veracrypt/VeraCrypt/issues/1640)
- **4sysops**: [Windows Server 2025 Native NVMe Support](https://4sysops.com/archives/windows-server-2025-introduces-native-nvme-support-with-performance-gains-of-up-to-80-percent/)
- **StarWind**: [Windows Server 2025 Native NVMe Support](https://www.starwindsoftware.com/blog/windows-server-native-nvme-support/)
- **Thomas-Krenn Wiki**: [Activation of Native NVMe Driver](https://www.thomas-krenn.com/en/wiki/Activation_of_native_NVME_driver_in_Windows_Server_2025)

## Disclaimer

This tool modifies system registry settings to enable an **experimental, unsupported** feature on Windows 11. While safety measures are included (VeraCrypt detection, proved BitLocker recovery and one-reboot suspension, restore points, registry backups, rollback on failure, recovery kit generation), use at your own risk. The native NVMe driver is only officially supported on Windows Server 2025. Always ensure you have backups before making system changes.

---

<p align="center">
  <b>Made with coffee by <a href="https://github.com/SysAdminDoc">SysAdminDoc</a></b>
</p>
