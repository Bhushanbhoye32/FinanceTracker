using System.Collections.Concurrent;
using FinanceTracker.Models;

namespace FinanceTracker.Services;

public interface ITransactionService
{
    IReadOnlyList<Transaction> GetAll(TransactionType? type = null, string? category = null);
    Transaction? GetById(Guid id);
    Transaction Create(CreateTransactionRequest request);
    Transaction? Update(Guid id, UpdateTransactionRequest request);
    bool Delete(Guid id);
    FinanceSummary GetSummary();
}

public class InMemoryTransactionService : ITransactionService
{
    private readonly ConcurrentDictionary<Guid, Transaction> _transactions = new();

    public InMemoryTransactionService()
    {
        SeedSampleData();
    }

    public IReadOnlyList<Transaction> GetAll(TransactionType? type = null, string? category = null)
    {
        IEnumerable<Transaction> query = _transactions.Values;

        if (type.HasValue)
        {
            query = query.Where(t => t.Type == type.Value);
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            query = query.Where(t => t.Category.Equals(category.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        return query.OrderByDescending(t => t.Date).ToList();
    }

    public Transaction? GetById(Guid id) =>
        _transactions.TryGetValue(id, out var transaction) ? transaction : null;

    public Transaction Create(CreateTransactionRequest request)
    {
        var transaction = new Transaction
        {
            Id = Guid.NewGuid(),
            Title = request.Title.Trim(),
            Amount = request.Amount,
            Type = request.Type,
            Category = request.Category.Trim(),
            Date = request.Date ?? DateTime.UtcNow,
            Notes = request.Notes?.Trim()
        };

        _transactions[transaction.Id] = transaction;
        return transaction;
    }

    public Transaction? Update(Guid id, UpdateTransactionRequest request)
    {
        if (!_transactions.TryGetValue(id, out var existing))
        {
            return null;
        }

        var updated = new Transaction
        {
            Id = id,
            Title = request.Title.Trim(),
            Amount = request.Amount,
            Type = request.Type,
            Category = request.Category.Trim(),
            Date = request.Date ?? existing.Date,
            Notes = request.Notes?.Trim()
        };

        _transactions[id] = updated;
        return updated;
    }

    public bool Delete(Guid id) => _transactions.TryRemove(id, out _);

    public FinanceSummary GetSummary()
    {
        var all = _transactions.Values.ToList();
        var income = all.Where(t => t.Type == TransactionType.Income).Sum(t => t.Amount);
        var expenses = all.Where(t => t.Type == TransactionType.Expense).Sum(t => t.Amount);

        var byCategory = all
            .GroupBy(t => t.Category, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.Sum(t => t.Type == TransactionType.Income ? t.Amount : -t.Amount)
            );

        return new FinanceSummary
        {
            TotalIncome = income,
            TotalExpenses = expenses,
            Balance = income - expenses,
            TransactionCount = all.Count,
            ByCategory = byCategory
        };
    }

    private void SeedSampleData()
    {
        var samples = new[]
        {
            new Transaction
            {
                Id = Guid.NewGuid(),
                Title = "Monthly Salary",
                Amount = 3500.00m,
                Type = TransactionType.Income,
                Category = "Salary",
                Date = DateTime.UtcNow.AddDays(-10),
                Notes = "Primary paycheck"
            },
            new Transaction
            {
                Id = Guid.NewGuid(),
                Title = "Apartment Rent",
                Amount = 1200.00m,
                Type = TransactionType.Expense,
                Category = "Housing",
                Date = DateTime.UtcNow.AddDays(-8),
                Notes = "Monthly rent"
            },
            new Transaction
            {
                Id = Guid.NewGuid(),
                Title = "Groceries",
                Amount = 145.50m,
                Type = TransactionType.Expense,
                Category = "Food",
                Date = DateTime.UtcNow.AddDays(-3),
                Notes = "Weekly grocery run"
            }
        };

        foreach (var item in samples)
        {
            _transactions[item.Id] = item;
        }
    }
}
