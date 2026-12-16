import { Fragment, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import type { Atendimento, Cliente, ClienteInput, Orcamento, OrcamentoInput } from '../../types/api'
import { ApiError } from '../../lib/api'
import { Button, SelectField, TextField, brl } from '../../components/ui'
import { ClienteField } from '../../components/CamposDeEscolha'
import { ClienteForm } from '../clientes/ClienteForm'
import { clientesResource } from '../clientes/resource'
import { OrcamentoForm } from '../orcamentos/OrcamentoForm'
import { numero } from '../orcamentos/labels'
import { useConverterOrcamento, useCreateOrcamento, useUpdateStatus } from '../orcamentos/queries'
import { useCreateAtendimento, useUpdateAtendimento } from './queries'
import { responsaveis, useUsuarios } from '../usuarios/queries'
import '../orcamentos/orcamentos.css'
import './assistente.css'

type Etapa = 'cliente' | 'orcamento' | 'atendimento' | 'pronto'

const ETAPAS: { id: Exclude<Etapa, 'pronto'>; label: string }[] = [
  { id: 'cliente', label: 'Cliente' },
  { id: 'orcamento', label: 'Orçamento' },
  { id: 'atendimento', label: 'Atendimento' },
]

function mensagem(e: unknown, padrao: string): string {
  return e instanceof ApiError ? e.message : padrao
}

/**
 * "Novo atendimento" da Visão geral: cliente → orçamento → atendimento numa sequência.
 * Cada etapa salva ao avançar, com as mesmas rotas das telas separadas; fechar no
 * meio deixa o cliente e o orçamento salvos para continuar pelas telas de sempre.
 */
export function NovoAtendimentoAssistente({ onClose }: { onClose: () => void }) {
  const navigate = useNavigate()
  const [etapa, setEtapa] = useState<Etapa>('cliente')
  const [erro, setErro] = useState<string | null>(null)

  // Etapa 1
  const [cliente, setCliente] = useState<Cliente | null>(null)
  const [cadastrando, setCadastrando] = useState(false)
  const criarCliente = clientesResource.useCreate()

  // Etapa 2
  const [orcamento, setOrcamento] = useState<Orcamento | null>(null)
  const [orcamentoSalvoParaDepois, setOrcamentoSalvoParaDepois] = useState(false)
  const criarOrcamento = useCreateOrcamento()

  // Etapa 3
  const usuarios = useUsuarios()
  const [responsavel, setResponsavel] = useState('')
  const [agenda, setAgenda] = useState('')
  const [aprovado, setAprovado] = useState(false)
  const [atendimento, setAtendimento] = useState<Atendimento | { id: number } | null>(null)
  const [concluindo, setConcluindo] = useState(false)
  const aprovar = useUpdateStatus()
  const converter = useConverterOrcamento()
  const criarAtendimento = useCreateAtendimento()
  const atualizarAtendimento = useUpdateAtendimento()

  function ir(proxima: Etapa) {
    setErro(null)
    setEtapa(proxima)
  }

  function salvarCliente(input: ClienteInput) {
    setErro(null)
    criarCliente.mutate(input, {
      onSuccess: (novo) => {
        setCliente(novo)
        setCadastrando(false)
        ir('orcamento')
      },
      onError: (e) => setErro(mensagem(e, 'Não foi possível cadastrar o cliente.')),
    })
  }

  function salvarOrcamento(input: OrcamentoInput, depois: boolean) {
    setErro(null)
    criarOrcamento.mutate(input, {
      onSuccess: (novo) => {
        setOrcamento(novo)
        if (depois) {
          setOrcamentoSalvoParaDepois(true)
          ir('pronto')
        } else {
          ir('atendimento')
        }
      },
      onError: (e) => setErro(mensagem(e, 'Não foi possível salvar o orçamento.')),
    })
  }

  async function concluir() {
    if (!cliente) return
    setErro(null)
    setConcluindo(true)
    const dataAgendada = agenda ? new Date(agenda).toISOString() : null
    const responsavelId = responsavel ? Number(responsavel) : null
    try {
      // Cada passo guarda o que já foi feito: tentar de novo depois de um erro
      // não aprova nem converte duas vezes.
      let at = atendimento
      if (orcamento) {
        if (!aprovado) {
          await aprovar.mutateAsync({ id: orcamento.id, status: 'Aprovado' })
          setAprovado(true)
        }
        if (!at) {
          at = await converter.mutateAsync(orcamento.id)
          setAtendimento(at)
        }
        if (dataAgendada || responsavelId) {
          await atualizarAtendimento.mutateAsync({
            id: at.id,
            body: { status: 'Pendente', dataAgendada, responsavelId },
          })
        }
      } else if (!at) {
        at = await criarAtendimento.mutateAsync({ clienteId: cliente.id, status: 'Pendente', dataAgendada, responsavelId })
        setAtendimento(at)
      }
      ir('pronto')
    } catch (e) {
      setErro(mensagem(e, 'Não foi possível criar o atendimento.'))
    } finally {
      setConcluindo(false)
    }
  }

  function abrirAtendimento() {
    if (!atendimento) return
    onClose()
    navigate('/atendimentos', { state: { abrir: atendimento.id } })
  }

  function abrirOrcamentos() {
    onClose()
    navigate('/orcamentos')
  }

  const idxAtual = etapa === 'pronto' ? ETAPAS.length : ETAPAS.findIndex((e) => e.id === etapa)
  const nomeResponsavel =
    responsavel === '' ? 'Você' : (usuarios.data?.find((u) => String(u.id) === responsavel)?.nome ?? '—')

  return (
    <div className="wizard">
      <div className="steps wizard-steps" aria-label="Etapas">
        {ETAPAS.map((e, i) => {
          const pulada = e.id === 'orcamento' && etapa !== 'orcamento' && i < idxAtual && !orcamento
          return (
            <Fragment key={e.id}>
              {i > 0 && <span className="line" />}
              <span
                className={`s${i < idxAtual ? ' done' : i === idxAtual ? ' now' : ''}`}
                aria-current={i === idxAtual ? 'step' : undefined}
              >
                <i>{i < idxAtual ? (pulada ? '–' : '✓') : i + 1}</i>
                {e.label}
                {pulada && <span className="sub"> (pulado)</span>}
              </span>
            </Fragment>
          )
        })}
      </div>

      {etapa === 'cliente' &&
        (cadastrando ? (
          <>
            <p className="wizard-lead">Cadastre o cliente. Depois de salvar, você segue para o orçamento.</p>
            <ClienteForm
              initial={null}
              onSubmit={salvarCliente}
              submitting={criarCliente.isPending}
              serverError={erro}
              onCancel={() => {
                setErro(null)
                setCadastrando(false)
              }}
            />
          </>
        ) : (
          <>
            <div className="form">
              <p className="wizard-lead">Para quem é o atendimento?</p>
              <ClienteField value={cliente} onChange={setCliente} />
              <div>
                <Button size="sm" icon="plus" onClick={() => setCadastrando(true)}>
                  Cadastrar novo cliente
                </Button>
              </div>
            </div>
            <div className="form-actions">
              <Button variant="ghost" onClick={onClose}>
                Cancelar
              </Button>
              <Button variant="primary" icon="right" onClick={() => ir('orcamento')} disabled={!cliente}>
                Continuar
              </Button>
            </div>
          </>
        ))}

      {etapa === 'orcamento' && cliente && (
        <>
          <p className="wizard-lead">
            Orçamento para <b>{cliente.nome}</b>. Se o cliente já aprovou, continue para agendar.
          </p>
          {orcamento ? (
            <>
              <div className="form">
                <dl className="kv">
                  <dt>Orçamento</dt>
                  <dd>{numero(orcamento.id)} (já salvo)</dd>
                  <dt>Total</dt>
                  <dd className="strong">{brl(orcamento.valorTotal, true)}</dd>
                </dl>
              </div>
              <div className="form-actions">
                <Button variant="ghost" icon="left" onClick={() => ir('cliente')}>
                  Voltar
                </Button>
                <Button variant="primary" icon="right" onClick={() => ir('atendimento')}>
                  Continuar
                </Button>
              </div>
            </>
          ) : (
            <OrcamentoForm
              clienteInicial={cliente}
              onSubmit={(input) => salvarOrcamento(input, false)}
              submitting={criarOrcamento.isPending}
              serverError={erro}
              onCancel={() => ir('cliente')}
              assistente={{
                onSalvarDepois: (input) => salvarOrcamento(input, true),
                onPular: () => ir('atendimento'),
              }}
            />
          )}
        </>
      )}

      {etapa === 'atendimento' && cliente && (
        <>
          <div className="form">
            {erro && (
              <p className="form-error" role="alert" style={{ margin: 0 }}>
                {erro}
              </p>
            )}
            <dl className="kv">
              <dt>Cliente</dt>
              <dd>{cliente.nome}</dd>
              <dt>Orçamento</dt>
              <dd>
                {orcamento
                  ? `${numero(orcamento.id)} · ${brl(orcamento.valorTotal, true)} (será aprovado e convertido)`
                  : 'Sem orçamento: os itens entram no detalhe do atendimento.'}
              </dd>
            </dl>
            <SelectField
              label="Responsável"
              value={responsavel}
              onChange={setResponsavel}
              hint="O atendimento aparece na agenda do app de quem for o responsável."
              options={[
                { value: '', label: 'Eu mesmo' },
                ...responsaveis(usuarios.data).map((u) => ({
                  value: String(u.id),
                  label: u.nome + (u.perfil === 'Dono' ? ' (dono)' : ''),
                })),
              ]}
            />
            <TextField label="Agendar para (opcional)" type="datetime-local" value={agenda} onChange={setAgenda} />
          </div>
          <div className="form-actions">
            <Button
              variant="ghost"
              icon="left"
              onClick={() => ir('orcamento')}
              disabled={concluindo || atendimento !== null}
            >
              Voltar
            </Button>
            <Button variant="primary" icon="check" onClick={concluir} disabled={concluindo}>
              {concluindo ? 'Criando…' : 'Criar atendimento'}
            </Button>
          </div>
        </>
      )}

      {etapa === 'pronto' && cliente && (
        <>
          <div className="form">
            <p className="wizard-done">
              {orcamentoSalvoParaDepois ? 'Orçamento salvo.' : 'Atendimento criado.'}
            </p>
            <dl className="kv">
              <dt>Cliente</dt>
              <dd>{cliente.nome}</dd>
              {orcamento && (
                <>
                  <dt>Orçamento</dt>
                  <dd>
                    {numero(orcamento.id)} · {brl(orcamento.valorTotal, true)}
                    {orcamentoSalvoParaDepois ? ' (rascunho)' : ' (aprovado)'}
                  </dd>
                </>
              )}
              {atendimento && (
                <>
                  <dt>Responsável</dt>
                  <dd>{nomeResponsavel}</dd>
                  <dt>Agendado para</dt>
                  <dd>{agenda ? new Date(agenda).toLocaleString('pt-BR', { dateStyle: 'short', timeStyle: 'short' }) : 'Sem data'}</dd>
                </>
              )}
            </dl>
            {orcamentoSalvoParaDepois ? (
              <p className="hint" style={{ margin: 0 }}>
                Quando o cliente aprovar, abra o orçamento em Orçamentos e use “Converter em atendimento”.
              </p>
            ) : (
              !orcamento && (
                <p className="hint" style={{ margin: 0 }}>
                  Adicione os serviços e materiais no detalhe do atendimento.
                </p>
              )
            )}
          </div>
          <div className="form-actions">
            <Button variant="ghost" onClick={onClose}>
              Fechar
            </Button>
            {orcamentoSalvoParaDepois ? (
              <Button variant="primary" onClick={abrirOrcamentos}>
                Ver orçamentos
              </Button>
            ) : (
              <Button variant="primary" onClick={abrirAtendimento}>
                Abrir atendimento
              </Button>
            )}
          </div>
        </>
      )}
    </div>
  )
}
