import { RefreshCw } from 'lucide-react'
import type { ApiHealthStatus } from '../hooks/useApiHealth'

interface StatusBadgeProps {
  status: ApiHealthStatus
  onRetry: () => void
}

const LABELS: Record<ApiHealthStatus, string> = {
  checking: 'Проверяем API',
  online: 'API на связи',
  offline: 'API недоступен',
}

export function StatusBadge({ status, onRetry }: StatusBadgeProps) {
  return (
    <button
      type="button"
      className="api-status"
      data-status={status}
      onClick={onRetry}
      disabled={status === 'checking'}
      aria-label={`${LABELS[status]}. Нажмите, чтобы проверить соединение ещё раз.`}
      title="Проверить соединение с API"
    >
      <span className="api-status__dot" aria-hidden="true" />
      <span>{LABELS[status]}</span>
      <RefreshCw
        size={13}
        aria-hidden="true"
        className={status === 'checking' ? 'spin' : ''}
      />
    </button>
  )
}
