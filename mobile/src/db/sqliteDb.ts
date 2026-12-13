import * as SQLite from 'expo-sqlite'
import type { AgendaItem, Cliente, Produto, Servico } from '@/types/api'
import type { LocalDb, LocalAtendimento, PendingCliente, PendingServico } from './types'
import { remapItensServico } from './remap'

const ESQUEMA = `
  CREATE TABLE IF NOT EXISTS clientes (id INTEGER PRIMARY KEY, json TEXT NOT NULL);
  CREATE TABLE IF NOT EXISTS produtos (id INTEGER PRIMARY KEY, json TEXT NOT NULL);
  CREATE TABLE IF NOT EXISTS servicos (id INTEGER PRIMARY KEY, json TEXT NOT NULL);
  CREATE TABLE IF NOT EXISTS agenda (id INTEGER PRIMARY KEY, json TEXT NOT NULL);
  CREATE TABLE IF NOT EXISTS historico (id INTEGER PRIMARY KEY, json TEXT NOT NULL);
  CREATE TABLE IF NOT EXISTS pending_clientes (uuid TEXT PRIMARY KEY, json TEXT NOT NULL, syncedAt TEXT);
  CREATE TABLE IF NOT EXISTS pending_servicos (uuid TEXT PRIMARY KEY, json TEXT NOT NULL, syncedAt TEXT);
  CREATE TABLE IF NOT EXISTS atendimentos (uuid TEXT PRIMARY KEY, json TEXT NOT NULL, syncedAt TEXT);
  CREATE TABLE IF NOT EXISTS meta (key TEXT PRIMARY KEY, value TEXT NOT NULL);
`

// Tabelas do esquema, na ordem em que aparecem. O reset() apaga todas: assim uma
// tabela nova não fica com dados da conta anterior depois do "Sair".
export const TABELAS = [...ESQUEMA.matchAll(/CREATE TABLE IF NOT EXISTS (\w+)/g)].map((m) => m[1])

type Row = { json: string }
type AtRow = { json: string; syncedAt: string | null }

