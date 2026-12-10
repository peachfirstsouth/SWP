[CmdletBinding()]
param(
    [string]$BeTargetDir = 'C:\inetpub\pbs-be',
    [string]$FeTargetDir = 'C:\inetpub\pbs-fe',
    [string]$ServiceName = 'PbsApi',
    [string]$HealthUrl = 'http://127.0.0.1:5000/api/v1/public/branches',
    [switch]$UseIisAppPool,
    [int]$MaxHealthRetries = 5,
    [int]$HealthRetryDelaySeconds = 3
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$ApiProject = Join-Path $RepoRoot 'pbs-be\Pbs.Api\Pbs.Api.csproj'
$FeDir = Join-Path $RepoRoot 'pbs-fe'
$FeDistDir = Join-Path $FeDir 'dist'
$StagingBe = Join-Path ([System.IO.Path]::GetTempPath()) ("pbs-be-publish-" + [System.Guid]::NewGuid().ToString('N'))

function Invoke-RobocopySync {
    param(
        [Parameter(Mandatory)][string]$Source,
        [Parameter(Mandatory)][string]$Destination,
        [string[]]$ExtraArgs = @()
    )

    if (-not (Test-Path -LiteralPath $Destination)) {
        New-Item -ItemType Directory -Path $Destination -Force | Out-Null
    }

    $argsList = @($Source, $Destination, '/MIR', '/NFL', '/NDL', '/NJH', '/NJS', '/NP') + $ExtraArgs
    & robocopy @argsList
    $code = $LASTEXITCODE
    if ($code -ge 8) {
        throw "Robocopy failed from '$Source' to '$Destination' with exit code $code."
    }
    Write-Host "Robocopy completed (exit code $code): $Source -> $Destination"
}

function Stop-AppHost {
    if ($UseIisAppPool) {
        Import-Module WebAdministration
        $state = (Get-WebAppPoolState -Name $ServiceName).Value
        if ($state -ne 'Stopped') {
            Write-Host "Stopping IIS AppPool '$ServiceName'..."
            Stop-WebAppPool -Name $ServiceName
            $deadline = (Get-Date).AddSeconds(30)
            while ((Get-WebAppPoolState -Name $ServiceName).Value -ne 'Stopped' -and (Get-Date) -lt $deadline) {
                Start-Sleep -Seconds 1
            }
        }
        return
    }

    $svc = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
    if ($null -eq $svc) {
        Write-Warning "Windows Service '$ServiceName' not found. Skipping stop."
        return
    }
    if ($svc.Status -ne 'Stopped') {
        Write-Host "Stopping Windows Service '$ServiceName'..."
        Stop-Service -Name $ServiceName -Force
        $svc.WaitForStatus('Stopped', [TimeSpan]::FromSeconds(30))
    }
}

function Start-AppHost {
    if ($UseIisAppPool) {
        Import-Module WebAdministration
        Write-Host "Starting IIS AppPool '$ServiceName'..."
        Start-WebAppPool -Name $ServiceName
        return
    }

    $svc = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
    if ($null -eq $svc) {
        throw "Windows Service '$ServiceName' not found. Cannot start backend."
    }
    Write-Host "Starting Windows Service '$ServiceName'..."
    Start-Service -Name $ServiceName
    $svc.WaitForStatus('Running', [TimeSpan]::FromSeconds(30))
}

try {
    Write-Host '=== 1/6 Publishing Backend (.NET 8 Release) ==='
    New-Item -ItemType Directory -Path $StagingBe -Force | Out-Null
    & dotnet publish $ApiProject -c Release -o $StagingBe
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed with exit code $LASTEXITCODE."
    }

    Write-Host '=== 2/6 Building Frontend (Vite Production) ==='
    Push-Location $FeDir
    try {
        if (Test-Path -LiteralPath (Join-Path $FeDir 'package-lock.json')) {
            & npm ci
        } else {
            & npm install
        }
        if ($LASTEXITCODE -ne 0) {
            throw "Frontend dependency install failed with exit code $LASTEXITCODE."
        }

        & npm run build
        if ($LASTEXITCODE -ne 0) {
            throw "Frontend build failed with exit code $LASTEXITCODE."
        }
    } finally {
        Pop-Location
    }

    if (-not (Test-Path -LiteralPath $FeDistDir)) {
        throw "Frontend build output not found at '$FeDistDir'."
    }

    Write-Host '=== 3/6 Stopping application host ==='
    Stop-AppHost

    Write-Host '=== 4/6 Syncing Backend (preserving uploads/ and appsettings.Production.json) ==='
    Invoke-RobocopySync -Source $StagingBe -Destination $BeTargetDir -ExtraArgs @('/XD', 'uploads', '/XF', 'appsettings.Production.json')

    Write-Host '=== 5/6 Syncing Frontend dist ==='
    Invoke-RobocopySync -Source $FeDistDir -Destination $FeTargetDir

    Write-Host '=== 6/6 Starting application host and verifying health ==='
    Start-AppHost

    $healthy = $false
    for ($attempt = 1; $attempt -le $MaxHealthRetries; $attempt++) {
        try {
            $resp = Invoke-WebRequest -Uri $HealthUrl -UseBasicParsing -TimeoutSec 10
            if ($resp.StatusCode -eq 200) {
                Write-Host "Healthcheck PASSED (HTTP 200) on attempt $attempt/${MaxHealthRetries}: $HealthUrl"
                $healthy = $true
                break
            }
            Write-Warning "Healthcheck attempt $attempt/$MaxHealthRetries returned HTTP $($resp.StatusCode)."
        } catch {
            Write-Warning "Healthcheck attempt $attempt/$MaxHealthRetries failed: $($_.Exception.Message)"
        }

        if ($attempt -lt $MaxHealthRetries) {
            Start-Sleep -Seconds $HealthRetryDelaySeconds
        }
    }

    if (-not $healthy) {
        throw "Healthcheck FAILED after $MaxHealthRetries attempts against $HealthUrl."
    }

    Write-Host 'Deployment completed successfully.'
} finally {
    if (Test-Path -LiteralPath $StagingBe) {
        Remove-Item -LiteralPath $StagingBe -Recurse -Force -ErrorAction SilentlyContinue
    }
}
