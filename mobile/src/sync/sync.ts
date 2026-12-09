import { api, MENSAGEM_SEM_RESPOSTA } from '@/lib/api'
import { db } from '@/db/instance'
import { saveConfig } from '@/lib/appConfig'
import { saveSugeridos } from '@/lib/sugeridos'
import { agendarAvisosDoDia } from '@/lib/avisosDoDia'
import { ApiError } from '@/lib/errors'
import { iniciarEnvio, terminarEnvio } from './emEnvio'
import { uuid } from '@/lib/uuid'
import type { LocalAtendimento, LocalDb, PendingCliente, PendingServico } from '@/db/types'
import type {
  AgendaItem,
  SyncCargaResponse,
  SyncDescargaRequest,
  SyncDescargaResponse,
} from '@/types/api'

export interface CargaResult {
  clientes: number
  produtos: number
  servicos: number
  /** Itens de agenda que vieram na Carga; null se a API não mandou (versão anterior). */
  agenda: number | null
}

export interface SyncResult extends CargaResult {
  agenda: number
}

/** Quando a última Carga foi feita (sincronizadoEm do servidor); base da incremental. */
const META_CARGA = 'cargaEm'
/** Rede de segurança: depois disso a Carga volta a ser completa. */
export const CARGA_COMPLETA_A_CADA_MS = 7 * 24 * 60 * 60 * 1000

/**
 * Carga: puxa dados de referência do servidor e grava no banco local.
 * `database` é injetável (default = singleton por plataforma) — testes passam
 * o adapter de memória diretamente.
 *
 * Incremental (PERF-01): com uma Carga recente, pede só o que mudou desde ela
 * (`ultimaSincronizacao`) e aplica linha a linha, apagando os ids que o servidor
 * diz que foram excluídos. Sem Carga anterior, depois de 7 dias ou se a API não
 * mandar a lista de excluídos (versão anterior), refaz a completa, que substitui
 * as tabelas inteiras. Os contadores são do que veio nesta Carga.
 */
export async function carga(database: LocalDb = db, agora = Date.now()): Promise<CargaResult> {
  const cargaEm = await database.getMeta(META_CARGA)
  if (cargaEm !== null && agora - (Date.parse(cargaEm) || 0) < CARGA_COMPLETA_A_CADA_MS) {
    const delta = await api.get<SyncCargaResponse>(
      `/api/sync/carga?ultimaSincronizacao=${encodeURIComponent(cargaEm)}`,
    )
    if (delta.removidos) {
      await database.mergeClientes(delta.clientes, delta.removidos.clientes)
      await database.mergeProdutos(delta.produtos, delta.removidos.produtos)
      await database.mergeServicos(delta.servicos, delta.removidos.servicos)
      return concluir(database, delta)
    }
  }

  const data = await api.get<SyncCargaResponse>('/api/sync/carga')
  await database.saveClientes(data.clientes)
  await database.saveProdutos(data.produtos)
  await database.saveServicos(data.servicos)
  return concluir(database, data)
}

/** Configuração, kits, agenda e histórico vêm inteiros nas duas Cargas (são pequenos). */
async function concluir(database: LocalDb, data: SyncCargaResponse): Promise<CargaResult> {
  if (data.configuracao) {
    await saveConfig(database, data.configuracao)
  }
  await saveSugeridos(database, data.sugeridos ?? [])
  if (data.agenda) await database.saveAgenda(data.agenda)
  if (data.historico) await database.saveHistorico(data.historico)
  await database.setMeta('lastSync', data.sincronizadoEm)
  await database.setMeta(META_CARGA, data.sincronizadoEm)

  return {
    clientes: data.clientes.length,
    produtos: data.produtos.length,
    servicos: data.servicos.length,
    agenda: data.agenda ? data.agenda.length : null,
  }
}

