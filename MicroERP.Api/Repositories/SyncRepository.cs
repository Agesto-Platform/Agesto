using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using MicroERP.Api.Data;
using MicroERP.Api.DTOs;
using MicroERP.Api.Models;
using MicroERP.Api.Repositories.Interfaces;

namespace MicroERP.Api.Repositories;

public sealed class SyncRepository : ISyncRepository
{
    private readonly AppDbContext _dbContext;

    public SyncRepository(AppDbContext dbContext) => _dbContext = dbContext;

    public Task<List<ClienteResponse>> ClientesDesdeAsync(long empresaId, DateTime desde, CancellationToken cancellationToken) =>
        _dbContext.Clientes
            .AsNoTracking()
            .Where(c => c.EmpresaId == empresaId && c.DeletedAt == null && c.UpdatedAt > desde)
            .OrderBy(c => c.Nome)
            .Select(c => new ClienteResponse
            {
                Id = c.Id,
                Uuid = c.Uuid.ToString(),
                Nome = c.Nome,
                Telefone = c.Telefone,
                Cpf = c.Cpf,
                CreatedAt = c.CreatedAt,
                UpdatedAt = c.UpdatedAt
            })
            .ToListAsync(cancellationToken);

    public Task<List<ProdutoResponse>> ProdutosDesdeAsync(long empresaId, DateTime desde, CancellationToken cancellationToken) =>
        _dbContext.Produtos
            .AsNoTracking()
            .Where(p => p.EmpresaId == empresaId && p.DeletedAt == null && p.UpdatedAt > desde)
            .OrderBy(p => p.Nome)
            .Select(p => new ProdutoResponse
            {
                Id = p.Id,
                Uuid = p.Uuid.ToString(),
                Nome = p.Nome,
                Preco = p.Preco,
                QuantidadeEstoque = p.QuantidadeEstoque,
                CreatedAt = p.CreatedAt,
                UpdatedAt = p.UpdatedAt
            })
            .ToListAsync(cancellationToken);

    public Task<List<ServicoResponse>> ServicosDesdeAsync(long empresaId, DateTime desde, CancellationToken cancellationToken) =>
        _dbContext.Servicos
            .AsNoTracking()
            .Where(s => s.EmpresaId == empresaId && s.DeletedAt == null && s.UpdatedAt > desde)
            .OrderBy(s => s.Descricao)
            .Select(s => new ServicoResponse
            {
                Id = s.Id,
                Uuid = s.Uuid.ToString(),
                Descricao = s.Descricao,
                TipoCobranca = s.TipoCobranca,
                ValorHora = s.ValorHora,
                ValorEmpreitada = s.ValorEmpreitada,
                CreatedAt = s.CreatedAt,
                UpdatedAt = s.UpdatedAt
            })
            .ToListAsync(cancellationToken);

    // Com itens e cliente: o serviço mapeia em memória (nested + Uuid.ToString).
    public Task<List<Orcamento>> OrcamentosDesdeAsync(long empresaId, DateTime desde, CancellationToken cancellationToken) =>
        _dbContext.Orcamentos
            .AsNoTracking()
            .Where(o => o.EmpresaId == empresaId && o.DeletedAt == null && o.UpdatedAt > desde)
            .Include(o => o.Cliente)
            .Include(o => o.Itens)
            .OrderBy(o => o.DataRegistro)
            .ToListAsync(cancellationToken);

    public Task<RotulosItensOrcamento> RotulosAsync(long empresaId, IEnumerable<ItemOrcamento> itens, CancellationToken cancellationToken) =>
        OrcamentoRepository.CarregarRotulosAsync(_dbContext, empresaId, itens, cancellationToken);

    public Task<List<SyncSugeridoResponse>> SugeridosAsync(long empresaId, CancellationToken cancellationToken) =>
        _dbContext.ServicoItemSugeridos
            .AsNoTracking()
            .Where(s => s.EmpresaId == empresaId)
            .OrderBy(s => s.ServicoId)
            .Select(s => new SyncSugeridoResponse
            {
                ServicoId = s.ServicoId,
                ProdutoId = s.ProdutoId,
                QuantidadePadrao = s.QuantidadePadrao,
            })
            .ToListAsync(cancellationToken);

