using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using MicroERP.Api.Data;
using MicroERP.Api.Models;
using MicroERP.Api.Repositories.Interfaces;

namespace MicroERP.Api.Repositories;

// A configuração é lida a cada item lançado e quase nunca muda: a leitura sem
// rastreamento fica em memória e sai de lá ao salvar. A validade curta cobre o que a
// limpeza não alcança: outra instância da API no ar (na troca de versão) ou uma leitura
// que começou antes do salvamento e terminou depois.
public sealed class ConfiguracaoRepository : IConfiguracaoRepository
{
    public static readonly TimeSpan Validade = TimeSpan.FromMinutes(5);

    private readonly AppDbContext _dbContext;
    private readonly IMemoryCache? _cache;

    // cache nulo (testes): lê sempre do banco.
    public ConfiguracaoRepository(AppDbContext dbContext, IMemoryCache? cache = null)
    {
        _dbContext = dbContext;
        _cache = cache;
    }

    private static object Chave(long empresaId) => (nameof(ConfiguracaoRepository), empresaId);

    // Sem rastreamento, o objeto pode ser compartilhado entre requisições: só leitura.
    public async Task<Configuracao?> GetByEmpresaAsync(long empresaId, bool track, CancellationToken cancellationToken)
    {
        if (!track && _cache?.Get<Configuracao>(Chave(empresaId)) is { } guardada) return guardada;

        var query = _dbContext.Configuracoes
            .Include(c => c.Empresa)
            .Where(c => c.EmpresaId == empresaId);

        if (!track)
        {
            query = query.AsNoTracking();
        }

        var configuracao = await query.FirstOrDefaultAsync(cancellationToken);
        if (!track && configuracao is not null) _cache?.Set(Chave(empresaId), configuracao, Validade);
        return configuracao;
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken)
    {
        var empresas = _dbContext.ChangeTracker.Entries<Configuracao>().Select(e => e.Entity.EmpresaId).ToList();
        await _dbContext.SaveChangesAsync(cancellationToken);
        foreach (var empresaId in empresas) _cache?.Remove(Chave(empresaId));
    }
}