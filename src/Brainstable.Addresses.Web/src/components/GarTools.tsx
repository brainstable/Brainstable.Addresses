import {
  useCallback,
  useEffect,
  useRef,
  useState,
  type FormEvent,
  type KeyboardEvent,
  type ReactNode,
} from 'react'
import {
  Database,
  GitBranch,
  Landmark,
  List as ListIcon,
  LoaderCircle,
  Mail,
  RefreshCw,
  Search,
} from 'lucide-react'
import { ApiError, apiClient } from '../api/client'
import type {
  GarAddressObject,
  GarCadastralLookupResponse,
  GarDescendantCheckResponse,
  GarHasDescendantsResponse,
  GarHint,
  GarIndexChange,
  GarIndexChangeType,
  GarIndexRefreshResponse,
  GarIndexStatusResponse,
  GarItemsResponse,
  GarMatchResult,
  PostalCodeLookupResponse,
  PostalOffice,
  PostalReferenceStatusResponse,
} from '../api/types'
import { GarMatchCard, GarObjectDetails } from './GarMatchCard'

const CHANGE_LABELS: Record<GarIndexChangeType, string> = {
  discovered: 'Обнаружен',
  updated: 'Обновлён',
  archived: 'Архивирован',
  reactivated: 'Возвращён',
}

function getErrorMessage(error: unknown): string {
  if (error instanceof ApiError) {
    return error.detail || error.message
  }

  return 'Не удалось выполнить запрос. Попробуйте ещё раз.'
}

function formatDateTime(value: string): string {
  const date = new Date(value)
  return Number.isNaN(date.getTime())
    ? value
    : date.toLocaleString('ru-RU', {
        day: '2-digit',
        month: '2-digit',
        hour: '2-digit',
        minute: '2-digit',
      })
}

function parsePositiveInteger(value: string): number | null {
  const trimmed = value.trim()
  if (!/^\d+$/.test(trimmed)) {
    return null
  }

  const parsed = Number(trimmed)
  return Number.isSafeInteger(parsed) && parsed > 0 ? parsed : null
}

export function GarTools() {
  return (
    <section className="gar-tools" id="gar-tools" aria-labelledby="gar-tools-heading">
      <header className="gar-tools__header">
        <div>
          <p className="section-eyebrow">
            <Landmark size={14} aria-hidden="true" />
            Дополнительные инструменты
          </p>
          <h2 id="gar-tools-heading">Работа с реестром ГАР</h2>
        </div>
        <p className="gar-tools__lead">
          Поиск адреса с подсказками, кадастровый поиск, каталог объектов, проверка иерархии
          и локальный журнал изменений.
        </p>
      </header>

      <GarAutocompleteTool />

      <div className="gar-tools__grid">
        <GarPostalTool />
        <GarCadastralTool />
        <GarCatalogTool />
        <GarHierarchyTool />
        <GarIndexTool />
      </div>
    </section>
  )
}

