import type { FormEvent, RefObject } from 'react'
import {
  ChevronDown,
  CircleAlert,
  Info,
  Landmark,
  LoaderCircle,
  LocateFixed,
  MapPin,
  Sparkles,
} from 'lucide-react'
import type { MinPrecisionOption, RequestAction } from '../api/types'
import { PRECISION_OPTIONS } from '../utils/labels'

const EXAMPLES = [
  { label: 'Тверская, 7', value: 'г Москва, ул Тверская, д 7' },
  { label: 'Красная площадь, 1', value: 'Москва, Красная площадь, 1' },
  { label: 'Невский проспект, 28', value: 'г. Санкт-Петербург, Невский проспект, д. 28' },
  { label: 'Химки, ул. Победы, 1', value: 'московская обл., г. Химки, ул. Победы, д. 1' },
]

interface AddressFormProps {
  address: string
  onAddressChange: (value: string) => void
  minPrecision: MinPrecisionOption
  onMinPrecisionChange: (value: MinPrecisionOption) => void
  onNormalize: () => void
  onGeocode: () => void
  onGarMatch: () => void
  loadingAction: RequestAction | null
  validationError: string | null
  inputRef: RefObject<HTMLInputElement | null>
}

export function AddressForm({
  address,
  onAddressChange,
  minPrecision,
  onMinPrecisionChange,
  onNormalize,
  onGeocode,
  onGarMatch,
  loadingAction,
  validationError,
  inputRef,
}: AddressFormProps) {
  const isLoading = loadingAction !== null

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!isLoading) {
      onGeocode()
    }
  }

  function handleExample(value: string) {
    onAddressChange(value)
    inputRef.current?.focus()
  }

  return (
    <form className="address-form" onSubmit={handleSubmit} noValidate>
      <div className="address-field">
        <div className="field-label-row">
          <label className="field-label" htmlFor="address-input">
            Адрес
          </label>
          <span className="field-optional">до 500 символов</span>
        </div>

        <div className="input-shell" data-invalid={Boolean(validationError)}>
          <MapPin size={21} className="input-shell__icon" aria-hidden="true" />
          <input
            ref={inputRef}
            id="address-input"
            name="address"
            type="text"
            value={address}
            onChange={(event) => onAddressChange(event.target.value)}
            placeholder="Например: г. Москва, ул. Тверская, д. 7"
            maxLength={500}
            readOnly={isLoading}
            autoComplete="street-address"
            enterKeyHint="search"
            spellCheck={false}
            aria-invalid={Boolean(validationError)}
            aria-describedby={validationError ? 'address-hint address-error' : 'address-hint'}
          />
          <span className="char-counter" aria-hidden="true">
            {address.length}/500
          </span>
        </div>

        {validationError && (
          <p className="field-error" id="address-error" role="alert">
            <CircleAlert size={15} aria-hidden="true" />
            {validationError}
          </p>
        )}
      </div>

      <div className="form-options">
        <div className="examples" role="group" aria-label="Примеры адресов">
          <span className="field-caption">Примеры</span>
          {EXAMPLES.map((example) => (
            <button
              key={example.label}
              type="button"
              className="example-chip"
              onClick={() => handleExample(example.value)}
              disabled={isLoading}
            >
              {example.label}
            </button>
          ))}
        </div>

        <div className="precision-field">
          <label htmlFor="precision-select">Минимальная точность</label>
          <span className="select-wrap">
            <select
              id="precision-select"
              value={minPrecision}
              onChange={(event) =>
                onMinPrecisionChange(event.target.value as MinPrecisionOption)
              }
              disabled={isLoading}
            >
              {PRECISION_OPTIONS.map((option) => (
                <option key={option.value || 'any'} value={option.value}>
                  {option.label}
                </option>
              ))}
            </select>
            <ChevronDown size={15} aria-hidden="true" />
          </span>
        </div>
      </div>

      <div className="form-actions">
        <button type="submit" className="btn btn-primary" disabled={isLoading}>
          {loadingAction === 'geocode' ? (
            <LoaderCircle size={18} className="spin" aria-hidden="true" />
          ) : (
            <LocateFixed size={18} aria-hidden="true" />
          )}
          <span>{loadingAction === 'geocode' ? 'Ищем координаты…' : 'Найти координаты'}</span>
        </button>
        <button
          type="button"
          className="btn btn-secondary"
          onClick={onNormalize}
          disabled={isLoading}
        >
          {loadingAction === 'normalize' ? (
            <LoaderCircle size={18} className="spin" aria-hidden="true" />
          ) : (
            <Sparkles size={17} aria-hidden="true" />
          )}
          <span>{loadingAction === 'normalize' ? 'Нормализуем…' : 'Нормализовать'}</span>
        </button>
        <button
          type="button"
          className="btn btn-secondary btn-gar"
          onClick={onGarMatch}
          disabled={isLoading}
        >
          {loadingAction === 'gar' ? (
            <LoaderCircle size={18} className="spin" aria-hidden="true" />
          ) : (
            <Landmark size={17} aria-hidden="true" />
          )}
          <span>{loadingAction === 'gar' ? 'Проверяем в ГАР…' : 'Проверить в ГАР'}</span>
        </button>
      </div>

      <p className="form-footnote" id="address-hint">
        <Info size={15} aria-hidden="true" />
        Enter — найти координаты. Нормализация выполняется локально, проверка по ГАР обращается
        к официальному API ФИАС.
      </p>
    </form>
  )
}
