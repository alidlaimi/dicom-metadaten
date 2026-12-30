# Rückverfolgbarkeit

Diese Datei wird aus [anforderungen.md](anforderungen.md) und den Resultaten echter Testläufe erzeugt. **Nicht von Hand ändern**, sondern `scripts/verify.ps1 -Update` ausführen. Die CI schlägt fehl, wenn ein Nachweis fehlt oder die Datei veraltet ist.

Gezählt werden nur bestandene Testfälle. Ein Testfall kann mehrere Anforderungen belegen. **Fett** ist eine Ebene, die für die Anforderung verlangt ist.

| ID | Anforderung | Unit | Integration | API | Frontend | E2E | Ergebnis |
|---|---|---|---|---|---|---|---|
| [REQ-001](#req-001) | Eine gültige DICOM-Datei wird eingelesen. | **9** | 2 | – | – | 1 | nachgewiesen |
| [REQ-002](#req-002) | Patientendaten werden vor dem Speichern pseudonymisiert. | **1** | **1** | – | – | – | nachgewiesen |
| [REQ-003](#req-003) | Dieselbe Instanz wird nicht doppelt gespeichert. | – | **4** | 1 | – | 1 | nachgewiesen |
| [REQ-004](#req-004) | Dateien ohne Pflicht-Tags werden mit Grund abgelehnt. | **15** | **1** | – | – | – | nachgewiesen |
| [REQ-005](#req-005) | Studien sind nach Modalität, Körperregion und Datum filterbar. | – | – | **12** | 1 | 1 | nachgewiesen |
| [REQ-006](#req-006) | Nur ausdrücklich erlaubte Tags werden gespeichert. | **2** | **1** | – | – | – | nachgewiesen |
| [REQ-007](#req-007) | Pseudonyme sind stabil und hängen von einem geheimen Salt ab. | **10** | – | **2** | – | – | nachgewiesen |
| [REQ-008](#req-008) | StudyDate und UIDs bleiben unverändert. | **1** | **6** | – | – | – | nachgewiesen |
| [REQ-009](#req-009) | Unlesbare Dateien brechen den Import nicht ab. | – | **2** | – | – | – | nachgewiesen |
| [REQ-010](#req-010) | Jeder Import liefert einen vollständigen Bericht. | – | **8** | 1 | 1 | 1 | nachgewiesen |
| [REQ-011](#req-011) | Widersprüchliche Zuordnungen werden abgelehnt. | – | **6** | – | – | – | nachgewiesen |
| [REQ-012](#req-012) | Studien, Serien und Instanzen sind über die API abrufbar. | – | – | **4** | 3 | 1 | nachgewiesen |
| [REQ-013](#req-013) | Ungültige Eingaben werden verständlich zurückgewiesen. | – | – | **16** | 6 | – | nachgewiesen |
| [REQ-014](#req-014) | Logs und Fehlermeldungen enthalten keine Patientendaten. | **11** | **1** | 16 | – | – | nachgewiesen |
| [REQ-015](#req-015) | Import, Suche und Detail sind über die Web-Oberfläche bedienbar. | – | – | – | **41** | **3** | nachgewiesen |

## Nachweise

### REQ-001

Eine gültige DICOM-Datei wird eingelesen.

- Unit: `DicomMetadataReaderTests.InvalidOptionalValue_StaysEmptyAndAddsWarningWithoutValue` (6 Fälle)
- Unit: `DicomMetadataReaderTests.MissingOptionalValues_StayEmptyWithoutWarning`
- Unit: `DicomMetadataReaderTests.ValidFile_ReturnsAllValues`
- Unit: `DicomMetadataReaderTests.ZeroRowsAndColumns_AreInvalid`
- Integration: `ImportServiceTests.ExtremeSliceThickness_DoesNotStopTheImport`
- Integration: `ImportServiceTests.InvalidOptionalValue_AppearsInTheReport`
- E2E: `app.spec.ts: import, search and detail`

### REQ-002

Patientendaten werden vor dem Speichern pseudonymisiert.

- Unit: `DicomMetadataReaderTests.NoIdentifyingValue_AppearsInAnyResult`
- Integration: `ImportServiceTests.NoTextColumn_ContainsAnIdentifyingValue`

### REQ-003

Dieselbe Instanz wird nicht doppelt gespeichert.

- Integration: `ImportServiceTests.FourParallelImports_AllFinishWithoutDuplicates`
- Integration: `ImportServiceTests.ParallelImportWinsTheRace_FileIsCheckedAgain` (2 Fälle)
- Integration: `ImportServiceTests.TestData_ImportedTwice_GivesTheExpectedReportsAndNoDuplicates`
- API: `ImportsApiTests.UploadedTestData_GivesTheSameNumbersAsTheFolderImport`
- E2E: `app.spec.ts: the same files are skipped the second time`

### REQ-004

Dateien ohne Pflicht-Tags werden mit Grund abgelehnt.

- Unit: `DicomMetadataReaderTests.EmptyRequiredTag_IsRejected` (5 Fälle)
- Unit: `DicomMetadataReaderTests.FileWithoutDicomContent_IsRejected`
- Unit: `DicomMetadataReaderTests.InvalidRequiredValue_IsRejectedWithoutValue` (4 Fälle)
- Unit: `DicomMetadataReaderTests.MissingRequiredTag_IsRejectedWithTagName` (5 Fälle)
- Integration: `ImportServiceTests.TestData_ImportedTwice_GivesTheExpectedReportsAndNoDuplicates`

### REQ-005

Studien sind nach Modalität, Körperregion und Datum filterbar.

- API: `StudiesApiTests.Filters_ReturnExactlyTheMatchingStudies` (8 Fälle)
- API: `StudiesApiTests.ModalityAndBodyPart_MustMatchTheSameSeries` (4 Fälle)
- Frontend: `SearchPage.test.tsx: filters from the URL fill the fields and reach the API`
- E2E: `app.spec.ts: search by keyboard, back button and reload`

### REQ-006

Nur ausdrücklich erlaubte Tags werden gespeichert.

- Unit: `DicomMetadataReaderTests.Metadata_HasExactlyTheAllowedFields`
- Unit: `DicomMetadataReaderTests.TagsOutsideTheAllowList_DoNotChangeTheResult`
- Integration: `ImportServiceTests.NoTextColumn_ContainsAnIdentifyingValue`

### REQ-007

Pseudonyme sind stabil und hängen von einem geheimen Salt ab.

- Unit: `PseudonymizerTests.DifferentIds_GiveDifferentPseudonyms`
- Unit: `PseudonymizerTests.DifferentSalt_GivesDifferentPseudonym`
- Unit: `PseudonymizerTests.MissingOrShortSalt_IsRefused` (5 Fälle)
- Unit: `PseudonymizerTests.PaddingSpaces_DoNotChangeThePseudonym`
- Unit: `PseudonymizerTests.Pseudonym_IsHmacSha256`
- Unit: `PseudonymizerTests.SameIdAndSalt_GiveSamePseudonym`
- API: `ApiBehaviourTests.WithoutValidSalt_TheApiDoesNotStart` (2 Fälle)

### REQ-008

StudyDate und UIDs bleiben unverändert.

- Unit: `DicomMetadataReaderTests.UidsAndStudyDate_AreUnchanged`
- Integration: `ImportServiceTests.DeviatingValue_KeepsTheFirstAndAddsWarningWithoutValue` (5 Fälle)
- Integration: `ImportServiceTests.StoredUidsAndStudyDates_MatchTheFiles`

### REQ-009

Unlesbare Dateien brechen den Import nicht ab.

- Integration: `ImportServiceTests.UnreadableFile_IsRejectedAndTheImportContinues` (2 Fälle)

### REQ-010

Jeder Import liefert einen vollständigen Bericht.

- Integration: `ImportServiceTests.DeviatingValue_KeepsTheFirstAndAddsWarningWithoutValue` (5 Fälle)
- Integration: `ImportServiceTests.Files_AreProcessedInSortedOrder`
- Integration: `ImportServiceTests.InvalidOptionalValue_AppearsInTheReport`
- Integration: `ImportServiceTests.TestData_ImportedTwice_GivesTheExpectedReportsAndNoDuplicates`
- API: `ImportsApiTests.UploadedTestData_GivesTheSameNumbersAsTheFolderImport`
- Frontend: `ImportPage.test.tsx: shows the report in German, files are sent sorted by name`
- E2E: `app.spec.ts: import, search and detail`

### REQ-011

Widersprüchliche Zuordnungen werden abgelehnt.

- Integration: `ImportServiceTests.KnownInstanceWithConflict_IsRejectedNotSkipped` (3 Fälle)
- Integration: `ImportServiceTests.ParallelImportWinsTheRace_FileIsCheckedAgain` (2 Fälle)
- Integration: `ImportServiceTests.TestData_ImportedTwice_GivesTheExpectedReportsAndNoDuplicates`

### REQ-012

Studien, Serien und Instanzen sind über die API abrufbar.

- API: `StudiesApiTests.Pages_ContainEveryStudyExactlyOnceInAFixedOrder`
- API: `StudiesApiTests.StudySeriesAndInstances_CanBeRetrieved`
- API: `StudiesApiTests.UnknownId_GivesNotFound` (2 Fälle)
- Frontend: `SearchPage.test.tsx: paging keeps the filter, a new search starts on page 1`
- Frontend: `StudyPage.test.tsx: an unknown study gives a clear message`
- Frontend: `StudyPage.test.tsx: shows the study and loads instances on request`
- E2E: `app.spec.ts: import, search and detail`

### REQ-013

Ungültige Eingaben werden verständlich zurückgewiesen.

- API: `ImportsApiTests.FileName_IsOnlyALabelAndNeverLogged` (2 Fälle)
- API: `ImportsApiTests.ServerPathInsteadOfFile_IsRefused`
- API: `ImportsApiTests.TooLargeFile_IsRefusedWithoutItsName`
- API: `ImportsApiTests.TooLargeRequest_IsRefusedWithTheLimit`
- API: `ImportsApiTests.TooManyFiles_AreRefused`
- API: `StudiesApiTests.InvalidInput_NamesTheFieldButNotTheValue` (10 Fälle)
- Frontend: `ImportPage.test.tsx: a request refused by the web server is explained`
- Frontend: `ImportPage.test.tsx: no file: message without a request`
- Frontend: `ImportPage.test.tsx: too large file: message without a request`
- Frontend: `ImportPage.test.tsx: too large in total: message without a request`
- Frontend: `ImportPage.test.tsx: too many files: message without a request`
- Frontend: `SearchPage.test.tsx: an invalid filter is explained in German`

### REQ-014

Logs und Fehlermeldungen enthalten keine Patientendaten.

- Unit: `DicomMetadataReaderTests.InvalidOptionalValue_StaysEmptyAndAddsWarningWithoutValue` (6 Fälle)
- Unit: `DicomMetadataReaderTests.InvalidRequiredValue_IsRejectedWithoutValue` (4 Fälle)
- Unit: `DicomMetadataReaderTests.NoIdentifyingValue_AppearsInAnyResult`
- Integration: `ImportServiceTests.ReportAndLog_ContainNoIdentifyingValues`
- API: `ApiBehaviourTests.UnexpectedError_ShowsNoDetailsInResponseAndLog` (2 Fälle)
- API: `ImportsApiTests.FileName_IsOnlyALabelAndNeverLogged` (2 Fälle)
- API: `ImportsApiTests.TooLargeFile_IsRefusedWithoutItsName`
- API: `ImportsApiTests.TooLargeRequest_IsRefusedWithTheLimit`
- API: `StudiesApiTests.InvalidInput_NamesTheFieldButNotTheValue` (10 Fälle)

### REQ-015

Import, Suche und Detail sind über die Web-Oberfläche bedienbar.

- Frontend: `App.test.tsx: the notice is visible on /`
- Frontend: `App.test.tsx: the notice is visible on /gibt-es-nicht`
- Frontend: `App.test.tsx: the notice is visible on /import`
- Frontend: `App.test.tsx: the notice is visible on /studies/1`
- Frontend: `ImportPage.test.tsx: a request refused by the web server is explained`
- Frontend: `ImportPage.test.tsx: no file: message without a request`
- Frontend: `ImportPage.test.tsx: shows the report in German, files are sent sorted by name`
- Frontend: `ImportPage.test.tsx: the button is blocked during the upload`
- Frontend: `ImportPage.test.tsx: too large file: message without a request`
- Frontend: `ImportPage.test.tsx: too large in total: message without a request`
- Frontend: `ImportPage.test.tsx: too many files: message without a request`
- Frontend: `SearchPage.test.tsx: API not reachable (error of the proxy): message and retry`
- Frontend: `SearchPage.test.tsx: API not reachable (no connection): message and retry`
- Frontend: `SearchPage.test.tsx: a slow old answer does not replace a newer one`
- Frontend: `SearchPage.test.tsx: an empty database leads to the import`
- Frontend: `SearchPage.test.tsx: an invalid filter is explained in German`
- Frontend: `SearchPage.test.tsx: an unexpected error of the API has its own message`
- Frontend: `SearchPage.test.tsx: filters from the URL fill the fields and reach the API`
- Frontend: `SearchPage.test.tsx: paging keeps the filter, a new search starts on page 1`
- Frontend: `SearchPage.test.tsx: shows loading first and then the studies`
- Frontend: `StudyPage.test.tsx: an unknown study gives a clear message`
- Frontend: `StudyPage.test.tsx: shows the study and loads instances on request`
- Frontend: `translations.test.ts: an unknown message stays visible`
- Frontend: `translations.test.ts: reason from the test data has a translation: Not a readable DICOM file`
- Frontend: `translations.test.ts: reason from the test data has a translation: Required tag missing: Modality`
- Frontend: `translations.test.ts: reason from the test data has a translation: Required tag missing: PatientID`
- Frontend: `translations.test.ts: reason from the test data has a translation: Required tag missing: SOPInstanceUID`
- Frontend: `translations.test.ts: reason from the test data has a translation: Required tag missing: SeriesInstanceUID`
- Frontend: `translations.test.ts: reason from the test data has a translation: Required tag missing: StudyInstanceUID`
- Frontend: `translations.test.ts: reason from the test data has a translation: SOP Instance UID already exists`
- Frontend: `translations.test.ts: reason from the test data has a translation: Series belongs to a different study`
- Frontend: `translations.test.ts: reason from the test data has a translation: Study belongs to a different patient`
- Frontend: `translations.test.ts: translates: Failed to read the request form. Request body too large. The max request body size is 104857600 bytes.`
- Frontend: `translations.test.ts: translates: File 2 is larger than 20 MB.`
- Frontend: `translations.test.ts: translates: File could not be opened`
- Frontend: `translations.test.ts: translates: Instance belongs to a different series`
- Frontend: `translations.test.ts: translates: Optional tag invalid: StudyDate`
- Frontend: `translations.test.ts: translates: Required tag invalid: Modality`
- Frontend: `translations.test.ts: translates: Required tag missing: PatientID`
- Frontend: `translations.test.ts: translates: Value differs from the stored series: Modality`
- Frontend: `translations.test.ts: translates: Value differs from the stored study: StudyDate`
- E2E: `app.spec.ts: import, search and detail`
- E2E: `app.spec.ts: search by keyboard, back button and reload`
- E2E: `app.spec.ts: the same files are skipped the second time`