function GarAutocompleteTool() {
  const [query, setQuery] = useState('')
  const [hintState, setHintState] = useState<{ query: string; hints: GarHint[] }>({
    query: '',
    hints: [],
  })
  const [open, setOpen] = useState(false)
  const [activeIndex, setActiveIndex] = useState(-1)
  const [selectedHint, setSelectedHint] = useState<GarHint | null>(null)
  const [matchResult, setMatchResult] = useState<GarMatchResult | null>(null)
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const suppressQueryRef = useRef<string | null>(null)
  const trimmedQuery = query.trim()
  const visibleHints =
    open && hintState.query === trimmedQuery ? hintState.hints : []

  useEffect(() => {
    const nextQuery = query.trim()
    if (nextQuery.length < 3 || suppressQueryRef.current === nextQuery) {
      return
    }

    const controller = new AbortController()
    const timer = window.setTimeout(() => {
      void apiClient
        .getGarHints(nextQuery, controller.signal)
        .then((response) => {
          if (controller.signal.aborted) {
            return
          }

          setHintState({
            query: nextQuery,
            hints: response.hints
              .filter((hint) => Boolean(hint.fullName))
              .slice(0, 6),
          })
          setOpen(true)
          setActiveIndex(-1)
        })
        .catch(() => {
          if (!controller.signal.aborted) {
            setHintState({ query: nextQuery, hints: [] })
            setOpen(false)
            setActiveIndex(-1)
          }
        })
    }, 300)

    return () => {
      window.clearTimeout(timer)
      controller.abort()
    }
  }, [query])

  function handleInputChange(value: string) {
    suppressQueryRef.current = null
    setQuery(value)
    setSelectedHint(null)
    setMatchResult(null)
    setError(null)
    setOpen(value.trim().length >= 3)
    setActiveIndex(-1)
  }

  function handleSelect(hint: GarHint) {
    if (!hint.fullName) {
      return
    }

    const fullName = hint.fullName.trim()
    suppressQueryRef.current = fullName
    setQuery(fullName)
    setSelectedHint(hint)
    setOpen(false)
    setActiveIndex(-1)
    setMatchResult(null)
    setError(null)
  }

  function handleKeyDown(event: KeyboardEvent<HTMLInputElement>) {
    if (event.key === 'Escape') {
      setOpen(false)
      setActiveIndex(-1)
      return
    }

    if (visibleHints.length === 0) {
      return
    }

    if (event.key === 'ArrowDown') {
      event.preventDefault()
      setActiveIndex((current) => (current + 1) % visibleHints.length)
      setOpen(true)
    } else if (event.key === 'ArrowUp') {
      event.preventDefault()
      setActiveIndex((current) =>
        current <= 0 ? visibleHints.length - 1 : current - 1,
      )
    } else if (event.key === 'Enter' && activeIndex >= 0) {
      event.preventDefault()
      const hint = visibleHints[activeIndex]
      if (hint) {
        handleSelect(hint)
      }
    }
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!trimmedQuery) {
      setError('Введите адрес или выберите подсказку.')
      return
    }

    setOpen(false)
    setActiveIndex(-1)
    setError(null)
    setLoading(true)
    setMatchResult(null)
    try {
      const response = await apiClient.matchGar(trimmedQuery)
      setMatchResult(response.gar)
    } catch (caught: unknown) {
      setError(getErrorMessage(caught))
    } finally {
      setLoading(false)
    }
  }

  return (
    <article
      className="card gar-tool-card gar-autocomplete-card"
      aria-labelledby="gar-autocomplete-heading"
    >
      <ToolHeader
        icon={<Search size={18} />}
        titleId="gar-autocomplete-heading"
        title="Поиск адреса с подсказками"
        text="Начните вводить адрес — подсказки приходят из официального API ФИАС. Выберите строку и проверьте объект в ГАР."
      />

      <form className="gar-tool-form" onSubmit={handleSubmit} noValidate>
        <div className="tool-field">
          <label htmlFor="gar-autocomplete-input">Адрес с подсказкой ГАР</label>
          <input
            id="gar-autocomplete-input"
            className="tool-input"
            type="text"
            value={query}
            onChange={(event) => handleInputChange(event.target.value)}
            onKeyDown={handleKeyDown}
            placeholder="Например: Москва, Тверская, 7"
            autoComplete="off"
            spellCheck={false}
            role="combobox"
            aria-expanded={visibleHints.length > 0}
            aria-controls={
              visibleHints.length > 0 ? 'gar-autocomplete-listbox' : undefined
            }
            aria-autocomplete="list"
            aria-activedescendant={
              visibleHints.length > 0 && activeIndex >= 0
                ? `gar-autocomplete-option-${activeIndex}`
                : undefined
            }
          />
        </div>

        {visibleHints.length > 0 && (
          <div
            id="gar-autocomplete-listbox"
            className="autocomplete-list"
            role="listbox"
            aria-label="Подсказки адресов ГАР"
          >
            {visibleHints.map((hint, index) => (
              <button
                key={hint.objectId}
                id={`gar-autocomplete-option-${index}`}
                type="button"
                className="autocomplete-option"
                role="option"
                aria-selected={index === activeIndex}
                data-active={index === activeIndex}
                onMouseEnter={() => setActiveIndex(index)}
                onClick={() => handleSelect(hint)}
              >
                <span className="autocomplete-option__name">{hint.fullName}</span>
                <span className="autocomplete-option__id">ID {hint.objectId}</span>
              </button>
            ))}
          </div>
        )}

        {selectedHint && (
          <div className="autocomplete-selected">
            <span className="autocomplete-selected__label">Выбрано:</span>
            <strong>{selectedHint.fullName}</strong>
            <span className="autocomplete-selected__meta">
              ID {selectedHint.objectId}
              {selectedHint.path ? ` · путь ${selectedHint.path}` : ''}
            </span>
          </div>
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
              <Landmark size={16} aria-hidden="true" />
            )}
            <span>{loading ? 'Проверяем…' : 'Проверить выбранный адрес'}</span>
          </button>
        </div>
      </form>

      {error && (
        <p className="tool-error" role="alert">
          {error}
        </p>
      )}

      {matchResult && (
        <div className="autocomplete-result">
          <GarMatchCard
            gar={matchResult}
            headingId="gar-autocomplete-result-heading"
          />
        </div>
      )}
    </article>
  )
}

