import { useEffect, useRef, useState } from 'react'
import { ArrowUpRight, MapPinned } from 'lucide-react'
import { ApiError, apiClient, isAbortError } from './api/client'
import type {
  GeocodeAddressResponse,
  MinPrecisionOption,
  RequestAction,
} from './api/types'
import { AddressForm } from './components/AddressForm'
import { AddressResult } from './components/AddressResult'
import { EmptyState } from './components/EmptyState'
import { ErrorPanel } from './components/ErrorPanel'
import { GeocodePanel } from './components/GeocodePanel'
import { GarTools } from './components/GarTools'
import { HistoryList } from './components/HistoryList'
import { LoadingCard } from './components/LoadingCard'
import { MapPlaceholder, type MapPlaceholderState } from './components/MapPlaceholder'
import { ReverseGeocodeSection } from './components/ReverseGeocodeSection'
import { RouteSection } from './components/RouteSection'
import { WeatherStationSection } from './components/WeatherStationSection'
import { StatusBadge } from './components/StatusBadge'
import { useApiHealth } from './hooks/useApiHealth'
import {
  createHistoryEntryId,
  useRecentRequests,
  type HistoryEntry,
} from './hooks/useRecentRequests'
import type { ViewResult } from './types/view'
import './App.css'

const HERO_STEPS = [
  {
    title: 'Нормализация',
    text: 'Единый формат улицы, дома и населённого пункта',
  },
  {
    title: 'Геокодирование',
    text: 'Координаты через Nominatim и OpenStreetMap',
  },
  {
    title: 'Проверка',
    text: 'ГАР/ФИАС, точность до дома и предупреждения',
  },
]

const MAX_ADDRESS_LENGTH = 500

