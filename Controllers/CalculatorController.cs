using FinanceTracker.Models;
using FinanceTracker.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinanceTracker.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class CalculatorController : ControllerBase
{
    private readonly FinanceRepository _repo;

    public CalculatorController(FinanceRepository repo)
    {
        _repo = repo;
    }

    [HttpGet]
    public async Task<ActionResult<CalculatorPlan>> GetPlan()
    {
        var plan = await _repo.GetCalculatorPlanAsync(this.GetUserId());
        if (plan is null)
        {
            return Ok(new CalculatorPlan
            {
                MonthlySalary = 50000m,
                MonthYear = DateTime.UtcNow.ToString("yyyy-MM"),
                SplitDays = 1,
                Bills = new List<CalculatorBillItem>
                {
                    new() { Name = "Rent", Amount = 15000m },
                    new() { Name = "SIP / Investment", Amount = 7000m },
                    new() { Name = "Electricity & Mobile", Amount = 3000m },
                    new() { Name = "Groceries", Amount = 5000m }
                }
            });
        }
        return Ok(plan);
    }

    [HttpPut]
    public async Task<ActionResult<CalculatorPlan>> SavePlan([FromBody] SaveCalculatorPlanRequest request)
    {
        return Ok(await _repo.SaveCalculatorPlanAsync(this.GetUserId(), request));
    }
}
