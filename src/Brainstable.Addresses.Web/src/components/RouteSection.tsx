import { useEffect, useRef, useState, type FormEvent } from 'react'
import { LoaderCircle, Route as RouteIcon } from 'lucide-react'
import { ApiError, apiClient, isAbortError } from '../api/client'
import type { Coordinates, RouteResponse, RouteStep } from '../api/types'
import { formatCoordinates } from '../utils/labels'
import { ErrorPanel } from './ErrorPanel'
import { RouteMap } from './RouteMap'

const EXAMPLE = {
  fromLatitude: 55.7558,
  fromLongitude: 37.6173,
  toLatitude: 55.7583389,
  toLongitude: 37.6110096,
}

interface RouteRequestCoordinates {
  fromLatitude: number
  fromLongitude: number
  toLatitude: number
  toLongitude: number
}

export function RouteSection() {
  const [fromLatitude, setFromLatitude] = useState(formatCoordinate(EXAMPLE.fromLatitude))
  const [fromLongitude, setFromLongitude] = useState(formatCoordinate(EXAMPLE.fromLongitude))
  const [toLatitude, setToLatitude] = useState(formatCoordinate(EXAMPLE.toLatitude))
  const [toLongitude, setToLongitude] = useState(formatCoordinate(EXAMPLE.toLongitude))
  const [result, setResult] = useState<RouteResponse | null>(null)
  const [error, setError] = useState<ApiError | null>(null)
  const [validationError, setValidationError] = useState<string | null>(null)
  const [loading, setLoading] = useState(false)
  const [activePoint, setActivePoint] = useState<'a' | 'b'>('a')
  const abortRef = useRef<AbortController | null>(null)
  const lastRequestRef = useRef<RouteRequestCoordinates>({
    fromLatitude: Number(formatCoordinate(EXAMPLE.fromLatitude)),
    fromLongitude: Number(formatCoordinate(EXAMPLE.fromLongitude)),
    toLatitude: Number(formatCoordinate(EXAMPLE.toLatitude)),
    toLongitude: Number(formatCoordinate(EXAMPLE.toLongitude)),
  })

  useEffect(
    () => () => {
      const controller = abortRef.current
      abortRef.current = null
      controller?.abort()
    },
    [],
  )

  async function runRoute(coordinates: RouteRequestCoordinates) {
    abortRef.current?.abort()
    const controller = new AbortController()
    abortRef.current = controller
    lastRequestRef.current = coordinates
    setLoading(true)
    setError(null)
    setValidationError(null)
    setResult(null)

    try {
      const response = await apiClient.buildRoute(
        coordinates.fromLatitude,
        coordinates.fromLongitude,
        coordinates.toLatitude,
        coordinates.toLongitude,
        controller.signal,
      )
      if (!controller.signal.aborted) {
        setResult(response)
      }
    } catch (caught: unknown) {
      if (isAbortError(caught) || controller.signal.aborted) {
        return
      }

      setError(
        caught instanceof ApiError
          ? caught
          : new ApiError(
              0,
              'UNKNOWN_ERROR',
              'Не удалось выполнить запрос',
              'Произошла непредвиденная ошибка в браузере. Попробуйте ещё раз.',
              null,
            ),
      )
    } finally {
      if (abortRef.current === controller) {
        abortRef.current = null
        setLoading(false)
      }
    }
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const fromLat = parseCoordinate(fromLatitude)
    const fromLon = parseCoordinate(fromLongitude)
    const toLat = parseCoordinate(toLatitude)
    const toLon = parseCoordinate(toLongitude)
    const errors: string[] = []
    if (fromLat === null || fromLat < -90 || fromLat > 90) {
      errors.push('Широта точки А должна быть числом от −90 до 90.')
    }
    if (fromLon === null || fromLon < -180 || fromLon > 180) {
      errors.push('Долгота точки А должна быть числом от −180 до 180.')
    }
    if (toLat === null || toLat < -90 || toLat > 90) {
      errors.push('Широта точки Б должна быть числом от −90 до 90.')
    }
    if (toLon === null || toLon < -180 || toLon > 180) {
      errors.push('Долгота точки Б должна быть числом от −180 до 180.')
    }

    setValidationError(errors.length > 0 ? errors.join(' ') : null)
    setError(null)
    if (errors.length > 0 || fromLat === null || fromLon === null || toLat === null || toLon === null) {
      return
    }

    void runRoute({
      fromLatitude: fromLat,
      fromLongitude: fromLon,
      toLatitude: toLat,
      toLongitude: toLon,
    })
  }

  function clearValidation() {
    if (validationError) {
      setValidationError(null)
    }
  }

  function handleReset() {
    abortRef.current?.abort()
    abortRef.current = null
    setFromLatitude('')
    setFromLongitude('')
    setToLatitude('')
    setToLongitude('')
    setResult(null)
    setError(null)
    setValidationError(null)
    setLoading(false)
    setActivePoint('a')
  }

  function handleMapPick(coordinates: Coordinates) {
    const latitude = coordinates.latitude.toFixed(6)
    const longitude = coordinates.longitude.toFixed(6)
    setResult(null)
    setError(null)
    setValidationError(null)
    if (activePoint === 'a') {
      setFromLatitude(latitude)
      setFromLongitude(longitude)
      setActivePoint('b')
    } else {
      setToLatitude(latitude)
      setToLongitude(longitude)
      setActivePoint('a')
    }
  }

  const mapPointA = parseMapPoint(fromLatitude, fromLongitude)
  const mapPointB = parseMapPoint(toLatitude, toLongitude)

  return (
    <section className="reverse-section route-section" aria-labelledby="route-heading">
      <header className="reverse-section__header">
        <div>
          <p className="section-eyebrow">Маршрут по OpenStreetMap</p>
          <h2 id="route-heading">Маршрут по дорогам</h2>
        </div>
        <p className="reverse-section__lead">
          Укажите координаты точек А и Б — OSRM построит автомобильный маршрут по данным
          OpenStreetMap. Базовый адрес OSRM настраивается и может быть заменён на собственный.
        </p>
      </header>

      <div className="card reverse-card route-card">
        <div className="reverse-layout route-layout">
          <div className="reverse-map-pane">
            <div className="map-frame reverse-map-frame route-map-frame">
              <RouteMap
                route={result}
                pointA={mapPointA}
                pointB={mapPointB}
                onMapClick={handleMapPick}
              />
            </div>
            <p className="reverse-map-caption">
              Клик по карте ставит активную точку — сначала <span>А</span>, затем <span>Б</span>.
              Активная карточка выделена цветом; чтобы изменить другую точку, щёлкните по её полю.
              После расчёта появится линия маршрута по дорогам OSRM.
            </p>
          </div>

          <div className="reverse-content">
            <form className="reverse-form route-form" onSubmit={handleSubmit} noValidate>
              <div className="route-points">
                <fieldset className={`route-point${activePoint === 'a' ? ' is-active' : ''}`}>
                  <legend>А</legend>
                  <div className="tool-field-row">
                    <div className="tool-field">
                      <label htmlFor="route-from-latitude">Широта точки А</label>
                      <input
                        id="route-from-latitude"
                        className="tool-input"
                        type="text"
                        inputMode="decimal"
                        value={fromLatitude}
                        onChange={(event) => {
                          setFromLatitude(event.target.value)
                          setActivePoint('a')
                          setResult(null)
                          clearValidation()
                        }}
                        onFocus={() => setActivePoint('a')}
                        autoComplete="off"
                      />
                    </div>
                    <div className="tool-field">
                      <label htmlFor="route-from-longitude">Долгота точки А</label>
                      <input
                        id="route-from-longitude"
                        className="tool-input"
                        type="text"
                        inputMode="decimal"
                        value={fromLongitude}
                        onChange={(event) => {
                          setFromLongitude(event.target.value)
                          setActivePoint('a')
                          setResult(null)
                          clearValidation()
                        }}
                        onFocus={() => setActivePoint('a')}
                        autoComplete="off"
                      />
                    </div>
                  </div>
                </fieldset>

                <fieldset className={`route-point${activePoint === 'b' ? ' is-active' : ''}`}>
                  <legend>Б</legend>
                  <div className="tool-field-row">
                    <div className="tool-field">
                      <label htmlFor="route-to-latitude">Широта точки Б</label>
                      <input
                        id="route-to-latitude"
                        className="tool-input"
                        type="text"
                        inputMode="decimal"
                        value={toLatitude}
                        onChange={(event) => {
                          setToLatitude(event.target.value)
                          setActivePoint('b')
                          setResult(null)
                          clearValidation()
                        }}
                        onFocus={() => setActivePoint('b')}
                        autoComplete="off"
                      />
                    </div>
                    <div className="tool-field">
                      <label htmlFor="route-to-longitude">Долгота точки Б</label>
                      <input
                        id="route-to-longitude"
                        className="tool-input"
                        type="text"
                        inputMode="decimal"
                        value={toLongitude}
                        onChange={(event) => {
                          setToLongitude(event.target.value)
                          setActivePoint('b')
                          setResult(null)
                          clearValidation()
                        }}
                        onFocus={() => setActivePoint('b')}
                        autoComplete="off"
                      />
                    </div>
                  </div>
                </fieldset>
              </div>

              {validationError && (
                <p className="tool-error" role="alert">
                  {validationError}
                </p>
              )}

              <div className="tool-actions">
                <button type="submit" className="btn btn-primary tool-button" disabled={loading}>
                  {loading ? (
                    <LoaderCircle size={16} className="spin" aria-hidden="true" />
                  ) : (
                    <RouteIcon size={16} aria-hidden="true" />
                  )}
                  <span>{loading ? 'Строим маршрут…' : 'Построить маршрут'}</span>
                </button>
                <button
                  type="button"
                  className="btn btn-secondary tool-button"
                  onClick={handleReset}
                >
                  Сбросить
                </button>
              </div>

              <p className="tool-note">
                Пример: от Тверской улицы, 7 до центральной части Москвы — точки А и Б.
                Координаты можно вводить с десятичной запятой. Сейчас используется демо-сервер
                OSRM; собственный подключается через <code>Routing:BaseUrl</code>.
              </p>
            </form>

            {error && (
              <ErrorPanel
                error={error}
                headingId="route-error-heading"
                onRetry={() => void runRoute(lastRequestRef.current)}
              />
            )}

            {result && (
              <article className="route-result" aria-labelledby="route-result-heading">
                <header className="reverse-result__head">
                  <div>
                    <p className="section-eyebrow">Маршрут найден</p>
                    <h3 id="route-result-heading">
                      {formatRouteDistance(result.distanceMeters)} ·{' '}
                      {formatRouteDuration(result.durationSeconds)}
                    </h3>
                  </div>
                  <span className="route-provider-badge">
                    {result.provider.toUpperCase()} · {profileLabel(result.profile)}
                  </span>
                </header>

                <dl className="reverse-facts route-facts">
                  <div>
                    <dt>Расстояние</dt>
                    <dd>{formatRouteDistance(result.distanceMeters)}</dd>
                  </div>
                  <div>
                    <dt>Время в пути</dt>
                    <dd>{formatRouteDuration(result.durationSeconds)}</dd>
                  </div>
                  <div>
                    <dt>Профиль</dt>
                    <dd>{result.profile}</dd>
                  </div>
                </dl>

                <p className="reverse-result__matched">
                  <span>Координаты для расчёта</span>
                      А: {formatCoordinates(result.from.latitude, result.from.longitude)}
                      <br />
                      Б: {formatCoordinates(result.to.latitude, result.to.longitude)}
                </p>

                {result.steps.length > 0 && (
                  <details className="route-steps">
                    <summary>Шаги маршрута ({result.steps.length})</summary>
                    <ol>
                      {result.steps.map((step, index) => (
                        <li key={`${index}-${step.distanceMeters}-${step.roadName ?? ''}`}>
                          <span>{describeStep(step)}</span>
                          {step.roadName && (
                            <span className="route-step__road">{step.roadName}</span>
                          )}
                          <span className="route-step__distance">
                            {formatRouteDistance(step.distanceMeters)}
                          </span>
                        </li>
                      ))}
                    </ol>
                  </details>
                )}
              </article>
            )}
          </div>
        </div>
      </div>
    </section>
  )
}

