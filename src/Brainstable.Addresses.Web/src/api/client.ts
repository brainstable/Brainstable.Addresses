import type {
  ApiProblem,
  GarCadastralLookupResponse,
  GarDescendantCheckResponse,
  GarHasDescendantsResponse,
  GarHintsResponse,
  GarIndexChangesResponse,
  GarIndexRefreshResponse,
  GarIndexStatusResponse,
  GarItemsRequest,
  GarItemsResponse,
  GarAddressObject,
  GarMatchResponse,
  GeocodeAddressResponse,
  HealthResponse,
  MinPrecisionOption,
  NormalizeAddressResponse,
  PostalCodeLookupResponse,
  PostalReferenceStatusResponse,
  ReverseGeocodeResponse,
  RouteResponse,
  WeatherStationLookupResponse,
  WeatherStationStatusResponse,
} from './types'

const API_BASE_URL = (import.meta.env.VITE_API_BASE_URL ?? '').trim().replace(/\/+$/, '')

export class ApiError extends Error {
  readonly status: number
  readonly code: string
  readonly title: string
  readonly detail: string
  readonly problem: ApiProblem | null

  constructor(status: number, code: string, title: string, detail: string, problem: ApiProblem | null) {
    super(detail)
    this.name = 'ApiError'
    this.status = status
    this.code = code
    this.title = title
    this.detail = detail
    this.problem = problem
  }
}

export function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value)
}

export function isAbortError(error: unknown): boolean {
  return (
    typeof error === 'object' &&
    error !== null &&
    'name' in error &&
    (error as { name?: unknown }).name === 'AbortError'
  )
}

function sanitizeErrors(value: unknown): Record<string, string[]> | undefined {
  if (!isRecord(value)) {
    return undefined
  }

  const result: Record<string, string[]> = {}
  for (const [field, messages] of Object.entries(value)) {
    if (Array.isArray(messages)) {
      const validMessages = messages.filter(
        (message): message is string => typeof message === 'string' && message.trim().length > 0,
      )
      if (validMessages.length > 0) {
        result[field] = validMessages
      }
    }
  }

  return Object.keys(result).length > 0 ? result : undefined
}

function createProblemError(status: number, payload: unknown): ApiError {
  const record = isRecord(payload) ? payload : {}
  const code = typeof record.code === 'string' && record.code ? record.code : `HTTP_${status}`
  const title = typeof record.title === 'string' && record.title ? record.title : `Ошибка API (${status})`
  const detail =
    typeof record.detail === 'string' && record.detail
      ? record.detail
      : 'Сервер не смог обработать запрос. Попробуйте ещё раз.'

  const problem: ApiProblem = {
    title,
    detail,
    status,
    code,
    instance: typeof record.instance === 'string' ? record.instance : undefined,
    traceId: typeof record.traceId === 'string' ? record.traceId : undefined,
    retryAfterSeconds:
      typeof record.retryAfterSeconds === 'number' ? record.retryAfterSeconds : undefined,
    errors: sanitizeErrors(record.errors),
  }

  return new ApiError(status, code, title, detail, problem)
}

interface RequestOptions {
  method?: 'GET' | 'POST'
  body?: unknown
  signal?: AbortSignal
}

async function request<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const { method = 'GET', body, signal } = options
  let response: Response

  try {
    response = await fetch(`${API_BASE_URL}${path}`, {
      method,
      signal,
      headers: {
        Accept: 'application/json',
        ...(body !== undefined ? { 'Content-Type': 'application/json' } : {}),
      },
      body: body !== undefined ? JSON.stringify(body) : undefined,
    })
  } catch (error) {
    if (isAbortError(error)) {
      throw error
    }

    throw new ApiError(
      0,
      'NETWORK_ERROR',
      'Нет связи с API',
      'Не удалось подключиться к серверу. Проверьте, что API запущен и доступен.',
      null,
    )
  }

  let payload: unknown = null
  const text = await response.text()
  if (text.length > 0) {
    try {
      payload = JSON.parse(text) as unknown
    } catch {
      payload = null
    }
  }

  if (!response.ok) {
    throw createProblemError(response.status, payload)
  }

  if (payload === null) {
    throw new ApiError(
      response.status,
      'INVALID_RESPONSE',
      'Некорректный ответ API',
      'Сервер вернул пустой или нечитаемый ответ. Попробуйте ещё раз.',
      null,
    )
  }

  return payload as T
}