/** Adapter SQLite (device). Dados de referência e atendimentos como JSON por linha. */
export function createSqliteDb(): LocalDb {
  // A conexão só fica pronta depois de criar as tabelas: assim nenhuma tela lê
  // o banco antes do init() (a Início abre junto com o AuthProvider).
  let pronto: Promise<SQLite.SQLiteDatabase> | null = null
  function conn(): Promise<SQLite.SQLiteDatabase> {
    if (!pronto) {
      pronto = (async () => {
        const d = await SQLite.openDatabaseAsync('agesto.db')
        await d.execAsync(ESQUEMA)
        return d
      })()
      // Se falhar, a próxima chamada tenta de novo em vez de herdar o erro.
      pronto.catch(() => {
        pronto = null
      })
    }
    return pronto
  }

  async function saveRef(table: string, items: { id: number }[]): Promise<void> {
    const d = await conn()
    await d.withTransactionAsync(async () => {
      await d.runAsync(`DELETE FROM ${table}`)
      for (const it of items) {
        await d.runAsync(`INSERT INTO ${table} (id, json) VALUES (?, ?)`, it.id, JSON.stringify(it))
      }
    })
  }
  // Carga incremental (PERF-01): só as linhas que mudaram, numa transação.
  async function mergeRef(table: string, items: { id: number }[], removidos: number[]): Promise<void> {
    const d = await conn()
    await d.withTransactionAsync(async () => {
      for (const id of removidos) {
        await d.runAsync(`DELETE FROM ${table} WHERE id = ?`, id)
      }
      for (const it of items) {
        await d.runAsync(`INSERT OR REPLACE INTO ${table} (id, json) VALUES (?, ?)`, it.id, JSON.stringify(it))
      }
    })
  }
  async function getRef<T>(table: string): Promise<T[]> {
    const d = await conn()
    const rows = await d.getAllAsync<Row>(`SELECT json FROM ${table} ORDER BY id`)
    return rows.map((r) => JSON.parse(r.json) as T)
  }

  return {
    async init() {
      await conn()
    },

    saveClientes: (items) => saveRef('clientes', items),
    saveProdutos: (items) => saveRef('produtos', items),
    saveServicos: (items) => saveRef('servicos', items),
    saveAgenda: (items) => saveRef('agenda', items),
    saveHistorico: (items) => saveRef('historico', items),
    mergeClientes: (items, removidos) => mergeRef('clientes', items, removidos),
    mergeProdutos: (items, removidos) => mergeRef('produtos', items, removidos),
    mergeServicos: (items, removidos) => mergeRef('servicos', items, removidos),
    getClientes: () => getRef<Cliente>('clientes'),
    getProdutos: () => getRef<Produto>('produtos'),
    getServicos: () => getRef<Servico>('servicos'),
    getAgenda: () => getRef<AgendaItem>('agenda'),
    getHistorico: () => getRef<AgendaItem>('historico'),

    async addCliente(c) {
      const d = await conn()
      await d.runAsync(
        `INSERT OR REPLACE INTO pending_clientes (uuid, json, syncedAt) VALUES (?, ?, ?)`,
        c.uuid,
        JSON.stringify(c),
        c.syncedAt,
      )
    },
    async getPendingClientes() {
      const d = await conn()
      const rows = await d.getAllAsync<AtRow>(`SELECT json, syncedAt FROM pending_clientes`)
      return rows.map((r) => ({ ...(JSON.parse(r.json) as PendingCliente), syncedAt: r.syncedAt }))
    },
    async markClientesSynced(uuids, syncedAt) {
      const d = await conn()
      await d.withTransactionAsync(async () => {
        for (const uuid of uuids) {
          await d.runAsync(`UPDATE pending_clientes SET syncedAt = ? WHERE uuid = ?`, syncedAt, uuid)
        }
      })
    },

    async addServico(s) {
      const d = await conn()
      await d.runAsync(
        `INSERT OR REPLACE INTO pending_servicos (uuid, json, syncedAt) VALUES (?, ?, ?)`,
        s.uuid,
        JSON.stringify(s),
        s.syncedAt,
      )
    },
    async getPendingServicos() {
      const d = await conn()
      const rows = await d.getAllAsync<AtRow>(`SELECT json, syncedAt FROM pending_servicos`)
      return rows.map((r) => ({ ...(JSON.parse(r.json) as PendingServico), syncedAt: r.syncedAt }))
    },
    async markServicosSynced(uuids, syncedAt) {
      const d = await conn()
      await d.withTransactionAsync(async () => {
        for (const uuid of uuids) {
          await d.runAsync(`UPDATE pending_servicos SET syncedAt = ? WHERE uuid = ?`, syncedAt, uuid)
        }
      })
    },
    async remapServico(servicoUuid, servicoId) {
      const d = await conn()
      const rows = await d.getAllAsync<{ uuid: string; json: string }>(`SELECT uuid, json FROM atendimentos`)
      await d.withTransactionAsync(async () => {
        for (const r of rows) {
          const novo = remapItensServico(JSON.parse(r.json) as LocalAtendimento, servicoUuid, servicoId)
          if (novo) await d.runAsync(`UPDATE atendimentos SET json = ? WHERE uuid = ?`, JSON.stringify(novo), r.uuid)
        }
      })
    },

    async addAtendimento(a) {
      const d = await conn()
      await d.runAsync(
        `INSERT OR REPLACE INTO atendimentos (uuid, json, syncedAt) VALUES (?, ?, ?)`,
        a.uuid,
        JSON.stringify(a),
        a.syncedAt,
      )
    },
    async deleteAtendimento(uuid) {
      const d = await conn()
      await d.runAsync(`DELETE FROM atendimentos WHERE uuid = ? AND syncedAt IS NULL`, uuid)
    },
    async getAtendimentos() {
      const d = await conn()
      const rows = await d.getAllAsync<AtRow>(`SELECT json, syncedAt FROM atendimentos`)
      return rows.map((r) => ({ ...(JSON.parse(r.json) as LocalAtendimento), syncedAt: r.syncedAt }))
    },
    async getPendingAtendimentos() {
      const d = await conn()
      const rows = await d.getAllAsync<AtRow>(`SELECT json, syncedAt FROM atendimentos WHERE syncedAt IS NULL`)
      return rows.map((r) => ({ ...(JSON.parse(r.json) as LocalAtendimento), syncedAt: null }))
    },
    async markSynced(uuids, syncedAt) {
      const d = await conn()
      await d.withTransactionAsync(async () => {
        for (const uuid of uuids) {
          await d.runAsync(`UPDATE atendimentos SET syncedAt = ? WHERE uuid = ?`, syncedAt, uuid)
        }
      })
    },
    async remapCliente(clienteUuid, clienteId) {
      const d = await conn()
      const rows = await d.getAllAsync<{ uuid: string; json: string }>(`SELECT uuid, json FROM atendimentos`)
      await d.withTransactionAsync(async () => {
        for (const r of rows) {
          const a = JSON.parse(r.json) as LocalAtendimento
          if (a.clienteUuid !== clienteUuid) continue
          await d.runAsync(
            `UPDATE atendimentos SET json = ? WHERE uuid = ?`,
            JSON.stringify({ ...a, clienteId, clienteUuid: null }),
            r.uuid,
          )
        }
      })
    },

    async getMeta(key) {
      const d = await conn()
      const row = await d.getFirstAsync<{ value: string }>(`SELECT value FROM meta WHERE key = ?`, key)
      return row?.value ?? null
    },
    async setMeta(key, value) {
      const d = await conn()
      await d.runAsync(`INSERT OR REPLACE INTO meta (key, value) VALUES (?, ?)`, key, value)
    },

    async reset() {
      const d = await conn()
      await d.execAsync(TABELAS.map((t) => `DELETE FROM ${t};`).join(' '))
    },
  }
}
