# Tertemiz.exe'yi yeniden üretir: önce testler, sonra program. Bir şey ters giderse eski program yerinde kalır.
# Kökteki derle.cmd çağırır.
param(
    # .NET kurulu olmayan bilgisayarda da çalışan büyük sürüm: Tertemiz-tek-basina.exe
    [switch]$TekBasina
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
Set-Location (Split-Path $PSScriptRoot)
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'

function Stop-Build([string]$message) {
    Write-Host "`n$message"
    exit 1
}

$dotnet = Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet\dotnet.exe'
if (-not (Test-Path $dotnet)) {
    $dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
}
if (-not $dotnet -or -not ((& $dotnet --list-sdks) -match '^10\.')) {
    Stop-Build ".NET 10 SDK bulunamadı. Kurduktan sonra yeniden dene:`nhttps://dotnet.microsoft.com/download/dotnet/10.0"
}

Write-Host '1/2  Testler çalışıyor...'
& $dotnet test tests\Tertemiz.Tests -v q
if ($LASTEXITCODE -ne 0) {
    Stop-Build 'Testler geçmedi, program üretilmedi.'
}

Write-Host '2/2  Program üretiliyor...'
$name = if ($TekBasina) { 'Tertemiz-tek-basina' } else { 'Tertemiz' }
$kind = if ($TekBasina) {
    '--self-contained', 'true', '-p:IncludeNativeLibrariesForSelfExtract=true', '-p:EnableCompressionInSingleFile=true'
} else {
    '--self-contained', 'false'
}
& $dotnet publish src\Tertemiz.App -c Release -r win-x64 @kind -p:PublishSingleFile=true -p:DebugType=embedded -o "cikti\$name" -v q
if ($LASTEXITCODE -ne 0) {
    Stop-Build 'Program üretilemedi.'
}

try {
    Copy-Item "cikti\$name\Tertemiz.exe" "$name.exe" -Force
} catch {
    Stop-Build "$name.exe değiştirilemedi. Program açıksa kapatıp yeniden dene."
}

$file = Get-Item "$name.exe"
Write-Host ("`nHazır: {0} ({1:N1} MB)" -f $file.FullName, ($file.Length / 1MB))
