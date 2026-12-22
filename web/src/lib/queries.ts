import { useQuery, useQueryClient } from '@tanstack/react-query'
import { api } from './api'
import { periodRange } from './period'
import type { Period } from '../layout/PeriodSwitch'
import type { DashboardResponse, BlocoDashboard, AgendaItem, AvisosAgenda, ProximoAtendimento } from '../types/api'

/**
 * Dashboard do período selecionado. Com `blocos`, a API calcula e devolve só essas partes;
 * se o dashboard inteiro já está em cache (veio da Visão geral), nem vai à rede.
 */
export function useDashboard<B extends BlocoDashboard = BlocoDashboard>(period: Period, blocos?: readonly B[]) {
  const qc = useQueryClient()
  const { de, ate } = periodRange(period)
  const inteiro = () => {
    const estado = blocos && qc.getQueryState<DashboardResponse>(['dashboard', period])
    return estado && !estado.isInvalidated ? estado : undefined
  }
  return useQuery<Pick<DashboardResponse, 'de' | 'ate' | B>>({
    queryKey: blocos ? ['dashboard', period, ...blocos] : ['dashboard', period],
    queryFn: () =>
      api.get(
        `/api/metrics/dashboard?de=${encodeURIComponent(de)}&ate=${encodeURIComponent(ate)}` +
          (blocos ? `&blocos=${blocos.join(',')}` : ''),
      ),
    initialData: () => inteiro()?.data,
    initialDataUpdatedAt: () => inteiro()?.dataUpdatedAt,
  })
}

/**
 * Agenda de um mês com histórico: o que foi agendado e o que foi registrado sem
 * agendamento (no dia do registro). Um mês por vez, dentro do teto de 62 dias da API.
 */
export function useAgendaDoMes(de: string, ate: string) {
  return useQuery({
    queryKey: ['agenda', 'mes', de, ate],
    queryFn: () =>
      api.get<AgendaItem[]>(
        `/api/atendimento/agenda?de=${encodeURIComponent(de)}&ate=${encodeURIComponent(ate)}&historico=true`,
      ),
  })
}

/** Sino do topo: pendentes de hoje e atrasados. Atualiza a cada 5 minutos e ao voltar à aba. */
export function useAvisos() {
  return useQuery({
    queryKey: ['agenda', 'avisos'],
    queryFn: () => api.get<AvisosAgenda>('/api/atendimento/avisos'),
    refetchInterval: 5 * 60 * 1000,
    refetchOnWindowFocus: true,
  })
}

/** Próximo atendimento pendente agendado (null quando não há), para a Visão geral. */
export function useProximoAtendimento() {
  return useQuery({
    queryKey: ['agenda', 'proximo'],
    queryFn: () => api.get<ProximoAtendimento | null>('/api/atendimento/proximo'),
  })
}
