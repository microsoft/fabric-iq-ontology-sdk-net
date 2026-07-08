# capture-v4-definition.ps1
#
# Phase 0 preflight for the TMSL++ (ontology v2) SDK migration: capture a REAL
# TMSL++ definition document from a live, v2-enabled environment so we can validate
# the SDK codec/mapper (Tmsl/TmslModels.cs, Tmsl/OntologyTmslMapper.cs) against the
# actual server shape — instead of our synthesized golden sample.
#
# Follows workload-digitaloperations/.github/skills/mwc-workload-api-testing/SKILL.md.
#
# This CANNOT run on a machine without network+auth to the target tenant. Run it on a
# devbox with access to a prepared EDOG / CST / Daily environment.
#
# It performs, end to end:
#   1. AAD token via device-code flow (PBI Gateway app — required for MWC tokens)
#   2. Create an Ontology item via the Fabric Public API + poll the LRO
#   3. Mint an MWC token from the SSP
#   4. POST a small TMSL++ doc (tables + entities + relationship) to the v4 endpoint
#   5. GET it back and save verbatim to golden-samples\real-v4-<env>.json
#   6. Probe whether the Fabric Public API getDefinition returns a model.bim part
#      (this is the surface our SDK actually targets — see the plan's section 0)
#   7. Optionally clean up the created item (-Cleanup)
#
# Usage (EDOG example):
#   pwsh ./capture-v4-definition.ps1 -Environment EDOG `
#       -TenantId <guid> -CapacityId <guid> -WorkspaceId <guid>
#
#   # Reuse an existing item instead of creating one:
#   pwsh ./capture-v4-definition.ps1 -Environment EDOG -TenantId <g> -CapacityId <g> `
#       -WorkspaceId <g> -ItemId <existing-ontology-guid> -SkipCreate
#
#   # PROD/Daily read-only investigation: pass -SkipPost so we never write TMSL.
#
# Nothing here is secret at rest — but the acquired tokens ARE sensitive. Do not
# commit any captured token or paste it into chat. Golden JSON is safe to keep.

[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('EDOG', 'CST', 'MSIT', 'Daily', 'PROD')]
    [string]$Environment,

    [Parameter(Mandatory)][string]$TenantId,
    [Parameter(Mandatory)][string]$CapacityId,
    [Parameter(Mandatory)][string]$WorkspaceId,

    # Reuse an existing Ontology item instead of creating one.
    [string]$ItemId,
    [switch]$SkipCreate,

    # Skip the write (POST) — e.g. PROD read-only, or when the item already has a def.
    [switch]$SkipPost,

    # Delete the created item at the end (only deletes items THIS script created).
    [switch]$Cleanup,

    # Overrides for environment endpoints (only needed for CST / regional Daily).
    # CST: pass the redirect host from your checkout release Variables tab.
    # Daily: pass the regional redirect host matching your capacity's home region.
    [string]$FabricApiOverride,
    [string]$SspHostOverride,

    # PBI Gateway public client — REQUIRED for MWC token minting. Do not change
    # unless you know the SSP will accept your app id.
    [string]$ClientId = 'ea0616ba-638b-4df5-95b9-636659ae5121',

    [string]$OutDir = "$PSScriptRoot\golden-samples"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# ----------------------------------------------------------------------------------
# Environment endpoint table (from mwc-workload-api-testing SKILL.md).
# For CST the Fabric API + SSP share a per-cluster redirect host (pass -*Override).
# For Daily the redirect host is regional (pass -*Override) — or discover it from
# GET {fabricApi}/v1/workspaces/{ws} -> capacityRegion.
# ----------------------------------------------------------------------------------
$envTable = @{
    EDOG = @{
        FabricApi = 'https://powerbiapi.analysis-df.windows.net'
        SspHost   = 'https://biazure-int-edog-redirect.analysis-df.windows.net'
        Authority = 'https://login.windows-ppe.net'
        Scope     = 'https://analysis.windows-int.net/powerbi/api/.default'
    }
    CST  = @{
        FabricApi = $FabricApiOverride
        SspHost   = if ($SspHostOverride) { $SspHostOverride } else { $FabricApiOverride }
        Authority = 'https://login.windows-ppe.net'
        Scope     = 'https://analysis.windows-int.net/powerbi/api/.default'
    }
    MSIT = @{
        FabricApi = 'https://biazure-int-msit-redirect.analysis-df.windows.net'
        SspHost   = 'https://biazure-int-msit-redirect.analysis-df.windows.net'
        Authority = 'https://login.windows-ppe.net'
        Scope     = 'https://analysis.windows-int.net/powerbi/api/.default'
    }
    Daily = @{
        # Regional redirect host — override with your capacity's region, e.g.
        # https://wabi-daily-us-east2-redirect.analysis.windows.net
        FabricApi = $FabricApiOverride
        SspHost   = if ($SspHostOverride) { $SspHostOverride } else { $FabricApiOverride }
        Authority = 'https://login.microsoftonline.com'
        Scope     = 'https://analysis.windows.net/powerbi/api/.default'
    }
    PROD = @{
        FabricApi = 'https://api.fabric.microsoft.com'
        SspHost   = 'https://api.fabric.microsoft.com'
        Authority = 'https://login.microsoftonline.com'
        Scope     = 'https://analysis.windows.net/powerbi/api/.default'
    }
}

