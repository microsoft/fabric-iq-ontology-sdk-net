#!/usr/bin/env pwsh
# Build/test/pack entrypoint for local and CI usage.

[CmdletBinding()]
param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release",

    [switch]$NoRestore,
    [switch]$SkipBuild,
    [switch]$SkipTests,
    [switch]$RunE2EPlayback,
    [switch]$SkipPack
)

$ErrorActionPreference = "Stop"
$testResultsDirectory = "artifacts/test-results"
$testProxyFeed = "https://pkgs.dev.azure.com/azure-sdk/public/_packaging/azure-sdk-for-net/nuget/v3/index.json"

function Invoke-DotNetStep {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Title,
        [Parameter(Mandatory = $true)]
        [string]$Command,
        [Parameter(Mandatory = $true)]
        [string]$ErrorMessage
    )

    Write-Host ""
    Write-Host "=== $Title ===" -ForegroundColor Cyan
    Invoke-Expression $Command
    if ($LASTEXITCODE -ne 0) {
        throw $ErrorMessage
    }
}

if (-not $NoRestore) {
    Invoke-DotNetStep -Title "Restoring solution" `
        -Command "dotnet restore Microsoft.FabricIQ.Ontology.sln" `
        -ErrorMessage "Restore failed."
}

if ($RunE2EPlayback) {
    Invoke-DotNetStep -Title "Restoring local tools" `
    -Command "dotnet tool restore --add-source $testProxyFeed --ignore-failed-sources" `
        -ErrorMessage "Local tool restore failed."
}

if (-not $SkipBuild) {
    $buildCommand = "dotnet build Microsoft.FabricIQ.Ontology.sln --configuration $Configuration"
    if (-not $NoRestore) {
        $buildCommand += " --no-restore"
    }

    Invoke-DotNetStep -Title "Building solution" `
        -Command $buildCommand `
        -ErrorMessage "Build failed."
}

if (-not $SkipTests) {
    New-Item -ItemType Directory -Path $testResultsDirectory -Force | Out-Null

    $unitCommand = "dotnet test tests/Microsoft.FabricIQ.Ontology.Tests/Microsoft.FabricIQ.Ontology.Tests.csproj --configuration $Configuration --results-directory $testResultsDirectory --logger ""trx;LogFileName=unit-test-results.trx"""
    if (-not $SkipBuild) {
        $unitCommand += " --no-build"
    }
    if (-not $NoRestore) {
        $unitCommand += " --no-restore"
    }

    Invoke-DotNetStep -Title "Running unit tests" `
        -Command $unitCommand `
        -ErrorMessage "Unit tests failed."

    if ($RunE2EPlayback) {
        $e2eCommand = "dotnet test tests/Microsoft.FabricIQ.Ontology.E2E.Tests/Microsoft.FabricIQ.Ontology.E2E.Tests.csproj --configuration $Configuration --settings tests/Microsoft.FabricIQ.Ontology.E2E.Tests/e2e.playback.runsettings --results-directory $testResultsDirectory --logger ""trx;LogFileName=e2e-playback-test-results.trx"""
        if (-not $SkipBuild) {
            $e2eCommand += " --no-build"
        }
        if (-not $NoRestore) {
            $e2eCommand += " --no-restore"
        }

        Invoke-DotNetStep -Title "Running E2E playback tests" `
            -Command $e2eCommand `
            -ErrorMessage "E2E playback tests failed."
    }
}

if (-not $SkipPack) {
    $packCommand = "dotnet pack src/Microsoft.FabricIQ.Ontology/Microsoft.FabricIQ.Ontology.csproj --configuration $Configuration --output artifacts"
    if (-not $SkipBuild) {
        $packCommand += " --no-build"
    }
    if (-not $NoRestore) {
        $packCommand += " --no-restore"
    }

    Invoke-DotNetStep -Title "Packing NuGet package" `
        -Command $packCommand `
        -ErrorMessage "Pack failed."
}

Write-Host ""
Write-Host "=== Completed successfully ===" -ForegroundColor Green
