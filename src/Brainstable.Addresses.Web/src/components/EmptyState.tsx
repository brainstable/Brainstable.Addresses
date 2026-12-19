import { Check, MapPinned } from 'lucide-react'

const POINTS = [
  'Индекс, регион, улица, дом и квартира',
  'Предупреждения о неоднозначной записи',
  'Координаты и точность — вплоть до дома',
]

export function EmptyState() {
  return (
    <section className="card empty-card" aria-labelledby="empty-heading">
      <div className="empty-illustration" aria-hidden="true">
        <span className="empty-illustration__ring" />
        <MapPinned size={36} strokeWidth={1.8} />
        <span className="floating-chip floating-chip--one">55.75° N</span>
        <span className="floating-chip floating-chip--two">37.61° E</span>
      </div>

      <p className="section-eyebrow">Здесь появится результат</p>
      <h2 id="empty-heading">Разберём адрес по составляющим</h2>
      <p className="empty-lead">
        Введите адрес и выберите действие. Нормализация покажет структуру и предупреждения,
        геокодирование добавит координаты и точку на карте.
      </p>

      <ul className="empty-points">
        {POINTS.map((point) => (
          <li key={point}>
            <span className="empty-points__mark" aria-hidden="true">
              <Check size={13} strokeWidth={2.8} />
            </span>
            {point}
          </li>
        ))}
      </ul>
    </section>
  )
}
