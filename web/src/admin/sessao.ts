import { criarApi } from '../lib/api'
import { decodeJwt, isExpired } from '../auth/jwt'

/**
 * Sessão da área de superadmin (equipe do Agesto). Token guardado numa chave
 * própria: entrar como admin não mexe na sessão do painel do cliente e
 * vice-versa. O backend também separa os dois (audiência diferente no JWT).
 * Fica no sessionStorage (SEG-08): some ao fechar a aba e outras abas do painel
 * não o enxergam; o token vale 8 h.
 */
const KEY = 'agesto_admin_token'

export const getAdminToken = (): string | null => sessionStorage.getItem(KEY)
export const setAdminToken = (token: string): void => {
  // Sessões antigas ficavam no localStorage: sai de lá ao entrar de novo.
  localStorage.removeItem(KEY)
  sessionStorage.setItem(KEY, token)
}
export const clearAdminToken = (): void => {
  sessionStorage.removeItem(KEY)
  localStorage.removeItem(KEY)
}

/**
 * "Lembrar deste dispositivo" (DEC-52): token que dispensa o código do email neste
 * navegador por 30 dias. Não é sessão: sozinho não entra, a senha continua
 * obrigatória. Fica no localStorage porque precisa durar depois de fechar a aba.
 */
const KEY_DISPOSITIVO = 'agesto_admin_dispositivo'

export const getAdminDispositivo = (): string | null => localStorage.getItem(KEY_DISPOSITIVO)
export const setAdminDispositivo = (token: string): void => localStorage.setItem(KEY_DISPOSITIVO, token)
export const clearAdminDispositivo = (): void => localStorage.removeItem(KEY_DISPOSITIVO)

export const adminApi = criarApi({ getToken: getAdminToken, clearToken: clearAdminToken, loginPath: '/admin/login' })

export interface AdminClaims {
  sub?: string
  email?: string
  name?: string
  escopo?: string
  exp?: number
}

/** Admin logado, ou null se não há token válido de plataforma. */
export function adminLogado(): AdminClaims | null {
  const token = getAdminToken()
  if (!token) return null
  const claims = decodeJwt(token) as AdminClaims | null
  if (!claims || isExpired(claims) || claims.escopo !== 'plataforma') {
    clearAdminToken()
    return null
  }
  return claims
}
