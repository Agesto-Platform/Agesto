import { describe, it, expect, vi, beforeEach } from 'vitest'
import { renderHook, waitFor } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import type { ReactNode } from 'react'
import { useDashboard } from './queries'

const get = vi.hoisted(() => vi.fn())
vi.mock('./api', async (original) => ({
  ...(await original<typeof import('./api')>()),
  api: { get, post: vi.fn(), put: vi.fn(), del: vi.fn() },
}))

const inteiro = { de: '', ate: '', rentabilidade: {}, vendas: {}, servicos: {}, estoque: { giro: [] } }

describe('useDashboard com blocos', () => {
  let qc: QueryClient
  const wrapper = ({ children }: { children: ReactNode }) => <QueryClientProvider client={qc}>{children}</QueryClientProvider>

  beforeEach(() => {
    qc = new QueryClient({ defaultOptions: { queries: { retry: false, staleTime: 30_000 } } })
    get.mockReset()
    get.mockResolvedValue({ de: '', ate: '', estoque: { giro: [] }, vendas: {} })
  })

  it('pede à API só os blocos da tela', async () => {
    const { result } = renderHook(() => useDashboard('mes', ['estoque', 'vendas']), { wrapper })
    await waitFor(() => expect(result.current.data).toBeDefined())
    expect(get).toHaveBeenCalledTimes(1)
    expect(get.mock.calls[0]![0]).toMatch(/&blocos=estoque,vendas$/)
  })

  it('aproveita o dashboard inteiro que já está em cache, sem ir à rede', () => {
    qc.setQueryData(['dashboard', 'mes'], inteiro)
    const { result } = renderHook(() => useDashboard('mes', ['estoque', 'vendas']), { wrapper })
    expect(result.current.data).toEqual(inteiro)
    expect(get).not.toHaveBeenCalled()
  })

  it('não aproveita o que já foi invalidado por uma alteração', async () => {
    qc.setQueryData(['dashboard', 'mes'], inteiro)
    await qc.invalidateQueries({ queryKey: ['dashboard'] })
    renderHook(() => useDashboard('mes', ['estoque', 'vendas']), { wrapper })
    await waitFor(() => expect(get).toHaveBeenCalledTimes(1))
  })
})
