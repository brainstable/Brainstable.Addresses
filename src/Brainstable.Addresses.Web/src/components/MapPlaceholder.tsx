import { MapPin, Route } from 'lucide-react'

export type MapPlaceholderState = 'idle' | 'normalized' | 'locating' | 'error'

interface MapPlaceholderProps {
  state: MapPlaceholderState
}

const COPY: Record<
  MapPlaceholderState,
  { eyebrow: string; title: string; text: string }
> = {
  idle: {
    eyebrow: 'Карта',
    title: 'Точка на карте',
    text: 'После геокодирования здесь появятся координаты и интерактивная карта на Sweety.',
  },
  normalized: {
    eyebrow: 'Остался один шаг',
    title: 'Покажем адрес на карте',
    text: 'Нажмите «Найти координаты», чтобы поставить точку и проверить, насколько точно адрес совпал с картой.',
  },
  locating: {
    eyebrow: 'Ищем на карте',
    title: 'Определяем координаты…',
    text: 'Обращаемся к Nominatim. Обычно это занимает меньше секунды, но первый запрос может быть чуть дольше.',
  },
  error: {
    eyebrow: 'Карта',
    title: 'Пока без координат',
    text: 'Исправьте причину ошибки или попробуйте повторить запрос — и точка появится на карте.',
  },
}

export function MapPlaceholder({ state }: MapPlaceholderProps) {
  const copy = COPY[state]

  return (
    <aside className="card map-placeholder" aria-label="Область карты">
      <div className="map-placeholder__visual" aria-hidden="true">
        <svg className="map-placeholder__route" viewBox="0 0 420 230" fill="none">
          <path
            d="M-12 196C46 148 86 177 118 140C148 106 159 49 220 68C277 86 302 139 350 112C382 94 397 52 438 40"
            stroke="currentColor"
            strokeWidth="2"
            strokeLinecap="round"
            strokeDasharray="3 10"
          />
          <circle cx="121" cy="142" r="6" fill="currentColor" />
          <circle cx="223" cy="68" r="6" fill="currentColor" />
        </svg>
        <span className="map-placeholder__pin">
          <MapPin size={27} strokeWidth={2.1} />
        </span>
        <span className="map-note map-note--one">
          <Route size={13} aria-hidden="true" />
          55° 45′ N
        </span>
        <span className="map-note map-note--two">37° 37′ E</span>
      </div>

      <div className="map-placeholder__body">
        <p className="section-eyebrow">{copy.eyebrow}</p>
        <h2>{copy.title}</h2>
        <p>{copy.text}</p>
      </div>
    </aside>
  )
}
