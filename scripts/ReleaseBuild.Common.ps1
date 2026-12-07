# ReleaseBuild.Common.ps1
# What the local release builder (Build-ReleaseArtifacts.ps1) and the runner half of a signed
# release (Build-CiRelease.ps1) both do: the release checks, the publish matrix, the folder the MSI
# installs and the WiX call. Dot-source it. It only defines functions.

function Invoke-Checked {
    param([Parameter(Mandatory)] [string]$FilePath, [string[]]$Arguments = @())
    Write-Host ("+ {0} {1}" -f $FilePath, ($Arguments -join ' '))
    & $FilePath @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$FilePath exited with $LASTEXITCODE" }
}

function Get-Sha256Hex {
    param([Parameter(Mandatory)] [string]$Path)

    $stream = [System.IO.File]::OpenRead($Path)
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try {
        $bytes = $sha.ComputeHash($stream)
        return -join ($bytes | ForEach-Object { $_.ToString('x2') })
    }
    finally {
        $sha.Dispose()
        $stream.Dispose()
    }
}

# dotnet.exe from DOTNET_ROOT (setup-dotnet sets it on the runner) or Program Files, never through
# $PATH or the current directory.
function Resolve-DotNetPath {
    $candidates = @()
    if ($env:DOTNET_ROOT) { $candidates += Join-Path $env:DOTNET_ROOT 'dotnet.exe' }
    if (${env:DOTNET_ROOT(x86)}) { $candidates += Join-Path ${env:DOTNET_ROOT(x86)} 'dotnet.exe' }
    $candidates += Join-Path ${env:ProgramFiles} 'dotnet\dotnet.exe'
    foreach ($candidate in $candidates) {
        if ([System.IO.Path]::IsPathFullyQualified($candidate) -and (Test-Path -LiteralPath $candidate -PathType Leaf)) {
            return $candidate
        }
    }
    throw 'dotnet.exe was not found in DOTNET_ROOT or Program Files.'
}

function Get-ReleaseVersion {
    param([Parameter(Mandatory)] [string]$RepoRoot)

    [xml]$props = Get-Content -Raw (Join-Path $RepoRoot 'Directory.Build.props')
    $prefix = ([string]$props.Project.PropertyGroup.VersionPrefix).Trim()
    if ($prefix -notmatch '^\d+\.\d+\.\d+$') { throw "Unexpected VersionPrefix '$prefix' in Directory.Build.props." }
    return $prefix
}

