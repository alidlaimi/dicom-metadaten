import type { components } from './schema'

type Schemas = components['schemas']

export type StudyPage = Schemas['PagedResultOfStudySummary']
export type StudySummary = Schemas['StudySummary']
export type StudyDetail = Schemas['StudyDetail']
export type SeriesSummary = Schemas['SeriesSummary']
export type InstanceSummary = Schemas['InstanceSummary']
export type ImportReport = Schemas['ImportReport']
export type ImportFileResult = Schemas['ImportFileResult']
type Problem = Schemas['ValidationProblemDetails']

export type ApiErrorKind = 'unreachable' | 'notFound' | 'invalid' | 'server'

/** Every failed request ends up as one of four kinds. The pages turn it into a German message. */
export class ApiError extends Error {
  readonly kind: ApiErrorKind
  /** Messages of the API per field, only for the kind "invalid". */
  readonly fields: Record<string, string[]>

  constructor(kind: ApiErrorKind, fields: Record<string, string[]> = {}) {
    super(kind)
    this.kind = kind
    this.fields = fields
  }
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  let response: Response
  try {
    response = await fetch(path, init)
  } catch (error) {
    // An aborted request is not a failure. The caller ignores it.
    if (init?.signal?.aborted) throw error
    throw new ApiError('unreachable')
  }

  if (response.ok) return (await response.json()) as T

  // The web server itself refuses very large uploads, before they reach the API.
  if (response.status === 413) throw new ApiError('invalid', { files: ['Request body too large'] })

  // The API always answers errors with ProblemDetails. Anything else comes from the proxy in front of it.
  const isProblem = response.headers.get('content-type')?.startsWith('application/problem+json')
  if (!isProblem) throw new ApiError('unreachable')
  if (response.status === 404) throw new ApiError('notFound')
  if (response.status >= 500) throw new ApiError('server')
  const problem = (await response.json()) as Problem
  throw new ApiError('invalid', problem.errors)
}

export function getJson<T>(path: string, signal: AbortSignal): Promise<T> {
  return request<T>(path, { signal })
}

export function importFiles(files: File[]): Promise<ImportReport> {
  const form = new FormData()
  for (const file of files) form.append('files', file)
  return request<ImportReport>('/api/imports', { method: 'POST', body: form })
}
