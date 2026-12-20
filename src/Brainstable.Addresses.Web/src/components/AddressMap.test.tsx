import { render, screen, waitFor } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { AddressMap } from './AddressMap'

describe('AddressMap на Sweety', () => {
  it('создаёт карту, слой тайлов, маркер и попап с координатами', async () => {
    const { container, unmount } = render(
      <AddressMap
        coordinates={{ latitude: 55.7583389, longitude: 37.6110096 }}
        label="Россия, г. Москва, ул. Тверская, д. 7"
        precision="house"
      />,
    )

    await waitFor(() => {
      expect(container.querySelector('.address-map.sweety-container')).not.toBeNull()
      expect(container.querySelector('.sweety-marker')).not.toBeNull()
    })

    expect(
      screen.getByRole('region', {
        name: 'Карта с найденным адресом: Россия, г. Москва, ул. Тверская, д. 7',
      }),
    ).toBeInTheDocument()
    expect(container.querySelector('.sweety-marker img')?.getAttribute('src')).toContain(
      'data:image/svg+xml',
    )
    expect(container.querySelector('.map-popup')?.textContent).toContain(
      '55.758339, 37.611010',
    )
    expect(container.querySelectorAll('.sweety-tile').length).toBeGreaterThan(0)
    expect(container.querySelector('.sweety-control-zoom')).not.toBeNull()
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

  it('обновляет маркер и попап при изменении координат', async () => {
    const { container, rerender } = render(
      <AddressMap
        coordinates={{ latitude: 55.7583389, longitude: 37.6110096 }}
        label="Тверская, 7"
        precision="house"
      />,
    )

    await waitFor(() => expect(container.querySelector('.sweety-marker')).not.toBeNull())
    expect(container.querySelector('.map-popup')?.textContent).toContain('55.758339')

    rerender(
      <AddressMap
        coordinates={{ latitude: 59.9358726, longitude: 30.3258989 }}
        label="Невский проспект, 28"
        precision="street"
      />,
    )

    await waitFor(() => {
      expect(container.querySelector('.map-popup')?.textContent).toContain(
        '59.935873, 30.325899',
      )
    })
    expect(container.querySelectorAll('.sweety-marker')).toHaveLength(1)
  })

  it('убирает маркер, когда координаты сброшены', async () => {
    const coordinates = { latitude: 55.7583389, longitude: 37.6110096 }
    const { container, rerender } = render(
      <AddressMap coordinates={coordinates} label="Точка" precision="unknown" />,
    )

    await waitFor(() => expect(container.querySelector('.sweety-marker')).not.toBeNull())

    rerender(<AddressMap coordinates={null} label="Точка не выбрана" precision="unknown" />)

    await waitFor(() => expect(container.querySelector('.sweety-marker')).toBeNull())
    expect(container.querySelector('.address-map.sweety-container')).not.toBeNull()
  })
})
