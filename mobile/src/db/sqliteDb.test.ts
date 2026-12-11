/**
 * Adapter SQLite do app sobre o node:sqlite (SQLite real, em memória).
 * Cobre o reset() do "Sair": nenhuma tabela pode guardar dados da conta anterior.
 */
import { describe, it, expect, jest } from '@jest/globals'

type Banco = {
  exec(sql: string): void
  prepare(sql: string): { all(...p: unknown[]): unknown[] }
}
const bancos: Banco[] = []

// Substituto do expo-sqlite com só o que o sqliteDb.ts usa.
jest.mock('expo-sqlite', () => {
  // eslint-disable-next-line @typescript-eslint/no-require-imports
  const { DatabaseSync } = require('node:sqlite')
  return {
    openDatabaseAsync: async () => {
      const d = new DatabaseSync(':memory:')
      bancos.push(d)
      return {
        execAsync: async (sql: string) => { d.exec(sql) },
        runAsync: async (sql: string, ...p: unknown[]) => d.prepare(sql).run(...p),
        getAllAsync: async (sql: string, ...p: unknown[]) => d.prepare(sql).all(...p),
        getFirstAsync: async (sql: string, ...p: unknown[]) => d.prepare(sql).get(...p) ?? null,
        withTransactionAsync: async (fn: () => Promise<void>) => {
          d.exec('BEGIN')
          try {
            await fn()
            d.exec('COMMIT')
          } catch (e) {
            d.exec('ROLLBACK')
            throw e
          }
        },
      }
    },
  }
})

// eslint-disable-next-line import/first
import { createSqliteDb, TABELAS } from './sqliteDb'
// eslint-disable-next-line import/first
import type { AgendaItem, Cliente } from '@/types/api'

describe('sqliteDb', () => {
  it('TABELAS lista todas as tabelas do esquema', async () => {
    const db = createSqliteDb()
    await db.init()
    const criadas = bancos.at(-1)!
      .prepare(`SELECT name FROM sqlite_master WHERE type = 'table' ORDER BY name`)
      .all()
      .map((r) => (r as { name: string }).name)
    expect([...TABELAS].sort()).toEqual(criadas)
    expect(TABELAS).toContain('historico')
  })

  it('reset apaga o histórico e todas as outras tabelas', async () => {
    const db = createSqliteDb()
    await db.init()
    const item = { id: 77, uuid: 'h-a', clienteNome: 'Cliente da Empresa A' } as unknown as AgendaItem
    await db.saveClientes([{ id: 1, nome: 'Cliente da Empresa A' } as Cliente])
    await db.saveAgenda([{ ...item, id: 78 }])
    await db.saveHistorico([item])
    await db.setMeta('lastSync', '2026-12-09')

    await db.reset()

    expect(await db.getHistorico()).toEqual([])
    const banco = bancos.at(-1)!
    for (const tabela of TABELAS) {
      const [{ n }] = banco.prepare(`SELECT COUNT(*) AS n FROM ${tabela}`).all() as { n: number }[]
      expect({ tabela, n }).toEqual({ tabela, n: 0 })
    }
  })
})
