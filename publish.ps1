# Publishes Swiper as a self-contained, single-file x64 executable.
# Usage:  .\publish.ps1         -> Swiper.exe at the project root + Versions\Archive\Swiper-<version>.exe
#         .\publish.ps1 -Test   -> build into dist\test only (nothing archived)
# Refuses a version that's already in Versions\Archive: raise <Version> in the csproj first.
param([switch]$Test)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$proj = Join-Path $root "src\Swiper\Swiper.csproj"
$dotnet = "C:\Program Files\dotnet\dotnet.exe" # the x86 dotnet on PATH has no SDK
$version = ([xml](Get-Content $proj)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
$archive = Join-Path $root "Versions\Archive\Swiper-$version.exe"
if (-not $Test -and (Test-Path $archive)) { throw "Version $version is already archived. Raise <Version> in the csproj, then publish again." }

$out = Join-Path $root ($(if ($Test) { "dist\test" } else { "dist" }))
& $dotnet publish $proj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o $out
if ($LASTEXITCODE -ne 0) { throw "publish failed" }

$exe = Join-Path $out "Swiper.exe"
if (-not $Test) {
    New-Item -ItemType Directory -Force (Split-Path $archive) | Out-Null
    Copy-Item $exe $archive
    Copy-Item $exe (Join-Path $root "Swiper.exe")
}
$size = [math]::Round((Get-Item $exe).Length / 1MB, 1)
Write-Host "Done: $exe ($size MB), version $version" -ForegroundColor Green