$cfg = $envTable[$Environment]
if ($FabricApiOverride) { $cfg.FabricApi = $FabricApiOverride }
if ($SspHostOverride)   { $cfg.SspHost   = $SspHostOverride }

if ([string]::IsNullOrWhiteSpace($cfg.FabricApi)) {
    throw "No Fabric API host for '$Environment'. Pass -FabricApiOverride (CST/Daily require it)."
}
if ([string]::IsNullOrWhiteSpace($cfg.SspHost)) {
    throw "No SSP host for '$Environment'. Pass -SspHostOverride."
}

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$envTag = $Environment.ToLowerInvariant()

function Write-Step($n, $msg) { Write-Host "`n[$n] $msg" -ForegroundColor Cyan }

# ==================================================================================
# Step 1 — AAD token via device-code flow
# ==================================================================================
Write-Step 1 "Acquire AAD bearer token (device-code, PBI Gateway app)"

$dcBody = @{ client_id = $ClientId; scope = "$($cfg.Scope) offline_access" }
$dcResp = Invoke-RestMethod -Method Post `
    -Uri "$($cfg.Authority)/$TenantId/oauth2/v2.0/devicecode" -Body $dcBody

Write-Host "  Go to : $($dcResp.verification_uri)" -ForegroundColor Yellow
Write-Host "  Code  : $($dcResp.user_code)" -ForegroundColor Yellow
Write-Host "  Sign in as your PPE/prod user, then press Enter here to continue..." -ForegroundColor Yellow
[void](Read-Host)

$tokenBody = @{
    grant_type  = 'urn:ietf:params:oauth:grant-type:device_code'
    client_id   = $ClientId
    device_code = $dcResp.device_code
}

$bearerToken = $null
for ($i = 0; $i -lt 12 -and -not $bearerToken; $i++) {
    try {
        $tokenResp = Invoke-RestMethod -Method Post `
            -Uri "$($cfg.Authority)/$TenantId/oauth2/v2.0/token" -Body $tokenBody
        $bearerToken = $tokenResp.access_token
    } catch {
        $err = $_.ErrorDetails.Message
        if ($err -and $err -match 'authorization_pending') {
            Start-Sleep -Seconds ([Math]::Max([int]$dcResp.interval, 3))
        } else {
            throw
        }
    }
}
if (-not $bearerToken) { throw "Device-code sign-in did not complete in time. Re-run." }
Write-Host "  Token acquired (expires ~$([int]$tokenResp.expires_in)s)." -ForegroundColor Green

$aadHeaders = @{ Authorization = "Bearer $bearerToken" }

# ==================================================================================
# Step 2 — Create an Ontology item (Fabric Public API) + poll LRO
# ==================================================================================
if (-not $SkipCreate -and -not $ItemId) {
    Write-Step 2 "Create Ontology item via Fabric Public API"

    $name = "TmslPpCapture_$(Get-Date -Format 'yyyyMMdd_HHmmss')"
    $createBody = @{ type = 'Ontology'; displayName = $name } | ConvertTo-Json

    $createResp = Invoke-WebRequest -Method Post -UseBasicParsing `
        -Uri "$($cfg.FabricApi)/v1/workspaces/$WorkspaceId/items" `
        -Headers $aadHeaders -ContentType 'application/json' -Body $createBody

    Write-Host "  HTTP $($createResp.StatusCode) — $name" -ForegroundColor DarkGray

    if ($createResp.StatusCode -eq 202) {
        $opUrl = [string]$createResp.Headers['Location']
        $retryAfter = [string]$createResp.Headers['Retry-After']
        $sleep = 25; [void][int]::TryParse($retryAfter, [ref]$sleep)
        Write-Step 3 "Poll create LRO ($opUrl)"
        for ($i = 0; $i -lt 12; $i++) {
            Start-Sleep -Seconds ([Math]::Max($sleep, 1))
            $status = Invoke-RestMethod -Uri $opUrl -Headers $aadHeaders
            Write-Host "  status=$($status.status)" -ForegroundColor DarkGray
            if ($status.status -eq 'Succeeded') {
                $result = Invoke-RestMethod -Uri "$opUrl/result" -Headers $aadHeaders
                $ItemId = $result.id; break
            }
            if ($status.status -eq 'Failed') { throw "Item creation failed: $($status | ConvertTo-Json -Depth 6)" }
        }
    } else {
        $body = $createResp.Content | ConvertFrom-Json
        $ItemId = $body.id
    }
    if (-not $ItemId) { throw "Could not resolve created item id." }
    $script:CreatedItem = $true
    Write-Host "  Item id: $ItemId" -ForegroundColor Green
} else {
    if (-not $ItemId) { throw "-SkipCreate requires -ItemId." }
    Write-Host "`n[2] Reusing existing item: $ItemId" -ForegroundColor Cyan
    $script:CreatedItem = $false
}

