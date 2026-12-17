# Building CombatMod

Use PowerShell 7 and a .NET SDK supporting C# 12 with the .NET 6 targeting pack. Install the dependencies in the [manual installation guide](README.md). Launch the game once to generate BepInEx interop assemblies, then close it.

From the repository root, set `$root` to the BepInEx directory containing core, plugins and interop.

```powershell
$version = ([xml](Get-Content CombatMod.csproj -Raw)).Project.PropertyGroup.Version
dotnet build CombatMod.csproj -c Release "-p:BepRoot=$root"
if ($LASTEXITCODE) { throw 'Build failed' }
./Test.ps1 -BepRoot $root
foreach ($test in 'TestSpawn','TestPets','TestHazards','TestFeedback','TestHud','TestRemains') {
    pwsh -NoProfile -File "./$test.ps1"
    if ($LASTEXITCODE) { throw "$test failed" }
}
./Get-ReleaseNotes.ps1 -Version $version
./Write-Packages.ps1 -Dll ./bin/Release/net6.0/CombatMod.dll -Version $version -OutputDirectory ./artifacts
```

GitHub Actions runs the rules, localization and simulated gameplay tests without game binaries. The local build also checks patch targets against the installed game. Keep game assemblies, private configuration and logs out of the repository and release ZIPs.