export default function App() {
  const [address, setAddress] = useState('')
  const [minPrecision, setMinPrecision] = useState<MinPrecisionOption>('')
  const [validationError, setValidationError] = useState<string | null>(null)
  const [loadingAction, setLoadingAction] = useState<RequestAction | null>(null)
  const [result, setResult] = useState<ViewResult | null>(null)
  const [error, setError] = useState<ApiError | null>(null)
  const [lastAction, setLastAction] = useState<RequestAction>('geocode')
  const [activeHistoryId, setActiveHistoryId] = useState<string | null>(null)

  const inputRef = useRef<HTMLInputElement>(null)
  const workspaceRef = useRef<HTMLDivElement>(null)
  const abortRef = useRef<AbortController | null>(null)

  const { status: apiStatus, checkHealth, reportOnline, reportOffline } = useApiHealth()
  const {
    entries: history,
    addEntry: addHistoryEntry,
    clearHistory,
  } = useRecentRequests()

  useEffect(
    () => () => {
      const controller = abortRef.current
      abortRef.current = null
      controller?.abort()
    },
    [],
  )

  function handleAddressChange(value: string) {
    setAddress(value)
    if (validationError) {
      setValidationError(null)
    }
  }

  function scrollToWorkspace() {
    const target = workspaceRef.current
    if (!target) {
      return
    }

    window.setTimeout(() => {
      if (typeof target.scrollIntoView === 'function') {
        const reduceMotion = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches ?? false
        target.scrollIntoView({ behavior: reduceMotion ? 'auto' : 'smooth', block: 'start' })
      }
    }, 0)
  }

  async function execute(action: RequestAction) {
    const trimmed = address.trim()

    if (!trimmed) {
      setValidationError('Введите адрес, чтобы продолжить.')
      setError(null)
      inputRef.current?.focus()
      return
    }

    if (trimmed.length > MAX_ADDRESS_LENGTH) {
      setValidationError('Адрес должен быть не длиннее 500 символов.')
      inputRef.current?.focus()
      return
    }

    setValidationError(null)
    setError(null)
    setResult(null)
    setActiveHistoryId(null)
    setLastAction(action)
    setLoadingAction(action)

    abortRef.current?.abort()
    const controller = new AbortController()
    abortRef.current = controller

    try {
      if (action === 'normalize') {
        const response = await apiClient.normalize(trimmed, controller.signal)
        if (controller.signal.aborted) {
          return
        }

        const id = createHistoryEntryId()
        setResult({ kind: 'normalize', response })
        addHistoryEntry({
          id,
          createdAt: new Date().toISOString(),
          input: trimmed,
          minPrecision: '',
          kind: 'normalize',
          result: response,
        })
        setActiveHistoryId(id)
        scrollToWorkspace()
      } else if (action === 'gar') {
        const response = await apiClient.matchGar(trimmed, controller.signal)
        if (controller.signal.aborted) {
          return
        }

        const id = createHistoryEntryId()
        setResult({ kind: 'gar', response })
        addHistoryEntry({
          id,
          createdAt: new Date().toISOString(),
          input: trimmed,
          minPrecision: '',
          kind: 'gar',
          result: response,
        })
        setActiveHistoryId(id)
        scrollToWorkspace()
      } else {
        const response = await apiClient.geocode(trimmed, minPrecision, controller.signal)
        if (controller.signal.aborted) {
          return
        }

        const id = createHistoryEntryId()
        setResult({ kind: 'geocode', response })
        addHistoryEntry({
          id,
          createdAt: new Date().toISOString(),
          input: trimmed,
          minPrecision,
          kind: 'geocode',
          result: response,
        })
        setActiveHistoryId(id)
        scrollToWorkspace()
      }

      reportOnline()
    } catch (caught: unknown) {
      if (isAbortError(caught) || controller.signal.aborted) {
        return
      }

      if (caught instanceof ApiError) {
        setError(caught)
        if (caught.status === 0) {
          reportOffline()
        }
      } else {
        setError(
          new ApiError(
            0,
            'UNKNOWN_ERROR',
            'Не удалось выполнить запрос',
            'Произошла непредвиденная ошибка в браузере. Попробуйте ещё раз.',
            null,
          ),
        )
      }
    } finally {
      if (abortRef.current === controller) {
        abortRef.current = null
        setLoadingAction(null)
      }
    }
  }

  function selectHistoryEntry(entry: HistoryEntry) {
    const controller = abortRef.current
    abortRef.current = null
    controller?.abort()

    setLoadingAction(null)
    setError(null)
    setValidationError(null)
    setAddress(entry.input)
    setMinPrecision(entry.minPrecision)
    setLastAction(entry.kind)
    setActiveHistoryId(entry.id)
    setResult(
      entry.kind === 'geocode'
        ? { kind: 'geocode', response: entry.result }
        : entry.kind === 'gar'
          ? { kind: 'gar', response: entry.result }
          : { kind: 'normalize', response: entry.result },
    )
    scrollToWorkspace()
  }

  const geocodeResult: GeocodeAddressResponse | null =
    result?.kind === 'geocode' ? result.response : null

  let mapPlaceholderState: MapPlaceholderState = 'idle'
  if (loadingAction === 'geocode') {
    mapPlaceholderState = 'locating'
  } else if (error) {
    mapPlaceholderState = 'error'
  } else if (result?.kind === 'normalize' || result?.kind === 'gar') {
    mapPlaceholderState = 'normalized'
  }

  return (
    <div className="app-shell">
      <header className="site-header">
        <div className="container site-header__inner">
          <a className="brand" href="/" aria-label="Brainstable Адреса — на главную">
            <span className="brand-mark" aria-hidden="true">
              <MapPinned size={22} strokeWidth={2.1} />
            </span>
            <span className="brand-text">
              <span>Brainstable</span>
              <strong>Адреса</strong>
            </span>
          </a>

          <nav className="site-nav" aria-label="Основная навигация">
            <a className="header-link" href="#gar-tools">
              Инструменты ГАР
            </a>
            <a className="header-link" href="/docs" target="_blank" rel="noreferrer">
              API и документация
              <ArrowUpRight size={15} aria-hidden="true" />
            </a>
            <StatusBadge status={apiStatus} onRetry={() => void checkHealth()} />
          </nav>
        </div>
      </header>

      <main className="container main-content">
        <section className="hero" aria-labelledby="hero-title">
          <div className="hero__copy">
            <p className="hero-eyebrow">
              <span className="hero-eyebrow__mark" aria-hidden="true" />
              Адреса · ГАР/ФИАС · Координаты
            </p>
            <h1 id="hero-title">
              Адрес в одну строку.
              <br />
              <span>Ответ — на карте.</span>
            </h1>
            <p className="hero__lead">
              Приведём запись к единому виду, разберём по компонентам, проверим по ГАР и
              найдём точку. Сразу видно, насколько точно адрес совпал с реестром и картой.
            </p>
          </div>

          <div className="hero__steps" aria-label="Как это работает">
            {HERO_STEPS.map((step, index) => (
              <div className="hero-step" key={step.title}>
                <span className="hero-step__num">0{index + 1}</span>
                <div>
                  <strong>{step.title}</strong>
                  <p>{step.text}</p>
                </div>
              </div>
            ))}
          </div>
        </section>

        <section className="card search-card" aria-labelledby="search-heading">
          <div className="search-card__head">
            <div>
              <p className="section-eyebrow">Проверить адрес</p>
              <h2 id="search-heading">Введите адрес в привычной записи</h2>
            </div>
            <p className="search-card__meta">
              Нормализация — локально
              <br />
              Проверка — ГАР/ФИАС
              <br />
              Координаты — Nominatim
            </p>
          </div>

          <AddressForm
            address={address}
            onAddressChange={handleAddressChange}
            minPrecision={minPrecision}
            onMinPrecisionChange={setMinPrecision}
            onNormalize={() => void execute('normalize')}
            onGeocode={() => void execute('geocode')}
            onGarMatch={() => void execute('gar')}
            loadingAction={loadingAction}
            validationError={validationError}
            inputRef={inputRef}
          />
        </section>

        <div
          className="workspace"
          ref={workspaceRef}
          aria-live="polite"
          aria-busy={loadingAction !== null}
        >
          <div className="workspace__main">
            {loadingAction && <LoadingCard action={loadingAction} />}
            {!loadingAction && error && (
              <ErrorPanel error={error} onRetry={() => void execute(lastAction)} />
            )}
            {!loadingAction && !error && result && <AddressResult result={result} />}
            {!loadingAction && !error && !result && <EmptyState />}
          </div>

          <div className="workspace__aside">
            {geocodeResult ? (
              <GeocodePanel result={geocodeResult} />
            ) : (
              <MapPlaceholder state={mapPlaceholderState} />
            )}
          </div>
        </div>

        <ReverseGeocodeSection />

        <RouteSection />

        <WeatherStationSection />

        <GarTools />

        {history.length > 0 && (
          <HistoryList
            entries={history}
            activeId={activeHistoryId}
            onSelect={selectHistoryEntry}
            onClear={clearHistory}
          />
        )}
      </main>

      <footer className="site-footer">
        <div className="container site-footer__inner">
          <div className="footer-brand">
            <span className="brand-mark brand-mark--small" aria-hidden="true">
              <MapPinned size={17} strokeWidth={2.1} />
            </span>
            <span>Brainstable Адреса</span>
          </div>
          <p className="footer-attribution">
            Данные карты ©{' '}
            <a
              href="https://www.openstreetmap.org/copyright"
              target="_blank"
              rel="noopener noreferrer"
            >
              участники OpenStreetMap
            </a>
            . Карта —{' '}
            <a
              href="https://github.com/brainstable/Sweety"
              target="_blank"
              rel="noopener noreferrer"
            >
              Sweety
            </a>
            .
          </p>
          <a className="footer-link" href="/docs" target="_blank" rel="noreferrer">
            Документация API
            <ArrowUpRight size={14} aria-hidden="true" />
          </a>
        </div>
      </footer>
    </div>
  )
}