# ==================================================================================
# Step 4 — Mint an MWC token from the SSP
# ==================================================================================
Write-Step 4 "Mint MWC token from SSP"

$mwcBody = @{
    capacityObjectId  = $CapacityId
    workspaceObjectId = $WorkspaceId
    workloadType      = 'DO'
    artifacts         = @(@{ artifactType = 'Ontology'; artifactObjectId = $ItemId })
} | ConvertTo-Json -Depth 5

$mwcResp = Invoke-RestMethod -Method Post `
    -Uri "$($cfg.SspHost)/metadata/v201606/generatemwctokenv2" `
    -ContentType 'application/json' `
    -Headers @{ Authorization = "Bearer $bearerToken" } -Body $mwcBody

$mwcToken      = $mwcResp.Token
$targetUriHost = [string]$mwcResp.TargetUriHost
if (-not $mwcToken -or -not $targetUriHost) {
    throw "MWC token/TargetUriHost missing. If 401: wrong AAD app — must be PBI Gateway ($ClientId)."
}
Write-Host "  TargetUriHost: $targetUriHost" -ForegroundColor Green

$mwcHeaders = @{ Authorization = "MwcToken $mwcToken"; 'Content-Type' = 'application/json' }
$defUrl = "https://$targetUriHost/webapi/capacities/$CapacityId/workloads/DO/DigitalOperationsService/automatic/v4/workspaces/$WorkspaceId/ontologies/$ItemId/definition"

# ==================================================================================
# Step 5 — POST a small TMSL++ doc (tables + entities + relationship)
# Mirrors the E2E Holidays/Holiday scenario so the shape matches our tests.
# ==================================================================================
if (-not $SkipPost) {
    Write-Step 5 "POST TMSL++ definition to v4 endpoint"

    # NOTE: sourceColumn is included per the skill example — one thing to verify is
    # whether the SDK codec needs to model columns[].sourceColumn (it currently
    # models name/dataType only). partitions kept minimal on purpose.
    $tmsl = @{
        compatibilityLevel = 1605
        model = @{
            culture = 'en-US'
            defaultPowerBIDataSourceVersion = 'powerBI_V3'
            tables = @(
                @{
                    name = 'Holidays'
                    columns = @(
                        @{ name = 'CountryOrRegion'; dataType = 'string'; sourceColumn = 'CountryOrRegion' },
                        @{ name = 'RelatedCountryOrRegion'; dataType = 'string'; sourceColumn = 'RelatedCountryOrRegion' }
                    )
                    partitions = @(
                        @{
                            name = 'Holidays'
                            source = @{ type = 'm'; expression = 'let Source = #table({"CountryOrRegion"}, {}) in Source' }
                        }
                    )
                }
            )
            relationships = @(
                @{
                    name = 'RelatedHoliday'
                    fromTable = 'Holidays'; fromColumn = 'RelatedCountryOrRegion'
                    toTable = 'Holidays';   toColumn   = 'CountryOrRegion'
                }
            )
            # TMSL++ extension — sits inside model alongside tables/relationships.
            entities = @(
                @{
                    name = 'Holiday'
                    backingTable = 'Holidays'
                    displayNameProperty = 'CountryOrRegion'
                    keyProperties = @('CountryOrRegion')
                    properties = @(
                        @{
                            name = 'CountryOrRegion'; dataType = 'string'
                            backingColumn = @{ table = 'Holidays'; column = 'CountryOrRegion' }
                        }
                    )
                }
            )
        }
    } | ConvertTo-Json -Depth 20

    $tmsl | Out-File -Encoding utf8 (Join-Path $OutDir "posted-v4-$envTag.json")

    try {
        $postResp = Invoke-RestMethod -Method Post -Uri $defUrl -Headers $mwcHeaders -Body $tmsl
        Write-Host "  POST ok." -ForegroundColor Green
        if ($postResp) { $postResp | ConvertTo-Json -Depth 20 | Out-File -Encoding utf8 (Join-Path $OutDir "post-response-v4-$envTag.json") }
    } catch {
        Write-Host "  POST failed — capturing error body (look for TmslParseError path)." -ForegroundColor Red
        $errBody = $_.ErrorDetails.Message
        if ($errBody) { $errBody | Out-File -Encoding utf8 (Join-Path $OutDir "post-error-v4-$envTag.json") }
        throw
    }
}

# ==================================================================================
# Step 6a — GET the v4 TMSL++ definition and SAVE VERBATIM (the golden fixture)
# ==================================================================================
Write-Step '6a' "GET v4 TMSL++ definition (golden capture)"

$v4Raw = Invoke-WebRequest -Method Get -Uri $defUrl -Headers $mwcHeaders -UseBasicParsing
$v4Path = Join-Path $OutDir "real-v4-$envTag.json"
$v4Raw.Content | Out-File -Encoding utf8 $v4Path
Write-Host "  Saved: $v4Path" -ForegroundColor Green
Write-Host "  ^ Compare against Tmsl/TmslModels.cs + OntologyTmslMapper.cs." -ForegroundColor DarkGray

# ==================================================================================
# Step 6b — Probe the Fabric PUBLIC API getDefinition (our SDK's actual surface)
# Decides the section-0 discrepancy: is the model.bim part path live, or must the
# SDK target the v4/MWC endpoint instead?
# ==================================================================================
Write-Step '6b' "Probe Fabric Public API getDefinition (does it return a model.bim part?)"

$publicDefUrl = "$($cfg.FabricApi)/v1/workspaces/$WorkspaceId/ontologies/$ItemId/getDefinition"
try {
    $pubResp = Invoke-WebRequest -Method Post -Uri $publicDefUrl -Headers $aadHeaders `
        -ContentType 'application/json' -Body '{}' -UseBasicParsing
    Write-Host "  HTTP $($pubResp.StatusCode)" -ForegroundColor DarkGray

    # getDefinition is an LRO on the Public API; if 202, poll then fetch result.
    $pubContent = $pubResp.Content
    if ($pubResp.StatusCode -eq 202) {
        $opUrl = [string]$pubResp.Headers['Location']
        for ($i = 0; $i -lt 12; $i++) {
            Start-Sleep -Seconds 5
            $st = Invoke-RestMethod -Uri $opUrl -Headers $aadHeaders
            if ($st.status -eq 'Succeeded') {
                $pubContent = (Invoke-WebRequest -Uri "$opUrl/result" -Headers $aadHeaders -UseBasicParsing).Content
                break
            }
            if ($st.status -eq 'Failed') { $pubContent = ($st | ConvertTo-Json -Depth 8); break }
        }
    }

    $pubPath = Join-Path $OutDir "public-getdefinition-$envTag.json"
    $pubContent | Out-File -Encoding utf8 $pubPath
    Write-Host "  Saved: $pubPath" -ForegroundColor Green

    $hasModelBim = $pubContent -match 'model\.bim'
    if ($hasModelBim) {
        Write-Host "  => Public API returns a model.bim part. SDK-as-written path is LIVE." -ForegroundColor Green
    } else {
        Write-Host "  => No model.bim part seen. SDK may need to target the v4/MWC endpoint (see plan section 0)." -ForegroundColor Yellow
    }
} catch {
    Write-Host "  Public getDefinition probe failed (status/endpoint may not be live yet):" -ForegroundColor Yellow
    Write-Host "    $($_.Exception.Message)" -ForegroundColor DarkYellow
    $errBody = $_.ErrorDetails.Message
    if ($errBody) { $errBody | Out-File -Encoding utf8 (Join-Path $OutDir "public-getdefinition-error-$envTag.json") }
}

# ==================================================================================
# Step 7 — Optional cleanup (only deletes an item this script created)
# ==================================================================================
if ($Cleanup -and $script:CreatedItem) {
    Write-Step 7 "Delete created item"
    Invoke-RestMethod -Method Delete -Headers $aadHeaders `
        -Uri "$($cfg.FabricApi)/v1/workspaces/$WorkspaceId/items/$ItemId" | Out-Null
    Write-Host "  Deleted $ItemId." -ForegroundColor Green
} elseif ($Cleanup) {
    Write-Host "`n[7] -Cleanup ignored: item was pre-existing (-SkipCreate/-ItemId), not deleting." -ForegroundColor DarkYellow
}

Write-Host "`nDone. Artifacts in: $OutDir" -ForegroundColor Cyan
Write-Host "  - real-v4-$envTag.json            (golden TMSL++ capture — commit into unit fixtures)" -ForegroundColor Gray
Write-Host "  - public-getdefinition-$envTag.json (SDK surface probe — decides the section-0 discrepancy)" -ForegroundColor Gray
Write-Host "Next: reconcile Tmsl/TmslModels.cs + OntologyTmslMapper.cs with real-v4-$envTag.json." -ForegroundColor Gray
