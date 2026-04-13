#!/usr/bin/env pwsh
# Build/test/pack entrypoint for local and CI usage.

[CmdletBinding()]
param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release",

    [switch]$NoRestore,
    [switch]$SkipLint,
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

if (-not $SkipLint) {
<<<<<<< Updated upstream
    $lintTarget = if ($SkipTests) { "src/Microsoft.FabricIQ.Ontology/Microsoft.FabricIQ.Ontology.csproj" } else { "Microsoft.FabricIQ.Ontology.sln" }
=======
    $lintTarget = if ($SkipTests) { "src/Microsoft.Fabric.Ontology.Sdk/Microsoft.Fabric.Ontology.Sdk.csproj" } else { "Microsoft.Fabric.Ontology.Sdk.sln" }
>>>>>>> Stashed changes
    $lintCommand = "dotnet format $lintTarget --severity warn"

    # Keep CI strict while making local builds frictionless across platforms.
    if ($env:CI -eq "true") {
        $lintCommand += " --verify-no-changes"
    }

    if ($NoRestore) {
        $lintCommand += " --no-restore"
    }

    Invoke-DotNetStep -Title "Verifying format and analyzers" `
        -Command $lintCommand `
        -ErrorMessage "Format/analyzer verification failed."
}

if (-not $SkipBuild) {
    # When tests are skipped, build only the src project to avoid needing test-only dependencies.
<<<<<<< Updated upstream
    $buildTarget = if ($SkipTests) { "src/Microsoft.FabricIQ.Ontology/Microsoft.FabricIQ.Ontology.csproj" } else { "Microsoft.FabricIQ.Ontology.sln" }
=======
    $buildTarget = if ($SkipTests) { "src/Microsoft.Fabric.Ontology.Sdk/Microsoft.Fabric.Ontology.Sdk.csproj" } else { "Microsoft.Fabric.Ontology.Sdk.sln" }
>>>>>>> Stashed changes
    $buildCommand = "dotnet build $buildTarget --configuration $Configuration"
    if ($NoRestore) {
        $buildCommand += " --no-restore"
    }

    Invoke-DotNetStep -Title "Building $(if ($SkipTests) { 'src project' } else { 'solution' })" `
        -Command $buildCommand `
        -ErrorMessage "Build failed."
}

if (-not $SkipTests) {
    New-Item -ItemType Directory -Path $testResultsDirectory -Force | Out-Null

    $unitCommand = "dotnet test tests/Microsoft.FabricIQ.Ontology.Tests/Microsoft.FabricIQ.Ontology.Tests.csproj --configuration $Configuration --results-directory $testResultsDirectory --logger ""trx;LogFileName=unit-test-results.trx"""
    if (-not $SkipBuild) {
        $unitCommand += " --no-build"
    }
    if ($NoRestore) {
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
        if ($NoRestore) {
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
    if ($NoRestore) {
        $packCommand += " --no-restore"
    }

    Invoke-DotNetStep -Title "Packing NuGet package" `
        -Command $packCommand `
        -ErrorMessage "Pack failed."
}

Write-Host ""
Write-Host "=== Completed successfully ===" -ForegroundColor Green