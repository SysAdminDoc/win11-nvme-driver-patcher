# WiX v4 MSI build

Produces a per-machine MSI installer for NVMe Driver Patcher with four features:

- **Main**: GUI exe, CLI exe, the shipped data files (`compat.json`, `windows_build_rules.json`, `feature_ids.json`), icon, Start Menu shortcut. The exes also carry built-in copies of those files, so a bare exe download still has them. All four apps run on one shared copy of the .NET runtime installed beside them, so nothing extra needs installing. That took the MSI from 212 MB in 5.6.0, when each app carried its own runtime, to 75 MB.
- **TrayAgent**: non-admin status tray (drops `NVMeDriverPatcher.Tray.exe`)
- **AdmxTemplates**: ADMX + ADML into the install dir. To activate the policies, install them into the local policy store with the CLI (no manual copy needed):

  ```powershell
  # Install local machine templates (ADMX -> PolicyDefinitions, ADML -> PolicyDefinitions\<lang>)
  NVMeDriverPatcher.Cli policy-install

  # Domain admins: target the Central Store instead
  NVMeDriverPatcher.Cli policy-install --central-store="\\contoso.com\SYSVOL\contoso.com\Policies\PolicyDefinitions"

  # Remove them again (rollback)
  NVMeDriverPatcher.Cli policy-uninstall
  ```

  `policy-install` copies the bundled `admx\` templates beside the exe; pass `--source=<dir>` to point at a different template set. Both commands need an elevated shell. Central Store deployment makes the templates available to every Group Policy editor in the domain; local install only affects the current machine.
- **WatchdogService**: opt-in (Level 2, NOT installed by default): drops `NVMeDriverPatcher.Watchdog.exe` and registers/starts the `NVMeDriverPatcherWatchdog` service as **NT AUTHORITY\LocalService** (least privilege, matching the wxs `ServiceInstall` Account); removed cleanly on uninstall. The installer UI has no feature tree, so pick it on the command line. A fresh install takes `msiexec /i NVMeDriverPatcher.msi ADDLOCAL=ALL` (naming only `WatchdogService` there would leave out the app itself), and an existing install adds it with `ADDLOCAL=WatchdogService`.

The MSI installs only under Program Files. There's no folder picker, and an `INSTALLFOLDER` on the command line has to be a folder inside Program Files or the install stops with a message saying so. The install folder gets an admin-only DACL, but that protects the files, not the path to them. Outside Program Files a standard user can usually rename a parent folder, move the real one aside and put their own programs at the same path, and the elevated app, the SYSTEM custom action and the watchdog service would run them. `scripts/Test-InstallFolderAcl.ps1` checks both halves on a real install.

The installer's license/info page and product-facing strings come from `packaging\wix\License.rtf` (no placeholder text, see issue #12) and the `packaging\wix\en-US.wxl` string contract.

## Prereqs

WiX is pinned in the repo tool manifest (`.config/dotnet-tools.json`, currently 5.0.2, because WiX 7.x
requires Open Source Maintenance Fee acceptance). Restore it and add the matching extensions:

```powershell
dotnet tool restore
dotnet wix extension add WixToolset.UI.wixext/5.0.2
dotnet wix extension add WixToolset.Util.wixext/5.0.2
```

## Build

Use the local release builder (`scripts/Build-ReleaseArtifacts.ps1`). It publishes the x64 and ARM64
portable exes, builds the MSI and writes the checksums in one pass:

```powershell
.\scripts\Build-ReleaseArtifacts.ps1
```

The MSI doesn't install the portable exes. Each portable exe carries its own copy of the .NET runtime, so
the builder publishes the four apps a second time, self-contained but not single-file, and merges them into
`publish\msi-input` with one shared runtime. A file two apps both ship has to be identical, with one
exception. The GUI and the Tray Agent run on the Windows Desktop runtime, which carries its own, newer copies
of six files the console apps also ship (`WindowsBase.dll`, `System.Drawing.dll`,
`Microsoft.VisualBasic.dll`, `System.CodeDom.dll` and the two `System.Diagnostics.EventLog` files). The .NET
SDK already picks those copies when it publishes the GUI alone, so the builder keeps them too. It prints
each choice and stops on any other difference. That code lives in `scripts\ReleaseBuild.Common.ps1`, which `scripts\Build-CiRelease.ps1`
(the GitHub runner half of a signed release) uses too.

To build only the MSI from a merged folder:

```powershell
Copy-Item src\NVMeDriverPatcher\nvme.ico publish\msi-input\icon.ico -Force
wix build -arch x64 packaging\wix\NVMeDriverPatcher.wxs `
  -d PublishDir="$(Resolve-Path publish\msi-input)" `
  -d ProjectRoot="$(Resolve-Path .)" `
  -loc packaging\wix\en-US.wxl `
  -bindpath packaging\wix `
  -ext WixToolset.UI.wixext `
  -ext WixToolset.Util.wixext `
  -out publish\NVMeDriverPatcher-<version>.msi
```

`-arch x64` matters. WiX builds an x86 package without it, and Windows then writes the HKLM values under
WOW6432Node, where the PowerShell module and the Intune detection script never look, and puts the files in
Program Files (x86). Releases through 5.6.0 shipped that way, so upgrading from one moves the install to
Program Files.

`scripts\Test-MsiSandbox.ps1 -MsiPath <msi> [-UpgradeFromMsiPath <older msi>]` installs the package in
Windows Sandbox, checks the files, the watchdog service, the CLI and the scheduled tasks, repairs it after
deleting a few files, uninstalls it and looks for leftovers. With `-UpgradeFromMsiPath` it installs the older
MSI first with its default features (5.1.0 through 5.7.0 roll back when asked for the watchdog service), checks
the upgrade keeps them and leaves a single product behind, then adds the service with `ADDLOCAL=WatchdogService`.
When the older MSI installed to Program Files (x86), it also checks that folder is gone after the upgrade.

## Signing

Releases are signed through SignPath Foundation. `.github/workflows/release-signed.yml` builds the eight
exes and the MSI on a GitHub runner, and one signing request (`packaging\signpath\release.xml`) signs them
along with the project's own exes and DLLs inside the MSI. The release is then finished locally from
those files:

```powershell
.\scripts\Build-ReleaseArtifacts.ps1 -SignedArtifactDir <folder with the nine signed files>
```

That checks every signature (SignPath Foundation's certificate), product name and version, including the
signed files inside the MSI, and then makes the checksums, the Intune, PowerShell and Chocolatey packages
and the signed update manifest from them. `-AllowTestSigned` runs the same steps on files signed with
SignPath's test certificate, as a rehearsal. Those files never ship.
