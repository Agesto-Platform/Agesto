import { describe, it, expect, jest } from '@jest/globals'
import { CARGA_COMPLETA_A_CADA_MS, carga, initialSync, descarga, sincronizar, resumoSincronizacao, getRecusas, motivoDaRecusa, fatiar, mensagemDaFalha } from './sync'
import { api, MENSAGEM_SEM_RESPOSTA } from '@/lib/api'
import { ApiError } from '@/lib/errors'
import type { SyncDescargaRequest, SyncDescargaResponse } from '@/types/api'
import { createMemoryDb } from '@/db/memoryDb'
import { getConfig, DEFAULT_CONFIG } from '@/lib/appConfig'
import { getSugeridos } from '@/lib/sugeridos'
import { seedCarga } from '@/mocks/data'

/**
 * Simula o servidor nas levas da Descarga (API-05): cada chamada recebe só a parte
 * de `resposta` que diz respeito aos uuids enviados nela.
 */
function porLeva(resposta: Partial<SyncDescargaResponse>) {
  return (_path: string, body: unknown) => {
    const b = body as SyncDescargaRequest
    const enviados = [...b.clientes, ...(b.servicos ?? []), ...b.atendimentos, ...(b.conclusoes ?? [])]
      .map((x) => x.uuid.toLowerCase())
    const tem = (u: string) => enviados.includes(u.toLowerCase())
    return Promise.resolve({
      clientesImportados: b.clientes.length ? (resposta.clientesImportados ?? 0) : 0,
      servicosImportados: b.servicos?.length ? (resposta.servicosImportados ?? 0) : 0,
      atendimentosImportados: b.atendimentos.length ? (resposta.atendimentosImportados ?? 0) : 0,
      conclusoesImportadas: b.conclusoes?.length ? (resposta.conclusoesImportadas ?? 0) : 0,
      clientesSincronizados: (resposta.clientesSincronizados ?? []).filter(tem),
      servicosSincronizados: (resposta.servicosSincronizados ?? []).filter(tem),
      atendimentosSincronizados: (resposta.atendimentosSincronizados ?? []).filter(tem),
      conclusoesSincronizadas: (resposta.conclusoesSincronizadas ?? []).filter(tem),
      clientesMapeados: (resposta.clientesMapeados ?? []).filter((m) => tem(m.uuid)),
      servicosMapeados: (resposta.servicosMapeados ?? []).filter((m) => tem(m.uuid)),
      recusas: (resposta.recusas ?? []).filter((r) => tem(r.uuid)),
      erros: (resposta.erros ?? []).filter((e) => enviados.some((u) => e.toLowerCase().includes(u))),
      sincronizadoEm: resposta.sincronizadoEm ?? '2026-08-11T12:00:00Z',
    } as never)
  }
}

