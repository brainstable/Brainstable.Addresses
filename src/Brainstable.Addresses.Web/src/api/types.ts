export interface AddressComponents {
  postalCode: string | null
  country: string
  region: string | null
  district: string | null
  locality: string | null
  street: string | null
  house: string | null
  building: string | null
  apartment: string | null
  unclassified: string[]
}

export interface AddressWarning {
  code: string
  message: string
}

export interface NormalizeAddressResponse {
  originalAddress: string
  normalizedAddress: string
  components: AddressComponents
  warnings: AddressWarning[]
}

export type GarMatchStatus = 'exact' | 'partial' | 'ambiguous' | 'notFound'

export type GarObjectLevel =
  | 'unknown'
  | 'region'
  | 'locality'
  | 'street'
  | 'landPlot'
  | 'house'
  | 'premises'
  | 'room'
  | 'other'

export interface GarHierarchyItem {
  objectId: number
  objectGuid: string
  objectLevelId: number
  level: GarObjectLevel
  fullName: string | null
  fullNameShort: string | null
  objectType: string | null
}

export interface GarAddressObject {
  objectId: number
  objectGuid: string
  objectLevelId: number
  level: GarObjectLevel
  isActive: boolean
  regionCode: number | null
  fullName: string | null
  path: string | null
  postalCode: string | null
  okato: string | null
  oktmo: string | null
  kladrCode: string | null
  cadastralNumber: string | null
  hierarchy: GarHierarchyItem[]
}

export interface GarMatchCandidate {
  object: GarAddressObject
  confidence: number
}

export interface GarMatchResult {
  status: GarMatchStatus
  level: GarObjectLevel
  confidence: number | null
  object: GarAddressObject | null
  candidates: GarMatchCandidate[]
}

export interface GarMatchResponse extends NormalizeAddressResponse {
  gar: GarMatchResult
}

export type GeocodePrecision =
  | 'unknown'
  | 'country'
  | 'region'
  | 'district'
  | 'locality'
  | 'street'
  | 'house'

export interface Coordinates {
  latitude: number
  longitude: number
}

export interface GeocodeAddressResponse extends NormalizeAddressResponse {
  coordinates: Coordinates
  precision: GeocodePrecision
  provider: string
  providerPlaceId: string
  matchedAddress: string
}

export interface ApiProblem {
  title?: string
  status?: number
  detail?: string
  instance?: string
  code?: string
  traceId?: string
  errors?: Record<string, string[]>
  retryAfterSeconds?: number
}

export interface HealthResponse {
  status: string
  timestamp: string
}

export type RequestAction = 'normalize' | 'geocode' | 'gar'
export type MinPrecisionOption = '' | 'locality' | 'street' | 'house'
