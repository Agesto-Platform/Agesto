import type { Assinatura, FormaPagamento, PerfilUsuario, SituacaoAssinatura } from '../types/api'

/** Contratos da área de superadmin (MicroERP.Api/DTOs/AdminDtos.cs). */

export interface AdminConta {
  id: number
  nome: string
  email: string
  ativo: boolean
  /** Ainda não criou a senha pelo link do convite (DEC-55). */
  convitePendente?: boolean
  ultimoAcessoEm: string | null
  createdAt: string
}

export interface AdminAuthResponse {
  token: string
  expiresAt: string
  admin: AdminConta
  /** Verificação em duas etapas (DEC-52): a senha confere, falta o código do email. */
  exigeCodigo?: boolean
  desafio?: string | null
  emailMascarado?: string | null
  /** "Lembrar deste dispositivo": token que o navegador guarda e manda nos próximos logins. */
  dispositivo?: string | null
  dispositivoExpiraEm?: string | null
}

/** Convite para a equipe: a pessoa cria a senha pelo link do email (DEC-55). */
export interface AdminConvidarInput {
  nome: string
  email: string
}

/** Convite ou link de senha enviado. envioHabilitado = false sem o Brevo configurado. */
export interface ConviteEnviado {
  email: string
  envioHabilitado: boolean
  /** Falso no acesso de Agente: a equipe definiu a senha e não houve convite (DEC-59). */
  conviteEnviado?: boolean
}

export interface EmpresaAdminResumo {
  id: number
  nome: string
  documento: string | null
  ativa: boolean
  createdAt: string
  totalUsuarios: number
  usuariosAtivos: number
  donoNome: string | null
  donoEmail: string | null
  ultimoAcessoEm: string | null
  /** Assinatura (DEC-58). */
  pagoAte: string | null
  licencasFuncionarios: number
  situacaoAssinatura: SituacaoAssinatura
  diasParaVencer: number | null
  diasDeAtraso: number | null
}

export interface UsuarioAdminItem {
  id: number
  nome: string
  email: string
  perfil: PerfilUsuario
  ativo: boolean
  deveTrocarSenha: boolean
  /** Ainda não criou a senha pelo link do convite (DEC-55). */
  convitePendente?: boolean
  /** Bloqueio temporário por senhas erradas; criar a senha pelo link desbloqueia. */
  bloqueadoAte: string | null
  ultimoAcessoEm: string | null
  createdAt: string
}

export interface EmpresaAdminDetalhe {
  id: number
  nome: string
  documento: string | null
  ativa: boolean
  bloqueadaEm: string | null
  motivoBloqueio: string | null
  createdAt: string
  totalClientes: number
  totalAtendimentos: number
  ultimoAcessoEm: string | null
  usuarios: UsuarioAdminItem[]
  assinatura: Assinatura | null
}

export interface PagamentoAssinaturaInput {
  valor: number
  pagoEm: string
  forma: FormaPagamento
  meses: number
  observacao: string | null
}

export interface AssinaturaAtualizarInput {
  licencasFuncionarios: number
  pagoAte: string | null
}

export interface EmpresaAdminCriarInput {
  nomeEmpresa: string
  documento: string
  nomeDono: string
  emailDono: string
}

/** O Dono recebe o convite por email (DEC-55). */
export interface EmpresaAdminCriada {
  empresaId: number
  emailDono: string
  envioHabilitado: boolean
}

/** Acesso novo numa empresa, criado pela equipe (DEC-55). */
export interface UsuarioAdminCriarInput {
  nome: string
  email: string
  perfil: PerfilUsuario
  /** Senha do Agente, definida pela equipe (DEC-59, KAN-32). O Dono recebe convite. */
  senha?: string
}

export interface AuditoriaAdminItem {
  id: number
  adminNome: string
  acao: string
  empresaId: number | null
  empresaNome: string | null
  usuarioId: number | null
  detalhes: string | null
  createdAt: string
}