describe('sync.carga (mock)', () => {
  it('popula o banco injetado com os dados de referência e marca lastSync', async () => {
    const mem = createMemoryDb()
    await mem.init()

    const r = await carga(mem)
    expect(r.clientes).toBe(3)
    expect(r.produtos).toBe(3)
    expect(r.servicos).toBe(3)

    const clientes = await mem.getClientes()
    expect(clientes[0].nome).toBe('Vó Joana')
    expect(await mem.getMeta('lastSync')).not.toBeNull()
  })

  // PERF-01: com uma Carga recente, pede só o que mudou e aplica linha a linha.
  it('segunda carga é incremental: atualiza, apaga os removidos e mantém o resto', async () => {
    const mem = createMemoryDb()
    await mem.init()
    await carga(mem)
    const cargaEm = await mem.getMeta('cargaEm')
    expect(cargaEm).not.toBeNull()

    const base = seedCarga()
    const get = jest.spyOn(api, 'get').mockResolvedValueOnce({
      ...base,
      clientes: [{ ...base.clientes[0], nome: 'Vó Joana Silva' }],
      produtos: [],
      servicos: [],
      removidos: { clientes: [2], produtos: [3], servicos: [] },
      sincronizadoEm: '2026-11-11T12:00:00Z',
    })

    await carga(mem, Date.parse(cargaEm!) + 60_000)

    expect(get).toHaveBeenCalledWith(`/api/sync/carga?ultimaSincronizacao=${encodeURIComponent(cargaEm!)}`)
    expect((await mem.getClientes()).map((c) => [c.id, c.nome])).toEqual([
      [1, 'Vó Joana Silva'],
      [3, 'Renata Vieira'],
    ])
    expect((await mem.getProdutos()).map((p) => p.id)).toEqual([1, 2])
    expect((await mem.getServicos()).map((s) => s.id)).toEqual([1, 2, 3])
    expect(await mem.getMeta('cargaEm')).toBe('2026-11-11T12:00:00Z')
    get.mockRestore()
  })

  it('API sem a lista de excluídos (versão anterior): refaz a carga completa', async () => {
    const mem = createMemoryDb()
    await mem.init()
    await carga(mem)
    const cargaEm = await mem.getMeta('cargaEm')
    const base = seedCarga()
    const get = jest
      .spyOn(api, 'get')
      .mockResolvedValueOnce({ ...base, clientes: [], produtos: [], servicos: [] }) // delta sem `removidos`
      .mockResolvedValueOnce({ ...base, clientes: [base.clientes[0]] }) // completa

    await carga(mem, Date.parse(cargaEm!) + 60_000)

    expect(get).toHaveBeenNthCalledWith(2, '/api/sync/carga')
    expect((await mem.getClientes()).map((c) => c.id)).toEqual([1])
    get.mockRestore()
  })

  it('depois de 7 dias a carga volta a ser completa', async () => {
    const mem = createMemoryDb()
    await mem.init()
    await carga(mem)
    const cargaEm = await mem.getMeta('cargaEm')
    const get = jest.spyOn(api, 'get')

    await carga(mem, Date.parse(cargaEm!) + CARGA_COMPLETA_A_CADA_MS + 1)

    expect(get).toHaveBeenCalledTimes(1)
    expect(get).toHaveBeenCalledWith('/api/sync/carga')
    get.mockRestore()
  })

  it('carga salva a configuração da empresa vinda do servidor', async () => {
    const mem = createMemoryDb()
    await mem.init()

    await carga(mem)

    const config = await getConfig(mem)
    expect(config.modoAgendaAgente).toBe('Flexivel')
    expect(config.controlaEstoque).toBe(true)
  })

  it('getConfig devolve o default seguro quando não há config local', async () => {
    const mem = createMemoryDb()
    await mem.init()

    expect(await getConfig(mem)).toEqual(DEFAULT_CONFIG)
  })

  it('carga salva os materiais sugeridos vindos do servidor', async () => {
    const mem = createMemoryDb()
    await mem.init()

    await carga(mem)

    const sugeridos = await getSugeridos(mem)
    expect(sugeridos.length).toBeGreaterThan(0)
    expect(sugeridos[0]).toHaveProperty('servicoId')
    expect(sugeridos[0]).toHaveProperty('produtoId')
  })

  it('initialSync popula referência, agenda e histórico com um pedido só', async () => {
    const mem = createMemoryDb()
    await mem.init()
    const get = jest.spyOn(api, 'get')

    const r = await initialSync(mem)
    expect(r.clientes).toBe(3)
    expect(r.agenda).toBe(3)

    const agenda = await mem.getAgenda()
    expect(agenda).toHaveLength(3)
    expect(agenda[0].clienteNome).toBeTruthy()
    expect(await mem.getHistorico()).toHaveLength(3)
    expect(get.mock.calls.map(([path]) => path).filter((p) => String(p).startsWith('/api/atendimento/agenda'))).toHaveLength(0)
    get.mockRestore()
  })

  it('com API antiga (sem agenda na Carga), busca a agenda à parte', async () => {
    const mem = createMemoryDb()
    await mem.init()
    const { agenda: _a, historico: _h, ...antiga } = seedCarga()
    const real = api.get.bind(api)
    const get = jest.spyOn(api, 'get').mockImplementation(((path: string) =>
      path.startsWith('/api/sync/carga') ? Promise.resolve(antiga) : real(path)) as typeof api.get)

    const r = await initialSync(mem)
    expect(r.agenda).toBe(3)
    expect(await mem.getAgenda()).toHaveLength(3)
    expect(get.mock.calls.some(([path]) => String(path).startsWith('/api/atendimento/agenda'))).toBe(true)
    get.mockRestore()
  })

  it('descarga empurra pendentes e marca como sincronizado', async () => {
    const mem = createMemoryDb()
    await mem.addCliente({
      uuid: 'c1', nome: 'Novo', cpf: '11122233344', telefone: null,
      logradouro: null, numero: null, bairro: null, cidade: null, cep: null, syncedAt: null,
    })
    await mem.addAtendimento({
      uuid: 'a1', clienteId: 1, status: 'Concluido', dataRegistro: '2026-08-11', dataAgendada: null,
      itensProduto: [{ produtoId: 1, quantidade: 2 }], itensServico: [], syncedAt: null,
    })

    const r = await descarga(mem)
    expect(r.clientesImportados).toBe(1)
    expect(r.atendimentosImportados).toBe(1)
    expect(await mem.getPendingAtendimentos()).toHaveLength(0)
    expect((await mem.getPendingClientes())[0].syncedAt).not.toBeNull()
  })

  it('descarga manda a conclusão de atendimento do servidor separada dos novos', async () => {
    const mem = createMemoryDb()
    await mem.addAtendimento({
      uuid: 'novo', clienteId: 1, status: 'Concluido', dataRegistro: '2026-10-20', dataAgendada: null,
      itensProduto: [{ uuid: 'i1', produtoId: 1, quantidade: 1 }], itensServico: [], syncedAt: null,
    })
    await mem.addAtendimento({
      uuid: 'at-101', clienteId: 1, status: 'Concluido', dataRegistro: '2026-10-20', dataAgendada: null,
      itensProduto: [{ uuid: 'i2', produtoId: 1, precoUnitario: 60, quantidade: 1 }], itensServico: [], existente: true, syncedAt: null,
    })
    const post = jest.spyOn(api, 'post')

    const r = await descarga(mem)

    const enviado = post.mock.calls[0][1] as SyncDescargaRequest
    expect(enviado.atendimentos.map((a) => a.uuid)).toEqual(['novo'])
    expect(enviado.conclusoes).toEqual([
      { uuid: 'at-101', status: 'Concluido', itensProduto: [{ uuid: 'i2', produtoId: 1, precoUnitario: 60, quantidade: 1 }], itensServico: [] },
    ])
    expect(r.conclusoesImportadas).toBe(1)
    expect(await mem.getPendingAtendimentos()).toHaveLength(0)
    post.mockRestore()
  })

  it('apaga só atendimento ainda não enviado', async () => {
    const mem = createMemoryDb()
    for (const [uuid, syncedAt] of [['pend', null], ['enviado', '2026-10-20T12:00:00Z']] as const) {
      await mem.addAtendimento({
        uuid, clienteId: 1, status: 'Concluido', dataRegistro: '2026-10-20', dataAgendada: null,
        itensProduto: [], itensServico: [], syncedAt,
      })
    }
    await mem.deleteAtendimento('pend')
    await mem.deleteAtendimento('enviado')
    expect((await mem.getAtendimentos()).map((a) => a.uuid)).toEqual(['enviado'])
  })

  it('descarga mantém pendente o que o servidor rejeitou', async () => {
    const mem = createMemoryDb()
    await mem.addCliente({
      uuid: 'c-ok', nome: 'Aceito', cpf: '11122233344', telefone: null,
      logradouro: null, numero: null, bairro: null, cidade: null, cep: null, syncedAt: null,
    })
    await mem.addCliente({
      uuid: 'c-ruim', nome: 'Rejeitado', cpf: '55566677788', telefone: null,
      logradouro: null, numero: null, bairro: null, cidade: null, cep: null, syncedAt: null,
    })
    for (const uuid of ['A-OK', 'a-ruim']) {
      await mem.addAtendimento({
        uuid, clienteId: 1, status: 'Concluido', dataRegistro: '2026-08-11', dataAgendada: null,
        itensProduto: [], itensServico: [], syncedAt: null,
      })
    }
    const post = jest.spyOn(api, 'post').mockImplementation(porLeva({
      clientesImportados: 1,
      atendimentosImportados: 1,
      clientesSincronizados: ['c-ok'],
      atendimentosSincronizados: ['a-ok'], // Guid do servidor vem em minúsculas
      erros: ["Atendimento 'a-ruim': Estoque insuficiente para produto 'Gás'."],
      sincronizadoEm: '2026-08-11T12:00:00Z',
    }))

    const r = await descarga(mem)

    expect(r.erros).toHaveLength(1)
    expect((await mem.getPendingAtendimentos()).map((a) => a.uuid)).toEqual(['a-ruim'])
    const clientes = await mem.getPendingClientes()
    expect(clientes.find((c) => c.uuid === 'c-ok')?.syncedAt).not.toBeNull()
    expect(clientes.find((c) => c.uuid === 'c-ruim')?.syncedAt).toBeNull()
    const enviado = post.mock.calls[0][1] as SyncDescargaRequest
    expect(enviado.clientes.map((c) => c.uuid)).toEqual(['c-ok', 'c-ruim'])
    post.mockRestore()
  })

  it('guarda o motivo de cada recusa e, no atendimento de cliente recusado, mostra o do cliente', async () => {
    const mem = createMemoryDb()
    await mem.addCliente({
      uuid: 'c-ruim', nome: 'Joana', cpf: '11111111111', telefone: null,
      logradouro: null, numero: null, bairro: null, cidade: null, cep: null, syncedAt: null,
    })
    const base = { status: 'Concluido' as const, dataRegistro: '2026-08-11', dataAgendada: null, itensProduto: [], itensServico: [], syncedAt: null }
    await mem.addAtendimento({ ...base, uuid: 'a-cli', clienteId: null, clienteUuid: 'c-ruim' })
    await mem.addAtendimento({ ...base, uuid: 'A-EST', clienteId: 1 })
    const post = jest.spyOn(api, 'post').mockImplementation(porLeva({
      clientesImportados: 0,
      atendimentosImportados: 0,
      clientesSincronizados: [],
      atendimentosSincronizados: [],
      erros: ['x', 'y', 'z', 'w'],
      recusas: [
        { uuid: 'c-ruim', motivo: 'CPF inválido.' },
        { uuid: 'a-cli', motivo: 'Cliente c-ruim não encontrado.' },
        { uuid: 'a-est', motivo: "Estoque insuficiente para produto 'Gás'." },
        { uuid: 'a-est', motivo: 'Data de registro inválida.' },
      ],
      sincronizadoEm: '2026-08-11T12:00:00Z',
    }))

    await descarga(mem)

    const recusas = await getRecusas(mem)
    const pend = await mem.getPendingAtendimentos()
    expect(motivoDaRecusa(pend.find((a) => a.uuid === 'a-cli')!, recusas)).toBe('Cliente não aceito: CPF inválido.')
    expect(motivoDaRecusa(pend.find((a) => a.uuid === 'A-EST')!, recusas)).toBe(
      "Estoque insuficiente para produto 'Gás'. Data de registro inválida.",
    )
    post.mockRestore()
  })

  it('motivo do serviço novo recusado e motivo do próprio atendimento', () => {
    const semItens = { clienteUuid: null, itensServico: [] }
    expect(
      motivoDaRecusa(
        { uuid: 'x', clienteUuid: null, itensServico: [{ servicoId: null, servicoUuid: 'S1', quantidade: 1 }] },
        { s1: 'informe o valor do serviço.' },
      ),
    ).toBe('Serviço novo não aceito: informe o valor do serviço.')
    expect(motivoDaRecusa({ uuid: 'x', ...semItens }, { x: 'identificador em conflito.' })).toBe('Identificador em conflito.')
    expect(motivoDaRecusa({ uuid: 'y', ...semItens }, { x: 'outro' })).toBeNull()
  })

  it('descarga envia clienteUuid e religa ao id do servidor, inclusive o rejeitado', async () => {
    const mem = createMemoryDb()
    await mem.addCliente({
      uuid: 'c-novo', nome: 'Novo', cpf: '11122233344', telefone: null,
      logradouro: null, numero: null, bairro: null, cidade: null, cep: null, syncedAt: null,
    })
    for (const uuid of ['a-ok', 'a-ruim']) {
      await mem.addAtendimento({
        uuid, clienteId: null, clienteUuid: 'c-novo', status: 'Concluido', dataRegistro: '2026-08-11',
        dataAgendada: null, itensProduto: [], itensServico: [], syncedAt: null,
      })
    }
    const post = jest.spyOn(api, 'post').mockImplementation(porLeva({
      clientesImportados: 1,
      atendimentosImportados: 1,
      clientesSincronizados: ['C-NOVO'],
      atendimentosSincronizados: ['a-ok'],
      clientesMapeados: [{ uuid: 'C-NOVO', id: 77 }],
      erros: ["Atendimento 'a-ruim': Estoque insuficiente."],
      sincronizadoEm: '2026-08-11T12:00:00Z',
    }))

    await descarga(mem)

    // Primeiro a leva do cliente; os atendimentos já saem religados ao id do servidor.
    expect((post.mock.calls[0][1] as SyncDescargaRequest).clientes.map((c) => c.uuid)).toEqual(['c-novo'])
    const enviado = post.mock.calls[1][1] as SyncDescargaRequest
    expect(enviado.atendimentos.map((a) => [a.clienteId, a.clienteUuid])).toEqual([[77, null], [77, null]])
    const pendente = await mem.getPendingAtendimentos()
    expect(pendente).toHaveLength(1)
    expect(pendente[0]).toMatchObject({ uuid: 'a-ruim', clienteId: 77, clienteUuid: null })
    post.mockRestore()
  })

  it('descarga envia serviço criado offline e religa os itens ao id do servidor', async () => {
    const mem = createMemoryDb()
    await mem.addServico({
      uuid: 's-novo', descricao: 'Limpeza de dreno', tipoCobranca: 'Empreitada',
      valorHora: null, valorEmpreitada: 120, syncedAt: null,
    })
    for (const uuid of ['a-ok', 'a-ruim']) {
      await mem.addAtendimento({
        uuid, clienteId: 1, status: 'Concluido', dataRegistro: '2026-10-17', dataAgendada: null,
        itensProduto: [], itensServico: [{ servicoId: null, servicoUuid: 's-novo', quantidade: 1 }], syncedAt: null,
      })
    }
    const post = jest.spyOn(api, 'post').mockImplementation(porLeva({
      clientesImportados: 0,
      servicosImportados: 1,
      atendimentosImportados: 1,
      clientesSincronizados: [],
      servicosSincronizados: ['S-NOVO'],
      servicosMapeados: [{ uuid: 'S-NOVO', id: 55 }],
      atendimentosSincronizados: ['a-ok'],
      erros: ["Atendimento 'a-ruim': Estoque insuficiente."],
      sincronizadoEm: '2026-10-17T12:00:00Z',
    }))

    const r = await descarga(mem)

    const enviado = post.mock.calls[0][1] as SyncDescargaRequest
    expect(enviado.servicos).toEqual([
      { uuid: 's-novo', descricao: 'Limpeza de dreno', tipoCobranca: 'Empreitada', valorHora: null, valorEmpreitada: 120 },
    ])
    // A leva dos atendimentos vai depois, com o item já religado ao id do servidor.
    const atendimentos = post.mock.calls[1][1] as SyncDescargaRequest
    expect(atendimentos.atendimentos[0].itensServico).toEqual([{ servicoId: 55, servicoUuid: null, quantidade: 1 }])
    expect(r.servicosImportados).toBe(1)
    expect((await mem.getPendingServicos())[0].syncedAt).not.toBeNull()
    const pendente = await mem.getPendingAtendimentos()
    expect(pendente).toHaveLength(1)
    expect(pendente[0].itensServico).toEqual([{ servicoId: 55, servicoUuid: null, quantidade: 1 }])
    post.mockRestore()
  })

  // MOB-02: a conclusão recusada na mesma leva que aceitou o serviço novo não pode perder o uuid do item.
  it('religar o serviço offline mantém o uuid e o preço do item da conclusão', async () => {
    const mem = createMemoryDb()
    await mem.addServico({
      uuid: 's-novo', descricao: 'Limpeza de dreno', tipoCobranca: 'Empreitada',
      valorHora: null, valorEmpreitada: 120, syncedAt: null,
    })
    await mem.addAtendimento({
      uuid: 'at-201', clienteId: 1, status: 'Concluido', dataRegistro: '2026-10-17', dataAgendada: null,
      itensProduto: [], existente: true, syncedAt: null,
      itensServico: [{ uuid: 'item-1', servicoId: null, servicoUuid: 's-novo', precoUnitario: 150, quantidade: 1 }],
    })
    const post = jest.spyOn(api, 'post').mockImplementation(porLeva({
      clientesImportados: 0, servicosImportados: 1, atendimentosImportados: 0, conclusoesImportadas: 0,
      clientesSincronizados: [], servicosSincronizados: ['s-novo'], servicosMapeados: [{ uuid: 's-novo', id: 55 }],
      atendimentosSincronizados: [], erros: ["Conclusão 'at-201': Estoque insuficiente."],
      recusas: [{ uuid: 'at-201', motivo: 'Estoque insuficiente.' }],
      sincronizadoEm: '2026-10-17T12:00:00Z',
    }))

    await descarga(mem)

    const [pendente] = await mem.getPendingAtendimentos()
    expect(pendente.itensServico).toEqual([
      { uuid: 'item-1', servicoId: 55, servicoUuid: null, precoUnitario: 150, quantidade: 1 },
    ])
    post.mockRestore()
  })

  it('conclusão que já perdeu o uuid do item ganha um novo e reenvia sempre o mesmo', async () => {
    const mem = createMemoryDb()
    await mem.addAtendimento({
      uuid: 'at-202', clienteId: 1, status: 'Concluido', dataRegistro: '2026-10-17', dataAgendada: null,
      itensProduto: [{ uuid: 'p-1', produtoId: 1, quantidade: 1 }], existente: true, syncedAt: null,
      itensServico: [{ servicoId: 55, servicoUuid: null, quantidade: 1 }],
    })
    const recusa = {
      clientesImportados: 0, servicosImportados: 0, atendimentosImportados: 0, conclusoesImportadas: 0,
      clientesSincronizados: [], servicosSincronizados: [], atendimentosSincronizados: [],
      erros: ["Conclusão 'at-202': Estoque insuficiente."], recusas: [{ uuid: 'at-202', motivo: 'Estoque insuficiente.' }],
      sincronizadoEm: '2026-10-17T12:00:00Z',
    }
    const post = jest.spyOn(api, 'post').mockResolvedValueOnce(recusa).mockResolvedValueOnce(recusa)

    await descarga(mem)
    await descarga(mem)

    const primeiro = (post.mock.calls[0][1] as SyncDescargaRequest).conclusoes![0]
    const segundo = (post.mock.calls[1][1] as SyncDescargaRequest).conclusoes![0]
    expect(primeiro.itensServico[0].uuid).toEqual(expect.any(String))
    expect(primeiro.itensProduto[0].uuid).toBe('p-1')
    expect(segundo.itensServico[0].uuid).toBe(primeiro.itensServico[0].uuid)
    post.mockRestore()
  })

  // API-05: muita coisa acumulada offline sai em levas, cadastros antes dos atendimentos.
  it('descarga grande sai em levas dentro dos limites da API', async () => {
    const mem = createMemoryDb()
    for (let i = 0; i < 120; i++) {
      await mem.addCliente({
        uuid: `c-${i}`, nome: `Cliente ${i}`, cpf: `${i}`.padStart(11, '0'), telefone: null,
        logradouro: null, numero: null, bairro: null, cidade: null, cep: null, syncedAt: null,
      })
    }
    for (let i = 0; i < 250; i++) {
      await mem.addAtendimento({
        uuid: `a-${i}`, clienteId: 1, status: 'Concluido', dataRegistro: '2026-08-11', dataAgendada: null,
        itensProduto: [], itensServico: [], syncedAt: null,
      })
    }
    const todos = (b: SyncDescargaRequest) => [...b.clientes, ...b.atendimentos].map((x) => x.uuid)
    const post = jest.spyOn(api, 'post').mockImplementation((_p, body) => {
      const b = body as SyncDescargaRequest
      return porLeva({
        clientesImportados: b.clientes.length, atendimentosImportados: b.atendimentos.length,
        clientesSincronizados: b.clientes.map((c) => c.uuid), atendimentosSincronizados: b.atendimentos.map((a) => a.uuid),
      })(_p, body)
    })

    const r = await descarga(mem)

    const levas = post.mock.calls.map((c) => c[1] as SyncDescargaRequest)
    expect(levas.map((b) => [b.clientes.length, b.atendimentos.length])).toEqual([[100, 0], [20, 0], [0, 100], [0, 100], [0, 50]])
    expect(new Set(levas.flatMap(todos)).size).toBe(370)
    expect(r.clientesImportados).toBe(120)
    expect(r.atendimentosImportados).toBe(250)
    expect(await mem.getPendingAtendimentos()).toHaveLength(0)
    post.mockRestore()
  })

  it('fatiar respeita o teto de bytes e manda sozinho o item grande', () => {
    const itens = ['a'.repeat(30), 'b'.repeat(30), 'c'.repeat(200), 'd']
    expect(fatiar(itens, 10, 70).map((l) => l.length)).toEqual([2, 1, 1])
  })

  it('leva que falha no meio guarda o que já foi aceito e segue pendente o resto', async () => {
    const mem = createMemoryDb()
    await mem.addCliente({
      uuid: 'c-1', nome: 'Aceito', cpf: '11122233344', telefone: null,
      logradouro: null, numero: null, bairro: null, cidade: null, cep: null, syncedAt: null,
    })
    await mem.addAtendimento({
      uuid: 'a-1', clienteId: 1, status: 'Concluido', dataRegistro: '2026-08-11', dataAgendada: null,
      itensProduto: [], itensServico: [], syncedAt: null,
    })
    const post = jest.spyOn(api, 'post')
      .mockImplementationOnce(porLeva({ clientesImportados: 1, clientesSincronizados: ['c-1'] }))
      .mockRejectedValueOnce(new ApiError(429, 'Muitas tentativas.'))

    await expect(descarga(mem)).rejects.toMatchObject({ status: 429 })

    expect((await mem.getPendingClientes())[0].syncedAt).not.toBeNull()
    expect((await mem.getPendingAtendimentos()).map((a) => a.uuid)).toEqual(['a-1'])
    post.mockRestore()
  })

  // MOB-03: o envio recusado não impede de receber agenda e catálogo.
  it('envio recusado ainda baixa a Carga e mostra o motivo', async () => {
    const mem = createMemoryDb()
    await mem.addAtendimento({
      uuid: 'a-1', clienteId: 1, status: 'Concluido', dataRegistro: '2026-08-11', dataAgendada: null,
      itensProduto: [], itensServico: [], syncedAt: null,
    })
    const post = jest.spyOn(api, 'post').mockRejectedValueOnce(new ApiError(413, 'Envio grande demais. Tente enviar menos dados por vez.'))
    const get = jest.spyOn(api, 'get')

    const erro = await sincronizar(mem).catch((e: unknown) => e)

    expect(erro).toBeInstanceOf(ApiError)
    expect(get.mock.calls.some(([path]) => String(path).startsWith('/api/sync/carga'))).toBe(true)
    expect((await mem.getClientes()).length).toBeGreaterThan(0)
    expect(mensagemDaFalha(erro)).toBe('O servidor recusou o envio: Envio grande demais. Tente enviar menos dados por vez.')
    post.mockRestore()
    get.mockRestore()
  })

  it('mensagem da falha diz o que o agente pode fazer', () => {
    expect(mensagemDaFalha(new ApiError(429, 'x'))).toBe('Muitas sincronizações seguidas. Aguarde um minuto e tente de novo.')
    expect(mensagemDaFalha(new ApiError(428, 'x'))).toBe('Aceite os termos de uso para sincronizar.')
    expect(mensagemDaFalha(new ApiError(503, 'x'))).toBe('O servidor falhou. Seus dados seguem no aparelho; tente de novo em instantes.')
    expect(mensagemDaFalha(new Error(MENSAGEM_SEM_RESPOSTA))).toBe(MENSAGEM_SEM_RESPOSTA)
    expect(mensagemDaFalha(new TypeError('Network request failed'))).toBe('Falha ao sincronizar. Tente novamente com internet.')
  })

  it('serviço rejeitado pelo servidor segue pendente', async () => {
    const mem = createMemoryDb()
    await mem.addServico({
      uuid: 's-ruim', descricao: 'Visita', tipoCobranca: 'PorHora', valorHora: 80, valorEmpreitada: null, syncedAt: null,
    })
    const post = jest.spyOn(api, 'post').mockResolvedValueOnce({
      clientesImportados: 0,
      atendimentosImportados: 0,
      clientesSincronizados: [],
      atendimentosSincronizados: [],
      erros: ["Servico 'Visita': o cadastro de servico pelo app esta desligado."],
      sincronizadoEm: '2026-10-17T12:00:00Z',
    })

    const r = await descarga(mem)

    expect(r.erros).toHaveLength(1)
    expect((await mem.getPendingServicos())[0].syncedAt).toBeNull()
    post.mockRestore()
  })

  it('carga é sempre completa, mesmo após uma sincronização anterior', async () => {
    const mem = createMemoryDb()
    await mem.init()
    await mem.setMeta('lastSync', '2026-08-11T12:00:00Z')
    const get = jest.spyOn(api, 'get')

    await carga(mem)

    expect(get).toHaveBeenCalledWith('/api/sync/carga')
    get.mockRestore()
  })

  it('descarga sem pendências retorna zeros e esquece as recusas antigas', async () => {
    const mem = createMemoryDb()
    await mem.setMeta('recusas', JSON.stringify({ velho: 'CPF inválido.' }))
    const r = await descarga(mem)
    expect(r.atendimentosImportados).toBe(0)
    expect(r.clientesImportados).toBe(0)
    expect(await getRecusas(mem)).toEqual({})
  })
})

