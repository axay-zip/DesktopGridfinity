param(
    [string]$OutputDir = (Join-Path (Split-Path -Parent $PSScriptRoot) 'dist')
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
$appProj = Join-Path $repoRoot 'src\DesktopGridfinity.App\DesktopGridfinity.App.csproj'
$setupProj = Join-Path $repoRoot 'src\DesktopGridfinity.Setup\DesktopGridfinity.Setup.csproj'
$payloadDir = Join-Path $repoRoot 'src\DesktopGridfinity.Setup\Payload'
$payloadZip = Join-Path $payloadDir 'app-payload.zip'
$tempAppOut = Join-Path $env:TEMP "DesktopGridfinity_AppOut_$([guid]::NewGuid().ToString('N'))"

try {
    Write-Host '1/3 Publishing DesktopGridfinity.App (Release, no PDBs)...'
    & dotnet publish $appProj -c Release -r win-x64 --self-contained false -p:DebugType=none -o $tempAppOut
    if ($LASTEXITCODE -ne 0) { throw 'App publish failed.' }

    Write-Host '2/3 Packaging embedded app-payload.zip...'
    New-Item -ItemType Directory -Force -Path $payloadDir | Out-Null
    if (Test-Path $payloadZip) { Remove-Item $payloadZip -Force }
    Compress-Archive -Path (Join-Path $tempAppOut '*') -DestinationPath $payloadZip -CompressionLevel Optimal

    Write-Host '3/3 Publishing compressed self-contained DesktopGridfinity-Setup.exe...'
    New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
    & dotnet publish $setupProj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o $OutputDir
    if ($LASTEXITCODE -ne 0) { throw 'Setup publish failed.' }

    $setupExe = Join-Path $OutputDir 'DesktopGridfinity-Setup.exe'
    Write-Host "Dedicated installer ready: $setupExe"
}
finally {
    if (Test-Path $tempAppOut) { Remove-Item $tempAppOut -Recurse -Force -ErrorAction SilentlyContinue }
    if (Test-Path $payloadZip) { Remove-Item $payloadZip -Force -ErrorAction SilentlyContinue }
}
