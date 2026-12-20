declare module 'sweety-map' {
  export type LatLngTuple = [number, number]
  export type LatLngLike = LatLngTuple | { lat: number; lng: number }

  export interface LatLng {
    lat: number
    lng: number
    clone(): LatLng
  }

  export interface MapEvent {
    latlng: LatLng
    originalEvent?: Event
  }

  export class Bounds {
    constructor(corner1?: LatLngLike | [LatLngLike, LatLngLike], corner2?: LatLngLike)
    extend(object: LatLngLike | Bounds): this
    isValid(): boolean
  }

  export interface MapOptions {
    center?: LatLngLike
    zoom?: number
    minZoom?: number
    maxZoom?: number
    zoomControl?: boolean
    attributionControl?: boolean
    attributionPrefix?: string | false
    dragging?: boolean
    scrollWheelZoom?: boolean
    doubleClickZoom?: boolean
    touchZoom?: boolean
    trackResize?: boolean
  }

  export class Map {
    constructor(container: string | HTMLElement, options?: MapOptions)
    setView(center: LatLngLike, zoom?: number, options?: { animate?: boolean }): this
    flyTo(center: LatLngLike, zoom?: number, options?: { duration?: number }): this
    invalidateSize(options?: { animate?: boolean; pan?: boolean }): this
    remove(): this
    getZoom(): number
    getContainer(): HTMLElement
    on(type: 'click' | 'move' | 'moveend' | 'zoom' | 'zoomend', handler: (event: MapEvent) => void): this
    off(type: 'click' | 'move' | 'moveend' | 'zoom' | 'zoomend', handler: (event: MapEvent) => void): this
    fitBounds(
      bounds: Bounds | [LatLngLike, LatLngLike],
      options?: { padding?: number | [number, number]; maxZoom?: number; animate?: boolean },
    ): this
  }

export interface TileLayerOptions {
  attribution?: string | null
  attributionName?: string | null
  subdomains?: string | string[]
    minZoom?: number
    maxZoom?: number
    maxNativeZoom?: number
    detectRetina?: boolean
    crossOrigin?: boolean | string
    updateWhenIdle?: boolean
    keepBuffer?: number
    maxRetries?: number
  }

  export class TileLayer {
    constructor(urlTemplate: string, options?: TileLayerOptions)
    addTo(map: Map): this
    remove(): this
  }

  export interface IconOptions {
    iconUrl?: string | null
    iconSize?: [number, number]
    iconAnchor?: [number, number]
    popupAnchor?: [number, number]
    shadowUrl?: string | null
    className?: string
  }

  export class Icon {
    constructor(options?: IconOptions)
  }

  export interface DivIconOptions extends IconOptions {
    html?: string | HTMLElement
    bgPos?: [number, number]
  }

  export class DivIcon {
    constructor(options?: DivIconOptions)
  }

  export interface MarkerOptions {
    icon?: Icon | DivIcon
    draggable?: boolean
    keyboard?: boolean
    title?: string
    alt?: string
    zIndexOffset?: number
    opacity?: number
    riseOnHover?: boolean
    interactive?: boolean
  }

  export interface PopupOptions {
    closeButton?: boolean
    autoPan?: boolean
    offset?: [number, number]
    maxWidth?: number
    minWidth?: number
    className?: string
    autoClose?: boolean
    closeOnEscapeKey?: boolean
    interactive?: boolean
  }

  export class Marker {
    constructor(latlng: LatLngLike, options?: MarkerOptions)
    addTo(map: Map): this
    remove(): this
    setLatLng(latlng: LatLngLike): this
    bindPopup(content: string | HTMLElement, options?: PopupOptions): this
    openPopup(latlng?: LatLngLike): this
    closePopup(): this
    getElement(): HTMLElement | null
    getLatLng(): LatLng
    setDraggable(draggable: boolean): this
    on(type: 'dragstart' | 'drag' | 'dragend', handler: (event: MapEvent) => void): this
    off(type: 'dragstart' | 'drag' | 'dragend', handler: (event: MapEvent) => void): this
  }

  export interface PolylineOptions {
    color?: string
    weight?: number
    opacity?: number
    lineCap?: string
    lineJoin?: string
    dashArray?: string | null
    className?: string
    interactive?: boolean
  }

  export class Polyline {
    constructor(latlngs: LatLngLike[], options?: PolylineOptions)
    addTo(map: Map): this
    remove(): this
    setLatLngs(latlngs: LatLngLike[]): this
  }

  export const version: string
}
