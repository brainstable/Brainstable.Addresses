import type { AddressComponents } from '../api/types'
import { getFilledComponents } from '../utils/labels'

interface ComponentsGridProps {
  components: AddressComponents
}

export function ComponentsGrid({ components }: ComponentsGridProps) {
  const items = getFilledComponents(components)

  return (
    <>
      <dl className="components-grid">
        {items.map((item) => (
          <div className="component-item" key={item.key}>
            <dt>{item.label}</dt>
            <dd>{item.value}</dd>
          </div>
        ))}
      </dl>

      {components.unclassified.length > 0 && (
        <div className="unclassified">
          <span className="field-caption">Вне структуры адреса</span>
          <div className="unclassified__chips">
            {components.unclassified.map((value) => (
              <span className="unclassified__chip" key={value}>
                {value}
              </span>
            ))}
          </div>
        </div>
      )}
    </>
  )
}
