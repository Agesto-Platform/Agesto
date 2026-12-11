import { describe, expect, it, vi } from 'vitest'
import { render, screen, waitFor } from '@testing-library/react'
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

  it('mostra o aviso e, no clique, avisa que está recarregando antes de recarregar', async () => {
    const recarregar = vi.fn()
    render(<AvisoNovaVersao recarregar={recarregar} />)
    expect(screen.getByRole('status')).toHaveTextContent('Nova versão do Agesto disponível.')
    await userEvent.click(screen.getByRole('button', { name: 'Recarregar' }))
    const botao = screen.getByRole('button', { name: 'Recarregando…' })
    expect(botao).toBeDisabled()
    expect(screen.queryByRole('button', { name: 'Fechar aviso' })).not.toBeInTheDocument()
    await waitFor(() => expect(recarregar).toHaveBeenCalledTimes(1))
  })

  it('fecha sem recarregar', async () => {
    const recarregar = vi.fn()
    render(<AvisoNovaVersao recarregar={recarregar} />)
    await userEvent.click(screen.getByRole('button', { name: 'Fechar aviso' }))
    await waitFor(() => expect(screen.queryByRole('status')).not.toBeInTheDocument())
    expect(recarregar).not.toHaveBeenCalled()
  })
})
