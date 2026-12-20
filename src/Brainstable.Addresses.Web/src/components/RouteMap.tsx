import { useEffect, useRef } from 'react'
import { Bounds, Icon, Map, Marker, Polyline, TileLayer } from 'sweety-map'
import type { RouteResponse } from '../api/types'
import { formatCoordinates } from '../utils/labels'

interface RouteMapProps {
  route: RouteResponse
}

const TILE_URL =
  import.meta.env.VITE_MAP_TILE_URL || 'https://tile.openstreetmap.org/{z}/{x}/{y}.png'

const TILE_ATTRIBUTION =
  '&copy; <a href="https://www.openstreetmap.org/copyright" target="_blank" rel="noopener noreferrer">участники OpenStreetMap</a>'

const SWEETY_PREFIX =
  '<a href="https://github.com/brainstable/Sweety" target="_blank" rel="noopener noreferrer">Sweety</a>'

function createPinUrl(color: string): string {
  const svg =
    '<svg xmlns="http://www.w3.org/2000/svg" width="30" height="38" viewBox="0 0 30 38">' +
    `<path d="M15 2C7.3 2 1 8.1 1 15.6 1 25 15 36 15 36s14-11 14-20.4C29 8.1 22.7 2 15 2Z" fill="${color}" stroke="#fffdf8" stroke-width="2.5"/>` +
    '<circle cx="15" cy="15" r="5" fill="#fffdf8"/>' +
    '</svg>'
  return `data:image/svg+xml;charset=UTF-8,${encodeURIComponent(svg)}`
}

const START_PIN_URL = createPinUrl('#0f6b55')
const FINISH_PIN_URL = createPinUrl('#d97706')

/** Карта маршрута: линия OSRM, маркеры старта и финиша, автоматическая подгонка масштаба. */
export function RouteMap({ route }: RouteMapProps) {
  const containerRef = useRef<HTMLDivElement>(null)
  const mapRef = useRef<Map | null>(null)
  const lineRef = useRef<Polyline | null>(null)
  const markersRef = useRef<Marker[]>([])

  useEffect(() => {
    const container = containerRef.current
    if (!container) {
      return
    }

    const map = new Map(container, {
      center: [route.snappedFrom.latitude, route.snappedFrom.longitude],
      zoom: 13,
      minZoom: 3,
      maxZoom: 19,
      zoomControl: true,
      attributionControl: true,
      attributionPrefix: SWEETY_PREFIX,
      scrollWheelZoom: false,
    })
    new TileLayer(TILE_URL, {
      attribution: TILE_ATTRIBUTION,
      maxZoom: 19,
    }).addTo(map)
    mapRef.current = map

    return () => {
      lineRef.current = null
      markersRef.current = []
      mapRef.current = null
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
    for (const marker of markersRef.current) {
      marker.remove()
    }
    markersRef.current = []

    const geometry = route.geometry
    if (geometry.length === 0) {
      return
    }

    const positions: [number, number][] = geometry.map((point) => [
      point.latitude,
      point.longitude,
    ])
    const line = new Polyline(positions, {
      color: '#0f6b55',
      weight: 6,
      opacity: 0.9,
      lineCap: 'round',
      lineJoin: 'round',
      className: 'route-line',
      interactive: false,
    }).addTo(map)
    lineRef.current = line

    const start = new Marker(
      [route.snappedFrom.latitude, route.snappedFrom.longitude],
      {
        icon: new Icon({
          iconUrl: START_PIN_URL,
          iconSize: [30, 38],
          iconAnchor: [15, 36],
          popupAnchor: [0, -34],
        }),
        title: 'Старт маршрута',
        alt: 'Старт маршрута',
        riseOnHover: true,
      },
    ).addTo(map)
    start.bindPopup(
      buildPopup('Старт', route.snappedFrom.latitude, route.snappedFrom.longitude),
      { closeButton: false, autoPan: false, offset: [0, -2] },
    )

    const finish = new Marker([route.snappedTo.latitude, route.snappedTo.longitude], {
      icon: new Icon({
        iconUrl: FINISH_PIN_URL,
        iconSize: [30, 38],
        iconAnchor: [15, 36],
        popupAnchor: [0, -34],
      }),
      title: 'Финиш маршрута',
      alt: 'Финиш маршрута',
      riseOnHover: true,
    }).addTo(map)
    finish.bindPopup(
      buildPopup('Финиш', route.snappedTo.latitude, route.snappedTo.longitude),
      { closeButton: false, autoPan: false, offset: [0, -2] },
    )
    markersRef.current = [start, finish]

    const bounds = new Bounds()
    for (const point of geometry) {
      bounds.extend([point.latitude, point.longitude])
    }
    bounds.extend([route.snappedFrom.latitude, route.snappedFrom.longitude])
    bounds.extend([route.snappedTo.latitude, route.snappedTo.longitude])
    map.fitBounds(bounds, {
      padding: [30, 30],
      maxZoom: 16,
      animate: false,
    })
    map.invalidateSize()
  }, [route])

  return (
    <div
      ref={containerRef}
      className="address-map route-map"
      role="region"
      aria-label={
        'Карта маршрута от ' +
        formatCoordinates(route.from.latitude, route.from.longitude) +
        ' до ' +
        formatCoordinates(route.to.latitude, route.to.longitude)
      }
    />
  )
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
