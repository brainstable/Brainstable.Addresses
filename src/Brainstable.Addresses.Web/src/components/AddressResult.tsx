import { Check, Landmark } from 'lucide-react'
import type { ViewResult } from '../types/view'
import { ComponentsGrid } from './ComponentsGrid'
import { CopyButton } from './CopyButton'
import { GarMatchCard } from './GarMatchCard'
import { WarningsList } from './WarningsList'

interface AddressResultProps {
  result: ViewResult
}

export function AddressResult({ result }: AddressResultProps) {
  const { response, kind } = result
  const isGeocoded = kind === 'geocode'
  const isGar = kind === 'gar'

  return (
    <article className="card result-card" aria-labelledby="result-heading">
      <header className="result-header">
        <div>
          <p className="section-eyebrow">
            <span className="eyebrow-index">01</span>
            {isGeocoded
              ? 'Адрес и координаты'
              : isGar
                ? 'Проверка по ГАР/ФИАС'
                : 'Результат нормализации'}
          </p>
          <h2 id="result-heading">
            {isGeocoded
              ? 'Адрес найден'
              : isGar
                ? 'Проверка по ГАР завершена'
                : 'Адрес приведён к стандарту'}
          </h2>
        </div>
        <span className="success-mark" data-kind={kind} aria-hidden="true">
          {isGar ? (
            <Landmark size={19} strokeWidth={2.2} />
          ) : (
            <Check size={19} strokeWidth={2.6} />
          )}
        </span>
      </header>

      <div className="normalized-block">
        <div className="normalized-head">
          <span className="field-caption">Нормализованный адрес</span>
          <CopyButton
            text={response.normalizedAddress}
            ariaLabel="Копировать нормализованный адрес"
          />
        </div>
        <p className="normalized-address">{response.normalizedAddress}</p>
        <p className="original-address">
          Исходный запрос: <span>{response.originalAddress}</span>
        </p>
      </div>

      <WarningsList warnings={response.warnings} />

      {result.kind === 'gar' && <GarMatchCard gar={result.response.gar} />}

      <section className="components-section" aria-labelledby="components-heading">
        <h3 id="components-heading">Из чего состоит адрес</h3>
        <ComponentsGrid components={response.components} />
      </section>
    </article>
  )
}
