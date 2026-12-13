import { describe, it, expect, vi, beforeEach } from 'vitest'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter } from 'react-router-dom'
import { AtendimentosPage } from './AtendimentosPage'
import { ToastProvider } from '../../components/ui'
import { ApiError } from '../../lib/api'
import type { Atendimento } from '../../types/api'

const get = vi.hoisted(() => vi.fn())
vi.mock('../../lib/api', async (original) => ({
  ...(await original<typeof import('../../lib/api')>()),
  api: { get, post: vi.fn(), put: vi.fn(), del: vi.fn() },
}))

const atendimento = {
  id: 3,
  status: 'Pendente',
  dataAgendada: '2026-12-10T13:00:00Z',
  dataRegistro: '2026-12-09T10:00:00Z',
  clienteId: 8,
  clienteNome: 'Bruno Lima',
  clienteTelefone: null,
  resumo: 'Limpeza de split',
  enderecoResumo: null,
  valorTotal: 250,
  custoTotal: 0,
  margem: 0,
  pagoEm: null,
  formaPagamento: null,
} as unknown as Atendimento

function renderizar() {
  const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(
    <QueryClientProvider client={qc}>
      <ToastProvider>
        <MemoryRouter>
          <AtendimentosPage />
        </MemoryRouter>
      </ToastProvider>
    </QueryClientProvider>,
  )
}

// UX-03: com a API fora, a lista mostra o erro e "Tentar de novo", não "Nenhum atendimento".
describe('AtendimentosPage', () => {
  beforeEach(() => {
    get.mockReset()
    get.mockImplementation(async (url: string) => {
      if (url === '/api/atendimento/contagem')
        return { todos: 1, pendente: 1, concluido: 0, cancelado: 0, aReceber: 0, valorAReceber: 0 }
      if (url.startsWith('/api/usuario')) return []
      throw new Error(`url inesperada: ${url}`)
    })
  })

  it('erro da API aparece como erro, com Tentar de novo que recarrega a lista', async () => {
    let falhar = true
    const lista = get.getMockImplementation()!
    get.mockImplementation(async (url: string) => {
      if (url.startsWith('/api/atendimento?')) {
        if (falhar) throw new ApiError(500, 'Erro interno no servidor.')
        return { itens: [atendimento], pagina: 1, tamanho: 50, total: 1 }
      }
      return lista(url)
    })
    renderizar()
    const user = userEvent.setup()

    expect(await screen.findByText('Não foi possível carregar os atendimentos')).toBeInTheDocument()
    expect(screen.getByRole('alert')).toHaveTextContent('Erro interno no servidor.')
    expect(screen.queryByText('Nenhum atendimento encontrado')).not.toBeInTheDocument()
    expect(screen.queryByText('Nenhum atendimento ainda')).not.toBeInTheDocument()
    expect(screen.queryByText(/0 atendimentos/)).not.toBeInTheDocument()

    falhar = false
    await user.click(screen.getByRole('button', { name: 'Tentar de novo' }))

    expect(await screen.findByText('Bruno Lima')).toBeInTheDocument()
    expect(screen.queryByText('Não foi possível carregar os atendimentos')).not.toBeInTheDocument()
  })

  it('sem rede, pede para conferir a conexão', async () => {
    const lista = get.getMockImplementation()!
    get.mockImplementation(async (url: string) => {
      if (url.startsWith('/api/atendimento?')) throw new TypeError('Failed to fetch')
      return lista(url)
    })
    renderizar()

    expect(await screen.findByRole('alert')).toHaveTextContent('Confira a conexão e tente de novo.')
    expect(screen.getByRole('button', { name: 'Tentar de novo' })).toBeEnabled()
  })
})
