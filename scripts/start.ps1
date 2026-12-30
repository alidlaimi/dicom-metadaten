# Starts database, API and web interface for development with one command. Stop everything except the database with Ctrl+C.
# The secrets go from .env into the API process only. They are never displayed.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$web = Join-Path $root 'web'
$keys = 'DB_SA_PASSWORD', 'PSEUDONYM_SALT'

foreach ($port in 5184, 5173) {
    if (Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue) {
        Write-Host "Port $port is already in use. Is the application already running?"
        exit 1
    }
}

& (Join-Path $PSScriptRoot 'setup.ps1')

# Only the database: the api and web containers would run in addition to the processes started below.
docker compose --project-directory $root up -d --wait db
if ($LASTEXITCODE -ne 0) {
    Write-Host 'The database did not start. Is Docker Desktop running?'
    exit 1
}

if (-not (Test-Path (Join-Path $web 'node_modules'))) {
    npm --prefix $web ci
    if ($LASTEXITCODE -ne 0) { exit 1 }
}

$api = $null
try {
    try {
        foreach ($line in [System.IO.File]::ReadAllLines((Join-Path $root '.env'))) {
            $name, $value = $line -split '=', 2
            if ($keys -contains $name.Trim()) {
                [Environment]::SetEnvironmentVariable($name.Trim(), $value.Trim(), 'Process')
            }
        }
        $api = Start-Process dotnet -ArgumentList 'run --project src/Dicom.Api --launch-profile http' `
            -WorkingDirectory $root -NoNewWindow -PassThru
    }
    finally {
        # The API has its own copy now. The web server and an open terminal session must not see the secrets.
        foreach ($key in $keys) { [Environment]::SetEnvironmentVariable($key, $null, 'Process') }
    }

    $isReady = $false
    while (-not $isReady) {
        if ($api.HasExited) {
            Write-Host 'The API did not start. See the message above.'
            exit 1
        }
        Start-Sleep -Milliseconds 500
        try { $isReady = (Invoke-WebRequest 'http://localhost:5184/health' -UseBasicParsing -TimeoutSec 5).StatusCode -eq 200 }
        catch { }
    }

    Write-Host ''
    Write-Host 'Web interface: http://localhost:5173'
    Write-Host 'Swagger:       http://localhost:5184/swagger'
    Write-Host 'Stop:          Ctrl+C'
    Push-Location $web
    try { node node_modules/vite/bin/vite.js } finally { Pop-Location }
}
finally {
    # "dotnet run" starts the API as a child process, so the whole tree has to stop.
    if ($api -and -not $api.HasExited) { taskkill /PID $api.Id /T /F | Out-Null }
}
