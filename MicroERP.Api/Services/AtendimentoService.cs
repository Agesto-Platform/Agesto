using MicroERP.Api.DTOs;
using MicroERP.Api.Enums;
using MicroERP.Api.Models;
using MicroERP.Api.Repositories.Interfaces;
using MicroERP.Api.Services.Exceptions;
using MicroERP.Api.Services.Interfaces;

namespace MicroERP.Api.Services;

public sealed class AtendimentoService : IAtendimentoService
{
    // Dois meses cheios: cobre a visão de mês do web e a navegação para o mês seguinte.
    public const int PeriodoMaximoAgendaDias = 62;

    private readonly IAtendimentoRepository _atendimentoRepository;
    private readonly IClienteRepository _clienteRepository;
    private readonly IItemProdutoRepository _itemProdutoRepository;
    private readonly IItemServicoRepository _itemServicoRepository;
    private readonly IProdutoRepository _produtoRepository;
    private readonly IConfiguracaoRepository _configuracaoRepository;
    private readonly IUsuarioRepository _usuarioRepository;
    private readonly TimeProvider _relogio;

    // Atrasados no sino: os mais recentes; o total vem à parte.
    public const int MaxAtrasadosNosAvisos = 20;

    public AtendimentoService(
        IAtendimentoRepository atendimentoRepository,
        IClienteRepository clienteRepository,
        IItemProdutoRepository itemProdutoRepository,
        IItemServicoRepository itemServicoRepository,
        IProdutoRepository produtoRepository,
        IConfiguracaoRepository configuracaoRepository,
        IUsuarioRepository usuarioRepository,
        TimeProvider? relogio = null)
    {
        _relogio = relogio ?? TimeProvider.System;
        _atendimentoRepository = atendimentoRepository;
        _clienteRepository = clienteRepository;
        _itemProdutoRepository = itemProdutoRepository;
        _itemServicoRepository = itemServicoRepository;
        _produtoRepository = produtoRepository;
        _configuracaoRepository = configuracaoRepository;
        _usuarioRepository = usuarioRepository;
    }

    // O responsável precisa ser um usuário ativo da mesma empresa.
    private async Task ValidarResponsavelAsync(long empresaId, long usuarioId, CancellationToken cancellationToken)
    {
        var usuario = await _usuarioRepository.GetByIdAsync(empresaId, usuarioId, cancellationToken);
        if (usuario is null || !usuario.Ativo) throw new NotFoundException("Agente não encontrado.");
    }

    // Default seguro: controla. Quando false, os itens novos nao baixam estoque.
    private async Task<bool> ControlaEstoqueAsync(long empresaId, CancellationToken cancellationToken)
    {
        var config = await _configuracaoRepository.GetByEmpresaAsync(empresaId, false, cancellationToken);
        return config?.ControlaEstoque ?? true;
    }

    public async Task<PaginaResponse<AtendimentoResponse>> GetPaginaAsync(long empresaId, PaginacaoQuery paginacao, AtendimentoFiltroQuery? filtro, CancellationToken cancellationToken)
    {
        var (itens, total) = await _atendimentoRepository.GetPaginaAsync(
            empresaId, paginacao.PaginaOuPadrao, paginacao.TamanhoOuPadrao,
            filtro?.Busca, filtro?.Status, filtro?.ClienteId, filtro?.Ordem == AtendimentoFiltroQuery.OrdemRegistro, cancellationToken,
            filtro?.Recebimento);
        var resumos = await _atendimentoRepository.GetResumosAsync(empresaId, itens.Select(a => a.Id).ToList(), cancellationToken);
        return new PaginaResponse<AtendimentoResponse>
        {
            Itens = itens.Select(a => MapResponse(a, resumos.GetValueOrDefault(a.Id))).ToList(),
            Pagina = paginacao.PaginaOuPadrao,
            Tamanho = paginacao.TamanhoOuPadrao,
            Total = total
        };
    }

    public async Task<AtendimentoContagemResponse> ContarPorStatusAsync(long empresaId, CancellationToken cancellationToken)
    {
        var porStatus = await _atendimentoRepository.ContarPorStatusAsync(empresaId, cancellationToken);
        var (aReceber, valorAReceber) = await _atendimentoRepository.ContarAReceberAsync(empresaId, cancellationToken);
        return new AtendimentoContagemResponse
        {
            Todos = porStatus.Values.Sum(),
            Pendente = porStatus.GetValueOrDefault(StatusAtendimento.Pendente),
            Concluido = porStatus.GetValueOrDefault(StatusAtendimento.Concluido),
            Cancelado = porStatus.GetValueOrDefault(StatusAtendimento.Cancelado),
            AReceber = aReceber,
            ValorAReceber = valorAReceber
        };
    }

