import { useEffect, useRef, useState, type FormEvent } from 'react'
import { ExternalLink, LoaderCircle, Search } from 'lucide-react'
import { ApiError, apiClient, isAbortError } from '../api/client'
import type { Coordinates, ReverseGeocodeResponse } from '../api/types'
import {
  buildOsmUrl,
  formatCoordinate,
  formatCoordinates,
  PRECISION_HINTS,
  PRECISION_LABELS,
} from '../utils/labels'
import { AddressMap } from './AddressMap'
import { ComponentsGrid } from './ComponentsGrid'
import { CopyButton } from './CopyButton'
import { ErrorPanel } from './ErrorPanel'
import { WarningsList } from './WarningsList'

const INITIAL_COORDINATES: Coordinates = {
  latitude: 55.7583389,
  longitude: 37.6110096,
}

export function ReverseGeocodeSection() {
  const [latitude, setLatitude] = useState(formatCoordinate(INITIAL_COORDINATES.latitude))
  const [longitude, setLongitude] = useState(formatCoordinate(INITIAL_COORDINATES.longitude))
  const [picked, setPicked] = useState<Coordinates | null>(INITIAL_COORDINATES)
  const [result, setResult] = useState<ReverseGeocodeResponse | null>(null)
  const [error, setError] = useState<ApiError | null>(null)
  const [validationError, setValidationError] = useState<string | null>(null)
  const [loading, setLoading] = useState(false)
  const abortRef = useRef<AbortController | null>(null)
  const lastRequestRef = useRef<Coordinates>(INITIAL_COORDINATES)

  useEffect(
    () => () => {
      const controller = abortRef.current
      abortRef.current = null
      controller?.abort()
    },
    [],
  )

  async function runReverse(lat: number, lon: number) {
    abortRef.current?.abort()
    const controller = new AbortController()
    abortRef.current = controller
    lastRequestRef.current = { latitude: lat, longitude: lon }
    setLoading(true)
    setError(null)
    setValidationError(null)
    setResult(null)

    try {
      const response = await apiClient.reverseGeocode(lat, lon, controller.signal)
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
    const lat = parseCoordinate(latitude)
    const lon = parseCoordinate(longitude)
    const errors: string[] = []
    if (lat === null || lat < -90 || lat > 90) {
      errors.push('Широта должна быть числом от −90 до 90.')
    }
    if (lon === null || lon < -180 || lon > 180) {
      errors.push('Долгота должна быть числом от −180 до 180.')
    }

    setValidationError(errors.length > 0 ? errors.join(' ') : null)
    setError(null)
    if (errors.length > 0 || lat === null || lon === null) {
      return
    }

    const coordinates = { latitude: lat, longitude: lon }
    setPicked(coordinates)
    void runReverse(lat, lon)
  }

  function handlePick(coordinates: Coordinates) {
    const rounded = {
      latitude: Number(coordinates.latitude.toFixed(6)),
      longitude: Number(coordinates.longitude.toFixed(6)),
    }
    setLatitude(formatCoordinate(rounded.latitude))
    setLongitude(formatCoordinate(rounded.longitude))
    setPicked(rounded)
    void runReverse(rounded.latitude, rounded.longitude)
  }

  function handleCoordinateChange(setter: (value: string) => void, value: string) {
    setter(value)
    if (validationError) {
      setValidationError(null)
    }
  }

  function handleReset() {
    abortRef.current?.abort()
    abortRef.current = null
    setLatitude('')
    setLongitude('')
    setPicked(null)
    setResult(null)
    setError(null)
    setValidationError(null)
    setLoading(false)
  }

  const currentMapLabel = picked
    ? `Выбранная точка: ${formatCoordinates(picked.latitude, picked.longitude)}`
    : 'Точка не выбрана'

  return (
    <section className="reverse-section" aria-labelledby="reverse-heading">
      <header className="reverse-section__header">
        <div>
          <p className="section-eyebrow">Обратное геокодирование</p>
          <h2 id="reverse-heading">Координаты → ближайший адрес</h2>
        </div>
        <p className="reverse-section__lead">
          Введите широту и долготу или выберите точку на карте. Nominatim вернёт ближайший
          адрес, его компоненты и расстояние до найденного объекта.
        </p>
      </header>

      <div className="card reverse-card">
        <div className="reverse-layout">
          <div className="reverse-map-pane">
            <div className="map-frame reverse-map-frame">
              <AddressMap
                coordinates={picked}
                label={currentMapLabel}
                precision="unknown"
                zoom={16}
                ariaLabel="Карта для выбора точки обратного геокодирования"
                onPick={handlePick}
                preserveZoomOnChange
              />
            </div>
            <p className="reverse-map-caption">
              Кликните по карте или перетащите маркер — запрос выполнится автоматически;
              масштаб при постановке точки не меняется.
              <br />
              {picked ? (
                <>
                  Выбранная точка:{' '}
                  <span>{formatCoordinates(picked.latitude, picked.longitude)}</span>
                </>
              ) : (
                'Точка не выбрана.'
              )}
            </p>
          </div>

          <div className="reverse-content">
            <form className="reverse-form" onSubmit={handleSubmit} noValidate>
              <div className="tool-field-row">
                <div className="tool-field">
                  <label htmlFor="reverse-latitude">Широта, °</label>
                  <input
                    id="reverse-latitude"
                    className="tool-input"
                    type="text"
                    inputMode="decimal"
                    aria-label="Широта"
                    value={latitude}
                    onChange={(event) =>
                      handleCoordinateChange(setLatitude, event.target.value)
                    }
                    placeholder="55.758339"
                    autoComplete="off"
                    aria-describedby="reverse-coordinates-hint"
                  />
                </div>
                <div className="tool-field">
                  <label htmlFor="reverse-longitude">Долгота, °</label>
                  <input
                    id="reverse-longitude"
                    className="tool-input"
                    type="text"
                    inputMode="decimal"
                    aria-label="Долгота"
                    value={longitude}
                    onChange={(event) =>
                      handleCoordinateChange(setLongitude, event.target.value)
                    }
                    placeholder="37.611010"
                    autoComplete="off"
                    aria-describedby="reverse-coordinates-hint"
                  />
                </div>
              </div>

              <p className="tool-note reverse-hint" id="reverse-coordinates-hint">
                Например: 55.758339, 37.611010 — Москва, Тверская улица, 7. Допускается
                десятичная запятая.
              </p>

              {validationError && (
                <p className="tool-error" role="alert">
                  {validationError}
                </p>
              )}

              <div className="tool-actions">
                <button
                  type="submit"
                  className="btn btn-primary tool-button"
                  disabled={loading}
                >
                  {loading ? (
                    <LoaderCircle size={16} className="spin" aria-hidden="true" />
                  ) : (
                    <Search size={16} aria-hidden="true" />
                  )}
                  <span>{loading ? 'Ищем адрес…' : 'Найти адрес по координатам'}</span>
                </button>
                <button
                  type="button"
                  className="btn btn-secondary tool-button"
                  onClick={handleReset}
                >
                  Сбросить
                </button>
              </div>
            </form>

            {error && (
              <ErrorPanel
                error={error}
                headingId="reverse-error-heading"
                onRetry={() => {
                  const last = lastRequestRef.current
                  void runReverse(last.latitude, last.longitude)
                }}
              />
            )}

            {result && (
              <article className="reverse-result" aria-labelledby="reverse-result-heading">
                <header className="reverse-result__head">
                  <div>
                    <p className="section-eyebrow">Найденный адрес</p>
                    <h3 id="reverse-result-heading">{result.normalizedAddress}</h3>
                  </div>
                  <span
                    className="precision-badge"
                    data-precision={result.precision}
                    title={PRECISION_HINTS[result.precision]}
                  >
                    {PRECISION_LABELS[result.precision]}
                  </span>
                </header>

                <p className="reverse-result__matched">
                  <span>Адрес в OpenStreetMap</span>
                  {result.matchedAddress}
                </p>

                <dl className="reverse-facts">
                  <div>
                    <dt>Координаты объекта</dt>
                    <dd>
                      {formatCoordinates(
                        result.coordinates.latitude,
                        result.coordinates.longitude,
                      )}
                    </dd>
                  </div>
                  <div>
                    <dt>Расстояние от выбранной точки</dt>
                    <dd>{formatDistance(result.distanceMeters)}</dd>
                  </div>
                  <div>
                    <dt>Источник</dt>
                    <dd>Nominatim · ID {result.providerPlaceId}</dd>
                  </div>
                </dl>

                <div className="reverse-result__actions">
                  <CopyButton
                    text={formatCoordinates(
                      result.coordinates.latitude,
                      result.coordinates.longitude,
                    )}
                    label="Копировать координаты объекта"
                    ariaLabel="Копировать координаты найденного объекта"
                  />
                  <a
                    className="reverse-osm-link"
                    href={buildOsmUrl(
                      result.coordinates.latitude,
                      result.coordinates.longitude,
                    )}
                    target="_blank"
                    rel="noopener noreferrer"
                  >
                    Открыть в OpenStreetMap
                    <ExternalLink size={13} aria-hidden="true" />
                  </a>
                </div>

                <ComponentsGrid components={result.components} />
                <WarningsList warnings={result.warnings} />
              </article>
            )}
          </div>
        </div>
      </div>
    </section>
  )
}

function parseCoordinate(value: string): number | null {
  const normalized = value.trim().replace(',', '.')
  if (!/^[+-]?(?:\d+(?:\.\d*)?|\.\d+)$/.test(normalized)) {
    return null
  }

  const parsed = Number(normalized)
  return Number.isFinite(parsed) ? parsed : null
}

function formatDistance(distanceMeters: number | null): string {
  if (distanceMeters === null) {
    return '—'
  }

  return distanceMeters < 1000
    ? `≈ ${Math.round(distanceMeters)} м`
    : `≈ ${(distanceMeters / 1000).toFixed(1).replace('.', ',')} км`
}
