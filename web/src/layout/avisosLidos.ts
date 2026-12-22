import type { AgendaItem, AvisosAgenda } from '../types/api'

/**
 * Avisos do sino marcados como lidos. Ficam só neste navegador, por usuário: marcar
 * como lido não mexe no atendimento, que segue pendente até ser concluído ou cancelado.
 */
export interface AvisosLidos {
  chaves: string[]
  /** "Marcar todas": atrasados agendados antes deste instante (ISO) estão lidos, mesmo os que a lista não mostra. */
  atrasadosAntesDe: string | null
}

const NENHUM: AvisosLidos = { chaves: [], atrasadosAntesDe: null }

const armazenamento = (usuarioId: number | string) => `agesto-avisos-lidos-${usuarioId}`

export function lerAvisosLidos(usuarioId: number | string): AvisosLidos {
  try {
    const v = JSON.parse(localStorage.getItem(armazenamento(usuarioId)) ?? 'null') as Partial<AvisosLidos> | null
    return {
      chaves: Array.isArray(v?.chaves) ? v.chaves : [],
      atrasadosAntesDe: typeof v?.atrasadosAntesDe === 'string' ? v.atrasadosAntesDe : null,
    }
  } catch {
    return NENHUM
  }
}

export function salvarAvisosLidos(usuarioId: number | string, lidos: AvisosLidos): void {
  try {
    localStorage.setItem(armazenamento(usuarioId), JSON.stringify(lidos))
  } catch {
    /* sem armazenamento: vale até recarregar a página */
  }
}

type Grupo = 'hoje' | 'atrasado'

// A data e o grupo entram na chave: remarcar, ou o de hoje virar atrasado, é um aviso novo.
const chave = (a: AgendaItem, grupo: Grupo) => `${grupo}:${a.id}:${a.dataAgendada}`

const antesDe = (a: AgendaItem, limite: string | null) =>
  limite !== null && new Date(a.dataAgendada!) < new Date(limite)

export const estaLido = (lidos: AvisosLidos, a: AgendaItem, grupo: Grupo): boolean =>
  lidos.chaves.includes(chave(a, grupo)) || (grupo === 'atrasado' && antesDe(a, lidos.atrasadosAntesDe))

export function contarNaoLidos(lidos: AvisosLidos, { hoje, atrasados, totalAtrasados }: AvisosAgenda) {
  const naoLidos = atrasados.filter((a) => !estaLido(lidos, a, 'atrasado')).length
  // A lista vem do mais recente ao mais antigo e tem teto: se o último dela já é anterior
  // ao limite, os que ficaram de fora também são.
  const ultimo = atrasados.at(-1)
  const foraDaLista = ultimo && antesDe(ultimo, lidos.atrasadosAntesDe) ? 0 : totalAtrasados - atrasados.length
  return {
    hoje: hoje.filter((a) => !estaLido(lidos, a, 'hoje')).length,
    atrasados: naoLidos + foraDaLista,
  }
}

export function marcarLido(lidos: AvisosLidos, a: AgendaItem, grupo: Grupo, avisos: AvisosAgenda): AvisosLidos {
  // Guarda só o que ainda está na lista, para não crescer para sempre.
  const atuais = new Set([
    ...avisos.hoje.map((i) => chave(i, 'hoje')),
    ...avisos.atrasados.map((i) => chave(i, 'atrasado')),
  ])
  return { ...lidos, chaves: [...lidos.chaves.filter((c) => atuais.has(c)), chave(a, grupo)] }
}

export function marcarTodosLidos(avisos: AvisosAgenda, agora = new Date()): AvisosLidos {
  // O dia de hoje fica fora do limite: o que passar de hoje para atrasado avisa de novo.
  const inicioDeHoje = new Date(agora)
  inicioDeHoje.setHours(0, 0, 0, 0)
  return {
    chaves: [...avisos.hoje.map((i) => chave(i, 'hoje')), ...avisos.atrasados.map((i) => chave(i, 'atrasado'))],
    atrasadosAntesDe: inicioDeHoje.toISOString(),
  }
}