function GarPostalTool() {
  const [postalIndex, setPostalIndex] = useState('')
  const [result, setResult] = useState<PostalCodeLookupResponse | null>(null)
  const [status, setStatus] = useState<PostalReferenceStatusResponse | null>(null)
  const [statusError, setStatusError] = useState<string | null>(null)
  const [loading, setLoading] = useState(false)
  const [refreshing, setRefreshing] = useState(false)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    const controller = new AbortController()
    void apiClient
      .getPostalReferenceStatus(controller.signal)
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

  function handleIndexChange(value: string) {
    setPostalIndex(value.replace(/\D/g, '').slice(0, 6))
    setError(null)
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!/^\d{6}$/.test(postalIndex)) {
      setError('Введите почтовый индекс из шести цифр.')
      setResult(null)
      return
    }

    setLoading(true)
    setError(null)
    setResult(null)
    try {
      setResult(await apiClient.getPostalCode(postalIndex))
    } catch (caught: unknown) {
      setError(getErrorMessage(caught))
    } finally {
      setLoading(false)
    }
  }

  async function handleRefresh() {
    setRefreshing(true)
    setStatusError(null)
    try {
      setStatus(await apiClient.refreshPostalReference())
    } catch (caught: unknown) {
      setStatusError(getErrorMessage(caught))
    } finally {
      setRefreshing(false)
    }
  }

  return (
    <article className="card gar-tool-card" aria-labelledby="gar-postal-heading">
      <ToolHeader
        icon={<Mail size={18} />}
        titleId="gar-postal-heading"
        title="Поиск по почтовому индексу"
        text="Найдите объекты почтовой связи и территорию по эталонному справочнику Почты России."
      />

      {status && (
        <p className="postal-status">
          {status.enabled
            ? status.recordCount > 0
              ? `Записей в справочнике: ${status.recordCount.toLocaleString('ru-RU')}${
                  status.lastRefreshAt
                    ? ` · обновлён ${formatDateTime(status.lastRefreshAt)}`
                    : ''
                }`
              : 'Справочник ещё не загружен. Нажмите «Обновить справочник» или подождите завершения фоновой загрузки.'
            : 'Работа со справочником отключена в настройках сервера.'}
        </p>
      )}

      {status?.lastRefreshSucceeded === false && (
        <p className="tool-error" role="alert">
          Последнее обновление не удалось:{' '}
          {status.lastRefreshError ?? 'неизвестная ошибка'}.
        </p>
      )}

      {statusError && (
        <p className="tool-error" role="alert">
          {statusError}
        </p>
      )}

      <form className="gar-tool-form" onSubmit={handleSubmit} noValidate>
        <div className="tool-field">
          <label htmlFor="postal-index-input">Почтовый индекс</label>
          <input
            id="postal-index-input"
            className="tool-input postal-index-input"
            type="text"
            inputMode="numeric"
            pattern="\d{6}"
            maxLength={6}
            value={postalIndex}
            onChange={(event) => handleIndexChange(event.target.value)}
            placeholder="Например, 125009"
            autoComplete="off"
            aria-describedby="postal-index-hint"
          />
        </div>
        <p className="tool-note postal-hint" id="postal-index-hint">
          Шесть цифр. Например, 125009 — Москва 9.
        </p>

        <div className="tool-actions">
          <button type="submit" className="btn btn-primary tool-button" disabled={loading}>
            {loading ? (
              <LoaderCircle size={16} className="spin" aria-hidden="true" />
            ) : (
              <Search size={16} aria-hidden="true" />
            )}
            <span>{loading ? 'Ищем…' : 'Найти по индексу'}</span>
          </button>
          <button
            type="button"
            className="btn btn-secondary tool-button"
            onClick={handleRefresh}
            disabled={refreshing || status?.enabled === false}
          >
            {refreshing ? (
              <LoaderCircle size={16} className="spin" aria-hidden="true" />
            ) : (
              <RefreshCw size={16} aria-hidden="true" />
            )}
            <span>{refreshing ? 'Обновляем…' : 'Обновить справочник'}</span>
          </button>
        </div>
      </form>

      {error && (
        <p className="tool-error" role="alert">
          {error}
        </p>
      )}

      {result && (
        <div className="postal-results">
          <p className="postal-results__count">
            Индекс {result.index}: объектов почтовой связи — {result.offices.length}
          </p>
          <div className="postal-results__list">
            {result.offices.map((office, officeIndex) => (
              <PostalOfficeCard
                key={`${office.index}-${office.opsSubm ?? ''}-${officeIndex}`}
                office={office}
              />
            ))}
          </div>
        </div>
      )}

      <p className="tool-note">
        Источник:{' '}
        <a
          href="https://info.pochta.ru/support/database/ops"
          target="_blank"
          rel="noreferrer"
        >
          эталонный справочник Почты России
        </a>
        . Индекс относится к объектам почтовой связи и территории, а не к отдельному дому.
      </p>
    </article>
  )
}

