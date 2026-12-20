import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import App from './App'
import type { GarMatchResponse } from './api/types'
import { HISTORY_STORAGE_KEY, type HistoryEntry } from './hooks/useRecentRequests'
import {
  createMockResponse,
  garFixture,
  garHintsFixture,
  geocodeFixture,
  normalizeFixture,
  reverseFixture,
  routeFixture,
  warningNormalizeFixture,
  weatherStationFixture,
} from './test/fixtures'

vi.mock('./components/AddressMap', () => ({
  AddressMap: (props: {
    coordinates: { latitude: number; longitude: number } | null
    label: string
    precision: string
    zoom?: number
    ariaLabel?: string
    onPick?: (coordinates: { latitude: number; longitude: number }) => void
  }) => {
    if (props.onPick) {
      return (
        <div
          data-testid="reverse-map"
          data-latitude={props.coordinates?.latitude ?? ''}
          data-longitude={props.coordinates?.longitude ?? ''}
          data-zoom={props.zoom}
          role="region"
          aria-label={props.ariaLabel}
        >
          <span>{props.label}</span>
          <button
            type="button"
            onClick={() =>
              props.onPick?.({ latitude: 59.935872, longitude: 30.325899 })
            }
          >
            Выбрать точку на карте
          </button>
        </div>
      )
    }

    return (
      <div
        data-testid="address-map"
        data-latitude={props.coordinates?.latitude ?? ''}
        data-longitude={props.coordinates?.longitude ?? ''}
        data-precision={props.precision}
      >
        {props.label}
      </div>
    )
  },
}))

vi.mock('./components/RouteMap', () => ({
  RouteMap: (props: {
    route?: { geometry: unknown[]; distanceMeters: number } | null
    pointA?: { latitude: number; longitude: number } | null
    pointB?: { latitude: number; longitude: number } | null
    onMapClick?: (coordinates: { latitude: number; longitude: number }) => void
  }) => (
    <div
      data-testid="route-map"
      data-route={props.route ? 'true' : 'false'}
      data-points={props.route?.geometry.length ?? 0}
      data-point-a={
        props.pointA ? `${props.pointA.latitude},${props.pointA.longitude}` : ''
      }
      data-point-b={
        props.pointB ? `${props.pointB.latitude},${props.pointB.longitude}` : ''
      }
    >
      {props.route && <>Маршрут {props.route.distanceMeters}</>}
      {props.onMapClick && (
        <>
          <button
            type="button"
            onClick={() => props.onMapClick?.({ latitude: 47.01663, longitude: 47.69828 })}
          >
            Кликнуть по карте 1
          </button>
          <button
            type="button"
            onClick={() => props.onMapClick?.({ latitude: 50.1, longitude: 45.2 })}
          >
            Кликнуть по карте 2
          </button>
        </>
      )}
    </div>
  ),
}))

type FetchHandler = (init?: RequestInit) => Response | Promise<Response>

function mockApi(
  handlers: {
    health?: FetchHandler
    normalize?: FetchHandler
    geocode?: FetchHandler
    reverse?: FetchHandler
    route?: FetchHandler
    weatherStatus?: FetchHandler
    weatherLookup?: FetchHandler
    gar?: FetchHandler
    hints?: FetchHandler
    cadastral?: FetchHandler
    items?: FetchHandler
    isDescendant?: FetchHandler
    hasDescendants?: FetchHandler
    indexStatus?: FetchHandler
    indexChanges?: FetchHandler
    indexRefresh?: FetchHandler
    indexObject?: FetchHandler
    postalStatus?: FetchHandler
    postalLookup?: FetchHandler
    postalRefresh?: FetchHandler
  } = {},
) {
  const fetchMock = vi.fn(async (input: RequestInfo | URL, init?: RequestInit) => {
    const url = String(input)
    if (url === '/health') {
      return handlers.health
        ? handlers.health(init)
        : createMockResponse(200, { status: 'Healthy', timestamp: '2026-12-19T19:00:00Z' })
    }
    if (url === '/api/v1/addresses/normalize') {
      return handlers.normalize ? handlers.normalize(init) : createMockResponse(200, normalizeFixture)
    }
    if (url === '/api/v1/addresses/geocode') {
      return handlers.geocode ? handlers.geocode(init) : createMockResponse(200, geocodeFixture)
    }
    if (url.startsWith('/api/v1/addresses/reverse?')) {
      return handlers.reverse
        ? handlers.reverse(init)
        : createMockResponse(200, reverseFixture)
    }
    if (url.startsWith('/api/v1/routes?')) {
      return handlers.route ? handlers.route(init) : createMockResponse(200, routeFixture)
    }
    if (url === '/api/v1/weather-stations/status') {
      return handlers.weatherStatus
        ? handlers.weatherStatus(init)
        : createMockResponse(200, {
            stationCount: 0,
            withRussianNameCount: 0,
            withEnglishNameCount: 0,
            withElevationCount: 0,
            sources: [],
          })
    }
    if (/^\/api\/v1\/weather-stations\/\d{5}$/.test(url)) {
      return handlers.weatherLookup
        ? handlers.weatherLookup(init)
        : createMockResponse(404, {
            title: 'Метеостанция не найдена',
            status: 404,
            code: 'WEATHER_STATION_NOT_FOUND',
            detail: 'В справочнике метеостанций нет записи с таким WMO ID.',
          })
    }
    if (url === '/api/v1/addresses/gar/match') {
      return handlers.gar ? handlers.gar(init) : createMockResponse(200, garFixture)
    }
    if (url.startsWith('/api/v1/gar/hints?')) {
      return handlers.hints
        ? handlers.hints(init)
        : createMockResponse(200, { query: 'Москва', hints: [] })
    }
    if (url === '/api/v1/gar/index/status') {
      return handlers.indexStatus
        ? handlers.indexStatus(init)
        : createMockResponse(200, {
            enabled: true,
            indexedObjects: 0,
            changeCount: 0,
            lastRefreshAt: null,
            lastRefreshSucceeded: null,
            lastRefreshError: null,
            refreshIntervalMinutes: 360,
          })
    }
    if (url === '/api/v1/gar/index/changes?limit=10') {
      return handlers.indexChanges
        ? handlers.indexChanges(init)
        : createMockResponse(200, { items: [] })
    }
    if (url === '/api/v1/gar/index/refresh') {
      return handlers.indexRefresh
        ? handlers.indexRefresh(init)
        : createMockResponse(200, {
            refreshedAt: '2026-12-20T08:44:00Z',
            checked: 0,
            updated: 0,
            archived: 0,
            reactivated: 0,
            unchanged: 0,
            failed: 0,
            error: null,
          })
    }
    if (url.startsWith('/api/v1/gar/index/objects/')) {
      return handlers.indexObject ? handlers.indexObject(init) : createMockResponse(404, {})
    }
    if (url.startsWith('/api/v1/gar/objects/by-cadastral-number?')) {
      return handlers.cadastral ? handlers.cadastral(init) : createMockResponse(404, {})
    }
    if (url === '/api/v1/gar/items') {
      return handlers.items ? handlers.items(init) : createMockResponse(404, {})
    }
    if (url.startsWith('/api/v1/gar/hierarchy/is-descendant?')) {
      return handlers.isDescendant ? handlers.isDescendant(init) : createMockResponse(404, {})
    }
    if (url.startsWith('/api/v1/gar/hierarchy/has-descendants?')) {
      return handlers.hasDescendants ? handlers.hasDescendants(init) : createMockResponse(404, {})
    }
    if (url === '/api/v1/postal-codes/status') {
      return handlers.postalStatus
        ? handlers.postalStatus(init)
        : createMockResponse(200, {
            enabled: true,
            recordCount: 0,
            lastRefreshAt: null,
            lastRefreshSucceeded: null,
            lastRefreshError: null,
            sourceUrl: null,
            refreshIntervalMinutes: 1440,
          })
    }
    if (url === '/api/v1/postal-codes/refresh') {
      return handlers.postalRefresh
        ? handlers.postalRefresh(init)
        : createMockResponse(200, {
            enabled: true,
            recordCount: 1,
            lastRefreshAt: '2026-12-20T08:50:00Z',
            lastRefreshSucceeded: true,
            lastRefreshError: null,
            sourceUrl: 'https://www.pochta.ru/assets/P_Indx_test.zip',
            refreshIntervalMinutes: 1440,
          })
    }
    if (/^\/api\/v1\/postal-codes\/\d{6}$/.test(url)) {
      return handlers.postalLookup
        ? handlers.postalLookup(init)
        : createMockResponse(404, {
            title: 'Почтовый индекс не найден',
            status: 404,
            code: 'POSTAL_CODE_NOT_FOUND',
            detail: 'В справочнике Почты России нет объектов для этого индекса.',
          })
    }
    return createMockResponse(404, { title: 'Не найдено', code: 'HTTP_404' })
  })

  vi.stubGlobal('fetch', fetchMock)
  return fetchMock
}

