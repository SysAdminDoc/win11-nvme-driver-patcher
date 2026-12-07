# Build-ReleaseArtifacts.ps1
# Local release builder: publishes the installable x64 assets plus diagnostic/status-only
# win-arm64 portable assets, then writes contract-compatible SHA-256 sidecars.
[CmdletBinding()]
param(
    [string]$Version,
    [string]$Configuration = 'Release',
    [string]$RepoRoot,
    [switch]$NoClean,
    [switch]$SkipMsi,
    # Finish a release from the nine files a release-signed.yml run signed (the eight executables and
    # the MSI, as downloaded from its release-files-signed artifact) instead of publishing them here.
    [string]$SignedArtifactDir,
    # Rehearsal with SignPath's self-signed test certificate (release-files-test-signed): any signer
    # is accepted. A release never passes this.
    [switch]$AllowTestSigned
)

$ErrorActionPreference = 'Stop'
$repoRoot = if ($RepoRoot) { (Resolve-Path $RepoRoot).Path } else { (Resolve-Path (Join-Path $PSScriptRoot '..')).Path }
# The release checks, the publish matrix and the MSI steps are shared with Build-CiRelease.ps1.
. (Join-Path $PSScriptRoot 'ReleaseBuild.Common.ps1')
if ($SignedArtifactDir -and $SkipMsi) { throw '-SkipMsi does not apply to -SignedArtifactDir: a signed release always carries its MSI.' }
if ($AllowTestSigned -and -not $SignedArtifactDir) { throw '-AllowTestSigned only applies together with -SignedArtifactDir.' }

function Add-SignatureProblem {
    param(
        [Parameter(Mandatory)] [string]$Path,
        [Parameter(Mandatory)] [string]$Label,
        [Parameter(Mandatory)] [AllowEmptyCollection()] [System.Collections.Generic.List[string]]$Problems
    )

    $signature = Get-AuthenticodeSignature -LiteralPath $Path
    if ($AllowTestSigned) {
        # SignPath's test certificate is self-signed, so Windows can't chain it to a trusted root.
        # Every file still has to carry it.
        if (-not $signature.SignerCertificate) { $Problems.Add("${Label}: not signed ($($signature.Status))") }
    }
    elseif ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'SignPath Foundation') {
        $Problems.Add("${Label}: $($signature.Status), signed by '$($signature.SignerCertificate.Subject)'")
    }
}