function PostalOfficeCard({ office }: { office: PostalOffice }) {
  return (
    <article className="postal-office">
      <header className="postal-office__head">
        <h4>{office.opsName ?? 'Объект почтовой связи'}</h4>
        {office.opsType && <span className="postal-office__type">{office.opsType}</span>}
      </header>
      <dl className="postal-office__facts">
        {office.region && (
          <>
            <dt>Регион</dt>
            <dd>{office.region}</dd>
          </>
        )}
        {office.autonom && (
          <>
            <dt>Автономный округ / область</dt>
            <dd>{office.autonom}</dd>
          </>
        )}
        {office.area && (
          <>
            <dt>Район</dt>
            <dd>{office.area}</dd>
          </>
        )}
        {office.city && (
          <>
            <dt>Город</dt>
            <dd>{office.city}</dd>
          </>
        )}
        {office.city1 && (
          <>
            <dt>Подчинённый населённый пункт</dt>
            <dd>{office.city1}</dd>
          </>
        )}
        {office.opsSubm && (
          <>
            <dt>Вышестоящий индекс</dt>
            <dd>{office.opsSubm}</dd>
          </>
        )}
        {office.actDate && (
          <>
            <dt>Актуализировано</dt>
            <dd>{formatPostalDate(office.actDate)}</dd>
          </>
        )}
        {office.indexOld && (
          <>
            <dt>Прежний индекс</dt>
            <dd>{office.indexOld}</dd>
          </>
        )}
      </dl>
    </article>
  )
}

function formatPostalDate(value: string): string {
  const date = new Date(`${value}T00:00:00`)
  return Number.isNaN(date.getTime())
    ? value
    : date.toLocaleDateString('ru-RU', {
        day: '2-digit',
        month: '2-digit',
        year: 'numeric',
      })
}

function GarCadastralTool() {
  const [cadastralNumber, setCadastralNumber] = useState('')
  const [result, setResult] = useState<GarCadastralLookupResponse | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(false)

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const query = cadastralNumber.trim()
    if (!query) {
      setError('Укажите кадастровый номер.')
      return
    }

    setLoading(true)
    setError(null)
    try {
      setResult(await apiClient.getGarByCadastralNumber(query))
    } catch (caught: unknown) {
      setResult(null)
      setError(getErrorMessage(caught))
    } finally {
      setLoading(false)
    }
  }

  return (
    <article className="card gar-tool-card" aria-labelledby="gar-cadastral-heading">
      <ToolHeader
        icon={<Search size={18} />}
        titleId="gar-cadastral-heading"
        title="По кадастровому номеру"
        text="Найдите дом, строение или помещение в ГАР по кадастровому номеру."
      />

      <form className="gar-tool-form" onSubmit={handleSubmit} noValidate>
        <div className="tool-field">
          <label htmlFor="gar-cadastral-input">Кадастровый номер</label>
          <input
            id="gar-cadastral-input"
            className="tool-input"
            type="text"
            value={cadastralNumber}
            onChange={(event) => setCadastralNumber(event.target.value)}
            placeholder="77:01:0001005:1026"
            autoComplete="off"
            spellCheck={false}
          />
        </div>
        <div className="tool-examples">
          <button
            type="button"
            className="example-chip"
            onClick={() => setCadastralNumber('77:01:0001005:1026')}
          >
            Пример: Тверская, 7
          </button>
        </div>
        <div className="tool-actions">
          <button type="submit" className="btn btn-primary tool-button" disabled={loading}>
            {loading ? (
              <LoaderCircle size={16} className="spin" aria-hidden="true" />
            ) : (
              <Search size={16} aria-hidden="true" />
            )}
            <span>{loading ? 'Ищем…' : 'Найти объект'}</span>
          </button>
        </div>
      </form>

      {error && (
        <p className="tool-error" role="alert">
          {error}
        </p>
      )}
      {result && <ToolResults items={result.items} empty="Объекты не найдены." />}
    </article>
  )
}

