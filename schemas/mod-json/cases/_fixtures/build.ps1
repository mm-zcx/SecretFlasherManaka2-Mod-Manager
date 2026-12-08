# Rebuild the two real fixture DLLs (A: hello.dll, B: other.dll) and copy them
# into every case directory that carries a plugin.
# Usage: powershell -ExecutionPolicy Bypass -File build.ps1 -GameDir "<installed game folder>"
param([Parameter(Mandatory=$true)][string]$GameDir)

$ErrorActionPreference = 'Stop'
$fixtures = Join-Path $PSScriptRoot 'src'
# Build out-of-repo so no bin/obj ever lands inside the repository.
$buildRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('sfm2-fixture-build-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $buildRoot | Out-Null
try {
  foreach ($name in 'hello','other') {
    $projDir = Join-Path $buildRoot $name
    New-Item -ItemType Directory -Path $projDir | Out-Null
    Copy-Item (Join-Path $fixtures 'Sfm2HelloMod.csproj') $projDir
    Copy-Item (Join-Path $fixtures $name 'Plugin.cs') $projDir
    dotnet build (Join-Path $projDir 'Sfm2HelloMod.csproj') -c Release -p:GameDir="$GameDir" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "build failed for $name" }
    $dll = Join-Path $projDir ('bin/Release/net6.0/' + $name + '.dll')
    if ($name -eq 'hello') { $script:helloBytes = [System.IO.File]::ReadAllBytes($dll) } else { $script:otherBytes = [System.IO.File]::ReadAllBytes($dll) }
  }
} finally {
  Remove-Item -Recurse -Force $buildRoot
}

$casesRoot = Split-Path -Parent $PSScriptRoot
$helloTargets = @(
  'invalid/bad-plugin-path-prefix/plugins/hello.dll',
  'invalid/dep-cycle/plugins/hello.dll',
  'invalid/filetype-bytes-not-allowed/plugins/hello/hello.dll',
  'invalid/plugin-filetype-not-allowed/plugins/hello.dll',
  'invalid/plugin-guid-mismatch/plugins/hello.dll',
  'invalid/plugin-version-mismatch/plugins/hello.dll',
  'valid/mixed-plugins-and-content/plugins/hello.dll',
  'valid/ok-plugin-toml/plugins/hello/hello.dll',
  'valid/plugins-dir/plugins/hello/hello.dll',
  'valid/plugins-only/plugins/hello.dll',
  'valid/warn-plugin-dir-multiple-dll/plugins/hello/hello.dll',
  'valid/warn-plugin-undeclared-dll/plugins/hello.dll'
)
$otherTargets = @(
  'valid/warn-plugin-dir-multiple-dll/plugins/hello/other.dll',
  'valid/warn-plugin-undeclared-dll/plugins/other.dll'
)
foreach ($rel in $helloTargets) { [System.IO.File]::WriteAllBytes((Join-Path $casesRoot ($rel -replace '/', '\')), $script:helloBytes) }
foreach ($rel in $otherTargets) { [System.IO.File]::WriteAllBytes((Join-Path $casesRoot ($rel -replace '/', '\')), $script:otherBytes) }
Write-Host 'fixture DLLs rebuilt and copied into case directories.'