function Get-MsiProductVersion {
    param([Parameter(Mandatory)] [string]$Path)

    $installer = New-Object -ComObject WindowsInstaller.Installer
    $database = $null
    $view = $null
    try {
        $database = $installer.GetType().InvokeMember('OpenDatabase', 'InvokeMethod', $null, $installer, @($Path, 0))
        $view = $database.GetType().InvokeMember('OpenView', 'InvokeMethod', $null, $database,
            @('SELECT `Value` FROM `Property` WHERE `Property` = ''ProductVersion'''))
        [void]$view.GetType().InvokeMember('Execute', 'InvokeMethod', $null, $view, $null)
        $record = $view.GetType().InvokeMember('Fetch', 'InvokeMethod', $null, $view, $null)
        if (-not $record) { return $null }
        return $record.GetType().InvokeMember('StringData', 'GetProperty', $null, $record, @(1))
    }
    finally {
        if ($view) {
            [void]$view.GetType().InvokeMember('Close', 'InvokeMethod', $null, $view, $null)
            [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($view)
        }
        if ($database) { [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($database) }
        [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($installer)
    }
}

# Checks the nine signed files and puts each where packaging/release-artifacts.json expects it: the
# signature (SignPath Foundation's certificate, or any signer on a test-signed rehearsal), the
# product name and version SignPath signed for, and the signature on every one of the project's
# own executables and DLLs inside the MSI.
function Import-SignedReleaseFiles {
    param(
        [Parameter(Mandatory)] [string]$SourceDir,
        [Parameter(Mandatory)] [string]$ReleaseVersion
    )

    if (-not (Test-Path -LiteralPath $SourceDir -PathType Container)) { throw "Signed artifact folder '$SourceDir' does not exist." }
    $sourceRoot = (Resolve-Path -LiteralPath $SourceDir).Path
    $msiName = "NVMeDriverPatcher-$ReleaseVersion.msi"
    $destinations = @{ $msiName = "publish/$msiName" }
    foreach ($entry in Get-ReleaseMatrix) { $destinations[$entry.Asset] = $entry.ContractPath }

    $found = @(Get-ChildItem -LiteralPath $sourceRoot -Recurse -File | Where-Object { $_.Extension -in '.exe', '.msi' })
    $names = @($found | ForEach-Object { $_.Name })
    $missing = @($destinations.Keys | Where-Object { $names -notcontains $_ })
    $unexpected = @($names | Where-Object { -not $destinations.ContainsKey($_) })
    $duplicated = @($names | Group-Object | Where-Object { $_.Count -gt 1 } | ForEach-Object { $_.Name })
    if ($missing.Count -or $unexpected.Count -or $duplicated.Count) {
        throw ("{0} has to hold exactly the nine signed release files. Missing: {1}. Unexpected: {2}. Twice: {3}." -f
            $sourceRoot, ($missing -join ', '), ($unexpected -join ', '), ($duplicated -join ', '))
    }

    $problems = New-Object System.Collections.Generic.List[string]
    foreach ($file in $found) {
        Add-SignatureProblem -Path $file.FullName -Label $file.Name -Problems $problems
        if ($file.Extension -eq '.exe') {
            $info = $file.VersionInfo
            if ($info.ProductName -ne 'NVMe Driver Patcher' -or $info.ProductVersion -ne $ReleaseVersion) {
                $problems.Add("$($file.Name): product '$($info.ProductName)' '$($info.ProductVersion)', expected 'NVMe Driver Patcher' '$ReleaseVersion'")
            }
        }
    }

    $msi = $found | Where-Object { $_.Name -eq $msiName }
    $msiVersion = [string](Get-MsiProductVersion $msi.FullName)
    if ($msiVersion -notin @($ReleaseVersion, "$ReleaseVersion.0")) {
        $problems.Add("${msiName}: ProductVersion '$msiVersion', expected $ReleaseVersion")
    }

    # An administrative install unpacks the MSI's files into a folder without installing anything.
    $unpacked = Join-Path ([IO.Path]::GetTempPath()) ("nvme-signed-msi-{0}" -f [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $unpacked | Out-Null
    try {
        $msiexec = Join-Path $env:WINDIR 'System32\msiexec.exe'
        $adminLog = Join-Path $unpacked 'admin-install.log'
        $process = Start-Process -FilePath $msiexec -Wait -PassThru -WindowStyle Hidden -ArgumentList @(
            '/a', ('"{0}"' -f $msi.FullName), '/qn', ('TARGETDIR="{0}"' -f (Join-Path $unpacked 'files')), '/l*v', ('"{0}"' -f $adminLog))
        if ($process.ExitCode -ne 0) { throw "Unpacking $msiName with msiexec /a failed with exit code $($process.ExitCode); see $adminLog." }
        $ownFiles = @(Get-ChildItem -LiteralPath (Join-Path $unpacked 'files') -Recurse -File |
            Where-Object { $_.Name -like 'NVMeDriverPatcher*' -and $_.Extension -in '.exe', '.dll' })
        foreach ($exeName in 'NVMeDriverPatcher.exe', 'NVMeDriverPatcher.Cli.exe', 'NVMeDriverPatcher.Tray.exe', 'NVMeDriverPatcher.Watchdog.exe') {
            if (@($ownFiles | Where-Object { $_.Name -eq $exeName }).Count -ne 1) { $problems.Add("${msiName}: holds no single $exeName") }
        }
        foreach ($inner in $ownFiles) { Add-SignatureProblem -Path $inner.FullName -Label "$msiName > $($inner.Name)" -Problems $problems }
        Write-Host ("Signed files inside {0}: {1}" -f $msiName, (($ownFiles | ForEach-Object { $_.Name } | Sort-Object) -join ', '))
    }
    finally {
        Remove-Item -LiteralPath $unpacked -Recurse -Force -ErrorAction SilentlyContinue
    }

    if ($problems.Count) { throw "The signed files can't be released:`n$($problems -join "`n")" }

    foreach ($file in $found) {
        $target = Join-Path $repoRoot $destinations[$file.Name]
        New-Item -ItemType Directory -Path (Split-Path $target -Parent) -Force | Out-Null
        Copy-Item -LiteralPath $file.FullName -Destination $target -Force
        Write-Host ("{0} -> {1}" -f $file.Name, $destinations[$file.Name])
    }
}

$minimumSdk = [Version]'10.0.401'
$dotnetPath = $null
$dotnetCandidates = @()
if ($env:DOTNET_ROOT) { $dotnetCandidates += Join-Path $env:DOTNET_ROOT 'dotnet.exe' }
if (${env:DOTNET_ROOT(x86)}) { $dotnetCandidates += Join-Path ${env:DOTNET_ROOT(x86)} 'dotnet.exe' }
$dotnetCandidates += Join-Path ${env:ProgramFiles} 'dotnet\dotnet.exe'
foreach ($candidate in $dotnetCandidates) {
    if (Test-Path -LiteralPath $candidate -PathType Leaf) { $dotnetPath = $candidate; break }
}
if (-not $dotnetPath) { throw 'dotnet.exe was not found in DOTNET_ROOT or Program Files.' }
$sdkVersionText = (& $dotnetPath --version 2>&1 | Out-String).Trim()
try { $sdkVersion = [Version]$sdkVersionText }
catch { throw "Could not parse dotnet SDK version '$sdkVersionText'." }
if ($sdkVersion -lt $minimumSdk) {
    throw "dotnet SDK $sdkVersion is older than the release floor $minimumSdk. Install SDK $minimumSdk or newer before publishing."
}

$powerShellPath = Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe'
if (-not (Test-Path -LiteralPath $powerShellPath -PathType Leaf)) {
    throw "Windows PowerShell was not found at '$powerShellPath'."
}

Invoke-ReleaseChecks -RepoRoot $repoRoot -DotnetPath $dotnetPath -PowerShellPath $powerShellPath

if ([string]::IsNullOrWhiteSpace($Version)) { $Version = Get-ReleaseVersion $repoRoot }
$Version = $Version.TrimStart('v')

$publishRoot = Join-Path $repoRoot 'publish'
if (-not $NoClean -and (Test-Path -LiteralPath $publishRoot)) {
    $resolved = (Resolve-Path -LiteralPath $publishRoot).Path
    if (-not $resolved.StartsWith($repoRoot, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to delete publish path outside repo: $resolved"
    }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
New-Item -ItemType Directory -Path $publishRoot -Force | Out-Null

if ($SignedArtifactDir) {
    Import-SignedReleaseFiles -SourceDir $SignedArtifactDir -ReleaseVersion $Version
}
else {
    Publish-ReleaseExecutables -RepoRoot $repoRoot -DotnetPath $dotnetPath -Configuration $Configuration
    # The x64 exes are released from their publish folders. The ARM64 ones get their own file names.
    foreach ($entry in Get-ReleaseMatrix | Where-Object { $_.Runtime -eq 'win-arm64' }) {
        Copy-Item -LiteralPath (Join-Path (Join-Path $repoRoot $entry.Output) $entry.Exe) `
            -Destination (Join-Path $repoRoot $entry.ContractPath) -Force
    }
    if (-not $SkipMsi) {
        $msiInput = Join-Path $publishRoot 'msi-input'
        New-MsiInput -RepoRoot $repoRoot -DotnetPath $dotnetPath -Configuration $Configuration -MsiInput $msiInput
        Invoke-MsiBuild -RepoRoot $repoRoot -MsiInput $msiInput -OutFile (Join-Path $publishRoot "NVMeDriverPatcher-$Version.msi")
    }
}

if (-not $SkipMsi) {
    $intuneStage = Join-Path $publishRoot 'intune-input'
    New-Item -ItemType Directory -Path $intuneStage -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $publishRoot "NVMeDriverPatcher-$Version.msi") -Destination $intuneStage -Force
    foreach ($script in 'Detect-NVMeDriverPatcher.ps1', 'Check-NVMeDriverPatcher.ps1', 'Remediate-NVMeDriverPatcher.ps1') {
        Copy-Item -LiteralPath (Join-Path $repoRoot "packaging/intune/$script") -Destination $intuneStage -Force
    }
    Invoke-Checked $powerShellPath @(
        '-NoProfile',
        '-ExecutionPolicy',
        'Bypass',
        '-File',
        (Join-Path $repoRoot 'scripts/New-ArtifactManifest.ps1'),
        '-PayloadRoot',
        $intuneStage,
        '-PayloadType',
        'intune-source',
        '-ToolVersion',
        $Version
    )
    $intuneZip = Join-Path $publishRoot "NVMeDriverPatcher.Intune-$Version.zip"
    $intuneZipTemp = Join-Path $publishRoot ("NVMeDriverPatcher.Intune-{0}.{1}.tmp.zip" -f $Version, [Guid]::NewGuid().ToString('N'))
    $intuneZipBackup = $intuneZip + '.replace-backup'
    try {
        Compress-Archive -Path (Join-Path $intuneStage '*') -DestinationPath $intuneZipTemp -Force
        if (Test-Path -LiteralPath $intuneZip) {
            if (Test-Path -LiteralPath $intuneZipBackup) { Remove-Item -LiteralPath $intuneZipBackup -Force }
            [IO.File]::Replace($intuneZipTemp, $intuneZip, $intuneZipBackup)
            Remove-Item -LiteralPath $intuneZipBackup -Force
        }
        else { [IO.File]::Move($intuneZipTemp, $intuneZip) }
    }
    finally {
        if (Test-Path -LiteralPath $intuneZipTemp) { Remove-Item -LiteralPath $intuneZipTemp -Force }
        if (Test-Path -LiteralPath $intuneZipBackup) { Remove-Item -LiteralPath $intuneZipBackup -Force }
    }
}

$moduleZip = Join-Path $publishRoot "NVMeDriverPatcher.PowerShell-$Version.zip"
if (Test-Path -LiteralPath $moduleZip) { Remove-Item -LiteralPath $moduleZip -Force }
Compress-Archive -Path (Join-Path $repoRoot 'packaging/powershell/*') -DestinationPath $moduleZip -Force

$manifestGenerator = Join-Path $repoRoot 'scripts/Update-PackageManifests.ps1'
Invoke-Checked $powerShellPath @(
    '-NoProfile',
    '-ExecutionPolicy',
    'Bypass',
    '-File',
    $manifestGenerator,
    '-Version',
    $Version,
    '-ExePath',
    (Join-Path $publishRoot 'gui/NVMeDriverPatcher.exe'),
    '-Arm64ExePath',
    (Join-Path $publishRoot 'NVMeDriverPatcher-win-arm64.exe'),
    '-RepoRoot',
    $repoRoot,
    '-OutputRoot',
    $publishRoot
)

$chocoStage = Join-Path $publishRoot 'chocolatey-package'
$nuspec = Join-Path $chocoStage 'nvme-driver-patcher.nuspec'

# Absolute path only. Falling back to a bare name would resolve nuget.exe through the current
# directory and $PATH while producing signed-for-distribution release metadata -- and would fail
# here with a CommandNotFoundException rather than saying what is actually missing.
# It sits beside the checkouts: the folder this repo lives in, or the older profile location.
$nugetCandidates = @(
    (Join-Path (Split-Path -Parent $repoRoot) 'nuget.exe'),
    (Join-Path $env:USERPROFILE 'repos\nuget.exe')
)
$nuget = $nugetCandidates | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
if (-not $nuget) {
    throw "nuget.exe not found (looked at $($nugetCandidates -join ', ')). Download it from https://dist.nuget.org/win-x86-commandline/latest/nuget.exe (the Chocolatey package step needs it)."
}
Invoke-Checked $nuget @(
    'pack',
    $nuspec,
    '-OutputDirectory',
    $publishRoot,
    '-BasePath',
    $chocoStage,
    '-NoDefaultExcludes',
    '-NoPackageAnalysis'
)

$contract = Get-Content -Raw (Join-Path $repoRoot 'packaging/release-artifacts.json') | ConvertFrom-Json
$sumLines = New-Object System.Collections.Generic.List[string]
foreach ($artifact in $contract.artifacts) {
    if (-not $artifact.checksum) { continue }

    $rel = $artifact.path -replace '\{version\}', $Version
    $full = Join-Path $repoRoot $rel
    if (-not (Test-Path -LiteralPath $full)) {
        Write-Warning "Skipping checksum for missing artifact: $rel"
        continue
    }

    $leaf = Split-Path $rel -Leaf
    $hash = Get-Sha256Hex $full
    $line = "$hash  $leaf"
    $sumLines.Add($line)
    Set-Content -LiteralPath (Join-Path $publishRoot "$leaf.sha256") -Value $line -Encoding ASCII
}
Set-Content -LiteralPath (Join-Path $publishRoot 'SHA256SUMS.txt') -Value $sumLines -Encoding ASCII

# Sign the update manifest over the same checksummed artifacts. The key stays outside the repo.
Invoke-Checked $powerShellPath @(
    '-NoProfile',
    '-ExecutionPolicy',
    'Bypass',
    '-File',
    (Join-Path $repoRoot 'scripts/New-UpdateManifest.ps1'),
    '-Version',
    $Version,
    '-RepoRoot',
    $repoRoot
)

# Validate the artifacts that were just built, including the runtimeconfig embedded in every
# self-contained executable. This keeps the runtime floor a release-builder gate, not merely a
# check that a release operator has to remember to run separately.
$validateArguments = @(
    '-NoProfile',
    '-ExecutionPolicy',
    'Bypass',
    '-File',
    (Join-Path $repoRoot 'scripts/Validate-ReleaseAssets.ps1'),
    '-Version',
    $Version,
    '-RepoRoot',
    $repoRoot
)
# Files signed with SignPath Foundation's certificate must all verify as Valid. The test certificate
# never does (it chains to no trusted root), so a rehearsal skips that one check.
if ($SignedArtifactDir -and -not $AllowTestSigned) { $validateArguments += '-ExpectSigned' }
Invoke-Checked $powerShellPath $validateArguments

Write-Host "Built release artifacts for v$Version. ARM64 portable assets are diagnostic/status-only until Microsoft ships ARM64 nvmedisk.sys." -ForegroundColor Green