function formatCoordinate(value: number): string {
  return value.toFixed(6)
}

function parseCoordinate(value: string): number | null {
  const normalized = value.trim().replace(',', '.')
  if (!/^[+-]?(?:\d+(?:\.\d*)?|\.\d+)$/.test(normalized)) {
    return null
  }

  const parsed = Number(normalized)
  return Number.isFinite(parsed) ? parsed : null
}

function parseMapPoint(latitudeText: string, longitudeText: string): Coordinates | null {
  const latitude = parseCoordinate(latitudeText)
  const longitude = parseCoordinate(longitudeText)
  if (
    latitude === null ||
    longitude === null ||
    latitude < -90 ||
    latitude > 90 ||
    longitude < -180 ||
    longitude > 180
  ) {
    return null
  }

  return { latitude, longitude }
}

function formatRouteDistance(distanceMeters: number): string {
  if (distanceMeters < 1000) {
    return `${Math.round(distanceMeters)} м`
  }

  return `${(distanceMeters / 1000).toFixed(2).replace('.', ',')} км`
}

function formatRouteDuration(seconds: number): string {
  if (seconds < 60) {
    return `${Math.max(1, Math.round(seconds))} с`
  }

  if (seconds < 3600) {
    return `${Math.round(seconds / 60)} мин`
  }

  const hours = Math.floor(seconds / 3600)
  const minutes = Math.round((seconds % 3600) / 60)
  return minutes > 0 ? `${hours} ч ${minutes} мин` : `${hours} ч`
}

