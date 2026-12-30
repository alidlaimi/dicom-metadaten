# Creates .env with random secrets, or adds only the keys that are missing.
# Existing values are never changed: the database depends on the password, and the pseudonyms on the salt.
# The script prints nothing. Exit code 0 means success.
$ErrorActionPreference = 'Stop'

function New-RandomSecret {
    # 64 characters, so that "byte modulo 64" is evenly distributed.
    $alphabet = 'ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_'
    $bytes = New-Object byte[] 48
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
    -join ($bytes | ForEach-Object { $alphabet[$_ % 64] })
}

$envPath = Join-Path (Split-Path -Parent $PSScriptRoot) '.env'
$content = ''
if (Test-Path $envPath) { $content = [System.IO.File]::ReadAllText($envPath) }

$addition = ''
if ($content -notmatch '(?m)^\s*DB_SA_PASSWORD\s*=') {
    # The fixed prefix satisfies the SQL Server complexity rules; the security comes from the random part.
    $addition += "DB_SA_PASSWORD=Aa1-$(New-RandomSecret)`n"
}
if ($content -notmatch '(?m)^\s*PSEUDONYM_SALT\s*=') {
    $addition += "PSEUDONYM_SALT=$(New-RandomSecret)`n"
}

if ($addition) {
    if ($content -and -not $content.EndsWith("`n")) { $addition = "`n" + $addition }
    # Appending keeps the existing part of the file untouched.
    [System.IO.File]::AppendAllText($envPath, $addition)
}
