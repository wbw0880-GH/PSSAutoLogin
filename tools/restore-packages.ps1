$ErrorActionPreference = 'Stop'
$packages = @(
    @{ Name = 'opencvsharp4'; Version = '4.13.0.20261107' },
    @{ Name = 'opencvsharp4.runtime.win.slim'; Version = '4.13.0.20261107' },
    @{ Name = 'system.memory'; Version = '4.6.3' },
    @{ Name = 'system.buffers'; Version = '4.6.1' },
    @{ Name = 'system.numerics.vectors'; Version = '4.6.1' },
    @{ Name = 'system.runtime.compilerservices.unsafe'; Version = '6.1.2' }
)
$root = Join-Path (Split-Path $PSScriptRoot -Parent) 'packages'
New-Item -ItemType Directory -Force -Path $root | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem

foreach ($package in $packages) {
    $name = $package.Name
    $version = $package.Version
    $destination = Join-Path $root "$name.$version"
    if (Test-Path $destination) { continue }
    $download = Join-Path $root "$name.$version.nupkg"
    $uri = "https://api.nuget.org/v3-flatcontainer/$name/$version/$name.$version.nupkg"
    $success = $false
    for ($attempt = 1; $attempt -le 4 -and -not $success; $attempt++) {
        try {
            Invoke-WebRequest -Uri $uri -OutFile $download
            [IO.Compression.ZipFile]::ExtractToDirectory($download, $destination)
            $success = $true
        } catch {
            if (Test-Path $destination) { Remove-Item $destination -Recurse -Force }
            if ($attempt -eq 4) { throw }
            Start-Sleep -Seconds 2
        } finally {
            if (Test-Path $download) { Remove-Item $download -Force }
        }
    }
}
