import { afterEach, describe, expect, it, vi } from 'vitest'
import {
  createMockResponse,
  garFixture,
  garHintsFixture,
  geocodeFixture,
  normalizeFixture,
} from '../test/fixtures'
import { ApiError, apiClient, isAbortError } from './client'

function stubFetch(status: number, body: unknown) {
  const fetchMock = vi.fn().mockResolvedValue(createMockResponse(status, body))
  vi.stubGlobal('fetch', fetchMock)
  return fetchMock
}

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('apiClient', () => {
  it('отправляет адрес на нормализацию и возвращает результат', async () => {
    const fetchMock = stubFetch(200, normalizeFixture)

    const result = await apiClient.normalize('г Москва, ул Тверская, д 7, кв 12')

    expect(result).toEqual(normalizeFixture)
    expect(fetchMock).toHaveBeenCalledTimes(1)
    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit]
    expect(url).toBe('/api/v1/addresses/normalize')
    expect(init.method).toBe('POST')
    expect(init.body).toBe(JSON.stringify({ address: 'г Москва, ул Тверская, д 7, кв 12' }))
    expect(init.headers).toMatchObject({
      Accept: 'application/json',
      'Content-Type': 'application/json',
    })
  })

  it('передаёт minPrecision при геокодировании', async () => {
    const fetchMock = stubFetch(200, geocodeFixture)

    const result = await apiClient.geocode('г Москва, ул Тверская, д 7', 'house')

    expect(result).toEqual(geocodeFixture)
    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit]
    expect(url).toBe('/api/v1/addresses/geocode')
    expect(JSON.parse(String(init.body))).toEqual({
      address: 'г Москва, ул Тверская, д 7',
      minPrecision: 'house',
    })
  })

  it('не отправляет пустой minPrecision', async () => {
    const fetchMock = stubFetch(200, geocodeFixture)

    await apiClient.geocode('г Москва, ул Тверская, д 7', '')

    const [, init] = fetchMock.mock.calls[0] as [string, RequestInit]
    expect(JSON.parse(String(init.body))).toEqual({ address: 'г Москва, ул Тверская, д 7' })
  })

  it('отправляет адрес на проверку по официальному API ФИАС', async () => {
    const fetchMock = stubFetch(200, garFixture)

    const result = await apiClient.matchGar('г Москва, ул Тверская, д 7')

    expect(result).toEqual(garFixture)
    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit]
    expect(url).toBe('/api/v1/addresses/gar/match')
    expect(init.method).toBe('POST')
    expect(init.body).toBe(JSON.stringify({ address: 'г Москва, ул Тверская, д 7' }))
  })

  it('запрашивает подсказки ГАР через GET с URL-кодированным query', async () => {
    const fetchMock = stubFetch(200, garHintsFixture)

    const result = await apiClient.getGarHints('Москва, Тверская')

    expect(result).toEqual(garHintsFixture)
    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit]
    expect(url).toBe(
      `/api/v1/gar/hints?${new URLSearchParams({ query: 'Москва, Тверская' }).toString()}`,
    )
    expect(init.method).toBe('GET')
    expect(init.body).toBeUndefined()
    expect(init.headers).toEqual({ Accept: 'application/json' })
  })

  it('проверяет health обычным GET-запросом', async () => {
    const fetchMock = stubFetch(200, { status: 'Healthy', timestamp: '2026-12-19T19:00:00Z' })

    const result = await apiClient.checkHealth()

    expect(result.status).toBe('Healthy')
    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit]
    expect(url).toBe('/health')
    expect(init.method).toBe('GET')
    expect(init.body).toBeUndefined()
    expect(init.headers).toEqual({ Accept: 'application/json' })
  })

  it('преобразует Problem Details в ApiError', async () => {
    stubFetch(422, {
      title: 'Недостаточная точность геокодирования',
      status: 422,
      detail: 'Найден объект с точностью «улица», но требуется не ниже «дом».',
      instance: '/api/v1/addresses/geocode',
      code: 'GEOCODING_PRECISION_TOO_LOW',
      traceId: 'trace-42',
      errors: {
        address: ['Уточните адрес.', '', 42],
      },
    })

    const error = await apiClient
      .geocode('г. Москва, ул. Тверская', 'house')
      .catch((caught: unknown) => caught)

    expect(error).toBeInstanceOf(ApiError)
    if (!(error instanceof ApiError)) {
      throw error
    }
    expect(error.status).toBe(422)
    expect(error.code).toBe('GEOCODING_PRECISION_TOO_LOW')
    expect(error.title).toBe('Недостаточная точность геокодирования')
    expect(error.message).toBe('Найден объект с точностью «улица», но требуется не ниже «дом».')
    expect(error.problem?.traceId).toBe('trace-42')
    expect(error.problem?.errors).toEqual({ address: ['Уточните адрес.'] })
  })

  it('создаёт понятную ошибку для ответа без тела', async () => {
    stubFetch(502, '')

    const error = await apiClient.normalize('Москва').catch((caught: unknown) => caught)

    expect(error).toBeInstanceOf(ApiError)
    if (!(error instanceof ApiError)) {
      throw error
    }
    expect(error.status).toBe(502)
    expect(error.code).toBe('HTTP_502')
    expect(error.title).toBe('Ошибка API (502)')
    expect(error.detail).toContain('Сервер не смог обработать запрос')
  })

  it('сообщает об отсутствии связи с API', async () => {
    vi.stubGlobal('fetch', vi.fn().mockRejectedValue(new TypeError('Failed to fetch')))

    const error = await apiClient.checkHealth().catch((caught: unknown) => caught)

    expect(error).toBeInstanceOf(ApiError)
    if (!(error instanceof ApiError)) {
      throw error
    }
    expect(error.status).toBe(0)
    expect(error.code).toBe('NETWORK_ERROR')
    expect(error.title).toBe('Нет связи с API')
  })

  it('сообщает о некорректном JSON в успешном ответе', async () => {
    stubFetch(200, '{not-json')

    const error = await apiClient.normalize('Москва').catch((caught: unknown) => caught)

    expect(error).toBeInstanceOf(ApiError)
    if (!(error instanceof ApiError)) {
      throw error
    }
    expect(error.code).toBe('INVALID_RESPONSE')
  })

  it('пробрасывает отмену запроса без подмены на ApiError', async () => {
    const abortError = Object.assign(new Error('The operation was aborted.'), { name: 'AbortError' })
    vi.stubGlobal('fetch', vi.fn().mockRejectedValue(abortError))

    const error = await apiClient.normalize('Москва').catch((caught: unknown) => caught)

    expect(error).toBe(abortError)
    expect(error).not.toBeInstanceOf(ApiError)
    expect(isAbortError(error)).toBe(true)
  })
})
