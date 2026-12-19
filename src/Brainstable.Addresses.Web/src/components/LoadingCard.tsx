import { LoaderCircle } from 'lucide-react'
import type { RequestAction } from '../api/types'

interface LoadingCardProps {
  action: RequestAction
}

export function LoadingCard({ action }: LoadingCardProps) {
  const geocoding = action === 'geocode'
  const checkingGar = action === 'gar'

  return (
    <section className="card loading-card" role="status" aria-live="polite">
      <span className="loading-card__icon">
        <LoaderCircle size={25} className="spin" aria-hidden="true" />
      </span>
      <p className="section-eyebrow">
        {geocoding ? 'Ищем на карте' : checkingGar ? 'Проверяем в ГАР' : 'Разбираем адрес'}
      </p>
      <h2>
        {geocoding
          ? 'Определяем координаты…'
          : checkingGar
            ? 'Ищем адрес в ГАР…'
            : 'Нормализуем запись…'}
      </h2>
      <p>
        {geocoding
          ? 'Обращаемся к Nominatim. Обычно это занимает меньше секунды, но первый запрос может быть чуть дольше.'
          : checkingGar
            ? 'Обращаемся к официальному API ФИАС. Обычно ответ приходит за секунду.'
            : 'Приводим адрес к единому виду. Обычно это происходит мгновенно.'}
      </p>
      <div className="skeleton-lines" aria-hidden="true">
        <span />
        <span />
        <span />
      </div>
    </section>
  )
}
