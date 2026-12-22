/**
 * Tipos espelhando os DTOs do backend (MicroERP.Api).
 * Serialização: camelCase nas chaves; enums como string (JsonStringEnumConverter).
 */

/** Envelope padrão de toda resposta da API. */
export interface ApiResponse<T> {
  success: boolean
  message: string
  data: T | null
  errors: string[]
}

/** Página de uma lista paginada (`?pagina=&tamanho=`, PaginaResponse do backend). */
export interface Pagina<T> {
  itens: T[]
  pagina: number
  tamanho: number
  total: number
}

/* ---------- Auth ---------- */

export interface AuthResponse {
  token: string
  expiresAt: string // ISO
  /** Senha provisória definida pelo Dono: exige troca antes de usar o painel. */
  deveTrocarSenha?: boolean
  /** Termos de uso e política de privacidade ainda não aceitos nesta versão (B6). */
  deveAceitarTermos?: boolean
  termos?: Termos | null
}

/** Versão dos termos a aceitar e onde ler os textos (Termos__* no Render). */
export interface Termos {
  versao: string
  urlTermos: string | null
  urlPrivacidade: string | null
}

export interface TrocarSenhaInput {
  senhaAtual: string
  novaSenha: string
}

/* ---------- Usuários da empresa (Dono e agentes) ---------- */

export type PerfilUsuario = 'Dono' | 'Agente'

export interface Usuario {
  id: number
  nome: string
  email: string
  perfil: PerfilUsuario
  ativo: boolean
  deveTrocarSenha: boolean
  /** Ainda não criou a senha pelo link do convite (DEC-55). */
  convitePendente?: boolean
  ultimoAcessoEm: string | null
  createdAt: string
}

export interface UsuarioCreateInput {
  nome: string
  email: string
  perfil: PerfilUsuario
  /** Só do Agente: a senha que o Dono define (DEC-59). O Dono recebe convite por email. */
  senha?: string
}

export interface UsuarioUpdateInput {
  nome: string
  perfil: PerfilUsuario
  /** Email real, obrigatório ao promover um Agente a Dono (KAN-32): ele recebe o convite. */
  email?: string
}

/**
 * Acesso criado ou convite reenviado (DEC-55): a pessoa recebe o link por email e
 * cria a própria senha. envioHabilitado = false quando o email ainda não está configurado.
 */
export interface UsuarioConvite {
  usuario: Usuario
  envioHabilitado: boolean
  /** false quando o Agente já saiu com a senha do Dono e nenhum email foi enviado (DEC-59). */
  conviteEnviado?: boolean
}

/* ---------- Suporte (DEC-60) ---------- */

export type AssuntoTicket = 'Duvida' | 'Bug' | 'Melhoria' | 'Assinatura' | 'Outro'
export type StatusTicket = 'Aberto' | 'EmAndamento' | 'Resolvido'

export interface AnexoTicket {
  id: number
  nomeArquivo: string
  contentType: string
  tamanho: number
  /** Link temporário (10 minutos); null se o armazenamento falhar. */
  url: string | null
}

export interface RespostaTicket {
  id: number
  mensagem: string
  /** Nome de quem respondeu pela equipe do Agesto. */
  autor: string
  createdAt: string
}

export interface Ticket {
  id: number
  assunto: AssuntoTicket
  status: StatusTicket
  mensagem: string
  totalRespostas: number
  totalAnexos?: number
  createdAt: string
  updatedAt: string
  resolvidoEm: string | null
  /** Só no superadmin. */
  empresaId?: number | null
  empresaNome?: string | null
  donoNome?: string | null
  donoEmail?: string | null
  /** Só no detalhe. */
  respostas?: RespostaTicket[] | null
  anexos?: AnexoTicket[] | null
}

/* ---------- Métricas / Dashboard ---------- */

