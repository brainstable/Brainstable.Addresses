import { useState } from 'react'
import {
  CircleAlert,
  CircleHelp,
  CircleX,
  Landmark,
  ShieldCheck,
} from 'lucide-react'
import type {
  GarAddressObject,
  GarMatchResult,
  GarMatchStatus,
  GarObjectLevel,
} from '../api/types'
import { CopyButton } from './CopyButton'

const STATUS_COPY: Record<
  GarMatchStatus,
  { label: string; text: string }
> = {
  exact: {
    label: 'Подтверждено в ГАР',
    text: 'Адрес найден в Государственном адресном реестре. Сверьте состав адреса и скопируйте GUID объекта.',
  },
  partial: {
    label: 'Подтверждено частично',
    text: 'В ГАР подтверждён не весь адрес: часть адреса, например корпус или помещение, не подтверждена. Сверьте иерархию и GUID.',
  },
  ambiguous: {
    label: 'Нужно выбрать объект',
    text: 'Найдено несколько подходящих объектов. Выберите тот, который совпадает с вашим адресом, и скопируйте его GUID.',
  },
  notFound: {
    label: 'В ГАР не найдено',
    text: 'Среди объектов, возвращённых официальным API, нет подтверждённого совпадения. Проверьте написание адреса или уточните регион и населённый пункт.',
  },
}

const LEVEL_LABELS: Record<GarObjectLevel, string> = {
  unknown: 'Не определён',
  region: 'Регион',
  locality: 'Населённый пункт',
  street: 'Улица',
  landPlot: 'Земельный участок',
  house: 'Дом',
  premises: 'Помещение',
  room: 'Комната',
  other: 'Другой объект',
}

interface GarMatchCardProps {
  gar: GarMatchResult
  headingId?: string
}

export function GarMatchCard({ gar, headingId = 'gar-heading' }: GarMatchCardProps) {
  const [selectedGuid, setSelectedGuid] = useState<string | null>(null)
  const copy = STATUS_COPY[gar.status]
  const ambiguous = gar.status === 'ambiguous'
  const selectedCandidate = ambiguous
    ? gar.candidates.find((candidate) => candidate.object.objectGuid === selectedGuid)
    : undefined
  const shownObject = gar.object ?? selectedCandidate?.object ?? null
  const shownConfidence = gar.object
    ? gar.confidence
    : (selectedCandidate?.confidence ?? null)

  return (
    <section className="gar-card" aria-labelledby={headingId} data-status={gar.status}>
      <header className="gar-card__header">
        <div className="gar-card__title">
          <span className="gar-card__mark" aria-hidden="true">
            <Landmark size={18} strokeWidth={2} />
          </span>
          <div>
            <p className="field-caption">Официальный API ФИАС</p>
            <h3 id={headingId}>Проверка по ГАР/ФИАС</h3>
          </div>
        </div>
        <span className="gar-status" data-status={gar.status}>
          <StatusIcon status={gar.status} />
          {copy.label}
        </span>
      </header>

      <p className="gar-card__text">{copy.text}</p>

      {ambiguous && gar.candidates.length > 0 && (
        <div className="gar-candidates" role="group" aria-label="Кандидаты ГАР">
          {gar.candidates.map((candidate, index) => {
            const selected = candidate.object.objectGuid === selectedGuid
            return (
              <button
                key={candidate.object.objectGuid}
                type="button"
                className="gar-candidate"
                data-selected={selected}
                aria-pressed={selected}
                onClick={() => setSelectedGuid(candidate.object.objectGuid)}
              >
                <span className="gar-candidate__index" aria-hidden="true">
                  {index + 1}
                </span>
                <span className="gar-candidate__body">
                  <span className="gar-candidate__name">
                    {candidate.object.fullName ?? 'Объект ГАР'}
                  </span>
                  <span className="gar-candidate__meta">
                    {LEVEL_LABELS[candidate.object.level]} · ID {candidate.object.objectId}
                  </span>
                </span>
              </button>
            )
          })}
        </div>
      )}

      {ambiguous && gar.candidates.length > 0 && !shownObject && (
        <p className="gar-select-hint">Выберите кандидата, чтобы увидеть GUID и состав адреса.</p>
      )}

      {shownObject && (
        <GarObjectDetails object={shownObject} confidence={shownConfidence} />
      )}

      <p className="gar-card__source">
        <CircleHelp size={14} aria-hidden="true" />
        ГАР подтверждает адрес и GUID. Координаты определяются отдельно — геокодером или
        проверенной точкой.
      </p>
    </section>
  )
}

function StatusIcon({ status }: { status: GarMatchStatus }) {
  const props = { size: 15, 'aria-hidden': true } as const

  switch (status) {
    case 'exact':
      return <ShieldCheck {...props} />
    case 'partial':
      return <CircleAlert {...props} />
    case 'ambiguous':
      return <CircleHelp {...props} />
    default:
      return <CircleX {...props} />
  }
}

interface GarObjectDetailsProps {
  object: GarAddressObject
  confidence: number | null
}

