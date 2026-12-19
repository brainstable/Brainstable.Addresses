import { AlertTriangle } from 'lucide-react'
import type { AddressWarning } from '../api/types'

interface WarningsListProps {
  warnings: AddressWarning[]
}

export function WarningsList({ warnings }: WarningsListProps) {
  if (warnings.length === 0) {
    return null
  }

  return (
    <section className="warnings" aria-label="Предупреждения нормализации">
      <h3 className="warnings__heading">
        <AlertTriangle size={17} aria-hidden="true" />
        На что обратить внимание
      </h3>
      <ul>
        {warnings.map((warning, index) => (
          <li key={`${warning.code}-${index}`}>
            <p>{warning.message}</p>
            <code>{warning.code}</code>
          </li>
        ))}
      </ul>
    </section>
  )
}
