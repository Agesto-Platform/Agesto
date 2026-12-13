import type { Termos } from '@/types/api'

/**
 * Ponte desacoplada entre o cliente de API e o AuthProvider: em 401 de sessão
 * expirada, o api chama notifySessionExpired() e o AuthProvider (registrado via
 * setOnSessionExpired) limpa o estado de auth, disparando o redirect da guarda.
 */
let handler: (() => void) | null = null

export function setOnSessionExpired(fn: (() => void) | null): void {
  handler = fn
}

export function notifySessionExpired(): void {
  handler?.()
}

/**
 * 428 da API: falta aceitar os termos vigentes (SEG-01). O AuthProvider guarda os
 * termos e a guarda de rota abre a tela de aceite.
 */
let termosHandler: ((termos: Termos) => void) | null = null

export function setOnTermosPendentes(fn: ((termos: Termos) => void) | null): void {
  termosHandler = fn
}

export function notifyTermosPendentes(termos: Termos): void {
  termosHandler?.(termos)
}