function callsTo(fetchMock: ReturnType<typeof vi.fn>, path: string) {
  return fetchMock.mock.calls.filter((call) => call[0] === path)
}

function requestBody(call: unknown[] | undefined) {
  return JSON.parse(String((call?.[1] as RequestInit | undefined)?.body))
}

async function waitForApiOnline() {
  await screen.findByText('API на связи')
}

function problem(status: number, code: string, title: string, detail: string) {
  return createMockResponse(status, {
    title,
    status,
    detail,
    code,
    instance: '/api/v1/addresses/geocode',
    traceId: 'trace-web-test',
  })
}

beforeEach(() => {
  window.localStorage.clear()
})

describe('App', () => {
  it('показывает форму, пустые состояния и статус API', async () => {
    mockApi()
    render(<App />)
    await waitForApiOnline()

    expect(
      screen.getByRole('heading', { level: 1, name: /Адрес в одну строку/i }),
    ).toBeInTheDocument()
    expect(screen.getByLabelText('Адрес')).toHaveValue('')
    expect(screen.getByRole('button', { name: 'Найти координаты' })).toBeEnabled()
    expect(screen.getByRole('button', { name: 'Нормализовать' })).toBeEnabled()
    expect(screen.getByRole('button', { name: 'Проверить в ГАР' })).toBeEnabled()
    expect(
      screen.getByRole('heading', { name: 'Разберём адрес по составляющим' }),
    ).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Точка на карте' })).toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'Недавние запросы' })).not.toBeInTheDocument()
    expect(screen.queryByTestId('address-map')).not.toBeInTheDocument()
  })

  it('нормализует адрес, показывает компоненты, предупреждения и добавляет запись в историю', async () => {
    const fetchMock = mockApi({
      normalize: () => createMockResponse(200, warningNormalizeFixture),
    })
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    const input = screen.getByLabelText('Адрес')
    await user.type(input, 'Москва, Тверская, 7')
    await user.click(screen.getByRole('button', { name: 'Нормализовать' }))

    expect(
      await screen.findByRole('heading', { name: 'Адрес приведён к стандарту' }),
    ).toBeInTheDocument()
    expect(
      screen.getByText(warningNormalizeFixture.normalizedAddress, { selector: 'p' }),
    ).toBeInTheDocument()
    expect(screen.getByText('Исходный запрос:')).toBeInTheDocument()
    expect(screen.getByText('На что обратить внимание')).toBeInTheDocument()
    expect(screen.getByText('STREET_TYPE_ASSUMED')).toBeInTheDocument()
    expect(screen.getByText('HOUSE_TYPE_ASSUMED')).toBeInTheDocument()
    expect(screen.getByText('Населённый пункт')).toBeInTheDocument()
    expect(screen.getByText('ул. Тверская')).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Покажем адрес на карте' })).toBeInTheDocument()
    expect(screen.queryByTestId('address-map')).not.toBeInTheDocument()

    const normalizeCalls = callsTo(fetchMock, '/api/v1/addresses/normalize')
    expect(normalizeCalls).toHaveLength(1)
    expect(requestBody(normalizeCalls[0])).toEqual({ address: 'Москва, Тверская, 7' })

    const history = screen.getByRole('region', { name: 'Недавние запросы' })
    expect(within(history).getByText('Нормализация')).toBeInTheDocument()
    expect(
      within(history).getByRole('button', {
        name: 'Открыть сохранённый результат для адреса: Москва, Тверская, 7',
      }),
    ).toBeInTheDocument()
    expect(JSON.parse(window.localStorage.getItem(HISTORY_STORAGE_KEY) ?? '[]')).toHaveLength(1)
  })

  it('геокодирует адрес с minPrecision, показывает координаты, карту Sweety и историю', async () => {
    const fetchMock = mockApi()
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    await user.type(screen.getByLabelText('Адрес'), 'г Москва, ул Тверская, д 7')
    await user.selectOptions(screen.getByLabelText('Минимальная точность'), 'house')
    await user.click(screen.getByRole('button', { name: 'Найти координаты' }))

    expect(await screen.findByRole('heading', { name: 'Адрес найден' })).toBeInTheDocument()
    expect(screen.getByText('ул. Тверская')).toBeInTheDocument()
    expect(screen.getByText('Дом', { selector: '.precision-badge' })).toBeInTheDocument()
    expect(screen.getByText('Найден дом с совпавшим номером.')).toBeInTheDocument()
    expect(screen.getByText('Источник: Nominatim')).toBeInTheDocument()
    expect(screen.getByText(/Центральный телеграф, 7/)).toBeInTheDocument()

    const latitudeTile = screen.getByText('Широта').closest('.coord-tile')
    const longitudeTile = screen.getByText('Долгота').closest('.coord-tile')
    expect(latitudeTile?.textContent).toContain('55.758339')
    expect(longitudeTile?.textContent).toContain('37.611010')

    const map = screen.getByTestId('address-map')
    expect(map).toHaveAttribute('data-latitude', '55.7583389')
    expect(map).toHaveAttribute('data-longitude', '37.6110096')
    expect(map).toHaveAttribute('data-precision', 'house')
    expect(map).toHaveTextContent('Россия, г. Москва, ул. Тверская, д. 7')

    expect(screen.getByRole('link', { name: /Открыть в OpenStreetMap/i })).toHaveAttribute(
      'href',
      'https://www.openstreetmap.org/?mlat=55.7583389&mlon=37.6110096#map=17/55.7583389/37.6110096',
    )

    const geocodeCalls = callsTo(fetchMock, '/api/v1/addresses/geocode')
    expect(geocodeCalls).toHaveLength(1)
    expect(requestBody(geocodeCalls[0])).toEqual({
      address: 'г Москва, ул Тверская, д 7',
      minPrecision: 'house',
    })

    const history = screen.getByRole('region', { name: 'Недавние запросы' })
    expect(within(history).getByText('Координаты')).toBeInTheDocument()
    expect(within(history).getByText('55.758339, 37.611010')).toBeInTheDocument()
  })

  it('проверяет адрес по ГАР и показывает GUID, иерархию и историю', async () => {
    const fetchMock = mockApi()
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    await user.type(screen.getByLabelText('Адрес'), 'г Москва, ул Тверская, д 7')
    await user.click(screen.getByRole('button', { name: 'Проверить в ГАР' }))

    expect(
      await screen.findByRole('heading', { name: 'Проверка по ГАР завершена' }),
    ).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Проверка по ГАР/ФИАС' })).toBeInTheDocument()
    expect(screen.getByText('Подтверждено в ГАР')).toBeInTheDocument()
    expect(screen.getByText('город Москва, улица Тверская, дом 7')).toBeInTheDocument()
    expect(screen.getByText('cb983f95-4865-4320-bba0-ab6edc396ba5')).toBeInTheDocument()
    expect(
      screen.getByRole('button', { name: 'Копировать GUID объекта ГАР' }),
    ).toBeInTheDocument()
    expect(screen.getByText('125009')).toBeInTheDocument()
    expect(screen.getByText('улица Тверская')).toBeInTheDocument()
    expect(screen.getByText('Актуален')).toBeInTheDocument()
    expect(screen.getByText('Центральный федеральный округ (ЦФО)')).toBeInTheDocument()
    expect(screen.getByText('77000000000287700')).toBeInTheDocument()
    expect(screen.getByText('Дополнительные реквизиты')).toBeInTheDocument()
    expect(screen.getByText('Код ИФНС для юрлиц')).toBeInTheDocument()
    expect(screen.getByText('ранее: ул. Горького')).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'Покажем адрес на карте' })).toBeInTheDocument()
    expect(screen.queryByTestId('address-map')).not.toBeInTheDocument()

    const garCalls = callsTo(fetchMock, '/api/v1/addresses/gar/match')
    expect(garCalls).toHaveLength(1)
    expect(requestBody(garCalls[0])).toEqual({ address: 'г Москва, ул Тверская, д 7' })

    const history = screen.getByRole('region', { name: 'Недавние запросы' })
    expect(within(history).getByText('ГАР')).toBeInTheDocument()
    expect(within(history).getByText('ГАР: подтверждён')).toBeInTheDocument()
    expect(within(history).getByText('GUID cb983f95…')).toBeInTheDocument()
  })

  it('позволяет выбрать объект ГАР при неоднозначном совпадении', async () => {
    const firstCandidate = garFixture.gar.candidates[0]
    const secondCandidate = {
      ...firstCandidate,
      object: {
        ...firstCandidate.object,
        objectId: 57156949,
        objectGuid: '22222222-2222-4222-8222-222222222222',
        fullName: 'город Москва, улица Тверская, дом 9',
      },
      confidence: 0.5,
    }
    const ambiguous: GarMatchResponse = {
      ...garFixture,
      originalAddress: 'г Москва, ул Тверская, д 7, к 17',
      normalizedAddress: 'Россия, г. Москва, ул. Тверская, д. 7, корп. 17',
      gar: {
        status: 'ambiguous',
        level: 'house',
        confidence: null,
        object: null,
        candidates: [{ ...firstCandidate, confidence: 0.5 }, secondCandidate],
      },
    }
    mockApi({ gar: () => createMockResponse(200, ambiguous) })
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    await user.type(screen.getByLabelText('Адрес'), 'г Москва, ул Тверская, д 7, к 17')
    await user.click(screen.getByRole('button', { name: 'Проверить в ГАР' }))

    expect(await screen.findByText('Нужно выбрать объект')).toBeInTheDocument()
    expect(
      screen.getByText('Выберите кандидата, чтобы увидеть GUID и состав адреса.'),
    ).toBeInTheDocument()
    const candidates = screen.getByRole('group', { name: 'Кандидаты ГАР' })
    const firstButton = within(candidates).getByRole('button', {
      name: /город Москва, улица Тверская, дом 7/,
    })
    const secondButton = within(candidates).getByRole('button', {
      name: /город Москва, улица Тверская, дом 9/,
    })
    expect(firstButton).toHaveAttribute('aria-pressed', 'false')
    expect(screen.queryByText('cb983f95-4865-4320-bba0-ab6edc396ba5')).not.toBeInTheDocument()

    await user.click(firstButton)

    expect(firstButton).toHaveAttribute('aria-pressed', 'true')
    expect(screen.getByText('cb983f95-4865-4320-bba0-ab6edc396ba5')).toBeInTheDocument()

    await user.click(secondButton)

    expect(screen.getByText('22222222-2222-4222-8222-222222222222')).toBeInTheDocument()
    expect(screen.queryByText('cb983f95-4865-4320-bba0-ab6edc396ba5')).not.toBeInTheDocument()
  })

  it('показывает подсказки ГАР при вводе адреса и подставляет выбранную строку', async () => {
    const fetchMock = mockApi({
      hints: () => createMockResponse(200, garHintsFixture),
    })
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    const input = screen.getByLabelText('Адрес')
    await user.type(input, 'Москва, Тверская')

    const listbox = await screen.findByRole('listbox', { name: 'Подсказки из ГАР' })
    expect(
      within(listbox).getByRole('option', { name: 'г. Москва, ул. Тверская, д. 7' }),
    ).toBeInTheDocument()
    expect(input).toHaveAttribute('aria-expanded', 'true')
    expect(
      fetchMock.mock.calls.some((call) =>
        String(call[0]).startsWith('/api/v1/gar/hints?query='),
      ),
    ).toBe(true)

    await user.click(
      within(listbox).getByRole('option', { name: 'г. Москва, ул. Тверская, д. 7' }),
    )

    expect(input).toHaveValue('г. Москва, ул. Тверская, д. 7')
    expect(screen.queryByRole('listbox', { name: 'Подсказки из ГАР' })).not.toBeInTheDocument()
    expect(input).toHaveFocus()
  })

  it('форма с подсказками ГАР выбирает адрес и проверяет его по кнопке', async () => {
    const fetchMock = mockApi({
      hints: () => createMockResponse(200, garHintsFixture),
    })
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    const input = screen.getByLabelText('Адрес с подсказкой ГАР')
    await user.type(input, 'Москва, Тверская')

    const listbox = await screen.findByRole('listbox', { name: 'Подсказки адресов ГАР' })
    const option = within(listbox).getByRole('option', {
      name: /г. Москва, ул. Тверская, д. 7/,
    })
    expect(option).toHaveAttribute('aria-selected', 'false')

    await user.keyboard('{ArrowDown}')
    expect(option).toHaveAttribute('aria-selected', 'true')
    await user.keyboard('{Enter}')

    expect(input).toHaveValue('г. Москва, ул. Тверская, д. 7')
    expect(screen.getByText('Выбрано:')).toBeInTheDocument()
    expect(screen.getByText(/ID 57156938 · путь/)).toBeInTheDocument()
    expect(
      screen.queryByRole('listbox', { name: 'Подсказки адресов ГАР' }),
    ).not.toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Проверить выбранный адрес' }))

    expect(
      await screen.findByRole('heading', { name: 'Проверка по ГАР/ФИАС' }),
    ).toBeInTheDocument()
    expect(screen.getByText('Подтверждено в ГАР')).toBeInTheDocument()
    const calls = callsTo(fetchMock, '/api/v1/addresses/gar/match')
    expect(calls).toHaveLength(1)
    expect(requestBody(calls[0])).toEqual({
      address: 'г. Москва, ул. Тверская, д. 7',
    })
  })

  it('показывает ошибку валидации для пустого адреса и не обращается к API', async () => {
    const fetchMock = mockApi()
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    await user.click(screen.getByRole('button', { name: 'Найти координаты' }))

    expect(screen.getByRole('alert')).toHaveTextContent('Введите адрес, чтобы продолжить.')
    const input = screen.getByLabelText('Адрес')
    expect(input).toHaveAttribute('aria-invalid', 'true')
    expect(input).toHaveFocus()
    expect(callsTo(fetchMock, '/api/v1/addresses/geocode')).toHaveLength(0)
    expect(callsTo(fetchMock, '/api/v1/addresses/normalize')).toHaveLength(0)

    await user.type(input, 'М')
    expect(screen.queryByText('Введите адрес, чтобы продолжить.')).not.toBeInTheDocument()
    expect(input).toHaveAttribute('aria-invalid', 'false')
  })

  it('показывает ошибку точности, сохраняет введённые параметры и повторяет запрос', async () => {
    let attempts = 0
    const fetchMock = mockApi({
      geocode: () => {
        attempts += 1
        return attempts === 1
          ? problem(
              422,
              'GEOCODING_PRECISION_TOO_LOW',
              'Недостаточная точность геокодирования',
              'Найден объект с точностью «улица», но требуется не ниже «дом».',
            )
          : createMockResponse(200, geocodeFixture)
      },
    })
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    await user.type(screen.getByLabelText('Адрес'), 'г. Москва, ул. Тверская')
    await user.selectOptions(screen.getByLabelText('Минимальная точность'), 'house')
    await user.click(screen.getByRole('button', { name: 'Найти координаты' }))

    const errorCard = await screen.findByRole('alert')
    expect(within(errorCard).getByRole('heading', { name: 'Недостаточная точность геокодирования' })).toBeInTheDocument()
    expect(errorCard).toHaveTextContent('GEOCODING_PRECISION_TOO_LOW')
    expect(errorCard).toHaveTextContent('trace-web-test')
    expect(screen.getByRole('heading', { name: 'Пока без координат' })).toBeInTheDocument()
    expect(screen.queryByTestId('address-map')).not.toBeInTheDocument()
    expect(screen.queryByRole('heading', { name: 'Недавние запросы' })).not.toBeInTheDocument()

    await user.click(within(errorCard).getByRole('button', { name: 'Попробовать снова' }))

    expect(await screen.findByRole('heading', { name: 'Адрес найден' })).toBeInTheDocument()
    expect(callsTo(fetchMock, '/api/v1/addresses/geocode')).toHaveLength(2)
    expect(requestBody(callsTo(fetchMock, '/api/v1/addresses/geocode')[1])).toEqual({
      address: 'г. Москва, ул. Тверская',
      minPrecision: 'house',
    })
    expect(screen.getByRole('region', { name: 'Недавние запросы' })).toBeInTheDocument()
  })

  it('показывает ошибку сети и переводит индикатор API в состояние «недоступен»', async () => {
    mockApi({
      normalize: () => {
        throw new TypeError('Failed to fetch')
      },
    })
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    await user.type(screen.getByLabelText('Адрес'), 'Москва')
    await user.click(screen.getByRole('button', { name: 'Нормализовать' }))

    const errorCard = await screen.findByRole('alert')
    expect(within(errorCard).getByRole('heading', { name: 'Нет связи с API' })).toBeInTheDocument()
    expect(errorCard).toHaveTextContent('NETWORK_ERROR')
    expect(screen.getByText('API недоступен')).toBeInTheDocument()
  })

  it('показывает состояние загрузки и блокирует повторные действия до ответа', async () => {
    let resolveRequest: ((response: Response) => void) | undefined
    const pending = new Promise<Response>((resolve) => {
      resolveRequest = resolve
    })
    mockApi({ normalize: () => pending })
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    const input = screen.getByLabelText('Адрес')
    await user.type(input, 'Москва, Тверская, 7')
    await user.click(screen.getByRole('button', { name: 'Нормализовать' }))

    expect(screen.getByRole('status')).toHaveTextContent('Нормализуем запись…')
    expect(screen.getByRole('button', { name: 'Нормализуем…' })).toBeDisabled()
    expect(screen.getByRole('button', { name: 'Найти координаты' })).toBeDisabled()
    expect(input).toHaveAttribute('readonly')
    expect(screen.getByLabelText('Минимальная точность')).toBeDisabled()

    resolveRequest?.(createMockResponse(200, warningNormalizeFixture))

    expect(
      await screen.findByRole('heading', { name: 'Адрес приведён к стандарту' }),
    ).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Найти координаты' })).toBeEnabled()
    expect(screen.getByLabelText('Минимальная точность')).toBeEnabled()
  })

  it('восстанавливает результат из истории, не повторяя запрос, и очищает историю', async () => {
    const geocodeEntry: HistoryEntry = {
      id: 'saved-geocode',
      createdAt: '2026-12-19T12:00:00.000Z',
      input: 'г Москва, ул Тверская, д 7',
      minPrecision: 'house',
      kind: 'geocode',
      result: geocodeFixture,
    }
    const normalizeEntry: HistoryEntry = {
      id: 'saved-normalize',
      createdAt: '2026-12-19T11:00:00.000Z',
      input: 'Москва, Тверская, 7',
      minPrecision: '',
      kind: 'normalize',
      result: warningNormalizeFixture,
    }
    window.localStorage.setItem(
      HISTORY_STORAGE_KEY,
      JSON.stringify([geocodeEntry, normalizeEntry]),
    )
    const fetchMock = mockApi()
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    expect(screen.getByRole('heading', { name: 'Недавние запросы' })).toBeInTheDocument()
    const historyRegion = screen.getByRole('region', { name: 'Недавние запросы' })
    await user.click(
      within(historyRegion).getByRole('button', {
        name: 'Открыть сохранённый результат для адреса: г Москва, ул Тверская, д 7',
      }),
    )

    expect(screen.getByRole('heading', { name: 'Адрес найден' })).toBeInTheDocument()
    expect(screen.getByLabelText('Адрес')).toHaveValue('г Москва, ул Тверская, д 7')
    expect(screen.getByLabelText('Минимальная точность')).toHaveValue('house')
    expect(screen.getByTestId('address-map')).toBeInTheDocument()
    expect(callsTo(fetchMock, '/api/v1/addresses/geocode')).toHaveLength(0)

    await user.click(screen.getByRole('button', { name: 'Очистить историю' }))

    expect(screen.queryByRole('heading', { name: 'Недавние запросы' })).not.toBeInTheDocument()
    expect(window.localStorage.getItem(HISTORY_STORAGE_KEY)).toBeNull()
    // Результат остаётся на экране после очистки только журнала.
    expect(screen.getByRole('heading', { name: 'Адрес найден' })).toBeInTheDocument()
  })

  it('восстанавливает результат проверки ГАР из истории без запроса', async () => {
    const garEntry: HistoryEntry = {
      id: 'saved-gar',
      createdAt: '2026-12-19T10:00:00.000Z',
      input: 'г Москва, ул Тверская, д 7',
      minPrecision: '',
      kind: 'gar',
      result: garFixture,
    }
    window.localStorage.setItem(HISTORY_STORAGE_KEY, JSON.stringify([garEntry]))
    const fetchMock = mockApi()
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    const history = screen.getByRole('region', { name: 'Недавние запросы' })
    expect(within(history).getByText('ГАР')).toBeInTheDocument()
    await user.click(
      within(history).getByRole('button', {
        name: 'Открыть сохранённый результат для адреса: г Москва, ул Тверская, д 7',
      }),
    )

    expect(
      screen.getByRole('heading', { name: 'Проверка по ГАР завершена' }),
    ).toBeInTheDocument()
    expect(screen.getByText('cb983f95-4865-4320-bba0-ab6edc396ba5')).toBeInTheDocument()
    expect(callsTo(fetchMock, '/api/v1/addresses/gar/match')).toHaveLength(0)
  })

  it('показывает инструменты ГАР и ищет объект по кадастровому номеру', async () => {
    const fetchMock = mockApi({
      cadastral: () =>
        createMockResponse(200, { items: [garFixture.gar.candidates[0].object] }),
    })
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    expect(screen.getByRole('heading', { name: 'Работа с реестром ГАР' })).toBeInTheDocument()
    expect(screen.getByRole('heading', { name: 'По кадастровому номеру' })).toBeInTheDocument()
    expect(screen.getByRole('link', { name: 'Инструменты ГАР' })).toHaveAttribute(
      'href',
      '#gar-tools',
    )

    await user.type(screen.getByLabelText('Кадастровый номер'), '77:01:0001005:1026')
    await user.click(screen.getByRole('button', { name: 'Найти объект' }))

    expect(
      await screen.findByText('cb983f95-4865-4320-bba0-ab6edc396ba5'),
    ).toBeInTheDocument()
    expect(screen.getByText('Центральный федеральный округ (ЦФО)')).toBeInTheDocument()
    const call = fetchMock.mock.calls.find((item) =>
      String(item[0]).startsWith('/api/v1/gar/objects/by-cadastral-number?'),
    )
    expect(String(call?.[0])).toContain(
      'cadastralNumber=77%3A01%3A0001005%3A1026',
    )
  })

  it('ищет объекты в каталоге ГАР по примеру пути', async () => {
    const fetchMock = mockApi({
      items: () =>
        createMockResponse(200, {
          items: [garFixture.gar.candidates[0].object],
          hasMore: true,
        }),
    })
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    await user.click(screen.getByRole('button', { name: 'Пример: дома села Чигорак' }))
    await user.click(screen.getByRole('button', { name: 'Показать объекты' }))

    expect(await screen.findByText(/Показаны первые 1 из найденных объектов/)).toBeInTheDocument()
    expect(screen.getByText('Центральный федеральный округ (ЦФО)')).toBeInTheDocument()
    const calls = callsTo(fetchMock, '/api/v1/gar/items')
    expect(calls).toHaveLength(1)
    expect(requestBody(calls[0])).toEqual({
      path: '563094.568057.569003.629541',
      addressLevel: 10,
      includeDescendants: false,
      includeHist: false,
      limit: 5,
    })
  })

  it('проверяет иерархию ГАР и наличие дочерних объектов', async () => {
    const fetchMock = mockApi({
      isDescendant: () =>
        createMockResponse(200, {
          ancestorId: 1405113,
          descendantId: 57156938,
          isDescendant: true,
        }),
      hasDescendants: () =>
        createMockResponse(200, {
          parentId: 1405113,
          upToLevel: 10,
          hasDescendants: true,
        }),
    })
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    await user.click(screen.getByRole('button', { name: 'Проверить родство' }))
    expect(
      await screen.findByText('57156938 является потомком 1405113 в иерархии ГАР.'),
    ).toBeInTheDocument()
    expect(fetchMock.mock.calls.some((call) =>
      String(call[0]).startsWith(
        '/api/v1/gar/hierarchy/is-descendant?ancestorId=1405113&descendantId=57156938',
      ),
    )).toBe(true)

    await user.click(screen.getByRole('button', { name: 'Проверить дочерние' }))
    expect(
      await screen.findByText('У объекта 1405113 есть дочерние объекты до уровня 10.'),
    ).toBeInTheDocument()
    expect(fetchMock.mock.calls.some((call) =>
      String(call[0]).startsWith(
        '/api/v1/gar/hierarchy/has-descendants?parentId=1405113&upToLevel=10',
      ),
    )).toBe(true)
  })

  it('показывает локальный индекс, обновляет его и находит сохранённый объект', async () => {
    const garObject = garFixture.gar.candidates[0].object
    const fetchMock = mockApi({
      indexStatus: () =>
        createMockResponse(200, {
          enabled: true,
          indexedObjects: 1,
          changeCount: 1,
          lastRefreshAt: '2026-12-20T08:44:00Z',
          lastRefreshSucceeded: true,
          lastRefreshError: null,
          refreshIntervalMinutes: 360,
        }),
      indexChanges: () =>
        createMockResponse(200, {
          items: [
            {
              id: 1,
              objectGuid: garObject.objectGuid,
              objectId: garObject.objectId,
              fullName: garObject.fullName,
              changedAt: '2026-12-20T08:44:00Z',
              changeType: 'discovered',
              changedFields: ['object'],
              isActive: true,
              source: 'match',
            },
          ],
        }),
      indexRefresh: () =>
        createMockResponse(200, {
          refreshedAt: '2026-12-20T08:45:00Z',
          checked: 1,
          updated: 1,
          archived: 0,
          reactivated: 0,
          unchanged: 0,
          failed: 0,
          error: null,
        }),
      indexObject: () => createMockResponse(200, garObject),
    })
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    expect(await screen.findByText('Обнаружен')).toBeInTheDocument()
    expect(screen.getByText(garObject.fullName!)).toBeInTheDocument()

    await user.type(screen.getByLabelText('GUID в локальном индексе'), garObject.objectGuid)
    await user.click(screen.getByRole('button', { name: 'Найти в индексе' }))
    expect(
      await screen.findByRole('button', { name: 'Копировать GUID объекта ГАР' }),
    ).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Обновить индекс' }))
    expect(
      await screen.findByText(/Проверено: 1, обновлено: 1, без изменений: 0, ошибок: 0\./),
    ).toBeInTheDocument()
    expect(callsTo(fetchMock, '/api/v1/gar/index/refresh')).toHaveLength(1)
  })

  it('находит объекты почтовой связи по индексу и обновляет справочник Почты России', async () => {
    const fetchMock = mockApi({
      postalStatus: () =>
        createMockResponse(200, {
          enabled: true,
          recordCount: 61187,
          lastRefreshAt: '2026-12-20T08:45:00Z',
          lastRefreshSucceeded: true,
          lastRefreshError: null,
          sourceUrl: 'https://www.pochta.ru/assets/P_Indx_test.zip',
          refreshIntervalMinutes: 1440,
        }),
      postalLookup: () =>
        createMockResponse(200, {
          index: '125009',
          referenceUpdatedAt: '2026-12-20T08:45:00Z',
          offices: [
            {
              index: '125009',
              opsName: 'МОСКВА 9',
              opsType: 'О',
              opsSubm: '125950',
              region: 'МОСКВА',
              autonom: null,
              area: null,
              city: null,
              city1: null,
              actDate: '2002-04-04',
              indexOld: null,
            },
          ],
        }),
      postalRefresh: () =>
        createMockResponse(200, {
          enabled: true,
          recordCount: 62156,
          lastRefreshAt: '2026-12-20T09:00:00Z',
          lastRefreshSucceeded: true,
          lastRefreshError: null,
          sourceUrl: 'https://www.pochta.ru/assets/P_Indx_test.zip',
          refreshIntervalMinutes: 1440,
        }),
    })
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    expect(await screen.findByText(/Записей в справочнике: 61\s187/)).toBeInTheDocument()

    const input = screen.getByLabelText('Почтовый индекс')
    await user.type(input, '125009')
    await user.click(screen.getByRole('button', { name: 'Найти по индексу' }))

    expect(await screen.findByText('МОСКВА 9')).toBeInTheDocument()
    expect(screen.getByText('125950')).toBeInTheDocument()
    expect(screen.getByText('04.04.2002')).toBeInTheDocument()
    expect(screen.getByText('МОСКВА')).toBeInTheDocument()
    expect(callsTo(fetchMock, '/api/v1/postal-codes/125009')).toHaveLength(1)

    await user.click(screen.getByRole('button', { name: 'Обновить справочник' }))

    expect(await screen.findByText(/Записей в справочнике: 62\s156/)).toBeInTheDocument()
    expect(callsTo(fetchMock, '/api/v1/postal-codes/refresh')).toHaveLength(1)
  })

  it('не отправляет запрос почтового индекса, если введено не шесть цифр', async () => {
    const fetchMock = mockApi()
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    await user.type(screen.getByLabelText('Почтовый индекс'), '123')
    await user.click(screen.getByRole('button', { name: 'Найти по индексу' }))

    expect(
      await screen.findByText('Введите почтовый индекс из шести цифр.'),
    ).toBeInTheDocument()
    expect(
      fetchMock.mock.calls.some((call) => String(call[0]).startsWith('/api/v1/postal-codes/1')),
    ).toBe(false)
  })

  it('обратное геокодирование показывает адрес, компоненты и расстояние по координатам', async () => {
    const fetchMock = mockApi({
      reverse: () => createMockResponse(200, reverseFixture),
    })
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    expect(
      screen.getByRole('heading', { name: 'Координаты → ближайший адрес' }),
    ).toBeInTheDocument()
    expect(screen.getByTestId('reverse-map')).toHaveAttribute('data-zoom', '16')
    expect(screen.getByTestId('reverse-map')).toHaveAttribute('data-latitude', '55.7583389')

    const latitude = screen.getByLabelText('Широта')
    const longitude = screen.getByLabelText('Долгота')
    expect(latitude).toHaveValue('55.758339')
    expect(longitude).toHaveValue('37.611010')
    await user.clear(latitude)
    await user.type(latitude, '55,7579')
    await user.clear(longitude)
    await user.type(longitude, '37.611')
    await user.click(screen.getByRole('button', { name: 'Найти адрес по координатам' }))

    expect(
      await screen.findByRole('heading', {
        name: '435678, Россия, Тверской р-н, г. Москва, ул. Тверская, д. 7',
      }),
    ).toBeInTheDocument()
    expect(screen.getByText('Тверской р-н')).toBeInTheDocument()
    expect(screen.getByText('≈ 87 м')).toBeInTheDocument()
    expect(
      screen.getByText('Центральный университет, 7, Тверская улица, Москва'),
    ).toBeInTheDocument()
    expect(screen.getByText('Nominatim · ID 431431981')).toBeInTheDocument()
    expect(callsTo(fetchMock, '/api/v1/addresses/reverse?latitude=55.7579&longitude=37.611')).toHaveLength(1)
  })

  it('обратное геокодирование запускает запрос при выборе точки на карте', async () => {
    const fetchMock = mockApi()
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    await user.click(screen.getByRole('button', { name: 'Выбрать точку на карте' }))

    expect(
      await screen.findByRole('heading', {
        name: '435678, Россия, Тверской р-н, г. Москва, ул. Тверская, д. 7',
      }),
    ).toBeInTheDocument()
    expect(screen.getByLabelText('Широта')).toHaveValue('59.935872')
    expect(screen.getByLabelText('Долгота')).toHaveValue('30.325899')
    expect(screen.getByTestId('reverse-map')).toHaveAttribute('data-latitude', '59.935872')
    expect(
      callsTo(fetchMock, '/api/v1/addresses/reverse?latitude=59.935872&longitude=30.325899'),
    ).toHaveLength(1)
  })

  it('обратное геокодирование проверяет диапазоны координат до запроса', async () => {
    const fetchMock = mockApi()
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    const latitude = screen.getByLabelText('Широта')
    await user.clear(latitude)
    await user.type(latitude, '91')
    await user.click(screen.getByRole('button', { name: 'Найти адрес по координатам' }))

    expect(
      await screen.findByText('Широта должна быть числом от −90 до 90.'),
    ).toBeInTheDocument()
    expect(
      fetchMock.mock.calls.some((call) => String(call[0]).startsWith('/api/v1/addresses/reverse')),
    ).toBe(false)
  })

  it('сбрасывает точку обратного геокодирования', async () => {
    mockApi({
      reverse: () => createMockResponse(200, reverseFixture),
    })
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    const section = screen.getByRole('region', { name: 'Координаты → ближайший адрес' })
    await user.click(screen.getByRole('button', { name: 'Выбрать точку на карте' }))
    expect(
      await screen.findByRole('heading', {
        name: '435678, Россия, Тверской р-н, г. Москва, ул. Тверская, д. 7',
      }),
    ).toBeInTheDocument()
    expect(screen.getByLabelText('Широта')).toHaveValue('59.935872')
    expect(screen.getByTestId('reverse-map')).toHaveAttribute('data-latitude', '59.935872')

    await user.click(within(section).getByRole('button', { name: 'Сбросить' }))

    expect(screen.getByLabelText('Широта')).toHaveValue('')
    expect(screen.getByLabelText('Долгота')).toHaveValue('')
    expect(screen.getByTestId('reverse-map')).toHaveAttribute('data-latitude', '')
    expect(
      screen.queryByRole('heading', {
        name: '435678, Россия, Тверской р-н, г. Москва, ул. Тверская, д. 7',
      }),
    ).not.toBeInTheDocument()
    expect(section).toHaveTextContent('Точка не выбрана.')
  })

  it('строит маршрут по координатам и показывает расстояние, время и карту', async () => {
    const fetchMock = mockApi({
      route: () => createMockResponse(200, routeFixture),
    })
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    expect(
      screen.getByRole('heading', { name: 'Маршрут по дорогам' }),
    ).toBeInTheDocument()
    expect(screen.getByLabelText('Широта точки А')).toHaveValue('55.755800')
    expect(screen.getByLabelText('Долгота точки А')).toHaveValue('37.617300')
    expect(screen.getByLabelText('Широта точки Б')).toHaveValue('55.758339')
    expect(screen.getByLabelText('Долгота точки Б')).toHaveValue('37.611010')
    expect(screen.getByTestId('route-map')).toHaveAttribute('data-route', 'false')
    expect(screen.getByTestId('route-map')).toHaveAttribute('data-points', '0')
    expect(screen.getByTestId('route-map')).toHaveAttribute(
      'data-point-a',
      '55.7558,37.6173',
    )
    expect(screen.getByTestId('route-map')).toHaveAttribute(
      'data-point-b',
      '55.758339,37.61101',
    )

    await user.click(screen.getByRole('button', { name: 'Построить маршрут' }))

    expect(
      await screen.findByRole('heading', { name: '1,78 км · 5 мин' }),
    ).toBeInTheDocument()
    expect(screen.getByTestId('route-map')).toHaveAttribute('data-route', 'true')
    expect(screen.getByTestId('route-map')).toHaveAttribute('data-points', '3')
    expect(screen.getByText('OSRM · автомобиль')).toBeInTheDocument()
    expect(screen.getByText('Шаги маршрута (2)')).toBeInTheDocument()
    expect(screen.getByText('Поворот налево')).toBeInTheDocument()
    expect(screen.getByText('Прибытие')).toBeInTheDocument()
    expect(
      callsTo(
        fetchMock,
        '/api/v1/routes?fromLatitude=55.7558&fromLongitude=37.6173' +
          '&toLatitude=55.758339&toLongitude=37.61101',
      ),
    ).toHaveLength(1)
  })

  it('сбрасывает точки А и Б и найденный маршрут', async () => {
    mockApi({
      route: () => createMockResponse(200, routeFixture),
    })
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    await user.click(screen.getByRole('button', { name: 'Построить маршрут' }))
    expect(
      await screen.findByRole('heading', { name: '1,78 км · 5 мин' }),
    ).toBeInTheDocument()
    expect(screen.getByTestId('route-map')).toHaveAttribute('data-points', '3')

    await user.click(
      within(screen.getByRole('region', { name: 'Маршрут по дорогам' })).getByRole('button', {
        name: 'Сбросить',
      }),
    )

    expect(screen.getByLabelText('Широта точки А')).toHaveValue('')
    expect(screen.getByLabelText('Долгота точки А')).toHaveValue('')
    expect(screen.getByLabelText('Широта точки Б')).toHaveValue('')
    expect(screen.getByLabelText('Долгота точки Б')).toHaveValue('')
    expect(screen.getByTestId('route-map')).toHaveAttribute('data-route', 'false')
    expect(screen.getByTestId('route-map')).toHaveAttribute('data-points', '0')
    expect(screen.getByTestId('route-map')).toHaveAttribute('data-point-a', '')
    expect(screen.getByTestId('route-map')).toHaveAttribute('data-point-b', '')
    expect(
      screen.queryByRole('heading', { name: '1,78 км · 5 мин' }),
    ).not.toBeInTheDocument()
  })

  it('ставит активную точку А, затем Б кликом по карте', async () => {
    mockApi()
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    await user.click(screen.getByRole('button', { name: 'Кликнуть по карте 1' }))

    expect(screen.getByLabelText('Широта точки А')).toHaveValue('47.016630')
    expect(screen.getByLabelText('Долгота точки А')).toHaveValue('47.698280')
    expect(screen.getByLabelText('Широта точки Б')).toHaveValue('55.758339')
    expect(screen.getByLabelText('Долгота точки Б')).toHaveValue('37.611010')

    await user.click(screen.getByRole('button', { name: 'Кликнуть по карте 2' }))

    expect(screen.getByLabelText('Широта точки А')).toHaveValue('47.016630')
    expect(screen.getByLabelText('Широта точки Б')).toHaveValue('50.100000')
    expect(screen.getByLabelText('Долгота точки Б')).toHaveValue('45.200000')
    expect(screen.getByTestId('route-map')).toHaveAttribute(
      'data-point-a',
      '47.01663,47.69828',
    )
    expect(screen.getByTestId('route-map')).toHaveAttribute('data-point-b', '50.1,45.2')

    await user.click(screen.getByLabelText('Широта точки А'))
    await user.click(screen.getByRole('button', { name: 'Кликнуть по карте 2' }))

    expect(screen.getByLabelText('Широта точки А')).toHaveValue('50.100000')
    expect(screen.getByLabelText('Долгота точки А')).toHaveValue('45.200000')
    expect(screen.getByLabelText('Широта точки Б')).toHaveValue('50.100000')
    expect(screen.getByLabelText('Долгота точки Б')).toHaveValue('45.200000')
  })

  it('проверяет координаты маршрута до запроса', async () => {
    const fetchMock = mockApi()
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    const fromLatitude = screen.getByLabelText('Широта точки А')
    await user.clear(fromLatitude)
    await user.type(fromLatitude, '91')
    await user.click(screen.getByRole('button', { name: 'Построить маршрут' }))

    expect(
      await screen.findByText('Широта точки А должна быть числом от −90 до 90.'),
    ).toBeInTheDocument()
    expect(
      fetchMock.mock.calls.some((call) => String(call[0]).startsWith('/api/v1/routes')),
    ).toBe(false)
    expect(screen.getByTestId('route-map')).toHaveAttribute('data-point-a', '')
    expect(screen.getByTestId('route-map')).toHaveAttribute('data-point-b', '55.758339,37.61101')
  })

  it('находит метеостанцию по WMO ID и показывает русское и исходное названия', async () => {
    const fetchMock = mockApi({
      weatherStatus: () =>
        createMockResponse(200, {
          stationCount: 16587,
          withRussianNameCount: 15528,
          withEnglishNameCount: 16558,
          withElevationCount: 16061,
          sources: [
            { source: 'f2re/MeteoStantions (GitHub)', count: 15433 },
            { source: 'meteomaps.ru', count: 1138 },
            { source: 'ЕСИМО / РИХМИ-ВДЦ', count: 16 },
          ],
        }),
      weatherLookup: () =>
        createMockResponse(200, {
          wmoId: '27612',
          stations: [weatherStationFixture],
        }),
    })
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    expect(
      await screen.findByText(/Станций в справочнике: 16\s587 · с русскими названиями: 15\s528/),
    ).toBeInTheDocument()
    expect(screen.getByLabelText('WMO ID метеостанции')).toHaveValue('27612')

    await user.click(screen.getByRole('button', { name: 'Найти станцию' }))

    expect(
      await screen.findByRole('heading', { name: 'Москва' }),
    ).toBeInTheDocument()
    expect(screen.getByText('Moscow')).toBeInTheDocument()
    expect(screen.getByText('Российская Федерация')).toBeInTheDocument()
    expect(screen.getByText('147 м')).toBeInTheDocument()
    expect(screen.getByText('WMO 27612')).toBeInTheDocument()
    expect(screen.getByText('Источник: f2re/MeteoStantions')).toBeInTheDocument()
    expect(callsTo(fetchMock, '/api/v1/weather-stations/27612')).toHaveLength(1)
  })

  it('проверяет пятизначный WMO ID до запроса', async () => {
    const fetchMock = mockApi()
    const user = userEvent.setup()
    render(<App />)
    await waitForApiOnline()

    const input = screen.getByLabelText('WMO ID метеостанции')
    await user.clear(input)
    await user.type(input, '1234')
    await user.click(screen.getByRole('button', { name: 'Найти станцию' }))

    expect(
      await screen.findByText('Введите пятизначный WMO ID метеостанции.'),
    ).toBeInTheDocument()
    expect(
      fetchMock.mock.calls.some((call) =>
        /^\/api\/v1\/weather-stations\/\d{5}$/.test(String(call[0])),
      ),
    ).toBe(false)
  })
})
