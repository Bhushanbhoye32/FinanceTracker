using System.Text;
using System.Text.Json;
using FinanceTracker.Models;
using Npgsql;
using NpgsqlTypes;

namespace FinanceTracker.Services;

public class FinanceRepository
{
    private readonly DatabaseService _db;

    public FinanceRepository(DatabaseService db)
    {
        _db = db;
    }

    // --- Users ---

    public async Task<(AppUser User, string PasswordHash)?> GetUserByEmailAsync(string email)
    {
        await using var conn = await _db.DataSource.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(@"
            select id, full_name, email, password_hash, role, currency, created_at
            from demo.users
            where lower(email) = lower(@email)
            limit 1;", conn);
        cmd.Parameters.AddWithValue("email", email.Trim());

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        return (ReadUser(reader), reader.GetString(3));
    }

    public async Task<AppUser?> GetUserByIdAsync(Guid id)
    {
        await using var conn = await _db.DataSource.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(@"
            select id, full_name, email, password_hash, role, currency, created_at
            from demo.users
            where id = @id
            limit 1;", conn);
        cmd.Parameters.AddWithValue("id", id);

        await using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? ReadUser(reader) : null;
    }

    public async Task<AppUser?> CreateUserAsync(string fullName, string email, string passwordHash, string currency)
    {
        await using var conn = await _db.DataSource.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(@"
            insert into demo.users (full_name, email, password_hash, role, currency)
            values (@fullName, lower(@email), @passwordHash, 'User', upper(@currency))
            on conflict do nothing
            returning id, full_name, email, password_hash, role, currency, created_at;", conn);
        cmd.Parameters.AddWithValue("fullName", fullName.Trim());
        cmd.Parameters.AddWithValue("email", email.Trim());
        cmd.Parameters.AddWithValue("passwordHash", passwordHash);
        cmd.Parameters.AddWithValue("currency", currency.Trim());

        await using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? ReadUser(reader) : null;
    }

    public async Task<AppUser?> UpdateUserProfileAsync(Guid userId, string fullName, string currency)
    {
        await using var conn = await _db.DataSource.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(@"
            update demo.users
            set full_name = @fullName, currency = upper(@currency)
            where id = @id
            returning id, full_name, email, password_hash, role, currency, created_at;", conn);
        cmd.Parameters.AddWithValue("id", userId);
        cmd.Parameters.AddWithValue("fullName", fullName.Trim());
        cmd.Parameters.AddWithValue("currency", currency.Trim());

        await using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? ReadUser(reader) : null;
    }

    public async Task<IReadOnlyList<object>> GetAllUsersWithStatsAsync()
    {
        await using var conn = await _db.DataSource.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(@"
            select u.id, u.full_name, u.email, u.role, u.currency, u.created_at, count(t.id) as tx_count
            from demo.users u
            left join demo.transactions t on t.user_id = u.id
            group by u.id
            order by u.created_at desc;", conn);

        var list = new List<object>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new
            {
                id = reader.GetGuid(0),
                fullName = reader.GetString(1),
                email = reader.GetString(2),
                role = reader.GetString(3),
                currency = reader.GetString(4),
                createdAt = reader.GetDateTime(5),
                transactionCount = reader.GetInt64(6)
            });
        }
        return list;
    }

    // --- Transactions ---

    public async Task<IReadOnlyList<Transaction>> GetTransactionsAsync(
        Guid userId,
        TransactionType? type = null,
        string? category = null,
        string? search = null,
        string? month = null)
    {
        await using var conn = await _db.DataSource.OpenConnectionAsync();

        var sql = new StringBuilder(@"
            select id, user_id, title, amount, type, category, transaction_date, notes
            from demo.transactions
            where user_id = @userId");

        await using var cmd = new NpgsqlCommand { Connection = conn };
        cmd.Parameters.AddWithValue("userId", userId);

        if (type.HasValue)
        {
            sql.Append(" and type = @type");
            cmd.Parameters.AddWithValue("type", NpgsqlDbType.Text, type.Value.ToString());
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            sql.Append(" and lower(category) = lower(@category)");
            cmd.Parameters.AddWithValue("category", NpgsqlDbType.Text, category.Trim());
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            sql.Append(" and (title ilike '%' || @search || '%' or coalesce(notes, '') ilike '%' || @search || '%')");
            cmd.Parameters.AddWithValue("search", NpgsqlDbType.Text, search.Trim());
        }

        if (!string.IsNullOrWhiteSpace(month))
        {
            sql.Append(" and to_char(transaction_date at time zone 'UTC', 'YYYY-MM') = @month");
            cmd.Parameters.AddWithValue("month", NpgsqlDbType.Text, month.Trim());
        }

        sql.Append(" order by transaction_date desc;");
        cmd.CommandText = sql.ToString();

        var results = new List<Transaction>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            results.Add(ReadTransaction(reader));
        }
        return results;
    }

    public async Task<Transaction?> GetTransactionByIdAsync(Guid userId, Guid id)
    {
        await using var conn = await _db.DataSource.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(@"
            select id, user_id, title, amount, type, category, transaction_date, notes
            from demo.transactions
            where id = @id and user_id = @userId
            limit 1;", conn);
        cmd.Parameters.AddWithValue("id", id);
        cmd.Parameters.AddWithValue("userId", userId);

        await using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? ReadTransaction(reader) : null;
    }

    public async Task<Transaction> CreateTransactionAsync(Guid userId, CreateTransactionRequest req)
    {
        await using var conn = await _db.DataSource.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(@"
            insert into demo.transactions (user_id, title, amount, type, category, transaction_date, notes)
            values (@userId, @title, @amount, @type, @category, @txDate, @notes)
            returning id, user_id, title, amount, type, category, transaction_date, notes;", conn);

        cmd.Parameters.AddWithValue("userId", userId);
        cmd.Parameters.AddWithValue("title", req.Title.Trim());
        cmd.Parameters.AddWithValue("amount", req.Amount);
        cmd.Parameters.AddWithValue("type", req.Type.ToString());
        cmd.Parameters.AddWithValue("category", req.Category.Trim());
        cmd.Parameters.AddWithValue("txDate", NpgsqlDbType.TimestampTz, req.Date?.ToUniversalTime() ?? DateTime.UtcNow);
        cmd.Parameters.Add("notes", NpgsqlDbType.Text).Value =
            string.IsNullOrWhiteSpace(req.Notes) ? DBNull.Value : req.Notes.Trim();

        await using var reader = await cmd.ExecuteReaderAsync();
        await reader.ReadAsync();
        return ReadTransaction(reader);
    }

    public async Task<Transaction?> UpdateTransactionAsync(Guid userId, Guid id, UpdateTransactionRequest req)
    {
        await using var conn = await _db.DataSource.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(@"
            update demo.transactions
            set title = @title,
                amount = @amount,
                type = @type,
                category = @category,
                transaction_date = coalesce(@txDate, transaction_date),
                notes = @notes,
                updated_at = now()
            where id = @id and user_id = @userId
            returning id, user_id, title, amount, type, category, transaction_date, notes;", conn);

        cmd.Parameters.AddWithValue("id", id);
        cmd.Parameters.AddWithValue("userId", userId);
        cmd.Parameters.AddWithValue("title", req.Title.Trim());
        cmd.Parameters.AddWithValue("amount", req.Amount);
        cmd.Parameters.AddWithValue("type", req.Type.ToString());
        cmd.Parameters.AddWithValue("category", req.Category.Trim());
        cmd.Parameters.Add("txDate", NpgsqlDbType.TimestampTz).Value =
            (object?)req.Date?.ToUniversalTime() ?? DBNull.Value;
        cmd.Parameters.Add("notes", NpgsqlDbType.Text).Value =
            string.IsNullOrWhiteSpace(req.Notes) ? DBNull.Value : req.Notes.Trim();

        await using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? ReadTransaction(reader) : null;
    }

    public async Task<bool> DeleteTransactionAsync(Guid userId, Guid id)
    {
        await using var conn = await _db.DataSource.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(
            "delete from demo.transactions where id = @id and user_id = @userId;", conn);
        cmd.Parameters.AddWithValue("id", id);
        cmd.Parameters.AddWithValue("userId", userId);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<FinanceSummary> GetSummaryAsync(Guid userId, string? month = null)
    {
        var txs = await GetTransactionsAsync(userId, month: month);
        var income = txs.Where(t => t.Type == TransactionType.Income).Sum(t => t.Amount);
        var expenses = txs.Where(t => t.Type == TransactionType.Expense).Sum(t => t.Amount);
        var balance = income - expenses;
        var savingsRate = income > 0 ? Math.Round((balance / income) * 100m, 1) : 0m;

        var expensesByCategory = txs
            .Where(t => t.Type == TransactionType.Expense)
            .GroupBy(t => t.Category, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Sum(t => t.Amount));

        var incomeByCategory = txs
            .Where(t => t.Type == TransactionType.Income)
            .GroupBy(t => t.Category, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Sum(t => t.Amount));

        return new FinanceSummary
        {
            TotalIncome = income,
            TotalExpenses = expenses,
            Balance = balance,
            SavingsRate = savingsRate,
            TransactionCount = txs.Count,
            ExpensesByCategory = expensesByCategory,
            IncomeByCategory = incomeByCategory
        };
    }

    // --- Categories ---

    public async Task<IReadOnlyList<Category>> GetCategoriesAsync(Guid userId)
    {
        await using var conn = await _db.DataSource.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(@"
            select id, user_id, name, type, color, icon
            from demo.categories
            where user_id is null or user_id = @userId
            order by type asc, name asc;", conn);
        cmd.Parameters.AddWithValue("userId", userId);

        var list = new List<Category>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new Category
            {
                Id = reader.GetGuid(0),
                UserId = reader.IsDBNull(1) ? null : reader.GetGuid(1),
                Name = reader.GetString(2),
                Type = Enum.Parse<TransactionType>(reader.GetString(3), ignoreCase: true),
                Color = reader.GetString(4),
                Icon = reader.GetString(5)
            });
        }
        return list;
    }

    public async Task<Category?> CreateCategoryAsync(Guid userId, CreateCategoryRequest req)
    {
        await using var conn = await _db.DataSource.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(@"
            insert into demo.categories (user_id, name, type, color, icon)
            values (@userId, @name, @type, @color, @icon)
            on conflict do nothing
            returning id, user_id, name, type, color, icon;", conn);
        cmd.Parameters.AddWithValue("userId", userId);
        cmd.Parameters.AddWithValue("name", req.Name.Trim());
        cmd.Parameters.AddWithValue("type", req.Type.ToString());
        cmd.Parameters.AddWithValue("color", req.Color);
        cmd.Parameters.AddWithValue("icon", string.IsNullOrWhiteSpace(req.Icon) ? "tag" : req.Icon.Trim());

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        return new Category
        {
            Id = reader.GetGuid(0),
            UserId = reader.IsDBNull(1) ? null : reader.GetGuid(1),
            Name = reader.GetString(2),
            Type = Enum.Parse<TransactionType>(reader.GetString(3), ignoreCase: true),
            Color = reader.GetString(4),
            Icon = reader.GetString(5)
        };
    }

    public async Task<bool> DeleteCategoryAsync(Guid userId, Guid id)
    {
        await using var conn = await _db.DataSource.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(
            "delete from demo.categories where id = @id and user_id = @userId;", conn);
        cmd.Parameters.AddWithValue("id", id);
        cmd.Parameters.AddWithValue("userId", userId);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    // --- Budgets ---

    public async Task<IReadOnlyList<BudgetStatus>> GetBudgetsAsync(Guid userId, string monthYear)
    {
        await using var conn = await _db.DataSource.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(@"
            select
              b.id,
              b.category,
              b.monthly_limit,
              b.month_year,
              coalesce(sum(t.amount), 0) as spent
            from demo.budgets b
            left join demo.transactions t
              on t.user_id = b.user_id
             and lower(t.category) = lower(b.category)
             and t.type = 'Expense'
             and to_char(t.transaction_date at time zone 'UTC', 'YYYY-MM') = b.month_year
            where b.user_id = @userId and b.month_year = @monthYear
            group by b.id, b.category, b.monthly_limit, b.month_year
            order by b.category asc;", conn);
        cmd.Parameters.AddWithValue("userId", userId);
        cmd.Parameters.AddWithValue("monthYear", monthYear);

        var list = new List<BudgetStatus>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(new BudgetStatus
            {
                Id = reader.GetGuid(0),
                Category = reader.GetString(1),
                MonthlyLimit = reader.GetDecimal(2),
                MonthYear = reader.GetString(3),
                Spent = reader.GetDecimal(4)
            });
        }
        return list;
    }

    public async Task<BudgetStatus> UpsertBudgetAsync(Guid userId, UpsertBudgetRequest req)
    {
        await using var conn = await _db.DataSource.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(@"
            insert into demo.budgets (user_id, category, monthly_limit, month_year)
            values (@userId, @category, @limit, @monthYear)
            on conflict (user_id, lower(category), month_year)
            do update set monthly_limit = excluded.monthly_limit
            returning id, category, monthly_limit, month_year;", conn);
        cmd.Parameters.AddWithValue("userId", userId);
        cmd.Parameters.AddWithValue("category", req.Category.Trim());
        cmd.Parameters.AddWithValue("limit", req.MonthlyLimit);
        cmd.Parameters.AddWithValue("monthYear", req.MonthYear);

        await using var reader = await cmd.ExecuteReaderAsync();
        await reader.ReadAsync();
        return new BudgetStatus
        {
            Id = reader.GetGuid(0),
            Category = reader.GetString(1),
            MonthlyLimit = reader.GetDecimal(2),
            MonthYear = reader.GetString(3),
            Spent = 0
        };
    }

    public async Task<bool> DeleteBudgetAsync(Guid userId, Guid id)
    {
        await using var conn = await _db.DataSource.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(
            "delete from demo.budgets where id = @id and user_id = @userId;", conn);
        cmd.Parameters.AddWithValue("id", id);
        cmd.Parameters.AddWithValue("userId", userId);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    // --- Custom Calculator ---

    public async Task<CalculatorPlan?> GetCalculatorPlanAsync(Guid userId)
    {
        await using var conn = await _db.DataSource.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(@"
            select monthly_salary, month_year, split_days, bills_json::text
            from demo.calculator_plans
            where user_id = @userId
            limit 1;", conn);
        cmd.Parameters.AddWithValue("userId", userId);

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            return null;
        }

        var billsJson = reader.GetString(3);
        var bills = JsonSerializer.Deserialize<List<CalculatorBillItem>>(billsJson) ?? new();

        return new CalculatorPlan
        {
            MonthlySalary = reader.GetDecimal(0),
            MonthYear = reader.GetString(1),
            SplitDays = reader.GetInt32(2),
            Bills = bills
        };
    }

    public async Task<CalculatorPlan> SaveCalculatorPlanAsync(Guid userId, SaveCalculatorPlanRequest req)
    {
        var billsJson = JsonSerializer.Serialize(req.Bills ?? new List<CalculatorBillItem>());

        await using var conn = await _db.DataSource.OpenConnectionAsync();
        await using var cmd = new NpgsqlCommand(@"
            insert into demo.calculator_plans (user_id, monthly_salary, month_year, split_days, bills_json, updated_at)
            values (@userId, @salary, @monthYear, @splitDays, @billsJson::jsonb, now())
            on conflict (user_id)
            do update set
                monthly_salary = excluded.monthly_salary,
                month_year = excluded.month_year,
                split_days = excluded.split_days,
                bills_json = excluded.bills_json,
                updated_at = now()
            returning monthly_salary, month_year, split_days, bills_json::text;", conn);

        cmd.Parameters.AddWithValue("userId", userId);
        cmd.Parameters.AddWithValue("salary", req.MonthlySalary);
        cmd.Parameters.AddWithValue("monthYear", NpgsqlDbType.Text, req.MonthYear);
        cmd.Parameters.AddWithValue("splitDays", req.SplitDays);
        cmd.Parameters.AddWithValue("billsJson", NpgsqlDbType.Text, billsJson);

        await using var reader = await cmd.ExecuteReaderAsync();
        await reader.ReadAsync();
        var savedBills = JsonSerializer.Deserialize<List<CalculatorBillItem>>(reader.GetString(3)) ?? new();

        return new CalculatorPlan
        {
            MonthlySalary = reader.GetDecimal(0),
            MonthYear = reader.GetString(1),
            SplitDays = reader.GetInt32(2),
            Bills = savedBills
        };
    }

    private static AppUser ReadUser(NpgsqlDataReader reader) => new()
    {
        Id = reader.GetGuid(0),
        FullName = reader.GetString(1),
        Email = reader.GetString(2),
        Role = reader.GetString(4),
        Currency = reader.GetString(5),
        CreatedAt = reader.GetDateTime(6)
    };

    private static Transaction ReadTransaction(NpgsqlDataReader reader) => new()
    {
        Id = reader.GetGuid(0),
        UserId = reader.IsDBNull(1) ? Guid.Empty : reader.GetGuid(1),
        Title = reader.GetString(2),
        Amount = reader.GetDecimal(3),
        Type = Enum.Parse<TransactionType>(reader.GetString(4), ignoreCase: true),
        Category = reader.GetString(5),
        Date = reader.GetDateTime(6),
        Notes = reader.IsDBNull(7) ? null : reader.GetString(7)
    };
}
