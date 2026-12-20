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

export interface GarItemsRequest {
  path?: string
  namePart?: string
  addressLevel?: number
  includeDescendants?: boolean
  includeHist?: boolean
  limit?: number
}

export interface GarItemsResponse {
  items: GarAddressObject[]
  hasMore: boolean
}

export interface GarCadastralLookupResponse {
  items: GarAddressObject[]
}

export interface GarDescendantCheckResponse {
  ancestorId: number
  descendantId: number
  isDescendant: boolean
}

export interface GarHasDescendantsResponse {
  parentId: number
  upToLevel: number
  hasDescendants: boolean
}

export type GarIndexChangeType = 'discovered' | 'updated' | 'archived' | 'reactivated'

export interface GarIndexChange {
  id: number
  objectGuid: string
  objectId: number
  fullName: string | null
  changedAt: string
  changeType: GarIndexChangeType
  changedFields: string[]
  isActive: boolean
  source: string
}

export interface GarIndexChangesResponse {
  items: GarIndexChange[]
}

export interface GarIndexStatusResponse {
  enabled: boolean
  indexedObjects: number
  changeCount: number
  lastRefreshAt: string | null
  lastRefreshSucceeded: boolean | null
  lastRefreshError: string | null
  refreshIntervalMinutes: number
}

export interface GarIndexRefreshResponse {
  refreshedAt: string
  checked: number
  updated: number
  archived: number
  reactivated: number
  unchanged: number
  failed: number
  error: string | null
}

export interface PostalOffice {
  index: string
  opsName: string | null
  opsType: string | null
  opsSubm: string | null
  region: string | null
  autonom: string | null
  area: string | null
  city: string | null
  city1: string | null
  actDate: string | null
  indexOld: string | null
}

export interface PostalCodeLookupResponse {
  index: string
  offices: PostalOffice[]
  referenceUpdatedAt: string | null
}

export interface PostalReferenceStatusResponse {
  enabled: boolean
  recordCount: number
  lastRefreshAt: string | null
  lastRefreshSucceeded: boolean | null
  lastRefreshError: string | null
  sourceUrl: string | null
  refreshIntervalMinutes: number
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

export interface ReverseGeocodeResponse {
  queryCoordinates: Coordinates
  coordinates: Coordinates
  precision: GeocodePrecision
  provider: string
  providerPlaceId: string
  matchedAddress: string
  normalizedAddress: string
  components: AddressComponents
  warnings: AddressWarning[]
  distanceMeters: number | null
}

export interface RouteStep {
  roadName: string | null
  distanceMeters: number
  durationSeconds: number
  maneuverType: string | null
  maneuverModifier: string | null
}

export interface RouteResponse {
  profile: string
  provider: string
  from: Coordinates
  to: Coordinates
  snappedFrom: Coordinates
  snappedTo: Coordinates
  distanceMeters: number
  durationSeconds: number
  geometry: Coordinates[]
  steps: RouteStep[]
}

export interface WeatherStation {
  wmoId: string
  nameRu: string | null
  nameEn: string | null
  countryRu: string | null
  countryEn: string | null
  latitude: number
  longitude: number
  elevationMeters: number | null
  source: string | null
}

export interface WeatherStationLookupResponse {
  wmoId: string
  stations: WeatherStation[]
}

export interface WeatherStationSourceCount {
  source: string
  count: number
}

export interface WeatherStationStatusResponse {
  stationCount: number
  withRussianNameCount: number
  withEnglishNameCount: number
  withElevationCount: number
  sources: WeatherStationSourceCount[]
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
