# Rebuild the three real fixture DLLs (A: hello.dll, B: other.dll, C: depends-soft.dll) and copy them
# into every case directory that carries a plugin.
# Usage: powershell -ExecutionPolicy Bypass -File build.ps1 -GameDir "<installed game folder>"
# Note: a .NET DLL's debug directory embeds the PDB path, so a rebuild in another folder has another
# SHA-256; the hashes in README.md identify the DLLs that are checked in (same folder rebuilt = same hash).
param([Parameter(Mandatory=$true)][string]$GameDir)

$ErrorActionPreference = 'Stop'
$fixtures = Join-Path $PSScriptRoot 'src'
# Build out-of-repo so no bin/obj ever lands inside the repository.
$buildRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('sfm2-fixture-build-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $buildRoot | Out-Null
# One shared csproj; each fixture's assembly name is passed on the command line (it overrides
# <AssemblyName> in the csproj, which is only right for hello).
$bytes = @{}
try {
  foreach ($name in 'hello','other','depends-soft') {
    $projDir = Join-Path $buildRoot $name
    New-Item -ItemType Directory -Path $projDir | Out-Null
    Copy-Item (Join-Path $fixtures 'Sfm2HelloMod.csproj') $projDir
    Copy-Item (Join-Path $fixtures ($name + '/Plugin.cs')) $projDir
    dotnet build (Join-Path $projDir 'Sfm2HelloMod.csproj') -c Release "-p:GameDir=$GameDir" "-p:AssemblyName=$name" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "build failed for $name" }
    $bytes[$name] = [System.IO.File]::ReadAllBytes((Join-Path $projDir ('bin/Release/net6.0/' + $name + '.dll')))
  }
} finally {
  Remove-Item -Recurse -Force $buildRoot
}

$casesRoot = Split-Path -Parent $PSScriptRoot
$targets = @{
  'hello' = @(
    'invalid/bad-plugin-path-prefix/plugins/hello.dll',
    'invalid/dep-cycle/plugins/hello.dll',
    'invalid/filetype-bytes-not-allowed/plugins/hello/hello.dll',
    'invalid/plugin-filetype-not-allowed/plugins/hello.dll',
    'invalid/plugin-guid-mismatch/plugins/hello.dll',
    'invalid/plugin-version-mismatch/plugins/hello.dll',
    'valid/mixed-plugins-and-content/plugins/hello.dll',
    'valid/ok-plugin-pdb/plugins/hello/hello.dll',
    'valid/ok-plugin-toml/plugins/hello/hello.dll',
    'valid/plugins-dir/plugins/hello/hello.dll',
    'valid/plugins-only/plugins/hello.dll',
    'valid/warn-plugin-dir-multiple-dll/plugins/hello/hello.dll',
    'valid/warn-plugin-hard-dep-heuristic/plugins/hello/hello.dll',
    'valid/warn-plugin-undeclared-dll/plugins/hello.dll'
  )
  'other' = @(
    'valid/warn-plugin-dir-multiple-dll/plugins/hello/other.dll',
    'valid/warn-plugin-undeclared-dll/plugins/other.dll'
  )
  'depends-soft' = @(
    'valid/warn-plugin-hard-dep-heuristic/plugins/depends-soft/depends-soft.dll'
  )
}
foreach ($name in $targets.Keys) {
  foreach ($rel in $targets[$name]) {
    [System.IO.File]::WriteAllBytes((Join-Path $casesRoot ($rel -replace '/', '\')), $bytes[$name])
  }
}
Write-Host 'fixture DLLs rebuilt and copied into case directories.'
