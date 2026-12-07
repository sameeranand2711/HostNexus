$ErrorActionPreference = "Stop"

Write-Host "Running PackageConsumer integration test"
Write-Host "=========================================="

# Change to PackageConsumer directory
Set-Location "$PSScriptRoot\PackageConsumer"

# Use a fresh isolated NuGet cache
$env:NUGET_PACKAGES = "$(Get-Location)\.nuget-cache"

# Clean any previous cache
if (Test-Path .nuget-cache) {
    Remove-Item -Recurse -Force .nuget-cache
}

Write-Host "Restoring packages from local feed..."
dotnet restore

Write-Host "Building package consumer..."
dotnet build --no-restore

Write-Host "Running package consumer tests..."
dotnet run --no-build

Write-Host ""
Write-Host "Package consumer test completed successfully!"
