[CmdletBinding()]
param(
    [ValidateSet('Doctor', 'Drive', 'Local')]
    [string]$Mode = 'Doctor',

    [string]$WorkspaceId,

    [uri]$Endpoint = 'https://dailyapi.fabric.microsoft.com',

    [ValidateSet('ExpandedRead', 'UpdateReadback', 'MeasureEnrichmentRoundTrip')]
    [string]$Scenario = 'UpdateReadback',

    [string]$ExistingOntologyId,

    [switch]$AllowExistingMutation,

    [switch]$SkipLifecyclePreflight,

    [switch]$ProbeExistingDefinitions,

    [int]$TimeoutSeconds = 600,

    [string]$EvidenceRoot
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
if (-not $EvidenceRoot) {
    $EvidenceRoot = Join-Path $repoRoot 'artifacts\verify-ontology-sdk'
}

$runId = "$(Get-Date -AsUTC -Format 'yyyyMMddTHHmmssfffZ')-$($Mode.ToLowerInvariant())"
$evidenceDir = Join-Path $EvidenceRoot $runId
New-Item -ItemType Directory -Force -Path $evidenceDir | Out-Null

$summaryPath = Join-Path $evidenceDir 'summary.json'
$driverPath = Join-Path $evidenceDir 'driver.json'
$steps = [System.Collections.Generic.List[object]]::new()
$createdItemId = $null
$createdDisplayName = $null
$token = $null
$startedUtc = [DateTimeOffset]::UtcNow
$runFailure = $null

function Add-Step {
    param(
        [string]$Name,
        [bool]$Passed,
        [object]$Details
    )

    $script:steps.Add([ordered]@{
        name = $Name
        passed = $Passed
        timestampUtc = [DateTimeOffset]::UtcNow
        details = $Details
    })
}

function Protect-Text {
    param([string]$Text)

    if ([string]::IsNullOrEmpty($Text)) {
        return $Text
    }

    $safe = $Text
    if ($script:token) {
        $safe = $safe.Replace($script:token, '[REDACTED_TOKEN]')
    }

    $safe = $safe -replace '(?i)(authorization\s*[:=]\s*)(bearer|mwctoken)\s+\S+', '$1[REDACTED_TOKEN]'
    $safe = $safe -replace '\beyJ[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{10,}\.[A-Za-z0-9_-]{10,}\b', '[REDACTED_TOKEN]'
    return $safe
}

function Save-Summary {
    $payload = [ordered]@{
        schemaVersion = 1
        runId = $runId
        mode = $Mode
        scenario = if ($Mode -eq 'Drive') { $Scenario } else { $null }
        endpoint = $Endpoint.GetLeftPart([System.UriPartial]::Authority)
        workspaceId = $WorkspaceId
        existingOntologyId = $ExistingOntologyId
        createdItemId = $createdItemId
        startedUtc = $startedUtc
        completedUtc = [DateTimeOffset]::UtcNow
        passed = -not $script:runFailure
        error = if ($script:runFailure) {
            [ordered]@{
                type = $script:runFailure.GetType().FullName
                message = Protect-Text $script:runFailure.Message
            }
        } else {
            $null
        }
        steps = $steps
    }

    $payload | ConvertTo-Json -Depth 12 | Set-Content -Encoding utf8 $summaryPath
}

function Invoke-FabricRequest {
    param(
        [Parameter(Mandatory)][string]$Method,
        [Parameter(Mandatory)][uri]$Uri,
        [object]$Body
    )

    $parameters = @{
        Method = $Method
        Uri = $Uri
        Headers = @{ Authorization = "Bearer $script:token" }
        SkipHttpErrorCheck = $true
        MaximumRedirection = 5
    }

    if ($null -ne $Body) {
        $parameters.ContentType = 'application/json'
        $parameters.Body = $Body | ConvertTo-Json -Depth 20 -Compress
    }

    return Invoke-WebRequest @parameters
}

function Get-SafeResponseBody {
    param($Response)

    $content = Protect-Text ([string]$Response.Content)
    if ($content.Length -gt 4000) {
        return $content.Substring(0, 4000)
    }

    return $content
}

function Resolve-Location {
    param(
        [uri]$BaseUri,
        [string]$Location
    )

    if ([uri]::IsWellFormedUriString($Location, [System.UriKind]::Absolute)) {
        return [uri]$Location
    }

    return [uri]::new($BaseUri, $Location)
}

function Add-ResultPath {
    param([uri]$OperationUri)

    $builder = [System.UriBuilder]::new($OperationUri)
    $builder.Path = $builder.Path.TrimEnd('/') + '/result'
    return $builder.Uri
}

function Get-OntologyItems {
    $items = [System.Collections.Generic.List[object]]::new()
    $uri = [uri]"$($Endpoint.AbsoluteUri.TrimEnd('/'))/v1/workspaces/$WorkspaceId/items?type=Ontology"
    do {
        $response = Invoke-FabricRequest -Method Get -Uri $uri
        if ($response.StatusCode -lt 200 -or $response.StatusCode -ge 300) {
            throw "Ontology item listing failed with HTTP $($response.StatusCode): $(Get-SafeResponseBody $response)"
        }

        $body = $response.Content | ConvertFrom-Json
        foreach ($item in @($body.value)) {
            $items.Add($item)
        }

        $continuationUri = $body.PSObject.Properties['continuationUri']?.Value
        $continuationToken = $body.PSObject.Properties['continuationToken']?.Value
        if ($continuationUri) {
            $uri = [uri][string]$continuationUri
        }
        elseif ($continuationToken) {
            $tokenValue = [uri]::EscapeDataString([string]$continuationToken)
            $uri = [uri]"$($Endpoint.AbsoluteUri.TrimEnd('/'))/v1/workspaces/$WorkspaceId/items?type=Ontology&continuationToken=$tokenValue"
        }
        else {
            $uri = $null
        }
    } while ($uri)

    return @($items)
}

function Test-ExistingDefinitions {
    $results = @(Get-OntologyItems | ForEach-Object {
        $definitionUri = [uri]"$($Endpoint.AbsoluteUri.TrimEnd('/'))/v1/workspaces/$WorkspaceId/ontologies/$($_.id)/__private/definition?expand=true"
        $response = Invoke-FabricRequest -Method Get -Uri $definitionUri
        $message = $null
        if ($response.StatusCode -ge 300 -and $response.Content) {
            try {
                $errorBody = $response.Content | ConvertFrom-Json
                $message = if ($errorBody.message) {
                    [string]$errorBody.message
                } elseif ($errorBody.error.message) {
                    [string]$errorBody.error.message
                }
            }
            catch {
                $message = 'Unparsed error response.'
            }
        }

        [ordered]@{
            id = [string]$_.id
            displayName = [string]$_.displayName
            status = $response.StatusCode
            message = Protect-Text $message
        }
    })

    Add-Step 'existing-definition-probe' $true @{
        action = 'read-only'
        items = $results
        successfulCount = @($results | Where-Object { $_.status -ge 200 -and $_.status -lt 300 }).Count
    }
}

function Find-ExactCreatedItem {
    param([string]$DisplayName)

    $matches = @(Get-OntologyItems | Where-Object {
        $_.displayName -eq $DisplayName -and $_.type -eq 'Ontology'
    })
    if ($matches.Count -eq 1) {
        return [string]$matches[0].id
    }

    return $null
}

function Recover-ExactCreatedItem {
    param(
        [string]$DisplayName,
        [DateTimeOffset]$Deadline
    )

    $attemptCount = 0
    $lastDiscoveryError = $null
    do {
        $attemptCount++
        $itemId = $null
        try {
            $itemId = Find-ExactCreatedItem -DisplayName $DisplayName
            $lastDiscoveryError = $null
        }
        catch {
            $lastDiscoveryError = Protect-Text $_.Exception.Message
        }

        if ($itemId) {
            Add-Step 'item-create-recovery' $true @{
                displayName = $DisplayName
                itemId = $itemId
                attempts = $attemptCount
            }
            return $itemId
        }

        if ([DateTimeOffset]::UtcNow -lt $Deadline) {
            Start-Sleep -Seconds 5
        }
    } while ([DateTimeOffset]::UtcNow -lt $Deadline)

    Add-Step 'item-create-recovery' $false @{
        displayName = $DisplayName
        attempts = $attemptCount
        lastDiscoveryError = $lastDiscoveryError
    }
    return $null
}

function New-DisposableOntology {
    $script:createdDisplayName = "verify_ontology_sdk_$($runId -replace '[^A-Za-z0-9_]', '_')"
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds($TimeoutSeconds)
    $createUri = [uri]"$($Endpoint.AbsoluteUri.TrimEnd('/'))/v1/workspaces/$WorkspaceId/items"
    $response = Invoke-FabricRequest -Method Post -Uri $createUri -Body @{
        type = 'Ontology'
        displayName = $createdDisplayName
        description = 'Disposable Ontology SDK verification item'
    }

    Add-Step 'item-create-request' ($response.StatusCode -in 200, 201, 202) @{
        status = $response.StatusCode
        displayName = $createdDisplayName
        body = if ($response.StatusCode -ge 300) { Get-SafeResponseBody $response } else { $null }
    }

    if ($response.StatusCode -notin 200, 201, 202) {
        throw "Item creation failed with HTTP $($response.StatusCode): $(Get-SafeResponseBody $response)"
    }

    if ($response.StatusCode -in 200, 201) {
        try {
            $body = $response.Content | ConvertFrom-Json
            $script:createdItemId = [string]$body.id
            if (-not $createdItemId) {
                throw 'The item create response did not contain an id.'
            }
        }
        catch {
            $script:createdItemId = Recover-ExactCreatedItem -DisplayName $createdDisplayName -Deadline $deadline
            throw
        }

        return $createdItemId
    }

    try {
        $location = [string]$response.Headers.Location
        if (-not $location) {
            throw 'The item create LRO response did not contain Location.'
        }

        $operationUri = Resolve-Location -BaseUri $Endpoint -Location $location
        $pollCount = 0
        while ([DateTimeOffset]::UtcNow -lt $deadline) {
            $pollCount++
            $retryAfter = 5
            if ($response.Headers.'Retry-After') {
                [void][int]::TryParse([string]$response.Headers.'Retry-After', [ref]$retryAfter)
            }

            Start-Sleep -Seconds ([Math]::Max(1, [Math]::Min($retryAfter, 30)))
            $response = Invoke-FabricRequest -Method Get -Uri $operationUri
            $operation = if ($response.Content) { $response.Content | ConvertFrom-Json } else { $null }
            $status = [string]$operation.status
            Add-Step 'item-create-poll' ($response.StatusCode -ge 200 -and $response.StatusCode -lt 300) @{
                poll = $pollCount
                httpStatus = $response.StatusCode
                operationStatus = $status
                body = if ($status -eq 'Failed') { Get-SafeResponseBody $response } else { $null }
            }

            if ($status -eq 'Succeeded') {
                $resultLocation = [string]$response.Headers.Location
                $resultUri = if ($resultLocation) {
                    Resolve-Location -BaseUri $operationUri -Location $resultLocation
                } else {
                    Add-ResultPath -OperationUri $operationUri
                }
                $result = Invoke-FabricRequest -Method Get -Uri $resultUri
                if ($result.StatusCode -lt 200 -or $result.StatusCode -ge 300) {
                    throw "Item create result failed with HTTP $($result.StatusCode): $(Get-SafeResponseBody $result)"
                }

                $resultBody = $result.Content | ConvertFrom-Json
                $script:createdItemId = [string]$resultBody.id
                if (-not $createdItemId) {
                    throw 'The item create result did not contain an id.'
                }

                return $createdItemId
            }

            if ($status -eq 'Failed') {
                throw "Item creation LRO failed: $(Get-SafeResponseBody $response)"
            }
        }

        throw "Item creation LRO did not finish within $TimeoutSeconds seconds."
    }
    catch {
        $creationError = $_
        $script:createdItemId = Recover-ExactCreatedItem -DisplayName $createdDisplayName -Deadline $deadline
        throw $creationError
    }
}

function Remove-CreatedOntology {
    if (-not $script:createdItemId) {
        return
    }

    $deleteUri = [uri]"$($Endpoint.AbsoluteUri.TrimEnd('/'))/v1/workspaces/$WorkspaceId/items/$createdItemId"
    $response = Invoke-FabricRequest -Method Delete -Uri $deleteUri
    if ($response.StatusCode -eq 202) {
        $location = [string]$response.Headers.Location
        if (-not $location) {
            throw "Cleanup for item $createdItemId returned 202 without Location."
        }

        $operationUri = Resolve-Location -BaseUri $Endpoint -Location $location
        $deadline = [DateTimeOffset]::UtcNow.AddSeconds($TimeoutSeconds)
        do {
            Start-Sleep -Seconds 5
            $response = Invoke-FabricRequest -Method Get -Uri $operationUri
            $operation = if ($response.Content) { $response.Content | ConvertFrom-Json } else { $null }
            $status = [string]$operation.status
            if ($status -eq 'Failed') {
                throw "Cleanup LRO failed for item ${createdItemId}: $(Get-SafeResponseBody $response)"
            }
        } while ($status -ne 'Succeeded' -and [DateTimeOffset]::UtcNow -lt $deadline)

        if ($status -ne 'Succeeded') {
            throw "Cleanup LRO did not finish for item $createdItemId within $TimeoutSeconds seconds."
        }
    }

    $verify = Invoke-FabricRequest -Method Get -Uri $deleteUri
    $passed = $verify.StatusCode -eq 404
    Add-Step 'item-cleanup' $passed @{
        itemId = $createdItemId
        deleteStatus = $response.StatusCode
        verificationStatus = $verify.StatusCode
        body = if (-not $passed) { Get-SafeResponseBody $verify } else { $null }
    }
    if (-not $passed) {
        throw "Cleanup verification failed for item $createdItemId with HTTP $($verify.StatusCode)."
    }
}

function Invoke-DoctorChecks {
    if (-not $WorkspaceId) {
        throw '-WorkspaceId is required for Doctor and Drive.'
    }

    $accountJson = & az account show --output json 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "Azure CLI account lookup failed: $(Protect-Text ($accountJson | Out-String))"
    }

    $account = $accountJson | ConvertFrom-Json
    Add-Step 'azure-cli-account' $true @{
        cloudName = $account.environmentName
        tenantId = $account.tenantId
        subscriptionId = $account.id
    }

    $script:token = (& az account get-access-token `
        --resource 'https://api.fabric.microsoft.com' `
        --query accessToken `
        --output tsv 2>&1 | Out-String).Trim()
    if ($LASTEXITCODE -ne 0 -or -not $token) {
        throw 'Azure CLI could not acquire a Fabric token.'
    }
    Add-Step 'token-acquisition' $true @{ resource = 'https://api.fabric.microsoft.com' }

    $listUri = [uri]"$($Endpoint.AbsoluteUri.TrimEnd('/'))/v1/workspaces"
    $listResponse = Invoke-FabricRequest -Method Get -Uri $listUri
    $listPassed = $listResponse.StatusCode -ge 200 -and $listResponse.StatusCode -lt 300
    Add-Step 'endpoint-reachability' $listPassed @{
        uri = $listUri.AbsoluteUri
        status = $listResponse.StatusCode
        body = if (-not $listPassed) { Get-SafeResponseBody $listResponse } else { $null }
    }
    if (-not $listPassed) {
        throw "Fabric endpoint check failed with HTTP $($listResponse.StatusCode)."
    }

    $workspaceUri = [uri]"$($Endpoint.AbsoluteUri.TrimEnd('/'))/v1/workspaces/$WorkspaceId"
    $workspaceResponse = Invoke-FabricRequest -Method Get -Uri $workspaceUri
    $workspacePassed = $workspaceResponse.StatusCode -ge 200 -and $workspaceResponse.StatusCode -lt 300
    $workspace = if ($workspacePassed) { $workspaceResponse.Content | ConvertFrom-Json } else { $null }
    Add-Step 'workspace-access' $workspacePassed @{
        status = $workspaceResponse.StatusCode
        workspaceName = $workspace.displayName
        capacityId = $workspace.capacityId
        capacityRegion = $workspace.capacityRegion
        body = if (-not $workspacePassed) { Get-SafeResponseBody $workspaceResponse } else { $null }
    }
    if (-not $workspacePassed) {
        throw "Workspace check failed with HTTP $($workspaceResponse.StatusCode)."
    }

    $stale = @(Get-OntologyItems | Where-Object {
        $_.displayName -like 'definition_sdk_*' -or
        $_.displayName -like 'verify_ontology_sdk_*'
    } | ForEach-Object {
        [ordered]@{ id = $_.id; displayName = $_.displayName }
    })
    Add-Step 'stale-disposable-items' $true @{
        count = $stale.Count
        items = $stale
        action = 'reported-only'
    }

    if ($ProbeExistingDefinitions) {
        Test-ExistingDefinitions
    }
}

function Invoke-LocalProof {
    $project = Join-Path $repoRoot 'tests\Microsoft.Fabric.Ontology.Sdk.Tests\Microsoft.Fabric.Ontology.Sdk.Tests.csproj'
    $filter = @(
        'FullyQualifiedName~Get_Uses_Exact_Expanded_Route',
        'FullyQualifiedName~Immediate_Update_Reads_Back_Expanded_Model_Even_When_Only_Started_Is_Requested',
        'FullyQualifiedName~Started_Lro_Does_Not_Read_Result_Or_Expanded_Model_Until_Polled',
        'FullyQualifiedName~Accepted_Update_Polls_Only_Standard_Location_To_Final_Model',
        'FullyQualifiedName~Expanded_Readback_Uses_Get_Retries_Without_Replaying_Post'
    ) -join '|'
    $output = & dotnet test $project --configuration Release --filter $filter 2>&1 | Out-String
    $exitCode = $LASTEXITCODE
    Protect-Text $output | Set-Content -Encoding utf8 (Join-Path $evidenceDir 'local-test.log')
    Add-Step 'local-transport-proof' ($exitCode -eq 0) @{
        command = "dotnet test $project --configuration Release --filter <mapped-tests>"
        exitCode = $exitCode
    }
    if ($exitCode -ne 0) {
        throw "Mapped local tests failed with exit code $exitCode."
    }
}

function Invoke-Driver {
    param([string]$OntologyId)

    $project = Join-Path $PSScriptRoot 'driver\VerifyOntologySdk.csproj'
    $arguments = @(
        'run',
        '--project', $project,
        '--configuration', 'Release',
        '--',
        '--endpoint', $Endpoint.AbsoluteUri.TrimEnd('/'),
        '--workspace', $WorkspaceId,
        '--ontology', $OntologyId,
        '--scenario', $Scenario,
        '--evidence', $driverPath,
        '--timeout', $TimeoutSeconds
    )
    if ($ExistingOntologyId) {
        $arguments += '--existing'
    }
    if ($AllowExistingMutation) {
        $arguments += '--allow-existing-mutation'
    }

    $stdoutPath = Join-Path $evidenceDir 'driver.stdout.log'
    $stderrPath = Join-Path $evidenceDir 'driver.stderr.log'
    $process = $null
    $env:FABRIC_VERIFY_ACCESS_TOKEN = $token
    try {
        $startInfo = [System.Diagnostics.ProcessStartInfo]::new()
        $startInfo.FileName = 'dotnet'
        $startInfo.UseShellExecute = $false
        $startInfo.RedirectStandardOutput = $true
        $startInfo.RedirectStandardError = $true
        foreach ($argument in $arguments) {
            [void]$startInfo.ArgumentList.Add([string]$argument)
        }
        $process = [System.Diagnostics.Process]::new()
        $process.StartInfo = $startInfo
        if (-not $process.Start()) {
            throw 'The SDK verification driver did not start.'
        }

        $stdout = $process.StandardOutput.ReadToEndAsync()
        $stderr = $process.StandardError.ReadToEndAsync()
        $parentTimeoutSeconds = $TimeoutSeconds + 30
        if ($ExistingOntologyId -and $AllowExistingMutation) {
            $parentTimeoutSeconds += $TimeoutSeconds
        }
        $completed = $process.WaitForExit($parentTimeoutSeconds * 1000)
        if (-not $completed) {
            $process.Kill($true)
            $process.WaitForExit()
        }
        $output = (([string]$stdout.GetAwaiter().GetResult()) + ([string]$stderr.GetAwaiter().GetResult()))
        $exitCode = if ($completed) { $process.ExitCode } else { 124 }
    }
    finally {
        if ($process) {
            $process.Dispose()
        }
        Remove-Item Env:\FABRIC_VERIFY_ACCESS_TOKEN -ErrorAction SilentlyContinue
    }

    Protect-Text $output | Set-Content -Encoding utf8 (Join-Path $evidenceDir 'driver.log')
    Add-Step 'sdk-drive' ($exitCode -eq 0) @{
        scenario = $Scenario
        ontologyId = $OntologyId
        exitCode = $exitCode
        evidence = $driverPath
    }
    if ($exitCode -ne 0) {
        throw "SDK drive failed with exit code $exitCode. See driver.log and driver.json."
    }
}

try {
    if ($Mode -eq 'Local') {
        Invoke-LocalProof
    }
    else {
        Invoke-DoctorChecks

        if ($Mode -eq 'Doctor') {
            if (-not $SkipLifecyclePreflight) {
                [void](New-DisposableOntology)
            }
        }
        else {
            if ($Scenario -eq 'MeasureEnrichmentRoundTrip' -and $ExistingOntologyId) {
                throw 'MeasureEnrichmentRoundTrip is allowed only on an item created by this run.'
            }
            if ($ExistingOntologyId -and $Scenario -ne 'ExpandedRead' -and -not $AllowExistingMutation) {
                throw 'Mutating an existing ontology requires -AllowExistingMutation.'
            }

            $ontologyId = if ($ExistingOntologyId) {
                [void][guid]::Parse($ExistingOntologyId)
                $ExistingOntologyId
            } else {
                New-DisposableOntology
            }
            Invoke-Driver -OntologyId $ontologyId
        }
    }
}
catch {
    $runFailure = $_.Exception
}
finally {
    try {
        Remove-CreatedOntology
    }
    catch {
        if ($runFailure) {
            $runFailure = [AggregateException]::new($runFailure, $_.Exception)
        }
        else {
            $runFailure = $_.Exception
        }
    }

    $token = $null
    Remove-Item Env:\FABRIC_VERIFY_ACCESS_TOKEN -ErrorAction SilentlyContinue
    Save-Summary
}

Write-Host "Evidence: $evidenceDir"
if ($runFailure) {
    throw $runFailure
}

Write-Host "$Mode verification passed."
