using FinanceTracker.Models;
using FinanceTracker.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinanceTracker.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class BudgetsController : ControllerBase
{
    private readonly FinanceRepository _repo;

    public BudgetsController(FinanceRepository repo)
    {
        _repo = repo;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<BudgetStatus>>> GetAll([FromQuery] string? month = null)
    {
        var targetMonth = string.IsNullOrWhiteSpace(month) ? DateTime.UtcNow.ToString("yyyy-MM") : month.Trim();
        return Ok(await _repo.GetBudgetsAsync(this.GetUserId(), targetMonth));
    }

    [HttpPost]
    public async Task<ActionResult<BudgetStatus>> Upsert([FromBody] UpsertBudgetRequest request)
    {
        return Ok(await _repo.UpsertBudgetAsync(this.GetUserId(), request));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        return await _repo.DeleteBudgetAsync(this.GetUserId(), id) ? NoContent() : NotFound();
    }
}
