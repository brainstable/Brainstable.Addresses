import { render, screen, waitFor } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { routeFixture } from '../test/fixtures'
import { RouteMap } from './RouteMap'

describe('RouteMap на Sweety', () => {
  it('рисует линию маршрута, маркеры старта и финиша', async () => {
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
      'Старт маршрута',
    )
    expect(container.querySelectorAll('.sweety-marker')[1]?.getAttribute('aria-label')).toBe(
      'Финиш маршрута',
    )
    expect(container.querySelectorAll('.sweety-tile').length).toBeGreaterThan(0)
    expect(container.querySelector('.sweety-control-attribution')?.textContent).toContain(
      'OpenStreetMap',
    )
    expect(container.querySelector('.sweety-control-attribution')?.textContent).toContain(
      'Sweety',
    )

    unmount()
    expect(container.querySelector('.sweety-container')).toBeNull()
  })
})
