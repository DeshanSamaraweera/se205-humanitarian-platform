using HumanitarianPlatform.Application.Donations;
using HumanitarianPlatform.Domain.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HumanitarianPlatform.Api.Controllers;

[ApiController]
[Route("api/donations")]
[Authorize(Policy = Permissions.DonationsManage)]
public class DonationsController : ControllerBase
{
    private readonly DonationService _donations;

    public DonationsController(DonationService donations) => _donations = donations;

    /// <summary>Donations awaiting review come first, then newest.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DonationDto>>> List([FromQuery] int take = 100, CancellationToken ct = default)
        => Ok(await _donations.ListAsync(take, ct));

    /// <summary>Records a gift. Unusual ones are flagged for review rather than refused.</summary>
    [HttpPost]
    public async Task<ActionResult<DonationDto>> Record([FromBody] RecordDonationDto dto, CancellationToken ct)
    {
        var created = await _donations.RecordAsync(dto, ct);
        return Created($"/api/donations/{created.Id}", created);
    }

    [HttpPost("{id:guid}/review")]
    public async Task<ActionResult<DonationDto>> Review(Guid id, [FromBody] ReviewDonationDto dto, CancellationToken ct)
        => Ok(await _donations.ReviewAsync(id, dto, ct));

    /// <summary>The transparency report: raised, spent and balance per campaign.</summary>
    [HttpGet("summary")]
    public async Task<ActionResult<DonationSummaryDto>> Summary(CancellationToken ct)
        => Ok(await _donations.GetSummaryAsync(ct));

    [HttpPost("campaigns")]
    public async Task<ActionResult<CampaignSummaryDto>> CreateCampaign([FromBody] CreateCampaignDto dto, CancellationToken ct)
    {
        var created = await _donations.CreateCampaignAsync(dto, ct);
        return Created($"/api/donations/campaigns/{created.Id}", created);
    }

    /// <summary>Records spending. Refused if it would take a campaign below zero.</summary>
    [HttpPost("campaigns/{id:guid}/expenditures")]
    public async Task<ActionResult<DonationSummaryDto>> AddExpenditure(Guid id, [FromBody] AddExpenditureDto dto, CancellationToken ct)
        => Ok(await _donations.AddExpenditureAsync(id, dto, ct));
}
