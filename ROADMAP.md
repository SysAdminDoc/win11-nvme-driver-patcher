# Roadmap — win11-nvme-driver-patcher

Actionable work only. Historical and completed roadmap material is archived in CHANGELOG.md. Work that is waiting on hardware, a VM, credentials or a release decision is not listed here.

## Audit Findings — 2026-08-10

Baseline at audit time: `dotnet build` clean (1 warning: xUnit2031 at `tests/NVMeDriverPatcher.Tests/ControlSetMirroringTests.cs:108`), 1166/1166 tests pass, `Validate-ReleaseVersions.ps1` / `Validate-DocumentationFacts.ps1` / `Validate-BuildRulesFreshness.ps1` all pass (rules stale in 21 days). No pre-existing failures.

### P2

### P3

### Unaudited — needs a pass

## Research-Driven Additions — 2026-08-11

Evidence and full reasoning in RESEARCH.md (2026-08-11 pass). No item here duplicates the
2026-08-10 audit findings above; where they touch the same file, the relationship is noted inline.

### P1


### P2

### P3

## Research-Driven Additions — 2026-10-06

Evidence and full reasoning are in RESEARCH.md (2026-10-06 pass). None of these repeats an item above; where one touches the same ground, the item says how they relate.

### P1

### P2

### P3

## Rig findings, 2026-12-07

Found by the owed BypassIO check on the patched 24H2 test install (26100.9550, nvmedisk bound).

### P3

- **Ask Windows for the BypassIO verdict instead of inferring it from the driver name.**
  Why: the per-volume verdict is a rule (on only when the volume sits on stornvme and storport allows it), so it can't tell full support from partial support, can't name the blocking driver, and will be wrong on any build where nvmedisk.sys gains BypassIO. On the rig, nvmedisk.inf sets `StorageSupportedFeatures=0x1` ("Support ByPass IO"), yet `fsutil bypassio state /v C:\` reports the storage driver as not BypassIO compatible and names `volmgr.sys`, while its header still says BypassIO "is currently supported" (the file-system filter level).
  Fix: open each volume root (and a sample file if a volume handle is refused) and send `FSCTL_MANAGE_BYPASS_IO` with `FS_BPIO_OP_QUERY`. Read `FS_BPIO_OUTPUT`: the out-flags (`FSBPIO_OUTFL_COMPATIBLE_STORAGE_DRIVER` among them), the failing driver's name and the reason. That data doesn't depend on the display language, so it can replace the rule and drop the fsutil call. Keep the rule only as the fallback when the query fails.
  Evidence: https://learn.microsoft.com/en-us/windows-hardware/drivers/ifs/bypassio ("Determining whether BypassIO is working"); https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/ntifs/ni-ntifs-fsctl_manage_bypass_io; `src/NVMeDriverPatcher.Core/Services/BypassIoInspectorService.cs` `EvaluateEnabled`.
  Touches: `BypassIoInspectorService`, `DriveService.GetBypassIOStatus`, `Interop/NativeMethods.cs`, the `bypassio` JSON envelope (add the blocking driver and full/partial), the BypassIO history table.
  Acceptance: on stornvme the query reports a compatible storage driver; on the patched rig it reports the same driver fsutil names; the CLI and GUI show full, partial or off with that driver; tests cover each out-flag combination through a fake seam.
  Complexity: M

- **Find the thread that keeps the xunit v3 test exe alive at exit.**
  Why: since the move to xunit v3 (`5a5bd05`), two of three runs of a 21-class subset ended with "Foreground threads were left running, forcing process exit" and the test exe then hung in exit for hours. vstest used to kill the v2 host, so it never showed before. The full run on 2026-12-07 (1,922 tests) exited cleanly, so it's intermittent.
  Fix: run the subset repeatedly under a watcher that takes a full dump with `createdump --full` as soon as that line appears and then kills the exe (dotnet-stack can't attach once exit has started). Open the dump and find who owns the foreground thread (likely a `Process` reader, a `Timer`, or a `Thread` a test starts without `IsBackground`), then fix that test or the product code it exercises.
  Evidence: `5a5bd05`; `tests/NVMeDriverPatcher.Tests/TestProcessRunner.cs` already uses `TestContext.Current.CancellationToken`, so the bounded-process helper isn't the cause.
  Touches: whichever test or service owns the thread.
  Acceptance: ten runs of the subset and three full runs end without the message and the exe exits within a minute of its summary.
  Complexity: M