function GarCatalogTool() {
  const [path, setPath] = useState('')
  const [namePart, setNamePart] = useState('')
  const [addressLevel, setAddressLevel] = useState('10')
  const [limit, setLimit] = useState('10')
  const [includeDescendants, setIncludeDescendants] = useState(false)
  const [includeHist, setIncludeHist] = useState(false)
  const [result, setResult] = useState<GarItemsResponse | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [loading, setLoading] = useState(false)

  function fillExample() {
    setPath('563094.568057.569003.629541')
    setNamePart('')
    setAddressLevel('10')
    setLimit('5')
    setIncludeDescendants(false)
    setIncludeHist(false)
  }

  async function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const trimmedPath = path.trim()
    const trimmedName = namePart.trim()
    if (!trimmedPath && !trimmedName) {
      setError('Укажите путь в иерархии или часть названия.')
      return
    }

    const level = addressLevel.trim() ? Number(addressLevel) : undefined
    if (level !== undefined && (!Number.isInteger(level) || level < 0 || level > 20)) {
      setError('Уровень ФИАС должен быть целым числом от 0 до 20.')
      return
    }

    const limitNumber = Number(limit)
    if (!Number.isInteger(limitNumber) || limitNumber < 1 || limitNumber > 100) {
      setError('Лимит должен быть целым числом от 1 до 100.')
      return
    }

    setLoading(true)
    setError(null)
    try {
      setResult(
        await apiClient.getGarItems({
          ...(trimmedPath ? { path: trimmedPath } : {}),
          ...(trimmedName ? { namePart: trimmedName } : {}),
          ...(level !== undefined ? { addressLevel: level } : {}),
          includeDescendants,
          includeHist,
          limit: limitNumber,
        }),
      )
    } catch (caught: unknown) {
      setResult(null)
      setError(getErrorMessage(caught))
    } finally {
      setLoading(false)
    }
  }

  return (
    <article className="card gar-tool-card" aria-labelledby="gar-catalog-heading">
      <ToolHeader
        icon={<ListIcon size={18} />}
        titleId="gar-catalog-heading"
        title="Каталог объектов"
        text="Дочерние объекты по пути иерархии или поиск по части названия."
      />

      <form className="gar-tool-form" onSubmit={handleSubmit} noValidate>
        <div className="tool-field">
          <label htmlFor="gar-catalog-path">Путь в иерархии</label>
          <input
            id="gar-catalog-path"
            className="tool-input"
            type="text"
            value={path}
            onChange={(event) => setPath(event.target.value)}
            placeholder="563094.568057.569003.629541"
            autoComplete="off"
            spellCheck={false}
          />
        </div>
        <div className="tool-field">
          <label htmlFor="gar-catalog-name">Часть названия</label>
          <input
            id="gar-catalog-name"
            className="tool-input"
            type="text"
            value={namePart}
            onChange={(event) => setNamePart(event.target.value)}
            placeholder="Центральная"
            autoComplete="off"
          />
        </div>
        <div className="tool-field-row">
          <div className="tool-field">
            <label htmlFor="gar-catalog-level">Уровень ФИАС</label>
            <input
              id="gar-catalog-level"
              className="tool-input"
              type="number"
              min={0}
              max={20}
              value={addressLevel}
              onChange={(event) => setAddressLevel(event.target.value)}
            />
          </div>
          <div className="tool-field">
            <label htmlFor="gar-catalog-limit">Лимит</label>
            <input
              id="gar-catalog-limit"
              className="tool-input"
              type="number"
              min={1}
              max={100}
              value={limit}
              onChange={(event) => setLimit(event.target.value)}
            />
          </div>
        </div>
        <div className="tool-checks">
          <label className="tool-check">
            <input
              type="checkbox"
              checked={includeDescendants}
              onChange={(event) => setIncludeDescendants(event.target.checked)}
            />
            Включая дочерние
          </label>
          <label className="tool-check">
            <input
              type="checkbox"
              checked={includeHist}
              onChange={(event) => setIncludeHist(event.target.checked)}
            />
            Включая исторические
          </label>
        </div>
        <div className="tool-examples">
          <button type="button" className="example-chip" onClick={fillExample}>
            Пример: дома села Чигорак
          </button>
        </div>
        <div className="tool-actions">
          <button type="submit" className="btn btn-primary tool-button" disabled={loading}>
            {loading ? (
              <LoaderCircle size={16} className="spin" aria-hidden="true" />
            ) : (
              <ListIcon size={16} aria-hidden="true" />
            )}
            <span>{loading ? 'Загружаем…' : 'Показать объекты'}</span>
          </button>
        </div>
      </form>

      {error && (
        <p className="tool-error" role="alert">
          {error}
        </p>
      )}
      {result && (
        <ToolResults
          items={result.items}
          empty="Объекты не найдены. Проверьте путь, уровень или часть названия."
          hasMore={result.hasMore}
        />
      )}
    </article>
  )
}

