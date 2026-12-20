import type {
  GarAddressObject,
  GarHintsResponse,
  GarMatchResponse,
  GeocodeAddressResponse,
  NormalizeAddressResponse,
  ReverseGeocodeResponse,
  RouteResponse,
  WeatherStation,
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

export const reverseFixture: ReverseGeocodeResponse = {
  queryCoordinates: {
    latitude: 55.7579,
    longitude: 37.611,
  },
  coordinates: {
    latitude: 55.7585665,
    longitude: 37.611717,
  },
  precision: 'house',
  provider: 'nominatim',
  providerPlaceId: '431431981',
  matchedAddress: 'Центральный университет, 7, Тверская улица, Москва',
  normalizedAddress: '435678, Россия, Тверской р-н, г. Москва, ул. Тверская, д. 7',
  components: {
    postalCode: '435678',
    country: 'Россия',
    region: null,
    district: 'Тверской р-н',
    locality: 'г. Москва',
    street: 'ул. Тверская',
    house: 'д. 7',
    building: null,
    apartment: null,
    unclassified: [],
  },
  warnings: [],
  distanceMeters: 87.2,
}

export const routeFixture: RouteResponse = {
  profile: 'driving',
  provider: 'osrm',
  from: { latitude: 55.7558, longitude: 37.6173 },
  to: { latitude: 55.7583389, longitude: 37.6110096 },
  snappedFrom: { latitude: 55.7558, longitude: 37.6173 },
  snappedTo: { latitude: 55.7583389, longitude: 37.6110096 },
  distanceMeters: 1782.1,
  durationSeconds: 320.7,
  geometry: [
    { latitude: 55.7558, longitude: 37.6173 },
    { latitude: 55.757, longitude: 37.614 },
    { latitude: 55.7583389, longitude: 37.6110096 },
  ],
  steps: [
    {
      roadName: 'Тверская улица',
      distanceMeters: 100,
      durationSeconds: 20,
      maneuverType: 'turn',
      maneuverModifier: 'left',
    },
    {
      roadName: 'Тверская улица',
      distanceMeters: 1682.1,
      durationSeconds: 300.7,
      maneuverType: 'arrive',
      maneuverModifier: 'right',
    },
  ],
}

export const weatherStationFixture: WeatherStation = {
  wmoId: '27612',
  nameRu: 'Москва',
  nameEn: 'Moscow',
  countryRu: 'Российская Федерация',
  countryEn: null,
  latitude: 55.83,
  longitude: 37.61,
  elevationMeters: 147,
  source: 'https://github.com/f2re/MeteoStantions',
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

const garHouseFixture: GarAddressObject = {
  objectId: 57156938,
  objectGuid: 'cb983f95-4865-4320-bba0-ab6edc396ba5',
  objectLevelId: 10,
  level: 'house',
  isActive: true,
  regionCode: 77,
  fullName: 'город Москва, улица Тверская, дом 7',
  path: '1405113.1410674.57156938',
  postalCode: '125009',
  okato: '45286585000',
  oktmo: '45382000',
  kladrCode: null,
  cadastralNumber: '77:01:0001005:1026',
  addressType: 1,
  operationTypeId: 10,
  hierarchyPlace: 8,
  federalDistrict: {
    id: 1,
    fullName: 'Центральный федеральный округ',
    shortName: 'ЦФО',
    centerId: 1405113,
  },
  successorRef: null,
  addressDetails: {
    postalCode: '125009',
    ifnsUl: '7710',
    ifnsFl: '7710',
    ifnsTul: '7710',
    ifnsTfl: '7710',
    okato: '45286585000',
    oktmo: '45382000',
    kladrCode: null,
    cadastralNumber: '77:01:0001005:1026',
    apartBuilding: null,
    removeCadastr: null,
    oktmoBudget: '45382000',
    isAdmCapital: '1',
    isMunCapital: '0',
  },
  hierarchy: [
    {
      objectId: 1405113,
      objectGuid: '0c5b2444-70a0-4932-980c-b4dc0d3f02b5',
      objectLevelId: 1,
      level: 'region',
      fullName: 'город Москва',
      fullNameShort: 'г. Москва',
      objectType: 'region',
      name: 'Москва',
      typeName: 'Город',
      typeShortName: 'г.',
      number: null,
      kladrCode: '7700000000000',
      hierarchyPlace: 1,
      histNames: [],
    },
    {
      objectId: 1410674,
      objectGuid: '0ecde158-a58f-43af-9707-aa6dd3484b56',
      objectLevelId: 8,
      level: 'street',
      fullName: 'улица Тверская',
      fullNameShort: 'ул. Тверская',
      objectType: 'address_object',
      name: 'Тверская',
      typeName: 'Улица',
      typeShortName: 'ул.',
      number: null,
      kladrCode: '77000000000287700',
      hierarchyPlace: 6,
      histNames: [
        {
          name: 'Горького',
          shortType: 'ул.',
        },
      ],
    },
    {
      objectId: 57156938,
      objectGuid: 'cb983f95-4865-4320-bba0-ab6edc396ba5',
      objectLevelId: 10,
      level: 'house',
      fullName: 'дом 7',
      fullNameShort: 'д. 7',
      objectType: 'house',
      name: null,
      typeName: 'Дом',
      typeShortName: 'д.',
      number: '7',
      kladrCode: null,
      hierarchyPlace: 8,
      histNames: [],
    },
  ],
}

export const garFixture: GarMatchResponse = {
  originalAddress: 'г Москва, ул Тверская, д 7',
  normalizedAddress: 'Россия, г. Москва, ул. Тверская, д. 7',
  components: {
    ...normalizeFixture.components,
    apartment: null,
  },
  warnings: [],
  gar: {
    status: 'exact',
    level: 'house',
    confidence: 0.95,
    object: garHouseFixture,
    candidates: [
      {
        object: garHouseFixture,
        confidence: 0.95,
      },
    ],
  },
}

export const garHintsFixture: GarHintsResponse = {
  query: 'Москва, Тверская',
  hints: [
    {
      objectId: 57156938,
      path: '1405113.1410674.57156938',
      fullName: 'г. Москва, ул. Тверская, д. 7',
    },
    {
      objectId: 57156940,
      path: '1405113.1410674.57156940',
      fullName: 'г. Москва, ул. Тверская, д. 9',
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