export interface MetricasRentabilidade {
  faturamento: number
  custoTotal: number
  margem: number
  margemPercentual: number
  atendimentos: number
  ticketMedio: number
  /** Faturamento de cada dia em Brasília (J-02). Opcional: API anterior não manda. */
  receitaPorDia?: ReceitaDiaPonto[]
}

export interface ReceitaDiaPonto {
  dia: string // "2026-11-17", dia de Brasília
  valor: number
}

export interface ProdutoRankingItem {
  produtoId: number
  nome: string
  quantidade: number
  receita: number
}

export interface FaturamentoPontoPeriodo {
  data: string // ISO
  valor: number
}

export interface MetricasVendas {
  receitaTotal: number
  ticketMedio: number
  totalAtendimentos: number
  topProdutos: ProdutoRankingItem[]
  receitaPorPeriodo: FaturamentoPontoPeriodo[]
}

export interface ServicoReceitaItem {
  servicoId: number
  descricao: string
  tipoCobranca: string
  quantidade: number
  receita: number
  /** Por hora: as horas lançadas; por empreitada: execuções × duração estimada. null sem duração cadastrada. */
  horas: number | null
  receitaPorHora: number | null
  /** KAN-29: margem dos atendimentos (valor − custo) rateada pela fatia de receita do serviço. */
  margem: number
  margemPorHora: number | null
}

export interface MetricasServicos {
  receitaTotal: number
  receitaPorServico: ServicoReceitaItem[]
}

export interface ProdutoGiroItem {
  produtoId: number
  nome: string
  quantidadeEstoque: number
  unidadesVendidas: number
}

export interface ProdutoParadoItem {
  produtoId: number
  nome: string
  quantidadeEstoque: number
  ultimaVenda: string | null
}

export interface RupturaIminenteItem {
  produtoId: number
  nome: string
  quantidadeEstoque: number
  consumoDiarioMedio: number
  diasAteRuptura: number
}

export interface MetricasEstoque {
  giro: ProdutoGiroItem[]
  produtosParados: ProdutoParadoItem[]
  rupturaIminente: RupturaIminenteItem[]
}

/** Partes do dashboard que a tela pode pedir (?blocos=). */
export type BlocoDashboard = 'rentabilidade' | 'vendas' | 'servicos' | 'estoque'

export interface DashboardResponse {
  de: string
  ate: string
  rentabilidade: MetricasRentabilidade
  vendas: MetricasVendas
  servicos: MetricasServicos
  estoque: MetricasEstoque
}

/* ---------- Cadastros (CRUD) ---------- */

export interface Cliente {
  id: number
  uuid: string
  nome: string
  telefone: string | null
  cpf: string
  logradouro: string | null
  numero: string | null
  bairro: string | null
  cidade: string | null
  cep: string | null
  /** Só na lista paginada (PAG-01): atendimentos do cliente e a data do mais recente. */
  totalAtendimentos?: number | null
  ultimoAtendimento?: string | null
  createdAt: string
  updatedAt: string
}

export interface ClienteInput {
  nome: string
  telefone?: string | null
  cpf: string
  logradouro?: string | null
  numero?: string | null
  bairro?: string | null
  cidade?: string | null
  cep?: string | null
}

export interface Produto {
  id: number
  uuid: string
  nome: string
  preco: number
  quantidadeEstoque: number
  createdAt: string
  updatedAt: string
}

export interface ProdutoInput {
  nome: string
  preco: number
  quantidadeEstoque: number
}

export type TipoCobranca = 'PorHora' | 'Empreitada'

export interface Servico {
  id: number
  uuid: string
  descricao: string
  tipoCobranca: TipoCobranca
  valorHora: number | null
  valorEmpreitada: number | null
  /** Tempo estimado de execução, em minutos (base da receita por hora da empreitada). */
  duracaoMinutos: number | null
  /** false = criado pelo agente no app, aguardando revisão do Dono. */
  revisado: boolean
  criadoPorUsuarioId: number | null
  criadoPorNome: string | null
  createdAt: string
  updatedAt: string
}

