import { useEffect, useRef } from 'react'
import { Bounds, Icon, Map, Marker, Polyline, TileLayer, type MapEvent } from 'sweety-map'
import type { Coordinates, RouteResponse } from '../api/types'
import { formatCoordinates } from '../utils/labels'

interface RouteMapProps {
  /** Найденный маршрут; точки А и Б показываются и без него. */
  route: RouteResponse | null
  /** Введённые координаты точки А. */
  pointA?: Coordinates | null
  /** Введённые координаты точки Б. */
  pointB?: Coordinates | null
  /** Клик по карте: родитель решает, в какую точку — А или Б — подставить координаты. */
  onMapClick?: (coordinates: Coordinates) => void
}

const TILE_URL =
  import.meta.env.VITE_MAP_TILE_URL || 'https://tile.openstreetmap.org/{z}/{x}/{y}.png'

const TILE_ATTRIBUTION =
  '<a href="https://www.openstreetmap.org/copyright" target="_blank" rel="noopener noreferrer">OpenStreetMap</a>'

const TILE_ATTRIBUTION_NAME = 'OpenStreetMap'

const SWEETY_PREFIX =
  '<a href="https://github.com/brainstable/Sweety" target="_blank" rel="noopener noreferrer">Sweety</a>'

const DEFAULT_CENTER: Coordinates = { latitude: 55.7558, longitude: 37.6173 }

function createLetterMarkerUrl(letter: string, color: string): string {
  const svg =
    '<svg xmlns="http://www.w3.org/2000/svg" width="36" height="36" viewBox="0 0 36 36">' +
    `<circle cx="18" cy="18" r="15.5" fill="${color}" stroke="#fffdf8" stroke-width="3"/>` +
    '<text x="18" y="24" text-anchor="middle" font-family="Arial, Helvetica, sans-serif" ' +
    `font-size="17" font-weight="700" fill="#fffdf8">${letter}</text>` +
    '</svg>'
  return `data:image/svg+xml;charset=UTF-8,${encodeURIComponent(svg)}`
}

const MARKER_A_URL = createLetterMarkerUrl('А', '#7c3aed')
const MARKER_B_URL = createLetterMarkerUrl('Б', '#d6336c')

