import type {
  GeocodeAddressResponse,
  NormalizeAddressResponse,
} from '../api/types'

export const normalizeFixture: NormalizeAddressResponse = {
  originalAddress: 'г Москва, ул Тверская, д 7, кв 12',
  normalizedAddress: 'Россия, г. Москва, ул. Тверская, д. 7, кв. 12',
  components: {
    postalCode: null,
    country: 'Россия',
    region: null,
    district: null,
    locality: 'г. Москва',
    street: 'ул. Тверская',
    house: 'д. 7',
    building: null,
    apartment: 'кв. 12',
    unclassified: [],
  },
  warnings: [],
}

export const geocodeFixture: GeocodeAddressResponse = {
  originalAddress: 'г Москва, ул Тверская, д 7',
  normalizedAddress: 'Россия, г. Москва, ул. Тверская, д. 7',
  components: {
    postalCode: null,
    country: 'Россия',
    region: null,
    district: null,
    locality: 'г. Москва',
    street: 'ул. Тверская',
    house: 'д. 7',
    building: null,
    apartment: null,
    unclassified: [],
  },
  warnings: [],
  coordinates: {
    latitude: 55.7583389,
    longitude: 37.6110096,
  },
  precision: 'house',
  provider: 'nominatim',
  providerPlaceId: '195632678',
  matchedAddress:
    'Центральный телеграф, 7, Тверская улица, 58, Тверской район, Москва, Центральный федеральный округ, 125009, Россия',
}

export const warningNormalizeFixture: NormalizeAddressResponse = {
  originalAddress: 'Москва, Тверская, 7',
  normalizedAddress: 'Россия, г. Москва, ул. Тверская, д. 7',
  components: {
    ...normalizeFixture.components,
    apartment: null,
  },
  warnings: [
    {
      code: 'STREET_TYPE_ASSUMED',
      message: 'Тип улицы не указан — использовано сокращение «ул.». Проверьте результат.',
    },
    {
      code: 'HOUSE_TYPE_ASSUMED',
      message: 'Тип дома не указан — использовано сокращение «д.». Проверьте результат.',
    },
  ],
}

export function createMockResponse(
  status: number,
  body: unknown,
): Response {
  return {
    ok: status >= 200 && status < 300,
    status,
    text: async () => (typeof body === 'string' ? body : JSON.stringify(body)),
  } as Response
}
