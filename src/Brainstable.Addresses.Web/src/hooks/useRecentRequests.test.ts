import { act, renderHook } from '@testing-library/react'
import { beforeEach, describe, expect, it } from 'vitest'
import { garFixture, geocodeFixture, normalizeFixture } from '../test/fixtures'
import {
  HISTORY_STORAGE_KEY,
  MAX_HISTORY_ITEMS,
  readHistory,
  useRecentRequests,
  type HistoryEntry,
} from './useRecentRequests'

function normalizeEntry(index: number, input = `Адрес ${index}`): HistoryEntry {
  return {
    id: `entry-${index}`,
    createdAt: new Date(2026, 11, 19, 12, index).toISOString(),
    input,
    minPrecision: '',
    kind: 'normalize',
    result: normalizeFixture,
  }
}

beforeEach(() => {
  window.localStorage.clear()
})

describe('useRecentRequests', () => {
  it('добавляет запись, сохраняет её в localStorage и возвращает последней', () => {
    const { result } = renderHook(() => useRecentRequests())
    const entry = normalizeEntry(1)

    act(() => result.current.addEntry(entry))

    expect(result.current.entries).toEqual([entry])
    expect(readHistory()).toEqual([entry])
  })

  it('переносит повторный запрос в начало истории', () => {
    const { result } = renderHook(() => useRecentRequests())
    const first = normalizeEntry(1, 'Москва, Тверская, 7')
    const second = normalizeEntry(2, 'Москва, Красная площадь, 1')
    const repeated: HistoryEntry = {
      ...first,
      id: 'entry-new',
      createdAt: '2026-12-19T15:00:00.000Z',
    }

    act(() => {
      result.current.addEntry(first)
      result.current.addEntry(second)
      result.current.addEntry(repeated)
    })

    expect(result.current.entries.map((entry) => entry.id)).toEqual(['entry-new', 'entry-2'])
  })

  it('хранит не более MAX_HISTORY_ITEMS записей', () => {
    const { result } = renderHook(() => useRecentRequests())

    act(() => {
      for (let index = 1; index <= MAX_HISTORY_ITEMS + 2; index++) {
        result.current.addEntry(normalizeEntry(index))
      }
    })

    expect(result.current.entries).toHaveLength(MAX_HISTORY_ITEMS)
    expect(result.current.entries[0].id).toBe(`entry-${MAX_HISTORY_ITEMS + 2}`)
    expect(result.current.entries.at(-1)?.id).toBe('entry-3')
  })

  it('очищает историю и localStorage', () => {
    const { result } = renderHook(() => useRecentRequests())
    act(() => result.current.addEntry(normalizeEntry(1)))

    act(() => result.current.clearHistory())

    expect(result.current.entries).toEqual([])
    expect(window.localStorage.getItem(HISTORY_STORAGE_KEY)).toBeNull()
  })

  it('восстанавливает геокодированную запись из localStorage', () => {
    const entry: HistoryEntry = {
      ...normalizeEntry(1, 'г Москва, ул Тверская, д 7'),
      kind: 'geocode',
      minPrecision: 'house',
      result: geocodeFixture,
    }
    window.localStorage.setItem(HISTORY_STORAGE_KEY, JSON.stringify([entry]))

    const { result } = renderHook(() => useRecentRequests())

    expect(result.current.entries).toEqual([entry])
  })

  it('восстанавливает запись проверки ГАР и отбрасывает запись с повреждённым блоком ГАР', () => {
    const entry: HistoryEntry = {
      ...normalizeEntry(1, 'г Москва, ул Тверская, д 7'),
      kind: 'gar',
      result: garFixture,
    }
    const broken = {
      ...entry,
      id: 'broken-gar',
      result: { ...garFixture, gar: null },
    }
    window.localStorage.setItem(HISTORY_STORAGE_KEY, JSON.stringify([entry, broken]))

    const { result } = renderHook(() => useRecentRequests())

    expect(result.current.entries).toEqual([entry])
  })

  it('игнорирует повреждённые данные и отбрасывает невалидные записи', () => {
    window.localStorage.setItem(HISTORY_STORAGE_KEY, '{broken json')
    expect(readHistory()).toEqual([])

    window.localStorage.setItem(
      HISTORY_STORAGE_KEY,
      JSON.stringify([normalizeEntry(1), { id: 'bad' }, { ...normalizeEntry(2), kind: 'unknown' }]),
    )
    const { result } = renderHook(() => useRecentRequests())

    expect(result.current.entries).toEqual([normalizeEntry(1)])
  })

  it('не падает, если localStorage недоступен', () => {
    const getItem = vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new Error('SecurityError')
    })
    const { result } = renderHook(() => useRecentRequests())
    expect(result.current.entries).toEqual([])
    getItem.mockRestore()

    const setItem = vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new Error('QuotaExceededError')
    })
    act(() => result.current.addEntry(normalizeEntry(1)))
    expect(result.current.entries).toHaveLength(1)
    setItem.mockRestore()
  })
})
