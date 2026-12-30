# Starts the database and the API with one command. Stop the API with Ctrl+C.
# The secrets go from .env into the API process only. They are never displayed.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$keys = 'DB_SA_PASSWORD', 'PSEUDONYM_SALT'

& (Join-Path $PSScriptRoot 'setup.ps1')

docker compose --project-directory $root up -d --wait
if ($LASTEXITCODE -ne 0) {
    Write-Host 'The database did not start. Is Docker Desktop running?'
    exit 1
}

try {
    foreach ($line in [System.IO.File]::ReadAllLines((Join-Path $root '.env'))) {
        $name, $value = $line -split '=', 2
        if ($keys -contains $name.Trim()) {
            [Environment]::SetEnvironmentVariable($name.Trim(), $value.Trim(), 'Process')
        }
    }

    Write-Host 'Swagger: http://localhost:5184/swagger'
    dotnet run --project (Join-Path $root 'src/Dicom.Api') --launch-profile http
    exit $LASTEXITCODE
}
finally {
    # Leaves nothing behind if the script runs inside an open terminal session.
    foreach ($key in $keys) { [Environment]::SetEnvironmentVariable($key, $null, 'Process') }
}
