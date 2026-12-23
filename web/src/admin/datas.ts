import { dataCurta, paraData } from '../lib/format'

const DIA_MS = 86_400_000

/** "09 out. 2026": a data curta com o ano, para o que pode ser de outro ano. */
export const comAno = (iso: string) => `${dataCurta(iso)} ${paraData(iso).getFullYear()}`

/** "Hoje", "Ontem", "Há 5 dias"; depois de um mês, a data. */
export function ultimoAcesso(iso: string | null): string {
  if (!iso) return 'Nunca'
  const d = paraData(iso)
  const hoje = new Date()
  const dias = Math.round((new Date(hoje.getFullYear(), hoje.getMonth(), hoje.getDate()).getTime() - new Date(d.getFullYear(), d.getMonth(), d.getDate()).getTime()) / DIA_MS)
  if (dias <= 0) return 'Hoje'
  if (dias === 1) return 'Ontem'
  return dias <= 30 ? `Há ${dias} dias` : comAno(iso)
}
