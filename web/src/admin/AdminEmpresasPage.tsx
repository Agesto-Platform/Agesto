import { useState, type FormEvent } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { Badge, Button, DataTable, Drawer, PageHead, SearchBox, TextField, useToast, type Column } from '../components/ui'
import { SITUACAO, vencimentoTexto } from '../lib/assinatura'
import type { SituacaoAssinatura } from '../types/api'
import { ApiError } from '../lib/api'
import { dataCurta, paraData } from '../lib/format'
import { avisoDeEnvio, useCriarEmpresa, useEmpresasAdmin } from './queries'
import type { EmpresaAdminCriarInput, EmpresaAdminResumo } from './types'

const VAZIO: EmpresaAdminCriarInput = { nomeEmpresa: '', documento: '', nomeDono: '', emailDono: '' }

const DIA_MS = 86_400_000
const comAno = (iso: string) => `${dataCurta(iso)} ${paraData(iso).getFullYear()}`

/** "Hoje", "Ontem", "Há 5 dias"; depois de um mês, a data. */
function ultimoAcesso(iso: string | null): string {
  if (!iso) return 'Nunca'
  const d = paraData(iso)
  const hoje = new Date()
  const dias = Math.round((new Date(hoje.getFullYear(), hoje.getMonth(), hoje.getDate()).getTime() - new Date(d.getFullYear(), d.getMonth(), d.getDate()).getTime()) / DIA_MS)
  if (dias <= 0) return 'Hoje'
  if (dias === 1) return 'Ontem'
  return dias <= 30 ? `Há ${dias} dias` : comAno(iso)
}

const COLUNAS: Column<EmpresaAdminResumo>[] = [
  {
    header: 'Empresa',
    cell: (e) => (
      <div className="adm-cell">
        {/* o clique na linha já abre a empresa; o link serve ao teclado e ao leitor de tela */}
        <Link className="adm-link" to={`/admin/empresas/${e.id}`} onClick={(ev) => ev.stopPropagation()}>
          {e.nome}
        </Link>
        {e.documento && <span>{e.documento}</span>}
      </div>
    ),
  },
  {
    header: 'Dono',
    cell: (e) => (
      <div className="adm-cell">
        <span className="ink">{e.donoNome ?? '—'}</span>
        {e.donoEmail && <span>{e.donoEmail}</span>}
      </div>
    ),
  },
  { header: 'Usuários', cell: (e) => `${e.usuariosAtivos} de ${e.totalUsuarios} ativos` },
  {
    header: 'Assinatura',
    cell: (e) => (
      <div className="adm-cell">
        <Badge tone={(SITUACAO[e.situacaoAssinatura] ?? SITUACAO.SemCobranca).tone}>
          {(SITUACAO[e.situacaoAssinatura] ?? SITUACAO.SemCobranca).label}
        </Badge>
        <span>{vencimentoTexto({ situacao: e.situacaoAssinatura, pagoAte: e.pagoAte, diasParaVencer: e.diasParaVencer, diasDeAtraso: e.diasDeAtraso })}</span>
      </div>
    ),
  },
  { header: 'Último acesso', cell: (e) => <span title={e.ultimoAcessoEm ? comAno(e.ultimoAcessoEm) : undefined}>{ultimoAcesso(e.ultimoAcessoEm)}</span> },
  { header: 'Cliente desde', cell: (e) => comAno(e.createdAt) },
  {
    header: 'Situação',
    cell: (e) =>
      e.ativa ? (
        <Badge tone="ok" dot>
          Ativa
        </Badge>
      ) : (
        <Badge tone="neg" dot>
          Bloqueada
        </Badge>
      ),
  },
]

type FiltroAssinatura = 'todas' | 'atencao' | 'bloqueadas' | SituacaoAssinatura

const FILTROS: { value: FiltroAssinatura; label: string }[] = [
  { value: 'todas', label: 'Todas' },
  { value: 'atencao', label: 'Precisam de atenção' },
  { value: 'EmDia', label: 'Em dia' },
  { value: 'VenceEmBreve', label: 'Vence em breve' },
  { value: 'EmCarencia', label: 'Em carência' },
  { value: 'Atrasada', label: 'Atrasadas' },
  { value: 'bloqueadas', label: 'Bloqueadas' },
  { value: 'SemCobranca', label: 'Sem cobrança' },
]

/** Os grupos que a equipe mais olha, no topo da tela: o número é quantas empresas o filtro mostra. */
const RESUMO: { value: FiltroAssinatura; label: string; tom?: 'warn' | 'neg' }[] = [
  { value: 'todas', label: 'Todas as empresas' },
  { value: 'EmDia', label: 'Em dia' },
  { value: 'atencao', label: 'Precisam de atenção', tom: 'warn' },
  { value: 'bloqueadas', label: 'Bloqueadas', tom: 'neg' },
]

const plural = (n: number) => `${n} ${n === 1 ? 'empresa' : 'empresas'}`

/** Filtro da lista pela assinatura (DEC-58). "Atenção": vence em breve, carência ou atrasada. */
function passaNoFiltro(s: SituacaoAssinatura, ativa: boolean, f: FiltroAssinatura): boolean {
  if (f === 'todas') return true
  if (f === 'bloqueadas') return !ativa
  if (f === 'atencao') return s === 'VenceEmBreve' || s === 'EmCarencia' || s === 'Atrasada'
  return s === f
}

