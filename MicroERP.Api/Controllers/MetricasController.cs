using MicroERP.Api.DTOs;
using MicroERP.Api.Enums;
using MicroERP.Api.Http;
using MicroERP.Api.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MicroERP.Api.Authorization;

namespace MicroERP.Api.Controllers;

[ApiController]
[Authorize(Policy = Policies.Dono)]
[Route("api/metrics")]
public sealed class MetricasController : ApiControllerBase
{
    private readonly IMetricasService _metricasService;

    public MetricasController(IMetricasService metricasService)
    {
        _metricasService = metricasService;
    }

    [HttpGet("rentabilidade")]
    [Documentar("Rentabilidade do período.", typeof(MetricasRentabilidadeResponse))]
    public async Task<ActionResult<ApiResponse>> GetRentabilidade([FromQuery] DateTime? de, [FromQuery] DateTime? ate, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        var rentabilidade = await _metricasService.GetRentabilidadeAsync(empresaId, de, ate, cancellationToken);
        return Ok(new ApiResponse { Success = true, Message = "Rentabilidade calculada.", Data = rentabilidade });
    }

    [HttpGet("vendas")]
    [Documentar("Métricas de vendas do período.", typeof(MetricasVendasResponse))]
    public async Task<ActionResult<ApiResponse>> GetVendas([FromQuery] DateTime? de, [FromQuery] DateTime? ate, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        var vendas = await _metricasService.GetVendasAsync(empresaId, de, ate, cancellationToken);
        return Ok(new ApiResponse { Success = true, Message = "Métricas de vendas calculadas.", Data = vendas });
    }

    [HttpGet("servicos")]
    [Documentar("Métricas de serviços do período.", typeof(MetricasServicosResponse))]
    public async Task<ActionResult<ApiResponse>> GetServicos([FromQuery] DateTime? de, [FromQuery] DateTime? ate, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        var servicos = await _metricasService.GetServicosAsync(empresaId, de, ate, cancellationToken);
        return Ok(new ApiResponse { Success = true, Message = "Métricas de serviços calculadas.", Data = servicos });
    }

    [HttpGet("estoque")]
    [Documentar("Métricas de estoque do período.", typeof(MetricasEstoqueResponse))]
    public async Task<ActionResult<ApiResponse>> GetEstoque([FromQuery] DateTime? de, [FromQuery] DateTime? ate, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        var estoque = await _metricasService.GetEstoqueAsync(empresaId, de, ate, cancellationToken);
        return Ok(new ApiResponse { Success = true, Message = "Métricas de estoque calculadas.", Data = estoque });
    }

    [HttpGet("dashboard")]
    [Documentar("Números da Visão geral do painel. Com ?blocos=estoque,vendas, só os blocos pedidos.", typeof(DashboardResponse))]
    public async Task<ActionResult<ApiResponse>> GetDashboard([FromQuery] DateTime? de, [FromQuery] DateTime? ate, [FromQuery] BlocosDashboard? blocos, CancellationToken cancellationToken)
    {
        if (!TryGetEmpresaId(out var empresaId))
            return Unauthorized(new ApiResponse { Success = false, Message = "Empresa não identificada no token." });

        var dashboard = await _metricasService.GetDashboardAsync(empresaId, de, ate, blocos ?? BlocosDashboard.Todos, cancellationToken);
        return Ok(new ApiResponse { Success = true, Message = "Dashboard consolidado.", Data = dashboard });
    }
}
