import { afterEach, describe, expect, it, vi } from 'vitest'
import { ApiError, criarApi } from './api'

const TERMOS = { versao: '2026-12', urlTermos: 'https://agesto.test/termos', urlPrivacidade: null }

function resposta(status: number, corpo: unknown) {
  return Promise.resolve(new Response(JSON.stringify(corpo), { status, headers: { 'Content-Type': 'application/json' } }))
}

function sessao(token: string | null) {
  return {
    getToken: () => token,
    clearToken: vi.fn(),
    loginPath: '/login',
    aoPedirTermos: vi.fn(),
  }
}

afterEach(() => vi.unstubAllGlobals())

describe('api: termos pendentes (SEG-01)', () => {
  it('428 com sessão entrega os termos para a tela de aceite e falha a chamada', async () => {
    vi.stubGlobal('fetch', vi.fn(() => resposta(428, { success: false, message: 'Aceite os termos.', data: TERMOS, errors: [] })))
    const s = sessao('tok')

    const erro = await criarApi(s).get('/api/cliente').catch((e: unknown) => e)

    expect(erro).toBeInstanceOf(ApiError)
    expect((erro as ApiError).status).toBe(428)
    expect(s.aoPedirTermos).toHaveBeenCalledWith(TERMOS)
    expect(s.clearToken).not.toHaveBeenCalled()
  })

  it('outros erros não pedem os termos', async () => {
    vi.stubGlobal('fetch', vi.fn(() => resposta(403, { success: false, message: 'Sem permissão.', data: null, errors: [] })))
    const s = sessao('tok')

    await criarApi(s).get('/api/cliente').catch(() => undefined)

    expect(s.aoPedirTermos).not.toHaveBeenCalled()
  })
})

describe('api: mensagem do envelope de erro (SEG-06)', () => {
  it('mostra a mensagem que a API mandou no envelope', async () => {
    vi.stubGlobal('fetch', vi.fn(() => resposta(405, { success: false, message: 'Método não permitido para esta rota.', data: null, errors: [] })))

    const erro = (await criarApi(sessao('tok')).get('/api/x').catch((e: unknown) => e)) as ApiError

    expect(erro.message).toBe('Método não permitido para esta rota.')
  })
})
