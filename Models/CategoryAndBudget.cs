using System.ComponentModel.DataAnnotations;

namespace FinanceTracker.Models;

public class Category
{
    public Guid Id { get; set; }
    public Guid? UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public TransactionType Type { get; set; }
    public string Color { get; set; } = "#6366f1";
    public string Icon { get; set; } = "tag";
    public bool IsSystem => UserId is null;
}

public class CreateCategoryRequest
{
    [Required]
    [StringLength(50, MinimumLength = 1)]
    public string Name { get; set; } = string.Empty;

    [Required]
    public TransactionType Type { get; set; }

    [RegularExpression("^#[0-9a-fA-F]{6}$", ErrorMessage = "Color must be a 6-digit hex code.")]
    public string Color { get; set; } = "#6366f1";

    [StringLength(30)]
    public string Icon { get; set; } = "tag";
}

public class BudgetStatus
{
    public Guid Id { get; set; }
    public string Category { get; set; } = string.Empty;
    public decimal MonthlyLimit { get; set; }
    public decimal Spent { get; set; }
    public decimal Remaining => MonthlyLimit - Spent;
    public decimal PercentUsed => MonthlyLimit > 0 ? Math.Round((Spent / MonthlyLimit) * 100m, 1) : 0;
    public string MonthYear { get; set; } = string.Empty;
}

public class UpsertBudgetRequest
{
    [Required]
    [StringLength(50, MinimumLength = 1)]
    public string Category { get; set; } = string.Empty;

    [Range(0.01, double.MaxValue, ErrorMessage = "Monthly limit must be greater than 0.")]
    public decimal MonthlyLimit { get; set; }

    [Required]
    [RegularExpression(@"^\d{4}-\d{2}$", ErrorMessage = "MonthYear must be in YYYY-MM format.")]
    public string MonthYear { get; set; } = string.Empty;
}
