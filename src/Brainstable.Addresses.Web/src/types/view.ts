import type {
  GeocodeAddressResponse,
  NormalizeAddressResponse,
} from '../api/types'

export type ViewResult =
  | { kind: 'normalize'; response: NormalizeAddressResponse }
  | { kind: 'geocode'; response: GeocodeAddressResponse }
