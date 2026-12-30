import type { FormEvent } from 'react'
import { Link, useLocation, useSearchParams } from 'react-router'
import type { StudyPage, StudySummary } from '../api/client'
import { useApi } from '../api/useApi'
import { ErrorMessage, Loading } from '../components/Status'
import { formatDate, formatOptional } from '../format'

const filterNames = ['modality', 'bodyPart', 'dateFrom', 'dateTo']

/** The URL is the only place that stores filters and page. So "back" and "reload" just work. */
export function SearchPage() {
  const [searchParams, setSearchParams] = useSearchParams()

  // Only known parameters go to the API.
  const query = new URLSearchParams()
  for (const name of [...filterNames, 'page']) {
    const value = searchParams.get(name)
    if (value) query.set(name, value)
  }
  const studies = useApi<StudyPage>(`/api/studies?${query}`)

  function search(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    const next = new URLSearchParams()
    for (const name of filterNames) {
      const value = String(form.get(name) ?? '').trim()
      if (value) next.set(name, value)
    }
    setSearchParams(next) // Without "page": a new search starts on page 1.
  }

  function goToPage(page: number) {
    const next = new URLSearchParams(query)
    next.set('page', String(page))
    setSearchParams(next)
  }

  const hasFilter = filterNames.some((name) => query.has(name))

  return (
    <>
      <title>Suche – DICOM-Metadaten</title>
      <h1>Studien suchen</h1>
      {/* The key resets the fields when the URL changes, for example with the back button. */}
      <form key={query.toString()} onSubmit={search} className="filters">
        <label>
          Modalität
          <input name="modality" list="modalities" maxLength={16} placeholder="z. B. CT" defaultValue={query.get('modality') ?? ''} />
        </label>
        <datalist id="modalities">
          <option value="CT">Computertomografie</option>
          <option value="MR">Magnetresonanz</option>
        </datalist>
        <label>
          Körperregion
          <input name="bodyPart" maxLength={16} placeholder="z. B. CHEST" defaultValue={query.get('bodyPart') ?? ''} />
        </label>
        <label>
          Datum von
          <input name="dateFrom" type="date" defaultValue={query.get('dateFrom') ?? ''} />
        </label>
        <label>
          Datum bis
          <input name="dateTo" type="date" defaultValue={query.get('dateTo') ?? ''} />
        </label>
        <div className="buttons">
          <button type="submit">Suchen</button>
          <button type="button" className="secondary" onClick={() => setSearchParams({})}>
            Zurücksetzen
          </button>
        </div>
      </form>

      {studies.status === 'loading' && <Loading />}
      {studies.status === 'error' && <ErrorMessage error={studies.error} onRetry={studies.retry} />}
      {studies.status === 'success' && (
        <Results result={studies.data} hasFilter={hasFilter} onPage={goToPage} />
      )}
    </>
  )
}

function Results({ result, hasFilter, onPage }: {
  result: StudyPage
  hasFilter: boolean
  onPage: (page: number) => void
}) {
  if (result.totalCount === 0) {
    return (
      <p role="status" className="status">
        {hasFilter ? 'Keine Studien gefunden. Bitte die Filter anpassen.' : 'Noch keine Studien gespeichert. '}
        {!hasFilter && <Link to="/import">Dateien importieren</Link>}
      </p>
    )
  }

  const lastPage = Math.ceil(result.totalCount / result.pageSize)
  return (
    <>
      <p role="status" className="status">
        {result.totalCount === 1 ? '1 Studie gefunden' : `${result.totalCount} Studien gefunden`}
      </p>
      {result.items.length > 0 && <StudyTable studies={result.items} />}
      {(lastPage > 1 || result.page > lastPage) && (
        <nav aria-label="Seiten" className="buttons">
          <button type="button" disabled={result.page <= 1} onClick={() => onPage(Math.min(result.page - 1, lastPage))}>
            Vorherige Seite
          </button>
          <span>
            Seite {result.page} von {lastPage}
          </span>
          <button type="button" disabled={result.page >= lastPage} onClick={() => onPage(result.page + 1)}>
            Nächste Seite
          </button>
        </nav>
      )}
    </>
  )
}

function StudyTable({ studies }: { studies: StudySummary[] }) {
  const { search } = useLocation()
  return (
    <div className="table">
      <table>
        <thead>
          <tr>
            <th scope="col">Datum</th>
            <th scope="col">Modalität</th>
            <th scope="col">Körperregion</th>
            <th scope="col">Pseudonym</th>
            <th scope="col">Serien</th>
            <th scope="col">Instanzen</th>
          </tr>
        </thead>
        <tbody>
          {studies.map((study) => (
            <tr key={study.id}>
              <td>
                {/* Remembers the search, so that the detail page can link back to it. */}
                <Link to={`/studies/${study.id}`} state={{ search }} aria-label={`Studie ${formatDate(study.studyDate)} öffnen`}>
                  {formatDate(study.studyDate)}
                </Link>
              </td>
              <td>{study.modalities.join(', ')}</td>
              <td>{formatOptional(study.bodyParts.join(', ') || null)}</td>
              <td>
                <code title={study.patientPseudonym}>{study.patientPseudonym.slice(0, 12)}…</code>
              </td>
              <td>{study.seriesCount}</td>
              <td>{study.instanceCount}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}