    // Cobrança mínima (TASKS L5): registra quando e como o cliente pagou, ou volta para "a receber".
    public async Task<AtendimentoResponse> RegistrarRecebimentoAsync(long empresaId, long id, AtendimentoRecebimentoRequest request, CancellationToken cancellationToken)
    {
        var atendimento = await _atendimentoRepository.GetByIdAsync(empresaId, id, true, cancellationToken)
            ?? throw new NotFoundException("Atendimento não encontrado.");

        if (request.PagoEm is null)
        {
            atendimento.LimparRecebimento();
        }
        else
        {
            if (atendimento.Status == StatusAtendimento.Cancelado)
                throw new ArgumentException("Atendimento cancelado não recebe pagamento.");
            if (request.Forma is null)
                throw new ArgumentException("Informe a forma de pagamento.");
            // Recebimento é algo que já aconteceu: data futura é erro de digitação (E2E-11).
            if (request.PagoEm > FusoBrasilia.DiaLocal(_relogio.GetUtcNow().UtcDateTime))
                throw new ArgumentException("A data do recebimento não pode ser depois de hoje.");
            atendimento.PagoEm = request.PagoEm;
            atendimento.FormaPagamento = request.Forma;
            atendimento.ValorRecebido = atendimento.ValorTotal;
        }
        atendimento.UpdatedAt = DateTime.UtcNow;
        await _atendimentoRepository.SaveChangesAsync(cancellationToken);

        var cliente = await _clienteRepository.GetByIdAsync(empresaId, atendimento.ClienteId, false, cancellationToken);
        return MapResponse(atendimento, null, cliente);
    }

    // Pendentes de hoje (dia de Brasília) e os atrasados: o sino do web.
    public async Task<AvisosAgendaResponse> GetAvisosAsync(long empresaId, long? agenteId, CancellationToken cancellationToken)
    {
        var inicioHoje = FusoBrasilia.InicioDoDiaUtc(_relogio.GetUtcNow().UtcDateTime);
        var fimHoje = inicioHoje.AddDays(1);

        var hoje = await _atendimentoRepository.GetPendentesAgendadosAsync(
            empresaId, inicioHoje, fimHoje, agenteId, int.MaxValue, cancellationToken);
        var atrasados = await _atendimentoRepository.GetPendentesAgendadosAsync(
            empresaId, null, inicioHoje, agenteId, MaxAtrasadosNosAvisos, cancellationToken);
        var totalAtrasados = atrasados.Count < MaxAtrasadosNosAvisos
            ? atrasados.Count
            : await _atendimentoRepository.ContarPendentesAgendadosAsync(empresaId, null, inicioHoje, agenteId, cancellationToken);

        return new AvisosAgendaResponse
        {
            Hoje = hoje.Select(MapAgendaItem).ToList(),
            Atrasados = atrasados.Select(MapAgendaItem).ToList(),
            TotalAtrasados = totalAtrasados
        };
    }

    public Task<ProximoAtendimentoResponse?> GetProximoAsync(long empresaId, CancellationToken cancellationToken) =>
        _atendimentoRepository.GetProximoAsync(empresaId, _relogio.GetUtcNow().UtcDateTime, cancellationToken);

    public async Task<IReadOnlyList<AgendaItemResponse>> GetAgendaAsync(long empresaId, DateTime? de, DateTime? ate, long? agenteId, bool historico, CancellationToken cancellationToken)
    {
        var (inicio, fim) = ResolvePeriodo(de, ate);
        // PAG-02: a agenda vem inteira, sem paginação; o teto do período limita a resposta.
        if (fim < inicio)
            throw new ArgumentException("O fim do período da agenda vem antes do início.");
        if (fim - inicio > TimeSpan.FromDays(PeriodoMaximoAgendaDias))
            throw new ArgumentException($"O período da agenda é de no máximo {PeriodoMaximoAgendaDias} dias.");
        var atendimentos = await _atendimentoRepository.GetAgendaAsync(empresaId, inicio, fim, agenteId, historico, cancellationToken);
        return atendimentos.Select(MapAgendaItem).ToList();
    }

    public async Task<AtendimentoResponse> GetByIdAsync(long empresaId, long id, CancellationToken cancellationToken)
    {
        var atendimento = await _atendimentoRepository.GetByIdAsync(empresaId, id, false, cancellationToken);
        if (atendimento is null) throw new NotFoundException("Atendimento não encontrado.");
        // PAG-01: o atendimento aberto pelo id já vem com o cliente; o web não baixa mais todos.
        var cliente = await _clienteRepository.GetByIdAsync(empresaId, atendimento.ClienteId, false, cancellationToken);
        return MapResponse(atendimento, null, cliente);
    }

