import { useState } from 'react'
import { Link, useLocation, useParams } from 'react-router'
import type { InstanceSummary, SeriesSummary, StudyDetail } from '../api/client'
import { useApi } from '../api/useApi'
import { ErrorMessage, Loading } from '../components/Status'
import { formatDate, formatOptional } from '../format'

export function StudyPage() {
  const { id = '' } = useParams()
  const location = useLocation()
  const search = (location.state as { search?: string } | null)?.search ?? ''
  const study = useApi<StudyDetail>(`/api/studies/${encodeURIComponent(id)}`)

  return (
    <>
      <title>Studie – DICOM-Metadaten</title>
      <p>
        <Link to={`/${search}`}>Zurück zur Suche</Link>
      </p>
      <h1>Studie</h1>
      {study.status === 'loading' && <Loading />}
      {study.status === 'error' && <ErrorMessage error={study.error} onRetry={study.retry} />}
      {study.status === 'success' && (
        <>
          <dl>
            <dt>Datum</dt>
            <dd>{formatDate(study.data.studyDate)}</dd>
            <dt>Pseudonym</dt>
            <dd>
              <code>{study.data.patientPseudonym}</code>
            </dd>
            <dt>Study Instance UID</dt>
            <dd>
              <code>{study.data.studyInstanceUid}</code>
            </dd>
          </dl>
          <h2>Serien ({study.data.series.length})</h2>
          {study.data.series.map((series) => (
            <Series key={series.id} series={series} />
          ))}
        </>
      )}
    </>
  )
}

function Series({ series }: { series: SeriesSummary }) {
  const [isOpen, setIsOpen] = useState(false)
  // No number in the title: it could be mistaken for the DICOM SeriesNumber, which is not stored.
  const title = `${series.modality}, ${series.bodyPartExamined ?? 'ohne Körperregion'}`
  return (
    <section className="card" aria-label={`Serie ${title}`}>
      <h3>{title}</h3>
      <dl>
        <dt>Hersteller</dt>
        <dd>{formatOptional(series.manufacturer)}</dd>
        <dt>Series Instance UID</dt>
        <dd>
          <code>{series.seriesInstanceUid}</code>
        </dd>
      </dl>
      <button type="button" className="secondary" aria-expanded={isOpen} onClick={() => setIsOpen(!isOpen)}>
        {isOpen ? 'Instanzen ausblenden' : `Instanzen anzeigen (${series.instanceCount})`}
      </button>
      {isOpen && <Instances seriesId={series.id} />}
    </section>
  )
}

function Instances({ seriesId }: { seriesId: number }) {
  const instances = useApi<InstanceSummary[]>(`/api/series/${seriesId}/instances`)
  if (instances.status === 'loading') return <Loading />
  if (instances.status === 'error') return <ErrorMessage error={instances.error} onRetry={instances.retry} />
  return (
    <div className="table">
      <table>
        <thead>
          <tr>
            <th scope="col">SOP Instance UID</th>
            <th scope="col">Zeilen × Spalten</th>
            <th scope="col">Schichtdicke (mm)</th>
          </tr>
        </thead>
        <tbody>
          {instances.data.map((instance) => (
            <tr key={instance.id}>
              <td>
                <code>{instance.sopInstanceUid}</code>
              </td>
              <td>
                {formatOptional(instance.rows)} × {formatOptional(instance.columns)}
              </td>
              <td>{formatOptional(instance.sliceThickness)}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}
