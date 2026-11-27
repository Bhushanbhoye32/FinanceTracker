using FinanceTracker.Models;
using FinanceTracker.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinanceTracker.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class CategoriesController : ControllerBase
{
    private readonly FinanceRepository _repo;

    public CategoriesController(FinanceRepository repo)
    {
        _repo = repo;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<Category>>> GetAll()
    {
        return Ok(await _repo.GetCategoriesAsync(this.GetUserId()));
    }

    [HttpPost]
    public async Task<ActionResult<Category>> Create([FromBody] CreateCategoryRequest request)
    {
        var created = await _repo.CreateCategoryAsync(this.GetUserId(), request);
        if (created is null)
        {
            return Conflict(new { message = "Category already exists for this type." });
        }
        return Ok(created);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        return await _repo.DeleteCategoryAsync(this.GetUserId(), id) ? NoContent() : NotFound();
    }
}