function GarHierarchyTool() {
  const [ancestorId, setAncestorId] = useState('1405113')
  const [descendantId, setDescendantId] = useState('57156938')
  const [parentId, setParentId] = useState('1405113')
  const [upToLevel, setUpToLevel] = useState('10')
  const [descendantResult, setDescendantResult] =
    useState<GarDescendantCheckResponse | null>(null)
  const [childrenResult, setChildrenResult] = useState<GarHasDescendantsResponse | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [busyCheck, setBusyCheck] = useState<'descendant' | 'children' | null>(null)

  async function checkDescendant(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const ancestor = parsePositiveInteger(ancestorId)
    const descendant = parsePositiveInteger(descendantId)
    if (ancestor === null || descendant === null) {
      setError('ID предка и потомка должны быть положительными целыми числами.')
      return
    }

    setBusyCheck('descendant')
    setError(null)
    try {
      setDescendantResult(await apiClient.isGarDescendant(ancestor, descendant))
    } catch (caught: unknown) {
      setDescendantResult(null)
      setError(getErrorMessage(caught))
    } finally {
      setBusyCheck(null)
    }
  }

  async function checkChildren(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const parent = parsePositiveInteger(parentId)
    const level = parsePositiveInteger(upToLevel)
    if (parent === null || level === null || level > 17) {
      setError('ID родителя должен быть положительным, а уровень — от 1 до 17.')
      return
    }

    setBusyCheck('children')
    setError(null)
    try {
      setChildrenResult(await apiClient.hasGarDescendants(parent, level))
    } catch (caught: unknown) {
      setChildrenResult(null)
      setError(getErrorMessage(caught))
    } finally {
      setBusyCheck(null)
    }
  }

  return (
    <article className="card gar-tool-card" aria-labelledby="gar-hierarchy-heading">
      <ToolHeader
        icon={<GitBranch size={18} />}
        titleId="gar-hierarchy-heading"
        title="Проверка иерархии"
        text="Проверьте родство объектов или наличие дочерних объектов по числовым ID ГАР."
      />

      <div className="tool-subsection">
        <h4 className="tool-subheading">Является ли объект потомком</h4>
        <form className="gar-tool-form" onSubmit={checkDescendant} noValidate>
          <div className="tool-field-row">
            <div className="tool-field">
              <label htmlFor="gar-ancestor-id">ID предка</label>
              <input
                id="gar-ancestor-id"
                className="tool-input"
                type="number"
                min={1}
                value={ancestorId}
                onChange={(event) => setAncestorId(event.target.value)}
              />
            </div>
            <div className="tool-field">
              <label htmlFor="gar-descendant-id">ID потомка</label>
              <input
                id="gar-descendant-id"
                className="tool-input"
                type="number"
                min={1}
                value={descendantId}
                onChange={(event) => setDescendantId(event.target.value)}
              />
            </div>
          </div>
          <div className="tool-actions">
            <button
              type="submit"
              className="btn btn-secondary tool-button"
              disabled={busyCheck !== null}
            >
              {busyCheck === 'descendant' ? (
                <LoaderCircle size={16} className="spin" aria-hidden="true" />
              ) : (
                <GitBranch size={16} aria-hidden="true" />
              )}
              <span>Проверить родство</span>
            </button>
          </div>
        </form>
        {descendantResult && (
          <p className="tool-answer" data-answer={descendantResult.isDescendant}>
            {descendantResult.isDescendant
              ? `${descendantResult.descendantId} является потомком ${descendantResult.ancestorId} в иерархии ГАР.`
              : `${descendantResult.descendantId} не является потомком ${descendantResult.ancestorId}.`}
          </p>
        )}
      </div>

      <div className="tool-subsection">
        <h4 className="tool-subheading">Есть ли дочерние объекты</h4>
        <form className="gar-tool-form" onSubmit={checkChildren} noValidate>
          <div className="tool-field-row">
            <div className="tool-field">
              <label htmlFor="gar-parent-id">ID родителя</label>
              <input
                id="gar-parent-id"
                className="tool-input"
                type="number"
                min={1}
                value={parentId}
                onChange={(event) => setParentId(event.target.value)}
              />
            </div>
            <div className="tool-field">
              <label htmlFor="gar-up-to-level">До уровня</label>
              <input
                id="gar-up-to-level"
                className="tool-input"
                type="number"
                min={1}
                max={17}
                value={upToLevel}
                onChange={(event) => setUpToLevel(event.target.value)}
              />
            </div>
          </div>
          <div className="tool-actions">
            <button
              type="submit"
              className="btn btn-secondary tool-button"
              disabled={busyCheck !== null}
            >
              {busyCheck === 'children' ? (
                <LoaderCircle size={16} className="spin" aria-hidden="true" />
              ) : (
                <GitBranch size={16} aria-hidden="true" />
              )}
              <span>Проверить дочерние</span>
            </button>
          </div>
        </form>
        {childrenResult && (
          <p className="tool-answer" data-answer={childrenResult.hasDescendants}>
            {childrenResult.hasDescendants
              ? `У объекта ${childrenResult.parentId} есть дочерние объекты до уровня ${childrenResult.upToLevel}.`
              : `У объекта ${childrenResult.parentId} нет дочерних объектов до уровня ${childrenResult.upToLevel}.`}
          </p>
        )}
      </div>

      {error && (
        <p className="tool-error" role="alert">
          {error}
        </p>
      )}
    </article>
  )
}