/**
 * Busca a agenda (GET /api/atendimento/agenda) e cacheia local. Só para API
 * antiga: a Carga atual já traz a agenda (e o histórico) no mesmo pedido.
 */
export async function syncAgenda(database: LocalDb = db): Promise<number> {
  const items = await api.get<AgendaItem[]>('/api/atendimento/agenda')
  await database.saveAgenda(items)
  return items.length
}

/** Sincronização inicial (login): dados de referência, agenda e histórico num pedido só. */
export async function initialSync(database: LocalDb = db): Promise<SyncResult> {
  const c = await carga(database)
  const agenda = c.agenda ?? (await syncAgenda(database))
  // Com a agenda nova no aparelho, refaz os avisos do dia (7h; ou agora, uma vez por dia).
  await agendarAvisosDoDia(database)
  return { ...c, agenda }
}

const RECUSAS = 'recusas'

/** Motivo da recusa no último envio, pelo uuid (minúsculo) do que o servidor recusou. */
export type Recusas = Record<string, string>

export async function getRecusas(database: LocalDb = db): Promise<Recusas> {
  const raw = await database.getMeta(RECUSAS)
  if (!raw) return {}
  try {
    return JSON.parse(raw) as Recusas
  } catch {
    return {}
  }
}

const maiuscula = (s: string) => s.charAt(0).toUpperCase() + s.slice(1)

/**
 * Por que o atendimento não entrou no último envio, ou null (I2). Quando quem
 * não entrou foi o cliente ou o serviço novo dele, mostra esse motivo, que é o
 * que o agente precisa corrigir.
 */
export function motivoDaRecusa(
  a: Pick<LocalAtendimento, 'uuid' | 'clienteUuid' | 'itensServico'>,
  recusas: Recusas,
): string | null {
  const cliente = a.clienteUuid ? recusas[a.clienteUuid.toLowerCase()] : undefined
  if (cliente) return `Cliente não aceito: ${cliente}`
  for (const it of a.itensServico) {
    const servico = it.servicoUuid ? recusas[it.servicoUuid.toLowerCase()] : undefined
    if (servico) return `Serviço novo não aceito: ${servico}`
  }
  const proprio = recusas[a.uuid.toLowerCase()]
  return proprio ? maiuscula(proprio) : null
}

export interface DescargaResult {
  clientesImportados: number
  servicosImportados: number
  atendimentosImportados: number
  /** Atendimentos do servidor (ex.: agendados pelo Dono) concluídos no app. */
  conclusoesImportadas: number
  erros: string[]
}

/**
 * O servidor recusa conclusão com item sem uuid ("Item sem identificador."). Versões
 * anteriores do app apagavam esse uuid ao religar um serviço criado offline (MOB-02),
 * e a conclusão ficava recusada para sempre. Repõe um uuid novo e grava antes do
 * envio, para o reenvio usar sempre o mesmo.
 */
async function reporUuidsDosItens(database: LocalDb, pendentes: LocalAtendimento[]): Promise<LocalAtendimento[]> {
  const resultado: LocalAtendimento[] = []
  for (const a of pendentes) {
    const semUuid = (i: { uuid?: string }) => !i.uuid
    if (!a.existente || (!a.itensProduto.some(semUuid) && !a.itensServico.some(semUuid))) {
      resultado.push(a)
      continue
    }
    const reparado: LocalAtendimento = {
      ...a,
      itensProduto: a.itensProduto.map((i) => (i.uuid ? i : { ...i, uuid: uuid() })),
      itensServico: a.itensServico.map((i) => (i.uuid ? i : { ...i, uuid: uuid() })),
    }
    await database.addAtendimento(reparado)
    resultado.push(reparado)
  }
  return resultado
}

/**
 * Tamanho de cada leva da Descarga (API-05): bem abaixo dos limites da API
 * (500 clientes, 100 serviços, 500 atendimentos e 1 MB por chamada). Com muita
 * coisa acumulada offline, o envio sai em várias levas em vez de ser recusado inteiro.
 */
