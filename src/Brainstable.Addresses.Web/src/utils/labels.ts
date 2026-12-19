import type {
  AddressComponents,
  GeocodeAddressResponse,
  GeocodePrecision,
  MinPrecisionOption,
} from '../api/types'

export const PRECISION_LABELS: Record<GeocodePrecision, string> = {
  unknown: 'Неизвестно',
  country: 'Страна',
  region: 'Регион',
  district: 'Район',
  locality: 'Населённый пункт',
  street: 'Улица',
  house: 'Дом',
}

export const PRECISION_HINTS: Record<GeocodePrecision, string> = {
  unknown: 'Точность сопоставления не определена.',
  country: 'Найдена только страна.',
  region: 'Найден регион.',
  district: 'Найден район или городской округ.',
  locality: 'Найден населённый пункт, без улицы и дома.',
  street: 'Найдена улица; конкретный дом не сопоставлен.',
  house: 'Найден дом с совпавшим номером.',
}

export const PRECISION_OPTIONS: { value: MinPrecisionOption; label: string }[] = [
  { value: '', label: 'Любая точность' },
  { value: 'locality', label: 'Не ниже населённого пункта' },
  { value: 'street', label: 'Не ниже улицы' },
  { value: 'house', label: 'Только дом' },
]

export const COMPONENT_FIELDS: { key: keyof AddressComponents; label: string }[] = [
  { key: 'postalCode', label: 'Индекс' },
  { key: 'country', label: 'Страна' },
  { key: 'region', label: 'Регион' },
  { key: 'district', label: 'Район' },
  { key: 'locality', label: 'Населённый пункт' },
  { key: 'street', label: 'Улица' },
  { key: 'house', label: 'Дом' },
  { key: 'building', label: 'Корпус / строение' },
  { key: 'apartment', label: 'Квартира / офис' },
]

export function getFilledComponents(
  components: AddressComponents,
): { key: string; label: string; value: string }[] {
  const result: { key: string; label: string; value: string }[] = []
  for (const field of COMPONENT_FIELDS) {
    const value = components[field.key]
    if (typeof value === 'string' && value.trim().length > 0) {
      result.push({ key: field.key, label: field.label, value })
    }
  }
  return result
}

export function formatCoordinate(value: number): string {
  return value.toFixed(6)
}

export function formatCoordinates(latitude: number, longitude: number): string {
  return `${formatCoordinate(latitude)}, ${formatCoordinate(longitude)}`
}

export function buildOsmUrl(latitude: number, longitude: number, zoom = 17): string {
  return `https://www.openstreetmap.org/?mlat=${latitude}&mlon=${longitude}#map=${zoom}/${latitude}/${longitude}`
}

export function isGeocodeResponse(
  response: GeocodeAddressResponse | { normalizedAddress: string },
): response is GeocodeAddressResponse {
  return 'coordinates' in response
}

const timeFormatter = new Intl.DateTimeFormat('ru-RU', {
  hour: '2-digit',
  minute: '2-digit',
})

const dateTimeFormatter = new Intl.DateTimeFormat('ru-RU', {
  day: 'numeric',
  month: 'short',
  hour: '2-digit',
  minute: '2-digit',
})

export function formatHistoryTime(iso: string, now: Date = new Date()): string {
  const date = new Date(iso)
  if (Number.isNaN(date.getTime())) {
    return ''
  }

  const sameDay =
    date.getFullYear() === now.getFullYear() &&
    date.getMonth() === now.getMonth() &&
    date.getDate() === now.getDate()

  return sameDay ? timeFormatter.format(date) : dateTimeFormatter.format(date)
}