export const apiClient = {
  normalize(address: string, signal?: AbortSignal): Promise<NormalizeAddressResponse> {
    return request<NormalizeAddressResponse>('/api/v1/addresses/normalize', {
      method: 'POST',
      body: { address },
      signal,
    })
  },

  geocode(
    address: string,
    minPrecision: MinPrecisionOption,
    signal?: AbortSignal,
  ): Promise<GeocodeAddressResponse> {
    return request<GeocodeAddressResponse>('/api/v1/addresses/geocode', {
      method: 'POST',
      body: minPrecision ? { address, minPrecision } : { address },
      signal,
    })
  },

  reverseGeocode(
    latitude: number,
    longitude: number,
    signal?: AbortSignal,
  ): Promise<ReverseGeocodeResponse> {
    const search = new URLSearchParams({
      latitude: String(latitude),
      longitude: String(longitude),
    }).toString()
    return request<ReverseGeocodeResponse>(`/api/v1/addresses/reverse?${search}`, { signal })
  },

  buildRoute(
    fromLatitude: number,
    fromLongitude: number,
    toLatitude: number,
    toLongitude: number,
    signal?: AbortSignal,
  ): Promise<RouteResponse> {
    const search = new URLSearchParams({
      fromLatitude: String(fromLatitude),
      fromLongitude: String(fromLongitude),
      toLatitude: String(toLatitude),
      toLongitude: String(toLongitude),
    }).toString()
    return request<RouteResponse>(`/api/v1/routes?${search}`, { signal })
  },

  getWeatherStation(
    wmoId: string,
    signal?: AbortSignal,
  ): Promise<WeatherStationLookupResponse> {
    return request<WeatherStationLookupResponse>(
      `/api/v1/weather-stations/${encodeURIComponent(wmoId)}`,
      { signal },
    )
  },

  getWeatherStationStatus(signal?: AbortSignal): Promise<WeatherStationStatusResponse> {
    return request<WeatherStationStatusResponse>(
      '/api/v1/weather-stations/status',
      { signal },
    )
  },

  matchGar(address: string, signal?: AbortSignal): Promise<GarMatchResponse> {
    return request<GarMatchResponse>('/api/v1/addresses/gar/match', {
      method: 'POST',
      body: { address },
      signal,
    })
  },

  getGarHints(query: string, signal?: AbortSignal): Promise<GarHintsResponse> {
    const search = new URLSearchParams({ query }).toString()
    return request<GarHintsResponse>(`/api/v1/gar/hints?${search}`, { signal })
  },

  getGarItems(requestBody: GarItemsRequest, signal?: AbortSignal): Promise<GarItemsResponse> {
    return request<GarItemsResponse>('/api/v1/gar/items', {
      method: 'POST',
      body: requestBody,
      signal,
    })
  },

  getGarByCadastralNumber(
    cadastralNumber: string,
    signal?: AbortSignal,
  ): Promise<GarCadastralLookupResponse> {
    const search = new URLSearchParams({ cadastralNumber }).toString()
    return request<GarCadastralLookupResponse>(
      `/api/v1/gar/objects/by-cadastral-number?${search}`,
      { signal },
    )
  },

  isGarDescendant(
    ancestorId: number,
    descendantId: number,
    signal?: AbortSignal,
  ): Promise<GarDescendantCheckResponse> {
    const search = new URLSearchParams({
      ancestorId: String(ancestorId),
      descendantId: String(descendantId),
    }).toString()
    return request<GarDescendantCheckResponse>(`/api/v1/gar/hierarchy/is-descendant?${search}`, {
      signal,
    })
  },

  hasGarDescendants(
    parentId: number,
    upToLevel: number,
    signal?: AbortSignal,
  ): Promise<GarHasDescendantsResponse> {
    const search = new URLSearchParams({
      parentId: String(parentId),
      upToLevel: String(upToLevel),
    }).toString()
    return request<GarHasDescendantsResponse>(
      `/api/v1/gar/hierarchy/has-descendants?${search}`,
      { signal },
    )
  },

  getGarIndexStatus(signal?: AbortSignal): Promise<GarIndexStatusResponse> {
    return request<GarIndexStatusResponse>('/api/v1/gar/index/status', { signal })
  },

  getGarIndexChanges(limit = 20, signal?: AbortSignal): Promise<GarIndexChangesResponse> {
    return request<GarIndexChangesResponse>(`/api/v1/gar/index/changes?limit=${limit}`, {
      signal,
    })
  },

  refreshGarIndex(signal?: AbortSignal): Promise<GarIndexRefreshResponse> {
    return request<GarIndexRefreshResponse>('/api/v1/gar/index/refresh', {
      method: 'POST',
      signal,
    })
  },

  getGarIndexObject(objectGuid: string, signal?: AbortSignal): Promise<GarAddressObject> {
    return request<GarAddressObject>(
      `/api/v1/gar/index/objects/${encodeURIComponent(objectGuid)}`,
      { signal },
    )
  },

  getPostalCode(index: string, signal?: AbortSignal): Promise<PostalCodeLookupResponse> {
    return request<PostalCodeLookupResponse>(
      `/api/v1/postal-codes/${encodeURIComponent(index)}`,
      { signal },
    )
  },

  getPostalReferenceStatus(signal?: AbortSignal): Promise<PostalReferenceStatusResponse> {
    return request<PostalReferenceStatusResponse>('/api/v1/postal-codes/status', { signal })
  },

  refreshPostalReference(signal?: AbortSignal): Promise<PostalReferenceStatusResponse> {
    return request<PostalReferenceStatusResponse>('/api/v1/postal-codes/refresh', {
      method: 'POST',
      signal,
    })
  },

  checkHealth(signal?: AbortSignal): Promise<HealthResponse> {
    return request<HealthResponse>('/health', { signal })
  },
}
