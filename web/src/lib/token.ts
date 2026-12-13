import type { Termos } from '../types/api'

/**
 * Persistência do JWT (MVP; ver nota de segurança no README e a DEC-53). Com
 * "Manter conectado" vai para o localStorage; sem a marca, para o sessionStorage,
 * que o navegador apaga ao fechar a aba (UX-11). O cookie httpOnly espera o
 * domínio próprio (KAN-16).
 */
const KEY = 'agesto_token'

/** Onde está a sessão atual: a pendência de senha e de termos fica junto do token. */
const armazem = (): Storage => (sessionStorage.getItem(KEY) ? sessionStorage : localStorage)

export const getToken = (): string | null => sessionStorage.getItem(KEY) ?? localStorage.getItem(KEY)

/** `manter` só no login; sem ele (token novo da mesma sessão), fica onde já estava. */
export function setToken(token: string, manter?: boolean): void {
  const destino = manter === undefined ? armazem() : manter ? localStorage : sessionStorage
  const outro = destino === localStorage ? sessionStorage : localStorage
  outro.removeItem(KEY)
  destino.setItem(KEY, token)
}

export const clearToken = (): void => {
  for (const s of [localStorage, sessionStorage]) {
    s.removeItem(KEY)
    s.removeItem(KEY_TROCA)
    s.removeItem(KEY_TERMOS)
  }
}

// Pendência de troca de senha (senha provisória). Vive junto do token e some com ele.
const KEY_TROCA = 'agesto_deve_trocar_senha'

export const getDeveTrocarSenha = (): boolean => armazem().getItem(KEY_TROCA) === '1'
export const setDeveTrocarSenha = (valor: boolean): void =>
  valor ? armazem().setItem(KEY_TROCA, '1') : armazem().removeItem(KEY_TROCA)

// Termos a aceitar (B6): versão e links, para a pendência sobreviver ao recarregar.
const KEY_TERMOS = 'agesto_termos_pendentes'

export function getTermosPendentes(): Termos | null {
  try {
    const json = armazem().getItem(KEY_TERMOS)
    return json ? (JSON.parse(json) as Termos) : null
  } catch {
    return null
  }
}

export const setTermosPendentes = (termos: Termos | null): void =>
  termos ? armazem().setItem(KEY_TERMOS, JSON.stringify(termos)) : armazem().removeItem(KEY_TERMOS)
