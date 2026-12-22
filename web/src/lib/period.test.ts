import { describe, it, expect } from 'vitest'
import { periodRange } from './period'

// 15 de agosto de 2026, meio-dia (local)
const now = new Date(2026, 7, 15, 12, 0, 0)

describe('periodRange (termina no fim de hoje)', () => {
  it('mês vai do dia 1 às 23:59 de hoje', () => {
    const { de, ate } = periodRange('mes', now)
    expect(new Date(de).getDate()).toBe(1)
    expect(ate).toBe(new Date(2026, 7, 15, 23, 59, 59, 999).toISOString())
  })
  it('7 dias começa 6 dias antes', () => {
    const { de } = periodRange('7d', now)
    expect(new Date(de).getDate()).toBe(9)
  })
  it('é o mesmo o dia todo (a URL não muda e o CORS fica em cache)', () => {
    expect(periodRange('mes', new Date(2026, 7, 15, 0, 0, 1))).toEqual(periodRange('mes', new Date(2026, 7, 15, 23, 59, 58)))
  })
})
