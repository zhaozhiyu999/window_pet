param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug",
    [switch]$NoBuild
)

$ErrorActionPreference = "Stop"

$project = Join-Path $PSScriptRoot "src\WoXDesktopPet\WoXDesktopPet.csproj"
$sdks = dotnet --list-sdks

if (-not $sdks) {
    Write-Host "No .NET SDK was found on this machine." -ForegroundColor Yellow
    Write-Host "Install .NET 8 SDK, then run this script again:" -ForegroundColor Yellow
    Write-Host "https://dotnet.microsoft.com/download/dotnet/8.0"
    exit 1
}

if ($NoBuild) {
    dotnet run --no-build --configuration $Configuration --project $project
    exit $LASTEXITCODE
}

dotnet run --configuration $Configuration --project $project