function GarIndexTool() {
  const [status, setStatus] = useState<GarIndexStatusResponse | null>(null)
  const [changes, setChanges] = useState<GarIndexChange[]>([])
  const [loading, setLoading] = useState(true)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [refreshResult, setRefreshResult] = useState<GarIndexRefreshResponse | null>(null)
  const [lookupGuid, setLookupGuid] = useState('')
  const [lookupResult, setLookupResult] = useState<GarAddressObject | null>(null)
  const [lookupError, setLookupError] = useState<string | null>(null)
  const [lookupBusy, setLookupBusy] = useState(false)

  const loadData = useCallback(async (signal?: AbortSignal) => {
    const [nextStatus, nextChanges] = await Promise.all([
      apiClient.getGarIndexStatus(signal),
      apiClient.getGarIndexChanges(10, signal),
    ])
    setStatus(nextStatus)
    setChanges(nextChanges.items)
  }, [])

  useEffect(() => {
    const controller = new AbortController()
    const timer = window.setTimeout(() => {
      void loadData(controller.signal)
        .catch((caught: unknown) => {
          if (!controller.signal.aborted) {
            setError(getErrorMessage(caught))
          }
        })
        .finally(() => {
          if (!controller.signal.aborted) {
            setLoading(false)
          }
        })
    }, 0)
    return () => {
      window.clearTimeout(timer)
      controller.abort()
    }
  }, [loadData])

  async function handleRefresh() {
    setBusy(true)
    setError(null)
    try {
      const result = await apiClient.refreshGarIndex()
      setRefreshResult(result)
      await loadData()
    } catch (caught: unknown) {
      setError(getErrorMessage(caught))
    } finally {
      setBusy(false)
    }
  }

  async function handleLookup(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const guid = lookupGuid.trim()
    if (!guid) {
      setLookupError('Укажите GUID объекта.')
      return
    }

    setLookupBusy(true)
    setLookupError(null)
    try {
      setLookupResult(await apiClient.getGarIndexObject(guid))
    } catch (caught: unknown) {
      setLookupResult(null)
      setLookupError(getErrorMessage(caught))
    } finally {
      setLookupBusy(false)
    }
  }

  return (
    <article className="card gar-tool-card" aria-labelledby="gar-index-heading">
      <ToolHeader
        icon={<Database size={18} />}
        titleId="gar-index-heading"
        title="Локальный индекс"
        text="Хранит объекты, которые уже встречались в запросах. Это не полная офлайн-копия ГАР."
      />

      {loading && <p className="tool-note">Загружаем состояние индекса…</p>}
      {error && (
        <p className="tool-error" role="alert">
          {error}
        </p>
      )}

      {status && (
        <>
          <div className="index-stats" aria-label="Состояние локального индекса">
            <div className="index-stat">
              <span>Объектов</span>
              <strong>{status.indexedObjects}</strong>
            </div>
            <div className="index-stat">
              <span>Изменений</span>
              <strong>{status.changeCount}</strong>
            </div>
            <div className="index-stat">
              <span>Интервал, мин</span>
              <strong>{status.refreshIntervalMinutes}</strong>
            </div>
          </div>

          <p className="tool-note">
            {status.enabled
              ? status.lastRefreshAt
                ? `Последнее обновление: ${formatDateTime(status.lastRefreshAt)}.`
                : 'Обновление ещё не выполнялось.'
              : 'Локальный индекс отключён настройками.'}
            {status.lastRefreshSucceeded === false && status.lastRefreshError
              ? ` Последняя проверка завершилась с ошибкой: ${status.lastRefreshError}`
              : ''}
          </p>

          <div className="tool-actions">
            <button
              type="button"
              className="btn btn-secondary tool-button"
              onClick={() => void handleRefresh()}
              disabled={busy || !status.enabled}
            >
              {busy ? (
                <LoaderCircle size={16} className="spin" aria-hidden="true" />
              ) : (
                <RefreshCw size={16} aria-hidden="true" />
              )}
              <span>{busy ? 'Обновляем…' : 'Обновить индекс'}</span>
            </button>
          </div>

          {refreshResult && (
            <p className="tool-answer" data-answer={refreshResult.failed === 0}>
              Проверено: {refreshResult.checked}, обновлено: {refreshResult.updated}, без изменений:{' '}
              {refreshResult.unchanged}, ошибок: {refreshResult.failed}.
            </p>
          )}
        </>
      )}

      {status && (
        <>
          <h4 className="tool-subheading">Последние изменения</h4>
          {changes.length === 0 ? (
            <p className="tool-empty">
              Журнал пока пуст. Проверьте адрес по ГАР или найдите объект — индекс наполнится.
            </p>
          ) : (
            <ul className="index-changes">
              {changes.map((change) => (
                <li key={change.id} className="index-change" data-type={change.changeType}>
                  <div className="index-change__head">
                    <span className="index-change__type">{CHANGE_LABELS[change.changeType]}</span>
                    <time dateTime={change.changedAt}>{formatDateTime(change.changedAt)}</time>
                  </div>
                  <span className="index-change__name">
                    {change.fullName ?? 'Объект ГАР'}
                  </span>
                  <code>{change.objectGuid}</code>
                  {change.changedFields.length > 0 && (
                    <span className="index-change__fields">
                      Изменено: {change.changedFields.join(', ')}
                    </span>
                  )}
                </li>
              ))}
            </ul>
          )}

          <form className="gar-tool-form tool-lookup" onSubmit={handleLookup} noValidate>
            <h4 className="tool-subheading">Объект по GUID из индекса</h4>
            <div className="tool-field">
              <label htmlFor="gar-index-guid">GUID в локальном индексе</label>
              <input
                id="gar-index-guid"
                className="tool-input"
                type="text"
                value={lookupGuid}
                onChange={(event) => setLookupGuid(event.target.value)}
                placeholder="cb983f95-4865-4320-bba0-ab6edc396ba5"
                autoComplete="off"
                spellCheck={false}
              />
            </div>
            <div className="tool-actions">
              <button
                type="submit"
                className="btn btn-secondary tool-button"
                disabled={lookupBusy}
              >
                {lookupBusy ? (
                  <LoaderCircle size={16} className="spin" aria-hidden="true" />
                ) : (
                  <Search size={16} aria-hidden="true" />
                )}
                <span>{lookupBusy ? 'Ищем…' : 'Найти в индексе'}</span>
              </button>
            </div>
          </form>

          {lookupError && (
            <p className="tool-error" role="alert">
              {lookupError}
            </p>
          )}
          {lookupResult && (
            <div className="tool-results">
              <div className="tool-result">
                <GarObjectDetails object={lookupResult} confidence={null} />
              </div>
            </div>
          )}
        </>
      )}
    </article>
  )
}