    public Task<ConfiguracaoResponse?> ConfiguracaoResponseAsync(long empresaId, CancellationToken cancellationToken) =>
        _dbContext.Configuracoes
            .AsNoTracking()
            .Where(c => c.EmpresaId == empresaId)
            .Select(c => new ConfiguracaoResponse
            {
                Id = c.Id,
                TipoOperacao = c.TipoOperacao,
                ModoAgendaAgente = c.ModoAgendaAgente,
                ControlaEstoque = c.ControlaEstoque,
                AgenteCadastraServico = c.AgenteCadastraServico,
                EmpresaId = c.EmpresaId,
                CreatedAt = c.CreatedAt,
                UpdatedAt = c.UpdatedAt
            })
            .FirstOrDefaultAsync(cancellationToken);

    // PERF-01: excluído desde = DeletedAt preenchido com UpdatedAt depois de 'desde'.
    public async Task<SyncRemovidosResponse> RemovidosDesdeAsync(long empresaId, DateTime desde, CancellationToken cancellationToken) => new()
    {
        Clientes = await _dbContext.Clientes.AsNoTracking()
            .Where(c => c.EmpresaId == empresaId && c.DeletedAt != null && c.UpdatedAt > desde)
            .Select(c => c.Id).ToListAsync(cancellationToken),
        Produtos = await _dbContext.Produtos.AsNoTracking()
            .Where(p => p.EmpresaId == empresaId && p.DeletedAt != null && p.UpdatedAt > desde)
            .Select(p => p.Id).ToListAsync(cancellationToken),
        Servicos = await _dbContext.Servicos.AsNoTracking()
            .Where(s => s.EmpresaId == empresaId && s.DeletedAt != null && s.UpdatedAt > desde)
            .Select(s => s.Id).ToListAsync(cancellationToken)
    };

    public Task<Configuracao?> ConfiguracaoAsync(long empresaId, CancellationToken cancellationToken) =>
        _dbContext.Configuracoes.AsNoTracking().FirstOrDefaultAsync(c => c.EmpresaId == empresaId, cancellationToken);

    public Task<UuidGravado?> ClientePorUuidAsync(Guid uuid, CancellationToken cancellationToken) =>
        _dbContext.Clientes.AsNoTracking()
            .Where(c => c.Uuid == uuid)
            .Select(c => new UuidGravado(c.Id, c.EmpresaId, c.DeletedAt))
            .FirstOrDefaultAsync(cancellationToken);

    public Task<UuidGravado?> ServicoPorUuidAsync(Guid uuid, CancellationToken cancellationToken) =>
        _dbContext.Servicos.AsNoTracking()
            .Where(s => s.Uuid == uuid)
            .Select(s => new UuidGravado(s.Id, s.EmpresaId, s.DeletedAt))
            .FirstOrDefaultAsync(cancellationToken);

    public Task<long?> EmpresaDoAtendimentoAsync(Guid uuid, CancellationToken cancellationToken) =>
        _dbContext.Atendimentos.AsNoTracking()
            .Where(a => a.Uuid == uuid)
            .Select(a => (long?)a.EmpresaId)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<long?> ClienteIdAsync(long empresaId, Guid uuid, CancellationToken cancellationToken) =>
        _dbContext.Clientes.AsNoTracking()
            .Where(c => c.Uuid == uuid && c.EmpresaId == empresaId && c.DeletedAt == null)
            .Select(c => (long?)c.Id)
            .FirstOrDefaultAsync(cancellationToken);

    public Task<long?> ServicoIdAsync(long empresaId, Guid uuid, CancellationToken cancellationToken) =>
        _dbContext.Servicos.AsNoTracking()
            .Where(s => s.Uuid == uuid && s.EmpresaId == empresaId && s.DeletedAt == null)
            .Select(s => (long?)s.Id)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<Atendimento?> AtendimentoParaConcluirAsync(long empresaId, Guid uuid, CancellationToken cancellationToken)
    {
        await TravaAtendimento.TravarLinhaAsync(_dbContext, empresaId, uuid, cancellationToken);
        return await _dbContext.Atendimentos
            .Include(a => a.ItensProduto)
            .Include(a => a.ItensServico)
            .FirstOrDefaultAsync(a => a.Uuid == uuid && a.EmpresaId == empresaId && a.DeletedAt == null, cancellationToken);
    }

    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken) =>
        _dbContext.Database.BeginTransactionAsync(cancellationToken);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => _dbContext.SaveChangesAsync(cancellationToken);

    public void LimparRastreamento() => _dbContext.ChangeTracker.Clear();
}
