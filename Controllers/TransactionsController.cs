using FinanceTracker.Models;
using FinanceTracker.Services;
using Microsoft.AspNetCore.Mvc;

namespace FinanceTracker.Controllers;

[ApiController]
[Route("api/[controller]")]
public class TransactionsController : ControllerBase
{
    private readonly ITransactionService _service;

    public TransactionsController(ITransactionService service)
    {
        _service = service;
    }

    [HttpGet]
    public ActionResult<IReadOnlyList<Transaction>> GetAll(
        [FromQuery] TransactionType? type = null,
        [FromQuery] string? category = null)
    {
        return Ok(_service.GetAll(type, category));
    }

    [HttpGet("{id:guid}")]
    public ActionResult<Transaction> GetById(Guid id)
    {
        var transaction = _service.GetById(id);
        return transaction is null ? NotFound() : Ok(transaction);
    }

    [HttpGet("summary")]
    public ActionResult<FinanceSummary> GetSummary()
    {
        return Ok(_service.GetSummary());
    }

    [HttpPost]
    public ActionResult<Transaction> Create([FromBody] CreateTransactionRequest request)
    {
        var created = _service.Create(request);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    public ActionResult<Transaction> Update(Guid id, [FromBody] UpdateTransactionRequest request)
    {
        var updated = _service.Update(id, request);
        return updated is null ? NotFound() : Ok(updated);
    }

    [HttpDelete("{id:guid}")]
    public IActionResult Delete(Guid id)
    {
        return _service.Delete(id) ? NoContent() : NotFound();
    }
}
