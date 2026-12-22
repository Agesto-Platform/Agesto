import { describe, it, expect, vi, beforeEach } from 'vitest'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { AtendimentoDetail } from './AtendimentoDetail'
import { ToastProvider } from '../../components/ui'
import { ApiError } from '../../lib/api'
import type { Atendimento } from '../../types/api'

const { get, post } = vi.hoisted(() => ({ get: vi.fn(), post: vi.fn() }))
vi.mock('../../lib/api', async (original) => ({
  ...(await original<typeof import('../../lib/api')>()),
  api: { get, post, put: vi.fn(), del: vi.fn() },
}))

const atendimento = {
  id: 3, status: 'Pendente', dataAgendada: null, dataRegistro: '2026-12-09T10:00:00Z', clienteId: 8, usuarioId: 1,
  valorTotal: 0, custoTotal: 0, margem: 0,
} as unknown as Atendimento

const servico = { id: 7, descricao: 'Limpeza de split', tipoCobranca: 'Empreitada', valorHora: null, valorEmpreitada: 150 }
const sugeridos = [
  { produtoId: 1, produtoNome: 'Gás', produtoPreco: 90, quantidadePadrao: 1 },
  { produtoId: 2, produtoNome: 'Fita PVC', produtoPreco: 5, quantidadePadrao: 2 },
  { produtoId: 3, produtoNome: 'Suporte', produtoPreco: 40, quantidadePadrao: 1 },
]

async function comServicoEscolhido() {
  const user = userEvent.setup()
  const qc = new QueryClient({ defaultOptions: { queries: { retry: false } } })
  render(
    <QueryClientProvider client={qc}>
      <ToastProvider>
        <AtendimentoDetail atendimento={atendimento} responsaveis={[]} onUpdate={vi.fn()} onDelete={vi.fn()} busy={{ update: false, delete: false }} />
      </ToastProvider>
    </QueryClientProvider>,
  )
  await user.selectOptions(screen.getByLabelText('Tipo'), 'servico')
  await user.type(screen.getByLabelText('Serviço'), 'limpeza')
  await user.click(await screen.findByRole('option', { name: /Limpeza de split/ }))
  return user
}

describe('AtendimentoDetail: adicionar itens', () => {
  beforeEach(() => {
    post.mockReset()
    get.mockReset()
    get.mockImplementation(async (url: string) => {
      if (url === '/api/servico/7/sugeridos') return sugeridos
      if (url.startsWith('/api/servico')) return { itens: [servico], pagina: 1, tamanho: 20, total: 1 }
      if (url.startsWith('/api/item')) return []
      if (url.startsWith('/api/configuracao')) return { tipoOperacao: 'Hibrido', controlaEstoque: true }
      throw new Error(`url inesperada: ${url}`)
    })
  })

  // O bug: um POST por material, e a trava contra clique duplo descartava do segundo em diante.
  it('"Adicionar sugeridos" envia todos os materiais num POST só', async () => {
    post.mockResolvedValue({ valorTotal: 140, custoTotal: 0, produtos: [], servicos: [] })
    const user = await comServicoEscolhido()
    await user.click(await screen.findByRole('button', { name: 'Adicionar sugeridos' }))

    expect(await screen.findByText('3 material(is) adicionado(s).')).toBeInTheDocument()
    expect(post).toHaveBeenCalledTimes(1)
    expect(post).toHaveBeenCalledWith('/api/atendimento/3/itens', {
      itens: [
        { produtoId: 1, precoUnitario: 90, quantidade: 1 },
        { produtoId: 2, precoUnitario: 5, quantidade: 2 },
        { produtoId: 3, precoUnitario: 40, quantidade: 1 },
      ],
    })
  })

  it('se a API recusa, mostra o motivo e não diz que adicionou', async () => {
    post.mockRejectedValue(new ApiError(400, "Estoque insuficiente para o produto 'Gás'."))
    const user = await comServicoEscolhido()
    await user.click(await screen.findByRole('button', { name: 'Adicionar sugeridos' }))

    expect(await screen.findByRole('alert')).toHaveTextContent(
      "Nenhum material foi adicionado. Estoque insuficiente para o produto 'Gás'.",
    )
    expect(screen.queryByText(/adicionado\(s\)/)).not.toBeInTheDocument()
  })

  it('empreitada com 3 unidades vira 3 linhas num POST só', async () => {
    post.mockResolvedValue({ valorTotal: 450, custoTotal: 0, produtos: [], servicos: [] })
    const user = await comServicoEscolhido()
    await user.clear(screen.getByLabelText('Qtd.'))
    await user.type(screen.getByLabelText('Qtd.'), '3')
    await user.click(screen.getByRole('button', { name: 'Adicionar item' }))

    expect(await screen.findByText('3 itens adicionados.')).toBeInTheDocument()
    const linha = { servicoId: 7, precoUnitario: 150, quantidade: 1 }
    expect(post).toHaveBeenCalledTimes(1)
    expect(post).toHaveBeenCalledWith('/api/atendimento/3/itens', { itens: [linha, linha, linha] })
  })
})