    public async Task<AtendimentoResponse> CreateAsync(long empresaId, long usuarioId, AtendimentoCreateRequest request, CancellationToken cancellationToken)
    {
        var cliente = await _clienteRepository.GetByIdAsync(empresaId, request.ClienteId, false, cancellationToken);
        if (cliente is null) throw new NotFoundException("Cliente não encontrado.");

        if (request.ResponsavelId is { } responsavelId && responsavelId != usuarioId)
        {
            await ValidarResponsavelAsync(empresaId, responsavelId, cancellationToken);
            usuarioId = responsavelId;
        }

        var atendimento = new Atendimento
        {
            Uuid = Guid.NewGuid(),
            EmpresaId = empresaId,         // isolamento multi-tenant
            UsuarioId = usuarioId,          // agente responsável (default: quem registrou)
            ClienteId = request.ClienteId,
            Status = request.Status,
            DataRegistro = request.DataRegistro ?? DateTime.UtcNow,
            DataAgendada = request.DataAgendada,
            ValorTotal = 0m,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        await _atendimentoRepository.AddAsync(atendimento, cancellationToken);
        await _atendimentoRepository.SaveChangesAsync(cancellationToken);

        return MapResponse(atendimento, null, cliente);
    }

    public async Task<AtendimentoResponse> UpdateAsync(long empresaId, long id, AtendimentoUpdateRequest request, CancellationToken cancellationToken)
    {
        // CARGA-01: segura o atendimento até o fim, para a sincronização não gravar no meio.
        await using var trava = await _atendimentoRepository.TravarParaAlteracaoAsync(empresaId, id, cancellationToken);
        var atendimento = await _atendimentoRepository.GetByIdAsync(empresaId, id, true, cancellationToken);
        if (atendimento is null) throw new NotFoundException("Atendimento não encontrado.");

        if (request.ResponsavelId is { } responsavelId && responsavelId != atendimento.UsuarioId)
        {
            await ValidarResponsavelAsync(empresaId, responsavelId, cancellationToken);
            atendimento.UsuarioId = responsavelId;
        }

        // Cancelar devolve o estoque dos itens; sair de Cancelado baixa de novo,
        // conferindo o saldo (E2E-04). As metricas ja tratam cancelado como nao consumido.
        var cancelando = request.Status == StatusAtendimento.Cancelado && atendimento.Status != StatusAtendimento.Cancelado;
        var reativando = request.Status != StatusAtendimento.Cancelado && atendimento.Status == StatusAtendimento.Cancelado;
        if (cancelando || reativando)
        {
            var itens = await _itemProdutoRepository.GetAllByAtendimentoTrackedAsync(atendimento.Id, cancellationToken);
            if (cancelando)
                await EstoqueDosItens.DevolverAsync(itens, empresaId, _produtoRepository, cancellationToken);
            else if (await ControlaEstoqueAsync(empresaId, cancellationToken))
                await EstoqueDosItens.BaixarAsync(itens, empresaId, _produtoRepository, cancellationToken);
        }

        // Cancelado não fica como pago (E2E-11).
        if (cancelando)
            atendimento.LimparRecebimento();
        atendimento.Status = request.Status;
        atendimento.DataAgendada = request.DataAgendada;
        atendimento.UpdatedAt = DateTime.UtcNow;

        await _atendimentoRepository.SaveChangesAsync(cancellationToken);
        await trava.ConfirmarAsync(cancellationToken);

        var cliente = await _clienteRepository.GetByIdAsync(empresaId, atendimento.ClienteId, false, cancellationToken);
        return MapResponse(atendimento, null, cliente);
    }

    public async Task DeleteAsync(long empresaId, long id, CancellationToken cancellationToken)
    {
        // CARGA-01: segura o atendimento até o fim, para a sincronização não gravar no meio.
        await using var trava = await _atendimentoRepository.TravarParaAlteracaoAsync(empresaId, id, cancellationToken);
        var atendimento = await _atendimentoRepository.GetByIdAsync(empresaId, id, true, cancellationToken);
        if (atendimento is null) throw new NotFoundException("Atendimento não encontrado.");

        var now = DateTime.UtcNow;

        // Soft delete e reversao do estoque que cada item baixou (E2E-03): avulso,
        // lancado com a chave desligada ou ja devolvido no cancelamento nao volta.
        var itensProduto = await _itemProdutoRepository.GetAllByAtendimentoTrackedAsync(atendimento.Id, cancellationToken);
        await EstoqueDosItens.DevolverAsync(itensProduto, empresaId, _produtoRepository, cancellationToken);
        foreach (var item in itensProduto)
            item.DeletedAt = now;

        // Soft delete dos itens de serviço
        var itensServico = await _itemServicoRepository.GetAllByAtendimentoTrackedAsync(atendimento.Id, cancellationToken);
        foreach (var item in itensServico)
            item.DeletedAt = now;

        atendimento.DeletedAt = now;

        await _atendimentoRepository.SaveChangesAsync(cancellationToken);
        await trava.ConfirmarAsync(cancellationToken);
    }

    // Descrição curta do atendimento: o primeiro serviço, senão o primeiro produto.
    private static string? Resumo(Atendimento a)
    {
        var servico = a.ItensServico.Where(i => i.DeletedAt == null).OrderBy(i => i.Id).FirstOrDefault()?.Servico?.Descricao;
        if (!string.IsNullOrWhiteSpace(servico)) return servico;
        var itemProduto = a.ItensProduto.Where(i => i.DeletedAt == null).OrderBy(i => i.Id).FirstOrDefault();
        var produto = itemProduto?.Descricao ?? itemProduto?.Produto?.Nome;
        return string.IsNullOrWhiteSpace(produto) ? null : produto;
    }

    // Também usado pela Carga do sync (agenda e histórico do app).
    internal static AgendaItemResponse MapAgendaItem(Atendimento a)
    {
        var resumo = Resumo(a) ?? "Atendimento";

        // Cliente soft-deletado e tratado como ausente (mantem a invariante de soft-delete).
        var cliente = a.Cliente is { DeletedAt: null } ? a.Cliente : null;

        return new AgendaItemResponse
        {
            Id = a.Id,
            Uuid = a.Uuid.ToString(),
            DataAgendada = a.DataAgendada,
            DataRegistro = a.DataRegistro,
            Status = a.Status,
            ValorTotal = a.ValorTotal,
            UsuarioId = a.UsuarioId,
            ClienteId = a.ClienteId,
            ClienteNome = cliente?.Nome ?? string.Empty,
            ClienteTelefone = cliente?.Telefone,
            EnderecoResumo = Enderecos.Resumo(cliente),
            EnderecoCompleto = Enderecos.Completo(cliente),
            Latitude = cliente?.Latitude,
            Longitude = cliente?.Longitude,
            Resumo = resumo,
            Itens = a.ItensServico.Where(i => i.DeletedAt == null)
                .Select(i => new AgendaItemLinhaResponse
                {
                    Descricao = i.Servico?.Descricao ?? "Serviço",
                    Quantidade = i.Quantidade,
                    PrecoUnitario = i.PrecoUnitario,
                    Subtotal = i.Subtotal
                })
                .Concat(a.ItensProduto.Where(i => i.DeletedAt == null)
                    .Select(i => new AgendaItemLinhaResponse
                    {
                        Descricao = i.Descricao ?? i.Produto?.Nome ?? "Produto",
                        Quantidade = i.Quantidade,
                        PrecoUnitario = i.PrecoUnitario,
                        Subtotal = i.Subtotal
                    }))
                .ToList()
        };
    }

    // Periodo padrao da agenda: mes corrente (UTC).
    private static (DateTime Inicio, DateTime Fim) ResolvePeriodo(DateTime? de, DateTime? ate)
    {
        var agora = DateTime.UtcNow;
        var inicio = de ?? new DateTime(agora.Year, agora.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var fim = ate ?? inicio.AddMonths(1).AddTicks(-1);
        return (inicio, fim);
    }

    // cliente: o carregado à parte (id, criação, edição); senão o que veio na consulta (lista).
    private static AtendimentoResponse MapResponse(Atendimento atendimento, string? resumo, Cliente? cliente = null)
    {
        cliente ??= atendimento.Cliente;
        if (cliente is { DeletedAt: not null }) cliente = null;
        return new AtendimentoResponse
        {
            Id = atendimento.Id,
            Uuid = atendimento.Uuid.ToString(),
            DataRegistro = atendimento.DataRegistro,
            DataAgendada = atendimento.DataAgendada,
            Status = atendimento.Status,
            ValorTotal = atendimento.ValorTotal,
            CustoTotal = atendimento.CustoTotal,
            Margem = atendimento.ValorTotal - atendimento.CustoTotal,
            PagoEm = atendimento.PagoEm,
            ValorRecebido = atendimento.ValorRecebido,
            FormaPagamento = atendimento.FormaPagamento,
            ClienteId = atendimento.ClienteId,
            UsuarioId = atendimento.UsuarioId,
            Resumo = resumo,
            // Excluído = ausente.
            ClienteNome = cliente?.Nome,
            ClienteTelefone = cliente?.Telefone,
            EnderecoResumo = cliente is null ? null : Enderecos.Resumo(cliente),
            CreatedAt = atendimento.CreatedAt,
            UpdatedAt = atendimento.UpdatedAt
        };
    }
}