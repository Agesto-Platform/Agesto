import { afterEach, beforeEach, describe, expect, it, jest } from '@jest/globals'
import { api, MENSAGEM_SEM_RESPOSTA } from './api'
import { config } from './config'
import { setOnTermosPendentes } from './session'
import { ApiError } from './errors'

// Sessão aberta: o token do aparelho (SecureStore) fica fora do teste.
jest.mock('./tokenStore', () => ({
  getToken: async () => 'tok',
  setToken: async () => undefined,
  clearToken: async () => undefined,
}))

// Cliente HTTP contra um fetch simulado (sem o modo mock), para o tempo limite (MOB-04)
// e o pedido de aceite dos termos (SEG-01).
const original = { useMocks: config.useMocks, fetch: globalThis.fetch }

function resposta(status: number, corpo: unknown) {
  return Promise.resolve({ status, ok: status >= 200 && status < 300, json: () => Promise.resolve(corpo) } as Response)
}

beforeEach(() => {
  config.useMocks = false
})

afterEach(() => {
  config.useMocks = original.useMocks
  globalThis.fetch = original.fetch
  setOnTermosPendentes(null)
})

describe('api: tempo limite (MOB-04)', () => {
  it('desiste da chamada que não responde e avisa', async () => {
    globalThis.fetch = jest.fn((_url: unknown, init?: RequestInit) =>
      new Promise<Response>((_resolve, reject) => {
        init?.signal?.addEventListener('abort', () => reject(new Error('AbortError')))
      }),
    ) as typeof fetch

    await expect(api.get('/api/sync/carga', { tempoLimiteMs: 20 })).rejects.toThrow(MENSAGEM_SEM_RESPOSTA)
  })

  it('resposta dentro do prazo segue normal', async () => {
    globalThis.fetch = jest.fn(() => resposta(200, { success: true, message: '', data: { ok: 1 }, errors: [] })) as typeof fetch
    await expect(api.get('/api/x', { tempoLimiteMs: 1_000 })).resolves.toEqual({ ok: 1 })
  })
})

describe('api: termos pendentes (SEG-01)', () => {
  it('428 entrega os termos ao AuthProvider e falha a chamada', async () => {
    const termos = { versao: '2026-12', urlTermos: 'https://agesto.test/termos', urlPrivacidade: null }
    globalThis.fetch = jest.fn(() => resposta(428, { success: false, message: 'Aceite os termos.', data: termos, errors: [] })) as typeof fetch
    const aoPedir = jest.fn()
    setOnTermosPendentes(aoPedir)

    const erro = await api.get('/api/sync/carga').catch((e: unknown) => e)

    expect(erro).toBeInstanceOf(ApiError)
    expect((erro as ApiError).status).toBe(428)
    expect(aoPedir).toHaveBeenCalledWith(termos)
  })
})