# The eight executables of a release. Output is the publish folder, Asset the file name on the
# release page (and the name SignPath signs), ContractPath where packaging/release-artifacts.json
# expects the file.
function Get-ReleaseMatrix {
    return @(
        @{ Id = 'gui'; Project = 'src/NVMeDriverPatcher/NVMeDriverPatcher.csproj'; Runtime = 'win-x64'; Output = 'publish/gui'; Exe = 'NVMeDriverPatcher.exe'; Asset = 'NVMeDriverPatcher.exe'; ContractPath = 'publish/gui/NVMeDriverPatcher.exe' },
        @{ Id = 'cli'; Project = 'src/NVMeDriverPatcher.Cli/NVMeDriverPatcher.Cli.csproj'; Runtime = 'win-x64'; Output = 'publish/cli'; Exe = 'NVMeDriverPatcher.Cli.exe'; Asset = 'NVMeDriverPatcher.Cli.exe'; ContractPath = 'publish/cli/NVMeDriverPatcher.Cli.exe' },
        @{ Id = 'tray'; Project = 'src/NVMeDriverPatcher.Tray/NVMeDriverPatcher.Tray.csproj'; Runtime = 'win-x64'; Output = 'publish/tray'; Exe = 'NVMeDriverPatcher.Tray.exe'; Asset = 'NVMeDriverPatcher.Tray.exe'; ContractPath = 'publish/tray/NVMeDriverPatcher.Tray.exe' },
        @{ Id = 'watchdog'; Project = 'src/NVMeDriverPatcher.Watchdog/NVMeDriverPatcher.Watchdog.csproj'; Runtime = 'win-x64'; Output = 'publish/watchdog'; Exe = 'NVMeDriverPatcher.Watchdog.exe'; Asset = 'NVMeDriverPatcher.Watchdog.exe'; ContractPath = 'publish/watchdog/NVMeDriverPatcher.Watchdog.exe' },
        @{ Id = 'gui-arm64'; Project = 'src/NVMeDriverPatcher/NVMeDriverPatcher.csproj'; Runtime = 'win-arm64'; Output = 'publish/arm64/gui'; Exe = 'NVMeDriverPatcher.exe'; Asset = 'NVMeDriverPatcher-win-arm64.exe'; ContractPath = 'publish/NVMeDriverPatcher-win-arm64.exe' },
        @{ Id = 'cli-arm64'; Project = 'src/NVMeDriverPatcher.Cli/NVMeDriverPatcher.Cli.csproj'; Runtime = 'win-arm64'; Output = 'publish/arm64/cli'; Exe = 'NVMeDriverPatcher.Cli.exe'; Asset = 'NVMeDriverPatcher.Cli-win-arm64.exe'; ContractPath = 'publish/NVMeDriverPatcher.Cli-win-arm64.exe' },
        @{ Id = 'tray-arm64'; Project = 'src/NVMeDriverPatcher.Tray/NVMeDriverPatcher.Tray.csproj'; Runtime = 'win-arm64'; Output = 'publish/arm64/tray'; Exe = 'NVMeDriverPatcher.Tray.exe'; Asset = 'NVMeDriverPatcher.Tray-win-arm64.exe'; ContractPath = 'publish/NVMeDriverPatcher.Tray-win-arm64.exe' },
        @{ Id = 'watchdog-arm64'; Project = 'src/NVMeDriverPatcher.Watchdog/NVMeDriverPatcher.Watchdog.csproj'; Runtime = 'win-arm64'; Output = 'publish/arm64/watchdog'; Exe = 'NVMeDriverPatcher.Watchdog.exe'; Asset = 'NVMeDriverPatcher.Watchdog-win-arm64.exe'; ContractPath = 'publish/NVMeDriverPatcher.Watchdog-win-arm64.exe' }
    )
}

function Invoke-ReleaseChecks {
    param(
        [Parameter(Mandatory)] [string]$RepoRoot,
        [Parameter(Mandatory)] [string]$DotnetPath,
        [Parameter(Mandatory)] [string]$PowerShellPath,
        # Rehearsals only (unsigned and test-signed runner builds): stale build rules warn instead
        # of stopping the build. A release never passes this.
        [switch]$AllowStaleRules
    )

    & (Join-Path $PSScriptRoot 'Validate-LegacyPowerShellBoundary.ps1') `
        -ScriptPath (Join-Path $RepoRoot 'NVMe_Driver_Patcher.ps1')
    $global:LASTEXITCODE = 0

    # Every bundled build rule carries the same review date, so the whole ruleset expires on one day and
    # apply silently becomes verify/rollback-only on every build. Fail the release here rather than let
    # that reach users: re-verify each rule against its sourceUrl, then refresh the dates.
    & (Join-Path $PSScriptRoot 'Validate-BuildRulesFreshness.ps1') -RepoRoot $RepoRoot `
        -FeatureIdsPath (Join-Path $RepoRoot 'src\NVMeDriverPatcher.Core\feature_ids.json')
    if ($LASTEXITCODE -ne 0) {
        if (-not $AllowStaleRules) { throw 'Bundled windows_build_rules.json is stale or about to go stale; refusing to build a release.' }
        Write-Warning 'Bundled windows_build_rules.json is stale. Continuing only because this is not a release build.'
        $global:LASTEXITCODE = 0
    }

    # Run the repository-wide NuGet audit before any per-RID publish. Directory.Build.props makes
    # NU1900-NU1904 errors, but keep the audit properties explicit here so a release cannot silently
    # inherit a caller's reduced audit mode or severity.
    Invoke-Checked $DotnetPath @(
        'restore',
        (Join-Path $RepoRoot 'NVMeDriverPatcher.sln'),
        '--force-evaluate',
        '-p:NuGetAuditMode=all',
        '-p:NuGetAuditLevel=low'
    )
    Invoke-Checked $PowerShellPath @(
        '-NoProfile',
        '-ExecutionPolicy',
        'Bypass',
        '-File',
        (Join-Path $PSScriptRoot 'Test-NuGetAuditGate.ps1'),
        '-DotnetPath',
        $DotnetPath
    )
}