export const LOTE_DESCARGA = { clientes: 100, servicos: 50, atendimentos: 100, bytes: 400 * 1024 }

/** Fatia em levas de até `maximo` itens e `bytes` de JSON (um item maior que o teto vai sozinho). */
export function fatiar<T>(itens: T[], maximo: number, bytes: number): T[][] {
  const levas: T[][] = []
  let atual: T[] = []
  let tamanho = 0
  for (const item of itens) {
    const t = JSON.stringify(item).length
    if (atual.length > 0 && (atual.length >= maximo || tamanho + t > bytes)) {
      levas.push(atual)
      atual = []
      tamanho = 0
    }
    atual.push(item)
    tamanho += t
  }
  if (atual.length > 0) levas.push(atual)
  return levas
}

const corpoCliente = (c: PendingCliente) => ({
  uuid: c.uuid, nome: c.nome, telefone: c.telefone, cpf: c.cpf, logradouro: c.logradouro,
  numero: c.numero, bairro: c.bairro, cidade: c.cidade, cep: c.cep,
})

const corpoServico = (s: PendingServico) => ({
  uuid: s.uuid, descricao: s.descricao, tipoCobranca: s.tipoCobranca,
  valorHora: s.valorHora, valorEmpreitada: s.valorEmpreitada,
})

const corpoAtendimento = (a: LocalAtendimento) => ({
  uuid: a.uuid, dataRegistro: a.dataRegistro, dataAgendada: a.dataAgendada,
  status: a.status, clienteId: a.clienteId, clienteUuid: a.clienteUuid ?? null,
  itensProduto: a.itensProduto, itensServico: a.itensServico,
})

const corpoConclusao = (a: LocalAtendimento) => ({
  uuid: a.uuid, status: a.status, itensProduto: a.itensProduto, itensServico: a.itensServico,
})

/** Uma leva da Descarga, com as quatro listas presentes. */
type Leva = Required<SyncDescargaRequest>

/** Acumula o resultado das levas de uma Descarga. */
interface Acumulado extends DescargaResult {
  recusas: Recusas
}

/**
 * Envia uma leva e aplica a resposta: religa ids, marca o que o servidor aceitou e
 * guarda o motivo de cada recusa. Falha = lança, com a trava de edição ajustada.
 */
