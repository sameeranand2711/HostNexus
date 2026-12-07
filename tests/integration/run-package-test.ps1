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
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "Building package consumer..."
dotnet build --no-restore
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "Running package consumer tests..."
dotnet run --no-build
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host ""
Write-Host "Package consumer test completed successfully!"
