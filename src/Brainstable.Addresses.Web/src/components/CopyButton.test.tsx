import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { CopyButton } from './CopyButton'

describe('CopyButton', () => {
  it('копирует текст через Clipboard API и показывает подтверждение', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined)
    const user = userEvent.setup()
    Object.defineProperty(navigator, 'clipboard', {
      configurable: true,
      value: { writeText },
    })

    render(
      <CopyButton
        text="Россия, г. Москва, ул. Тверская, д. 7"
        ariaLabel="Копировать нормализованный адрес"
      />,
    )

    await user.click(
      screen.getByRole('button', { name: 'Копировать нормализованный адрес' }),
    )

    expect(writeText).toHaveBeenCalledWith('Россия, г. Москва, ул. Тверская, д. 7')
    expect(screen.getByRole('button', { name: 'Скопировано' })).toHaveTextContent(
      'Скопировано',
    )
  })
})
