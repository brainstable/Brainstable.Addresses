import { Check } from 'lucide-react'
import type { ViewResult } from '../types/view'
import { ComponentsGrid } from './ComponentsGrid'
import { CopyButton } from './CopyButton'
import { WarningsList } from './WarningsList'

interface AddressResultProps {
  result: ViewResult
}

export function AddressResult({ result }: AddressResultProps) {
  const { response, kind } = result
  const isGeocoded = kind === 'geocode'

  return (
    <article className="card result-card" aria-labelledby="result-heading">
      <header className="result-header">
        <div>
          <p className="section-eyebrow">
            <span className="eyebrow-index">01</span>
            {isGeocoded ? 'Адрес и координаты' : 'Результат нормализации'}
          </p>
          <h2 id="result-heading">
            {isGeocoded ? 'Адрес найден' : 'Адрес приведён к стандарту'}
          </h2>
        </div>
        <span className="success-mark" aria-hidden="true">
          <Check size={19} strokeWidth={2.6} />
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

      <section className="components-section" aria-labelledby="components-heading">
        <h3 id="components-heading">Из чего состоит адрес</h3>
        <ComponentsGrid components={response.components} />
      </section>
    </article>
  )
}
