import { type FormEvent, useState } from 'react'
import { Link } from 'react-router'
import { ApiError, importFiles, type ImportReport } from '../api/client'
import { ErrorMessage } from '../components/Status'
import { outcomeLabels, translateOrKeep } from '../translations'

// The same limits as in ImportsController. The API checks them again.
const megabyte = 1024 * 1024
const maximumFileCount = 100
const maximumFileSize = 20 * megabyte
const maximumTotalSize = 100 * megabyte

type ImportState =
  | { status: 'idle' }
  | { status: 'uploading' }
  | { status: 'invalid'; message: string }
  | { status: 'error'; error: ApiError }
  | { status: 'success'; report: ImportReport }

export function ImportPage() {
  const [state, setState] = useState<ImportState>({ status: 'idle' })

  async function upload(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const input = event.currentTarget.elements.namedItem('files') as HTMLInputElement
    // Browsers do not guarantee an order. Sorted by name, the same selection always gives the same report.
    const files = [...(input.files ?? [])].sort((a, b) => (a.name < b.name ? -1 : a.name > b.name ? 1 : 0))
    const message = checkFiles(files)
    if (message) {
      setState({ status: 'invalid', message })
      return
    }

    setState({ status: 'uploading' })
    try {
      setState({ status: 'success', report: await importFiles(files) })
    } catch (error) {
      setState({ status: 'error', error: error instanceof ApiError ? error : new ApiError('server') })
    }
  }

  return (
    <>
      <title>Import – DICOM-Metadaten</title>
      <h1>Dateien importieren</h1>
      <form onSubmit={upload} className="card">
        <label>
          DICOM-Dateien
          <input name="files" type="file" multiple aria-describedby="limits" />
        </label>
        <p id="limits" className="hint">
          Höchstens 100 Dateien, 20 MB pro Datei und 100 MB insgesamt. Name und Geburtsdatum werden nicht gespeichert,
          die Patienten-ID nur als Pseudonym.
        </p>
        <button type="submit" disabled={state.status === 'uploading'}>
          Importieren
        </button>
      </form>

      {state.status === 'uploading' && (
        <p role="status" className="status">
          Dateien werden importiert …
        </p>
      )}
      {state.status === 'invalid' && (
        <p role="alert" className="error">
          {state.message}
        </p>
      )}
      {state.status === 'error' && <ErrorMessage error={state.error} />}
      {state.status === 'success' && <Report report={state.report} />}
    </>
  )
}

function checkFiles(files: File[]): string | undefined {
  if (files.length === 0) return 'Bitte mindestens eine Datei auswählen.'
  if (files.length > maximumFileCount) return `Erlaubt sind höchstens ${maximumFileCount} Dateien.`
  const tooLarge = files.find((file) => file.size > maximumFileSize)
  if (tooLarge) return `Die Datei «${tooLarge.name}» ist grösser als 20 MB.`
  const total = files.reduce((sum, file) => sum + file.size, 0)
  if (total > maximumTotalSize) return 'Alle Dateien zusammen sind grösser als 100 MB.'
}

function Report({ report }: { report: ImportReport }) {
  return (
    <section aria-label="Import-Bericht">
      <h2>Import-Bericht</h2>
      <p role="status" className="status">
        {report.imported} eingelesen, {report.skipped} übersprungen, {report.rejected} abgelehnt
      </p>
      <div className="table">
        <table>
          <thead>
            <tr>
              <th scope="col">Datei</th>
              <th scope="col">Ergebnis</th>
              <th scope="col">Grund und Hinweise</th>
            </tr>
          </thead>
          <tbody>
            {report.files.map((file, index) => (
              // File names can occur twice, but the report never changes its order.
              <tr key={index}>
                <td>{file.fileName}</td>
                <td>
                  <span className={`outcome ${file.outcome}`}>{outcomeLabels[file.outcome]}</span>
                </td>
                <td>
                  {[...(file.reason ? [file.reason] : []), ...file.warnings].map((text) => (
                    <div key={text}>{translateOrKeep(text)}</div>
                  ))}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
      <p>
        <Link to="/">Zur Suche</Link>
      </p>
    </section>
  )
}
