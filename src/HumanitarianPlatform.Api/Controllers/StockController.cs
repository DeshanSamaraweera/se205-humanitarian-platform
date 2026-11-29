using HumanitarianPlatform.Application.Stock;
using HumanitarianPlatform.Domain.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HumanitarianPlatform.Api.Controllers;

[ApiController]
[Route("api/stock")]
[Authorize(Policy = Permissions.ResourcesManage)]
public class StockController : ControllerBase
{
    private readonly StockService _stock;

    public StockController(StockService stock) => _stock = stock;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<StockItemDto>>> List(CancellationToken ct)
        => Ok(await _stock.ListAsync(ct));

    [HttpGet("resource-types")]
    public async Task<ActionResult<IReadOnlyList<ResourceTypeDto>>> Types(CancellationToken ct)
        => Ok(await _stock.ListTypesAsync(ct));

    /// <summary>Starts stock of a resource at a new location.</summary>
    [HttpPost]
    public async Task<ActionResult<StockItemDto>> Add([FromBody] AddStockDto dto, CancellationToken ct)
    {
        var created = await _stock.AddLocationAsync(dto, ct);
        return Created($"/api/stock/{created.Id}", created);
    }

    /// <summary>Adds units to existing stock. If someone else changed it at the same moment the answer is 409.</summary>
    [HttpPost("{id:guid}/replenish")]
    public async Task<ActionResult<StockItemDto>> Replenish(Guid id, [FromBody] ReplenishDto dto, CancellationToken ct)
        => Ok(await _stock.ReplenishAsync(id, dto, ct));
}
