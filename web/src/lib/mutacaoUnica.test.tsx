import type { ReactNode } from 'react'
import { describe, expect, it, vi } from 'vitest'
import { act, renderHook, waitFor } from '@testing-library/react'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { useMutacaoUnica } from './mutacaoUnica'

function montar() {
  const qc = new QueryClient({ defaultOptions: { mutations: { retry: false } } })
  const wrapper = ({ children }: { children: ReactNode }) => (
    <QueryClientProvider client={qc}>{children}</QueryClientProvider>
  )
  let liberar: (v: string) => void = () => undefined
  const mutationFn = vi.fn(
    (nome: string) =>
      new Promise<string>((resolve) => {
        liberar = () => resolve(`criado ${nome}`)
      }),
  )
  const { result } = renderHook(() => useMutacaoUnica({ mutationFn }), { wrapper })
  return { result, mutationFn, liberar: () => liberar('') }
}

describe('useMutacaoUnica (UX-01)', () => {
  it('duplo clique: o segundo mutate antes de o primeiro terminar é ignorado', async () => {
    const { result, mutationFn, liberar } = montar()
    const aoCriar = vi.fn()

    act(() => {
      // Os dois cliques chegam antes de o isPending virar true na tela.
      result.current.mutate('Filtro', { onSuccess: aoCriar })
      result.current.mutate('Filtro', { onSuccess: aoCriar })
    })
    await waitFor(() => expect(mutationFn).toHaveBeenCalledTimes(1))

    await act(async () => liberar())
    await waitFor(() => expect(aoCriar).toHaveBeenCalledTimes(1))
    expect(mutationFn).toHaveBeenCalledTimes(1)
  })

  it('depois que o envio termina, um novo envio passa', async () => {
    const { result, mutationFn, liberar } = montar()

    act(() => result.current.mutate('Primeiro'))
    await waitFor(() => expect(mutationFn).toHaveBeenCalledTimes(1))
    await act(async () => liberar())
    await waitFor(() => expect(result.current.isSuccess).toBe(true))

    act(() => result.current.mutate('Segundo'))
    await waitFor(() => expect(mutationFn).toHaveBeenCalledTimes(2))
    expect(mutationFn.mock.calls[1][0]).toBe('Segundo')
  })

  it('mutateAsync repetido devolve o mesmo envio, e um erro libera a trava', async () => {
    const qc = new QueryClient({ defaultOptions: { mutations: { retry: false } } })
    const wrapper = ({ children }: { children: ReactNode }) => (
      <QueryClientProvider client={qc}>{children}</QueryClientProvider>
    )
    const mutationFn = vi.fn().mockRejectedValueOnce(new Error('falhou')).mockResolvedValueOnce('ok')
    const { result } = renderHook(() => useMutacaoUnica<string, Error, string>({ mutationFn }), { wrapper })

    let a!: Promise<string>
    let b!: Promise<string>
    act(() => {
      a = result.current.mutateAsync('x')
      b = result.current.mutateAsync('x')
    })
    expect(b).toBe(a)
    await expect(a).rejects.toThrow('falhou')
    expect(mutationFn).toHaveBeenCalledTimes(1)

    await expect(result.current.mutateAsync('x')).resolves.toBe('ok')
    expect(mutationFn).toHaveBeenCalledTimes(2)
  })
})