/** Lista das empresas clientes, com busca, filtro pela assinatura e cadastro de empresa nova. */
export function AdminEmpresasPage() {
  const navigate = useNavigate()
  const [busca, setBusca] = useState('')
  const [filtro, setFiltro] = useState<FiltroAssinatura>('todas')
  const empresas = useEmpresasAdmin(busca)
  // Sem busca é a mesma consulta de cima (mesma chave): os números do topo não mudam ao buscar.
  const todas = useEmpresasAdmin('')
  const lista = empresas.data?.filter((e) => passaNoFiltro(e.situacaoAssinatura, e.ativa, filtro))
  const filtrando = busca.trim() !== '' || filtro !== 'todas'
  const limpar = () => {
    setBusca('')
    setFiltro('todas')
  }
  const criar = useCriarEmpresa()
  const [aberto, setAberto] = useState(false)
  const [form, setForm] = useState(VAZIO)
  const [erro, setErro] = useState<string | null>(null)
  const toast = useToast()

  const salvar = async (e: FormEvent) => {
    e.preventDefault()
    if (!form.nomeEmpresa.trim() || !form.nomeDono.trim() || !form.emailDono.trim()) {
      setErro('Preencha o nome da empresa, o nome e o email do dono.')
      return
    }
    setErro(null)
    try {
      const r = await criar.mutateAsync(form)
      setAberto(false)
      setForm(VAZIO)
      // O Dono recebe o convite por email para criar a senha (DEC-55).
      const aviso = avisoDeEnvio({ email: r.emailDono, envioHabilitado: r.envioHabilitado }, 'Empresa criada. Convite enviado')
      if (aviso.ok) toast.success(aviso.texto)
      else toast.error(aviso.texto)
      navigate(`/admin/empresas/${r.empresaId}`)
    } catch (err) {
      setErro(err instanceof ApiError ? [err.message, ...err.errors].join(' ') : 'Não foi possível criar a empresa.')
    }
  }

  const campo = (k: keyof EmpresaAdminCriarInput) => (v: string) => setForm((f) => ({ ...f, [k]: v }))

  return (
    <>
      <PageHead
        title="Empresas clientes"
        sub="Quem usa o Agesto, como está a assinatura e quando cada empresa entrou pela última vez."
        actions={
          <Button variant="primary" icon="plus" onClick={() => setAberto(true)}>
            Nova empresa
          </Button>
        }
      />
      <div className="adm-resumo" role="group" aria-label="Empresas por situação">
        {RESUMO.map((r) => {
          const n = todas.data?.filter((e) => passaNoFiltro(e.situacaoAssinatura, e.ativa, r.value)).length
          return (
            <button key={r.value} type="button" className="card" aria-pressed={filtro === r.value} onClick={() => setFiltro(r.value)}>
              <span>{r.label}</span>
              <b className={r.tom && n ? r.tom : undefined}>{n ?? '—'}</b>
            </button>
          )
        })}
      </div>
      <section className="card adm-bloco">
        <div className="toolbar">
          <SearchBox value={busca} onChange={setBusca} placeholder="Buscar por nome, CNPJ ou email" label="Buscar empresas" />
          {lista && (
            <span className="adm-contagem" role="status">
              {filtrando && todas.data ? `${lista.length} de ${plural(todas.data.length)}` : plural(lista.length)}
            </span>
          )}
          {filtrando && (
            <Button size="sm" variant="ghost" onClick={limpar}>
              Limpar filtros
            </Button>
          )}
          <label className="adm-filtro">
            Assinatura
            <select className="select" value={filtro} onChange={(e) => setFiltro(e.target.value as FiltroAssinatura)}>
              {FILTROS.map((f) => (
                <option key={f.value} value={f.value}>
                  {f.label}
                </option>
              ))}
            </select>
          </label>
        </div>
        {empresas.isError && (
          <p className="form-error adm-erro" role="alert">
            Não foi possível carregar as empresas. Confira a conexão e recarregue a página.
          </p>
        )}
        <DataTable
          columns={COLUNAS}
          rows={lista}
          getKey={(e) => e.id}
          loading={empresas.isLoading}
          empty={
            filtrando
              ? { title: 'Nenhuma empresa encontrada', text: 'Mude a busca ou o filtro para ver outras empresas.', icon: 'search' }
              : { title: 'Nenhuma empresa cadastrada', text: 'Use o botão Nova empresa para cadastrar a primeira.', icon: 'store' }
          }
          onRowClick={(e) => navigate(`/admin/empresas/${e.id}`)}
        />
      </section>

      <Drawer open={aberto} onClose={() => setAberto(false)} title="Nova empresa" sub="O dono recebe um convite por email para criar a própria senha (o link vale por 72 horas).">
        <form className="form" onSubmit={salvar} noValidate>
          {erro && (
            <p className="form-error" role="alert">
              {erro}
            </p>
          )}
          <TextField label="Nome da empresa" value={form.nomeEmpresa} onChange={campo('nomeEmpresa')} maxLength={150} required />
          <TextField label="CNPJ ou CPF" value={form.documento} onChange={campo('documento')} maxLength={18} />
          <TextField label="Nome do dono" value={form.nomeDono} onChange={campo('nomeDono')} maxLength={120} required />
          <TextField label="Email do dono" type="email" value={form.emailDono} onChange={campo('emailDono')} maxLength={150} required />
          <div className="form-actions">
            <Button type="button" onClick={() => setAberto(false)}>
              Cancelar
            </Button>
            <Button variant="primary" type="submit" disabled={criar.isPending}>
              {criar.isPending ? 'Criando…' : 'Criar empresa'}
            </Button>
          </div>
        </form>
      </Drawer>
    </>
  )
}
