# Run this after a change to the API: updates web/openapi.json and the TypeScript types made from it.
# Requires Docker, because the API runs against a test database.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$generator = Join-Path $root 'tools/GenerateApiTypes'

$env:UPDATE_OPENAPI = '1'
try { dotnet test (Join-Path $root 'tests/Dicom.Api.Tests') --filter 'FullyQualifiedName~OpenApiFile' }
finally { $env:UPDATE_OPENAPI = $null }
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

if (-not (Test-Path (Join-Path $generator 'node_modules'))) { npm --prefix $generator ci }
npm --prefix $generator run generate
exit $LASTEXITCODE
