import { useEffect, useRef } from 'react'
import { Icon, Map, Marker, TileLayer, type MapEvent } from 'sweety-map'
import type { Coordinates, GeocodePrecision } from '../api/types'
import { formatCoordinates } from '../utils/labels'

interface AddressMapProps {
  coordinates: Coordinates | null
  label: string
  precision: GeocodePrecision
  zoom?: number
  ariaLabel?: string
  onPick?: (coordinates: Coordinates) => void
  /** Не менять масштаб при обновлении точки: клик и перетаскивание только двигают маркер. */
  preserveZoomOnChange?: boolean
}

const TILE_URL =
  import.meta.env.VITE_MAP_TILE_URL || 'https://tile.openstreetmap.org/{z}/{x}/{y}.png'

const TILE_ATTRIBUTION =
  '<a href="https://www.openstreetmap.org/copyright" target="_blank" rel="noopener noreferrer">OpenStreetMap</a>'

const TILE_ATTRIBUTION_NAME = 'OpenStreetMap'

const SWEETY_PREFIX =
  '<a href="https://github.com/brainstable/Sweety" target="_blank" rel="noopener noreferrer">Sweety</a>'

const PIN_SVG =
  '<svg xmlns="http://www.w3.org/2000/svg" width="42" height="52" viewBox="0 0 42 52">' +
  '<path d="M21 2C10.5 2 2 10.4 2 20.8 2 34.2 21 50 21 50s19-15.8 19-29.2C40 10.4 31.5 2 21 2Z" ' +
  'fill="#0f6b55" stroke="#fffdf8" stroke-width="3"/>' +
  '<circle cx="21" cy="20" r="7" fill="#fffdf8"/>' +
  '<circle cx="21" cy="20" r="2.6" fill="#e7a04d"/></svg>'

const PIN_ICON_URL = `data:image/svg+xml;charset=UTF-8,${encodeURIComponent(PIN_SVG)}`

const ZOOM_BY_PRECISION: Record<GeocodePrecision, number> = {
  unknown: 13,
  country: 5,
  region: 8,
  district: 11,
  locality: 13,
  street: 15,
  house: 17,
}

/**
 * Интерактивная карта на Sweety (Brainstable).
 * Sweety подключён через Vite-alias к исходникам git-сабмодуля `vendor/sweety`.
 */
export function AddressMap({
  coordinates,
  label,
  precision,
  zoom,
  ariaLabel,
  onPick,
  preserveZoomOnChange = false,
}: AddressMapProps) {
  const containerRef = useRef<HTMLDivElement>(null)
  const mapRef = useRef<Map | null>(null)
  const markerRef = useRef<Marker | null>(null)
  const onPickRef = useRef(onPick)
  const pickedOnMapRef = useRef(false)
  const pickable = Boolean(onPick)
  const latitude = coordinates?.latitude
  const longitude = coordinates?.longitude
  const initialCenterRef = useRef<[number, number]>(
    coordinates
      ? [coordinates.latitude, coordinates.longitude]
      : [55.7583389, 37.6110096],
  )
  const initialZoomRef = useRef(zoom ?? ZOOM_BY_PRECISION[precision])

  useEffect(() => {
    onPickRef.current = onPick
  }, [onPick])

  useEffect(() => {
    const container = containerRef.current
    if (!container) {
      return
    }

    const map = new Map(container, {
      center: initialCenterRef.current,
      zoom: initialZoomRef.current,
      minZoom: 3,
      maxZoom: 19,
      zoomControl: true,
      attributionControl: true,
      attributionPrefix: SWEETY_PREFIX,
      scrollWheelZoom: false,
    })

  new TileLayer(TILE_URL, {
    attribution: TILE_ATTRIBUTION,
    attributionName: TILE_ATTRIBUTION_NAME,
    maxZoom: 19,
    }).addTo(map)

    const handleMapClick = (event: MapEvent) => {
      const pick = onPickRef.current
      if (!pick) {
        return
      }

      pickedOnMapRef.current = true
      pick({
        latitude: normalizeCoordinate(event.latlng.lat),
        longitude: normalizeCoordinate(event.latlng.lng),
      })
    }
    map.on('click', handleMapClick)
    mapRef.current = map

    return () => {
      markerRef.current = null
      mapRef.current = null
      map.off('click', handleMapClick)
      map.remove()
    }
  }, [])

  useEffect(() => {
    const map = mapRef.current
    if (!map) {
      return
    }

    const zoomLevel = zoom ?? ZOOM_BY_PRECISION[precision]

    markerRef.current?.remove()
    markerRef.current = null
    if (latitude === undefined || longitude === undefined) {
      map.invalidateSize()
      return
    }

    const position: [number, number] = [latitude, longitude]
    const pickedOnMap = pickedOnMapRef.current
    pickedOnMapRef.current = false
    if (preserveZoomOnChange) {
      if (!pickedOnMap) {
        map.setView(position, map.getZoom(), { animate: false })
      }
    } else {
      map.setView(position, zoomLevel, { animate: false })
    }

    const icon = new Icon({
      iconUrl: PIN_ICON_URL,
      iconSize: [42, 52],
      iconAnchor: [21, 50],
      popupAnchor: [0, -46],
    })

    const marker = new Marker(position, {
      icon,
      title: label,
      alt: `Найденный адрес: ${label}`,
      riseOnHover: true,
      draggable: pickable,
    }).addTo(map)
    if (pickable) {
      marker.on('dragend', (event) => {
        const pick = onPickRef.current
        if (pick) {
          pickedOnMapRef.current = true
          pick({
            latitude: normalizeCoordinate(event.latlng.lat),
            longitude: normalizeCoordinate(event.latlng.lng),
          })
        }
      })
    }

    const popup = document.createElement('div')
    popup.className = 'map-popup'
    const popupLabel = document.createElement('span')
    popupLabel.className = 'map-popup__label'
    popupLabel.textContent = 'Координаты'
    const popupValue = document.createElement('strong')
    popupValue.textContent = formatCoordinates(latitude, longitude)
    popup.append(popupLabel, popupValue)

    marker.bindPopup(popup, {
      closeButton: false,
      autoPan: false,
      offset: [0, -2],
    })
    marker.openPopup()
    markerRef.current = marker
    map.invalidateSize()
  }, [
    latitude,
    longitude,
    label,
    precision,
    zoom,
    pickable,
    preserveZoomOnChange,
  ])

  return (
    <div
      ref={containerRef}
      className="address-map"
      role="region"
      aria-label={ariaLabel ?? `Карта с найденным адресом: ${label}`}
    />
  )
}

function normalizeCoordinate(value: number): number {
  return Number(value.toFixed(6))
}
