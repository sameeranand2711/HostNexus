#!/bin/bash
set -e

echo "Running package-consumer integration test"
echo "=========================================="

# Change to package-consumer directory
cd "$(dirname "$0")/package-consumer"

# Use a fresh isolated NuGet cache
export NUGET_PACKAGES="$(pwd)/.nuget-cache"

# Clean any previous cache
rm -rf .nuget-cache

echo "Restoring packages from local feed..."
dotnet restore

echo "Building package consumer..."
dotnet build --no-restore

echo "Running package consumer tests..."
dotnet run --no-build

echo ""
echo "Package consumer test completed successfully!"