# The portable downloads: every app as one self-contained single-file exe, for both architectures.
function Publish-ReleaseExecutables {
    param(
        [Parameter(Mandatory)] [string]$RepoRoot,
        [Parameter(Mandatory)] [string]$DotnetPath,
        [Parameter(Mandatory)] [string]$Configuration
    )

    foreach ($entry in Get-ReleaseMatrix) {
        $project = Join-Path $RepoRoot $entry.Project
        # Restore per RID so the Windows SDK/runtime packs for both published architectures are
        # present before the no-restore publish. A solution-level restore without a RID does not
        # download those packs on a clean SDK installation.
        Invoke-Checked $DotnetPath @('restore', $project, '-r', $entry.Runtime)
        Invoke-Checked $DotnetPath @(
            'publish',
            $project,
            '-c',
            $Configuration,
            '-r',
            $entry.Runtime,
            '--self-contained',
            'true',
            '-p:PublishSingleFile=true',
            '--no-restore',
            '-o',
            (Join-Path $RepoRoot $entry.Output)
        )
    }
}

# File name -> where one app's publish folder got that file, read from the app's deps.json: the
# library that ships it (a .NET runtime pack, "runtimepack.*", or a NuGet package) and the versions
# the SDK recorded for that copy.
function Get-PublishedFileSources {
    param([Parameter(Mandatory)] [string]$AppOutput)

    $sources = @{}
    foreach ($depsFile in Get-ChildItem -LiteralPath $AppOutput -Filter '*.deps.json' -File) {
        $deps = Get-Content -Raw -LiteralPath $depsFile.FullName | ConvertFrom-Json
        foreach ($target in $deps.targets.PSObject.Properties) {
            foreach ($library in $target.Value.PSObject.Properties) {
                foreach ($kind in 'runtime', 'native') {
                    $assets = $library.Value.$kind
                    if (-not $assets) { continue }
                    foreach ($asset in $assets.PSObject.Properties) {
                        $assemblyVersion = [Version]'0.0'
                        $fileVersion = [Version]'0.0'
                        if ($asset.Value.assemblyVersion) { $assemblyVersion = [Version]$asset.Value.assemblyVersion }
                        if ($asset.Value.fileVersion) { $fileVersion = [Version]$asset.Value.fileVersion }
                        $sources[(Split-Path $asset.Name -Leaf)] = @{
                            Library         = $library.Name
                            IsRuntimePack   = $library.Name.StartsWith('runtimepack.', [StringComparison]::OrdinalIgnoreCase)
                            AssemblyVersion = $assemblyVersion
                            FileVersion     = $fileVersion
                        }
                    }
                }
            }
        }
    }
    return $sources
}

