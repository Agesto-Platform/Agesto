import { describe, it, expect, vi, beforeEach } from 'vitest'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { MemoryRouter } from 'react-router-dom'
import { NovoAtendimentoAssistente } from './NovoAtendimentoAssistente'
import { ApiError } from '../../lib/api'
import type { Cliente, Usuario } from '../../types/api'

vi.mock('../parametrizacao/queries', () => ({ useConfiguracao: () => ({ data: { tipoOperacao: 'Hibrido' } }) }))
vi.mock('../servicos/sugeridosQueries', () => ({ useServicoSugeridos: () => ({ data: [] }) }))

const api = vi.hoisted(() => ({ get: vi.fn(), post: vi.fn(), put: vi.fn(), del: vi.fn() }))
vi.mock('../../lib/api', async (original) => ({
  ...(await original<typeof import('../../lib/api')>()),
  api,
}))

const renata = { id: 3, nome: 'Renata Vieira', cpf: '123.456.789-09' } as Cliente
const carlos = { id: 2, nome: 'Carlos', perfil: 'Agente', ativo: true } as Usuario

function renderizar() {
  const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(
    <QueryClientProvider client={qc}>
      <MemoryRouter>
        <NovoAtendimentoAssistente onClose={vi.fn()} />
      </MemoryRouter>
    </QueryClientProvider>,
  )
}

async function escolherCliente(user: ReturnType<typeof userEvent.setup>) {
  await user.click(screen.getByRole('combobox', { name: 'Cliente' }))
  await user.click(await screen.findByRole('option', { name: /Renata Vieira/ }))
  await user.click(screen.getByRole('button', { name: 'Continuar' }))
}

async function adicionarItemAvulso(user: ReturnType<typeof userEvent.setup>) {
  await user.selectOptions(screen.getByLabelText('Tipo'), 'avulso')
  await user.type(screen.getByLabelText('Descrição'), 'Limpeza de split')
  await user.type(screen.getByLabelText('Preço unit.'), '180')
  await user.click(screen.getByRole('button', { name: 'Adicionar item' }))
}

function chamadas(fn: ReturnType<typeof vi.fn>) {
  return fn.mock.calls.map((c) => c[0] as string)
}

describe('NovoAtendimentoAssistente', () => {
  beforeEach(() => {
    for (const fn of Object.values(api)) fn.mockReset()
    api.get.mockImplementation(async (url: string) => {
      if (url.startsWith('/api/cliente')) return { itens: [renata], pagina: 1, tamanho: 20, total: 1 }
      if (url.startsWith('/api/usuario')) return [carlos]
      throw new Error(`url inesperada: ${url}`)
    })
    api.post.mockImplementation(async (url: string) => {
      if (url === '/api/orcamento') return { id: 7, valorTotal: 180, status: 'Enviado' }
      if (url === '/api/orcamento/7/converter') return { id: 40 }
      if (url === '/api/atendimento') return { id: 41 }
      throw new Error(`url inesperada: ${url}`)
    })
    api.put.mockResolvedValue({})
  })

  it('cliente, orçamento aprovado e atendimento: aprova, converte e grava responsável e horário', async () => {
    const user = userEvent.setup()
    renderizar()

    await escolherCliente(user)
    await adicionarItemAvulso(user)
    await user.click(screen.getByRole('button', { name: 'Cliente aprovou, continuar' }))

    expect(api.post).toHaveBeenCalledWith('/api/orcamento', expect.objectContaining({ clienteId: 3, status: 'Enviado' }))
    await user.selectOptions(await screen.findByLabelText('Responsável'), '2')
    await user.type(screen.getByLabelText('Agendar para (opcional)'), '2026-12-18T14:30')
    await user.click(screen.getByRole('button', { name: 'Criar atendimento' }))

    expect(await screen.findByText('Atendimento criado.')).toBeInTheDocument()
    expect(api.put).toHaveBeenCalledWith('/api/orcamento/7', { status: 'Aprovado' })
    expect(chamadas(api.post)).toContain('/api/orcamento/7/converter')
    expect(api.put).toHaveBeenCalledWith(
      '/api/atendimento/40',
      expect.objectContaining({ status: 'Pendente', responsavelId: 2, dataAgendada: expect.any(String) }),
    )
    expect(chamadas(api.post)).not.toContain('/api/atendimento')
  })

  it('pular orçamento cria o atendimento direto, sem orçamento', async () => {
    const user = userEvent.setup()
    renderizar()

    await escolherCliente(user)
    await user.click(screen.getByRole('button', { name: 'Pular orçamento' }))
    await user.click(await screen.findByRole('button', { name: 'Criar atendimento' }))

    expect(await screen.findByText('Atendimento criado.')).toBeInTheDocument()
    expect(api.post).toHaveBeenCalledWith('/api/atendimento', expect.objectContaining({ clienteId: 3, status: 'Pendente' }))
    expect(chamadas(api.post).some((u) => u.startsWith('/api/orcamento'))).toBe(false)
    expect(screen.getByText(/Adicione os serviços e materiais/)).toBeInTheDocument()
  })

  it('salvar e terminar depois guarda o orçamento como rascunho e não converte', async () => {
    const user = userEvent.setup()
    renderizar()

    await escolherCliente(user)
    await adicionarItemAvulso(user)
    await user.click(screen.getByRole('button', { name: 'Salvar e terminar depois' }))

    expect(await screen.findByText('Orçamento salvo.')).toBeInTheDocument()
    expect(api.post).toHaveBeenCalledWith('/api/orcamento', expect.objectContaining({ status: 'Rascunho' }))
    expect(chamadas(api.post)).not.toContain('/api/orcamento/7/converter')
    expect(api.put).not.toHaveBeenCalled()
  })

  it('tentar de novo depois de um erro na conversão não aprova duas vezes', async () => {
    let falhar = true
    api.post.mockImplementation(async (url: string) => {
      if (url === '/api/orcamento') return { id: 7, valorTotal: 180, status: 'Enviado' }
      if (url === '/api/orcamento/7/converter') {
        if (falhar) throw new ApiError(400, 'Estoque insuficiente.')
        return { id: 40 }
      }
      throw new Error(`url inesperada: ${url}`)
    })
    const user = userEvent.setup()
    renderizar()

    await escolherCliente(user)
    await adicionarItemAvulso(user)
    await user.click(screen.getByRole('button', { name: 'Cliente aprovou, continuar' }))
    await user.click(await screen.findByRole('button', { name: 'Criar atendimento' }))

    expect(await screen.findByRole('alert')).toHaveTextContent('Estoque insuficiente.')
    falhar = false
    await user.click(screen.getByRole('button', { name: 'Criar atendimento' }))

    expect(await screen.findByText('Atendimento criado.')).toBeInTheDocument()
    const aprovacoes = api.put.mock.calls.filter((c) => c[0] === '/api/orcamento/7')
    expect(aprovacoes).toHaveLength(1)
  })
})