async function enviarLeva(
  database: LocalDb,
  body: Leva,
  acumulado: Acumulado,
): Promise<void> {
  // Trava a edição do que vai no envio até saber o que o servidor gravou (MOB-03).
  const enviados = [
    ...body.clientes.map((c) => c.uuid),
    ...body.servicos.map((s) => s.uuid),
    ...body.atendimentos.map((a) => a.uuid),
    ...body.conclusoes.map((a) => a.uuid),
  ]
  await iniciarEnvio(database, enviados)
  let res: SyncDescargaResponse
  try {
    // Leva grande e Render Free acordando: espera mais que as outras chamadas (MOB-04).
    res = await api.post<SyncDescargaResponse>('/api/sync/descarga', body, { tempoLimiteMs: 90_000 })
  } catch (e) {
    // 4xx (exceto 408) = recusado antes de gravar: libera. Rede caída, tempo esgotado ou 5xx: talvez tenha gravado.
    const recusado = e instanceof ApiError && e.status >= 400 && e.status < 500 && e.status !== 408
    await terminarEnvio(database, enviados, recusado)
    throw e
  }

  // Religa atendimentos de clientes criados offline ao id do servidor. Vale
  // também para os que foram rejeitados: no reenvio já vão com o id.
  const clienteLocal = new Map(body.clientes.map((c) => [c.uuid.toLowerCase(), c.uuid]))
  for (const m of res.clientesMapeados ?? []) {
    const local = clienteLocal.get(m.uuid.toLowerCase())
    if (local) await database.remapCliente(local, m.id)
  }

  // Mesmo religamento para serviços criados offline (ou reaproveitados pela descrição).
  const servicoLocal = new Map(body.servicos.map((s) => [s.uuid.toLowerCase(), s.uuid]))
  for (const m of res.servicosMapeados ?? []) {
    const local = servicoLocal.get(m.uuid.toLowerCase())
    if (local) await database.remapServico(local, m.id)
  }

  // Servidor devolve Guid; compara sem diferenciar caixa.
  const aceitos = (uuids: string[] | undefined) => new Set((uuids ?? []).map((u) => u.toLowerCase()))
  const clientesOk = aceitos(res.clientesSincronizados)
  const servicosOk = aceitos(res.servicosSincronizados)
  const atendOk = aceitos([...(res.atendimentosSincronizados ?? []), ...(res.conclusoesSincronizadas ?? [])])
  const atendEnviados = [...body.atendimentos, ...body.conclusoes].map((a) => a.uuid)

  await database.markClientesSynced(
    body.clientes.map((c) => c.uuid).filter((u) => clientesOk.has(u.toLowerCase())),
    res.sincronizadoEm,
  )
  await database.markServicosSynced(
    body.servicos.map((s) => s.uuid).filter((u) => servicosOk.has(u.toLowerCase())),
    res.sincronizadoEm,
  )
  await database.markSynced(
    atendEnviados.filter((u) => atendOk.has(u.toLowerCase())),
    res.sincronizadoEm,
  )
  await database.setMeta('lastSync', res.sincronizadoEm)

  // Motivo de cada recusa, para a lista de atendimentos mostrar em cada pendente.
  for (const r of res.recusas ?? []) {
    const k = r.uuid.toLowerCase()
    acumulado.recusas[k] = acumulado.recusas[k] ? `${acumulado.recusas[k]} ${r.motivo}` : r.motivo
  }
  acumulado.clientesImportados += res.clientesImportados
  acumulado.servicosImportados += res.servicosImportados ?? 0
  acumulado.atendimentosImportados += res.atendimentosImportados
  acumulado.conclusoesImportadas += res.conclusoesImportadas ?? 0
  acumulado.erros.push(...res.erros)
  // Resposta aplicada: aceitos já estão marcados e os recusados seguem pendentes e editáveis.
  await terminarEnvio(database, enviados, true)
}

/**
 * Descarga: empurra clientes, serviços e atendimentos criados offline e marca
 * como sincronizados só os que o servidor aceitou; os rejeitados seguem pendentes.
 * Vai em levas (API-05): primeiro os cadastros, depois os atendimentos que os usam.
 */
export async function descarga(database: LocalDb = db): Promise<DescargaResult> {
  const clientesPend = (await database.getPendingClientes()).filter((c) => c.syncedAt === null)
  const servicosPend = (await database.getPendingServicos()).filter((s) => s.syncedAt === null)
  const atendPend = await reporUuidsDosItens(database, await database.getPendingAtendimentos())

  if (clientesPend.length === 0 && servicosPend.length === 0 && atendPend.length === 0) {
    await database.setMeta(RECUSAS, '{}')
    return { clientesImportados: 0, servicosImportados: 0, atendimentosImportados: 0, conclusoesImportadas: 0, erros: [] }
  }

  const acumulado: Acumulado = {
    clientesImportados: 0, servicosImportados: 0, atendimentosImportados: 0, conclusoesImportadas: 0,
    erros: [], recusas: {},
  }
  const vazio: Leva = { clientes: [], servicos: [], atendimentos: [], conclusoes: [] }
  let respondeu = false
  try {
    const { clientes, servicos, atendimentos, bytes } = LOTE_DESCARGA
    for (const leva of fatiar(clientesPend.map(corpoCliente), clientes, bytes)) {
      await enviarLeva(database, { ...vazio, clientes: leva }, acumulado)
      respondeu = true
    }
    for (const leva of fatiar(servicosPend.map(corpoServico), servicos, bytes)) {
      await enviarLeva(database, { ...vazio, servicos: leva }, acumulado)
      respondeu = true
    }

    // Relê os atendimentos: as levas acima podem ter religado cliente e serviço ao id do servidor.
    const doEnvio = new Set(atendPend.map((a) => a.uuid))
    const atuais = (await database.getPendingAtendimentos()).filter((a) => doEnvio.has(a.uuid))
    for (const leva of fatiar(atuais, atendimentos, bytes)) {
      await enviarLeva(database, {
        ...vazio,
        atendimentos: leva.filter((a) => !a.existente).map(corpoAtendimento),
        conclusoes: leva.filter((a) => a.existente).map(corpoConclusao),
      }, acumulado)
      respondeu = true
    }
  } finally {
    // Guarda os motivos das levas que tiveram resposta, mesmo se uma leva depois falhou.
    if (respondeu) await database.setMeta(RECUSAS, JSON.stringify(acumulado.recusas))
  }

  const { recusas: _recusas, ...resultado } = acumulado
  return resultado
}