# Two apps publish different bytes under one file name. Says which copy every app should run
# against ('staged' or 'incoming'), or throws. Only the two cases the .NET SDK itself settles this
# way inside a single app are accepted:
#   - the Windows Desktop runtime pack replaces a base-runtime facade (WindowsBase.dll,
#     System.Drawing.dll, Microsoft.VisualBasic.dll) with its own, higher-versioned assembly;
#   - a runtime pack carries the same or a newer build of an assembly the other app only gets from
#     a NuGet package (System.CodeDom.dll, System.Diagnostics.EventLog.dll).
# The GUI already runs on those copies, and a console app that lands on them is in the same spot as
# any app whose shared .NET runtime got a servicing update. Anything else (two apps on different
# versions of one package, a file no deps.json accounts for) stops the build.
function Select-SharedRuntimeCopy {
    param(
        [Parameter(Mandatory)] [string]$Relative,
        [Parameter(Mandatory)] [hashtable]$Staged,
        [Parameter(Mandatory)] [hashtable]$Incoming
    )

    $stagedSource = $Staged.Source
    $incomingSource = $Incoming.Source
    if ($stagedSource -and $incomingSource) {
        if ($stagedSource.IsRuntimePack -and $incomingSource.IsRuntimePack) {
            if ($stagedSource.AssemblyVersion -gt $incomingSource.AssemblyVersion) { return 'staged' }
            if ($incomingSource.AssemblyVersion -gt $stagedSource.AssemblyVersion) { return 'incoming' }
        }
        elseif ($stagedSource.IsRuntimePack) {
            if ($stagedSource.AssemblyVersion -ge $incomingSource.AssemblyVersion -and $stagedSource.FileVersion -ge $incomingSource.FileVersion) { return 'staged' }
        }
        elseif ($incomingSource.IsRuntimePack) {
            if ($incomingSource.AssemblyVersion -ge $stagedSource.AssemblyVersion -and $incomingSource.FileVersion -ge $stagedSource.FileVersion) { return 'incoming' }
        }
    }

    $described = foreach ($copy in $Staged, $Incoming) {
        if ($copy.Source) { '{0}: {1}, assembly {2}, file {3}' -f $copy.App, $copy.Source.Library, $copy.Source.AssemblyVersion, $copy.Source.FileVersion }
        else { '{0}: not in its deps.json' -f $copy.App }
    }
    throw "$Relative differs between the $($Staged.App) and $($Incoming.App) publishes, so the apps can't share one install folder ($($described -join '; '))."
}

