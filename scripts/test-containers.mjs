// Builds and starts api, web and db as a separate Compose project and checks them from the outside.
// Own ports, own empty volume, random password and salt: .env and the development database are not involved.
// Usage: node scripts/test-containers.mjs
import assert from 'node:assert/strict'
import { execFileSync } from 'node:child_process'
import { randomBytes } from 'node:crypto'
import { readFileSync } from 'node:fs'
import { join } from 'node:path'

const root = join(import.meta.dirname, '..')
const webPort = '8099'
const url = `http://127.0.0.1:${webPort}`
const megabyte = 1024 * 1024

const env = {
  ...process.env,
  DB_SA_PASSWORD: `Aa1-${randomBytes(24).toString('hex')}`,
  PSEUDONYM_SALT: randomBytes(32).toString('hex'),
  DB_PORT: '14399',
  WEB_PORT: webPort,
}

// The explicit env file keeps Compose from reading .env. The values above take precedence over it.
const compose = (args, stdio = 'pipe') =>
  execFileSync('docker', ['compose', '--env-file', '.env.example', '--project-name', 'dicom-metadaten-test', ...args], {
    cwd: root,
    env,
    stdio,
    encoding: 'utf-8',
  })

async function check(name, action) {
  await action()
  console.log(`ok: ${name}`)
}

const upload = (files) => {
  const form = new FormData()
  for (const [name, content] of files) form.append('files', new Blob([content]), name)
  return fetch(`${url}/api/imports`, { method: 'POST', body: form })
}

try {
  compose(['up', '--build', '--detach', '--wait', '--wait-timeout', '180'], 'inherit')

  await check('only web and db are reachable, and only from this computer', () => {
    const services = compose(['ps', '--format', 'json']).trim().split('\n').map((line) => JSON.parse(line))
    const hosts = Object.fromEntries(
      services.map((s) => [s.Service, s.Publishers.filter((p) => p.PublishedPort > 0).map((p) => p.URL)]),
    )
    assert.deepEqual(hosts, { api: [], db: ['127.0.0.1'], web: ['127.0.0.1'] })
  })

  await check('api and web do not run as root', () => {
    for (const service of ['api', 'web']) {
      assert.notEqual(compose(['exec', '-T', service, 'id', '-u']).trim(), '0', service)
    }
  })

  await check('an address such as /studies/1 opens directly', async () => {
    const response = await fetch(`${url}/studies/1`)
    assert.equal(response.status, 200)
    assert.match(await response.text(), /<div id="root">/)
  })

  await check('an upload of almost 100 MB reaches the API', async () => {
    const valid = readFileSync(join(root, 'testdata/01-valid/study-01/series-1/instance-01.dcm'))
    const large = new Uint8Array(19.9 * megabyte)
    const response = await upload([['valid.dcm', valid], ...Array.from({ length: 5 }, () => ['large.dcm', large])])
    assert.equal(response.status, 200)
    const report = await response.json()
    assert.deepEqual([report.imported, report.skipped, report.rejected], [1, 0, 5])
    const studies = await (await fetch(`${url}/api/studies`)).json()
    assert.equal(studies.totalCount, 1)
  })

  await check('an upload slightly above 100 MB is refused by the API', async () => {
    const response = await upload(Array.from({ length: 6 }, () => ['large.dcm', new Uint8Array(16.7 * megabyte)]))
    assert.equal(response.status, 400)
    assert.match(response.headers.get('content-type'), /^application\/problem\+json/)
  })

  await check('the web server does not write uploads to temporary files', () => {
    // nginx deletes such files right after the request, but it always logs a warning about them.
    assert.doesNotMatch(compose(['logs', '--no-color', 'web']), /buffered to a temporary file/)
  })
} catch (error) {
  console.error(error.message)
  console.error(compose(['logs', '--no-color', '--tail', '40', 'api', 'web']))
  process.exitCode = 1
} finally {
  // Removes only the containers and the volume of this test project.
  compose(['down', '--volumes', '--remove-orphans'], 'inherit')
}