interface ToolHeaderProps {
  icon: ReactNode
  titleId: string
  title: string
  text: string
}

function ToolHeader({ icon, titleId, title, text }: ToolHeaderProps) {
  return (
    <header className="gar-tool__head">
      <span className="gar-tool__icon" aria-hidden="true">
        {icon}
      </span>
      <div>
        <h3 id={titleId}>{title}</h3>
        <p>{text}</p>
      </div>
    </header>
  )
}

interface ToolResultsProps {
  items: GarAddressObject[]
  empty: string
  hasMore?: boolean
}

function ToolResults({ items, empty, hasMore = false }: ToolResultsProps) {
  if (items.length === 0) {
    return <p className="tool-empty">{empty}</p>
  }

  return (
    <div className="tool-results">
      {items.map((item, index) => (
        <details className="tool-result" key={item.objectGuid} open={index === 0}>
          <summary className="tool-result__summary">
            <span className="tool-result__name">{item.fullName ?? 'Объект ГАР'}</span>
            <span className="tool-result__meta">ID {item.objectId}</span>
          </summary>
          <div className="tool-result__body">
            <GarObjectDetails object={item} confidence={null} />
          </div>
        </details>
      ))}
      {hasMore && (
        <p className="tool-note">
          Показаны первые {items.length} из найденных объектов. Увеличьте лимит или уточните
          фильтр.
        </p>
      )}
    </div>
  )
}
