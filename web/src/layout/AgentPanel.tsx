import { useEffect, useRef, useState, type FormEvent, type KeyboardEvent } from 'react'
import { Icon, type IconName } from '../components/Icon'
import { Mascote, type MascoteApi } from '../components/Mascote'
import { api, ApiError } from '../lib/api'
import { linkWhatsApp } from '../lib/whatsapp'
import { periodRange } from '../lib/period'
import type { AcaoAgente, AcaoAtendimento, AcaoWhatsApp, AgenteMensagem, AgentePerguntaRequest, AgenteResposta, AgenteUso } from '../types/api'
import { aplicarProposta, mudancas } from './propostas'
import type { Period } from './PeriodSwitch'
import { TextoDoAgente } from './TextoDoAgente'
import { saudacao, useConta } from './useConta'

const CHIPS: [IconName, string][] = [
  ['coins', 'Quanto sobrou este mês?'],
  ['alert', 'Quem está me devendo?'],
  ['file', 'Orçamentos sem resposta'],
  ['calendar', 'O que tenho amanhã?'],
  ['box', 'O que está acabando?'],
]

/** Fala no painel: as do Agente podem trazer rascunhos de WhatsApp (KAN-77) e propostas (DEC-63). */
type Fala = AgenteMensagem & { acoes?: AcaoAgente[] }

/** Quantas falas anteriores vão junto com a pergunta (a API aceita até 10). */
const HISTORICO_MAX = 10

/**
 * Painel do Agente: conversa com a IA (POST /api/agente/perguntar) sobre os
 * números do período escolhido no topo e a agenda dos próximos dias. A
 * conversa vive só aqui no navegador; a API não guarda histórico. Cada
 * empresa tem um limite de perguntas por dia (DEC-21), mostrado no rodapé.
 */
