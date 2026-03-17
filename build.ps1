#!/usr/bin/env pwsh
# Build and test script for Microsoft FabricIQ Ontology SDK

$ErrorActionPreference = "Stop"

Write-Host "=== Building solution ===" -ForegroundColor Cyan
dotnet build Microsoft.FabricIQ.Ontology.sln --configuration Release
if ($LASTEXITCODE -ne 0) { throw "Build failed!" }

Write-Host ""
Write-Host "=== Verifying format and analyzers ===" -ForegroundColor Cyan
dotnet format Microsoft.FabricIQ.Ontology.sln --verify-no-changes --severity warn
if ($LASTEXITCODE -ne 0) { throw "Format/analyzer verification failed!" }

Write-Host ""
Write-Host "=== Running tests ===" -ForegroundColor Cyan
dotnet test Microsoft.FabricIQ.Ontology.sln --configuration Release --no-build
if ($LASTEXITCODE -ne 0) { throw "Tests failed!" }

Write-Host ""
Write-Host "=== Packing NuGet package ===" -ForegroundColor Cyan
dotnet pack src/Microsoft.FabricIQ.Ontology/Microsoft.FabricIQ.Ontology.csproj --configuration Release --no-build --output artifacts
if ($LASTEXITCODE -ne 0) { throw "Pack failed!" }

Write-Host ""
Write-Host "=== Build, test, and pack completed successfully ===" -ForegroundColor Green
