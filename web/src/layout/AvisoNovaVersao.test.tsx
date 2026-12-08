import { describe, expect, it, vi } from 'vitest'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { AvisoNovaVersao } from './AvisoNovaVersao'

let disponivel = true
vi.mock('../lib/novaVersao', () => ({ useNovaVersao: () => disponivel }))

describe('AvisoNovaVersao', () => {
  it('não aparece sem versão nova', () => {
    disponivel = false
    render(<AvisoNovaVersao recarregar={vi.fn()} />)
    expect(screen.queryByText(/nova versão/i)).not.toBeInTheDocument()
    disponivel = true
  })

  it('mostra o aviso e recarrega no clique', async () => {
    const recarregar = vi.fn()
    render(<AvisoNovaVersao recarregar={recarregar} />)
    expect(screen.getByRole('status')).toHaveTextContent('Nova versão do Agesto disponível.')
    await userEvent.click(screen.getByRole('button', { name: 'Recarregar' }))
    expect(recarregar).toHaveBeenCalledTimes(1)
  })

  it('fecha sem recarregar', async () => {
    const recarregar = vi.fn()
    render(<AvisoNovaVersao recarregar={recarregar} />)
    await userEvent.click(screen.getByRole('button', { name: 'Fechar aviso' }))
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
    expect(recarregar).not.toHaveBeenCalled()
  })
})