export interface ServicoInput {
  descricao: string
  tipoCobranca: TipoCobranca
  valorHora?: number | null
  valorEmpreitada?: number | null
  duracaoMinutos?: number | null
}

/* ---------- Orçamento ---------- */

export type StatusOrcamento = 'Rascunho' | 'Enviado' | 'Aprovado' | 'Recusado'

export interface ItemOrcamento {
  id: number
  produtoId: number | null
  servicoId: number | null
  descricao: string | null
  quantidade: number
  precoUnitario: number
  subtotal: number
  custo: number | null
  /** PAG-01: nome do produto e do serviço vêm no item, sem baixar o catálogo. */
  produtoNome?: string | null
  servicoDescricao?: string | null
  tipoCobranca?: TipoCobranca | null
}

export interface Orcamento {
  id: number
  uuid: string
  clienteId: number
  /** PAG-01: o cliente vem junto, sem baixar todos os clientes. */
  clienteNome?: string | null
  /** Para o envio por WhatsApp (DEC-56). */
  clienteTelefone?: string | null
  status: StatusOrcamento
  valorTotal: number
  dataRegistro: string
  atendimentoConvertidoId: number | null
  createdAt: string
  updatedAt: string
  itens: ItemOrcamento[]
}

/** GET /api/orcamento/resumo: quantidade e valor por status (PAG-01). */
export interface OrcamentoResumo {
  status: StatusOrcamento
  quantidade: number
  valorTotal: number
}

export interface ItemOrcamentoInput {
  produtoId?: number | null
  servicoId?: number | null
  descricao?: string | null
  quantidade: number
  precoUnitario: number
  custo?: number | null
}

export interface OrcamentoInput {
  clienteId: number
  status: StatusOrcamento
  itens: ItemOrcamentoInput[]
}

/* ---------- Atendimento (para a tabela "últimos atendimentos") ---------- */

export type StatusAtendimento = 'Pendente' | 'Concluido' | 'Cancelado'

/**
 * Item enxuto para a lista de últimos atendimentos do painel.
 * NB: hoje nenhum endpoint devolve {resumo, clienteNome, margem} juntos —
 * este é o formato-alvo que o mock materializa; vira uma task de backend.
 */
export interface AtendimentoResumo {
  id: number
  resumo: string
  clienteNome: string
  valorTotal: number
  margem: number
  status: StatusAtendimento
}

/* ---------- Configuração (parametrização da empresa) ---------- */

export type TipoOperacao = 'Venda' | 'Servico' | 'Hibrido'
export type ModoAgendaAgente = 'Flexivel' | 'Fixa'

export interface Configuracao {
  id: number
  tipoOperacao: TipoOperacao
  modoAgendaAgente: ModoAgendaAgente
  controlaEstoque: boolean
  /** O agente pode cadastrar serviço novo pelo app (vai para revisão). */
  agenteCadastraServico: boolean
  empresaId: number
  /** Nome e documento da empresa: cabeçalho do PDF do orçamento e nome na conta. */
  empresaNome?: string | null
  empresaDocumento?: string | null
  /** Quando a empresa entrou no Agesto: o começo do histórico da Agenda. */
  empresaCriadaEm?: string | null
  createdAt: string
  updatedAt: string
}

/** Campos editáveis da configuração (patch parcial no PUT). */
export type ConfiguracaoPatch = Partial<
  Pick<Configuracao, 'tipoOperacao' | 'modoAgendaAgente' | 'controlaEstoque' | 'agenteCadastraServico'>
>

/** Material sugerido (kit) de um serviço. */
export interface ServicoSugerido {
  produtoId: number
  produtoNome: string
  /** PAG-01: preço atual do produto, para lançar o kit sem baixar o catálogo. */
  produtoPreco?: number
  quantidadePadrao: number
}

/** Item enviado no PUT do kit de um serviço. */
export interface ServicoSugeridoInput {
  produtoId: number
  quantidadePadrao: number
}

/* ---------- Atendimento (execução) ---------- */

