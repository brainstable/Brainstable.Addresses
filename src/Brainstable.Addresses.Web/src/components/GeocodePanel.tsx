import { ExternalLink, Info } from 'lucide-react'
import type { GeocodeAddressResponse } from '../api/types'
import {
  buildOsmUrl,
  formatCoordinate,
  formatCoordinates,
  PRECISION_HINTS,
  PRECISION_LABELS,
} from '../utils/labels'
import { AddressMap } from './AddressMap'
import { CopyButton } from './CopyButton'

interface GeocodePanelProps {
  result: GeocodeAddressResponse
}

export function GeocodePanel({ result }: GeocodePanelProps) {
  const { latitude, longitude } = result.coordinates
  const precisionHint = PRECISION_HINTS[result.precision]

  return (
    <aside className="card map-card" aria-labelledby="map-heading">
      <header className="map-card__header">
        <div>
          <p className="section-eyebrow">
            <span className="eyebrow-index">02</span>
            Координаты
          </p>
          <h2 id="map-heading">Точка на карте</h2>
        </div>
        <span
          className="precision-badge"
          data-precision={result.precision}
          title={precisionHint}
        >
          {PRECISION_LABELS[result.precision]}
        </span>
      </header>

      <div className="map-frame">
        <AddressMap
          coordinates={result.coordinates}
          label={result.normalizedAddress}
          precision={result.precision}
        />
      </div>

      <div className="coords-grid">
        <div className="coord-tile">
          <span className="coord-label">Широта</span>
          <span className="coord-value">
            {formatCoordinate(latitude)}
            <small>°</small>
          </span>
        </div>
        <div className="coord-tile">
          <span className="coord-label">Долгота</span>
          <span className="coord-value">
            {formatCoordinate(longitude)}
            <small>°</small>
          </span>
        </div>
        <CopyButton
          text={formatCoordinates(latitude, longitude)}
          label="Копировать"
          ariaLabel="Копировать координаты"
          className="coord-copy"
        />
      </div>

      <p className="precision-hint">
        <Info size={15} aria-hidden="true" />
        <span>{precisionHint}</span>
      </p>

      <div className="provider-block">
        <div className="provider-line">
          <span>Источник: Nominatim</span>
          <span aria-hidden="true">·</span>
          <span>ID {result.providerPlaceId}</span>
          <a
            href={buildOsmUrl(latitude, longitude)}
            target="_blank"
            rel="noopener noreferrer"
          >
            Открыть в OpenStreetMap
            <ExternalLink size={13} aria-hidden="true" />
          </a>
        </div>
        <p className="matched-address">
          <span>Адрес в OpenStreetMap</span>
          {result.matchedAddress}
        </p>
      </div>
    </aside>
  )
}
