import type { Period } from '../layout/PeriodSwitch'

/**
 * Converte o período da topbar numa janela [de, ate] em ISO (UTC). Termina no fim de
 * hoje, não em "agora": a URL fica igual o dia todo e o navegador reaproveita a
 * liberação de CORS (OPTIONS), que ele guarda por URL.
 */
export function periodRange(
  period: Period,
  now = new Date(),
): { de: string; ate: string } {
  const de = new Date(now)
  de.setHours(0, 0, 0, 0)

  if (period === '7d') {
    de.setDate(de.getDate() - 6)
  } else if (period === 'mes') {
    de.setDate(1)
  } else {
    de.setMonth(0, 1) // ano corrente, 1º de janeiro
  }

  const ate = new Date(now)
  ate.setHours(23, 59, 59, 999)
  return { de: de.toISOString(), ate: ate.toISOString() }
}
