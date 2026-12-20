import { useEffect, useState, type FormEvent } from 'react'
import { ExternalLink, LoaderCircle, Search } from 'lucide-react'
import { ApiError, apiClient } from '../api/client'
import type {
  WeatherStation,
  WeatherStationLookupResponse,
  WeatherStationStatusResponse,
} from '../api/types'
import { buildOsmUrl, formatCoordinate, formatCoordinates } from '../utils/labels'
import { CopyButton } from './CopyButton'

function getErrorMessage(error: unknown): string {
  return error instanceof ApiError
    ? error.detail || error.message
    : 'Не удалось выполнить запрос. Попробуйте ещё раз.'
}

export function WeatherStationSection() {
  const [wmoId, setWmoId] = useState('27612')
  const [result, setResult] = useState<WeatherStationLookupResponse | null>(null)
  const [status, setStatus] = useState<WeatherStationStatusResponse | null>(null)
  const [statusError, setStatusError] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(false)

  useEffect(() => {
    const controller = new AbortController()
    void apiClient
      .getWeatherStationStatus(controller.signal)
      .then((nextStatus) => {
        if (!controller.signal.aborted) {
          setStatus(nextStatus)
          setStatusError(null)
        }
      })
      .catch((caught: unknown) => {
        if (!controller.signal.aborted) {
          setStatusError(getErrorMessage(caught))
        }
      })

    return () => controller.abort()
  }, [])

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!/^\d{5}$/.test(wmoId)) {
      setError('Введите пятизначный WMO ID метеостанции.')
      setResult(null)
      return
    }

    setLoading(true)
    setError(null)
    setResult(null)
    try {
      setResult(await apiClient.getWeatherStation(wmoId))
    } catch (caught: unknown) {
      setError(getErrorMessage(caught))
    } finally {
      setLoading(false)
    }
  }

  return (
    <section className="reverse-section weather-section" aria-labelledby="weather-stations-heading">
      <header className="reverse-section__header">
        <div>
          <p className="section-eyebrow">Справочник метеостанций</p>
          <h2 id="weather-stations-heading">Метеостанция по SYNOP / WMO ID</h2>
        </div>
        <p className="reverse-section__lead">
          Введите пятизначный номер WMO из заголовка SYNOP — вернём название станции
          на русском и оригинальное, координаты, высоту и страну.
        </p>
      </header>

      <div className="card weather-card">
        <p className="weather-status">
          {status
            ? `Станций в справочнике: ${status.stationCount.toLocaleString('ru-RU')} · с русскими названиями: ${status.withRussianNameCount.toLocaleString('ru-RU')} · с высотой: ${status.withElevationCount.toLocaleString('ru-RU')}`
            : 'Загружаем справочник метеостанций…'}
        </p>

        {statusError && (
          <p className="tool-error" role="alert">
            {statusError}
          </p>
        )}

        <form className="weather-search-form" onSubmit={handleSubmit} noValidate>
          <div className="weather-search-row">
            <div className="tool-field">
              <label htmlFor="weather-wmo-id">WMO ID метеостанции</label>
              <input
                id="weather-wmo-id"
                className="tool-input weather-input"
                type="text"
                inputMode="numeric"
                maxLength={5}
                value={wmoId}
                onChange={(event) => {
                  setWmoId(event.target.value.replace(/\D/g, '').slice(0, 5))
                  setError(null)
                }}
                placeholder="Например, 27612"
                autoComplete="off"
              />
            </div>

            <div className="tool-actions">
              <button type="submit" className="btn btn-primary tool-button" disabled={loading}>
                {loading ? (
                  <LoaderCircle size={16} className="spin" aria-hidden="true" />
                ) : (
                  <Search size={16} aria-hidden="true" />
                )}
                <span>{loading ? 'Ищем…' : 'Найти станцию'}</span>
              </button>
            </div>
          </div>

          <p className="tool-note">
            Например, <code>27612</code> — Москва. Ведущие нули важны: <code>01001</code> —
            Ян-Майен. WMO ID — пять цифр из SYNOP; это не ICAO и не внутренний номер станции.
            Аэропорты и их коды пока не подключены.
          </p>
        </form>

        {error && (
          <p className="tool-error" role="alert">
            {error}
          </p>
        )}

        {result && (
          <div className="weather-results">
            <p className="weather-results__count">
              WMO ID {result.wmoId}: найдено станций — {result.stations.length}
            </p>
            <div className="weather-list">
              {result.stations.map((station, index) => (
                <WeatherStationCard
                  key={`${station.wmoId}-${index}`}
                  station={station}
                />
              ))}
            </div>
          </div>
        )}

        <p className="tool-note">
          Объединённый справочник:{' '}
          <a href="https://github.com/f2re/MeteoStantions" target="_blank" rel="noreferrer">
            f2re/MeteoStantions
          </a>
          {' '}(русские и английские названия),{' '}
          <a href="http://meteomaps.ru/meteostation_codes.html" target="_blank" rel="noreferrer">
            meteomaps.ru
          </a>
          {' '}и{' '}
          <a href="http://esimo.ru/" target="_blank" rel="noreferrer">
            ЕСИМО / РИХМИ-ВДЦ
          </a>
          . Русское название показывается, когда оно есть в источнике; иначе — оригинальное.
          Для координат из источников с долготой 0–360° выполнено приведение к −180…180°.
        </p>
      </div>
    </section>
  )
}

