# Runs all tests and then checks the traceability, like the CI. Requires Docker.
# With -Update, docs/rueckverfolgbarkeit.md and the key figures in README.md are written instead of compared.
param([switch]$Update)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

function Invoke-Step([string]$Name, [scriptblock]$Command) {
    Write-Host "== $Name"
    & $Command
    if ($LASTEXITCODE -ne 0) {
        Write-Host "Failed: $Name"
        exit 1
    }
}

Push-Location $root
try {
    # Old results must never count as proof.
    $results = Join-Path $root 'artifacts/test-results'
    if (Test-Path $results) { Remove-Item -Recurse -Force $results }

    Invoke-Step 'Unit, integration and API tests' { dotnet test DicomMetadata.slnx }
    Invoke-Step 'Frontend: lint' { npm --prefix web run lint }
    Invoke-Step 'Frontend: type check and build' { npm --prefix web run build }
    Invoke-Step 'Frontend: Vitest' { npm --prefix web test }
    Invoke-Step 'E2E: Playwright' { npm --prefix web run test:e2e }
    if ($Update) { Invoke-Step 'Traceability: update' { dotnet run --project tools/Traceability -- --update } }
    else { Invoke-Step 'Traceability: check' { dotnet run --project tools/Traceability } }
}
finally { Pop-Location }
