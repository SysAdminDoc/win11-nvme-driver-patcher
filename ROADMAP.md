# Roadmap — win11-nvme-driver-patcher

Actionable work only. Historical and completed roadmap material is archived in CHANGELOG.md. Work that is waiting on hardware, a VM, credentials or a release decision is not listed here.

## Code signing — 2026-12-03

### P1

- **Prove the deep signing of the MSI's DLLs.** `packaging/signpath/release.xml` now also signs the five project DLLs inside the MSI (the MSI installs launcher exes beside their code DLLs since the shared-runtime change). Paste it into the SignPath project's "Release files" artifact configuration, run `release-signed.yml` with the `test-signing` policy, download `release-files-test-signed` and finish it locally with `Build-ReleaseArtifacts.ps1 -SignedArtifactDir <folder> -AllowTestSigned`, which unpacks the MSI and fails if any of the project's own exes or DLLs inside it is unsigned.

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
