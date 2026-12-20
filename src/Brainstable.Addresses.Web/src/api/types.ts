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

export interface GarHistoricalName {
  name: string | null
  shortType: string | null
}

export interface GarFederalDistrict {
  id: number | null
  fullName: string | null
  shortName: string | null
  centerId: number | null
}

export interface GarObjectRef {
  objectId: number
  objectGuid: string
}

export interface GarAddressDetails {
  postalCode: string | null
  ifnsUl: string | null
  ifnsFl: string | null
  ifnsTul: string | null
  ifnsTfl: string | null
  okato: string | null
  oktmo: string | null
  kladrCode: string | null
  cadastralNumber: string | null
  apartBuilding: string | null
  removeCadastr: string | null
  oktmoBudget: string | null
  isAdmCapital: string | null
  isMunCapital: string | null
}

export interface GarHierarchyItem {
  objectId: number
  objectGuid: string
  objectLevelId: number
  level: GarObjectLevel
  fullName: string | null
  fullNameShort: string | null
  objectType: string | null
  name: string | null
  typeName: string | null
  typeShortName: string | null
  number: string | null
  kladrCode: string | null
  hierarchyPlace: number | null
  histNames: GarHistoricalName[]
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
  addressType: number | null
  operationTypeId: number | null
  hierarchyPlace: number | null
  federalDistrict: GarFederalDistrict | null
  successorRef: GarObjectRef | null
  addressDetails: GarAddressDetails | null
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

export interface GarHint {
  objectId: number
  path: string | null
  fullName: string | null
}

export interface GarHintsResponse {
  query: string
  hints: GarHint[]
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