function WeatherStationCard({ station }: { station: WeatherStation }) {
  const title = station.nameRu ?? station.nameEn ?? `WMO ${station.wmoId}`
  const alternateName =
    station.nameRu && station.nameEn && station.nameEn !== station.nameRu
      ? station.nameEn
      : null
  const country = station.countryRu ?? station.countryEn ?? '—'
  const coordinates = formatCoordinates(station.latitude, station.longitude)

  return (
    <article className="weather-station">
      <header className="weather-station__head">
        <div>
          <h4>{title}</h4>
          {alternateName && <p className="weather-station__original">{alternateName}</p>}
        </div>
        <span className="weather-wmo">WMO {station.wmoId}</span>
      </header>

      <dl className="weather-facts">
        <div>
          <dt>Страна</dt>
          <dd>{country}</dd>
        </div>
        <div>
          <dt>Широта</dt>
          <dd>{formatCoordinate(station.latitude)}</dd>
        </div>
        <div>
          <dt>Долгота</dt>
          <dd>{formatCoordinate(station.longitude)}</dd>
        </div>
        <div>
          <dt>Высота</dt>
          <dd>
            {station.elevationMeters === null
              ? 'не указана'
              : `${station.elevationMeters.toLocaleString('ru-RU')} м`}
          </dd>
        </div>
      </dl>

      <div className="weather-station__actions">
        <CopyButton
          text={coordinates}
          label="Копировать координаты"
          ariaLabel="Копировать координаты метеостанции"
        />
        <a
          className="reverse-osm-link"
          href={buildOsmUrl(station.latitude, station.longitude)}
          target="_blank"
          rel="noopener noreferrer"
        >
          Открыть в OpenStreetMap
          <ExternalLink size={13} aria-hidden="true" />
        </a>
        {station.source && (
          <a
            className="reverse-osm-link weather-source-link"
            href={station.source}
            target="_blank"
            rel="noopener noreferrer"
          >
            Источник: {sourceLabel(station.source)}
          </a>
        )}
      </div>
    </article>
  )
}

function sourceLabel(source: string): string {
  if (source.includes('f2re')) {
    return 'f2re/MeteoStantions'
  }
  if (source.includes('meteomaps.ru')) {
    return 'meteomaps.ru'
  }
  if (source.includes('esimo.ru')) {
    return 'ЕСИМО'
  }
  return 'источник'
}
