using Microsoft.EntityFrameworkCore;
using MicroERP.Api.Data;
using MicroERP.Api.DTOs;
using MicroERP.Api.Enums;
using MicroERP.Api.Models;
using MicroERP.Api.Repositories.Interfaces;

namespace MicroERP.Api.Repositories;

public sealed class AtendimentoRepository : IAtendimentoRepository
{
    private readonly AppDbContext _dbContext;

    public AtendimentoRepository(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    // PAG-01: a lista do web, paginada, com os filtros da tela e o cliente junto. Ordem
    // da tela: a data agendada, senão a de registro, da mais recente para a mais antiga.
    // porRegistro: só a data de registro (os "últimos atendimentos" do Dashboard).
    public Task<(List<Atendimento> Itens, int Total)> GetPaginaAsync(long empresaId, int pagina, int tamanho,
        string? busca, StatusAtendimento? status, long? clienteId, bool porRegistro, CancellationToken cancellationToken, string? recebimento = null)
    {
        var query = _dbContext.Atendimentos
            .AsNoTracking()
            .Where(a => a.EmpresaId == empresaId && a.DeletedAt == null);

        if (status.HasValue) query = query.Where(a => a.Status == status.Value);
        // Cobrança: "a receber" = concluído sem pagamento; "pago" = com pagamento registrado.
        if (recebimento == MicroERP.Api.DTOs.AtendimentoFiltroQuery.RecebimentoAReceber)
            query = query.Where(a => a.Status == StatusAtendimento.Concluido && a.PagoEm == null);
        else if (recebimento == MicroERP.Api.DTOs.AtendimentoFiltroQuery.RecebimentoPago)
            query = query.Where(a => a.PagoEm != null);
        if (clienteId.HasValue) query = query.Where(a => a.ClienteId == clienteId.Value);
        if (!string.IsNullOrWhiteSpace(busca))
        {
            var termo = FuncoesSql.NormalizarTermo(busca);
            query = query.Where(a =>
                FuncoesSql.Translate(a.Cliente!.Nome.ToLower(), FuncoesSql.ComAcento, FuncoesSql.SemAcento).Contains(termo)
                || a.ItensServico.Any(i => i.DeletedAt == null
                    && FuncoesSql.Translate(i.Servico!.Descricao.ToLower(), FuncoesSql.ComAcento, FuncoesSql.SemAcento).Contains(termo))
                || a.ItensProduto.Any(i => i.DeletedAt == null
                    && FuncoesSql.Translate((i.Descricao ?? i.Produto!.Nome).ToLower(), FuncoesSql.ComAcento, FuncoesSql.SemAcento).Contains(termo)));
        }

        var ordenada = porRegistro
            ? query.OrderByDescending(a => a.DataRegistro)
            : query.OrderByDescending(a => a.DataAgendada ?? a.DataRegistro);
        return ordenada
            .ThenByDescending(a => a.Id)
            .Include(a => a.Cliente)
            .ToPaginaAsync(pagina, tamanho, cancellationToken);
    }

    // PAG-01: os números das abas da tela de Atendimentos.
    public async Task<(int Quantidade, decimal Valor)> ContarAReceberAsync(long empresaId, CancellationToken cancellationToken)
    {
        var aReceber = _dbContext.Atendimentos.AsNoTracking()
            .Where(a => a.EmpresaId == empresaId && a.DeletedAt == null && a.Status == StatusAtendimento.Concluido && a.PagoEm == null);
        return (await aReceber.CountAsync(cancellationToken), await aReceber.SumAsync(a => a.ValorTotal, cancellationToken));
    }

    public async Task<Dictionary<StatusAtendimento, int>> ContarPorStatusAsync(long empresaId, CancellationToken cancellationToken)
    {
        var linhas = await _dbContext.Atendimentos
            .AsNoTracking()
            .Where(a => a.EmpresaId == empresaId && a.DeletedAt == null)
            .GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Total = g.Count() })
            .ToListAsync(cancellationToken);
        return linhas.ToDictionary(l => l.Status, l => l.Total);
    }

    // PAG-02: resumo da linha (primeiro serviço vivo, senão o primeiro produto) em uma
    // consulta só, com subconsultas escalares; as listas do web não precisam mais pedir
    // a agenda do ano inteiro só por ele.
    public async Task<Dictionary<long, string?>> GetResumosAsync(long empresaId, IReadOnlyCollection<long> ids, CancellationToken cancellationToken)
    {
        if (ids.Count == 0) return [];

        var linhas = await _dbContext.Atendimentos
            .AsNoTracking()
            .Where(a => a.EmpresaId == empresaId && ids.Contains(a.Id))
            .Select(a => new
            {
                a.Id,
                Servico = a.ItensServico
                    .Where(i => i.DeletedAt == null)
                    .OrderBy(i => i.Id)
                    .Select(i => i.Servico!.Descricao)
                    .FirstOrDefault(),
                Produto = a.ItensProduto
                    .Where(i => i.DeletedAt == null)
                    .OrderBy(i => i.Id)
                    .Select(i => i.Descricao ?? i.Produto!.Nome)
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        return linhas.ToDictionary(
            l => l.Id,
            l => !string.IsNullOrWhiteSpace(l.Servico) ? l.Servico
               : !string.IsNullOrWhiteSpace(l.Produto) ? l.Produto
               : null);
    }

    public async Task<List<Atendimento>> GetAgendaAsync(long empresaId, DateTime de, DateTime ate, long? usuarioId, bool historico, CancellationToken cancellationToken)
    {
        var query = _dbContext.Atendimentos
            .AsNoTracking()
            .Where(a => a.EmpresaId == empresaId && a.DeletedAt == null);

        // Com histórico, o atendimento registrado sem agendamento entra no dia em que
        // foi registrado (a Agenda do web vira o histórico da empresa). Sem ele, como
        // sempre: só o que tem data agendada (agenda do app).
        query = historico
            ? query.Where(a => (a.DataAgendada ?? a.DataRegistro) >= de && (a.DataAgendada ?? a.DataRegistro) <= ate)
            : query.Where(a => a.DataAgendada != null && a.DataAgendada >= de && a.DataAgendada <= ate);

        if (usuarioId.HasValue)
        {
            query = query.Where(a => a.UsuarioId == usuarioId.Value);
        }

        return await ParaAgenda(query.OrderBy(a => a.DataAgendada ?? a.DataRegistro).ThenBy(a => a.Id))
            .ToListAsync(cancellationToken);
    }

    // Avisos do dia: pendentes agendados de 'de' (inclusive) a 'ate' (exclusive).
    // Sem 'de', os atrasados: do mais recente para o mais antigo, até 'limite'.
    public async Task<List<Atendimento>> GetPendentesAgendadosAsync(long empresaId, DateTime? de, DateTime ate, long? usuarioId, int limite, CancellationToken cancellationToken)
    {
        var query = PendentesAgendados(empresaId, de, ate, usuarioId);
        // Desempate pelo Id: as consultas dos itens repetem este corte e precisam cair nos mesmos.
        query = de.HasValue
            ? query.OrderBy(a => a.DataAgendada).ThenBy(a => a.Id)
            : query.OrderByDescending(a => a.DataAgendada).ThenByDescending(a => a.Id);
        return await ParaAgenda(query.Take(limite)).ToListAsync(cancellationToken);
    }

    public Task<ProximoAtendimentoResponse?> GetProximoAsync(long empresaId, DateTime aPartirDe, CancellationToken cancellationToken) =>
        _dbContext.Atendimentos
            .AsNoTracking()
            .Where(a => a.EmpresaId == empresaId
                        && a.DeletedAt == null
                        && a.Status == StatusAtendimento.Pendente
                        && a.DataAgendada >= aPartirDe)
            .OrderBy(a => a.DataAgendada).ThenBy(a => a.Id)
            .Select(a => new ProximoAtendimentoResponse
            {
                Id = a.Id,
                DataAgendada = a.DataAgendada!.Value,
                // Excluído = ausente.
                ClienteNome = a.Cliente!.DeletedAt == null ? a.Cliente.Nome : string.Empty
            })
            .FirstOrDefaultAsync(cancellationToken);

    public Task<int> ContarPendentesAgendadosAsync(long empresaId, DateTime? de, DateTime ate, long? usuarioId, CancellationToken cancellationToken) =>
        PendentesAgendados(empresaId, de, ate, usuarioId).CountAsync(cancellationToken);

    private IQueryable<Atendimento> PendentesAgendados(long empresaId, DateTime? de, DateTime ate, long? usuarioId)
    {
        var query = _dbContext.Atendimentos
            .AsNoTracking()
            .Where(a => a.EmpresaId == empresaId
                        && a.DeletedAt == null
                        && a.Status == StatusAtendimento.Pendente
                        && a.DataAgendada != null
                        && a.DataAgendada < ate);
        if (de.HasValue) query = query.Where(a => a.DataAgendada >= de.Value);
        if (usuarioId.HasValue) query = query.Where(a => a.UsuarioId == usuarioId.Value);
        return query;
    }

    // Só os campos que AtendimentoService.MapAgendaItem usa, com serviços e produtos em
    // consultas separadas: juntos numa só, cada serviço se repetia para cada produto do
    // atendimento, com o cliente inteiro em cada linha.
    private static IQueryable<Atendimento> ParaAgenda(IQueryable<Atendimento> query) =>
        query
            .Select(a => new Atendimento
            {
                Id = a.Id,
                Uuid = a.Uuid,
                DataAgendada = a.DataAgendada,
                DataRegistro = a.DataRegistro,
                Status = a.Status,
                ValorTotal = a.ValorTotal,
                UsuarioId = a.UsuarioId,
                ClienteId = a.ClienteId,
                Cliente = new Cliente
                {
                    Nome = a.Cliente!.Nome,
                    Telefone = a.Cliente.Telefone,
                    Logradouro = a.Cliente.Logradouro,
                    Numero = a.Cliente.Numero,
                    Bairro = a.Cliente.Bairro,
                    Cidade = a.Cliente.Cidade,
                    Cep = a.Cliente.Cep,
                    Latitude = a.Cliente.Latitude,
                    Longitude = a.Cliente.Longitude,
                    DeletedAt = a.Cliente.DeletedAt
                },
                ItensServico = a.ItensServico
                    .Where(i => i.DeletedAt == null)
                    .OrderBy(i => i.Id)
                    .Select(i => new ItemServico
                    {
                        Id = i.Id,
                        Quantidade = i.Quantidade,
                        PrecoUnitario = i.PrecoUnitario,
                        Subtotal = i.Subtotal,
                        Servico = new Servico { Descricao = i.Servico!.Descricao }
                    }).ToList(),
                ItensProduto = a.ItensProduto
                    .Where(i => i.DeletedAt == null)
                    .OrderBy(i => i.Id)
                    .Select(i => new ItemProduto
                    {
                        Id = i.Id,
                        // Sem descrição própria, vale o nome do catálogo.
                        Descricao = i.Descricao ?? i.Produto!.Nome,
                        Quantidade = i.Quantidade,
                        PrecoUnitario = i.PrecoUnitario,
                        Subtotal = i.Subtotal
                    }).ToList()
            })
            .AsSplitQuery();

    public async Task<List<Atendimento>> GetHistoricoAsync(long empresaId, DateTime de, DateTime ate, long? usuarioId, int limite, CancellationToken cancellationToken)
    {
        var query = _dbContext.Atendimentos
            .AsNoTracking()
            .Where(a => a.EmpresaId == empresaId
                        && a.DeletedAt == null
                        && (a.DataAgendada ?? a.DataRegistro) >= de
                        && (a.DataAgendada ?? a.DataRegistro) <= ate);

        if (usuarioId.HasValue)
        {
            query = query.Where(a => a.UsuarioId == usuarioId.Value);
        }

        return await ParaAgenda(query
                .OrderByDescending(a => a.DataAgendada ?? a.DataRegistro)
                .ThenByDescending(a => a.Id)
                .Take(limite))
            .ToListAsync(cancellationToken);
    }

    public async Task<Atendimento?> GetByIdAsync(long empresaId, long id, bool track, CancellationToken cancellationToken)
    {
        var query = _dbContext.Atendimentos
            .Where(a => a.EmpresaId == empresaId && a.Id == id && a.DeletedAt == null);

        if (!track)
        {
            query = query.AsNoTracking();
        }

        return await query.FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<TravaAtendimento> TravarParaAlteracaoAsync(long empresaId, long id, CancellationToken cancellationToken)
    {
        var banco = _dbContext.Database;
        if (!banco.IsRelational()) return TravaAtendimento.Nenhuma;

        // Dentro da transação de quem chamou, só segura a linha; quem chamou confirma.
        var transacao = banco.CurrentTransaction is null
            ? await banco.BeginTransactionAsync(cancellationToken)
            : null;
        await TravaAtendimento.TravarLinhaAsync(_dbContext, empresaId, id, cancellationToken);
        return transacao is null ? TravaAtendimento.Nenhuma : new TravaAtendimento(transacao);
    }

    public async Task AddAsync(Atendimento atendimento, CancellationToken cancellationToken)
    {
        await _dbContext.Atendimentos.AddAsync(atendimento, cancellationToken);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        await _dbContext.SaveChangesAsync(cancellationToken);
    }
}