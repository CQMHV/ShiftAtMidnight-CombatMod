# SPDX-License-Identifier: AGPL-3.0-only
#Requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$Dll,
    [Parameter(Mandatory)][string]$Version,
    [Parameter(Mandatory)][string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
if ($Version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$') { throw 'Invalid package version.' }
$Dll = (Resolve-Path -LiteralPath $Dll).Path
if ([Reflection.AssemblyName]::GetAssemblyName($Dll).Version.ToString(3) -ne $Version) { throw 'DLL version mismatch' }
if (([xml](Get-Content "$PSScriptRoot/CombatMod.csproj" -Raw)).Project.PropertyGroup.Version -ne $Version) { throw 'Project version mismatch' }
$OutputDirectory = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDirectory)
$null = [IO.Directory]::CreateDirectory($OutputDirectory)
function Write-ModArchive([string]$Path, [System.Collections.IDictionary]$Entries) {
    $buffer = [IO.MemoryStream]::new()
    try {
        $zip = [IO.Compression.ZipArchive]::new($buffer, [IO.Compression.ZipArchiveMode]::Create, $true)
        try {
            foreach ($entry in $Entries.GetEnumerator()) {
                if ($null -eq $entry.Value) {
                    $null = $zip.CreateEntry($entry.Key)
                } elseif ($entry.Value -is [byte[]]) {
                    $stream = $zip.CreateEntry($entry.Key).Open()
                    try { $stream.Write($entry.Value, 0, $entry.Value.Length) }
                    finally { $stream.Dispose() }
                } else {
                    $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $entry.Value, $entry.Key)
                }
            }
        } finally { $zip.Dispose() }
        [IO.File]::WriteAllBytes($Path, $buffer.ToArray())
    } finally { $buffer.Dispose() }
    $hash = (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -LiteralPath "$Path.sha256" -Encoding ascii -Value "$hash  $([IO.Path]::GetFileName($Path))"
    return $Path
}

$name = 'ShiftAtMidnight-CombatMod'
$plugin = "BepInEx/plugins/CombatMod"
$license = Join-Path $PSScriptRoot 'LICENSE'
$packages = [ordered]@{}
$install = [ordered]@{
    "$plugin/CombatMod.dll" = $Dll
    "$plugin/CombatMod.Localization.json" = Join-Path $PSScriptRoot 'CombatMod.Localization.json'
    "$plugin/LICENSE" = $license
}
$packages.GitHub = Write-ModArchive (Join-Path $OutputDirectory "$name-$Version-win-x64.zip") ($install + [ordered]@{
    'CombatMod-README.md' = Join-Path $PSScriptRoot 'README.md'
})

# Thunderstore accepts only three-part release versions.
if (!$Version.Contains('-')) {
    $manifest = [ordered]@{
        name = 'CombatMod'
        version_number = $Version
        website_url = 'https://github.com/CQMHV/ShiftAtMidnight-CombatMod'
        description = 'Rescue downed teammates and pets, fight alongside your pet and face impostors that transform on death. All players need this mod.'
        dependencies = @('BepInEx-BepInExPack_IL2CPP-6.0.788', 'Ice_Box_Studio_SAM-ModSettingsMenu-1.1.0', 'Ice_Box_Studio_SAM-ShiftAtMidnightLocalizationAPI-1.0.0')
    } | ConvertTo-Json
    $packages.Thunderstore = Write-ModArchive (Join-Path $OutputDirectory "CQMHV-CombatMod-$Version.zip") ($install + [ordered]@{
        'manifest.json' = [Text.Encoding]::UTF8.GetBytes($manifest)
        'icon.png' = Join-Path $PSScriptRoot 'thunderstore/icon.png'
        'README.md' = Join-Path $PSScriptRoot 'README.md'
        'CHANGELOG.md' = Join-Path $PSScriptRoot 'CHANGELOG.md'
    })
}
return $packages
