import { config } from './config'
import { ApiError } from './errors'
import { getToken, clearToken } from './tokenStore'
import { notifySessionExpired, notifyTermosPendentes } from './session'
import { mockFetch } from '@/mocks/handlers'
import type { ApiResponse, Termos } from '@/types/api'

type Method = 'GET' | 'POST'

/**
 * Tempo máximo de espera por resposta (MOB-04). Sem ele, uma conexão meio aberta
 * prendia a sincronização até fechar o app. Folga para o Render Free acordar.
 */
export const TEMPO_LIMITE_MS = 60_000

export interface OpcoesDaChamada {
  /** Espera máxima por esta chamada; padrão {@link TEMPO_LIMITE_MS}. */
  tempoLimiteMs?: number
}

export const MENSAGEM_SEM_RESPOSTA = 'O servidor não respondeu a tempo. Tente de novo.'

async function apiFetch<T>(method: Method, path: string, body?: unknown, opcoes: OpcoesDaChamada = {}): Promise<T> {
  if (config.useMocks) return mockFetch<T>(method, path, body)

  const token = await getToken()
  const controle = new AbortController()
  const limite = setTimeout(() => controle.abort(), opcoes.tempoLimiteMs ?? TEMPO_LIMITE_MS)
  let res: Response
  try {
    res = await fetch(`${config.apiBaseUrl}${path}`, {
      method,
      headers: {
        Accept: 'application/json',
        ...(body ? { 'Content-Type': 'application/json' } : {}),
        ...(token ? { Authorization: `Bearer ${token}` } : {}),
      },
      body: body ? JSON.stringify(body) : undefined,
      signal: controle.signal,
    })
  } catch (e) {
    // Abortado pelo tempo limite: mesmo caminho de "sem resposta" (a pendência fica).
    if (controle.signal.aborted) throw new Error(MENSAGEM_SEM_RESPOSTA)
    throw e
  } finally {
    clearTimeout(limite)
  }

  let env: ApiResponse<T> | null = null
  try {
    env = (await res.json()) as ApiResponse<T>
  } catch {
    env = null
  }

  // 401 com token = sessão expirada -> limpa e invalida o estado de auth
  // (a guarda de rota redireciona pro login). No login não há token, então
  // o 401 ali é tratado como credencial inválida.
  if (res.status === 401 && token) {
    await clearToken()
    notifySessionExpired()
  }

  // 428 = a API exige o aceite dos termos vigentes antes de qualquer outra coisa (SEG-01).
  if (res.status === 428 && token && env?.data) {
    notifyTermosPendentes(env.data as unknown as Termos)
  }

  if (!res.ok || !env?.success) {
    throw new ApiError(res.status, env?.message ?? `Erro ${res.status}`)
  }
  return env.data as T
}

export const api = {
  get: <T>(path: string, opcoes?: OpcoesDaChamada) => apiFetch<T>('GET', path, undefined, opcoes),
  post: <T>(path: string, body: unknown, opcoes?: OpcoesDaChamada) => apiFetch<T>('POST', path, body, opcoes),
}
