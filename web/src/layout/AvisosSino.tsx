import { useEffect, useRef, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { Icon } from '../components/Icon'
import { useAuth } from '../auth/useAuth'
import { useAvisos } from '../lib/queries'
import { dataCurta, hora } from '../lib/format'
import { chaveDoDia } from '../features/agenda/mapa'
import type { AgendaItem } from '../types/api'
import { contarNaoLidos, estaLido, lerAvisosLidos, marcarLido, marcarTodosLidos, salvarAvisosLidos, type AvisosLidos } from './avisosLidos'

/**
 * Sino do topo: os atendimentos pendentes de hoje e os atrasados (pendentes de dias
 * anteriores que ninguém concluiu nem cancelou). Cada um abre a Agenda no dia dele.
 * Atualiza a cada 5 minutos e ao voltar à aba. O número conta só os não lidos; o que foi
 * marcado como lido continua na lista, apagado, até o atendimento ser resolvido.
 */
export function AvisosSino() {
  const avisos = useAvisos()
  const navigate = useNavigate()
  const usuarioId = useAuth().user?.sub ?? ''
  const [lidos, setLidos] = useState(() => lerAvisosLidos(usuarioId))
  const [aberto, setAberto] = useState(false)
  const wrapRef = useRef<HTMLDivElement>(null)

  // fecha no clique fora e no Esc
  useEffect(() => {
    if (!aberto) return
    const fora = (e: globalThis.MouseEvent) => {
      if (wrapRef.current && !e.composedPath().includes(wrapRef.current)) setAberto(false)
    }
    const esc = (e: KeyboardEvent) => e.key === 'Escape' && setAberto(false)
    document.addEventListener('click', fora)
    document.addEventListener('keydown', esc)
    return () => {
      document.removeEventListener('click', fora)
      document.removeEventListener('keydown', esc)
    }
  }, [aberto])

  const hoje = avisos.data?.hoje ?? []
  const atrasados = avisos.data?.atrasados ?? []
  const totalAtrasados = avisos.data?.totalAtrasados ?? 0
  const dados = { hoje, atrasados, totalAtrasados }
  const naoLidos = contarNaoLidos(lidos, dados)
  const total = naoLidos.hoje + naoLidos.atrasados

  function guardar(novos: AvisosLidos) {
    setLidos(novos)
    salvarAvisosLidos(usuarioId, novos)
  }

  function abrir(a: AgendaItem) {
    setAberto(false)
    navigate(`/agenda?dia=${chaveDoDia(a.dataAgendada!)}`)
  }

  const rotulo =
    hoje.length + totalAtrasados === 0
      ? 'Notificações: nenhum atendimento pendente'
      : total === 0
        ? 'Notificações: todas lidas'
        : `Notificações: ${total} não lida${total === 1 ? '' : 's'} (${naoLidos.hoje} pendente${naoLidos.hoje === 1 ? '' : 's'} hoje, ${naoLidos.atrasados} atrasado${naoLidos.atrasados === 1 ? '' : 's'})`

  function linha(a: AgendaItem, grupo: 'hoje' | 'atrasado') {
    const lido = estaLido(lidos, a, grupo)
    return (
      <div key={a.id} className={`aviso${lido ? ' lido' : ''}`}>
        <button type="button" onClick={() => abrir(a)}>
          <b>{grupo === 'hoje' ? hora(a.dataAgendada!) : dataCurta(a.dataAgendada)}</b>
          <span>
            {a.clienteNome}
            <span className="sub">{a.resumo}</span>
          </span>
        </button>
        <button
          type="button"
          className="aviso-ler"
          disabled={lido}
          aria-label={`${lido ? 'Lida' : 'Marcar como lida'}: ${a.clienteNome}`}
          title={lido ? 'Lida' : 'Marcar como lida'}
          onClick={() => guardar(marcarLido(lidos, a, grupo, dados))}
        >
          <Icon name="check" />
        </button>
      </div>
    )
  }

  return (
    <div className={`avisos-wrap${aberto ? ' open' : ''}`} ref={wrapRef}>
      <button
        className="icon-btn"
        type="button"
        aria-label={rotulo}
        aria-expanded={aberto}
        aria-haspopup="true"
        onClick={() => setAberto((v) => !v)}
      >
        <Icon name="bell" />
        {total > 0 && <span className="badge">{total > 99 ? '99+' : total}</span>}
      </button>
      <div className="avisos" role="dialog" aria-label="Avisos da agenda">
        <div className="avisos-topo">
          <div className="avisos-title">Hoje</div>
          {hoje.length + atrasados.length > 0 && (
            <button
              type="button"
              className="avisos-ler-todas"
              disabled={total === 0}
              onClick={() => guardar(marcarTodosLidos(dados))}
            >
              Marcar todas como lidas
            </button>
          )}
        </div>
        {avisos.isLoading ? (
          <p className="avisos-vazio">Carregando…</p>
        ) : avisos.isError ? (
          <p className="avisos-vazio">Não foi possível carregar os avisos.</p>
        ) : hoje.length === 0 ? (
          <p className="avisos-vazio">Nenhum atendimento pendente hoje.</p>
        ) : (
          hoje.map((a) => linha(a, 'hoje'))
        )}
        {atrasados.length > 0 && (
          <>
            <div className="avisos-title atrasados">
              Atrasados{totalAtrasados > atrasados.length ? ` (${atrasados.length} de ${totalAtrasados})` : ''}
            </div>
            {atrasados.map((a) => linha(a, 'atrasado'))}
          </>
        )}
        <hr />
        <button
          type="button"
          className="avisos-agenda"
          onClick={() => {
            setAberto(false)
            navigate('/agenda')
          }}
        >
          Abrir a agenda
        </button>
      </div>
    </div>
  )
}