export interface Atendimento {
  id: number
  uuid: string
  dataRegistro: string
  dataAgendada: string | null
  status: StatusAtendimento
  valorTotal: number
  /** Cobrança: quando o cliente pagou ("2026-11-13"); null/ausente = a receber. */
  pagoEm?: string | null
  formaPagamento?: FormaRecebimento | null
  /** Total no dia do recebimento (E2E-11); difere de valorTotal se um item mudou depois. */
  valorRecebido?: number | null
  custoTotal: number
  margem: number
  clienteId: number
  /** Agente responsável (quem executa). */
  usuarioId: number
  /** Primeiro serviço, senão o primeiro produto; null sem itens. Vem na listagem. */
  resumo?: string | null
  /** Só na lista paginada (PAG-01): o cliente vem junto, sem baixar todos os clientes. */
  clienteNome?: string | null
  clienteTelefone?: string | null
  enderecoResumo?: string | null
  createdAt: string
  updatedAt: string
}

/** Números das abas da tela de Atendimentos (GET /api/atendimento/contagem). */
export interface AtendimentoContagem {
  todos: number
  pendente: number
  concluido: number
  cancelado: number
  /** Concluídos sem pagamento registrado, e quanto somam. */
  aReceber?: number
  valorAReceber?: number
}

/** Como o cliente pagou o atendimento (cobrança mínima). */
export type FormaRecebimento = 'Dinheiro' | 'Pix' | 'CartaoDebito' | 'CartaoCredito' | 'Boleto' | 'Transferencia' | 'Outro'

export interface AtendimentoInput {
  clienteId: number
  status: StatusAtendimento
  dataAgendada?: string | null
  /** Agente responsável. Ausente = o próprio Dono. */
  responsavelId?: number | null
}

export interface AtendimentoUpdate {
  status: StatusAtendimento
  dataAgendada?: string | null
  /** Ausente = mantém o responsável atual. */
  responsavelId?: number | null
}

export interface ItemProdutoResp {
  id: number
  uuid: string
  quantidade: number
  precoUnitario: number
  subtotal: number
  custo: number | null
  descricao: string | null
  atendimentoId: number
  produtoId: number | null
  /** PAG-01: nome do produto do catálogo, sem baixar o catálogo. */
  produtoNome?: string | null
  createdAt: string
  updatedAt: string
}

/** Item de POST /api/atendimento/{id}/itens: produto, serviço ou avulso (só descrição). */
export interface ItemAtendimentoInput {
  produtoId?: number | null
  servicoId?: number | null
  descricao?: string | null
  /** Sem ele, vale o preço do catálogo. */
  precoUnitario?: number | null
  custo?: number | null
  quantidade: number
}

export interface ItensAtendimentoResp {
  valorTotal: number
  custoTotal: number
  produtos: ItemProdutoResp[]
  servicos: ItemServicoResp[]
}

export interface ItemServicoResp {
  id: number
  uuid: string
  quantidade: number
  precoUnitario: number
  subtotal: number
  atendimentoId: number
  servicoId: number
  /** PAG-01: descrição e cobrança do serviço, sem baixar o catálogo. */
  servicoDescricao?: string | null
  tipoCobranca?: TipoCobranca | null
  createdAt: string
  updatedAt: string
}

/** GET /api/atendimento/proximo (null quando não há nada agendado). */
export interface ProximoAtendimento {
  id: number
  dataAgendada: string
  clienteNome: string
}

/** Item de agenda enriquecido (GET /api/atendimento/agenda). */
export interface AgendaItem {
  id: number
  uuid: string
  dataAgendada: string | null
  /** Quando foi registrado: o dia do atendimento no histórico quando não há agendamento. */
  dataRegistro?: string
  status: StatusAtendimento
  valorTotal: number
  usuarioId: number
  clienteId: number
  clienteNome: string
  clienteTelefone: string | null
  enderecoResumo: string | null
  /** Coordenadas do cliente para o mapa; null enquanto não geocodificado. */
  latitude?: number | null
  longitude?: number | null
  resumo: string
}

