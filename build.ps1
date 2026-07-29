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
    [switch]$SkipPack,

    # Insider/ADO builds set this to compile and validate the TMDL++/TMSL++ parser against the
    # private TOM++ engine. Off by default so public CI and external contributors can build the
    # rest of the SDK without the private Ontology_PublicPackages feed.
    [switch]$OntologyEngine
)

$ErrorActionPreference = "Stop"
$testResultsDirectory = "artifacts/test-results"
$testProxyFeed = "https://pkgs.dev.azure.com/azure-sdk/public/_packaging/azure-sdk-for-net/nuget/v3/index.json"

# Exposed as an environment variable so MSBuild picks it up as a global property for every
# dotnet invocation below (restore/build/test/pack) AND for `dotnet format`, which has no
# -p: switch. Off by default (see the OntologyEngineAvailable gate in the csproj files).
if ($OntologyEngine) {
    $env:OntologyEngineAvailable = "true"
}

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
        -Command "dotnet restore Microsoft.Fabric.Ontology.Sdk.sln" `
        -ErrorMessage "Restore failed."
}

if ($RunE2EPlayback) {
    Invoke-DotNetStep -Title "Restoring local tools" `
    -Command "dotnet tool restore --add-source $testProxyFeed --ignore-failed-sources" `
        -ErrorMessage "Local tool restore failed."
}

if (-not $SkipLint) {
    $lintTarget = if ($SkipTests) { "src/Microsoft.Fabric.Ontology.Sdk/Microsoft.Fabric.Ontology.Sdk.csproj" } else { "Microsoft.Fabric.Ontology.Sdk.sln" }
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
    $buildTarget = if ($SkipTests) { "src/Microsoft.Fabric.Ontology.Sdk/Microsoft.Fabric.Ontology.Sdk.csproj" } else { "Microsoft.Fabric.Ontology.Sdk.sln" }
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

    $unitCommand = "dotnet test tests/Microsoft.Fabric.Ontology.Sdk.Tests/Microsoft.Fabric.Ontology.Sdk.Tests.csproj --configuration $Configuration --results-directory $testResultsDirectory --logger ""trx;LogFileName=unit-test-results.trx"""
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
        $e2eCommand = "dotnet test tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests.csproj --configuration $Configuration --settings tests/Microsoft.Fabric.Ontology.Sdk.E2E.Tests/e2e.playback.runsettings --results-directory $testResultsDirectory --logger ""trx;LogFileName=e2e-playback-test-results.trx"""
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
    $packCommand = "dotnet pack src/Microsoft.Fabric.Ontology.Sdk/Microsoft.Fabric.Ontology.Sdk.csproj --configuration $Configuration --output artifacts"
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