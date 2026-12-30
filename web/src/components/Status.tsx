import type { ApiError } from '../api/client'
import { describeError } from '../translations'

export function Loading() {
  return (
    <p role="status" className="status">
      Wird geladen …
    </p>
  )
}

export function ErrorMessage({ error, onRetry }: { error: ApiError; onRetry?: () => void }) {
  const canRetry = error.kind === 'unreachable' || error.kind === 'server'
  return (
    <div role="alert" className="error">
      {describeError(error).map((text) => (
        <p key={text}>{text}</p>
      ))}
      {canRetry && onRetry && (
        <button type="button" onClick={onRetry}>
          Erneut versuchen
        </button>
      )}
    </div>
  )
}
