using System.ComponentModel.DataAnnotations;

namespace FinanceTracker.Models;

public class CalculatorBillItem
{
    [Required]
    [StringLength(80, MinimumLength = 1)]
    public string Name { get; set; } = string.Empty;

    [Range(0, double.MaxValue, ErrorMessage = "Bill amount cannot be negative.")]
    public decimal Amount { get; set; }
}

public class CalculatorPlan
{
    public decimal MonthlySalary { get; set; }
    public string MonthYear { get; set; } = DateTime.UtcNow.ToString("yyyy-MM");
    public int SplitDays { get; set; } = 1;
    public List<CalculatorBillItem> Bills { get; set; } = new();
}

public class SaveCalculatorPlanRequest
{
    [Range(0, double.MaxValue, ErrorMessage = "Salary cannot be negative.")]
    public decimal MonthlySalary { get; set; }

    [Required]
    [RegularExpression(@"^\d{4}-\d{2}$", ErrorMessage = "MonthYear must be in YYYY-MM format.")]
    public string MonthYear { get; set; } = DateTime.UtcNow.ToString("yyyy-MM");

    [Range(1, 31, ErrorMessage = "SplitDays must be between 1 and 31.")]
    public int SplitDays { get; set; } = 1;

    public List<CalculatorBillItem> Bills { get; set; } = new();
}
