param(
    [Parameter(Mandatory = $true)][string]$Version,
    [Parameter(Mandatory = $true)][string]$Commit
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$releaseRoot = Join-Path $root 'releases'
$stage = Join-Path $releaseRoot $Version
$archive = Join-Path $releaseRoot "PSSAutoLogin-$Version.zip"
if (Test-Path $stage) { throw "Release already exists: $stage" }
if (Test-Path $archive) { throw "Release archive already exists: $archive" }

$required = @('PSSAutoLogin.exe', 'run.bat')
foreach ($name in $required) {
    if (-not (Test-Path (Join-Path $root $name))) { throw "Missing release file: $name" }
}

New-Item -ItemType Directory -Force -Path $stage | Out-Null
$files = @(
    'PSSAutoLogin.exe', 'PSSAutoLogin.exe.config', 'run.bat', 'THIRD-PARTY-NOTICES.txt',
    'OpenCvSharp.dll', 'OpenCvSharpExtern.dll', 'System.Memory.dll', 'System.Buffers.dll',
    'System.Numerics.Vectors.dll', 'System.Runtime.CompilerServices.Unsafe.dll'
)
foreach ($name in $files) {
    $source = Join-Path $root $name
    if (Test-Path $source) { Copy-Item $source -Destination $stage }
}
foreach ($name in @('assets', 'licenses')) {
    $source = Join-Path $root $name
    if (Test-Path $source) { Copy-Item $source -Destination $stage -Recurse }
}
$versionInfo = @(
    "Version: $Version",
    "Commit: $Commit",
    "Built: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss zzz')",
    'Credentials: not included; stored separately in the current user LocalAppData directory.'
)
[IO.File]::WriteAllLines((Join-Path $stage 'VERSION.txt'), $versionInfo, (New-Object Text.UTF8Encoding($false)))
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $archive
Write-Output "Release created: $stage"
Write-Output "Archive created: $archive"
