import { beforeEach, describe, it, expect, vi } from 'vitest'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom'
import { AvisosSino } from './AvisosSino'
import type { AgendaItem, AvisosAgenda } from '../types/api'

let avisos: AvisosAgenda = { hoje: [], atrasados: [], totalAtrasados: 0 }
vi.mock('../lib/queries', () => ({
  useAvisos: () => ({ data: avisos, isLoading: false, isError: false }),
}))

let usuario = '1'
vi.mock('../auth/useAuth', () => ({ useAuth: () => ({ user: { sub: usuario } }) }))

function item(id: number, dataAgendada: string, clienteNome: string): AgendaItem {
  return {
    id,
    uuid: `u${id}`,
    dataAgendada,
    status: 'Pendente',
    valorTotal: 100,
    usuarioId: 1,
    clienteId: id,
    clienteNome,
    clienteTelefone: null,
    enderecoResumo: null,
    resumo: 'Instalação de AC',
  }
}

function Onde() {
  return <p data-testid="onde">{useLocation().pathname + useLocation().search}</p>
}

function setup() {
  return render(
    <MemoryRouter initialEntries={['/']}>
      <AvisosSino />
      <Routes>
        <Route path="*" element={<Onde />} />
      </Routes>
    </MemoryRouter>,
  )
}

beforeEach(() => {
  localStorage.clear()
  usuario = '1'
})

describe('AvisosSino', () => {
  it('sem pendentes: sem contador e com a mensagem de vazio', async () => {
    avisos = { hoje: [], atrasados: [], totalAtrasados: 0 }
    setup()
    const sino = screen.getByRole('button', { name: /nenhum atendimento pendente/i })
    expect(sino.querySelector('.badge')).toBeNull()
    await userEvent.setup().click(sino)
    expect(screen.getByText('Nenhum atendimento pendente hoje.')).toBeInTheDocument()
  })

  it('conta hoje + atrasados e leva para a Agenda no dia do atendimento', async () => {
    const hoje = new Date()
    hoje.setHours(14, 30, 0, 0)
    const atrasado = new Date(2026, 9, 20, 9, 0, 0)
    avisos = {
      hoje: [item(1, hoje.toISOString(), 'Vó Joana')],
      atrasados: [item(2, atrasado.toISOString(), 'Marina Alves')],
      totalAtrasados: 3,
    }
    setup()
    const user = userEvent.setup()
    const sino = screen.getByRole('button', { name: /1 pendente hoje, 3 atrasados/i })
    expect(sino).toHaveTextContent('4')

    await user.click(sino)
    expect(screen.getByText('Atrasados (1 de 3)')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: /^20 out.*Marina Alves/ }))
    expect(screen.getByTestId('onde')).toHaveTextContent('/agenda?dia=2026-10-20')
  })

  it('marcar como lida tira da contagem, mantém na lista e vale ao recarregar, só para esse usuário', async () => {
    const hoje = new Date()
    hoje.setHours(14, 30, 0, 0)
    avisos = {
      hoje: [item(1, hoje.toISOString(), 'Vó Joana')],
      atrasados: [item(2, new Date(2026, 9, 20, 9).toISOString(), 'Marina Alves')],
      totalAtrasados: 1,
    }
    const { unmount } = setup()
    const user = userEvent.setup()
    await user.click(screen.getByRole('button', { name: /2 não lidas/ }))
    await user.click(screen.getByRole('button', { name: 'Marcar como lida: Vó Joana' }))

    const sino = screen.getByRole('button', { name: /1 não lida \(0 pendentes hoje, 1 atrasado\)/ })
    expect(sino).toHaveAttribute('aria-expanded', 'true')
    expect(sino).toHaveTextContent('1')
    expect(screen.getByRole('button', { name: 'Lida: Vó Joana' })).toBeDisabled()
    expect(screen.getByTestId('onde')).toHaveTextContent(/^\/$/)

    unmount()
    const outra = setup()
    expect(screen.getByRole('button', { name: /1 não lida/ })).toBeInTheDocument()

    outra.unmount()
    usuario = '2'
    setup()
    expect(screen.getByRole('button', { name: /2 não lidas/ })).toBeInTheDocument()
  })

  it('marcar todas zera a contagem, inclusive os atrasados fora da lista; remarcado volta a avisar', async () => {
    avisos = {
      hoje: [],
      atrasados: [item(2, new Date(2026, 9, 20, 9).toISOString(), 'Marina Alves')],
      totalAtrasados: 30,
    }
    const { unmount } = setup()
    const user = userEvent.setup()
    await user.click(screen.getByRole('button', { name: /30 não lidas/ }))
    await user.click(screen.getByRole('button', { name: 'Marcar todas como lidas' }))
    const sino = screen.getByRole('button', { name: 'Notificações: todas lidas' })
    expect(sino.querySelector('.badge')).toBeNull()
    expect(screen.getByRole('button', { name: 'Marcar todas como lidas' })).toBeDisabled()

    unmount()
    const hoje = new Date()
    hoje.setHours(14, 30, 0, 0)
    avisos = { hoje: [item(2, hoje.toISOString(), 'Marina Alves')], atrasados: [], totalAtrasados: 0 }
    setup()
    expect(screen.getByRole('button', { name: /1 não lida \(1 pendente hoje/ })).toBeInTheDocument()
  })
})
