import { type ChildProcess, execFileSync, spawn } from 'node:child_process'
import { randomBytes } from 'node:crypto'
import { resolve } from 'node:path'
import { setTimeout as sleep } from 'node:timers/promises'

// A different port than the development API (5184), so that both can run at the same time.
export const apiUrl = 'http://127.0.0.1:5199'

// Keep this tag in sync with docker-compose.yml.
const image = 'mcr.microsoft.com/mssql/server:2022-CU27-ubuntu-22.04'
const label = 'dicom-metadaten-e2e'

/**
 * Starts an own, empty SQL Server and an own API for the E2E tests.
 * The development database and .env are not involved: password and salt are random and exist only in memory.
 */
export default async function globalSetup() {
  const password = `Aa1-${randomBytes(24).toString('hex')}`
  const salt = randomBytes(32).toString('hex')
  removeContainers() // Left over from an interrupted run.

  let api: ChildProcess | undefined
  const stop = () => {
    api?.kill()
    removeContainers()
  }

  try {
    // "-e NAME" without a value takes it from the environment, so the password is not visible in the command.
    const container = docker(
      ['run', '--detach', '--rm', '--label', label, '--publish', '127.0.0.1::1433',
        '--env', 'ACCEPT_EULA=Y', '--env', 'MSSQL_SA_PASSWORD', image],
      { MSSQL_SA_PASSWORD: password },
    )
    const port = docker(['port', container, '1433/tcp']).split(':').at(-1)

    // Own output folder: the build also works while the development API is running.
    const output = resolve('.e2e/api')
    execFileSync('dotnet', ['build', '../src/Dicom.Api', '--output', output, '--verbosity', 'quiet'], { stdio: 'inherit' })
    await waitFor('SQL Server', () => {
      docker(['exec', container, 'sh', '-c',
        'SQLCMDPASSWORD="$MSSQL_SA_PASSWORD" /opt/mssql-tools18/bin/sqlcmd -C -S localhost -U sa -b -Q "SELECT 1"'])
      return true
    })

    api = spawn('dotnet', ['Dicom.Api.dll'], {
      cwd: output,
      stdio: ['ignore', 'ignore', 'inherit'],
      env: {
        ...process.env,
        ASPNETCORE_ENVIRONMENT: 'Production',
        ASPNETCORE_URLS: apiUrl,
        ConnectionStrings__Dicom: `Server=127.0.0.1,${port};Database=DicomE2E;User ID=sa;TrustServerCertificate=True`,
        DB_SA_PASSWORD: password,
        PSEUDONYM_SALT: salt,
      },
    })
    await waitFor('API', async () => {
      if (api?.exitCode != null) throw new Error('The API has stopped.')
      return (await fetch(`${apiUrl}/health`)).ok
    })
  } catch (error) {
    stop()
    throw error
  }

  return stop
}

function docker(args: string[], env: Record<string, string> = {}): string {
  return execFileSync('docker', args, { env: { ...process.env, ...env }, encoding: 'utf-8', stdio: 'pipe' }).trim()
}

/** Only removes containers with the label of these tests. */
function removeContainers() {
  const ids = docker(['ps', '--all', '--quiet', '--filter', `label=${label}`]).split('\n').filter(Boolean)
  if (ids.length > 0) docker(['rm', '--force', '--volumes', ...ids])
}

async function waitFor(name: string, isReady: () => boolean | Promise<boolean>) {
  const deadline = Date.now() + 90_000
  while (Date.now() < deadline) {
    try {
      if (await isReady()) return
    } catch {
      // Not ready yet.
    }
    await sleep(500)
  }
  throw new Error(`${name} did not get ready in time.`)
}
