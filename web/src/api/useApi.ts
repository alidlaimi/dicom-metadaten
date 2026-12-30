import { useEffect, useState } from 'react'
import { ApiError, getJson } from './client'

export type ApiState<T> =
  | { status: 'loading' }
  | { status: 'error'; error: ApiError; retry: () => void }
  | { status: 'success'; data: T }

/** Loads data for a path and loads again whenever the path changes. */
export function useApi<T>(path: string): ApiState<T> {
  const [attempt, setAttempt] = useState(0)
  const [result, setResult] = useState<{ key: string; data?: T; error?: ApiError }>()
  const key = `${attempt} ${path}`

  useEffect(() => {
    // The cleanup cancels the old request. A late answer can therefore never replace a newer one.
    const controller = new AbortController()
    getJson<T>(path, controller.signal).then(
      (data) => {
        if (!controller.signal.aborted) setResult({ key, data })
      },
      (error: unknown) => {
        if (controller.signal.aborted) return
        setResult({ key, error: error instanceof ApiError ? error : new ApiError('server') })
      },
    )
    return () => controller.abort()
  }, [key, path])

  // A result for another path is out of date and must not be shown.
  if (result?.key !== key) return { status: 'loading' }
  if (result.error) return { status: 'error', error: result.error, retry: () => setAttempt(attempt + 1) }
  return { status: 'success', data: result.data as T }
}
