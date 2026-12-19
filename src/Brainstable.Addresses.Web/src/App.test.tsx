import { render, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import App from './App'
import { HISTORY_STORAGE_KEY, type HistoryEntry } from './hooks/useRecentRequests'
import {
  createMockResponse,
  geocodeFixture,
  normalizeFixture,
  warningNormalizeFixture,
} from './test/fixtures'

vi.mock('./components/AddressMap', () => ({
  AddressMap: ({
    coordinates,
    label,
    precision,
  }: {
    coordinates: { latitude: number; longitude: number }
    label: string
    precision: string
  }) => (
    <div
      data-testid="address-map"
      data-latitude={coordinates.latitude}
      data-longitude={coordinates.longitude}
      data-precision={precision}
    >
      {label}
    </div>
  ),
}))

type FetchHandler = (init?: RequestInit) => Response | Promise<Response>

function mockApi(
  handlers: {
    health?: FetchHandler
    normalize?: FetchHandler
    geocode?: FetchHandler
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
})
