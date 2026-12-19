import { useCallback, useState } from 'react'
import { isRecord } from '../api/client'
import type {
  GarMatchResponse,
  GeocodeAddressResponse,
  MinPrecisionOption,
  NormalizeAddressResponse,
} from '../api/types'

export const HISTORY_STORAGE_KEY = 'brainstable.addresses.history.v1'
export const MAX_HISTORY_ITEMS = 6

interface HistoryEntryBase {
  id: string
  createdAt: string
  input: string
  minPrecision: MinPrecisionOption
}

export type HistoryEntry =
  | (HistoryEntryBase & { kind: 'normalize'; result: NormalizeAddressResponse })
  | (HistoryEntryBase & { kind: 'geocode'; result: GeocodeAddressResponse })
  | (HistoryEntryBase & { kind: 'gar'; result: GarMatchResponse })

export function createHistoryEntryId(): string {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID()
  }
  return `request-${Date.now()}-${Math.random().toString(36).slice(2, 10)}`
}

function isValidPrecisionOption(value: unknown): value is MinPrecisionOption {
  return value === '' || value === 'locality' || value === 'street' || value === 'house'
}

function isHistoryEntry(value: unknown): value is HistoryEntry {
  if (!isRecord(value) || !isRecord(value.result)) {
    return false
  }

  const { id, createdAt, input, kind, result } = value
  if (
    typeof id !== 'string' ||
    typeof createdAt !== 'string' ||
    typeof input !== 'string' ||
    (kind !== 'normalize' && kind !== 'geocode' && kind !== 'gar') ||
    !isValidPrecisionOption(value.minPrecision) ||
    typeof result.normalizedAddress !== 'string' ||
    typeof result.originalAddress !== 'string' ||
    !isRecord(result.components) ||
    !Array.isArray(result.warnings)
  ) {
    return false
  }

  if (kind === 'geocode') {
    return (
      isRecord(result.coordinates) &&
      typeof result.coordinates.latitude === 'number' &&
      typeof result.coordinates.longitude === 'number' &&
      typeof result.precision === 'string' &&
      typeof result.matchedAddress === 'string' &&
      typeof result.provider === 'string' &&
      typeof result.providerPlaceId === 'string'
    )
  }

  if (kind === 'gar') {
    return (
      isRecord(result.gar) &&
      typeof result.gar.status === 'string' &&
      Array.isArray(result.gar.candidates) &&
      (result.gar.object === null || isRecord(result.gar.object))
    )
  }

  return true
}

export function readHistory(): HistoryEntry[] {
  try {
    const raw = window.localStorage.getItem(HISTORY_STORAGE_KEY)
    if (!raw) {
      return []
    }

    const parsed: unknown = JSON.parse(raw)
    if (!Array.isArray(parsed)) {
      return []
    }

    return parsed.filter(isHistoryEntry).slice(0, MAX_HISTORY_ITEMS)
  } catch {
    return []
  }
}

function persistHistory(entries: HistoryEntry[]): void {
  try {
    if (entries.length === 0) {
      window.localStorage.removeItem(HISTORY_STORAGE_KEY)
      return
    }
    window.localStorage.setItem(HISTORY_STORAGE_KEY, JSON.stringify(entries))
  } catch {
    // Хранилище может быть недоступно (приватный режим, переполнение) — история останется в памяти.
  }
}

export function useRecentRequests() {
  const [entries, setEntries] = useState<HistoryEntry[]>(() => readHistory())

  const addEntry = useCallback((entry: HistoryEntry) => {
    setEntries((current) => {
      const withoutDuplicate = current.filter(
        (item) =>
          item.input.toLowerCase() !== entry.input.toLowerCase() ||
          item.kind !== entry.kind ||
          item.minPrecision !== entry.minPrecision,
      )
      const next = [entry, ...withoutDuplicate].slice(0, MAX_HISTORY_ITEMS)
      persistHistory(next)
      return next
    })
  }, [])

  const clearHistory = useCallback(() => {
    setEntries([])
    persistHistory([])
  }, [])

  return { entries, addEntry, clearHistory }
}
