<#
.SYNOPSIS
    Resolve the Godot .NET binary that this repository's tooling should run.

.DESCRIPTION
    One resolution point for every tool that launches the engine.

    Before this script, five tools and four documented commands each carried
    the same literal path with the version baked into the filename. Upgrading
    the editor from 4.7.1 to 4.7.2 invalidated all nine at once, and none of
    them could say so: the snapshot's capture, the boot smoke check and the
    asset importer all pointed at a file that no longer existed. A resolver
    that finds the newest installed build turns the next upgrade from a
    nine-place edit into nothing.

    Resolution order, most explicit first:

      1. -GodotPath, when a caller passed one. An explicit argument always
         wins, so a session can pin a specific build to reproduce a capture.
      2. $env:GODOT, which the chickensoft-games/setup-godot action exports
         in CI. This is why CI needs no local path at all.
      3. The newest Godot_v*-stable_mono_win64.exe found *directly* inside
         -InstallRoot. Non-recursive on purpose: a superseded build kept in
         a subfolder (C:\Tools\Godot\Godot 4.7.x-backup) must never win a
         version comparison against the build the editor actually upgraded to.
      4. godot on PATH.

    An engine that cannot be resolved is an error, never a silent skip: a
    check that quietly does nothing because it could not find the engine is
    worse than no check, which is the lesson tools/Test-GodotBoot.ps1 already
    carried in prose.

.PARAMETER GodotPath
    An explicit binary to use. Ignored when it does not exist, so a caller
    may forward a stale or empty value without special-casing it.

.PARAMETER InstallRoot
    Directory searched non-recursively for versioned mono builds. Defaults to
    the local install location this repository documents.

.PARAMETER Console
    Prefer the *_console.exe variant of the resolved build. The windowed
    binary is the default because the console one reproduces the client-size
    race documented in docs/engineering/visual-regression.md.

.OUTPUTS
    System.String — the full path to the resolved binary.

.EXAMPLE
    $godot = & ./tools/Get-GodotPath.ps1
#>
[CmdletBinding()]
param(
    [string]$GodotPath,
    [string]$InstallRoot = "C:\Tools\Godot",
    [switch]$Console
)

$ErrorActionPreference = "Stop"

function Resolve-InstalledBuild {
    param([string]$Root, [bool]$WantConsole)

    if (-not (Test-Path -LiteralPath $Root)) { return $null }

    # Non-recursive: -Depth 0 keeps a backup subfolder out of the comparison.
    $pattern = if ($WantConsole) {
        "Godot_v*-stable_mono_win64_console.exe"
    }
    else {
        "Godot_v*-stable_mono_win64.exe"
    }

    $candidates = Get-ChildItem -LiteralPath $Root -Filter $pattern -File -ErrorAction SilentlyContinue

    # The windowed filter also matches the console binary, because the
    # console name is the windowed name with a suffix. Exclude it explicitly
    # rather than relying on the wildcard.
    if (-not $WantConsole) {
        $candidates = $candidates | Where-Object { $_.Name -notlike "*_console.exe" }
    }

    # Sort by parsed version, not by name: a plain string sort puts 4.7.10
    # before 4.7.2, which is exactly the bug this script exists to prevent.
    $ranked = $candidates | ForEach-Object {
        $match = [regex]::Match($_.Name, "Godot_v(?<v>\d+(?:\.\d+){1,3})-stable")
        if (-not $match.Success) { return }
        $parsed = $null
        if (-not [version]::TryParse($match.Groups["v"].Value, [ref]$parsed)) { return }
        [pscustomobject]@{ Version = $parsed; Path = $_.FullName }
    } | Sort-Object -Property Version -Descending

    if (-not $ranked) { return $null }
    return @($ranked)[0].Path
}

$attempted = [System.Collections.Generic.List[string]]::new()

foreach ($explicit in @($GodotPath, $env:GODOT)) {
    if ([string]::IsNullOrWhiteSpace($explicit)) { continue }
    $attempted.Add($explicit)
    if (Test-Path -LiteralPath $explicit) {
        return (Resolve-Path -LiteralPath $explicit).Path
    }
}

$attempted.Add("newest Godot_v*-stable_mono_win64$(if ($Console) { '_console' }).exe in $InstallRoot")
$installed = Resolve-InstalledBuild -Root $InstallRoot -WantConsole $Console.IsPresent
if ($installed) { return $installed }

$attempted.Add("godot (PATH)")
$onPath = Get-Command "godot" -ErrorAction SilentlyContinue
if ($onPath) { return $onPath.Source }

throw ("No Godot binary found. Tried: " + ($attempted -join ", "))