# The MSI installs one shared .NET runtime for all four apps. The portable single-file exes each
# carry their own copy, which made the 5.6.0 MSI and Intune zip about 211 MB. Here the apps are
# published self-contained but not single-file and merged into one folder. A file two apps both
# ship has to be byte-identical or one of the layered-runtime cases Select-SharedRuntimeCopy
# accepts, or one of them would run against a copy it wasn't built for.
function New-MsiInput {
    param(
        [Parameter(Mandatory)] [string]$RepoRoot,
        [Parameter(Mandatory)] [string]$DotnetPath,
        [Parameter(Mandatory)] [string]$Configuration,
        [Parameter(Mandatory)] [string]$MsiInput
    )

    if (Test-Path -LiteralPath $MsiInput) { Remove-Item -LiteralPath $MsiInput -Recurse -Force }
    New-Item -ItemType Directory -Path $MsiInput | Out-Null
    $stagedFiles = @{}
    foreach ($entry in Get-ReleaseMatrix | Where-Object { $_.Runtime -eq 'win-x64' }) {
        $appOutput = [IO.Path]::GetFullPath((Join-Path $RepoRoot ("publish/msi-apps/{0}" -f $entry.Id)))
        # WiX harvests the whole merged folder, so a file left over from an earlier publish would ship.
        if (Test-Path -LiteralPath $appOutput) { Remove-Item -LiteralPath $appOutput -Recurse -Force }
        Invoke-Checked $DotnetPath @(
            'publish',
            (Join-Path $RepoRoot $entry.Project),
            '-c',
            $Configuration,
            '-r',
            'win-x64',
            '--self-contained',
            'true',
            '-p:PublishSingleFile=false',
            '--no-restore',
            '-o',
            $appOutput
        )
        $sources = Get-PublishedFileSources $appOutput
        foreach ($file in Get-ChildItem -LiteralPath $appOutput -Recurse -File) {
            $relative = $file.FullName.Substring($appOutput.Length).TrimStart('\', '/')
            $target = Join-Path $MsiInput $relative
            $incoming = @{ App = $entry.Id; Source = $sources[$file.Name] }
            if ($stagedFiles.ContainsKey($relative)) {
                if ((Get-Sha256Hex $file.FullName) -eq (Get-Sha256Hex $target)) { continue }
                $staged = $stagedFiles[$relative]
                if ((Select-SharedRuntimeCopy -Relative $relative -Staged $staged -Incoming $incoming) -eq 'staged') {
                    Write-Host ("shared runtime: {0} stays the {1} copy ({2}); the {3} copy came from {4}" -f $relative, $staged.App, $staged.Source.Library, $entry.Id, $incoming.Source.Library)
                    continue
                }
                Write-Host ("shared runtime: {0} becomes the {1} copy ({2}); the {3} copy came from {4}" -f $relative, $entry.Id, $incoming.Source.Library, $staged.App, $staged.Source.Library)
            }
            New-Item -ItemType Directory -Path (Split-Path $target -Parent) -Force | Out-Null
            Copy-Item -LiteralPath $file.FullName -Destination $target -Force
            $stagedFiles[$relative] = $incoming
        }
    }

    [xml]$floorProps = Get-Content -Raw (Join-Path $RepoRoot 'Directory.Build.props')
    $floorText = @($floorProps.Project.PropertyGroup | ForEach-Object { $_.MinimumEmbeddedRuntimeVersion } | Where-Object { $_ }) |
        Select-Object -First 1
    if (-not $floorText) { throw 'Directory.Build.props has no MinimumEmbeddedRuntimeVersion to check the shared runtime against.' }
    $runtimeFloor = [Version]([string]$floorText).Trim()
    foreach ($runtimeConfig in Get-ChildItem -LiteralPath $MsiInput -Filter '*.runtimeconfig.json' -File) {
        $framework = (Get-Content -Raw -LiteralPath $runtimeConfig.FullName | ConvertFrom-Json).runtimeOptions.includedFrameworks |
            Where-Object { $_.name -eq 'Microsoft.NETCore.App' } | Select-Object -First 1
        if (-not $framework -or [Version]$framework.version -lt $runtimeFloor) {
            throw "$($runtimeConfig.Name) carries .NET runtime '$($framework.version)'; the release floor is $runtimeFloor."
        }
    }
    Copy-Item -LiteralPath (Join-Path $RepoRoot 'src/NVMeDriverPatcher/nvme.ico') -Destination (Join-Path $MsiInput 'icon.ico') -Force
}

function Invoke-MsiBuild {
    param(
        [Parameter(Mandatory)] [string]$RepoRoot,
        [Parameter(Mandatory)] [string]$MsiInput,
        [Parameter(Mandatory)] [string]$OutFile
    )

    $wix = Join-Path $env:USERPROFILE '.dotnet/tools/wix.exe'
    if (-not (Test-Path -LiteralPath $wix -PathType Leaf)) {
        throw "WiX was not found at '$wix'. Install the WixToolset dotnet tool before building the MSI."
    }
    # -arch x64 is load-bearing, not cosmetic. WiX defaults to x86, and an x86 package puts every
    # HKLM registry component under WOW6432Node on 64-bit Windows -- so the InstallLocation value
    # the PowerShell module and the Intune detection script read from 64-bit contexts is written
    # somewhere they never look, and a custom INSTALLFOLDER install silently loses CLI resolution.
    Invoke-Checked $wix @(
        'build',
        '-arch',
        'x64',
        (Join-Path $RepoRoot 'packaging/wix/NVMeDriverPatcher.wxs'),
        '-d',
        "PublishDir=$MsiInput",
        '-d',
        "ProjectRoot=$RepoRoot",
        '-loc',
        (Join-Path $RepoRoot 'packaging/wix/en-US.wxl'),
        '-bindpath',
        (Join-Path $RepoRoot 'packaging/wix'),
        '-ext',
        'WixToolset.UI.wixext',
        '-ext',
        'WixToolset.Util.wixext',
        '-out',
        $OutFile
    )
}
