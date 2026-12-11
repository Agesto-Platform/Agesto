import { getToken, clearToken, setTermosPendentes } from './token'
import type { ApiResponse, Termos } from '../types/api'

const BASE = import.meta.env.VITE_API_BASE_URL ?? ''

/** Erro de API com status HTTP e mensagens do envelope. */
export class ApiError extends Error {
  status: number
  errors: string[]

  constructor(status: number, message: string, errors: string[] = []) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.errors = errors
  }
}

/** De onde vem o token e para onde ir quando a sessão cai. */
interface Sessao {
  getToken: () => string | null
  clearToken: () => void
  loginPath: string
  /** 428: falta aceitar os termos vigentes (SEG-01). Recebe os termos que a API mandou. */
  aoPedirTermos?: (termos: Termos) => void
}

/**
 * Faz a chamada, injeta o Bearer, desembrulha o { success, data } e normaliza
 * erros. Em 401, limpa o token e redireciona pro login.
 */
async function apiFetch<T>(sessao: Sessao, path: string, init: RequestInit = {}): Promise<T> {
  const headers = new Headers(init.headers)
  headers.set('Accept', 'application/json')
  if (init.body && !(init.body instanceof FormData) && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json')
  }
  const token = sessao.getToken()
  if (token) headers.set('Authorization', `Bearer ${token}`)

  const res = await fetch(`${BASE}${path}`, { ...init, headers })

  let body: ApiResponse<T> | null = null
  try {
    body = (await res.json()) as ApiResponse<T>
  } catch {
    body = null
  }

  // 401 com token = sessão expirada -> limpa e volta pro login.
  // No login não há token; ali 401 significa credenciais inválidas (mensagem do corpo).
  if (res.status === 401 && token) {
    sessao.clearToken()
    if (window.location.pathname !== sessao.loginPath) {
      window.location.assign(sessao.loginPath)
    }
  }

  // 428 = a API exige o aceite dos termos vigentes antes de qualquer outra coisa (SEG-01).
  if (res.status === 428 && token && body?.data && sessao.aoPedirTermos) {
    sessao.aoPedirTermos(body.data as unknown as Termos)
  }

  if (!res.ok || !body?.success) {
    throw new ApiError(
      res.status,
      body?.message ?? `Erro ${res.status}`,
      body?.errors ?? [],
    )
  }

  return body.data as T
}

/** Cliente da API para uma sessão (painel do cliente ou área de superadmin). */
export function criarApi(sessao: Sessao) {
  return {
    get: <T>(path: string) => apiFetch<T>(sessao, path),
    post: <T>(path: string, data: unknown) =>
      apiFetch<T>(sessao, path, { method: 'POST', body: JSON.stringify(data) }),
    /** Formulário com arquivos (multipart): o navegador põe o Content-Type com o boundary. */
    postForm: <T>(path: string, form: FormData) => apiFetch<T>(sessao, path, { method: 'POST', body: form }),
    put: <T>(path: string, data: unknown) =>
      apiFetch<T>(sessao, path, { method: 'PUT', body: JSON.stringify(data) }),
    del: <T>(path: string) => apiFetch<T>(sessao, path, { method: 'DELETE' }),
  }
}

/** Guarda os termos pedidos pela API e abre a tela de aceite (a guarda de rota lê de lá). */
function pedirTermos(termos: Termos) {
  setTermosPendentes(termos)
  if (window.location.pathname !== '/aceitar-termos') window.location.assign('/aceitar-termos')
}

export const api = criarApi({ getToken, clearToken, loginPath: '/login', aoPedirTermos: pedirTermos })
