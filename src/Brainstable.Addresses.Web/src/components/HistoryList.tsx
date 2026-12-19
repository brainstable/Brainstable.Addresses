import { History, Trash2 } from 'lucide-react'
import type { HistoryEntry } from '../hooks/useRecentRequests'
import type { GarMatchStatus } from '../api/types'
import {
  formatCoordinates,
  formatHistoryTime,
  PRECISION_LABELS,
} from '../utils/labels'

const GAR_HISTORY_LABELS: Record<GarMatchStatus, string> = {
  exact: 'ГАР: подтверждён',
  partial: 'ГАР: частично',
  ambiguous: 'ГАР: выбор объекта',
  notFound: 'ГАР: не найден',
}

interface HistoryListProps {
  entries: HistoryEntry[]
  activeId: string | null
  onSelect: (entry: HistoryEntry) => void
  onClear: () => void
}

export function HistoryList({ entries, activeId, onSelect, onClear }: HistoryListProps) {
  return (
    <section className="history-section" aria-labelledby="history-heading">
      <header className="history-header">
        <div>
          <p className="section-eyebrow">
            <History size={14} aria-hidden="true" />
            Журнал
          </p>
          <h2 id="history-heading">Недавние запросы</h2>
        </div>
        <button type="button" className="clear-history" onClick={onClear}>
          <Trash2 size={15} aria-hidden="true" />
          Очистить историю
        </button>
      </header>

      <div className="history-grid">
        {entries.map((entry) => {
          const geocoded = entry.kind === 'geocode'
          const isGar = entry.kind === 'gar'
          return (
            <button
              key={entry.id}
              type="button"
              className="history-item"
              data-active={entry.id === activeId}
              onClick={() => onSelect(entry)}
              aria-label={`Открыть сохранённый результат для адреса: ${entry.input}`}
            >
              <span className="history-item__top">
                <span className="history-kind" data-kind={entry.kind}>
                  {geocoded ? 'Координаты' : isGar ? 'ГАР' : 'Нормализация'}
                </span>
                <time dateTime={entry.createdAt}>
                  {formatHistoryTime(entry.createdAt)}
                </time>
              </span>
              <span className="history-item__input">{entry.input}</span>
              <span className="history-item__normalized">
                {entry.result.normalizedAddress}
              </span>
              {geocoded && (
                <span className="history-item__meta">
                  <span
                    className="history-precision"
                    data-precision={entry.result.precision}
                  >
                    {PRECISION_LABELS[entry.result.precision]}
                  </span>
                  <span className="history-coordinates">
                    {formatCoordinates(
                      entry.result.coordinates.latitude,
                      entry.result.coordinates.longitude,
                    )}
                  </span>
                </span>
              )}
              {isGar && (
                <span className="history-item__meta">
                  <span
                    className="history-gar-status"
                    data-status={entry.result.gar.status}
                  >
                    {GAR_HISTORY_LABELS[entry.result.gar.status]}
                  </span>
                  {entry.result.gar.object && (
                    <span className="history-guid">
                      GUID {entry.result.gar.object.objectGuid.slice(0, 8)}…
                    </span>
                  )}
                </span>
              )}
            </button>
          )
        })}
      </div>
    </section>
  )
}