/** Карта маршрута: точки А и Б, линия OSRM и автоматическая подгонка масштаба. */
export function RouteMap({
  route,
  pointA = null,
  pointB = null,
  onMapClick,
}: RouteMapProps) {
  const containerRef = useRef<HTMLDivElement>(null)
  const mapRef = useRef<Map | null>(null)
  const lineRef = useRef<Polyline | null>(null)
  const markersRef = useRef<Marker[]>([])
  const onMapClickRef = useRef(onMapClick)

  useEffect(() => {
    onMapClickRef.current = onMapClick
  }, [onMapClick])

  useEffect(() => {
    const container = containerRef.current
    if (!container) {
      return
    }

    const initialCenter = route?.snappedFrom ?? pointA ?? pointB ?? DEFAULT_CENTER
    const map = new Map(container, {
      center: [initialCenter.latitude, initialCenter.longitude],
      zoom: route ? 13 : 12,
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
      const pick = onMapClickRef.current
      if (!pick) {
        return
      }

      pick({
        latitude: Number(event.latlng.lat.toFixed(6)),
        longitude: Number(event.latlng.lng.toFixed(6)),
      })
    }
    map.on('click', handleMapClick)
    mapRef.current = map

    return () => {
      lineRef.current = null
      markersRef.current = []
      mapRef.current = null
      map.off('click', handleMapClick)
      map.remove()
    }
    // Карта создаётся один раз; маршрут и маркеры обновляются отдельным эффектом.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [])

  useEffect(() => {
    const map = mapRef.current
    if (!map) {
      return
    }

    lineRef.current?.remove()
    lineRef.current = null
    for (const marker of markersRef.current) {
      marker.remove()
    }
    markersRef.current = []

    if (route && route.geometry.length > 0) {
      const line = new Polyline(
        route.geometry.map((point) => [point.latitude, point.longitude]),
        {
          color: '#6d28d9',
          weight: 6,
          opacity: 0.9,
          lineCap: 'round',
          lineJoin: 'round',
          className: 'route-line',
          interactive: false,
        },
      ).addTo(map)
      lineRef.current = line
    }

    const routePointA: Coordinates | null = route
      ? { latitude: route.snappedFrom.latitude, longitude: route.snappedFrom.longitude }
      : pointA
    const routePointB: Coordinates | null = route
      ? { latitude: route.snappedTo.latitude, longitude: route.snappedTo.longitude }
      : pointB

    const addPointMarker = (
      label: 'А' | 'Б',
      coordinates: Coordinates | null,
      iconUrl: string,
      zIndexOffset: number,
    ) => {
      if (!coordinates) {
        return
      }

      const marker = new Marker([coordinates.latitude, coordinates.longitude], {
        icon: new Icon({
          iconUrl,
          iconSize: [36, 36],
          iconAnchor: [18, 18],
          popupAnchor: [0, -18],
        }),
        title: `Точка ${label}`,
        alt: `Точка ${label}`,
        riseOnHover: true,
        zIndexOffset,
      }).addTo(map)
      marker.bindPopup(
        buildPopup(`Точка ${label}`, coordinates.latitude, coordinates.longitude),
        { closeButton: false, autoPan: false, offset: [0, -2] },
      )
      markersRef.current.push(marker)
    }

    addPointMarker('А', routePointA, MARKER_A_URL, 200)
    addPointMarker('Б', routePointB, MARKER_B_URL, 100)

    if (route) {
      fitRoute(map, route)
    } else if (routePointA && routePointB) {
      const bounds = new Bounds()
      bounds.extend([routePointA.latitude, routePointA.longitude])
      bounds.extend([routePointB.latitude, routePointB.longitude])
      map.fitBounds(bounds, {
        padding: [36, 36],
        maxZoom: 13,
        animate: false,
      })
    } else if (routePointA ?? routePointB) {
      const onlyPoint = (routePointA ?? routePointB)!
      map.setView([onlyPoint.latitude, onlyPoint.longitude], 12, { animate: false })
    }
    map.invalidateSize()
  }, [route, pointA, pointB])

  const displayFrom = route?.from ?? pointA
  const displayTo = route?.to ?? pointB
  const ariaLabel =
    displayFrom && displayTo
      ? 'Карта маршрута от ' +
        formatCoordinates(displayFrom.latitude, displayFrom.longitude) +
        ' до ' +
        formatCoordinates(displayTo.latitude, displayTo.longitude)
      : 'Карта маршрута по дорогам'

  return (
    <div
      ref={containerRef}
      className="address-map route-map"
      role="region"
      aria-label={ariaLabel}
    />
  )
}

function fitRoute(map: Map, route: RouteResponse): void {
  const bounds = new Bounds()
  for (const point of route.geometry) {
    bounds.extend([point.latitude, point.longitude])
  }
  bounds.extend([route.snappedFrom.latitude, route.snappedFrom.longitude])
  bounds.extend([route.snappedTo.latitude, route.snappedTo.longitude])
  map.fitBounds(bounds, {
    padding: [30, 30],
    maxZoom: 16,
    animate: false,
  })
}

function buildPopup(label: string, latitude: number, longitude: number): HTMLElement {
  const popup = document.createElement('div')
  popup.className = 'map-popup'
  const popupLabel = document.createElement('span')
  popupLabel.className = 'map-popup__label'
  popupLabel.textContent = label
  const popupValue = document.createElement('strong')
  popupValue.textContent = formatCoordinates(latitude, longitude)
  popup.append(popupLabel, popupValue)
  return popup
}
