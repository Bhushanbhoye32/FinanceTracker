using FinanceTracker.Models;
using FinanceTracker.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinanceTracker.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class TransactionsController : ControllerBase
{
    private readonly FinanceRepository _repo;

    public TransactionsController(FinanceRepository repo)
    {
        _repo = repo;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<Transaction>>> GetAll(
        [FromQuery] TransactionType? type = null,
        [FromQuery] string? category = null,
        [FromQuery] string? search = null,
        [FromQuery] string? month = null)
    {
        var items = await _repo.GetTransactionsAsync(this.GetUserId(), type, category, search, month);
        return Ok(items);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<Transaction>> GetById(Guid id)
    {
        var transaction = await _repo.GetTransactionByIdAsync(this.GetUserId(), id);
        return transaction is null ? NotFound() : Ok(transaction);
    }

    [HttpGet("summary")]
    public async Task<ActionResult<FinanceSummary>> GetSummary([FromQuery] string? month = null)
    {
        var summary = await _repo.GetSummaryAsync(this.GetUserId(), month);
        return Ok(summary);
    }

    [HttpPost]
    public async Task<ActionResult<Transaction>> Create([FromBody] CreateTransactionRequest request)
    {
        var created = await _repo.CreateTransactionAsync(this.GetUserId(), request);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<Transaction>> Update(Guid id, [FromBody] UpdateTransactionRequest request)
    {
        var updated = await _repo.UpdateTransactionAsync(this.GetUserId(), id, request);
        return updated is null ? NotFound() : Ok(updated);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        return await _repo.DeleteTransactionAsync(this.GetUserId(), id) ? NoContent() : NotFound();
    }
}