/** Sino do web (GET /api/atendimento/avisos): pendentes de hoje e atrasados. */
export interface AvisosAgenda {
  hoje: AgendaItem[]
  atrasados: AgendaItem[]
  totalAtrasados: number
}

/* ---------- Agente (IA) ---------- */

/** Uma fala da conversa do painel Agente; o histórico fica só no navegador. */
export interface AgenteMensagem {
  papel: 'usuario' | 'agente'
  texto: string
}

/** POST /api/agente/perguntar */
export interface AgentePerguntaRequest {
  pergunta: string
  historico: AgenteMensagem[]
  de: string
  ate: string
}

export interface AgenteResposta {
  resposta: string
  modelo: string
  /** Limite diário por empresa (DEC-21): quantas perguntas ainda restam hoje. */
  perguntasRestantes?: number
  limiteDiario?: number
  /** Rascunhos preparados pela IA para o Dono revisar (KAN-77). API antiga não manda. */
  acoes?: AcaoAgente[]
}

export type AcaoAgente = AcaoWhatsApp | AcaoAtendimento

/** Mensagem de WhatsApp preparada pela IA; o telefone vem do cadastro, não do modelo. */
export interface AcaoWhatsApp {
  tipo: 'whatsapp'
  clienteId: number
  clienteNome: string
  telefone: string
  mensagem: string
}

/**
 * Fase 2 da IA (DEC-63): mudança proposta num atendimento pendente. Nada muda até o
 * Dono confirmar no cartão; "atual" é como estava quando a IA propôs. Nulo = não muda.
 */
export interface AcaoAtendimento {
  tipo: 'atendimento'
  clienteId: number
  clienteNome: string
  atendimentoId: number
  servico: string | null
  dataAtual: string | null
  responsavelAtualId: number
  responsavelAtualNome: string | null
  novoStatus: 'Concluido' | 'Cancelado' | null
  novaData: string | null
  novoResponsavelId: number | null
  novoResponsavelNome: string | null
}

/** GET /api/agente/uso: perguntas ao Agente usadas hoje pela empresa (DEC-21). */
export interface AgenteUso {
  limite: number
  usadas: number
  restantes: number
}

/* ---------- App do agente ---------- */

/** GET /api/app/versao — versão mínima do APK, link para baixar (DEC-47) e manual de uso (KAN-42). */
export interface AppVersao {
  versaoMinimaAndroid: string | null
  urlDownload: string | null
  urlManual: string | null
}

/* ---------- Assinatura (DEC-58) ---------- */

export type SituacaoAssinatura = 'SemCobranca' | 'EmDia' | 'VenceEmBreve' | 'EmCarencia' | 'Atrasada'
export type FormaPagamento = 'Pix' | 'Boleto' | 'Cartao' | 'Outro'

export interface PagamentoAssinatura {
  id: number
  valor: number
  pagoEm: string
  forma: FormaPagamento
  meses: number
  periodoInicio: string
  periodoFim: string
  observacao: string | null
  adminNome: string | null
  createdAt: string
  /** Pagamento desfeito (registrado por engano); fica no histórico. */
  desfeitoEm?: string | null
  desfeitoPor?: string | null
  /** Só o último pagamento ativo pode ser desfeito. */
  podeDesfazer?: boolean
}

/** GET /api/assinatura (Dono) e o bloco Assinatura do superadmin. */
export interface Assinatura {
  situacao: SituacaoAssinatura
  /** Último dia coberto ("2026-12-12"); null = sem cobrança. */
  pagoAte: string | null
  diasParaVencer: number | null
  diasDeAtraso: number | null
  diasParaBloqueio: number | null
  licencasFuncionarios: number
  acessosEmUso: number
  acessosPermitidos: number
  valorMensal: number
  ativa: boolean
  bloqueioAutomatico: boolean
  pagamentos: PagamentoAssinatura[]
}
