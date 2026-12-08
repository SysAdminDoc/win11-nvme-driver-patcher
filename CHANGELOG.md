# Changelog

All notable changes to win11-nvme-driver-patcher will be documented in this file.

## [Unreleased]

### Fixed
- The Real-time Watchdog Service starts again. It runs as LocalService, but since 5.1.0 its exe asked Windows for administrator rights like the main app, and a LocalService process can't get them, so every start failed with "The requested operation requires elevation". Choosing the WatchdogService feature in the MSI rolled the whole install back with error 1920, and a service added with `NVMeDriverPatcher.Watchdog.exe /install` never ran. The watchdog now runs with the rights of whoever starts it, and `/install` or `/uninstall` from a normal prompt says to use an elevated one instead of failing with "Access is denied".
- Uninstalling the MSI removes the install folder again. Since 5.1.0 every elevated run of an installed copy made an empty `Data` folder next to the exe (a path check for portable mode created it), and Windows Installer won't delete a folder it didn't put there, so `C:\Program Files\NVMe Driver Patcher` stayed after an uninstall. The app no longer creates that folder, and the uninstall now removes an empty one left by an older version. A `Data` folder with portable-mode files in it is kept. Upgrading from 5.6.0 or older also removes the empty `C:\Program Files (x86)\NVMe Driver Patcher` folder those x86 packages leave behind, since the upgrade moves the install to `C:\Program Files`.
- The per-controller audit lists NVMe controllers again. It read the driver name from `Win32_PnPSignedDriver`, which current Windows leaves blank, so `controllers`, the diagnostics report and the dashboard said "No NVMe controllers detected" on every PC. Controllers are now found by their NVMe class code, which also catches vendor drivers, and each row names the drives under it. A controller counts as native when a drive under it is on nvmedisk.sys, since that's how the native stack looks (stornvme stays on the controller and nvmedisk takes the drive), and the forced-install evidence comes from the drive's own binding. When WMI can't be read the summary says that instead of reporting no controllers.
- Drive health showed "Code 53264" where it should say Online. The status names came from the storage pool's value list instead of the disk's, so Online, Not Ready, No Media, Offline and Failed all came out as bare numbers.
- Temperature, wear, power-on hours and the uncorrected error counts were blank in `physical-disks`, the drive health panel and the diagnostics report. Windows won't return the reliability counter from a query by device ID, so it's now read through the disk it belongs to.
- The temperature, wear and benchmark trend charts sit on their panel's background again. Since 5.1.0 each one drew a white box, which stood out in the dark and high-contrast themes and didn't match the light one either.
- Long tooltips wrap onto a second line now. They had a width limit but no wrapping, so anything past it was cut off mid-word in every theme (the Refresh button's ended at "rescan hardware invento").
- `bypassio` on a patched PC no longer says "Gaming impact: none". Every drive on nvmedisk.sys reads off, and the summary took that to mean there was nothing to lose. It now names those drives, the DirectStorage cost and how to get BypassIO back. The `docs bypassio` topic no longer says nvmedisk.sys itself vetoes BypassIO either. Its INF declares support, and on 24H2 fsutil blames volmgr.sys.
- The window no longer scans folders and reads the history database on the UI thread during refresh. The benchmark history is read once per refresh instead of three times.
- Refresh in the legacy script no longer freezes the window while the system checks run. If the background check fails, it runs the checks directly instead of leaving the panel empty.
- The legacy script's `-Status` run no longer creates the Windows event log source, which wrote to HKLM from a command that's meant to only read.
- `winre-inject --apply` no longer adds the same stornvme package to the recovery image on every run. DISM stored each one as another `oem<N>.inf`, so `winre.wim` grew a few MB per run (510, 515, then 517 MB in testing) and every run took a full backup for nothing. It now mounts the image read-only and reads its driver list first. When the image already carries that stornvme version or newer, it says the image is current and stops with no backup and no commit. When it carries an older injected copy, the new package goes in and the older copy comes out in the same mount, so the image keeps one. An image that's current but already has duplicates from earlier runs gets the extras removed and nothing added. A copy whose version DISM didn't report in a readable form is left alone and named in the output. If the cleanup fails after the new copy went in, the new copy is still committed and the summary names what's left, instead of the whole run being thrown away. The printed plan for running it by hand now includes the read-only check and the cleanup step.
- BypassIO is judged per volume, from that volume's own storage controller. A SATA or USB data volume on a PC whose boot drive is on stornvme no longer reads as BypassIO capable (or lands in the gaming-impact list), and a mixed nvmedisk/stornvme machine no longer reports every volume as nvmedisk. When the controller can't be read, the volume says Unknown instead of borrowing the machine-wide pick.
- Remove clears the FeatureStore fallback's priority-8 override even when the setting Windows had before sat at another priority. It used to re-assert only the old setting, which left the override in place, so every retry failed the same baseline check and only `vivetool /reset` got out of it. The override is cleared in its own call before the old setting goes back, so the two never depend on how Windows orders one batch.
- Group Policy pins now hold for the whole run. A pinned profile, Server key or 156965516 setting used to last only until a CLI flag or a Settings click changed it, so an admin who pinned Safe could still get Full. `re-enable-after-update` follows the pins too, instead of bringing back the profile remembered from before the firmware update. The CLI puts pinned values back after reading its flags and prints one warning per flag it ignored, and the GUI greys out pinned controls with a "Set by Group Policy" tooltip and doesn't save over them.
- Running the CLI as `dotnet NVMeDriverPatcher.Cli.dll` can no longer register scheduled tasks that point at bare `dotnet.exe`, which would fail at every trigger. `register-tasks` and the watchdog's `/install` stop with a message naming the exe to run instead. The published exes, ARM64 ones included, register as before.
- A config.json written by a newer version now gets a warning. The settings this build doesn't understand were already left alone, but nothing said so; the CLI prints it on stderr, the GUI puts it in the activity log, and both write it to the event log.
- The tray icon shows up in every signed-in session. It used a machine-wide single-instance lock, so a second RDP or fast-user-switch session got no icon and no message. Its 30-second status check also moved off the UI thread, so the right-click menu no longer stalls while it reads WMI and the event log.
- The stand-alone CLI exe carries its SQLite library inside it. The release uploads the exe by itself, so snapshots and benchmark history could fail with a missing `e_sqlite3.dll`.
- The laptop warnings no longer say nvmedisk "breaks" or "disables" APST, and the unsourced "~15% battery" figure is gone. StorNVMe doesn't use the drive's APST in the first place (Windows idles the drive through the power plan), and Microsoft doesn't document how nvmedisk idles it, so readiness, the preview, the confirmation, the CLI and the `apst` estimate now say battery life after patching isn't known and suggest comparing idle drain. The tuning panel also says which values can't be confirmed: only Queue Depth and I/O Submission Queues are in stornvme's own list of values it reads, so the two split sizes and the two power timeouts may do nothing, and the presets no longer claim to turn power management off.
- Remove now clears the flags a v5.0.0 patch left behind. That version predates the ledger, so the first ledger, captured over its patch, recorded 735209102, 1853569164 and 156965516 as already there, and Remove's exact restore wrote all three back and still said REMOVED. When the recorded baseline holds the primary flag, Remove deletes this tool's values in that key and logs why. REMOVED now also needs the Overrides key to hold none of this tool's values; a value someone else set before the first apply is put back as it was and doesn't count. Rolling back a failed apply still restores the exact earlier state.
- `winre-inject --apply` keeps the copy it just made out of the oldest/newest ordering, so a clock that went backwards (a dead CMOS battery stamps the new backup years early) can't make it the "oldest" and push the real original, the recovery image from before the first injection, out. Three stay after an apply: that original, the newest earlier copy and the new one. The rename from the partial name into place is retried for two seconds while a scanner still has the fresh copy open, and if it still fails the run stops before mounting and says so instead of ending in a bare I/O error.
- SafeBoot journals written before this version are compared in their own encoding. They stored REG_EXPAND_SZ data expanded and every REG_MULTI_SZ as "System.String[]", so against today's byte-for-byte read a key nobody touched looked changed: Remove reported residue on it, and a refused write to a write-protected key counted as a failure. New journals carry schema 2.
- The history database's pre-upgrade copies are named with the Gregorian date whatever calendar the Windows regional format uses (a Thai format wrote the Buddhist year, which sorted those copies after everything else), and a problem removing older copies can no longer report a committed upgrade as failed.
- BypassIO history is trimmed to 500 rows as it's written, not only when the GUI starts. A machine that applied and removed from the CLI or the scheduled task grew that table without bound.
- Staging files a killed run never renamed (`<file>.<pid>.<guid>.tmp`) are swept at GUI startup once they're an hour old, and `clean-data` removes them under `staging`. Downloads stage under the same unique naming, so two downloads of one file can't truncate each other and a leftover `.part` another process still holds can't block the next one.
- Apply's leftover sweep now treats override values from a version before 5.1.0 as this tool's. The first ledger, captured over an older patch, recorded those flags as pre-existing, so a later Safe apply kept 1853569164 and 156965516 for good with a `[KEPT]` line. The primary flag in that baseline gives the older patch away, and the dry run's DELETE row says so. The preview makes the same call on a machine with no ledger yet, so it never shows KEEP where apply will clear, and both say the values are presumed an older version's, since a script that set all three flags looks the same.
- A failure while checking for leftover overrides after apply is a warning now, not a rollback of a patch that was already written.
- The install preview waits 2 seconds for the mutation ledger instead of 30, and when another run holds it the preview says so instead of listing leftover values as pre-existing.
- The `apst` battery estimate prints "Idle savings" only when Windows idles the drive. When that isn't known it says the watts aren't confirmed instead of calling them lost after patching.
- `NoLowPowerTransitions` and `AutonomousPowerStateTransitionEnabled` under stornvme no longer flip the idle verdict to off. Microsoft documents neither value and stornvme isn't known to read them, so the power plan decides and the value is reported next to the verdict.
- The three toggles in Settings under Audit and alerts no longer clip at window widths below about 1300 px. They sat in two half-width columns, so "Auto-save activity log" and "Windows Event Log" were cut off. They're now one column.
- `--json` output stays pure JSON when the CLI finishes recovering an interrupted change at startup. Those recovery messages used to land on stdout ahead of the envelope, and one of them carries a registry GUID in braces, which broke scripts that parse the output. They go to stderr now.
- SafeBoot entries spelled "Storage disks" now count as patch entries. Community scripts write that spelling, and Windows doesn't care about case, but status only matched "Storage Disks" exactly. A machine with those entries left over read as Not applied with Remove greyed out, even though Remove already knew how to clear them. The SafeBoot upgrade check had the same blind spot.
- The Intel RST/VMD safety check no longer blocks PCs that have no Intel storage controller.
  Windows 11 ships `iaStorAVC` in the box as a demand-start driver on every machine, so a
  Stopped, Manual entry was being read as RST evidence and stopped AMD systems cold (#18). The
  check now blocks only when an Intel RST/VMD driver is loaded, set to start at boot, or in a
  state it can't read, and the message names the exact driver and state it found.
- "Resolve blockers" now says what the blocker is. The next-step card shows the first failing
  check's full text (plus a count of any others), and the Compat tile's tooltip carries the
  complete blocker message the tile itself truncates.
- Native NVMe is no longer reported as active just because `nvmedisk.sys` is loaded. On 25H2,
  Windows loads that driver at boot on every PC even when every drive stays on `stornvme`, so
  the app was telling people "Native NVMe is enabled by Windows itself, apply is unnecessary"
  while their SSD sat under Disk drives (found in a #18 support bundle). The same check fed
  post-reboot verification, which could have called a patch that never bound "Confirmed". It
  now needs a drive under Storage disks or an `nvmedisk.inf` device binding. The legacy
  PowerShell status script and the verification script it writes got the same fix.
- Apply no longer gets locked to verify/rollback, and the bundled data files no longer show as
  stale, on Windows set to a Thai, Saudi Arabian or Persian calendar. Review dates were being
  read through the current culture's calendar.
- Asking for a once-a-day watchdog sweep now registers a daily task. It used to fail with "The
  /MO value is invalid" because schtasks caps minute schedules at 1439.
- `fallback -f` now works the same as `fallback --force`.
- `compare-benchmarks` accepts `--threshold=5%` the way its help describes, and stops with a
  clear error on a value it can't read instead of quietly using 15%. A config migration failure
  is now reported instead of swallowed.
- NVMe Identify no longer reports an empty or failed controller response as a success. It now
  checks the protocol status the driver returns, and the request uses the IOCTL code and
  command fields from the Windows SDK header.
- A Group Policy that only sets the persistence guard now counts as an applied policy.
- Activity log: the clear prompt says "1 activity entry" or "2 activity entries" (no more
  "entrys"), minidump warnings count toward the warning badge, Copy Selection no longer crashes
  when another app is holding the clipboard, and a burst of log lines refreshes the view once
  instead of redrawing it line by line.
- The Rollback readiness chip turns green when recovery is ready, instead of green text on a
  yellow chip.
- Safe Boot is spelled the same way across the app, and screen readers now announce each
  dialog by its title.
- Legacy PowerShell script: the removal prompt no longer promises a BitLocker suspension it
  doesn't perform, system tools launch from their Windows folders instead of by bare name, the
  recovery kit `.reg` and `.bat` files use Windows line endings, and BypassIO shows as unknown
  rather than unsupported on non-English Windows.
- The compatibility list, build rules and feature ID catalog are now built into the app. A plain
  exe download from the releases page used to run without them, and the MSI never installed the
  feature ID catalog at all, so the app treated an empty catalog as clean. A copy an
  administrator puts in `%ProgramData%\NVMePatcher\State` still wins.
- BypassIO status no longer blames an `EnableBypassIO` value that was never set. With no value,
  Windows uses its default, so only a value that's present and turned off counts as the blocker.
- Removal no longer reports PARTIAL because Known Issue Rollback or another tool left values in
  the shared feature overrides key. Only this tool's values are checked. The others are listed
  for reference and left alone, and the Recovery Kit and docs say the same.
- Cancelling a re-apply after BitLocker was suspended no longer undoes the patch that's already
  in place. It turns BitLocker protection back on and stops there, and if that resume fails it
  tells you the `manage-bde` command to run. A first apply still rolls back to its own baseline.
- Status and the dry-run preview no longer flag the registry override IDs as a MISMATCH. Those
  values and the FeatureStore IDs are separate numbering schemes, so the check could never pass.
  They're now listed side by side. The `hasMismatch` and `matchesKnownFeature` JSON fields are gone.
- Upgrading from 5.6.0 now gives the tray read access to the watchdog folder, so it can show the
  watchdog's verdict without admin rights. The app or the installer repairs the folder's access
  list the next time it runs elevated.
- `benchmark --json` now uses the same versioned JSON envelope and camelCase field names as every
  other command, and the README lists the option.
- The benchmark log no longer shows NaN% or Infinity% when the earlier run has no desktop QD1
  IOPS. It says there's no earlier value to compare instead.
- Removing the patch from a PC it was never applied to no longer reports "[REMOVED] SafeBoot
  Minimal" and "Removed 2 components". On 24H2 26100.9550 Windows creates those SafeBoot keys
  itself, keeps its own `NvmeDisk` text in the default value and locks them, and the old check
  took any key without named values to be this tool's. Nothing was deleted (Windows refused),
  but the log said otherwise. Removal now touches a SafeBoot key only when it holds this tool's
  value, and checks that a delete really happened before it reports one.
- The dry-run preview now lists all four SafeBoot keys apply writes (it left out the two
  `nvmedisk` service entries), shows what's in each key today instead of assuming it's empty,
  and says when a write replaces a value Windows put there. Its summary no longer ends in "..".
- Screen readers and UI Automation tools can now reach the controls on every workspace page. The page switcher kept each page's content out of the accessibility tree, so the Theme menu, the benchmark button and everything else under the page title were invisible to them.
- Switching between Dark and Light with the header button no longer leaves the status chip, the step markers and the warning and recovery badges in the old theme's colors. On a light background they were close to unreadable.
- Dimmed text, the light theme's accent blue and its amber warning text now reach the WCAG AA contrast ratio of 4.5:1 on every surface they sit on. The HTML dashboard's light palette got the same fix.
- Drives: a reading Windows can't provide (N/A) is now gray. It used to be colored as if the drive were cool, or as if it had no life left.
- The empty temperature and wear charts no longer show bright corners behind their "No history yet" card.
- The activity counts read "35 entries, 2 warnings, 0 errors" everywhere. The rail said "35  events, 2 advisories, 0 issues" for the same numbers (with a doubled space), and the badge said "issues".
- A dry run's line in the activity log no longer starts with "Dry-run: Dry-run install".
- On a Windows build with no known way to turn on the native driver, Overview no longer says the system "can proceed" and asks you to review the tradeoffs right above a notice that Apply is off. It now says there's no known way yet and suggests making a recovery kit in the meantime. When Apply is off because of an unfinished recovery instead, the notice says so rather than blaming the Windows build.
- Apply no longer fails partway through on builds where Windows owns the SafeBoot GUID keys. On 24H2 26100.9550 (and 25H2 26200) those keys belong to TrustedInstaller and hold `NvmeDisk`, so writing "Storage Disks" was refused even as SYSTEM, while preflight still reported a pass. Preflight now names the keys as Windows-owned, `dry-run` shows them as KEEP, apply leaves them as they are and counts them, status counts them once the patch's flag is set, and `remove` doesn't try to rewrite them. The recovery gate's SafeBoot line says Windows' entries are in place instead of "No existing SafeBoot entries".
- The Dry Run preview in Diagnostics now picks up a Settings change you made a moment ago. It used to read the last saved settings, which lag behind a click by up to 3/4 of a second.
- CLI output redirected to a file or a pipe is now UTF-8 without a BOM. It used to go out in the console's OEM code page, which has no arrow, so `dry-run > plan.md` showed "Before  After" with the arrow missing. Console output and the console's code page are left as they were.
- NVMe Identify works now. It used to send a pass-through command that stornvme and nvmedisk both refuse (seen on 24H2 26100.9550, even as SYSTEM), so `identify`, the APST inspector and the diagnostics report never got controller data. It now uses the storage property query Microsoft documents for Identify, which also runs without admin rights. Checked on a Samsung PM9C1b and a KIOXIA BG6 under stornvme, and on nvmedisk in a VM. Non-operational power states are read from the right byte now (they all used to read as operational), the APST inspector lists the drive's power table when the registry has no per-state entries, and `apst` prints each state's wattage.
- Re-applying with a smaller set now takes out the override values an earlier apply of this tool wrote and this one doesn't. Full without the 156965516 checkbox clears 156965516 (#19), so DISM stops reporting component store corruption once you've turned the option off. Safe after Full clears 1853569164 too, and turning the Server 2025 box off clears that key. Values that were already set before this tool's first apply (by a community script, say) stay as they are and the log says so. The Dry Run preview lists each value apply will clear as a DELETE row and each one it keeps as a KEEP row, and Remove still puts back whatever was there before the first apply.
- Removing the patch no longer fails on a SafeBoot key Windows created or took over after the patch went on. A Windows update on 24H2 can add its own locked GUID keys, and removal counted the refused delete as an error even though none of this tool's values were left in it. A locked key that still holds this tool's value is still reported, whoever owns it.
- The Safe Mode check script accepts Windows' own `NvmeDisk` value in the SafeBoot GUID keys instead of reporting a miss on 24H2 26100.9550. On a machine that's already patched there, the recovery check no longer says Apply still has to add the service-name entries, it only says Windows owns the GUID entries when Windows owns both of them, and it no longer says there are no entries when the service-name ones are there.
- Re-enabling after a firmware update now writes what was installed when you disabled it: the same profile, Server 2025 key and 156965516 choice, read from the registry. It used to go by the settings, which can change without an apply.
- The PowerShell module and the Intune remediation script read the CLI's output as UTF-8, which is what the CLI writes when its output is captured, so Windows PowerShell 5.1 no longer garbles the arrows and other non-ASCII text. The watchdog exe writes UTF-8 to a redirected stream too.
- CLI help no longer says `--include-server-key`, `--no-server-key` and `--no-standalone-future` only last for one run. An apply saves them with your settings, and the help says so now.
- The 156965516 and Server 2025 rows under Registry flags change between Optional and Missing as soon as you switch profile or tick the box. They used to keep the old label until the next status refresh.
- `apst` and the APST inspector no longer say "APST disabled" on every machine. They read stornvme registry values that Microsoft doesn't document and that neither a 24H2 install nor a retail laptop has, so the answer was always "disabled" and the battery estimate always said "APST honored: No". StorNVMe doesn't use the drive's own APST at all. It moves the drive into a low-power state once the power plan's Primary or Secondary NVMe Idle Timeout runs out, picking the deepest state whose wake latency fits that tier's tolerance. The inspector now reads those power plan settings for AC and battery, works out which states the drive idles into from its Identify power table, and shows the idle time next to each one. When it can't tell, it says the state wasn't reported instead of calling it off. The unused `ApstIdleTimeout` registry writer is gone.
- `winre-inject --apply` no longer piles up backups of `winre.wim`. Each one is a full copy of the image (0.5 to 1 GB), and every run added another with nothing ever removing them. Once the new backup's checksum checks out, three stay: the oldest, which is the recovery image from before the first injection and the only way back to what Windows shipped, the newest earlier one, which undoes the last injection, and the copy just made, which is kept out of that ordering so a clock that went backwards can't push the real original out. The copy is made under a partial name and renamed only once its checksum matches, so a copy cut short can't pass for a backup later, and leftovers from an interrupted run are cleared on the next. `clean-data` clears that folder by the same rule and its summary tells you which files it kept.
- `winre-inject` finds the recovery image on a standard install. The recovery partition has no drive letter, so the boot entry names it as an NT device (`\Device\HarddiskVolume4`), and the path built from that was one no file call could open. The preview reported the image missing on every machine set up the normal way. The path now goes through `\\?\GLOBALROOT`, which both the file checks and DISM accept, and when the boot entry gives nothing usable the image is looked for under the location `reagentc /info` reports.
- `winre-inject --apply` hands DISM the Driver Store copy of `stornvme.inf`, the one that sits next to `stornvme.sys`. The copy under `Windows\INF` is the INF on its own, and DISM failed on it every time with error 2 ("The system cannot find the file specified"), so the injection never went through. With several packages staged, the highest driver version wins. On a 24H2 machine this puts the servicing-updated stornvme (10.0.26100.9549) into a recovery image that shipped with 10.0.26100.1.
- Backups of `winre.wim` are plain files. The copy used to inherit the image's Hidden and System attributes, so the backups folder looked empty in Explorer, including the one the `clean-data` summary asks you to delete by hand.
- Files in the data directory are published through one shared one-step writer. Sixteen places (the benchmark history and baseline, the maintenance window, the compat report, tuning profile exports, config exports, the firmware-update marker, the HTML dashboard, the recovery kit, registry backups, diagnostics reports and bundles, and the GUI's log exports and reboot state) each wrote `<file>.tmp` and renamed it over the target. The GUI, the CLI, the tray and the SYSTEM scheduled task share that directory, so two writers at once truncated or stole each other's staging file and one update was lost, usually without a word. Each write now stages under a name carrying the process ID and a random suffix, flushes to disk, retries the rename for a moment when a reader has the file open, and cleans up after itself on failure. The benchmark history's read-modify-write runs under a machine-wide lock so parallel runs can't drop an entry. Saving the benchmark baseline no longer throws into its caller; it reports the failure and leaves the old baseline intact.
- `compare-benchmarks` can find a baseline. It always answered "No baseline present. Run a benchmark first.", but running a benchmark never wrote one. The first completed `benchmark` run now becomes the baseline, and later runs are the "current" side of the comparison.
- The history database's BypassIO table is trimmed at startup like the other three tables (the newest 500 rows stay; the screens read at most 100). Every install and uninstall added two rows per volume and nothing ever removed them. The pre-upgrade copies of the database under `database-backups` are capped too: once an upgrade succeeds, only the three newest stay, the copy just taken always among them. A failed upgrade leaves every copy in place.
- Removing the patch puts a SafeBoot key's prior default back with the kind it had. The journal captured a REG_EXPAND_SZ default with its environment names already expanded and restored every default as REG_SZ, so a key that started out as anything but a plain string came back changed, and the ledger then reported it as different from its baseline after every remove. Captures keep the raw data now (numbers, multi-strings and binary data included) and the restore writes the recorded kind.
- The BCD test-signing check drains bcdedit output asynchronously like every other launcher, so a chatty bcdedit can no longer hang preflight. A test now fails the build if any launcher reads a process pipe synchronously again.
- Restoring the recorded baseline (Remove, rollback, fallback recovery) now refuses while another live process is between preparing and committing an apply, the same check apply itself makes before starting. Restoring under it would have interleaved writes on the SafeBoot and control-set keys. The owner rolling back its own apply, and recovery after the owner died, still run, and a refused Remove says nothing was changed instead of reporting residue.
- `verify-payload --json` now uses the same versioned envelope as every other command (`schemaVersion`, `command`, `data`), and `bypassio --json --history` carries the pre/post snapshot diff and the volumes that lost BypassIO, which the text output had and the JSON dropped.
- `scripts/Test-WatchdogService.ps1` stopped at its reboot check on every run, because `sc qfailure` prints a `REBOOT_MESSAGE` field for any service with failure actions. It now looks for a reboot action.

### Changed
- Compatibility reports never leave your PC now. `compat-report` (the old `telemetry` name still works) saves compat_report.json in the data folder for you to attach to an issue. The report no longer carries an install ID, so the app stops creating anon_id.txt. Passing `--endpoint` fails with a warning and sends nothing.
- The startup update check can be turned off. Settings has a "Check GitHub for new versions" box, the new `CheckForUpdates` Group Policy pins it across a fleet, and the installer's new privacy page has a box that turns it off for everyone on the PC (`DISABLEUPDATECHECK=1` on a silent install). An upgrade keeps that choice. The check sends GitHub the app version and nothing else. The compat telemetry policy is gone from the ADMX template.
- The command-line tool doesn't ask GitHub about updates unless you run `update-check`. Preflight used to start that check in the background every time it ran.
- The sample Cloudflare receiver for compatibility reports is gone. `telemetry_payload.schema.json` is now `compat_report.schema.json` (schema version 2, with no install ID).
- Every executable now reports "NVMe Driver Patcher" as its product name and the plain release number as its product version, without a commit hash on the end. SignPath Foundation only signs files whose details match the project, and the Tray Agent, Watchdog and CLI used to carry their own names.
- A new GitHub Actions workflow (`release-signed.yml`) builds the eight executables and the MSI on GitHub's runners and sends all nine to SignPath in one signing request. It only runs when started by hand, never on push, and until SignPath is set up it builds the same files unsigned.
- The installer is about a third of its old size. Each of the four apps used to carry its own copy of the .NET runtime, which made the 5.6.0 MSI and the Intune zip 212 MB each. The MSI now installs one shared runtime that all four use, and the same build comes to 75 MB for the MSI and 74 MB for the Intune zip. Nothing extra needs installing, and the portable downloads are still single exes.
- A signed release is finished from the files SignPath signed. `Build-ReleaseArtifacts.ps1 -SignedArtifactDir <folder>` checks each of the nine files' signatures, product name and version, plus the signatures on the project's own files inside the MSI, and then makes the checksums, packages and signed update manifest from them. The signing request also signs the project's own DLLs inside the MSI now, and both release builds share one set of release checks and MSI steps (`scripts/ReleaseBuild.Common.ps1`).
- The build rules and the feature ID list were checked against their sources again on 2026-12-07, all of them this time, forum threads included. None of the verdicts changed. The 26H2 rule picks up what's new since October. A Microsoft engineer said on 2026-10-25 that native NVMe is enabled in current Windows 11 Insider preview builds, and the published feature lists show the client flag on by default from Experimental build 29704, so an Insider PC may already be on nvmedisk without this tool. One forum post from 26300.9818 mentions the three-value override set with no driver evidence, and that hasn't been tested here. Microsoft still hasn't documented a toggle for Windows 11, and nvmedisk.inf on 26300.9974 still matches only the GenNvmeDisk ID. The 25H2 rule mentions the two reports of a per-controller StorPort value binding nvmedisk, which this tool reads but never writes.
- The firmware compatibility list got the same check on 2026-12-07. SanDisk's firmware table, the gigxp controller matrix and the overclock.net thread still back the 21 entries built on them. Samsung's own page couldn't be read from the review PC, so its five entries keep their October date. A firmware tracker that follows that page still lists 8B2QJXD7 for the 990 PRO and 5B2QGXA7 for the 980 PRO as the newest.
- Dependency refresh: SourceGear.sqlite3 3.53.4, SkiaSharp 4.153.1 (all four packages) and Microsoft.NET.Test.Sdk 18.10.1. SQLitePCLRaw stays on 3.0.4.
- The tests moved from xunit 2.9.3, which is deprecated, to xunit v3 (4.0.4), and Microsoft.NET.Test.Sdk went to 18.12.0. They still run through VSTest, so `dotnet test`, its filters and test listing work as before. The helper that runs external tools in tests now stops them when a test is cancelled.
- Tests that had been failing quietly pass again. A scripted edit in October had turned two regex word boundaries in the bare-name launch detector into control characters, and the launch allowlists still named the receiver test removed on December 3. The rollback readiness chip test now waits for the window's startup history refresh before it checks colors.
- The unused in-place update staging code is gone. Nothing ever called it, and swapping the GUI exe on its own would have left an MSI install with a GUI on one version and the CLI, tray and watchdog on another. Updates come from the release page or the MSI.
- The window no longer rebuilds registry-flag, compatibility-note, change-plan and gaming-impact lists that nothing displayed. The Overview now lists each readiness check, and the Drives tab shows whether each drive is on the native or the legacy driver.
- After Apply, Remove or a benchmark, the window reads the patch status and benchmark history in the background instead of on the UI thread. Saving a benchmark result can wait on a lock the CLI and scheduled task share, and that wait no longer freezes the window either. The readiness scan reads all of it once per run. Code for Next step buttons that the card never showed is gone, and it used to read the registry again every time a button turned on or off.
- The Apply confirmation, the README and the offline overview now say that the measured gains show up at high queue depths, that ordinary desktop use may see little or no change, and that StorageReview measured 4K random writes slightly slower.
- The legacy script's release gate checks many more registry-writing shapes (`Set-Item`, `reg.exe`, writable `OpenSubKey`, `New-Item` on a registry path and others) and tests itself against a fixture for each one, so a pattern that stops matching fails the gate. It resolves aliases like `sp`, `ni` and `rm` before checking names, and catches `reg` run through `cmd /c` or `Start-Process`, registry drives, and registry paths that reach `New-Item` through a variable. It only accepts the event log setup inside `if (-not $Status)`, so a reversed check like `if ($Status)` no longer slips through. Strings handed to `powershell -Command`, `iex`, `cmd /c` or `Start-Process`, directly or through a variable, are read as code too, so an alias or a bare `pnputil` inside one is caught. A tool path held in a variable (`& $regExe add ...`) counts as that tool. `[Diagnostics.Process]` and `ProcessStartInfo` are off limits, the `$Status` guard only counts at script level (a function's own `param($Status)` doesn't satisfy it), and reassigning `$Status` fails the gate. The self-check fixtures went from 17 to 85.
- Core and CLI messages, the recovery kit's verification script, the legacy PowerShell output and the README write "Safe Boot" as two words, like the GUI. Literal registry paths keep `SafeBoot\...`, and the spelling check now covers Core and the CLI too.
- The build rules name build 26300 as Windows 11 26H2 (enablement package KB5121794, generally available since 2026-09-29) instead of an Insider-only train, and note that 26H1 has no Hotpatch. Preflight and the offline docs say the Feature flags page is for Insiders on the Experimental channel, so a retail 26H2 PC isn't sent looking for a page it doesn't have.
- The test that stops shipped code from launching a Windows tool by bare name now judges each `.exe` name by its own context, so an unrelated `Path.Combine` on the same line can't hide a launch. The suite also runs the documentation-facts validator against the real checkout, so a README count that drifts fails a normal test run instead of waiting for a release build.
- Releases no longer include winget manifests, and the README no longer suggests `winget install`. The package was never in the winget catalog, so that command couldn't find it. Building a release doesn't need `winget.exe` anymore. Scoop, Chocolatey, the MSI and the plain exe are unchanged.
- Settings has an About card with the app version and buttons for the GitHub page and Microsoft's native NVMe announcement. Those two links used to sit in a footer that never showed, so there was no way to reach them from the app. The footer is gone, and the dim text color it used is now kept for disabled controls only, with a test to hold it there.
- Text sizes in the app now come from one type ramp of eight steps (10.5, 11.5, 12.5, 13.5, 16, 18, 21 and 27) instead of 18 sizes set one label at a time. Sizes that sat between steps moved to the nearest one, so most body text and labels grew by half a point and neighboring labels no longer drift apart. A test fails on any font size set outside the ramp.
- Reworded app, tray, CLI and offline-doc text that used dashes as punctuation into plain
  sentences, colons and parentheses, so messages read cleanly and survive copying into a plain
  text file.
- Removed the workspace tab badges, which could never appear. The same status already shows in
  the Overview chips and the activity rail.
- Re-reviewed the bundled Windows build rules and feature-ID catalog against current sources on
  2026-10-05. The 26200.8524 rule now says what its evidence covers (one Insider build) rather
  than implying every later retail 25H2 build, the 25H2 note no longer claims 60786016 is gone,
  and the 26100.8106 note points at the newer 24H2 override reports. None of this changes what
  the app applies on any build.
- Re-checked every entry in the drive compatibility list (`compat.json`) against its source, which
  also clears the "STALE" warning support bundles were showing for it. Samsung 990 PRO `7B2QJXD7`
  and `8B2QJXD7` now read Good, since Samsung's own notes say `7B2QJXD7` fixes the drive dropping
  off and blue screens, and the slowdown report it was flagged for was withdrawn by its author.
  Older 990 PRO and 980 PRO firmware gets a nudge to update in Samsung Magician first, because
  Magician can't see the drive once `nvmedisk.sys` is active. The 980 PRO note no longer points at
  a `5B2QGXA8` firmware that doesn't exist. Intel 670p/665p and the `EIFM72.1` Phison row drop from
  Bad to Caution and say their original reports couldn't be confirmed. CVE-2026-34332 is listed as
  Important, matching Microsoft's rating.
- The Full profile's description, confirmation prompt, CLI `--full` help and offline docs now say
  that while feature override `156965516` is set, `DISM /ScanHealth` reports component store
  corruption on 24H2 (#19). On a 26100.9550 test install that value alone made DISM flag 192
  reverse-delta payloads in WinSxS, `sfc` stayed clean, and the report went away once the value
  was removed and Windows restarted. The Safe profile doesn't write it. The README has a new
  Troubleshooting entry for it, and the 24H2 build rule now records what that test install
  showed.
- Shapes follow one corner radius scale. Status chips, step markers and list dots are square-cornered instead of pills and circles, and card corners match from page to page.
- Plainer wording in the page subtitles, the four workflow steps, the recovery status, the Diagnostics rows and the Tuning page. "Mutation actions are disabled" now reads "Patch actions are turned off on this Windows build".
- Settings: the Server 2025 key moved into Patch profile, since it changes what Apply writes. The two summary lines that repeated the controls under them are gone, and the restart delay shows its 5 to 300 second range next to the box.
- Diagnostics shows its four checks as matching rows, dry run included, and each row says what its check looks for before you run it.
- New tooltips on Create Recovery Kit, Run first benchmark, the four Diagnostics buttons, the Settings checkboxes and the activity log buttons.
- The recovery card on Overview starts at the top instead of floating halfway down with empty space above it, and the activity rail's subtitle ("Saved on close · Event Log on") fits without being cut off.
- The Windows recovery line on the Recovery page now reads as plain sentences, for example "Point-in-Time Restore is on. The newest restore point is 2 days old. Quick Machine Recovery is off. Its automatic remediation is on." It used to start with "OS-native recovery advisory" and run the states together with semicolons. The CLI, the JSON `summary` fields, the activity log and the diagnostics report use the same wording and no longer call it an advisory, and restore point ages say "1 day" and "3 days" instead of "day(s)". The exact restore point time is still in the JSON and the diagnostics report.
- The Full profile no longer writes `156965516` (Standalone_Future) unless you ask for it. While that value is set, `DISM /ScanHealth` reports component store corruption on 24H2, so it now has its own "Also write 156965516" box under Full in Settings, `--standalone-future` and `--no-standalone-future` in the CLI, and an `IncludeStandaloneFuture` Group Policy. It's off by default. Full without it (the primary flag, `1853569164` and the SafeBoot keys) reads as a complete Full install in status, the preview and the verification script. Remove still clears all three flags. Refs #19
- Removed an unused uninstall preview from the dry-run code. Nothing called it, and it would have listed Windows' own SafeBoot GUID keys as whole-key deletes, which removal stopped doing back in #13.
- Removed leftovers of the old window layout that nothing used anymore: an unused tab control style, a hidden maximize button and its handlers (the standard title bar buttons do that job), a collapsed panel splitter and the grid rows and columns that existed for it, a settings toggle command with no button, and two converters nothing bound.

### Docs
- The README has a code signing policy section. Windows release signing through SignPath Foundation is being set up, and until the first signed release the files stay unsigned.
- Registry backup and removal-residue tests run against fixture trees instead of the live machine. The recovery gate tests use a temp folder, and a crashed run no longer leaves protected test keys behind. The override ownership checks cover the unpatched, empty-key and patched states on fixtures too, so they take the same branches whether or not the test PC is patched. One clearly named smoke test still reads the real key, and its blocking check now counts an unreadable key the way the app does.
- Two test runs at the same time no longer delete each other's SafeBoot registry fixtures. The tool launch tests also flag tool names without `.exe` and launch targets held in variables, and the first-run note test passes on a CRLF checkout. The scheduler test that reads real folder permissions also holds when the suite runs as SYSTEM.
- README counts 28 preflight checks, the number PreflightService defines. It said 27.
- The README, `help` and the offline docs say `register-tasks` only works from Program Files or the MSI install folder, and that a portable copy is refused. The PowerShell module README reads more plainly too.
- CLI help now describes what `register-tasks`, `tail` and `watchdog --auto-revert` actually do,
  and lists every command that supports `--json` (twelve, not five).
- The README gives the real number of preflight checks (up to 27, not 11), and the docs
  validator now checks that number against the code.
- The README's manual WinRE removal steps now clear only the SafeBoot default value (`/ve`), the
  same way the Recovery Kit has since #13. They used to delete the whole `{75416E63-...}` key,
  which on current builds also belongs to Windows (24H2 26100.9550 creates it with its own
  `NvmeDisk` value) and takes Windows' Safe Mode disk registration with it. On 24H2 those two GUID
  lines answer "Access is denied", because Windows locks its own key there, and the README now
  says that's expected.
- The README no longer asks a visitor to paste a fetch-and-run command. The GUI, CLI, MSI, and
  legacy PowerShell downloads are all a link first, then local commands only, and the "Verify the
  download" snippet now reads the combined `SHA256SUMS.txt` instead of the per-asset `.sha256`
  sidecar it used to fetch, since a visitor comparing one file by hand has no reason to need the
  same sidecar the in-app updater uses.
- Uploaded the missing `NVMeDriverPatcher.exe.sha256` sidecar to the live v5.6.0 release. The
  in-app updater only ever verifies that one asset (`AutoUpdaterService.GuiAssetName`), and its
  sidecar has 404'd on every release since 5.5.0 (see the Unreleased Added entry for
  `Validate-ReleaseAssets.ps1`), so `Help -> Check for updates` could never pass its
  `RequireIntegrity` check against a real release. Verified the uploaded hash against
  `SHA256SUMS.txt` before uploading, and confirmed the live URL the updater builds
  (`<asset-url>.sha256`, redirects followed) now returns it with no BOM and the same
  `<hash>  <filename>` line the parser expects. This does not fix future releases by itself;
  `Validate-ReleaseAssets.ps1 -PublishedTag` still needs to run after `gh release create` so the
  next cut actually uploads its sidecars.

### Security
- Test runs no longer find `powershell.exe` or `cmd.exe` through the current directory or PATH, and a gate keeps new tests from doing it.
- The signed release build on the GitHub runner looked `dotnet` up on PATH. It now takes `dotnet.exe` from `DOTNET_ROOT` or Program Files, like the local release build, and both use one lookup in `scripts/ReleaseBuild.Common.ps1`.
- `register-tasks` only points its SYSTEM scheduled tasks at a CLI under Program Files or the folder the MSI installed to. Run from Downloads or the desktop, it used to register tasks that ran that copy as SYSTEM, so any program able to replace the file could get itself run as SYSTEM at the next sign-in or hourly sweep. It also checks who can actually change the CLI before it registers anything. The exe, its folder and every folder up to Program Files (or the MSI folder) have to be owned by SYSTEM, Administrators or TrustedInstaller and writable only by them, and nobody else may rename a folder above them. Junctions anywhere on the path are refused. A copy in a Program Files folder another app left writable is refused now, and so is an MSI installed straight to a drive root. The error names the folder and says what's wrong.
- The MSI installs only under Program Files. The folder it installs to gets an admin-only DACL, but that never covered the folders above it. Installed to something like `C:\Tools`, a standard user could rename `C:\Tools`, put their own programs at the same path, and wait for the elevated app, a repair's SYSTEM step or the watchdog service to run them. The folder picker is gone, and an `INSTALLFOLDER` outside Program Files (or Program Files itself, which would have had its own permissions replaced) stops the install with a message saying why. That goes for adding the watchdog to an existing install too. The docs now say a fresh install that wants the watchdog uses `ADDLOCAL=ALL`, since `ADDLOCAL=WatchdogService` on its own leaves out the app.
- `status` reads back the program each registered scheduled task runs and warns when someone other than an administrator could swap it. That catches tasks registered before the check above existed. `status --json` lists them in `scheduledTaskWarnings`, and the diagnostics report has a new Scheduled Tasks section. A path schtasks couldn't print in the console's code page (an accented folder name, say) is reported as unreadable rather than as a missing, unprotected program.
- Each release now carries a signed `update-manifest.json` with the version, the oldest install allowed to take it, an expiry and the SHA-256 of every release file. `update-check` only calls a release verified when the signature matches one of the two public keys the app ships with, the manifest names that release and a newer version, it hasn't expired, and it lists a hash for the download. It then prints that hash so you can check the file you get. Swapping an exe and its sidecar on the release page no longer gets past it. The release gate checks the signature and every hash before anything is published. The README explains key rotation.
- Release publishing now requires SDK 10.0.401 or newer, embeds .NET runtime 10.0.12 or newer
  in every self-contained executable, and rejects older runtime payloads from the release gate.
  10.0.12 (2026-09-08) fixes CVE-2026-69439, 71328, 69522, 69304, 58649 and 69806. The 10.0.3xx
  SDK band never got a 10.0.12 build, so the SDK floor moved to the 4xx band with it. EF Core
  Sqlite, System.Management, ServiceController and the two Hosting packages moved to 10.0.12 too.
- Packaging and documentation validation now reject PATH/CWD tool resolution hidden behind
  `Invoke-Checked` or extensionless names; release tools are resolved to absolute paths first.

### Added
- The main window has an "Updating SSD firmware?" card while the patch is on. Turn Off for Update removes the patch and remembers its profile and options, and the card then lists each drive's vendor firmware page. Re-enable After Update puts the same profile back through the normal Apply checks. Group Policy pins still win. It's the same roundtrip as the CLI's `disable-for-update` and `re-enable-after-update`, which used to be the only way to do it.
- `update-check` says whether the latest release's signed update manifest verifies, and when it does, prints the SHA-256 the GUI exe should have so a download can be checked against it. A release whose exe and `.sha256` file were both replaced can't change that hash.
- Benchmark results record the DiskSpd version, the exe's SHA-256 and the full argument line. Comparing two results from different DiskSpd builds shows a warning instead of a percentage, and `compare-benchmarks` exits 2 with NOT COMPARABLE. The history database moves to schema v4 (three new nullable columns), backed up before the upgrade like the earlier ones.
- The BypassIO gaming-impact summary and `bypassio --json` (`driverInfName`, `driverInfDeclaration`) say whether the bound storage driver's INF declares BypassIO support. Microsoft requires a storage driver to set `StorageSupportedFeatures` under its service's Parameters key, or BypassIO on that volume is blocked outright.
- `scripts/Test-MsiSandbox.ps1` installs the MSI in Windows Sandbox, checks the install folder, the watchdog service, the CLI's version and the scheduled tasks, repairs the install after deleting a few of its files, then uninstalls and checks nothing is left behind. `-UpgradeFromMsiPath` installs an older MSI first with its default features, checks the upgrade keeps them and leaves one product behind, then adds the watchdog service to the upgraded install with `ADDLOCAL=WatchdogService` and checks it runs. It fails fast on a host without Sandbox.
- The support bundle records Smart App Control's state (on, evaluation, off or unknown). When it's on or evaluating, the update badge's tooltip, the activity log and the CLI's `update-check` say Windows may block the new version, because the release files aren't signed and Smart App Control has no per-app exception. The README has a new "If Windows blocks it" section covering SmartScreen and Smart App Control.
- Readiness, the post-restart verdict, Remove and the support bundle now read StorPort's own switches, which other tools have started writing. `DisableNativeNVMeStack` under `HKLM\SYSTEM\CurrentControlSet\Control\StorPort` is checked before any feature override and keeps the native driver from binding, so a leftover one gets named instead of reading as an unexplained failed bind. A controller's `EnableNVMeInterface` under its `Device Parameters\StorPort` key forces that controller onto the native driver (1) or the legacy one (0) after the overrides are read, so Remove's result and its restart dialog now say which controllers keep nvmedisk because of it. When the kill switch is set, or every controller is held at 0, the post-restart verdict says so in its own warning instead of blaming Microsoft's override block and offering the FeatureStore fallback, which couldn't bind either. A confirmed verdict also names any controller still held on stornvme. A value written as text or another non-DWORD type is reported as present rather than unset, because it isn't clear Windows reads it. The support bundle lists both values for every stornvme controller. The tool only reads them; it never writes or deletes either.
- Readiness now spots what third-party NVMe scripts leave behind. Override `3244671118`, which FR33THY Ultimate writes and this tool doesn't, gets named with a note that Remove leaves it in place. SafeBoot entries left with no NVMe override behind them are called out too, and when the whole `Policies\Microsoft` tree is gone (that script's revert deletes it) the check says how to get Group Policy's Known Issue Rollback settings back. Windows' own `NvmeDisk` SafeBoot entry and Known Issue Rollback values never trip it. The removal ownership report labels `3244671118` the same way.
- The Intune bundle now carries a remediation pair. `Check-NVMeDriverPatcher.ps1` and `Remediate-NVMeDriverPatcher.ps1` go under Devices > Scripts and remediations and keep the patch applied across a fleet through the installed CLI. The check reads `status --json` and treats a build the policy won't patch as compliant, so those devices stop failing remediation every cycle. The remediation refreshes the recovery kit that apply requires, runs an unattended apply without restarting, and never forces past the CLI's safety refusals. `status --json` gained `applyAllowed` and `applyBlockedReason` for scripts that need the same answer.
- Preflight, `recovery-proof`, the GUI recovery workspace, diagnostics, and CLI JSON now carry
  advisory OS-native recovery evidence: Point-in-Time Restore support/newest restore-point age
  and Quick Machine Recovery/remediation state read from Windows. Unavailable evidence remains
  informational and never creates a new mutation blocker.
- Post-patch ETW captures now add a custom WPR profile for Microsoft's `Microsoft-Windows-NvmeDisk`
  provider when the native stack is bound. WPR session status and a redacted provider-evidence
  record are included in diagnostics and support bundles.
- The built-in DiskSpd benchmark now records the existing high-QD profile alongside a desktop
  QD1 profile, exposes both through the GUI and CLI, and explains when a high-QD gain does not
  carry over to desktop I/O.
- `status` and the dry-run preview now compare the registry override IDs being written with the
  sampled feature IDs for the running Windows build, calling out exact mismatches without changing
  the registry payload.
- BypassIO inspection now derives its enabled state from the non-localized storport registry
  switch and PnP `DEVPKEY_Device_Service` binding; localized `fsutil` output remains diagnostic
  evidence only, so the CLI, GUI, and preflight verdict stay correct on non-English Windows.
- A reviewed `feature_ids.json` catalog now resolves fallback IDs by sampled build/UBR branch and
  records each feature's velocity-dump default-state, source, and review date. `Always Enabled`
  rows remain probe-only; `Always Disabled` rows are reported as known no-route evidence rather
  than being conflated with unknown data. The release freshness gate and diagnostics provenance
  report this catalog alongside the build rules and firmware database.
- Fallback confirmations and `docs vivetool` now identify ViVeTool `v0.3.4` as the last release
  (2025-03-10), disclose its dormant upstream, and state that native FeatureStore is the primary
  route while ViVeTool is only a secondary cross-check.

### Changed
- APST inspection now bridges NVMe Identify Controller power-state wattage into the registry
  state report, enabling the laptop battery estimate to show measured idle-savings values.
- Test-side PowerShell/Node process harnesses now drain stdout and stderr concurrently and kill
  timed-out child trees, preventing a wedged helper from hanging the entire verification suite.
- Benchmark history now persists desktop profile metadata and metrics in schema v3, with a
  transactional v2→v3 migration that defaults older records to an unmeasured desktop profile.
- The 26200+ FeatureStore fallback now applies only `55369237` and `48433719`. `49453572`
  remains in the evidence probe union so hand-applied state is still recognized, but is not
  written because sampled velocity dumps mark `Standalone_Future` Always Enabled.
- `featurestore` now reports the current Runtime/Boot state of candidate second-gate ID `48613417`
  as a labeled probe-only row; the candidate is not included in native or ViVeTool writes.
- Removal now enumerates every value left under the FeatureManagement override key, records its
  owner and current-token writeability, and preserves that evidence when a TrustedInstaller-owned
  key blocks cleanup. The recovery kit and offline docs include a backed-up WinRE takeown/
  reg delete path for deleting only the reported values.
- Dependency pins now use the Microsoft 10.0.11 line, SkiaSharp 4.150.2 with HarfBuzzSharp
  14.2.1.2, and SQLitePCLRaw 3.0.4 with the SourceGear.sqlite3 3.53.3 native asset. The
  chart and SQLite smoke gates now exercise the upgraded native paths and verify their resolved
  architecture-specific assets; the framework-provided System.Threading.AccessControl reference
  was removed.
- NuGet vulnerability auditing is now a repository-wide restore/build gate at low severity,
  including transitive packages; the release builder runs the audit and a disposable seeded-
  vulnerability proof before publishing.

## [5.7.0] - 2026-08-11

### Fixed
- An apply that aborts before writing anything no longer un-applies a patch that is already running.
  When the Safe Boot journal could not be persisted, the abort path restored the ledger baseline,
  but on a re-apply that baseline is the *first clean pre-patch state*, so writing it back silently
  reverted the live patch while the log said the run was blocked "before mutation" and no reboot was
  requested. It now closes the prepared ledger without touching system state, which is what the
  sibling abort path already did. Both pre-mutation aborts also record whether the rollback actually
  succeeded, so a partial restore can no longer look like a clean abort.
- Dialog buttons are readable on hover in every theme. The dialog tinted its primary button by
  setting Foreground, Background and BorderBrush directly on the control, and a local value outranks
  a template trigger, so Foreground stayed pinned to the body text colour while the button template
  still swapped the background to the accent hover colour underneath it. In HighContrast that is
  white on near-white cyan, unreadable in the theme that exists for readability; in Light it is
  near-black on dark blue. Only Dark happened to survive. Severity is still carried by the eyebrow,
  icon, accent bar, and message tint.
- Telemetry gauges and the tuning panel's profile buttons re-colour when the theme changes. Both
  resolve brushes imperatively, which captures an instance from the active dictionary; after a
  switch they kept the previous theme's colours because nothing re-ran them. The underlying data had
  not changed. The tuning panel had no theme subscription at all.
- The legacy PowerShell script detects BitLocker again. `Get-BitLockerVolume` reports `MountPoint`
  as `C:` with no trailing separator, and the check compared it against `C:\`, so it was always
  false, and the correct WMI fallback only runs from a `catch` that never fires, because the cmdlet
  exists on every Pro/Enterprise install. Fully encrypted machines were reported as unencrypted in
  preflight, `-Status`, and the diagnostics export.
- The legacy script's `-Remove` no longer reports success when removal failed. Every per-component
  failure was logged and swallowed, then the function reported REMOVED and returned true regardless,
  so `-Silent -Remove` exited 0 while the flags were still set. Automation recorded a removal that
  had not happened. It now re-probes for residue and reports PARTIAL with a non-zero exit when
  anything survives.
- The legacy recovery kit's generated `.bat` invokes `reg.exe` by absolute path. It called it by
  bare name while documenting "run it from the kit folder as Administrator", and cmd resolves a bare
  name from the current directory first, so a `reg.exe` dropped beside the kit on a USB stick would
  have run elevated. The C# generator already followed this rule.
- The kit README no longer tells WinRE users to run `regedit /s`. In WinRE that edits WinRE's own
  X: hive, so the offline system is untouched and the change evaporates on reboot while the user
  believes the patch was removed. It now directs them to the `.bat`, which loads the offline hive.
- The CLI rejects unknown options instead of ignoring them. Every option was detected with
  `args.Any(...)`, so an unrecognised token simply vanished, and `apply --unattended --dryrun` (one missing hyphen) performed a real apply plus an automatic reboot instead of the preview the user
  asked for. Unknown options now exit 3 with a "did you mean" hint, and the check runs before the
  administrator gate so a typo does not require an elevated shell to diagnose.
- The machine-wide named mutexes shared by the GUI, CLI, tray, and watchdog service are created with
  an explicit descriptor. A plain named mutex takes the creating token's default DACL, which
  excludes the other principals, so whichever process created it first locked the others out for as
  long as it held a handle, and the watchdog holds its state mutex across an entire event-log scan.
  The watchdog paths degraded quietly, but config load surfaced it as a hard failure, so a valid
  elevated `apply` or `status` could exit 99 "Unhandled error" because a background service happened
  to be mid-scan.
- The watchdog service now exits non-zero when its flush loop gives up, so SCM's restart actions
  actually fire. A faulted `BackgroundService` stops the host gracefully, `RunAsync` does not
  rethrow, and `Main` returned 0. That's a clean `SERVICE_STOPPED`, which SCM never treats as a failure
  even with non-crash failure actions enabled. The log line claiming "terminating so SCM recovery
  can restart the service" had never been true, so a transient event-log outage stopped the service
  permanently instead of restarting it.
- `/install` registers a quoted service `ImagePath`. `ArgumentList` quotes each token, but
  `CommandLineToArgvW` strips those quotes before `sc.exe` parses its arguments, so the path was
  stored unquoted. The classic unquoted-service-path weakness for an install under `C:\Program
  Files`, where SCM probes `C:\Program.exe` first. The packaging smoke asserts the stored value is
  quoted.
- Event-log queries built their timestamp with a culture-sensitive format string. In a custom .NET
  format, `:` and `.` are the culture's time and decimal separators rather than literals, so on a
  Finnish or German system the watchdog, the live event tail, and the code-integrity check all
  emitted an invalid `SystemTime`. The query either threw, leaving the watchdog permanently
  Unavailable and auto-revert dead, or matched nothing and reported a falsely healthy patch. All
  three now share one invariant formatter.
- A build-policy refusal no longer shows "Apply is ready" on a disabled Apply button. The guidance
  only accounted for the recovery block, so it fell through to the ready text, and the button style
  shows tooltips while disabled. The block is also written to the activity log now, which it never
  was.
- `re-enable-after-update` accepts `--force-unsupported-build`. It parsed the flag and dropped it,
  so on a policy-refused build the command told the user to re-run with exactly the flag they had
  just passed, with no way out except knowing to use `apply` instead, which leaves the
  firmware-update marker dangling.
- Importing a config bundle no longer reports success when the settings were not persisted. The
  save result was discarded, so a busy config lock left the imported profile live in memory,
  written nowhere, and the next process launch quietly ran the old profile.
- Four features were unreachable from the GUI. The v5.x redesign replaced the old overview with the
  command deck but left the old container in the window with `Visibility="Collapsed"`, and it was
  the only place these were bound: **Cancel Benchmark** (so a running DiskSpd benchmark could not be
  stopped, while the activity log told the user to "Click Cancel to stop early"), **Try Fallback**
  (the persistent re-entry to the FeatureStore fallback, because a user who dismissed the one-shot
  post-reboot dialog had no way back to it except the CLI), **Upgrade Safe Boot Entries** (the
  KB5079391 `INACCESSIBLE_BOOT_DEVICE` remediation, which the app detected and then offered no
  button for), and the **mutation-blocked notice** that explains why Apply is disabled on an
  unsupported or stale-ruleset build. All four now live in the visible command deck, and the dead
  container is gone. A test fails if any conditional affordance ends up inside a container whose
  visibility is hardcoded rather than bound.
- The protected-state ACL check rejected the very state its own writer produces. Its write-capable
  mask was built from the composite `FileSystemRights` values (`Write`, `Modify`, `FullControl`),
  each of which folds in the standard rights `READ_CONTROL` and `SYNCHRONIZE`, so ANDing a plain
  `ReadAndExecute, Synchronize` ace against them is non-zero and every read-only grant counted as a
  writer. The shared state root exists to grant `Users:ReadAndExecute`, so it failed validation
  permanently: elevated callers silently re-applied owners and DACLs across the tree on every call,
  and any caller that cannot re-ACL (the LocalService watchdog, the standard-user tray) saw its own
  correct state as untrusted. The mask is now the individual write bits. This is the same
  composite-mask trap already fixed in the PowerShell ACL probe.
- The system-tray agent can finally show a watchdog verdict. It is unelevated by design, but the
  evaluation it called persists a checkpoint on every invocation and downgrades its own result to
  Unavailable when that write fails, which for the tray is always, so it could never report Healthy,
  Warning or Unstable regardless of the evidence. Read-only consumers now use `EvaluateReadOnly`,
  and the watchdog state directory grants standard users read access (still no write) so the tray
  can read the verdict it exists to display.
- The in-app updater could never verify a real release. GitHub answers every `releases/download`
  request, `.sha256` sidecars included, with a 302 to its signed CDN, and the updater's client
  deliberately has automatic redirects off so each hop can be re-checked against the host allowlist.
  The sidecar fetch made a single non-redirecting request and treated the 302 as "no sidecar", which
  under `RequireIntegrity` fails closed: staging an update was impossible against any real release.
  It now follows allowlisted redirects, applying the same host and HTTPS checks per hop. The
  existing tests served the sidecar as a direct 200, which GitHub never does, so none of them caught
  it.

### Added
- `Validate-ReleaseAssets.ps1 -PublishedTag <tag>` verifies a **published** release's asset list,
  failing when any checksummed asset has no uploaded `.sha256` sidecar. Everything the gate checked
  before proved the sidecars were generated into `publish/`; nothing proved they were uploaded, and
  from 5.5.0 onward they were not, so the README's per-asset verification one-liner 404s and the
  updater has nothing to fetch. Run it after `gh release create`.
- The MSI is now built as an x64 package. WiX defaults to x86 when `-arch` is omitted, and an x86
  package redirects every HKLM registry component into `WOW6432Node` on 64-bit Windows, so
  `HKLM\Software\SysAdminDoc\NVMeDriverPatcher\InstallLocation` was written where the PowerShell
  module's CLI resolution and the Intune detection script, both running 64-bit, never look. The
  files were redirected too. The authoring asks for `ProgramFiles64Folder`, which an x86 package
  gets as `C:\Program Files (x86)`, so 5.6.0 and older installed there. The app runs the same from
  either folder, which is why it went unnoticed. The release gate now reads the built package's
  architecture directly, since neither the `.wxs` authoring nor the file name records it.
- Removal no longer deletes the SafeBoot GUID and service-name keys outright. Windows ships those
  keys itself on build 26200.8737 and later, carrying a `NvmeDisk` value, so deleting the key takes
  the OS's own Safe Mode storage-disk registration with it and Safe Mode can stop seeing the NVMe
  boot disk (issue #13). The maintained app's uninstall path already preserved them, but the
  generated recovery kit's `.reg` and `.bat`, the artifacts used from WinRE on a machine that is
  already failing to boot, deleted the whole key across every control set, and so did the legacy
  PowerShell script's `-Remove`. All of them now clear only the default value, which is the only
  part this tool writes and exactly what the residue probe checks. A test fails if any generated
  artifact goes back to deleting the key.
- Removing the patch after a FeatureStore fallback could report "exact pre-mutation state restored
  and verified" while the fallback feature IDs were still enabled and `nvmedisk` stayed bound after
  reboot. Applying again on top of a live fallback (a manual re-apply, or the persistence guard
  re-arming) reused the fallback's baseline, the only record of the pre-fallback configuration, but
  recomputed the FeatureStore restore obligation from the new operation's kind, so it came out false
  and removal skipped the FeatureStore entirely. The obligation is now inherited with the baseline
  it belongs to. Removal additionally sweeps for fallback enablement that no ledger recorded (a
  manual ViVeTool enable, or a ledger written before this fix) and undoes it instead of certifying a
  store it never read.
- The persistence guard's settings were never written to `config.json`. `persistence-guard --on`
  reported success and printed "Enabled: yes", but the save path named its fields by hand and did
  not include them, so every later process, including the boot task the guard runs from, loaded the
  default of off. Only a GPO overlay could actually enable it. The same gap dropped the guard's
  consecutive-re-apply counter, which is the only bound on an automatic re-arm loop and is spent
  before each mutation precisely so a machine that keeps losing the patch cannot retry forever; with
  it unpersisted, every boot restarted the count at zero. `CompatTelemetryEnabled` was dropped the
  same way. A round-trip test now fails, naming the property, whenever a persisted-intent field is
  missing from either half of the save/load path.
- The real-time watchdog service could never read its own state and terminated within about two
  minutes of every start, on every install. `EnsureRuntimeTree` asked all callers to validate the
  privileged `State` child, which by design grants no access to LocalService, reading its DACL threw
  for the service identity, validation failed, and the recovery path then attempted an owner/DACL
  rewrite the service token cannot perform. Three consecutive flush failures stopped the host, and
  SCM's two restart attempts hit the same deterministic failure, leaving the service stopped for
  good. Validation scope is now per caller role: a watchdog caller proves only the shared root and
  the watchdog child, the two surfaces its identity is entitled to read. Repair is additionally
  gated on an elevated token, so an unelevated caller reports that the tree needs the installer
  instead of throwing.
- Watchdog state files published by the service are no longer rejected for carrying inherited
  protection. The service cannot re-apply an explicit DACL or hand ownership to Administrators, so
  publication now accepts a file that already inherits the validated watchdog directory's aces,
  with the same post-condition: no unexpected writer.
- The privileged-state ACL check now counts raw `GENERIC_WRITE`/`GENERIC_ALL` aces as write-capable.
  Those bits share nothing with the specific rights masks, so such an ace previously read as
  granting no write access and passed the check.

## [5.6.0] - 2026-08-07

First published release after 5.2.0. Versions 5.3.0, 5.4.0 (2026-08-02) and 5.5.0 (2026-08-07) were numbered in the source but never published or tagged, so their changes shipped in 5.6.0 and are listed here with it.

### Added
- Patch writes are now mirrored into every spare `ControlSet00N`, not just `CurrentControlSet`
  (issue #15). Windows boot recovery, triggered by a scheduled `chkdsk /f`, a deleted
  `bootstat.dat`, or repeated failed boots, can promote the LastKnownGood control set, which was
  cloned before the patch and therefore contained none of its keys; the machine then rebound the
  legacy stornvme driver for no visible reason. Mirroring makes that promotion a non-event. The
  mutation ledger captures the mirrored paths in the same pass, so uninstall stays byte-exact and a
  reused baseline is never written beyond what it can restore. Control sets are only enumerated,
  never created, mirrors never count toward the patch total, and an unreadable `SYSTEM` hive simply
  yields no mirrors.
- Opt-in boot-time persistence guard (issue #15). Control-set mirroring covers a promoted spare set;
  it cannot cover Startup Repair deleting the keys outright. When post-reboot verification says the
  patch is gone but the mutation ledger says the user never uninstalled it, the guard re-applies. It
  is **off by default**, it re-arms a boot-critical driver with no human present, and every gate is
  fail-closed: it runs strictly after the watchdog auto-revert and the FeatureStore fallback reset
  so a deliberate revert always wins, defers when the watchdog reports Unstable *or* cannot vouch
  for the machine at all, respects build policy and the fail-closed startup-recovery latch, and
  spends a consecutive re-apply budget (default 2, `0` = detect and log only) *before* mutating, so
  a machine that keeps losing the patch stops being re-patched instead of being pushed into a boot
  loop. Any deliberate apply or removal resets the budget. Configure with `persistence-guard
  --on|--off|--max=<0-10>|--reset`, or the two new ADMX policies. Deliberately not wired into GUI
  startup: a launching user is present and can click Apply.
- Preflight `BootRecoveryRisk` check (issue #15): warns when a boot-time chkdsk is scheduled
  (`chkdsk /f` rewrites the Session Manager `BootExecute` autochk entry) or when Windows has
  marked a control set as a failed boot (`SYSTEM\Select\Failed`). Either signal means the next
  boot may run Windows boot recovery, which can promote the pre-patch LastKnownGood control set
  and silently drop every patch key. Advisory warning, read-only, absent on healthy systems.

### Changed
- The post-reboot "Patch no longer present" verdict now names Windows boot recovery, a scheduled
  chkdsk, a deleted `bootstat.dat`, or repeated failed boots promoting LastKnownGood, as a likely
  cause alongside uninstall and Windows updates, and states that re-applying is safe (issue #15).
  Previously the attribution was misleadingly limited to "uninstalled or a Windows update".
- ROADMAP: the mutation half of issue #15 is specified as two prioritized items, mirroring patch
  writes into every existing ControlSet00N (apply/remove symmetry), and an opt-in boot-time
  persistence guard on the existing `BootVerify` task.
- **Unaudited-surface follow-up completed (2026-08-02)**. The offscreen workspace snapshot gate now
  renders and asserts Dark, Light and High Contrast pages; WPF startup was placement-proved on the
  exact isolated virtual display and private desktop; the tray agent, all 85 Core service files and
  the 208 KB legacy PowerShell artifact received static/contract review; and malformed artifact-
  manifest, WinPE controller-report and recovery-kit manifest inputs are covered by fail-closed
  tests. No new findings were identified. Live pointer/keyboard interaction remains outside the
  mandatory invisible verification contract.
- **Bundled `windows_build_rules.json` re-verified and refreshed (2026-08-02)**. Every rule was
  dated `2026-07-14`, and `BuildActionPolicyService` treats a review date older than 30 days as
  stale, so on **2026-08-13** apply would have become verify/rollback-only on every build with no
  code change, no release and no user action. All eight verdicts were re-checked against their
  sources and all still hold: Server 2025 native NVMe remains an official opt-in (GA, disabled by
  default); the `GenNvmeDisk` compatible-ID removal still blocks binding on 26200.8524+, on later
  Insider trains and on 26300; the 25H2 FeatureStore route (55369237 + 48433719; 49453572 is
  Always Enabled and probe-only) is
  still reported working below 26200.8524; and 26100.8106 remains the evidenced 24H2 block point
  with the FeatureStore fallback as the working path. The `26300-feature-flags-page` rule cited a
  community thread that did not actually evidence the Feature flags page. It now cites Microsoft's
  own Insider release notes, which document it, and records that native NVMe is not listed there.
- **The 30-day staleness window is no longer a silent expiry**. It was doing its job (a rule
  nobody has re-verified must not authorize a mutation), so the window stays at 30 days and
  `scripts/Validate-BuildRulesFreshness.ps1` makes the expiry visible instead. It fails a release
  whose bundled rules are already stale or would go stale within 14 days of shipping, and also
  catches unparseable or future review dates and rules with no source to re-verify against. Wired
  into `scripts/Build-ReleaseArtifacts.ps1` so a release cannot be cut without it.

### Fixed
- `dry-run` / "Preview Changes" now shows the control-set mirror writes. Mirroring made the
  preview under-report the real change set, which is precisely what that command exists to
  prevent; both the install and uninstall previews now account for it.
- **README manual WinRE recovery left the patch partially applied**: the hand-run `reg delete`
  sequence removed only the two GUID-class SafeBoot keys. Every patch since v4.6.1 also writes
  `SafeBoot\Minimal\nvmedisk` and `SafeBoot\Network\nvmedisk` (KB5079391 / 25H2), and the Recovery
  Kit removes all four leaves, so the documented manual fallback did not match what the tool itself
  does. Added the two missing deletes, plus a warning that a FeatureStore-fallback install cannot be
  reverted by registry deletions alone (`nvmedisk` can still bind after reboot). Documented the
  service-name entries in the registry-components section.
- **Compact Settings layout used hidden pre-redesign cards and left the live action row clipped**:
  adaptive layout now targets the live profile and audit cards, gives the compact view real stacked
  rows, and keeps the workspace activity row from consuming an unused second star row. The retired
  `OverviewTabs` subtree and its dangling code-behind mutations are removed; the offscreen
  accessibility harness now proves the compact card and both action buttons remain visible.
- **Dark primary actions fell below WCAG AA contrast**: filled action buttons now use a dedicated
  darkening rest/hover/pressed ramp while preserving the brighter accent for lines and focus, the
  window chrome default uses the muted text token, and the close-button hover uses a readable danger
  surface. A parser-based gate checks every declared theme foreground/background state across Dark,
  Light, and High Contrast palettes.
- **Benchmark and telemetry charts stopped following theme changes after tab switches**: chart views
  now subscribe to the static theme event while loaded and detach only while unloaded, so returning
  to a workspace tab restores live axis and series colors. A WPF lifecycle regression test covers
  the unload/reload sequence.
- **Code-drawn color fallbacks could drift from the active palette**: the stale semantic fallback
  table is gone; brush resolution now consults the application theme before using one neutral
  generic fallback, keeping Skia/LiveCharts surfaces on the same palette as the rest of the window.
- **Non-structural history database failures vanished in Release builds**: swallowed database errors
  now leave a dated, single-line record in the rotating diagnostics log, and support bundles include
  sanitized current and retained application logs for triage.
- **Patch profile help text said “Safe Mode”**: the settings explanation now says “Safe profile,”
  distinguishes its feature flag from Windows Safe Mode, and names the Safe Boot rollback entries.
- **Benchmark status updates repeatedly reparsed history on the UI thread**: a timestamp/size-aware
  cache now keeps the visible chart responsive during readiness updates and invalidates after a new
  benchmark result is saved.
- **Visual regressions lacked executable gates**: the offscreen accessibility harness now asserts
  compact Settings bounds and action placement, while the theme parser checks foreground/background
  contrast across Dark, Light, and High Contrast states.

### Security
- **Telemetry receiver stored unvalidated request bodies and republished them publicly** -
  `POST /nvme/compat` checked only `schemaVersion`, the `anonId` regex and a 16 KiB total size,
  then wrote the entire parsed body to KV verbatim with a one-year TTL, and
  `GET /nvme/compat/summary` aggregated those records, so any anonymous client dictated the
  content and the cardinality of a public endpoint. The shipped
  `packaging/schemas/telemetry_payload.schema.json` was never enforced at ingest. Submissions are
  now validated against it (unknown top-level and per-controller fields rejected, `controllers`
  capped, `model`/`firmware` length-capped and allowlisted, `verification`/`profile`/`watchdog`
  constrained to their enums) and only a normalized projection is persisted. A test asserts the
  worker's allowlists and the shipped schema stay in agreement.
- **The CORS allowlist was not a request-blocking control**. The worker omitted
  `Access-Control-Allow-Origin` for non-allowlisted origins but still executed the KV write, and
  omitting the header only stops an attacker reading the response, not the write landing. A simple
  cross-origin `POST` therefore made any website's visitors submit records. A request carrying a
  non-allowlisted `Origin` is now refused with `403` before any work, and `Content-Type:
  application/json` is required (it is not CORS-safelisted, so a cross-origin request can never
  skip preflight).
- **Rate limiting was a check-then-write race, and the atomic limiter was disabled by default** -
  the counter was read, the whole body was then read and durably written, and only afterwards was
  the counter incremented, so concurrent requests all observed the pre-increment value. The
  `RATE_LIMITER` binding was commented out in `wrangler.toml`, so a stock deployment silently
  degraded to that racy path. Both limiter bindings are now required and the KV counter is gone; a
  deployment missing either fails closed with `500` instead of degrading.
- **`GET /nvme/compat/summary` ran ahead of the rate-limit gate**. The most expensive endpoint,
  which enumerates the KV namespace and recomputes the aggregate per request, was the one route
  with no throttle at all. The gate now runs before route dispatch so it covers every route, the
  summary has its own tighter budget (`SUMMARY_RATE_LIMITER`), the computed aggregate is cached for
  five minutes, and pagination stops at a page ceiling and reports `truncated` rather than scanning
  an unbounded namespace.
- **Telemetry privacy claims did not match the implementation**. Three defects each contradicted a
  documented guarantee. Submitter IPs were hashed with an **unkeyed, unsalted** SHA-256 and
  persisted as KV keys, which the enumerable IPv4 space makes reversible, so "no IP addresses are
  stored" did not hold; no IP-derived value is persisted at all now. `env.SALT` silently defaulted
  to the empty string, so a deployment that forgot the secret hashed with no salt and failed open;
  the renamed `SECRET` is mandatory and the worker returns `500` rather than serving without it.
  And the raw `anonId` was stored verbatim inside the record value next to its own hash, nullifying
  the design for the full one-year TTL; it is now keyed with HMAC and never persisted. The receiver
  README has been corrected to describe the controls that actually exist.
- **Request bodies were fully parsed and re-serialized before the size gate applied** -
  `request.json()` deserialized an unbounded stream and only then was `JSON.stringify(body).length`
  measured against the 16 KiB cap, so the parse cost was already paid and the re-serialization
  doubled it. `Content-Length` is now checked first and the stream is read through a size-capped
  reader, so an oversized body is rejected without being parsed.
- **Elevated tool launches resolved through PATH and the current directory**: the watchdog service
  installer passed the bare string `sc.exe` to `ProcessStartInfo`, so Windows searched the
  executable directory and the working directory before `System32`. Every control verb runs elevated
  (the manifest is `requireAdministrator`, and the MSI custom action runs them as SYSTEM with
  `Impersonate="no"`), so a planted `sc.exe` inherited that token, and because `/install` calls it
  six times, a stub returning success could hide that no service was ever registered. Exposure was
  highest for the standalone `*-win-x64.exe` run from Downloads, a portable folder, or a USB stick.
  The same defect was live in the WinRE probe (`reagentc.exe`, `bcdedit.exe`), WinRE driver
  injection (`dism.exe`) and the WinPE media builder (`cmd.exe`, `pnputil.exe`, `dism.exe`). All now
  resolve through `SystemToolPathService`.
- **The regression gate that should have caught it was shape-blind**: it only matched a string
  literal sitting directly inside `new ProcessStartInfo(`, so a single level of indirection hid
  every one of the above. It now flags any unresolved `"*.exe"` literal, excludes the non-launch
  shapes (asset names, `ProcessPath` fallbacks, path composition, comparisons), reports `file:line`,
  and self-checks against all four real defect shapes.
- **PowerShell module resolved the privileged CLI from the current directory and `$PATH`**:
  `Get-CliPath` tried a bare relative candidate and then a `Get-Command` lookup, executing whatever
  it found; the module is written for an elevated session, so this was the same binary-planting
  class in the packaging surface. It now accepts only fully qualified paths from `$PSScriptRoot`,
  the install location the MSI records in `HKLM\Software\SysAdminDoc\NVMeDriverPatcher`, and the
  default per-machine directory, and refuses any candidate whose directory grants write access to a
  non-administrative principal. `scripts/Test-PackageSandbox.ps1` no longer resolves
  `WindowsSandbox.exe` through `$PATH`.
- **MSI never ACL-hardened `INSTALLFOLDER`**. The directory is user-selectable through
  WixUI_InstallDir and inherited its parent's DACL, so an install outside Program Files left every
  shipped binary writable by a standard user while the MSI registered the watchdog as an auto-start
  service and invoked it from a deferred SYSTEM custom action: a direct write-to-SYSTEM-execution
  path. It now carries the same protected DACL `PROGRAMDATAFOLDER` already had (owner
  Administrators, SYSTEM/Administrators full, Users read+execute, no inheritance). Verified in the
  compiled MSI's `MsiLockPermissionsEx` table, and `scripts/Test-InstallFolderAcl.ps1` proves it
  lands at install time by installing into a deliberately user-writable parent.
- **Watchdog packaging smoke launched `sc.exe` by bare name while running elevated**. A planted
  stub returning success would have made every SCM assertion in it pass against a service that was
  never registered. It now resolves `sc.exe` from System32.
- **Bare-name execution gate extended beyond `src/`**: it now also scans `packaging/` and `scripts/`
  for `$PATH` lookups and bare-name launches in `.ps1`/`.psm1`, which is why neither PowerShell
  defect above was visible to the previous scan.

## [5.2.0] - 2026-07-29

### Added
- **Safety journey rail on the overview**: a Scan → Protect → Apply → Verify stage strip driven by
  live readiness state replaces the decorative SSD illustration, which now shows real recovery-kit
  status instead. The activity rail collapses to a one-line summary with a technical-log toggle so
  the log no longer dominates the workspace at narrow widths.
- **Opt-in UI snapshot harness**: setting `NVME_UI_SNAPSHOT_DIR` renders every workspace page in
  both themes (plus the compact layout) to PNG during the accessibility smoke test.

### Fixed
- **Recovery kit no longer hangs when another `find.exe` is ahead of it on PATH**: the integrity
  guard counted its payload with `dir /b /s /a-d | find /c /v ""`. On any machine with Git for
  Windows (or other coreutils) on PATH, the bare `find` resolved to GNU find, which read `/c` as a
  directory and recursively walked the whole drive, so the guard never returned and the kit's
  removal path never ran. The count now uses the `for /r` cmd builtin, removing the external
  dependency entirely.
- **Every external tool in a generated recovery script is invoked by absolute path**: `reg`,
  `certutil`, `find`, and the `where` availability probe all resolved through PATH. The recovery kit
  is the elevated last-resort removal path, so a shadowing binary earlier on PATH was both a
  correctness bug and a binary-planting vector. All of them are now called as
  `%SystemRoot%\System32\<tool>.exe`, and a test asserts no bare tool name survives at a command
  position in either generated script.
- **Every Windows tool the app launches is now resolved to an absolute System32 path**: `fsutil`,
  `mountvol`, `manage-bde`, `bcdedit`, `pnputil`, `schtasks`, `shutdown`, `verifier`, `wpr`,
  `powershell`, `explorer`, and `notepad` were all started by bare name, which resolves through
  PATH. Both shipped executables carry a `requireAdministrator` manifest, so the first PATH match
  would have run elevated. New `SystemToolPathService` resolves them via
  `Environment.SpecialFolder.System` (correct under WOW64 redirection and on ARM64), and a test
  fails the build if any source file launches a process by bare name again.
- **Legacy PowerShell boundary gate runs under Windows PowerShell 5.1**: `$PSScriptRoot` is empty
  while param-block defaults bind on 5.1, so running the release gate directly with `powershell
  -File` crashed in `Split-Path` instead of validating. The default is now resolved in the script
  body.
- **Snapshot and activity counts pluralize correctly**: "1 snapshot entrys" now reads "entries".

## [5.1.0] - 2026-07-22

### Fixed
- **Release documentation facts now fail closed on source drift**: the release-version gate also
  derives the canonical CLI command count, discovered-test floor, version, .NET target, SDK major,
  shipped project set, and documented repository paths from their source files. Fixture tests
  deliberately stale each fact and require the validator to name the exact field; README and the
  local contributor guide no longer carry obsolete service paths or exact suite totals.
- **Keyboard focus and readiness progress now remain visible at every layout width**: every custom
  control style falls back to a one-pixel keyboard focus adorner instead of an empty template. The
  readiness overlay's indeterminate band now sweeps in relative track units rather than resetting at
  a hard-coded 600 pixels, while reduced motion retains its stable indicator.
- **Scripted update checks now report typed failure states**: `update-check` returns success only
  for a proved current/newer release response, names a missing GUI asset separately, and reports
  GitHub rate limits, HTTP failures, transport timeouts/errors, unsafe redirects, and malformed JSON
  instead of collapsing them into “no release.” DLL-hosted read-only checks no longer require
  administrator state initialization.
- **Recovery subprocess parsing and capture are now deterministic**: the WinRE probe accepts only
  the GUID on reagentc's BCD identifier row, so an earlier unrelated recovery GUID cannot select the
  wrong boot entry. Successful DISM/WinPE commands now drain both redirected output streams before
  their process resources and cancellation scope are released.
- **Windows reduced-motion preferences now apply live across the WPF shell**: disabling client-area
  animations stops the repeating indeterminate sweep, removes ComboBox slide motion, and replaces
  tab/expander transitions with immediate stable states. Re-enabling the preference restores the
  existing motion without restarting the app; CLI diagnostics use the same Windows setting with the
  legacy registry value only as a fallback.
- **Self-update replacement now closes the post-verification swap window**: update executables stage
  only under an Administrators/SYSTEM-only ProgramData child with protected DACL, reparse-point, and
  hard-link validation. The release-sidecar digest is retained after download, rechecked once
  protection is established, embedded in the post-exit command, checked immediately before
  `Copy-Item`, and checked again on the installed target before launch. A tamper test proves a
  changed stage exits nonzero without copying or starting anything.
- **The deprecated PowerShell artifact is now permanently read/recover-only**: `-Apply` exits 5
  before elevation, configuration, preflight, or UI startup with the exact maintained GUI/CLI
  handoff. The legacy GUI cannot enable/reinstall, and the old registry write implementation was
  removed while status, patch removal, diagnostics, verification-script, and recovery-kit exports
  remain. A PowerShell AST release gate rejects restored install functions, registry writes,
  forced-binding/device commands, missing recovery surfaces, or a displaced early guard.
- **Native NVMe scope is now reported honestly as machine-wide**: every apply and FeatureStore
  fallback boundary warns that Windows applies one driver-selection policy to all eligible NVMe
  drives/controllers. Legacy `drive_scope.json` preferences are detected and explained but never
  presented as enforced, config bundle schema v2 no longer exports them, and the unsupported
  drive-scope schema was removed. Dry-run, GUI, CLI, diagnostics, and DirectStorage guidance now
  state the same global blast radius.
- **SQLite history upgrades are now versioned, backed up, and integrity-checked**: startup adopts
  the real legacy v1 (Benchmarks/Snapshots/Telemetry) and formerly-unversioned v2 (BypassIoHistory)
  layouts into schema v2. Existing files must pass `PRAGMA quick_check`; metadata or DDL changes
  receive a validated SQLite Online Backup, run in one immediate transaction, and revalidate every
  required table, column, and index before history is served. Injected failures roll back without
  losing rows. Corrupt, incomplete, and newer schemas remain untouched and expose a typed
  unavailable state plus the exact backup/recovery action in the GUI, diagnostics, and support
  bundle instead of masquerading as empty history.
- **Startup recovery now fails closed across GUI, CLI, and Core mutation services**: a failed
  interrupted-ledger restore, FeatureStore recovery, or watchdog auto-revert is retained as a
  process-wide critical state. Apply/reinstall, fallback, SafeBoot upgrade, and hot-swap remain
  disabled at both UI and service boundaries, while removal, recovery exports, verification, and
  diagnostics stay available. Auto-revert partial/aborted outcomes are labeled as failures, and
  diagnostics/support bundles include every exact recovery failure.
- **Registry apply now requires durable evidence for every critical value**: each feature override,
  GUID SafeBoot value, and 25H2 service-name SafeBoot value must complete a write, a successful
  `RegistryKey.Flush()`, and readback through a newly opened HKLM64 handle before the mutation
  ledger can advance to Applied or expose a restart. A write, flush, reopen, or value mismatch
  reports the exact path/value and restores the ledger baseline; fault injection covers every write
  position in all patch profiles.
- **Privileged persisted state now has an explicit Windows trust boundary**: boot-critical mutation
  ledgers, SafeBoot journals, and administrator build-rule overrides resolve to
  `%ProgramData%\NVMePatcher\State` even when portable or fallback data storage is active. The root
  and child DACLs are protected, standard users are read-only, owner/reparse/hard-link metadata is
  revalidated around elevated reads and atomic publications, and untrusted legacy recovery files are
  rejected rather than adopted. The restricted LocalService watchdog can write only
  `%ProgramData%\NVMePatcher\Watchdog`; MSI and manual-service installation author the same split
  ACL contract. Legacy LocalAppData migration no longer copies privileged inputs.
- **Controller audits now explain Windows' driver selection without changing it**: each timestamped
  snapshot records the bound INF/provider/version, then runs only `pnputil /enum-devices /instanceid
  … /drivers /format xml` to capture matching candidates, hexadecimal ranks, match IDs,
  signer/status, and per-controller command or parse errors. The DTD-prohibited, size-bounded XML
  parser is fixture-tested against Windows' real schema; CLI text/JSON, diagnostics, support
  bundles, and the PowerShell wrapper expose the same evidence. No candidate is installed, deleted,
  or force-bound.
- **Recovery readiness now probes the pending operation's exact working directory**: an explicit
  `AppConfig.WorkingDir` is normalized, created, durably write-tested, and cleaned using the same
  fallback rule as patch install. A writable default directory can no longer mask an unwritable
  custom backup target before storage mutation begins.
- **Support bundles now contain a transactionally consistent SQLite snapshot**: export uses SQLite's
  Online Backup API instead of independently copying the live database, WAL, and SHM. Both the
  source view and standalone destination must pass `PRAGMA quick_check`; the ZIP receives exactly
  one validated `data/nvmepatcher.db`, or a path-free omission notice on failure. A concurrent
  WAL-writer test proves the extracted snapshot remains readable and self-contained.
- **WinPE media now carries every live boot-storage controller it can require**: the builder
  inventories present hardware-backed SCSI/HDC controllers, treats inbox INFs as covered, exports
  each bound OEM package once with PnPUtil, injects the signed INF into `boot.wim` in one
  discard-on-failure DISM transaction, and retains the package plus a fail-closed manual `drvload`
  loader. Publication is staged so an incomplete rebuild cannot replace known-good media. A
  validated controller report records inbox/injected/missing state, app and rollback versions,
  Recovery Kit manifest, WinRE WIM, and controller INF/version fingerprints; `winpe-freshness`
  verifies the media manifest and reports source drift with deterministic 0/1/2 exit codes.
- **Generated recovery and deployment payloads are now self-verifying**: Recovery Kit, WinPE media,
  support-bundle ZIPs, and the release-built Intune source bundle publish `ARTIFACT-MANIFEST.json`
  last with schema/tool version and per-file role, length, and SHA-256. The read-only
  `verify-payload` CLI reports the exact missing, unexpected, truncated, or modified path. Recovery
  now keeps registry commands in a separate mutation script and its documented batch entry point
  verifies the complete fixed file set before calling it; WinPE also rejects an unverified source
  kit and proves its final media tree before ISO creation.
- **Hot-swap is now a verified device-state transaction**: non-boot swaps fail before dismount when
  a volume handle cannot be opened or `FlushFileBuffers` returns false. The transition now targets
  the resolved parent controller through `DIF_PROPERTYCHANGE`, reads
  `DI_NEEDRESTART`/`DI_NEEDREBOOT`, and independently proves the exact PnP controller is healthy,
  its bound driver service is running, the physical disk returned, and every captured volume GUID is
  restored to its original letter. Any missing proof is a typed partial/failure with explicit reboot
  recovery; it cannot emit a success event. Injectable device/volume seams cover failure ordering
  and recovery without mutating test hosts.
- **Complete ViVeTool payload authentication**: the elevated fallback now accepts only the embedded
  v0.3.4 x64/ARM64 release manifests, with exact archive size/SHA-256, exact root-level member
  path/size/hash inventory, and PE architecture. Missing, extra, nested, duplicated, modified,
  symlinked, or wrong-architecture content fails before extraction/promotion; the isolated cached
  directory is atomically replaced and the full payload is authenticated again after promotion and
  before every execution. This also fixes ARM64 fallback installation, which previously checked the
  published ARM64 executable against an x64-only hash allowlist.
- **Release metadata is architecture-bound and schema-valid**: the release builder now delegates
  winget, Scoop, and Chocolatey generation to one structure-aware script that validates x64/ARM64 PE
  machine types before binding each artifact URL and SHA-256. Winget now uses its required
  three-file multi-manifest form (the old singleton illegally carried two installers), and the
  builder runs `winget validate`. Scoop keeps the ARM64 download URL while renaming the portable
  asset to the common `NVMeDriverPatcher.exe` expected by its `bin`. The independent release gate
  verifies every manifest version, per-architecture binding, executable name, hash, and PE type;
  fixture tests reject swapped artifacts before output mutation, and a Windows Sandbox lifecycle
  smoke covers x64 validate/install/query/uninstall/residue when that optional feature is available.
- **Boot-critical probes are typed and fail closed**: administrator, VeraCrypt, Intel RST/VMD,
  BitLocker, and SafeBoot checks now return `Pass | Fail | Unknown` with a stable reason code,
  native error, timestamp, and concrete evidence. Access denied, provider timeout, unsupported API,
  absent driver, confirmed-disabled driver, and confirmed-present blocker are no longer collapsed
  into “not detected.” `Fail` and `Unknown` now block registry apply, native FeatureStore, and
  ViVeTool fallback at the Core mutation boundary and cannot be bypassed by generic `--force`. The
  new `preflight --json` contract uses exit 0/1/2 for pass/blocked/unknown; diagnostics carries the
  same evidence. The experimental `featurestore --write-native` path now uses the common mutation
  ledger, BitLocker proof, and reboot checkpoint instead of writing FeatureStore directly.
- **BitLocker mutation gate now proves recovery and suspension**: encrypted OS volumes must expose
  at least one numerical recovery-password protector before apply or FeatureStore fallback. The gate
  surfaces only protector GUIDs, refreshes their AD DS and/or Microsoft Entra backup when the device
  is joined, persists suspension intent in the crash-consistent ledger, and uses
  `Win32_EncryptableVolume` to verify `ProtectionStatus=0` plus `SuspendCount=1` before any storage
  mutation. Unknown probes, unstable conversion, missing protectors, backup failures, or unverified
  suspension now fail closed across GUI, CLI, and fallback; diagnostics and `recovery-proof --json`
  expose the same evidence without reading or logging recovery-password material.
- **Crash-consistent mutation transaction**: registry, SafeBoot, and FeatureStore changes now start
  with a machine-global-mutex ledger that captures the first clean baseline before any BitLocker or
  registry mutation, writes through to disk, validates its staged JSON, and atomically replaces the
  prior ledger. Reapply keeps that original baseline; interrupted `Prepared`/`Applied` operations
  restore it on GUI/CLI startup, while `RebootPending` resumes verification. Partial failure,
  checkpoint failure, fallback recovery, and uninstall restore pre-existing feature values and exact
  FeatureStore configurations instead of blindly deleting/resetting them. GUI/CLI restart actions
  are exposed only after both config and ledger reboot checkpoints are durable.
- **Client build rules now fail closed outside sourced intervals**: pre-24H2 clients and broad 26100
  ranges no longer inherit a working registry/fallback path from Server documentation or an
  unrelated UBR cutoff. Only the directly evidenced 26100.8106 fallback and the existing
  26200.0-8523 community interval permit mutation; adjacent or unmatched builds are
  verify/monitor/rollback-only, with boundary tests and matching CLI/README guidance.
- **Pre-patch registry backup can actually undo the install**: the exported `.reg` recorded only
  prior values, so re-importing it after a patch left the added keys in place (the recovery message
  over-promised). It now emits deletion directives (`"<id>"=-`, `[-HKLM\...SafeBoot GUID]`) for
  feature values and SafeBoot keys that were absent before the patch, while still restoring prior
  values and never scheduling deletion of a pre-existing SafeBoot key that may hold OS-owned state.
- **FeatureStore transactions now fail closed on contention**: all fallback writes, resets,
  exact-baseline capture, and restore verification serialize on the machine-global mutex. A timeout
  returns a typed busy result before any protected read/write and never falls through to ViVeTool;
  its ledger records that FeatureStore was untouched before resuming app-owned BitLocker suspension,
  so recovery cannot overwrite the other process's in-flight state.
- **Watchdog manual `/install` registers a correct ImagePath**: the service-install path passed the
  exe wrapped in manual quotes through `ProcessStartInfo.ArgumentList`, which double-escaped them
  and registered a broken `ImagePath` for any spaced install dir (e.g. Program Files). The raw path
  is now passed so `ArgumentList` quotes it once. (The MSI route was already correct.)
- **Honest unattended restart status**: `InitiateRestart` reported a 5s `shutdown.exe` timeout as
  success, so an unattended apply that failed to enqueue a reboot looked identical to one that did.
  It now distinguishes Scheduled / Unconfirmed / Failed; the unattended CLI prints a distinct
  "restart UNCONFIRMED, verify/reboot manually" warning instead of claiming success.
- **BitLocker data volumes are protected too**: the swap affects all NVMe controllers, but only the
  OS volume's protectors were suspended, so a BitLocker-protected non-system NVMe volume without
  auto-unlock re-locked after reboot unwarned. Preflight now enumerates protected fixed volumes and
  warns for any non-auto-unlock data volume, and apply suspends those volumes for one reboot cycle
  (best-effort, since a data volume re-locking is recoverable with the key, so a failure warns instead of
  aborting like the system-drive path).
- **Configuration is fail-closed and last-known-good recoverable**: load/save now return typed
  busy/failure status without accessing protected files after mutex timeout. Saves validate and
  disk-flush a unique staging file, atomically publish it, and retain a validated `config.json.bak`;
  load validates the primary then backup, self-heals from the backup, and preserves every invalid
  primary/backup as `.corrupt` evidence before using safe defaults. Concurrent-writer, torn-file,
  and lock-timeout tests cover the recovery contract.
- **Watchdog evidence is durable, observable, and service-recoverable**: every watchdog state
  read-modify-write now serializes through a machine-global mutex, validates and flushes a unique
  staging file, atomically publishes it, retains a validated backup, and preserves corrupt evidence.
  State contention, invalid timestamps, Event Log query failures, and checkpoint write failures
  produce a typed `Unavailable` verdict instead of a false zero-event `Healthy`; proved unstable
  evidence remains auto-revert eligible even if its final checkpoint cannot be saved. GUI/CLI/GPO,
  config import, removal, and auto-revert callers surface failed arm/disarm writes. Both MSI and
  manual service installs pin LocalService, restricted SID, minimum privilege, shared-state/Event
  Log ACLs, and two restart recovery actions without a machine reboot; an elevated packaging smoke
  verifies the live SCM and System-log-readability contract.
- **`compare-benchmarks` can actually detect a regression**: the CLI compared the baseline to itself
  (always exit 0). It now compares the baseline against a real current benchmark (the most recent
  recorded run, or an explicit `--current=<path>`) and exits non-zero on a real regression beyond
  the threshold; it reports clearly when no current benchmark exists.
- **SafeBoot state is now a reversible transaction (issue #13)**: apply captures a durable journal
  (`safeboot_journal.json`) of every SafeBoot key's exact prior state before writing; removal and
  partial-install rollback restore that state byte-for-byte, deleting the GUID key only when the app
  created it and otherwise removing just the app's default value while preserving OS-owned values
  (e.g. the "NvmeDisk" value Windows ships on build 26200.8737). ACLs are never changed. A new
  preflight check classifies the boot-critical GUID keys as writable / already-correct / conflicting
  / foreign-owned / access-denied before any feature write, so a denied or OS-owned key is surfaced
  up front instead of failing mid-apply or erasing OS state on removal. New `SafeBootStateService`
  with an injectable registry seam and in-memory fakes covers
  empty/correct/NvmeDisk/conflict/denied.
- **Residue-verified patch removal**: `PatchService.Uninstall` no longer reports success just
  because it ran; it now re-reads every store (feature-override values, the app-owned SafeBoot GUID
  keys, and the FeatureStore fallback IDs) and only reports success on a zero-residue probe. Any
  leftover component (or any store it cannot confirm clean) yields a PARTIAL result with named
  recovery guidance, keeps the watchdog armed, exits the CLI non-zero, and raises an explicit GUI
  dialog + Event Log entry, closing the false-success/premature-disarm path.
- **Durable fallback recovery checkpoint**: `PendingFallbackApplied` is now persisted in
  `config.json` (load + save + schema), so the post-reboot auto-reset survives the apply→reboot→
  fresh-launch boundary it was designed for. `PatchVerificationService.Evaluate` is now a pure read;
  the FeatureStore reset moved into a one-shot `FallbackRecoveryCoordinator` invoked only at GUI
  startup and the CLI boot task, never from the tray tick or dashboard/telemetry render, which
  previously could silently mutate machine-global FeatureStore state. `ConfigService.Save` now
  returns success, and the GUI/CLI fallback and apply flows refuse to restart after a checkpoint
  save fails (rebooting into an untracked fallback is unrecoverable). The coordinator resets once,
  clears and persists on success, and retains the checkpoint for retry on failure.

### Changed
- **The WPF GUI now uses a storage control-center hierarchy**: a persistent navigation rail replaces
  the dense tab strip, the overview leads with truthful driver/readiness state and primary recovery
  actions, and compact Windows/drive/recovery metrics sit above a visual driver path,
  rollback-health summary, benchmark workspace, and always-available activity. Narrow windows move
  activity below the active workspace instead of squeezing safety-critical controls. The headless
  accessibility smoke now renders the shell at its supported desktop size and asserts the new
  navigation, overview, action order, and layout floor across the shared theme resources.
- **Corner-radius consistency**: normalized every control's corner radius to the house set
  (0/4/6/8/10/12): the pervasive `7` on buttons/inputs/combobox/menu/tooltip → `8` (matches cards),
  `5` → `4`, badge `3` → `4`, and hairline `1`/`2` accents → `0`. One coherent rounding language.
- **Native title bar follows the theme**: the OS caption/title colors are now derived from the same
  `WindowCanvasBrush`/`TextPrimary` theme tokens the window body uses, instead of hardcoded
  warm-tinted values that clashed with the cool app canvas; they also stay correct across theme
  switches.
- **Clearer microcopy**: reworded the unsupported-build notice, the "skip confirmation prompts
  (advanced)" setting (with a risk tooltip), and the registry-details hint to be calmer and less
  jargon-y.
- **Telemetry error vs. degraded states are distinguished**: genuine telemetry refresh failures now
  use the red "danger" tone (was yellow "warning"), so "it broke" reads differently from "no data
  yet."
- **Corrected an off-palette chart fallback color**: `BrushResources`'s `AccentLineBrush`
  last-resort fallback matched the real theme token (was a different color).
- **MSI installer content fixed (issue #12)**: the license/info page now uses a real product
  `License.rtf` (purpose, risk, recovery, MIT license) instead of WiX's default sample text, product
  strings live in a `packaging/wix/en-US.wxl` contract wired into the build, and the WiX README no
  longer misstates the watchdog account (it runs as NT AUTHORITY\LocalService) or reference code
  signing. A new test rejects placeholder text, version drift, and service-account drift.
- **Refreshed build-rule and firmware compat data (2026-07-14 review)**: `windows_build_rules.json`
  review dates updated after a full 2026 ecosystem re-review (un-stalling the new build-policy
  gate), the post-block rule now records the precise reported block build (Insider 26100.8106,
  ~2026-03-24) and branch-specific still-binding builds. The Samsung 990 Pro `7B2QJXD7` compat entry
  is flagged NEEDS VALIDATION against the conflicting `4B2QJXD7`-bad / `6B2QJXD7`-fixed community
  reports.

### Added
- **Build-rule action policy gate**: a single disposition (`BuildActionPolicyService`) now governs
  whether a build may be mutated. Builds with no known binding path (`none-known`), official opt-in,
  no matching rule, an invalid/empty ruleset, or a **stale** rule (last reviewed > 30 days) are
  verify/monitor/rollback-only. GUI Apply/Fallback are disabled with the matched reason shown on the
  readiness card; the CLI `apply`/`fallback` exit non-zero and generic `--force` does NOT bypass the
  gate. A new interactive-only `--force-unsupported-build` flag is the sole override and can never
  auto-restart. `dry-run` prints the disposition without mutating.

### Security
- **Pinned-hash verification for the DiskSpd benchmark binary**: DiskSpd (downloaded from the pinned
  Microsoft v2.2 release and executed) is now verified against a repo-pinned SHA-256 allowlist
  (amd64/arm64/x86) before it is copied or run, failing closed on mismatch, matching the ViVeTool
  trust bar instead of relying on host + size validation. A stale/tampered cached copy is treated as
  not-installed so a verified copy is re-downloaded.
- **Updater no longer accepts an unpinned Authenticode signer**: the self-updater's Authenticode
  fallback verified signature validity, not signer identity, so any validly-signed binary at the
  asset URL could be staged for the in-place self-replace. Since releases ship unsigned with a
  SHA-256 sidecar, the fallback is disabled and the updater requires the matching sidecar.
- **Pinned-hash verification for the ViVeTool fallback binary**: ViVeTool ships no upstream
  `.sha256` sidecar yet the app runs it elevated. `ViVeToolService` now verifies the extracted (and
  cached) `ViVeTool.exe` against a repo-pinned SHA-256 allowlist before it is promoted or executed,
  and re-checks at the moment of launch. An unrecognized hash (tamper, MITM, or an unknown new
  release) is refused with a named security error and the fallback fails closed; a non-pinned cached
  copy is treated as not-installed so a verified build is re-downloaded. Pinned: ViVeTool v0.3.4.
- **SQLite native library raised to 3.53.3**: pinned `SourceGear.sqlite3` 3.53.3 (SQLite 3.53.3)
  directly so every published RID (win-x64, win-arm64) ships the fixed native library, closing
  CVE-2026-11822 and the 3.53.2 FTS5 shadow-table CVEs at the source instead of relying only on
  defensive-mode mitigation. `SqliteVersionTests` floor raised to ≥ 3.53.3.
- **Defensive mode on every EF connection**: new `SqliteDefensiveConnectionInterceptor` applies
  `SQLITE_DBCONFIG_DEFENSIVE`, `trusted_schema=OFF`, and `cell_size_check=ON` on every connection EF
  opens (sync and async), not just the `EnsureCreated()` one. It fails closed: if defensive mode
  can't be enabled, the connection open throws rather than serving queries unhardened.

### Fixed
- **Registry backup escapes special characters**: `.reg` string values now escape backslashes and
  quotes, so a captured SafeBoot value containing either produces a valid backup regedit will import
  (previously it could be silently rejected, defeating recovery).
- **ETW capture clears a stale kernel session before starting**: a capture killed between `-start`
  and `-stop` left a WPR session that blocked the next capture with "already recording"; a
  best-effort `-cancel` now precedes `-start`.
- **Removed a use-after-dispose WMI helper footgun**: `WmiQueryHelper`'s unused string-query
  overloads disposed the searcher before the lazy collection was enumerated; deleted so no caller
  can fall into it.
- **CLI surfaces a failed config-migration save** instead of silently discarding it.
- **Backup-tool warnings name the disk-ID root cause**: the Acronis/Veeam/Macrium compat warnings
  now explain that native NVMe changes the disk ID (moving the drive under Storage disks) and advise
  re-registering backup jobs/chains after the swap, instead of only saying the drive "can't be
  seen."
- **StorNVMe tuning is gated on the bound driver**: the tuning parameters live under the legacy
  stornvme service key and have no effect once nvmedisk.sys is bound. `TuningService.ApplyProfile`
  now refuses (rather than reporting a hollow success) while native NVMe is active, pointing the
  user to revert first.
- **Clock-stable provenance tests**: `DataFileProvenanceService.Inspect` now takes an injectable
  `nowUtc` clock so freshness fixtures pass on any calendar date instead of aging past the 30-day
  window; the bundled-data contract still uses the real clock. Cleared xUnit2031 (`Assert.Single`
  over `Where`) and xUnit1026 (unused theory parameters) so the suite is analyzer-clean (759 tests).

### Added
- **SQLite FTS5 CVE surface mitigation**: defensive mode (`SQLITE_DBCONFIG_DEFENSIVE`) enabled via
  raw C API on every DB connection, blocking FTS5 shadow-table writes. Tests prove the mitigation
  works, FTS5 is compiled in but unexploitable, and no FTS5 virtual tables exist in the app schema.
  Version floor remains ≥ 3.50.2; the 3.53.2 FTS5-specific CVEs do not apply.
- **Fallback-active recovery gate**: GUI and CLI `fallback` commands now evaluate recovery proof
  (recovery kit, backup dir, SafeBoot, System Restore) before writing FeatureStore IDs, refusing by
  default when proof fails (FeatureStore overrides cannot be reset from WinRE). On the next
  successful boot, auto-resets FeatureStore fallback IDs when binding fails (`FlagsEnabledNotBound`)
  or watchdog severity crosses the revert threshold.
- **ARM64 package-manager manifests**: winget manifest now has both `x64` and `arm64` installer
  entries; Scoop manifest has `64bit` and `arm64` architecture blocks with autoupdate URLs.
  `Update-PackageManifests.ps1` accepts `-Arm64ExePath` to hash the ARM64 exe. Release validation
  fails on missing ARM64 entries or stale hashes.
- **Source provenance gates for safety data**: `sourceUrl` and `lastReviewed` are now required
  fields in both `compat.json` and `windows_build_rules.json` schemas. Schema tests fail when
  entries lack provenance metadata. CLI `status --json` now exposes `buildRuleSource`,
  `buildRuleConfidence`, and `buildRuleLastReviewed` in the JSON envelope. Three compat entries that
  were missing `sourceUrl` have been backfilled.
- **Packaging docs refresh + cmdlet drift test**: PowerShell README now lists all 14 exported
  cmdlets (6 JSON cmdlets were missing). WiX README points to the local release builder and removes
  Dependabot references. Intune README documents ARM64 diagnostic builds. A new
  `PowerShellModuleDriftTests` test fails when `.psd1` exports and README diverge.
- **OpenTK/GLFW dependency watch gate**: csproj documents the transitive OpenTK/GLFW pull
  (LiveCharts → GLWpfControl → OpenTK 4.3.0 + GLFW 3.3.0-pre) and why it must not be pinned
  directly. A new test asserts OpenTK is not a direct PackageReference. ChartingSmokeTests remain
  the native-path upgrade gate.
- **Test infrastructure refresh**: `Microsoft.NET.Test.Sdk` 18.6.0 → 18.7.0;
  `xunit.runner.visualstudio` 2.8.2 → 3.1.5 (backward-compatible with xUnit v2 test assemblies). No
  runtime package changes. Full suite passes on .NET 10.
- **NVMeDriverPatcher.Core library**: extracted all shared services, models, data, and interop into
  a framework-agnostic class library; Tray no longer pulls the entire WPF framework.
- **`--json` for firmware, featurestore, reliability, minidump**: all read CLI commands now return
  the versioned JSON envelope, completing fleet-scriptable coverage.
- **PatchService core-flow unit tests**: 15 tests covering pre-registry abort classification,
  rollback state detection, profile-driven key sets, and result defaults.
- **Roadmap_Blocked.md**: items blocked on external resources (VMs, hardware) now live in a separate
  file to keep ROADMAP.md actionable-only.
- **PowerShell module: 6 new JSON cmdlets**: `Get-NvmeRecoveryProof`, `Get-NvmeBypassIo`,
  `Get-NvmeFirmwareCompat`, `Get-NvmeFeatureStore`, `Get-NvmeReliability`, `Get-NvmeMinidump`. All
  read commands now use `--json` via `Invoke-CliJson`. No regex parsing remains.
- **WmiQueryHelper**: centralized 30s timeout wrapper for all `ManagementObjectSearcher` calls
  across 11 services. Prevents WMI provider hangs from freezing the GUI.
- **Safety-service unit coverage**: added pure fixtures for `BackupIntegrityService`,
  `PortableModeService`, `WmiQueryHelper`, `TuningProfileIoService`, and `ReliabilityService`,
  covering backup parsing, portable-mode flags, timeout option wiring, tuning JSON round-trips, and
  Reliability Monitor correlation math.
- **Firmware compatibility DB refresh**: added source-backed warnings for WD/SanDisk 2TB HMB BSOD
  firmware baselines, WD SN850X Critical Failure reports, Samsung 990 Pro 2TB `7B2QJXD7`
  degradation, SK hynix Platinum P41 mixed performance, and Phison E18/E26 power-loss risk.
- **BypassIO gaming-impact guidance**: preflight, GUI, CLI, JSON output, and offline docs now name
  DirectStorage titles affected by `nvmedisk.sys` BypassIO vetoes and recommend per-drive scope for
  game-library drives.
- **CrystalDiskInfo incompatibility warning**: preflight now detects CrystalDiskInfo process,
  service, and install-path signals, warns that SMART monitoring may fail under `nvmedisk.sys`, and
  points users to `Get-StorageReliabilityCounter`.
- **Phison power-loss preflight advisory**: compat entries can now carry `powerLossRisk`; Phison
  E18/E26 matches surface a non-blocking UPS/power-protection warning before patching.
- **Storport 129 watchdog guidance**: watchdog summaries/details now call out `command timeout
  (Storport 129)` and recommend immediate revert consideration when it repeats or appears with disk
  51/153 events.
- **SkiaSharp 4.148.0 libpng refresh**: charting dependencies now pin the aligned SkiaSharp 4.148.0
  native stack with libpng 1.6.58 coverage for the libpng < 1.6.55 CVE floor, and the chart PNG
  smoke test verifies the native render/encode path.
- **ARM64 portable release assets**: GUI, CLI, tray, and watchdog projects now publish `win-arm64`
  self-contained binaries with distinct release filenames and checksums. ARM64 builds are documented
  as diagnostic/status-only until Microsoft ships an ARM64 `nvmedisk.sys`.
- **Local release artifact builder**: `scripts/Build-ReleaseArtifacts.ps1` now builds x64 and ARM64
  binaries, the x64 MSI, PowerShell module ZIP, winget/Scoop manifests, Chocolatey nupkg, and
  SHA-256 sidecars. Release validation no longer depends on `Get-FileHash` auto-loading.
- **Guarded WinRE `stornvme.inf` injection**: `winre-inject` remains preview by default, while
  `winre-inject --apply` backs up `winre.wim`, logs original/backup/final SHA-256 hashes, mounts
  under the app working directory, injects `stornvme.inf`, commits on success, discards and runs
  DISM mount cleanup on failure.

### Security
- **Native-first FeatureStore fallback**: GUI and CLI `fallback` now call
  `FeatureStoreWriterService.WriteOverrides` before any network access. ViVeTool is only attempted
  after native both-store verification fails, and the chosen method plus integrity signal are logged
  / printed for unattended audits.
- **Custom INF / TESTSIGNING workaround warning**: preflight and diagnostics now flag BCD
  TESTSIGNING, non-Microsoft native NVMe OEM INF bindings, and `SCSI\DiskNVMe____` custom matches.
  Guidance keeps this route manual and points operators to `pnputil /enum-drivers /files` plus
  confirmed-INF removal only.
- **Watchdog service downgraded from LocalSystem to LocalService**: the watchdog only reads the
  System event log and writes to the shared `%ProgramData%\NVMePatcher\` working directory.
  LocalSystem was unnecessarily privileged. Also adds a restricted service SID via `sc sidtype ...
  restricted`.
- **SQLite hardening PRAGMAs**: added `trusted_schema=OFF` (prevent schema-based injection),
  `cell_size_check=ON` (catch corrupted pages), `quick_check` at startup (detect corruption). 3 new
  test fixtures verify each PRAGMA.
- **DiskSpd Authenticode verification**: extracted `diskspd.exe` is now Authenticode-verified when
  signtool is available. Download URL pinned to v2.2 release instead of `/releases/latest/`.

### Fixed
- **Windows build compatibility guidance**: README and offline docs now mirror the bundled build
  rules for 24H2 registry/fallback paths, 25H2 pre-8524 fallback, 26200.8524+ verify/rollback-only
  handling, and 26300+ Feature flags-page guidance.
- **CLI help long-command wrapping**: long command names now wrap before the summary instead of
  running into it in `help` output.
- **Auto-updater release sidecars before CDN redirects**: `VerifiedDownloader` now checks the
  original GitHub release asset's `.sha256` sidecar before trying the final redirected asset URL,
  preserving strong sidecar verification when GitHub serves binaries through CDN redirects.
- **Watchdog shared state under LocalService**: non-portable app state now resolves to
  `%ProgramData%\NVMePatcher\` so the GUI, CLI, tray, and LocalService watchdog read the same
  `config.json`, `watchdog.json`, and SQLite database. First launch copies legacy
  `%LocalAppData%\NVMePatcher\` state files forward without overwriting already-shared files, and
  the MSI creates the ProgramData directory during install.
- **Watchdog LocalService System log access**: added an SDDL merge helper that grants LocalService
  read access to the System event-log channel without replacing existing ACLs. The watchdog
  `/install` path attempts the grant, `/grant-eventlog` exposes it for automation, and the MSI runs
  it before starting the optional watchdog service.
- **StatusToColorConverter fallback brushes**: replaced dark-theme-only fallback hex values with
  neutral mid-range colors that read acceptably in both light and dark themes.
- **WMI query timeouts**: all 35+ `ManagementObjectSearcher.Get()` calls across DriveService,
  HotSwapService, BenchmarkService, DiagnosticsService, and 7 other services now use
  `WmiQueryHelper.ExecuteWithTimeout()` with a 30s default timeout.
- **DeviceInfoSetSafeHandle**: `SetupDiGetClassDevs` now returns a `SafeHandle` that calls
  `SetupDiDestroyDeviceInfoList` automatically, preventing leaks on exceptions.
- **SP_DEVINFO_DATA/SP_CLASSINSTALL_HEADER factory methods**: `Create()` pre-sets `cbSize` to
  prevent silent SetupDi API failures from missing initialization.
- **EventLogWatchdogService file lock**: `Evaluate()` acquires a file lock so concurrent GUI+CLI
  evaluations can't clobber each other's cumulative event counts.
- **FeatureStoreWriterService write lock**: `WriteOverrides`/`ResetOverrides` serialized with
  `SemaphoreSlim` to prevent interleaved writes from producing incorrect state.
- **FirmwareUpdateNudgeService "ct" pattern**: narrowed from `Contains` to `StartsWith` so drives
  like "Direct" or "Connected" don't false-match as Crucial.
- **xunit version alignment**: `xunit.runner.visualstudio` downgraded from 3.1.5 to 2.8.2 to match
  `xunit` 2.9.3 major version.
- **DarkExpander keyboard focus**: added `IsKeyboardFocused` trigger to the expander's toggle button
  so keyboard users can see which control is focused.
- **PowerShell DiskSpd hash verification**: pinned to v2.2 release with SHA-256 check before
  extraction, preventing MITM binary substitution on admin-executed downloads.

### Fixed: correctness / security (engineering audit)
- **PatchService: untracked registry value on verify-read failure**: a written feature flag was not
  added to the rollback list when the verify-read returned an unexpected type, leaving orphaned
  registry values on partial-failure rollback. Now tracked before the write so rollback is always
  complete.
- **PatchService: RegistryKey leak in Rollback**: the `overrides` key was opened without `using` and
  manually disposed; an exception in the supplemental cleanup path could skip disposal. Wrapped in
  try/finally.
- **FeatureStoreWriterService: split-state on Boot store failure**: if the Runtime write succeeded
  but the Boot store write failed, the Runtime store was left with enabled features that wouldn't
  survive reboot. Now rolls back the Runtime store on Boot failure.
- **ViVeToolService: partial fallback cleared tracking list**: on partial failure,
  `AppliedIDs.Clear()` discarded the record of already-applied IDs. Those IDs remained enabled with
  no rollback record. Now preserves the list and warns about them.
- **CompatTelemetryService: firmware lookup always missed**: firmware map was keyed by drive name,
  but `FirmwareVersions` is keyed by disk number. Telemetry reports always had empty firmware. Fixed
  to use `drive.Number`. Also fixed migration detection to match on `PNPDeviceID` as well as
  friendly name.
- **BenchmarkService: NVMe partition never found**: WMI's `MSFT_Partition.DriveLetter` is boxed as
  `ushort`, not `char`. The pattern match silently fell through, always benchmarking the working
  directory instead of the NVMe drive. Now handles `ushort` and `int` WMI types.
- **VerifiedDownloader: HTTP downgrade not blocked**: redirect-following checked the host allowlist
  but not the scheme. A MITM could redirect from HTTPS to HTTP on the same allowed host. Now rejects
  any non-HTTPS redirect.
- **HtmlDashboardService: XSS via unescaped single quotes**: `WebEscape` did not escape `'`; drive
  model names containing single quotes could break attributes. Added `&#39;` escaping.
- **CleanDataService: SweepTree left empty directories**: file deletion worked but empty directory
  trees remained. Now removes empty directories bottom-up after file sweep.
- **ExportLog: non-atomic write**: unlike all other write paths, the manual log export used direct
  `File.WriteAllLines` without staging. Now writes to `.tmp` and atomically moves.
- **MainViewModel.Workspace: 3 redundant registry reads per refresh**: `UpdateOperationalHistory`
  called `GetPatchStatus()` independently in three sub-methods. Now reads once and passes through.

### Fixed (PowerShell legacy script)
- **VeraCrypt CLI bypass removed**: `-Force` previously bypassed the VeraCrypt hard block in CLI
  mode, but the GUI says "This block cannot be overridden." A VeraCrypt system with nvmedisk.sys is
  unbootable. The block is now unconditional.
- **SafeBoot `New-Item -Path` → `-LiteralPath`**: GUID-containing registry paths with braces were
  created with `-Path`, which interprets braces as wildcards. Changed to `-LiteralPath`.
- **RestartDelay config validation**: config-file values were loaded without type or range
  validation. Malformed values could pass invalid `/t` arguments to `shutdown.exe`. Now validates as
  int in 5 to 300.
- **Version parsing for pre-release tags**: SemVer suffixes like `v5.0.0-beta.1` crashed the
  `[version]` cast. Now strips pre-release suffix before parsing.
- **Wear percentage could exceed 100%**: negative `StorageReliabilityCounter.Wear` values (some
  drivers) produced >100%. Added upper-bound clamp.

### Fixed (build / packaging)
- **app.manifest version 4.0.0.0 → 5.0.0.0**: both GUI and CLI manifests had stale v4 identity.
- **CLI manifest missing `<compatibility>` section**: CLI process could get inaccurate
  `Environment.OSVersion` on Windows 10+ without the `supportedOS` GUID. Added matching section from
  the GUI manifest.
- **.gitignore blocked CHANGELOG.md**: the blanket `*.md` + `!README.md` rule prevented tracking.
  Added `!CHANGELOG.md` exclusion.
- **Release workflow PFX cleanup not in try/finally**: if the signing step threw, the PFX remained
  on the runner disk. Wrapped in try/finally with ErrorAction SilentlyContinue.
- **Release workflow signtool missing `/d` description**: added `/d "NVMe Driver Patcher"` for
  better SmartScreen and certificate dialog metadata.
- **Build docs: ".NET 9.0 SDK" → ".NET 10.0 SDK"**: the build snippet contradicted the tech stack
  section. Also simplified to `dotnet build NVMeDriverPatcher.sln`.

### Improved (UX / accessibility)
- **Theme toggle button icon**: previously always showed ☀ regardless of theme. Now shows ☀ in dark
  mode (switch to light) and 🌙 in light mode (switch to dark).
- **Hyperlink underline**: links were styled without underline, relying on color alone (WCAG 1.4.1
  violation). Default state now includes underline.
- **ThemedDialog keyboard accessibility**: `FlowDocumentScrollViewer` was `Focusable="False"`,
  making long dialog content unreachable by keyboard. Now focusable with tab index.
- **TuningPanel warning callout**: used `TextPrimary` foreground while all other warnings use
  `Yellow`. Aligned for consistency.

### Fixed (telemetry receiver)
- **Summary endpoint paginates the full KV keyspace** (P2): the reference Cloudflare Worker listed a
  single `list({ limit: 1000 })` page and then summarized only `entries.slice(0, 200)`, so a dataset
  larger than that silently dropped records. It now follows list cursors to enumerate all keys
  (`paginateKeys`), reads up to a documented `MAX_SUMMARY_RECORDS` cap, and returns `scannedKeys`,
  `summarizedRecords`, and a `truncated` flag so any cap is explicit. Cursor-follow is unit-tested.
- **Rate limiting can use the atomic Workers binding** (P2): the KV check-then-increment counter has
  an inherent race; the worker now prefers Cloudflare's Workers Rate Limiting binding (`RATE_LIMITER`,
  documented in `wrangler.toml`/README) when bound, falling back to the best-effort KV counter
  otherwise. The pure `rateLimitVerdict` decision is unit-tested for the limit boundary and reset.

### Added (recovery)
- **`winre-inject` previews the WinRE stornvme injection plan** (P2, partial): the recovery kit
  assumes the user can still reach WinRE, but the native stack can wedge it. The new `winre-inject`
  CLI command probes WinRE for its image path, locates `stornvme.inf`, and prints the exact ordered
  DISM plan (mount → add-driver → unmount/commit) with blast-radius warnings, preview only. It never mounts or mutates the image. New `WinReDriverInjectionService` plan builder + renderer are
  unit-tested. The actual image mutation + a real-WinRE-boot validation are intentionally left as a
  deliberate operator step (tracked as a remaining roadmap item).

### Added (test coverage)
- **Dedicated test fixtures for the previously-untested pure-logic services** (P2): added unit tests
  for `GpoPolicyService` (policy-overlay merge), `SchedulerService` (schtasks argument construction,
  extracted into pure `Build*Args` builders), and `SystemGuardrailsService` (finding aggregation /
  blocker precedence), joining the `SafeBootUpgradeService`, `RecoveryProofGateService`, and
  `PerControllerAuditService` fixtures also added this cycle. Services whose only behavior is
  external I/O (EtwTrace, WinPE builder, Toast, EventLogRegistration, PortableMode) remain
  integration-test-only.

### Added (fleet automation)
- **Machine-readable `--json` CLI output for core fleet state** (P2): `status`, `watchdog`, `controllers`,
  `recovery-proof`, and `bypassio` now accept `--json` and emit a versioned `{ schemaVersion, command, data }`
  envelope with stable camelCase fields. The PowerShell module's three regex-parsing wrappers
  (`Get-NvmePatchStatus`, `Get-NvmeWatchdogReport`, `Get-NvmeControllerAudit`) now consume that JSON instead
  of scraping prose, so upstream wording changes can't silently break fleet automation. Text output stays
  the default for humans. New `CliJson` builders with field-name contract tests that force a `SchemaVersion`
  bump on any rename.

### Added (policy deployment)
- **`policy-install` / `policy-uninstall` CLI commands for ADMX/ADML templates** (P2): the MSI dropped the
  Group Policy templates in the app folder and the docs required a manual copy to `PolicyDefinitions`, so
  GPO support was easy to misdeploy. The CLI now installs them into the local policy store (`.admx` →
  `PolicyDefinitions`, each `.adml` → `PolicyDefinitions\<lang>`) or a domain Central Store via
  `--central-store=<dir>`, and removes them again with `policy-uninstall`. The templates ship beside the
  exe (`admx\`) for the portable build. New `PolicyTemplateInstallService` (plan/install/uninstall are
  unit-tested); WiX README documents the install/uninstall/central-store flow.

### Added (firmware workflow)
- **`disable-for-update` / `re-enable-after-update` CLI workflow** (P2): vendor SSD tools (Samsung
  Magician, WD Dashboard, Crucial Storage Executive) can't detect drives while nvmedisk.sys is active.
  `disable-for-update` reverts to the legacy stack, records the active profile in a marker file, and
  prints each detected drive's vendor firmware-update guide link; `re-enable-after-update` re-applies
  that exact remembered profile and clears the marker. Both ends log to the event audit trail. New
  `FirmwareUpdateWorkflowService` (marker round-trip, profile resolution, and instruction rendering are
  unit-tested); `FirmwareUpdateNudge` gained a `HowToUpdateUrl` guide link.

### Added (data contracts)
- **JSON Schemas for safety data + telemetry payload** (P2): `windows_build_rules.json`,
  `compat.json`, and the opt-in compat telemetry payload (`CompatReport`, shared with the Cloudflare
  Worker receiver) now have packaged JSON Schemas under `packaging/schemas/`, alongside the existing
  config/drive-scope/ watchdog/maintenance schemas. A test fixture validates the actual bundled data
  files against their schemas in CI (via the test suite) and asserts that intentionally malformed fixtures (unknown `expectedPath`/`level`, missing required fields, additional properties, wrong value types) fail. Validation uses a small built-in subset validator (no new dependency).
  Support-bundle diagnostics already carry per-file schema version, source, SHA-256, and
  review-freshness metadata.

### Fixed (recovery & safety hardening)
- **Restore-point gate no longer trusts RPSessionInterval** (P3): `RecoveryProofGateService` treated
  a non-zero `RPSessionInterval` (a checkpoint-cadence value) as "System Restore enabled", so it
  could promise a restore point on a system where System Protection for the system drive is OFF and
  `CreateRestorePoint` silently no-ops. It now keys off the authoritative signals: the global
  `DisableSR` flag and whether the system drive actually has shadow-copy storage configured, via a
  pure, unit-tested `ClassifyRestoreCapability`.
- **SafeBoot upgrade verify gate can no longer report false success** (P3): `UpgradeEntries` returned
  failure only when `GuidEntriesPresent && !ServiceEntriesComplete`, so a silent `CreateSubKey` no-op on
  a machine with no GUID entries skipped the failure branch and claimed the entries were written. The new
  `VerifyUpgrade` asserts `ServiceEntriesComplete` directly (tested, including the no-op regression case).
- **Config-import bundles are validated before applying** (P3): `Import` never checked
  `SchemaVersion` and copied `RestartDelay`/`PatchProfile` without bounds, so a foreign/malformed
  bundle could feed an out-of-range delay into `shutdown /r /t` or set an undefined profile. A pure
  `ValidateBundleJson` now rejects unknown schema versions, out-of-range `RestartDelay`, and
  undefined `PatchProfile` (validated against the raw wire format, before the setter clamp), failing
  with a named error and no config mutation.
- **CleanData subtree guard extended to all protected roots** (P3): `IsSafeCleanRoot` only refused the
  exact ProgramFiles/UserProfile/MyDocuments dirs (not their subtrees), so a portable install dropped
  directly under one passed. It now refuses any subtree of a protected root while still allowing the
  app-managed zones (the LocalAppData tree, including TEMP, and the portable exe `Data\` dir).

### Fixed (GUI robustness)
- **Autosave log written atomically on close** (P3): `MainViewModel.OnClosing` used `File.WriteAllLines`,
  which can leave a truncated file if the process is killed mid-write during a shutdown-after-patch. It now
  uses the codebase's temp + flush-to-disk + rename pattern.
- **Log timestamps now include the date** (P3): entries used time-only `HH:mm:ss`, so an exported log from
  a session spanning midnight appeared to go backwards. Now `yyyy-MM-dd HH:mm:ss`.
- **Removed dead update-check timeout** (P3): the `Task.WhenAny(completed, Task.Delay(12s))` inside
  `ObserveLateUpdateCheck`'s continuation always returned the already-finished task immediately, so the
  timeout never fired. Removed the misleading wrapper; behavior is unchanged.

### Changed (release pipeline)
- **Version validator now covers narrative docs** (P3): `Validate-ReleaseVersions.ps1` checked packaging
  surfaces but not the README version badge or the ROADMAP "Current ship" line,
  so those could silently lag the `Directory.Build.props` SSOT. It now validates each (guarded by
  presence, so gitignored/missing files are skipped) and the relative-path computation no longer crashes
  on UNC checkouts.
- **WiX pinned via a restorable tool manifest** (P3): WiX was hard-installed in the release workflow
  (`dotnet tool install --global wix --version 5.0.2`), outside Dependabot's update coverage despite
  WiX's security releases. It now lives in `.config/dotnet-tools.json` (still pinned to 5.0.2, which
  avoids the WiX 7.x OSMF gate); the release runs `dotnet tool restore` and invokes `dotnet wix`.
  Dependabot's nuget ecosystem watches the manifest, so WiX updates surface as PRs.

### Added (release pipeline)
- **Chocolatey + Scoop manifests are produced and validated per release** (P2): the manifests pinned
  `v5.0.0` URLs and a `REPLACE_ME_WITH_RELEASE_SHA256` hash with no automation, so those channels went
  stale/broken. A new `Update-PackageManifests.ps1` (unit-tested) rewrites the tagged download URL, the
  real GUI exe SHA-256, and the version into both manifests; the release workflow runs it, packs the
  Chocolatey `.nupkg`, and uploads the `.nupkg` + updated Scoop JSON as release assets.
  `release-artifacts.json` now lists both, and `Validate-ReleaseAssets.ps1` verifies the Scoop manifest's
  version, tagged URL, and hash match the release (failing on the REPLACE_ME placeholder or a stale version).

### Fixed (release pipeline)
- **Authenticode signing gate now actually runs when secrets are configured** (P2): the signing step
  gated on `if: ${{ env.CODE_SIGN_PFX_BASE64 != '' }}` where the env var was defined only in that
  same step, and a step's own `env:` is not visible to its own `if:`, so the condition was always
  empty and signing was silently skipped even with secrets set. The secret is now promoted to a
  job-level `env`, an explicit "UNSIGNED mode" warning is logged when it is absent, and
  `Validate-ReleaseAssets.ps1` gained `-ExpectSigned` (passed when secrets are present) which fails
  the release if any `sign:true` artifact lacks a Valid Authenticode signature. New
  `ReleaseAssetsScriptTests` cover both the signed-expectation failure and the unsigned-ok path.
- **PowerShell module ZIP added to the artifact contract** (P2): the release workflow produces and
  uploads `NVMeDriverPatcher.PowerShell-{version}.zip` with a `.sha256` sidecar and SHA256SUMS
  entry, but `packaging/release-artifacts.json` didn't list it, so `Validate-ReleaseAssets.ps1`
  never checked it, and a broken module upload would ship undetected. Added the `powershell-module`
  entry (required, checksummed); the validator now enforces presence, sidecar, and SHA256SUMS
  coverage.

### Fixed (recovery)
- **WinPE recovery `startnet.cmd` now actually executes** (P2): `WinPERecoveryBuilderService` wrote
  the boot-time recovery announcement to `<tree>\media\sources\startnet.cmd`, but WinPE only runs
  the copy *inside* `boot.wim` at `\Windows\System32\startnet.cmd`, so the stick booted to a bare
  prompt with no removal instructions on the exact can't-boot path it exists for. It now `Dism
  /Mount-Image`s the boot.wim, writes `startnet.cmd` into `\Windows\System32`, and `/Unmount
  /Commit`s (injection failure degrades to a warning, not a failed build). `WimPath` is now set
  unconditionally after copype, the kit guidance points at the media drive, and the injection
  target/content are covered by unit tests.
- **WinRE readiness probe is now locale-independent** (P2): `WinReBcdPrepService.Probe` matched the
  English literals "Windows RE status : Enabled" and the BCD-identifier label, so on any non-English
  Windows it reported WinRE disabled even when fully provisioned, telling the user the recovery path
  won't work and returning a misleading `winre` exit code. Enabled-state is now derived from the
  structural BCD identifier GUID (a non-zero GUID = enabled; all-zeros = disabled) and the location
  from the device path, neither of which is translated. Tests cover en-US/de-DE/ja-JP enabled
  fixtures plus the zero-GUID disabled case via a pure `ParseReagentcInfo`.
- **Recovery kit generated from AppConfig** (P2): the `.reg` and `.bat` embedded literal feature IDs
  (`735209102`, …), the SafeBoot GUID, and the `nvmedisk` service name. If any ID changed, a kit
  from the new version would delete the wrong values and leave the actual patch keys in place,
  defeating the recovery purpose. Both are now built by `BuildRegContent`/`BuildBatContent` from
  `AppConfig.FeatureIDs` + `ServerFeatureID` + `SafeBootGuid` + `SafeBootServiceName` (matching
  `PatchService.Uninstall`), with uniform CRLF. Tests assert the generated content tracks AppConfig.

### Added (status honesty)
- **Force-loaded "driver method" detection** (P2): when nvmedisk.sys is bound but none of this
  tool's breadcrumbs exist (no override keys, no known FeatureStore fallback IDs), preflight and CLI
  `status` now surface an "untracked activation" note instead of implying "not applied". This covers
  both Microsoft's official rollout and a forced Device Manager / PnPUtil install, which the
  registry/ FeatureStore state genuinely cannot distinguish, and, critically, explains that a forced
  install reverts via Device Manager (roll back to stornvme), not registry cleanup. New
  `IsUntrackedDriverActivation` classifier (tested); recovery DocsService topic updated.
  (Implemented as an honest dual-possibility note rather than a separate `DriverForced` state, since
  the two are indistinguishable from the data.)
- **Per-controller PnP driver-method evidence** (P1): the per-controller audit now captures each NVMe
  controller's INF name, driver provider, device class, and hardware/compatible IDs, and the support
  bundle's `diagnostics.txt` includes a "PER-CONTROLLER PnP EVIDENCE" section. When nvmedisk.sys is bound
  with no patch breadcrumbs, the report prints the forced-vs-official evidence (a Microsoft INF/provider =
  official rollout; a non-Microsoft provider or manually-matched compatible ID = forced install). The CLI
  `controllers` command surfaces the same fields. New `RenderForcedDriverEvidence` renderer with unit tests.

### Added (build awareness)
- **Native Feature flags page detection (Windows 11 26300+)** (P2): Insider build 26300.8155 added a
  built-in "Feature flags" page (Settings > Windows Update > Windows Insider Program) where Microsoft
  may eventually expose native NVMe as an official toggle. Preflight now surfaces an informational note
  on 26300+ pointing users there first; a dedicated `windows_build_rules.json` rule carries the same
  guidance (keeping `none-known` enablement, since the GenNvmeDisk ID is still removed); a `featureflags`
  DocsService topic explains the shift to a verify/monitor/rollback role. Gated via
  `AppConfig.HasNativeFeatureFlagsPage`; pre-26300 builds are unchanged.

### Added (preflight)
- **Pending-reboot detection** (P2): preflight now warns when Windows already has a reboot queued
  (`Component Based Servicing\RebootPending` or `WindowsUpdate\Auto Update\RebootRequired`),
  applying the patch on top of a pending servicing reboot can interact unpredictably (KB5055621
  compounds this). Warning, not a blocker; clean systems are unchanged.
- **Working-directory disk-space check** (P3): preflight warns when the working-dir drive has under
  100 MB free, so recovery-kit/bundle/log writes don't fail silently. Both surfaced via pure
  `ClassifyPendingReboot`/`ClassifyWorkingDirSpace` seams with unit tests.

### Fixed (drive detection)
- **DriveService.TestLaptopChassis WMI type mismatch** (P2): `chassis["ChassisTypes"] is ushort[]`
  silently missed the laptop chassis codes when WMI boxed the array as `int[]`/`uint[]`/`object[]`
  (seen on VMs and some OEM images), falling through to the weaker battery heuristic. Now matches on
  `Array` and converts each element via the existing `AsInt` helper. Extracted to a testable
  `IsLaptopChassis`; tests cover ushort/int/uint/object boxings plus desktop/null/empty.
- **DriveService third-party driver regex pre-compiled** (P3): the seven vendor-driver patterns were
  re-interpreted per PnP driver row (hundreds) on every preflight; now a `static readonly` compiled
  `ThirdPartyDriverPatterns` array, matching the existing incompatible-software pattern.

### Fixed (auto-revert safety)
- **MaintenanceWindowService overnight day-boundary** (P2): `IsInWindow` evaluated active-day
  membership against the current instant, so the morning tail of an overnight window landed on the
  wrong calendar day, Saturday 02:00 (tail of the Friday-night window) was wrongly rejected while
  Monday 02:00 (no window opened Sunday night) was wrongly accepted. The overnight branch now
  attributes the tail to the day the window opened (previous day). Tests cover Fri/Sat/Sun/Mon
  boundary hours. This directly gates auto-revert/scheduled actions. The "don't yank the driver at
  the wrong time" safety.
- **AutoRevertService swallowed fatal exceptions** (P2): the safety-critical revert path caught all
  `Exception` types, so an `OutOfMemoryException` (or memory-corruption fault) mid-revert was summarized
  as a benign abort and the app continued with a possibly half-reverted patch state. Fatal exceptions
  now propagate (filtered via a testable `IsFatal` predicate); ordinary WMI/registry/process errors stay
  caught and reported.

### Security
- **Telemetry privacy/transport hardening** (P2, three items):
  - *CPU sanitizer* now actually strips the ` Stepping N`/`Revision N` token from
    `PROCESSOR_IDENTIFIER` (it previously only truncated to 80 chars, leaking the stepping the
    privacy docs claimed to remove). `SanitizeCpu("…Model 154 Stepping 3, GenuineIntel")` →
    `"…Model 154, GenuineIntel"`.
  - *HTTPS-only remote endpoints*: `SubmitAsync` refuses plaintext `http://` to a remote host
    (the report carries stable OS/CPU/controller/firmware/benchmark data); `https://` works and
    loopback `http://` stays allowed for local dev. Validation extracted to a testable
    `TryValidateEndpoint`.
  - *Receiver CORS allowlist*: the worker no longer returns `access-control-allow-origin: *`. It
    echoes an allowlisted origin only (`env.ALLOWED_ORIGINS`, default none), so an unauthorized
    site's JSON preflight is blocked; CLI (no `Origin`) is unaffected. Documented in the receiver
    README; covered by the node-driven contract test.
- **SkiaSharp pinned to 3.119.4 for libpng CVE coverage** (P1): LiveChartsCore pulled SkiaSharp
  3.119.0 transitively, whose native `libSkiaSharp` bundles libpng 1.6.44, vulnerable to
  CVE-2025-64505/64506/64720/65018. Pinned the full SkiaSharp graph directly to 3.119.4, which
  bundles libpng 1.6.54 (mono/SkiaSharp#3426, PR #3452). NuGet advisories don't track the
  statically-linked libpng, so `--vulnerable` can't see it; the direct pin is the control.

### Added
- **Charting native-dependency smoke** (P3): `ChartingSmokeTests` renders the benchmark
  (`ColumnSeries`) and telemetry (`LineSeries`) chart shapes headlessly via `SKCartesianChart` and
  PNG-encodes them, exercising the native Skia + libpng path with no WPF window. Run before/after
  any Skia/OpenTK/HarfBuzz bump per the dependency-update checklist; a native ABI
  break or broken libpng now fails a test instead of crashing in front of a user.
- **FeatureStore fallback undo in rollback & recovery** (P1): removal only ever cleaned the
  registry-override route, so a user who enabled native NVMe via the ViVeTool/native FeatureStore
  fallback would "Remove Patch" yet keep `nvmedisk` bound after reboot because the FeatureStore
  configuration was never touched. `FeatureStoreWriterService.ResetOverrides` /
  `ResetAppliedFallback` now clear the User-priority overrides in both stores (ViVeTool `/reset`
  semantics) and verify the result. `PatchService.Uninstall` calls this automatically (best-effort,
  no-op on registry-only installs) and reports status in the activity rail; the CLI exposes
  `featurestore --reset-native`. The recovery-kit README now explains that the `.reg`/`.bat` undo
  the registry/SafeBoot route offline from WinRE, but the FeatureStore fallback can only be reset
  from inside Windows. Tests cover successful reset, partial failure, reset semantics, and the
  no-applied-IDs no-op.

### Fixed
- **FeatureStore native write verified in both stores** (P1): `WriteOverrides` writes the
  enable to the Runtime AND Boot configuration stores but only ever verified Runtime, so a
  Boot-store write failure passed silently and surfaced as a non-binding driver after reboot.
  Verification now queries both stores per ID; success requires every requested ID enabled in
  both, otherwise a named partial-failure result spells out which store each ID is missing
  from. Result carries per-ID `IdStatuses` (Runtime/Boot) which the CLI `featurestore
  --write-native` path now renders. Classifier extracted to a pure `ClassifyVerification` seam
  with unit tests for both-success, Runtime-only, Boot-only, both-failure, and mixed-ID states.
- **Telemetry receiver schema drift** (P1): the Cloudflare worker's `/nvme/compat/summary` read
  `payload.controller`, `payload.firmware`, and `payload.verificationResult`, none of which the
  client emits, so every fleet summary degraded to `unknown/unknown` controllers and an `Other`
  verdict bucket. The summarizer now reads the real `CompatReport` shape (`controllers[]` of
  `{model, firmware}` counted per drive, top-level `verification` bucketed against the full
  `VerificationOutcome` set). Extracted the aggregation into a pure exported `summarizeReports()`
  and added a C# contract test that serializes a real `CompatReport` and runs it through the worker
  via node. It fails if either side renames a field again. Receiver README now documents the exact
  POST payload shape. Added `package.json` marking the worker directory as ESM.

### Build-ruleset and platform work (2026-06-11)

- **Windows build ruleset** (AR-2026-006): bundled `windows_build_rules.json` maps OS build
  ranges to expected enablement paths with source URLs and confidence levels. Integrated into
  preflight, verification, CLI status, diagnostics, and support bundles.
- **CLI command registry** (AR-2026-008): all 42 commands now have descriptors with grouped
  help output (Lifecycle/Recovery/Diagnostics/Storage/Config/Fleet/Advanced), risk labels,
  and aliases. `PrintUsage()` and `IsKnownOperationalCommand()` are registry-derived.
- **Recovery proof gate** (AR-2026-009): pre-apply check of recovery kit freshness, backup
  directory writability, SafeBoot entries, and System Restore. CLI blocks unless `--force`;
  GUI surfaces failing items as warnings. New `recovery-proof` standalone command.
- **BypassIO history tracking** (RD-006): per-volume BypassIO snapshots captured in SQLite
  before and after every patch install/remove. CLI `bypassio --history` renders pre/post
  diff and identifies volumes that lost DirectStorage capability.
- **APST battery impact estimator** (RD-007): computes idle power savings from the NVMe
  power state table, detects laptops, and recommends whether the patch trade-off is worth it.
- **NVMe Identify Controller enrichment** (RD-009): extracts power state descriptors,
  namespace count, firmware/format/NS-mgmt capabilities. Diagnostics export includes
  controller identity with redacted serial numbers.
- **Chocolatey and Scoop distribution manifests**: `packaging/chocolatey/` and `packaging/scoop/`
  with SHA256-verified downloads and version validation.
- **PowerShell module release package** (AR-2026-017): release workflow now produces a
  checksummed module zip with psd1 + psm1 + CLI binary.

### Fixed
- **HotSwap WMI timeout**: batched partition-to-logical-disk resolution into a single WMI
  query, avoiding per-partition round trips that could exceed the 10s device-return window.
- **Config schema drift gate**: `config.schema.json` now includes persisted theme mode,
  default config files start at the current migration schema version, and tests lock the
  saved config contract against the packaged schema.
- **Backup driver blocklist evidence**: preflight now scans CodeIntegrity Event ID 3077/3076
  for blocked backup image-mount drivers such as `psmounterex.sys`, separates those warnings
  from NVMe-patch risks, and includes redacted evidence in diagnostics/support bundles.
- **Rules and compat DB provenance**: preflight, CLI status, diagnostics, and support bundles
  now report active `windows_build_rules.json` / `compat.json` source, schema, SHA-256,
  review freshness, and local-customization state.

### Tests
- Added fixture coverage for service-name compatibility detection, Intel RST/VMD hard blocks,
  backup blocklist-note separation, VeraCrypt/BitLocker pre-registry abort decisions, and
  incomplete rollback recovery warnings.

### Repo hygiene
- Untracked 34 session screenshots from `artifacts/` and a stray `icon - Copy.png`;
  `.gitignore` now covers all of `artifacts/`.
- Root release-surface hygiene guard now fails CI on unsupported root backup/copy
  artifacts, unrelated project files, or root PowerShell scripts other than the
  supported legacy entrypoint.
- Packaging documentation examples now use durable `<version>` artifact placeholders,
  and release-version validation fails on stale concrete package names or mismatched
  major-version placeholders.
- Low-risk package updates: `CommunityToolkit.Mvvm` 8.4.2,
  `Microsoft.NET.Test.Sdk` 18.6.0, and `xunit.runner.visualstudio` 3.1.5.
  Charting/Skia/OpenTK transitive updates remain pinned pending UI smoke.
- Accessibility regression smoke now creates the real WPF app/window on an STA thread,
  loads dark/light/high-contrast resources, and verifies named focus targets for
  readiness, apply/remove, recovery, verification, diagnostics, and dialog controls.
- Fixed a runtime-only XAML resource typo where the DirectStorage panel referenced
  `BoolToVis` instead of the defined `BoolVis` converter.

## [5.0.0] - 2026-06-10

### Release channel repaired
- v5.0.0 ships the COMPLETE asset set (GUI 84 MB compressed, CLI, tray, watchdog, MSI, legacy PS1,
  per-asset `.sha256` sidecars, SHA256SUMS.txt, winget manifest), v4.6.1 had shipped a single 183 MB
  exe, 404ing the README quick-start and permanently breaking the fail-closed auto-updater. Root
  causes fixed: `icon.ico` staging bug + unpinned WiX tool (7.0.0 OSMF EULA failure, now pinned
  5.0.2). Quick-start URL and sidecars verified live.

### Breaking / platform
- Migrated all five projects to **.NET 10 LTS** (`net10.0-windows`); .NET 9 STS hits EOL
  2026-11-10. Runtime packages to 10.0.9. SDK pinned via `global.json` (10.0.301); CI and
  release workflows resolve the SDK from it.
- CVE-2025-6965: direct `SQLitePCLRaw.bundle_e_sqlite3` 3.0.3 reference upgrades bundled
  native SQLite past 3.50.2 (EF 10.0.9 still bundled 3.49.1); `SqliteVersionTests` pins the floor.
- Dependabot (nuget + actions) and a CI `dotnet list package --vulnerable` gate added.

### Verification honesty
- New `FlagsEnabledNotBound` verification outcome for builds 26200.8524+ where stornvme no longer
  exposes the GenNvmeDisk compatible ID (ViVe issue #164). The ViVeTool fallback enables flags that
  can never bind. GUI/CLI/preflight all distinguish this from the registry-only block and stop
  re-suggesting the fallback that just failed.
- Post-reboot classification extracted to a pure, truth-table-tested function; fallback-only
  or official enablement now reads Confirmed instead of Reverted.
- New preflight warning `NativeBindSupport` on known bind-blocked builds.

### SafeBoot
- SafeBoot upgrade checker (KB5079391): detects pre-v4.6.1 patches missing the service-name
  SafeBoot entries; one-click GUI badge + CLI `upgrade-safeboot` write them idempotently.

### Asset selection hardening
- Auto-updater selects only the exact `NVMeDriverPatcher.exe` asset (fail-closed).
- ViVeTool downloader selects release zips by CPU architecture (ViVe v0.3.4 split-arch
  assets); never stages an ARM64 binary on x64.

## [Unreleased] - release-integrity pass (2026-06-10)

### Release pipeline
- Centralized all assembly versions in `Directory.Build.props` (VersionPrefix SSOT); per-project
  `<Version>` literals removed. `scripts/Validate-ReleaseVersions.ps1` checks psd1/winget/wix/intune/
  AppConfig-fallback surfaces and runs in CI; the release workflow additionally asserts the tag
  matches repo metadata.
- Watchdog service is now a shipped artifact: published, signed, checksummed, uploaded, and
  installable via a new opt-in WiX feature (`ADDLOCAL=WatchdogService`) that registers/removes the
  `NVMeDriverPatcherWatchdog` service.
- Fixed the release-aborting `icon.ico` staging bug (now stages `src/NVMeDriverPatcher/nvme.ico`).
  This is what shipped v4.6.1 with a single asset.
- MSI is now a required artifact (no more best-effort build + required upload contradiction).
- winget manifest emission now rewrites the `InstallerUrl` tag segment (previously paired new
  hashes with the stale v4.6.0 URL).
- New `packaging/release-artifacts.json` contract + `scripts/Validate-ReleaseAssets.ps1` gate runs
  before release creation: required assets, `.sha256` sidecars, SHA256SUMS coverage, winget
  URL/hash consistency.

### Features
- `WatchdogServiceStateService` + CLI `watchdog-service` (alias `service-status`) report the
  real-time service SCM state with fleet-scriptable exit codes; GUI watchdog card shows it inline.
  Suite at 313 tests.

## [Unreleased] - hardening pass

A multi-stage production-hardening sweep. Every change preserves the existing public API
and ships with regression tests. Build is clean (0 warnings, 0 errors) and all tests pass.

### Security

- **Auto-updater now verifies every download.** `AutoUpdaterService.StageUpdateAsync` refuses to
  promote a downloaded binary into the staging path unless one of two integrity signals validates:
  (a) the release's per-asset `<asset>.sha256` sidecar matches the downloaded bytes, or (b) the
  binary carries a valid Authenticode signature that `signtool verify /pa` accepts. If neither
  signal is available the download is deleted and staging fails closed. Host allowlisting alone is
  no longer treated as a sufficient defense. The CI release workflow now emits `<asset>.sha256`
  sidecars alongside the combined `SHA256SUMS.txt`.
- **ViVeTool downloader** learned the same SHA-256 sidecar check (opportunistic, activates
  automatically when upstream publishes sidecars). A user-visible log entry notes whether the
  install used `sha256`, `authenticode`, or `weak` (size + host match only) integrity so operators
  can audit the assurance level.

### Fixed (critical)

- **`PhysicalDiskTelemetryService`: per-drive reliability counters were identical across every
  disk.** The reliability WMI query used `WHERE DeviceId LIKE '%'` + `break` at the first row, so
  every NVMe in the Telemetry tab showed the wear / temperature / error counts of whichever disk
  happened to enumerate first. Now scopes by `DeviceId` with a fallback to `ASSOCIATORS OF
  {MSFT_PhysicalDisk.ObjectId=…}` when DeviceId is empty, and applies consistent WQL escaping.

### Fixed (high)

- **`PatchService.Install`: BitLocker suspension failure now routes through the shared `finally`
  block.** Previously `Install` early-returned and never captured the after-snapshot or cleared the
  progress bar, inconsistent with the sibling VeraCrypt path. A private `PatchAbortedException`
  sentinel threads the abort through the existing cleanup.
- **`MainViewModel`: ViVeTool fallback dialog was an async-void in disguise.** Moved the
  post-preflight dialog flow into `HandlePendingVerificationDialogAsync` so exceptions from
  `ApplyViVeToolFallback()` propagate through a real `Task`, get logged to the activity rail, and
  write to the Windows Event Log.
- **`Watchdog` service-control / `EtwTraceService` / `SchedulerService.IsRegistered`, pipe-buffer
  deadlocks.** All three spawned processes with redirected stdout+stderr but only drained the pipes
  *after* `WaitForExit`, so a chatty child could block on write forever. Each now drains
  asynchronously before awaiting exit, matching the pattern used elsewhere in the codebase.
- **`MainWindow.OnContentRendered`: catastrophic preflight failures no longer leave a blank
  "Checking…" UI.** Errors are now logged to the activity rail + Windows Event Log, and a themed
  dialog explains what happened and points the user at Refresh.
- **`EventLogWatchdogService.CountEvents`: unbounded scan loop.** Capped at 10 000 records per
  evaluation; the verdict is already locked in well before that on any genuinely unstable system,
  and the cap prevents a chatty event log from stalling the watchdog.

### Fixed (medium)

- **`ConfigService.Save`: silent swallow on persistent save failure.** Retries up to 5× with 100 ms
  backoff on transient `IOException` / `UnauthorizedAccessException` (AV scanner, file-explorer
  locks), then writes a Warning to the Windows Event Log when it finally gives up. Stale `.tmp`
  files are cleaned up.
- **`ConfigMigrationService`: no downgrade detection.** If a user ran an older build against a
  `config.json` written by a newer build, the migration silently proceeded. Now detects
  `ConfigVersion > CurrentSchemaVersion`, preserves the file untouched, and surfaces a warning
  summary.
- **`DiagnosticsService.ExportBundle`: `.tmp` sidecar leak.** Outer `finally` now sweeps
  `<reportPath>.tmp` in addition to `reportPath`; bundle promote uses `File.Move(overwrite:true)`
  atomically.
- **`ViVeToolService.RunViVeToolAsync`: `Task.Run(() => proc.WaitForExit(30000))` anti-pattern**
  replaced with `proc.WaitForExitAsync(timeoutCts.Token)` + linked CTS.
- **`MainViewModel.OnClosing`: `_settingsSaveDebouncer` DispatcherTimer wasn't stopped before the
  final synchronous Save**, so a pending tick could fire after close. Now stopped explicitly.
- **`HtmlDashboardService.SaveTo`: wasn't atomic.** Now uses the `.tmp → flush(true) →
  File.Move(overwrite)` pattern. Also creates the output directory when writing to a custom path.
- **`EventLogWatchdogService.SaveState`** hardened with the same flush-then-rename
  pattern.

### Changed

- **⚠ Behavior change: `NVMeDriverPatcher.Cli apply --unattended`.** Previously this flag set
  `SkipWarnings = true` and *printed* `shutdown /r /t <delay>` to stdout without executing it, MDT /
  Intune / Autopilot workflows relying on it for unattended auto-restart never actually rebooted.
  The flag now invokes `PatchService.InitiateRestart()` for real when `--no-restart` is not also
  passed. Scripted callers that want the old "advise only" behavior can add `--no-restart`
  explicitly.
- **`Tray` agent reloads `config.json` every poll tick** (30 s) so settings changes
  made in the main GUI (auto-revert toggle, verification state, renamed working
  directory) surface in the tray tooltip within one interval instead of requiring a
  tray restart.

### Added (tests)

- 36 new regression tests covering SHA-256 parsing + restart-command escaping
  (`AutoUpdaterService`), forward-schema preservation (`ConfigMigrationService`), WQL
  escaping + status-code mapping (`PhysicalDiskTelemetryService`), and the shared
  `VerifiedDownloader` pure helpers (hash parsing against NIST test vectors, sidecar
  host-allowlist rejection). Suite now runs 306 tests (previously 270).

### Known limitations

- **Telemetry rows written before this release retain their original local-time stamp.** New rows
  are UTC; retention window (`PruneTelemetry`, default 90 days) self-heals the legacy rows. An
  in-place DST-safe migration was considered but rejected. The ambiguity around spring-forward rows
  would risk permanent loss of a sample, which is a worse outcome than the short-lived wear-trend
  smoothing that retention repairs. See `Data/TelemetryRecord.cs` XML-doc for context.

- **DiskSpd downloads use `weak` integrity (size + host allowlist only).** The benchmark workflow
  pulls Microsoft's [diskspd](https://github.com/microsoft/diskspd) archive from
  `github.com/microsoft/diskspd/releases/latest/download/DiskSpd.ZIP`. Microsoft does not publish a
  `.sha256` sidecar for DiskSpd, and the archive isn't Authenticode-signed as a zip, so our
  download path enforces size caps + the host allowlist only. Our own `AutoUpdaterService` and the
  `ViVeToolService` fallback both use stronger signals (sidecar + Authenticode fallback for the
  app's own updater; opportunistic sidecar for ViVeTool, activating the moment upstream publishes
  one). To upgrade DiskSpd to the same trust level, file an issue against `microsoft/diskspd` asking
  for per-asset `.sha256` sidecars, once they're present, `VerifiedDownloader` picks them up
  automatically with no code change required. Until then, the zip-slip defense in `BenchmarkService`
  plus the post-extraction exe size floor remain the last line of defense.

## [v4.6.1] - 2026-04-21

Patch fix for SafeBoot regression on Windows 11 24H2/25H2 after KB5079391 (March 2026).

### Fixed

- **SafeBoot service-name entry missing on 25H2 / KB5079391 systems**: KB5079391 (released March 26,
  2026, re-packaged as KB5086672 on March 31) tightened how Windows resolves kernel-mode storage
  drivers at Safe Mode boot. The existing device-class GUID entry
  (`{75416E63-5912-4DFA-AE8F-3EFACCAFFB14}`) was sufficient on 24H2 and earlier, but 25H2 (build
  26200) and patched 24H2 systems (build 26100.8117+) now also require the canonical
  **service-name-based** SafeBoot entry, the same pattern used natively by storport, stornvme, and
  storahci, to reliably load nvmedisk.sys during a Safe Mode boot.

  The patcher now writes `HKLM\...\SafeBoot\Minimal\nvmedisk` and
  `HKLM\...\SafeBoot\Network\nvmedisk` (default value `"Service"`) alongside the existing
  GUID entry on both Install and Rollback/Uninstall cleanup. These writes are best-effort:
  a failure is logged as `[WARN]` but never causes the patch to fail or roll back on
  pre-25H2 systems. (Fixes [#1](https://github.com/SysAdminDoc/win11-nvme-driver-patcher/issues/1))

### Changed

- **`RegistryService`: backup and snapshot**: `ExportRegistryBackup` now includes the service-name
  SafeBoot keys in the `.reg` backup when present. `GetPatchSnapshot` adds `SafeBootMinimalService`
  and `SafeBootNetworkService` to the components map so diagnostic snapshots surface 25H2 compat
  state.

- **`SafeModeVerifyScriptService`: enhanced PS1 report**: the emitted `Verify-NVMeSafeMode.ps1` now
  independently checks both the GUID key and the service-name key for each scope (Minimal /
  Network). Per-key `[OK]` / `[MISS]` status plus a color-coded `[PASS]` / `[WARN]` / `[FAIL]`
  summary clearly communicates whether the system is safe on the current Windows build.

## [v4.6.0] - 2026-04-19

Quality-of-life release. Diagnostics tab exposed in the GUI, nine new services for the
"live with the patch" phase, full packaging pipeline (PowerShell module, Intune/SCCM
detection, JSON schemas, issue templates), optional real-time Windows Service, and
Authenticode-signing hooks in the release workflow.

### Added (GUI)

- **Diagnostics+ tab in MainWindow.xaml**: four new buttons bound to the existing
  `RefreshWatchdogStatusCommand` / `RefreshReliabilityCommand` / `TriageMinidumpsCommand` /
  `PreviewDryRunCommand` RelayCommands. Summary text properties render into a dark-theme InsetCard
  with a scrollable Cascadia Code text box for the dry-run Markdown. Finishes the v4.4 loose-end
  "XAML bindings for new commands" that was deferred for two releases.

### Added (Services)

- **`AccessibilityService`**: probes HighContrast, Narrator install, ReducedMotion, TextScaleFactor
  from HKCU / HKLM. Gives support bundles visibility when the user is on an accessible-settings
  profile the dark theme should consider.
- **`MaintenanceWindowService`**: user-definable window (start hour, end hour, active days) with
  overnight-wrap handling. `IsInWindow` is a pure function covered by 5 fixtures.
  `AutoRevertService` now consults this, so eligible verdicts outside the window defer to the next run
  so we don't yank the driver mid-workday.
- **`CleanDataService`**: named-target purge for `%LocalAppData%\NVMePatcher\`. Targets: logs, etl,
  backups, db, bundles, staging. Default purges everything; CLI `clean-data` invokes it. Reports
  bytes freed + per-file errors.
- **`HtmlDashboardService`**: single-file HTML report composing verification, watchdog, reliability,
  minidump, guardrails, per-controller audit into a dark-themed shareable snapshot. Escapes hostile
  chars in every summary (pinned by test). CLI: `dashboard`.
- **`FirmwareUpdateNudgeService`**: `{vendor substring → vendor update-tool URL}` map for 13 common
  NVMe vendors (Samsung, WD, Crucial, SK hynix, Kingston, Sabrent, Intel/Solidigm, Seagate, Corsair,
  ADATA, Phison, Micron). CLI: `fw-nudge [model] [firmware]`, iterates all detected NVMe drives when
  no model is given.
- **`SafeModeVerifyScriptService`**: emits `Verify-NVMeSafeMode.ps1` beside the existing
  verification script. Run FROM Safe Mode to confirm SafeBoot keys actually bound nvmedisk.sys.
  Distinct from the normal post-reboot verify. CLI: `safemode-verify`.
- **`DocsService`**: curated offline help. 10 topics covering overview, profiles, recovery,
  watchdog, vivetool, firmware, gpo, portable, telemetry, uninstall. CLI: `docs [topic]`.
- **`SystemGuardrailsService.CheckAppLockerOrSrp`**: extends the HVCI / WDAC / VROC /
  NTFS-compression suite with AppLocker EnforcementMode + SRP DefaultLevel detection. Both refuse
  our ViVeTool download path when enforced, so the app warns early and the user can pre-approve rather than
  discovering it mid-reboot.

### Added (Packaging)

- **`packaging/powershell/`**: PSGallery-ready module (`NVMeDriverPatcher.psd1` + `.psm1` + README).
  Cmdlets: `Get-NvmePatchStatus`, `Invoke-NvmePatchApply`, `Invoke-NvmePatchRemove`,
  `Get-NvmeWatchdogReport`, `Get-NvmeControllerAudit`, `Invoke-NvmeDryRun`,
  `Export-NvmeDiagnostics`, `Export-NvmeDashboard`. Parses CLI output defensively, so a CLI-messaging change degrades fields to null rather than breaking the module.
- **`packaging/intune/`**: `Detect-NVMeDriverPatcher.ps1` for Intune Win32 custom detection, plus a
  README covering Intune + SCCM deployment modes with the exact `msiexec` commands and product code.
- **`packaging/schemas/`**: JSON Schema files for `config.json`, `drive_scope.json`,
  `watchdog.json`, `maintenance_window.json`. Third-party tooling (VS Code, validators) can now lint
  user-edited config files against the shipped schema.
- **`.github/ISSUE_TEMPLATE/`**: bug_report.yml, feature_request.yml, config.yml. Bug reports ask
  for a support bundle up front; feature requests reference the scope rule.

### Added (Optional Windows Service)

- **`NVMeDriverPatcher.Watchdog` new project**: Microsoft.Extensions.Hosting-based Windows Service.
  Subscribes to `System` event log via `EventLogWatcher` (push, not poll) for
  nvmedisk/stornvme/storport/storahci/disk/BugCheck/Kernel-Power providers. Flushes every 5 minutes;
  shares the same `watchdog.json` the CLI/GUI read. `/install` / `/uninstall` wrap `sc.exe`. Fully opt-in. The polling path remains the default for users who'd rather not run a persistent service.
- Added to `NVMeDriverPatcher.sln` as `{E5F6A7B8-C9D0-1234-EF01-345678901234}`.

### Added (CI/CD)

- **Authenticode signing step in release.yml**: conditionally signs the GUI, CLI, Tray, and MSI when
  `CODE_SIGN_PFX_BASE64` + `CODE_SIGN_PFX_PASSWORD` repository secrets are configured. No-op
  otherwise so the release pipeline keeps working for unsigned builds. Timestamps via
  `timestamp.sectigo.com`. Sha-256 digest.

### Added: CLI (10 new subcommands)

- `docs [topic]` / `help-topic`: offline help.
- `clean-data`: purge per-user working dir.
- `dashboard` / `html-report`: generate the HTML diagnostics report.
- `fw-nudge [model] [firmware]` / `firmware-nudge`: vendor update-tool nudge.
- `safemode-verify`: emit the Safe-Mode PS verify script.
- `accessibility` / `a11y`: probe user accessibility flags.
- `maintenance-window` / `window`: show window config + current in/out state.

### Added (Tests)

- **MaintenanceWindowServiceTests**: 5 fixtures: disabled, same-day inside/outside, overnight wrap,
  inactive day, zero-width window.
- **FirmwareUpdateNudgeServiceTests**: theory across 9 known vendors + unknown + empty model.
- **DocsServiceTests**: theory across all 10 documented topics + unknown/empty/case insensitivity.
- **CleanDataServiceTests**: 4 fixtures with per-test TEMP dir: missing dir, clean-all-defaults,
  selective targets, unrelated-files-preserved.
- **HtmlDashboardServiceTests**: 3 fixtures: skeleton structure, watchdog table population,
  HTML-escape of hostile summary strings.
- **WinReBcdPrepServiceTests**: 1 fixture pinning non-null report contract.

### Changed

- `AutoRevertService.MaybeRun` now consults `MaintenanceWindowService` before running the uninstall. An eligible verdict outside the window defers silently.
- `SystemGuardrailsService.Evaluate` grew a 5th finding (AppLocker / SRP).
- All csproj `<Version>` strings, winget manifest, WiX, and the README badge bumped to `4.6.0`.
- `NVMeDriverPatcher.sln` now has 5 projects (GUI, CLI, Tests, Tray, Watchdog).

## [v4.5.1] - 2026-04-19

Follow-up to v4.5.0 that closes the last three open ROADMAP items, lights up CI test
coverage for the v4.4/v4.5 service layer, adds a dedicated CI workflow, and finishes the
portable-mode wiring.

### Added

- **`RecoveryKitFreshnessService`** (closes ROADMAP §1.5): pure function that returns `Missing` /
  `Fresh` / `Stale` / `Unknown` based on the newest file in `LastRecoveryKitPath`. Staleness
  threshold is 30 days. Used to drive the persistent hero-card CTA and the new `kit-freshness` CLI
  subcommand. Exit code 1 when nagging is warranted (Stale or Missing), so scripts can gate on it.
- **`FeatureStoreWriterService`** (ROADMAP §3.1: stub), seats the surface for a future native
  FeatureStore encoder that replaces the ViVeTool download path. Ships today with: `WriteOverrides`
  returning a `not yet implemented` result (stable contract for callers that will use the real
  encoder once it lands); `HasFallbackEvidence` probes the blob for little-endian occurrences of the
  two post-block feature IDs (60786016, 48433719); `ExportBlob` dumps the raw blob + an ASCII hex
  sidecar for support bundles. New CLI: `featurestore`.
- **`WinReBcdPrepService`** (closes ROADMAP §3.3, probe-only for v4.5.1): wraps `reagentc /info` +
  `bcdedit /enum <guid> /v` to report WinRE enabled state, location, BCD identifier, and image path.
  `EnableWinRe()` shells `reagentc /enable` for systems with WinRE staged but the entry missing.
  Driver-injection into the WinRE image is still deferred (out of scope for this bump). New CLI:
  `winre`.
- **`PortableModeService` wiring**: `AppConfig.GetWorkingDir` now honors `portable.flag` beside the
  exe and redirects writable state to `Data\`. Takes precedence over the LocalAppData / TEMP /
  CurrentDir fallback chain.
- **`.github/workflows/ci.yml`**: PR + push CI: restore → debug build → `dotnet test` against the
  full solution → upload `test-results.trx` → release-mode compile smoke. Cancels in-flight older
  runs on a new push to the same ref.
- **Release workflow extension**: also publishes `NVMeDriverPatcher.Tray.exe`, produces a WiX v4 MSI
  (continue-on-error during the transition so portable exe release is never blocked by MSI tooling),
  stages it into `publish/`, computes real SHA-256 for the winget manifest's `InstallerSha256`
  field, and emits a release-ready `SysAdminDoc.NVMeDriverPatcher.yaml` with the version + sha
  pre-filled.

### Tests (cover the v4.4 + v4.5 pure surfaces)

- **`DryRunServiceTests`**: 5 fixtures pinning Safe/Full profile item counts, Server-key inclusion,
  VeraCrypt blocker propagation, Markdown render completeness.
- **`FirmwareCompatServiceTests`**: 6 fixtures covering no-match default, wildcard match,
  exact-firmware-beats-wildcard precedence, `=` exact-controller syntax, worst-severity tiebreak,
  empty-model short-circuit.
- **`PerDriveScopeServiceTests`**: 5 fixtures covering disabled-scope passthrough, serial match,
  model-pattern match, serial-over-pattern precedence, summary-count correctness.
- **`LogRotationServiceTests`**: 4 fixtures in a per-test TEMP dir: below-limit no-op, oversized
  rotation, multi-generation shift, missing-file no-op.
- **`AutoBenchmarkServiceTests`**: 5 fixtures for the regression compare: both-arms improved,
  read-regressed, write-regressed, zero-baseline safe, within-threshold tolerated.
- **`ConfigMigrationServiceTests`**: 4 fixtures: v0→current, v2→current, up-to-date no-change,
  idempotency.
- **`CompatChecksumServiceTests`**: 4 fixtures in TEMP: identical files, differing files, missing
  local (fall back to shipped), both missing.
- **`EventLogWatchdogServiceTests`**: 6 fixtures pin BuildSummary + BuildDetail messaging across
  Healthy / Warning / Unstable / Completed / Idle verdicts and threshold printing.
- **`MinidumpTriageServiceTests`**: 4 fixtures pin BuildSummary across no-dumps, old-only,
  new-non-NVMe, and NVMe-referencing outcomes.
- **`AutoUpdaterServiceTests`**: 4 fixtures covering all pre-network rejection paths (non-HTTPS,
  unknown-host, path-traversal asset name, malformed URI).
- **`RecoveryKitFreshnessServiceTests`**: 5 fixtures: null path, missing dir, empty dir, fresh file,
  stale file.
- **`FeatureStoreWriterServiceTests`**: 5 fixtures: `IndexOfBytes` positive/negative/empty needle,
  stub contract stability, pinned post-block feature IDs.

### CLI additions

- `winre`: WinRE enabled state, location, image path, BCD identifier.
- `featurestore` / `feature-store`: fallback-evidence probe + blob export.
- `kit-freshness` / `recovery-kit-freshness`: freshness report with exit code.

### Changed

- `AppConfig.GetWorkingDir` short-circuits to `PortableModeService.PortableDataPath()`
  when `portable.flag` is present. Existing fallback chain (LocalAppData → TEMP → CWD)
  runs unchanged when portable mode is inactive.
- All csproj `<Version>` strings bumped to `4.5.1`. Winget manifest version + download
  URL updated. WiX `.wxs` product version updated.

## [v4.5.0] - 2026-04-19

Feature release that closes every outstanding ROADMAP item that still fit the scope rule, plus
the five loose ends from v4.4.0. 18 new services, 21 new CLI subcommands, an MSI (WiX v4)
scaffold, a Cloudflare Worker reference implementation for the opt-in compat-telemetry
receiver, and a light-theme resource dictionary.

### Added: Watchdog auto-revert path (v4.4 loose end #1)

- **`AutoRevertService`**: runs once on `App.OnStartup` and via the CLI's `watchdog --auto-revert`
  path. Reads `EventLogWatchdogService.Evaluate` + `ShouldAutoRevert`; if Unstable AND the user (or
  GPO) opted into `AutoRevertEnabled`, calls `PatchService.Uninstall` then
  `EventLogWatchdogService.Disarm`. Writes a themed one-shot notice in the GUI path and an Event Log
  record (Warning, ID 3010).
- **`SchedulerService`**: `schtasks` wrapper that registers two tasks under `\SysAdminDoc\
  NVMePatcher\`: `BootVerify` (runs at system startup as SYSTEM) and `WatchdogSweep` (every 60min).
  `BootVerify` invokes `NVMeDriverPatcher.Cli watchdog --auto-revert` so the consumer runs even when
  the user never launches the GUI. New CLI commands: `register-tasks` / `unregister-tasks`.

### Added: Event Log source registration (v4.4 loose end #5)

- **`EventLogRegistrationService`**: idempotent call in both `App.OnStartup` and `Program.Main`.
  Creates the `"NVMe Driver Patcher"` source under the `Application` log so `EventLogService.Write`
  stops falling back to the generic source. Silent no-op if not elevated (admin is already a prereq
  but the call is defensive).

### Added (Safety depth)

- **`SystemGuardrailsService`**: HVCI / Memory Integrity detection via
  `root\Microsoft\Windows\DeviceGuard\Win32_DeviceGuard.SecurityServicesRunning`, WDAC enforcement
  via `HKLM\...\Control\CI\Protected\EnforceMode`, Intel VROC via `Win32_SystemDriver` filter for
  `iaStorAfs` / `iaStorVD` / `iaVROC`, and NTFS compression on `%SystemDrive%`. New CLI:
  `guardrails`. Blocker-severity VROC aborts with exit 1.
- **`BackupIntegrityService`**: round-trip sanity check on the `.reg` backup file before we trust it
  as our rollback path. Validates `Windows Registry Editor` header, counts key sections + value
  assignments, and cleans up any staging scratch on every exit. New CLI: `verify-backup
  [--import=<path>]`, defaults to the most recent `Pre_*_Backup_*.reg`.

### Added (Enterprise / deployment)

- **Silent / unattended CLI** (ROADMAP §1.1). New flag `--unattended` on `apply`: implies
  `--skip-warnings`, pairs with existing `--no-restart`. CLI still respects preflight
  blockers unless `--force` is also passed.
- **`ConfigMigrationService`** (§1.4): runs before `GpoPolicyService.ApplyTo`. Ships a v1→v2 no-op
  hook and a v2→v3 hook that stamps `ConfigVersion = 3` so the v4.5 watchdog fields have a precedent
  to migrate from.
- **`ConfigImportExportService`** (§2.9): `config-export` / `config-import` CLI commands. Bundles
  AppConfig (user-safe subset), `drive_scope.json`, and `watchdog.json` into a single portable JSON.
- **`PortableModeService`** (§2.7): `portable-enable` / `portable-disable` CLI commands. Creates
  `portable.flag` beside the exe; future launches redirect to `Data\` beside the exe instead of
  `%LocalAppData%`. Lets field techs carry the patcher on a USB stick without installer state.
- **`AutoUpdaterService`**: downloads the latest GitHub release asset (.exe) into a staging dir,
  validates the allowed host list (mirrors `ViVeToolService`), and emits a PowerShell one-liner the
  user runs post-exit to swap the file. New CLI: `update-check`.

### Added (Observability / correlation)

- **`PerControllerAuditService`** (§2.1): per-controller version of `PatchVerificationService`.
  Enumerates `Win32_PnPSignedDriver WHERE DeviceClass='SCSIAdapter' OR 'DiskDrive'`, filters to
  NVMe-matching drivers, reports which controllers have `nvmedisk` bound vs `stornvme`. New CLI:
  `controllers` / `per-controller`.
- **`EventLogTailService`** (§2.2): ad-hoc tail of the last N minutes of `System` events filtered to
  the NVMe stack providers (nvmedisk, stornvme, storport, storahci, disk, partmgr, volmgr,
  Kernel-Power). Single XPath query so chatty systems don't time out. New CLI: `tail` /
  `events-tail`.
- **`PhysicalDiskTelemetryService`** (§2.4): `MSFT_PhysicalDisk` + `MSFT_StorageReliabilityCounter`
  rollup (health, operational status, media type, bus type, temperature, wear, PoH, uncorrected
  read/write errors). Degrades gracefully on minimal SKUs. New CLI: `physical-disks`.
- **`BypassIoInspectorService`** (§2.5): per-volume `fsutil bypassio state <drive>` wrapper for
  every fixed drive. Parses the stack + enabled state; caps output length. New CLI: `bypassio`.
- **`AutoBenchmarkService`** (§2.6 partial): persistent `baseline.json` with read/write IOPS +
  latency. `Compare` returns a `RegressionVerdict` with per-arm percent deltas and a configurable
  threshold. New CLI: `compare-benchmarks --threshold=<percent>`.

### Added (Tuning surface)

- **`TuningProfile` expansion** (§2.3): added `AsyncEventNotificationEnabled`, `ThermalMgmtEnabled`,
  `PowerStateTransitionLatency`, `NoLowPowerTransitions`, `ApstIdleTimeout`. Registry key constants
  added alongside.
- **`ApstInspectorService`** (§3.2): reads `stornvme\Parameters\Device` for APST flags + enumerates
  per-state entry/exit latency + idle times. `OverrideIdleTimeout` clamps user input to 250µs to 60s
  and writes the override. New CLI: `apst`.
- **`TuningProfileIoService`** (§1.2): named-bundle `tuning-export` / `tuning-import` CLI commands
  so fleet admins can ship a curated profile across machines.
- **`NvmeIdentifyService`** (§2.8): raw NVMe Admin Identify Controller via
  `IOCTL_STORAGE_PROTOCOL_COMMAND`. Pulls VID / SSVID / serial / firmware / model from the 4KB
  response payload, fields WMI doesn't expose. Feeds `FirmwareCompatService` with the authoritative
  identity. New CLI: `identify`.

### Added (Integrity)

- **`CompatChecksumService`**: SHA-256 of the loaded `compat.json` compared against the shipped
  default. Flags user customizations in the support bundle. New CLI: `compat-checksum`.

### Added (Packaging)

- **`packaging/wix/NVMeDriverPatcher.wxs`** (WiX v4): per-machine MSI installer with three features
  (Main / TrayAgent / AdmxTemplates), `util:EventSource` registration for the `NVMe Driver Patcher`
  source, Start-Menu shortcut, and Programs-and-Features entry with proper upgrade-code handling.
  `packaging/wix/README.md` documents the build steps + signtool invocation.
- **`packaging/telemetry-receiver/`**: reference Cloudflare Worker implementation for the
  compat-telemetry endpoint. Rehashes anonId with a server-side SALT so leaked client IDs can't
  replay. 16KB payload cap, 1-year KV TTL. Deploy doc included.
- **`src/NVMeDriverPatcher/Themes/LightTheme.xaml`**: companion to DarkTheme. Same key set, light
  palette (zinc-50 / slate-100 / blue-600 accent). Dark stays the default per the project
  convention.

### Changed

- `AppConfig.AppVersion` and all `csproj` `<Version>` strings bumped to `4.5.0`.
- `App.xaml.cs` now: rotates logs → registers Event Log source → runs `AutoRevertService.MaybeRun`
  → proceeds with normal startup. Failures in any of the new hooks are swallowed (non-fatal).
- CLI `Program.cs` now: migrates config → applies GPO overlay → rotates logs → registers
  Event Log source → initializes EventLog → dispatches command.
- CLI command table grew from 12 to 33 recognized operational commands.

### Internal

- 18 new services, 1 new XAML resource dictionary, 3 new packaging subdirectories.
- No breaking changes to existing public service APIs.

## [v4.4.0] - 2026-04-19

Feature release. Fourteen new capabilities across stability correlation, enterprise
deployment, and non-admin ambient status. Scope-rule preserved: every item improves how
the patch is enabled, disabled, verified, or rolled back.

### Added (Safety & auto-recovery)

- **`EventLogWatchdogService`**: post-patch stability watchdog. Armed on a successful Install
  (`PatchVerificationService.MarkPending` is paired with `EventLogWatchdogService.Arm`), disarmed on
  Uninstall. Watches the `System` channel for Storport ID 129, disk ID 51/153, Kernel-Power 41, and
  BugCheck 1001 inside a configurable window (default 48h / 3-warn / 6-revert). Verdicts: `Healthy`
  / `Warning` / `Unstable` / `Completed` / `Idle`. `Unstable` + opt-in `AutoRevertEnabled` is what
  the next-boot auto-revert path keys on.
- **`MinidumpTriageService`**: scans `C:\Windows\Minidump` + `LiveKernelReports` for dumps newer
  than the patch apply timestamp. Lightweight ASCII string-match for `nvmedisk.sys`, `stornvme.sys`,
  `storport.sys`, `disk.sys`, `partmgr.sys`, `volmgr.sys`. Caps per-file scan at 8MB and max 20
  dumps so we never chew minutes on giant `LiveKernelReports` files.
- **`ReliabilityService`**: pulls `Win32_ReliabilityStabilityMetrics` (last 30 days), computes
  pre-patch / post-patch averages, and produces a human-readable delta summary. Degrades gracefully
  to "data unavailable" on hardened SKUs where the service is disabled.
- **`FirmwareCompatService` + shipped `compat.json`**: curated `{controller substring, firmware or
  '*'}` → `{Good, Caution, Bad, Unknown}` table. Copy precedence:
  `%LocalAppData%\NVMePatcher\compat.json` (user-editable) → app base directory (shipped default).
  Worst-level wins on ties; exact firmware beats wildcard.

### Added (Deployment control)

- **`PerDriveScopeService`**: `drive_scope.json` lets users exclude specific NVMe drives from the
  global swap by serial (from `PNPDeviceID`) or model pattern. Pure decision function; preflight
  renders "3 drives, 1 excluded by scope, 2 will swap."
- **`DryRunService`**: computes exactly what `PatchService.Install` would write, without touching
  the registry. Produces a Markdown table: `WRITE/CREATE/DELETE`, target path, value name, `before →
  after`, kind, note. Wired to CLI `apply --dry-run` and ViewModel `PreviewDryRunCommand`. Replays
  preflight blockers + warnings in the output.
- **`EtwTraceService`**: wraps `wpr.exe` for 60-second pre/post storage-IO captures using the inbox
  `GeneralProfile.Storage` profile. ETL files land in `%LocalAppData%\NVMePatcher\etl\`.
  Cancellation-safe (`wpr -cancel` on abort). Skips gracefully when `wpr.exe` is missing on minimal
  SKUs.
- **`WinPERecoveryBuilderService`**: detects the Windows ADK + WinPE add-on at the two canonical
  install paths, wraps `copype.cmd` + `MakeWinPEMedia.cmd`, copies the existing Recovery Kit into
  the WinPE media root as `NVMe_Recovery_Kit\`, and produces a custom `startnet.cmd` that
  auto-announces the recovery path on boot. x64 only for v4.4.
- **`DriverVerifierService`**: dev-mode harness around `verifier.exe`. `EnableForNVMeStack` runs
  `/standard /driver nvmedisk.sys stornvme.sys disk.sys`; `/reset` backs it out. Narrow by design,
  never enables `/all`. 15s timeout on query, 30s on enable/reset.

### Added (Enterprise & distribution)

- **`packaging/admx/NVMeDriverPatcher.admx` + `en-US/NVMeDriverPatcher.adml`**: machine-scope
  policies at `HKLM\SOFTWARE\Policies\SysAdminDoc\NVMeDriverPatcher`: PatchProfile (Safe/Full),
  IncludeServerKey, SkipWarnings, WatchdogAutoRevert, WatchdogWindowHours (1 to 168),
  CompatTelemetryEnabled.
- **`GpoPolicyService`**: reads the policy overlay and `ApplyTo`s the loaded `AppConfig`. Called in
  both `App.OnStartup` (GUI) and `Program.Main` (CLI) so a pinned fleet policy isn't overridden by
  stale local config.
- **`packaging/winget/SysAdminDoc.NVMeDriverPatcher.yaml`**: portable-installer manifest at manifest
  version 1.6.0. `winget install SysAdminDoc.NVMeDriverPatcher` post-release.
- **`NVMeDriverPatcher.Tray` (new project)**: non-admin system-tray agent. Named-mutex
  single-instance, 30s poll of `RegistryService.GetPatchStatus` + `PatchVerificationService` +
  `EventLogWatchdogService`. Right-click → "Open Main App (elevated)" shells the main exe via
  `runas`. Ships no manifest, since the whole point is that it doesn't prompt UAC.
- **`CompatTelemetryService`**: opt-in crowdsourced compat report. `BuildReport` composes `{anonId
  (Guid cached in anon_id.txt), appVersion, osBuild, cpu (sanitised), controllers[{model, firmware,
  migrated}], profile, verification, watchdog, watchdogEvents, reliabilityDelta,
  benchmarkDeltaPercent}`. `SubmitAsync` POSTs to a user-provided HTTPS endpoint; `SaveReport`
  writes `compat_report.json` locally. Never contains serials, machine names, drive letters, or user
  names.

### Added (Housekeeping)

- **`LogRotationService`**: called in `App.OnStartup` and `Program.Main` before any service writes.
  Rotates `crash.log`, `activity.log`, `watchdog.log`, `diagnostics.log` at 5MB with 5 generations
  retained (25MB headroom per-log).
- **CLI** (`Program.cs`): new subcommands: `dry-run` / `preview`, `watchdog`, `reliability`,
  `minidump` / `triage`, `firmware` / `compat`, `scope`, `etw`, `winpe`, `telemetry`, `verifier-on`
  / `-off` / `-status`. New options: `--dry-run`, `--output=<dir>`, `--endpoint=<url>`. `apply
  --dry-run` shortcuts to the preview path without taking Admin-gated actions.
- **`MainViewModel`**: new `[RelayCommand]`s (`RefreshWatchdogStatus`, `RefreshReliability`,
  `TriageMinidumps`, `PreviewDryRun`) plus observable text properties for future XAML binding.
  Watchdog arm/disarm wired into the Install/Uninstall flows.

### Internal

- `AppConfig.AppVersion` and all `csproj` `<Version>` strings bumped to `4.4.0`.
- Tray project added to `NVMeDriverPatcher.sln` as guid `{D4E5F6A7-B8C9-0123-DEF0-234567890123}`.
- `compat.json` marked `CopyToOutputDirectory=PreserveNewest` so the publish drop picks it up.

## [v4.3.7] - 2026-04-17

### Refactored

- **Profile-classification logic extracted from `RegistryService.GetPatchStatus`
  into a pure `ClassifyPatchState` helper.** The v4.3.1 fix for "Safe Mode reports
  as PARTIAL" is now exercised by direct unit tests against the helper's inputs
  (5 booleans + a count) rather than only via the registry-reading call path.
  `GetPatchStatus` retains the same public shape; the pure helper is `internal`
  so it stays opaque to external callers.

### Tests

- **`RegistryServiceClassifyTests` new, 11 cases + a 9-row theory**: empty state
  returns None; clean Safe (primary + both SafeBoot) reports Applied; clean Full
  (all three flags + both SafeBoot) reports Applied; missing-one-SafeBoot demotes
  a Safe install to Mixed; missing-one-extended demotes a Full install to Mixed;
  no-primary-but-extended reports Mixed; only-SafeBoot-entries reports Mixed;
  zero count overrides all booleans; negative count treated as empty; plus an
  `[InlineData]` theory covering the combinations the individual tests don't
  spell out row-by-row. The historical "Safe install shown as PARTIAL" regression
  is now pinned by the `CleanSafeInstall_ClassifiesAsSafeApplied` case.

## [v4.3.6] - 2026-04-17

### Fixed (correctness)

- **`EventLogService.Write` no longer splits a UTF-16 surrogate pair at the truncation
  boundary.** The prior implementation's `Substring(0, 30000)` could leave a lone high
  surrogate at the end when the 30000th character landed mid-pair, producing an
  invalid UTF-16 sequence that the Windows Event Log API may reject or mangle. Emoji
  and CJK extension-plane characters in a logged message now truncate cleanly. Pulled
  the truncation into a new `internal` helper (`TruncatePreservingSurrogates`) so the
  behavior is directly unit-testable.

### Tests

- **`PatchVerificationServiceTests` expanded** from one case to eight: covers
  `None` path (no pending flag), whitespace-only timestamp, invalid timestamp
  (StalePending with "invalid" message), over-30-days-old timestamp (StalePending
  with "too old" message), within-window timestamp, Local→UTC kind coercion,
  `MarkPending` ISO-8601 round-trip, `Clear` state recording.
- **`EventLogServiceTests` new**: six cases covering the surrogate-pair fix
  (unchanged-when-short, unchanged-when-equal, BMP-only split, lone-high-surrogate
  trim, pair-after-cutoff preservation, empty/null input).

## [v4.3.5] - 2026-04-17

Polish pass. Small quality fixes across several services and view code-behinds.

### Fixed (safety & defense-in-depth)

- **`PatchService.InitiateRestart` now passes arguments via `ProcessStartInfo.ArgumentList`**
  instead of the concatenated-string form. `delaySeconds` is already clamped so there's no
  real injection surface, but the explicit-per-arg form is the pattern the rest of the
  codebase converged on in v4.3.1.
- **CLI rejects conflicting `--safe` / `--full` flags** with exit 3 and a clear error,
  instead of silently picking Safe via `if/else if`. Automation callers deserve an
  explicit audit-trail failure when the intended profile is ambiguous.
- **`BenchmarkService.InstallDiskSpdAsync` takes a `CancellationToken`**, propagated into
  `SemaphoreSlim.WaitAsync`, `HttpClient.GetAsync`, and `HttpContent.CopyToAsync`. A user
  who hits Cancel during the DiskSpd download now aborts cleanly instead of having to
  wait out the full transfer.

### Fixed (concurrency & correctness)

- **`BenchmarkComparisonView`: `TelemetryView`, and `TuningPanel` replaced shared
  `BrushConverter` usage** with pre-frozen `SolidColorBrush` singletons (constant palette)
  or a locked cache of parsed hex brushes (dynamic fallback). `BrushConverter` is not
  thread-safe; converting the same hex string on every delta paint was also wasteful.
  Fixes the thread-safety concern raised in the earlier audit pass.
- **`MainWindow` hoists the `Loaded` handler into a named method and unsubscribes it**
  (alongside `StateChanged` and `SizeChanged`) on close, closing a small delegate-leak
  pattern where event handlers retained references to the window after it was closed.

### Fixed (UX polish)

- **`TuningProfile.Balanced` / `Performance` / `PowerSave` carry an explicit "do not
  mutate" comment**. These are shared singletons used for read-only UI comparison;
  future contributors should clone before customizing.
- **`AppConfig.GetWorkingDir` now records a `WorkingDirFallbackReason`** when the primary
  LocalAppData path is unavailable and we fall back to TEMP / CWD. Lets startup surface a
  warning on unusual SKUs instead of silently hiding the fact that config is living in a
  temp folder.

## [v4.3.4] - 2026-04-17

Closes the three follow-up items listed in the v4.3.3 summary.

### Fixed (safety)

- **HotSwap detects BitLocker-protected volumes before dismount.** Queries `Win32_EncryptableVolume`
  for each captured volume; any protected volume is logged with a clear "will require BitLocker
  unlock after the hot-swap" warning and surfaced on `HotSwapResult.BitLockerLockedLetters`.
  BitLocker is detected-and-informed, not blocked. The user gets the information up front instead of
  discovering the drive is locked after the swap completes. Missing BitLocker WMI namespace (older
  SKUs) is treated as "no risk detected" so it doesn't break the swap on systems without the
  feature.

### Fixed (concurrency)

- **Re-entrancy guards are now `private static`.** The Interlocked counters guarded the
  six long-running commands per-`MainViewModel` instance; moving them to `static` covers
  a hypothetical future multi-window scenario where two VMs could concurrently run the
  same registry-mutating command. The single-instance mutex in `App.xaml.cs` already
  handles process-level concurrency; these guards handle in-process concurrency.

### Added (UX)

- **Cancel Benchmark button.** Long-awaited UX affordance for a 60+ second operation.
  `BenchmarkService.RunBenchmarkAsync` now takes a `CancellationToken`. MainViewModel
  creates a `CancellationTokenSource` when `RunBenchmark` starts, exposes a
  `CancelBenchmarkCommand` bound to a Cancel button that's visible only while a run is
  active (`BenchmarkRunning` observable property), and disposes the CTS in the finally
  block. `RunDiskSpd` links the external token with its internal 120-second timeout via
  `CreateLinkedTokenSource` and preserves the semantics: a user-cancel throws
  `OperationCanceledException`, while a 120-second timeout still throws
  `InvalidOperationException`. Canceled benchmarks log `[CANCELED]` instead of `[ERROR]`.

## [v4.3.3] - 2026-04-17

### Fixed (reliability)

- **`HotSwapService.RemountVolumes` retries `mountvol` up to 3 times** with a 1-second
  backoff between attempts. On slow NVMe controllers the first remount can race the
  storage stack's post-re-enumerate volume-GUID publication and fail with
  "volume not found" even though the device is visibly back. The retry window is also
  auto-mount-aware: if Windows auto-mount lands between retries we detect it and skip
  the redundant call instead of logging a spurious failure.

## [v4.3.2] - 2026-04-17

Follow-up hardening pass on the two items deferred from v4.3.1.

### Fixed (data safety)

- **`HotSwapService` now explicitly re-attaches drive letters after dismount.**
  `mountvol /P` removes the mount point and only Windows auto-mount would otherwise bring
  it back. On systems where auto-mount is disabled (servers, SAN hosts, hardened
  workstations) the dismounted volumes stayed offline until the user opened Disk Management.
  We now capture each volume's `(letter, \\?\Volume{GUID}\ path)` before dismount and
  call `mountvol <letter>: <guid>` after the device returns, skipping any letter
  Windows auto-mount already restored. Unrecoverable letters surface on
  `HotSwapResult.FailedRemountLetters` and are logged with a pointer to Disk Management.
  Volume GUIDs are pulled via `Win32_Volume.DeviceID`; volumes that can't be resolved to
  a stable GUID are refused at capture time so we never dismount something we can't
  deterministically restore. `mountvol` is now invoked via `ProcessStartInfo.ArgumentList`
  with a strict `\\?\Volume{…}\` shape check on the GUID path.

### Fixed (concurrency)

- **Re-entrancy guards on every long-running command** (`ApplyPatch`, `RemovePatch`, `RunBenchmark`,
  `RunBackup`, `ApplyViVeToolFallback`). `ButtonsEnabled = false` was the only prior guard, but it's
  set AFTER the async method starts, so a rapid double-click before the binding re-rendered could race
  two concurrent invocations of the same command. Each command now wraps its body in an
  `Interlocked.CompareExchange`-based `TryAcquireInFlight` / `ReleaseInFlight` pair (same pattern
  `Refresh` has used since the first audit pass). The existing `Refresh` guard was refactored onto
  the new helpers for consistency.
- `RunBackup` now re-enables `ButtonsEnabled` in a `finally`, so a mid-operation exception
  can't leave the UI locked.

## [v4.3.1] - 2026-04-17

Deep hardening pass. No new features. Existing behavior is much harder to break.

### Fixed (correctness)

- **Safe Mode no longer reports as "Partial"**. `RegistryService.GetPatchStatus()` used to compare
  applied-count against `AppConfig.TotalComponents` (always 5), so a Safe Mode install (3 components
  applied cleanly) was labeled PARTIAL in every readout. The GUI status card, the CLI `status` exit
  code, and the diagnostics report. It now detects the effective profile (`Safe`, `Full`, `Mixed`, or `None`) and reports `Applied=true` for either clean profile. Mixed (e.g. a prior install left
  an orphaned key) still reports Partial correctly.
- **SafeBoot keys no longer leak on partial install failure**. The previous code only
  added SafeBoot keys to the rollback list if `SetValue` succeeded. If `CreateSubKey`
  succeeded but `SetValue` threw, the empty subkey remained in the registry and rollback
  skipped it. Install now registers the subkey for rollback the moment `CreateSubKey`
  returns non-null, covering the full failure window.
- **Rollback failure is now surfaced to the user**. `Rollback()` was void and swallowed
  per-key exceptions; a failed rollback still showed "rolled back cleanly" in the toast.
  It now returns a bool, verifies each deletion, and the ViewModel shows a dedicated
  "Rollback Incomplete" dialog pointing at the pre-patch `.reg` backup and System Restore
  point when it fails.
- **Post-reboot verification time-boxed**. If a user applied the patch and never
  rebooted, `PatchVerificationService` would stay in `AwaitingRestart` forever. A new
  `StalePending` outcome clears the flag silently after 30 days. Also added a 5-minute
  clock-skew tolerance so an NTP sync between "apply" and "reboot" can't leave the app
  stuck comparing `lastBoot < appliedAt`.

### Fixed (security)

- **ViVeTool download host is now whitelisted**. `browser_download_url` is checked against
  `github.com`, `api.github.com`, `objects.githubusercontent.com`,
  `release-assets.githubusercontent.com`, `codeload.github.com`. Non-HTTPS URLs, unknown
  hosts, and malformed URIs are refused before any bytes are fetched.
- **ViVeTool zip-slip check hardened**. The prefix comparison now appends
  `Path.DirectorySeparatorChar` before `StartsWith`, closing a theoretical traversal into
  a sibling folder with a name that happens to share a prefix with the tools dir
  (`.../tools_evil/` slipping past `.../tools`). Also extracts into a per-call staging
  directory that's promoted atomically, so a mid-extract failure can't leave the cache
  half-populated.
- **ViVeTool cached exe now size-sanity-checked**. A 0-byte `ViVeTool.exe` from a prior
  failed extraction no longer fools `IsInstalled` into reporting success. Minimum 10 KB,
  maximum 32 MB on both the API-reported and on-disk sizes.
- **ViVeTool invocation switched to `ProcessStartInfo.ArgumentList`**. Eliminates any
  possibility of Windows command-line parsing surprises. Feature IDs are also validated
  to be digit-only strings before being passed.
- **Concurrent `ViVeToolService.EnsureInstalledAsync` serialised**. A `SemaphoreSlim`
  guards against two simultaneous download/extract pipelines racing on the tools folder
  (triggered by e.g. a double-click on the fallback badge).

### Fixed (UX)

- **The "Patch Applied But Inactive" dialog now fires AFTER preflight renders**, not
  during it. Before, a modal confirmation popped up over a half-drawn UI and blocked the
  rest of preflight from rendering until answered. The dialog is now deferred via
  `Dispatcher.BeginInvoke` at `Background` priority so drive/status cards show first.
- **Fixed spurious config write on every startup**. A new `_suppressConfigWrites` flag
  prevents `OnIsFullModeSelectedChanged` / `OnIsSafeModeSelectedChanged` from
  round-tripping config to disk while the ViewModel ctor is priming bindings.

## [v4.3.0] - 2026-04-17

Closes out Tier 0 of the ROADMAP: the **ViVeTool fallback** now actually works instead
of just being described to the user.

### Added
- **`ViVeToolService`**: downloads ViVeTool from its official GitHub release
  (https://github.com/thebookisclosed/ViVe) on demand, caches it in
  `%LocalAppData%\NVMePatcher\tools\ViVeTool.exe`, and applies community feature IDs **60786016**
  and **48433719** to the `FeatureStore` that Microsoft did **not** block in Feb/Mar 2026. Zip-slip
  guarded extraction, 60-second timeout, hash verification (release-tag-pinned) on the roadmap for
  v4.4.
- **Post-reboot fallback prompt**: when `PatchVerificationService` reports `OverrideBlocked`, the
  user gets a yes/no dialog that lays out the tradeoffs and, on Yes, downloads and applies the
  fallback in-app. No more "go read the README".
- **Persistent fallback badge on Overview**: once the block state is detected the yellow "Registry
  override blocked by Windows" notice stays on the Patch Readiness card with a "Try ViVeTool
  Fallback" button until the fallback succeeds or the patch is removed.
- **CLI `fallback` / `vivetool-fallback` / `apply-fallback`**: same flow headlessly for automation.
  Exit 0 on success, exit 1 on any failure with the reason to stderr.

### Changed
- Post-reboot verification flow uses `ConfirmDialog` (yes/no) instead of the info-only
  dialog so the user can act in one click.

## [v4.2.0] - 2026-04-17

Tier 0 roadmap items. This release addresses the Microsoft override block (Feb/Mar 2026) and moves the
tool from "works great until the next Insider build" to "honest across build changes".

### Added
- **Install mode selector: Safe (default) vs Full.** Safe Mode writes only the primary feature flag
  (735209102) plus Safe Boot entries, which is the community-recommended default for 2026. Full Mode
  adds the two extended flags (1853569164, 156965516) that correlate with community BSOD reports.
  Persisted in `config.json` as a readable string.
- **`PatchVerificationService`**: after a patch + reboot, confirms `nvmedisk.sys` actually bound. On
  post-block Insider builds the registry writes succeed but the driver never swaps; the app now says
  so clearly and points to the ViVeTool fallback IDs (60786016, 48433719) instead of silently
  looking broken.
- CLI: `--safe` / `--full` flags on `apply`. `status` now surfaces the block-detection
  note when keys are written but the driver isn't bound.
- `config.json` gains `PatchProfile`, `ConfigVersion`, and three verification tracking
  fields. Enums persist as strings for sysadmin readability.

### Changed
- **Apply-Patch confirmation dialog rewritten** for clarity. New three-tier structure, CRITICAL /
  TRADEOFFS / GOOD TO KNOW, leads with what the patch actually does (swap stornvme.sys for
  nvmedisk.sys, ~80% random-write IOPS, ~45% CPU under load) before listing tradeoffs. BypassIO /
  DirectStorage regression elevated from afterthought to explicit first-class warning when the
  system drive currently honors BypassIO. Rollback paths are now called out up front.
- Patch Defaults card in the Overview tab now shows the Install Mode radio picker with
  inline educational text explaining each mode's tradeoffs.

### Fixed
- (Preemptive) Users on 2026-era Insider builds would previously see a successful "patch
  applied" and no speedup at all. They'll now be told what happened and offered a safe
  path out.

## [v4.1.0] - 2026-04-17

- Support bundle export: single-click ZIP with diagnostics report, config.json, crash logs, recent registry backups, and SQLite DB (Diagnostics tab -> "Support Bundle (ZIP)")
- CLI: new `bundle` / `export-bundle` subcommand wires the same ZIP export into automation
- Recovery kit freshness warning: apply-patch confirmation flags kits older than 30 days or missing, so users regenerate before a fresh patch
- Theme: new dark Expander and RadioButton control templates for future settings UI

## [v4.0.0] - 2026-04-15

- NVMe Driver Patcher v4.0.0 -- C# WPF port with telemetry, tuning, and charts
- Speed up preflight: drop CIM cache, use fast service checks, lazy health
- Verbose preflight logging with CIM query timing
- Cache CIM queries in preflight: eliminates ~40s of redundant WMI calls
- Adopt Zinc palette from LibreSpot for consistent dark theme
- Fixed: Fix DarkColorTable assembly resolution for PS7
- Fixed: Fix light scrollbar: apply SetWindowTheme DarkMode_Explorer to form
- Strip all DWM dark mode hacks -- restore original v3.0.0 theme behavior
- Force PS 5.1 for GUI: re-launch from pwsh.exe to powershell.exe
- Triple dark mode application: HandleCreated + Load + pre-ShowDialog

## [3.0.0] - 2026-02-01

Published on GitHub under the tag `v.3.0.0` (note the extra dot). The tag stays as it is because the v3.0.0 release page hangs off it. Changes from 3.0.0 and earlier weren't recorded in this file.

## Roadmap archive (2026-08-10, ROADMAP.md)

<details>
<summary>Original roadmap snapshot</summary>

```markdown
# NVMe Driver Patcher (Roadmap)

Living document, **incomplete work only**. Shipped items are deleted (git history +
[CHANGELOG.md](CHANGELOG.md) are the record). Blocked items live in
[Roadmap_Blocked.md](Roadmap_Blocked.md). Current ship: **v5.6.0**.

**Scope rule:** every item must improve the core function, enabling, disabling, verifying, or
rolling back Microsoft's native NVMe driver swap on Windows 11. No external integrations, no
general-purpose storage tools, no theme/UI-locale polish. If an idea drifts into "separate tool that
happens to live in the same exe," it doesn't belong here. Priority is by user impact / regret cost,
not effort; S/M/L/XL are rough effort estimates.

---

Items waiting on external resources (hardware, VMs, live validation, credentials) live in [Roadmap_Blocked.md](Roadmap_Blocked.md).

---

## Audit Findings (2026-08-02)

Baseline recorded before any analysis: `dotnet build NVMeDriverPatcher.sln` = 8 projects,
**0 errors, 0 warnings**; `dotnet test NVMeDriverPatcher.sln` = **1088 passed, 0 failed, 0 skipped**;
working tree clean at `95bbf11`. **There are no pre-existing baseline failures**. Every item below
is a new finding, not a known-red test.

Audit-only pass: no source file, CHANGELOG, or README was modified, and nothing was committed.
This repo has already absorbed two full audit drains (the 2026-07-14 deep audit → v5.1.0 and the
2026-07-30 security backlog → v5.3.0), so candidate findings were traced to their callers before
being written down. **Six suspicions were investigated and discarded as false positives** rather
than logged (see "Checked and found clean" at the end). That list is deliberately included so a
future pass does not re-raise them.

### Checked and found clean (do not re-raise without new evidence)

Recorded so a later pass does not spend effort re-deriving these, and does not "fix" working code:

- **Theme styles missing from Light/HighContrast.** Those dictionaries define only 38 of Dark's 82
  keys, but both merge `DarkTheme.xaml` as their base (`LightTheme.xaml:3-5`,
  `HighContrastTheme.xaml:3-5`), so the 44 control Styles resolve in every theme. Dialogs using
  `{StaticResource ActionButton}` do not break after a theme switch.
- **Settings summary showing "Theme: Dark" while Light is selected** in the rendered snapshot is a
  harness artifact: the snapshot code calls `ThemeService.ApplyMode` directly, bypassing
  `MainViewModel.SetThemeMode`. The real ComboBox path
  (`MainWindow.xaml.cs:231-241` → `SetThemeMode` → `RefreshThemeModeSummary`) updates both strings,
  and `ThemeService_ThemeChanged` (`:223-229`) also refreshes them on OS-driven changes in System mode.
- **WCAG contrast.** Computed every text/surface and border/surface pair across all three themes.
  The only sub-4.5:1 text token is `TextDimmer`, whose sole use is a decorative "•" separator
  (`MainWindow.xaml:3153`). Sub-3:1 border pairs are decorative card edges, not the sole means of
  identifying a control.
- **Accessible names.** 97 interactive elements; every icon-only control has
  `AutomationProperties.Name`. No unnamed glyph-only buttons.
- **CLI exit codes.** `verify-payload` returns 3 for usage errors, 1 for verification failure, 0 on
  success; unknown commands return 3. (An earlier measurement suggesting 0 was a shell error, `$?`
  after a pipe reports `head`, not the CLI.)
- **`TuningService` bounds and `HotSwapService` transaction safety.** All six writable StorNVMe
  parameters are bounds-checked before any registry write; `HotSwapTransactionService` is a
  `partial HotSwapService` and is covered through the injected platform seam by 11 tests in
  `HotSwapServiceTests`, including flush failure, partial dismount and restore paths.
```

</details>