function profileLabel(profile: string): string {
  const labels: Record<string, string> = {
    driving: 'автомобиль',
    foot: 'пешком',
    bike: 'велосипед',
  }
  return labels[profile] ?? profile
}

function describeStep(step: RouteStep): string {
  const type = step.maneuverType
  if (!type) {
    return step.roadName ?? 'Участок маршрута'
  }

  if (type === 'depart') {
    return 'Начало движения'
  }
  if (type === 'arrive') {
    return 'Прибытие'
  }

  const typeLabels: Record<string, string> = {
    turn: 'Поворот',
    'new name': 'Смена названия',
    continue: 'Продолжайте движение',
    merge: 'Слияние',
    'on ramp': 'Выезд на дорогу',
    'off ramp': 'Съезд с дороги',
    fork: 'Развилка',
    roundabout: 'Круговое движение',
    'roundabout turn': 'Круговое движение',
    'end of road': 'Конец дороги',
  }
  const modifierLabels: Record<string, string> = {
    left: 'налево',
    right: 'направо',
    'slight left': 'плавно налево',
    'slight right': 'плавно направо',
    'sharp left': 'резко налево',
    'sharp right': 'резко направо',
    straight: 'прямо',
    uturn: 'разворот',
  }

  const base = typeLabels[type] ?? 'Движение'
  const modifier = step.maneuverModifier
    ? modifierLabels[step.maneuverModifier] ?? step.maneuverModifier
    : null
  return modifier ? `${base} ${modifier}` : base
}
