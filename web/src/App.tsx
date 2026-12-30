import { Link, NavLink, Route, Routes } from 'react-router'
import { ImportPage } from './pages/ImportPage'
import { SearchPage } from './pages/SearchPage'
import { StudyPage } from './pages/StudyPage'

function App() {
  return (
    <>
      <header>
        <div className="content">
          <strong>DICOM-Metadaten</strong>
          <nav aria-label="Hauptnavigation">
            <NavLink to="/">Suche</NavLink>
            <NavLink to="/import">Import</NavLink>
          </nav>
        </div>
      </header>
      <p className="notice">
        <strong>Demo mit synthetischen Daten.</strong> Kein Medizinprodukt, nicht für Diagnose oder Behandlung.
      </p>
      <main className="content">
        <Routes>
          <Route path="/" element={<SearchPage />} />
          <Route path="/import" element={<ImportPage />} />
          <Route path="/studies/:id" element={<StudyPage />} />
          <Route
            path="*"
            element={
              <>
                <title>Nicht gefunden – DICOM-Metadaten</title>
                <h1>Seite nicht gefunden</h1>
                <Link to="/">Zur Suche</Link>
              </>
            }
          />
        </Routes>
      </main>
    </>
  )
}

export default App