export function GarObjectDetails({ object, confidence }: GarObjectDetailsProps) {
  const details = object.addressDetails
  const kladrCode =
    object.kladrCode ??
    details?.kladrCode ??
    [...object.hierarchy].reverse().find((item) => item.kladrCode)?.kladrCode ??
    null
  const addressTypeLabel =
    object.addressType === 1
      ? 'Административное'
      : object.addressType === 2
        ? 'Муниципальное'
        : null
  const extraRows: Array<[string, string | null | undefined]> = [
    ['Код ИФНС для юрлиц', details?.ifnsUl],
    ['Код ИФНС для физлиц', details?.ifnsFl],
    ['Код ИФНС (ТУЛ)', details?.ifnsTul],
    ['Код ИФНС (ТФЛ)', details?.ifnsTfl],
    ['ОКАТО', object.okato],
    ['ОКТМО', object.oktmo],
    ['ОКТМО (бюджет)', details?.oktmoBudget],
    ['Вид представления', addressTypeLabel],
    ['Признак административного центра', details?.isAdmCapital],
    ['Признак муниципального центра', details?.isMunCapital],
    ['Дополнительный признак дома', details?.apartBuilding],
    ['Признак снятия с кадастрового учёта', details?.removeCadastr],
  ]
  const visibleExtraRows = extraRows.filter(
    (row): row is [string, string] => typeof row[1] === 'string' && row[1].length > 0,
  )

  return (
    <div className="gar-object">
      <div className="gar-object__head">
        <div>
          <span className="field-caption">Объект в ГАР</span>
          <p className="gar-object__name">
            {object.fullName ?? 'Наименование объекта не указано'}
          </p>
        </div>
        <span className="gar-active" data-active={object.isActive}>
          {object.isActive ? 'Актуален' : 'Архивный'}
        </span>
      </div>

      {object.successorRef && (
        <div className="gar-successor">
          <span className="field-caption">Объект заменён</span>
          <div className="gar-successor__value">
            <code>{object.successorRef.objectGuid}</code>
            <span>ID преемника: {object.successorRef.objectId}</span>
          </div>
          <CopyButton
            text={object.successorRef.objectGuid}
            label="Скопировать GUID преемника"
            ariaLabel="Копировать GUID преемника объекта ГАР"
          />
        </div>
      )}

      <dl className="gar-facts">
        <div>
          <dt>Уровень</dt>
          <dd>{LEVEL_LABELS[object.level]}</dd>
        </div>
        <div>
          <dt>ID в ГАР</dt>
          <dd>{object.objectId}</dd>
        </div>
        {object.federalDistrict?.fullName && (
          <div>
            <dt>Федеральный округ</dt>
            <dd>
              {object.federalDistrict.fullName}
              {object.federalDistrict.shortName ? ` (${object.federalDistrict.shortName})` : ''}
            </dd>
          </div>
        )}
        {object.postalCode && (
          <div>
            <dt>Почтовый индекс</dt>
            <dd>{object.postalCode}</dd>
          </div>
        )}
        {object.cadastralNumber && (
          <div>
            <dt>Кадастровый номер</dt>
            <dd>{object.cadastralNumber}</dd>
          </div>
        )}
        {kladrCode && (
          <div>
            <dt>КЛАДР</dt>
            <dd>{kladrCode}</dd>
          </div>
        )}
        {confidence !== null && (
          <div>
            <dt>Оценка совпадения</dt>
            <dd title="Эвристическая оценка сопоставления, не статистическая вероятность">
              {Math.round(confidence * 100)}%
            </dd>
          </div>
        )}
      </dl>

      {visibleExtraRows.length > 0 && (
        <details className="gar-extra">
          <summary>Дополнительные реквизиты</summary>
          <dl>
            {visibleExtraRows.map(([label, value]) => (
              <div key={label}>
                <dt>{label}</dt>
                <dd>{value}</dd>
              </div>
            ))}
          </dl>
        </details>
      )}

      <div className="gar-guid">
        <div className="gar-guid__value">
          <span className="field-caption">GUID объекта</span>
          <code>{object.objectGuid}</code>
        </div>
        <CopyButton
          text={object.objectGuid}
          label="Скопировать GUID"
          ariaLabel="Копировать GUID объекта ГАР"
        />
      </div>

      {object.hierarchy.length > 0 && (
        <div className="gar-hierarchy">
          <span className="field-caption">Состав адреса</span>
          <ol>
            {object.hierarchy.map((item) => {
              const history = item.histNames
                .map((name) => `${name.shortType ?? ''} ${name.name ?? ''}`.trim())
                .filter(Boolean)
                .join(', ')
              return (
                <li key={`${item.objectGuid}-${item.objectLevelId}`}>
                  <span>{item.fullName ?? item.fullNameShort ?? 'Объект ГАР'}</span>
                  {history && (
                    <span className="gar-hierarchy__history">ранее: {history}</span>
                  )}
                  {item.kladrCode && (
                    <span className="gar-hierarchy__code">КЛАДР {item.kladrCode}</span>
                  )}
                </li>
              )
            })}
          </ol>
        </div>
      )}
    </div>
  )
}
