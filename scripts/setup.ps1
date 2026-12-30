# Creates .env with a random database password. The password is never displayed.
# An existing .env is kept, because the database volume depends on its password.
$ErrorActionPreference = 'Stop'

$envPath = Join-Path (Split-Path -Parent $PSScriptRoot) '.env'
if (Test-Path $envPath) {
    Write-Host '.env already exists and was left unchanged.'
    exit 0
}

# 64 characters, so that "byte modulo 64" is evenly distributed.
$alphabet = 'ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_'
$bytes = New-Object byte[] 32
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
$random = -join ($bytes | ForEach-Object { $alphabet[$_ % 64] })

# The fixed prefix satisfies the SQL Server complexity rules; the security comes from the random part.
[System.IO.File]::WriteAllText($envPath, "DB_SA_PASSWORD=Aa1-$random`n")
Write-Host '.env created with a random password (not displayed).'