describe('sync.sincronizar', () => {
  it('sem nada pendente, ainda baixa a Carga e a agenda', async () => {
    const mem = createMemoryDb()
    await mem.init()

    const r = await sincronizar(mem)

    expect(r.enviado.atendimentosImportados).toBe(0)
    expect(r.recebido.agenda).toBe(3)
    expect((await mem.getClientes()).length).toBe(3)
    expect(resumoSincronizacao(r)).toBe('Dados atualizados. Agenda de hoje: 3 visitas.')
  })

  it('resumo cita o que foi enviado e o que ficou pendente', () => {
    const recebido = { clientes: 0, produtos: 0, servicos: 0, agenda: 1 }
    expect(
      resumoSincronizacao({ enviado: { clientesImportados: 1, servicosImportados: 0, atendimentosImportados: 1, conclusoesImportadas: 1, erros: [] }, recebido }),
    ).toBe('Enviados: 2 atendimento(s), 1 cliente(s). Agenda de hoje: 1 visita.')
    expect(
      resumoSincronizacao({ enviado: { clientesImportados: 0, servicosImportados: 0, atendimentosImportados: 0, conclusoesImportadas: 0, erros: ['A: x'] }, recebido }),
    ).toContain('1 não enviado(s)')
    expect(
      resumoSincronizacao({ enviado: { clientesImportados: 0, servicosImportados: 0, atendimentosImportados: 0, conclusoesImportadas: 0, erros: ['A: x', 'B: y'] }, recebido }),
    ).toBe('Enviados: 0 atendimento(s), 0 cliente(s). 2 não enviado(s), seguem pendentes: A: x O motivo de cada um aparece em Atendimentos.')
  })
})