export interface SincronizacaoResult {
  enviado: DescargaResult
  recebido: SyncResult
}

/**
 * Sincronização completa: envia o que está pendente (se houver) e sempre baixa
 * a Carga e a agenda, para o que o Dono criou no web chegar ao app mesmo sem
 * nada a enviar.
 */
export async function sincronizar(database: LocalDb = db): Promise<SincronizacaoResult> {
  let enviado: DescargaResult
  try {
    enviado = await descarga(database)
  } catch (erroDoEnvio) {
    // MOB-03: o envio falhou, mas a Carga ainda traz agenda e catálogo. O erro do envio
    // é o que o agente precisa ver; uma falha da Carga aqui (sem rede) já está explicada.
    await initialSync(database).catch(() => undefined)
    throw erroDoEnvio
  }
  const recebido = await initialSync(database)
  return { enviado, recebido }
}

/** Mensagem para o agente quando a sincronização falha (MOB-03). */
export function mensagemDaFalha(e: unknown): string {
  if (e instanceof ApiError) {
    if (e.status === 401) return 'Sessão expirada. Entre de novo para sincronizar.'
    if (e.status === 428) return 'Aceite os termos de uso para sincronizar.'
    if (e.status === 429) return 'Muitas sincronizações seguidas. Aguarde um minuto e tente de novo.'
    if (e.status >= 500) return 'O servidor falhou. Seus dados seguem no aparelho; tente de novo em instantes.'
    return `O servidor recusou o envio: ${e.message}`
  }
  if (e instanceof Error && e.message === MENSAGEM_SEM_RESPOSTA) return e.message
  return 'Falha ao sincronizar. Tente novamente com internet.'
}

/** Resumo de uma sincronização para mostrar ao agente. */
export function resumoSincronizacao({ enviado, recebido }: SincronizacaoResult): string {
  const agenda = `Agenda de hoje: ${recebido.agenda} visita${recebido.agenda === 1 ? '' : 's'}.`
  const atendimentos = enviado.atendimentosImportados + enviado.conclusoesImportadas
  const nada = atendimentos + enviado.clientesImportados + enviado.servicosImportados === 0
  if (nada && enviado.erros.length === 0) return `Dados atualizados. ${agenda}`
  const servicos = enviado.servicosImportados > 0 ? `, ${enviado.servicosImportados} serviço(s) novo(s)` : ''
  const enviados = `Enviados: ${atendimentos} atendimento(s), ${enviado.clientesImportados} cliente(s)${servicos}.`
  const n = enviado.erros.length
  const outros = n > 1 ? ` O motivo de cada um aparece em Atendimentos.` : ''
  return n > 0
    ? `${enviados} ${n} não enviado(s), seguem pendentes: ${enviado.erros[0]}${outros}`
    : `${enviados} ${agenda}`
}