export function AgentPanel({
  period,
  onClose,
  onMascote,
}: {
  period: Period
  onClose: () => void
  /** Recebe o mascote do painel (a abertura pós-login faz ele piscar ao pousar). */
  onMascote?: (api: MascoteApi | null) => void
}) {
  const conta = useConta()
  const [texto, setTexto] = useState('')
  const [mensagens, setMensagens] = useState<Fala[]>([])
  const [pensando, setPensando] = useState(false)
  const [erro, setErro] = useState<string | null>(null)
  const [uso, setUso] = useState<{ limite: number; restantes: number } | null>(null)
  const askRef = useRef<HTMLTextAreaElement>(null)
  const bodyRef = useRef<HTMLDivElement>(null)
  const local = useRef<MascoteApi | null>(null)

  // o mesmo mascote atende a abertura e as reações do painel
  const setMascote = (api: MascoteApi | null) => {
    local.current = api
    onMascote?.(api)
  }

  // quantas perguntas ainda restam hoje (se a API não responder, o painel segue sem o contador)
  useEffect(() => {
    let vivo = true
    api
      .get<AgenteUso>('/api/agente/uso')
      .then((u) => vivo && setUso({ limite: u.limite, restantes: u.restantes }))
      .catch(() => {})
    return () => {
      vivo = false
    }
  }, [])
  const esgotado = uso?.restantes === 0

  // a conversa rola até a fala mais nova
  useEffect(() => {
    const el = bodyRef.current
    if (el) el.scrollTop = el.scrollHeight
  }, [mensagens, pensando, erro])

  const perguntar = async (bruta: string) => {
    const pergunta = bruta.trim()
    if (!pergunta || pensando || esgotado) return

    // a API só recebe papel e texto; os rascunhos ficam aqui no painel
    const historico: AgenteMensagem[] = mensagens.slice(-HISTORICO_MAX).map(({ papel, texto }) => ({ papel, texto }))
    setMensagens([...mensagens, { papel: 'usuario', texto: pergunta }])
    setTexto('')
    setErro(null)
    setPensando(true)
    local.current?.face('dot', 1200)

    try {
      const { de, ate } = periodRange(period)
      const corpo: AgentePerguntaRequest = { pergunta, historico, de, ate }
      const r = await api.post<AgenteResposta>('/api/agente/perguntar', corpo)
      setMensagens((atual) => [...atual, { papel: 'agente', texto: r.resposta, acoes: r.acoes ?? [] }])
      if (r.limiteDiario) setUso({ limite: r.limiteDiario, restantes: r.perguntasRestantes ?? 0 })
      local.current?.face('happy', 1200)
    } catch (e) {
      if (e instanceof ApiError && e.status === 429) setUso((u) => ({ limite: u?.limite ?? 0, restantes: 0 }))
      setErro(e instanceof ApiError ? e.message : 'Não consegui falar com o Agente. Tente de novo.')
      local.current?.face('surprised', 900)
    } finally {
      setPensando(false)
    }
  }

  const enviar = (e: FormEvent) => {
    e.preventDefault()
    void perguntar(texto)
  }

  // Enter envia; Shift+Enter quebra a linha
  const teclar = (e: KeyboardEvent<HTMLTextAreaElement>) => {
    if (e.key === 'Enter' && !e.shiftKey && !e.nativeEvent.isComposing) {
      e.preventDefault()
      void perguntar(texto)
    }
  }

  const novaConversa = () => {
    setMensagens([])
    setErro(null)
    askRef.current?.focus()
  }

  const conversando = mensagens.length > 0

  return (
    <aside className="agent" aria-label="Agente">
      <div className="agent-inner">
        <div className="agent-head">
          <b>Agente</b>
          <span className="badge future">Prévia</span>
          <span className="end">
            {conversando && (
              <button className="icon-btn" type="button" onClick={novaConversa} aria-label="Nova conversa" disabled={pensando}>
                <Icon name="plus" />
              </button>
            )}
            <button className="icon-btn" type="button" onClick={onClose} aria-label="Fechar o Agente">
              <Icon name="x" />
            </button>
          </span>
        </div>
        <div className={conversando ? 'agent-body chat' : 'agent-body'} ref={bodyRef}>
          <div className="orb mascot">
            <Mascote ref={setMascote} />
          </div>
          {!conversando && (
            <>
              <p className="agent-hello">
                {saudacao()}, {conta.nome}
              </p>
              <p className="agent-text">Pergunte sobre o seu negócio: dinheiro, agenda, orçamentos e estoque.</p>
              <div className="chips">
                {CHIPS.map(([ic, txt]) => (
                  <button
                    key={txt}
                    className="chip"
                    type="button"
                    disabled={pensando || esgotado}
                    onMouseEnter={() => local.current?.face('happy', 900)}
                    onClick={() => void perguntar(txt)}
                  >
                    <Icon name={ic} />
                    {txt}
                  </button>
                ))}
              </div>
            </>
          )}
          {conversando && (
            <ol className="agent-msgs" aria-live="polite">
              {mensagens.map((m, i) => (
                <li key={i} className={`msg ${m.papel}`}>
                  <span className="sr-only">{m.papel === 'usuario' ? 'Você:' : 'Agente:'}</span>
                  {m.papel === 'agente' ? <TextoDoAgente texto={m.texto} /> : m.texto}
                  {m.acoes && m.acoes.length > 0 && <Rascunhos acoes={m.acoes} />}
                </li>
              ))}
              {pensando && (
                <li className="msg agente pensando" aria-label="O Agente está pensando">
                  <span />
                  <span />
                  <span />
                </li>
              )}
            </ol>
          )}
          {erro && (
            <p className="agent-erro" role="alert">
              {erro}
            </p>
          )}
          <p className="agent-note">Respostas da IA com base nos números do sistema. Confira antes de decidir.</p>
        </div>
        <form className="composer" onSubmit={enviar}>
          <label className="sr-only" htmlFor="ask">
            Pergunta para o Agente
          </label>
          <textarea
            id="ask"
            ref={askRef}
            rows={2}
            maxLength={500}
            placeholder={esgotado ? 'As perguntas de hoje acabaram. Volte amanhã.' : 'Como posso ajudar hoje?'}
            disabled={esgotado}
            value={texto}
            onChange={(e) => setTexto(e.target.value)}
            onKeyDown={teclar}
            onFocus={() => {
              const r = askRef.current?.getBoundingClientRect()
              if (r) local.current?.lookAt(r.left + 40, r.top + 20).face('dot', 600)
            }}
            onBlur={() => local.current?.free()}
          />
          <div className="row">
            <span aria-live="polite">
              {esgotado
                ? 'Perguntas de hoje esgotadas'
                : uso
                  ? `Enter para enviar · ${uso.restantes} de ${uso.limite} perguntas hoje`
                  : 'Enter para enviar'}
            </span>
            <button className="send" type="submit" aria-label="Enviar" disabled={pensando || esgotado || !texto.trim()}>
              <Icon name="arrowUp" />
            </button>
          </div>
        </form>
      </div>
    </aside>
  )
}

