import { render, screen, waitFor } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { routeFixture } from '../test/fixtures'
import { RouteMap } from './RouteMap'

describe('RouteMap на Sweety', () => {
  it('рисует линию маршрута, маркеры точек А и Б', async () => {
    const { container, unmount } = render(<RouteMap route={routeFixture} />)

    await waitFor(() => {
      expect(container.querySelector('.route-map.sweety-container')).not.toBeNull()
      expect(container.querySelector('.route-line')).not.toBeNull()
      expect(container.querySelectorAll('.sweety-marker')).toHaveLength(2)
    })

    expect(
      screen.getByRole('region', {
        name: 'Карта маршрута от 55.755800, 37.617300 до 55.758339, 37.611010',
      }),
    ).toBeInTheDocument()
    expect(container.querySelector('.route-line')?.getAttribute('d')).toContain('M')
    expect(container.querySelectorAll('.sweety-marker')).toHaveLength(2)
    expect(container.querySelector('.sweety-marker')?.getAttribute('aria-label')).toBe(
      'Точка А',
    )
    expect(container.querySelectorAll('.sweety-marker')[1]?.getAttribute('aria-label')).toBe(
      'Точка Б',
    )
    expect(container.querySelectorAll('.sweety-tile').length).toBeGreaterThan(0)
    expect(container.querySelector('.sweety-control-attribution')?.textContent).toContain(
      'OpenStreetMap',
    )
    expect(container.querySelector('.sweety-control-attribution')?.textContent).toContain(
      'Sweety',
    )
    expect(container.querySelector('.sweety-control-attribution')?.textContent).not.toContain(
      'участники',
    )

    unmount()
    expect(container.querySelector('.sweety-container')).toBeNull()
  })

  it('до расчёта показывает точки А и Б без линии маршрута', async () => {
    const { container } = render(
      <RouteMap
        route={null}
        pointA={{ latitude: 55.7558, longitude: 37.6173 }}
        pointB={{ latitude: 55.758339, longitude: 37.61101 }}
      />,
    )

    await waitFor(() => {
      expect(container.querySelectorAll('.sweety-marker')).toHaveLength(2)
    })

    expect(container.querySelector('.route-line')).toBeNull()
    expect(container.querySelectorAll('.sweety-marker')[0]?.getAttribute('aria-label')).toBe(
      'Точка А',
    )
    expect(container.querySelectorAll('.sweety-marker')[1]?.getAttribute('aria-label')).toBe(
      'Точка Б',
    )
    expect(
      screen.getByRole('region', {
        name: 'Карта маршрута от 55.755800, 37.617300 до 55.758339, 37.611010',
      }),
    ).toBeInTheDocument()
  })
})
