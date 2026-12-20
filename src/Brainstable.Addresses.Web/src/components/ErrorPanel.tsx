import { CircleAlert, RefreshCw } from 'lucide-react'
import type { ApiError } from '../api/client'

interface ErrorPanelProps {
  error: ApiError
  onRetry: () => void
  headingId?: string
}

export function ErrorPanel({ error, onRetry, headingId = 'error-heading' }: ErrorPanelProps) {
  const fieldErrors = Object.entries(error.problem?.errors ?? {})
  const traceId = error.problem?.traceId
  const retryAfter = error.problem?.retryAfterSeconds

  return (
    <section className="card error-card" role="alert" aria-labelledby={headingId}>
      <div className="error-card__icon" aria-hidden="true">
        <CircleAlert size={23} />
      </div>
      <div className="error-card__body">
        <p className="section-eyebrow">Не получилось</p>
        <h2 id={headingId}>{error.title}</h2>
        <p className="error-detail">{error.detail}</p>

        {fieldErrors.length > 0 && (
          <ul className="error-fields">
            {fieldErrors.map(([field, messages]) => (
              <li key={field}>
                <code>{field}</code>
                <span>{messages.join(' ')}</span>
              </li>
            ))}
          </ul>
        )}

        {retryAfter !== undefined && (
          <p className="error-retry">
            Геокодер просит повторить запрос через {retryAfter} с.
          </p>
        )}

        <div className="error-actions">
          <button type="button" className="btn btn-secondary" onClick={onRetry}>
            <RefreshCw size={16} aria-hidden="true" />
            Попробовать снова
          </button>
        </div>

        <dl className="error-meta">
          <div>
            <dt>Код</dt>
            <dd>{error.code}</dd>
          </div>
          {traceId && (
            <div>
              <dt>Trace ID</dt>
              <dd>{traceId}</dd>
            </div>
          )}
        </dl>
      </div>
    </section>
  )
}