/** O que a IA preparou: rascunhos de WhatsApp e propostas de mudança em atendimentos. */
function Rascunhos({ acoes }: { acoes: AcaoAgente[] }) {
  return (
    <ul className="msg-rascunhos" aria-label="Preparado pelo Agente">
      {acoes.map((a, i) => (
        <li key={i}>{a.tipo === 'atendimento' ? <Proposta acao={a} /> : <RascunhoWhatsApp acao={a} />}</li>
      ))}
    </ul>
  )
}

/**
 * Mensagem de WhatsApp que a IA preparou (KAN-77). Nada é enviado pelo Agesto:
 * o botão abre o WhatsApp do Dono com o texto pronto, para ele revisar e enviar.
 */
function RascunhoWhatsApp({ acao: a }: { acao: AcaoWhatsApp }) {
  const link = linkWhatsApp(a.telefone, a.mensagem)
  return (
    <>
      <p>{a.mensagem}</p>
      {link ? (
        <a className="btn sm" href={link} target="_blank" rel="noopener noreferrer">
          <Icon name="send" />
          Revisar e enviar para {a.clienteNome}
        </a>
      ) : (
        <span className="muted">O telefone de {a.clienteNome} não serve para o WhatsApp. Confira em Clientes.</span>
      )}
    </>
  )
}

type EstadoProposta = { fase: 'aberta' | 'gravando' | 'feita' | 'descartada'; erro?: string }

/**
 * Mudança que a IA propôs num atendimento pendente (DEC-63). Só o clique do Dono
 * grava, e só se o atendimento ainda estiver como na proposta.
 */
function Proposta({ acao }: { acao: AcaoAtendimento }) {
  const [estado, setEstado] = useState<EstadoProposta>({ fase: 'aberta' })

  const confirmar = async () => {
    setEstado({ fase: 'gravando' })
    try {
      await aplicarProposta(acao)
      setEstado({ fase: 'feita' })
    } catch (e) {
      setEstado({ fase: 'aberta', erro: e instanceof Error ? e.message : 'Não consegui gravar. Tente de novo.' })
    }
  }

  return (
    <div className="proposta" aria-label={`Proposta para o atendimento de ${acao.clienteNome}`}>
      <b>
        {acao.clienteNome}
        {acao.servico ? ` · ${acao.servico}` : ''}
      </b>
      <ul>
        {mudancas(acao).map((m) => (
          <li key={m}>{m}</li>
        ))}
      </ul>
      {estado.erro && (
        <span className="erro" role="alert">
          {estado.erro}
        </span>
      )}
      {estado.fase === 'feita' && <span className="ok">Feito. O atendimento foi atualizado.</span>}
      {estado.fase === 'descartada' && <span className="muted">Descartada. Nada mudou.</span>}
      {(estado.fase === 'aberta' || estado.fase === 'gravando') && (
        <div className="acoes">
          <button className="btn sm primary" type="button" onClick={() => void confirmar()} disabled={estado.fase === 'gravando'}>
            <Icon name="check" />
            {estado.fase === 'gravando' ? 'Gravando…' : 'Confirmar'}
          </button>
          <button className="btn sm ghost" type="button" onClick={() => setEstado({ fase: 'descartada' })} disabled={estado.fase === 'gravando'}>
            Descartar
          </button>
        </div>
      )}
    </div>
  )
}
