using Npgsql;

namespace FinanceTracker.Services;

public class DatabaseService : IAsyncDisposable
{
    public NpgsqlDataSource DataSource { get; }

    public DatabaseService(IConfiguration config)
    {
        var raw = config.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(raw))
        {
            raw = Environment.GetEnvironmentVariable("DATABASE_URL");
        }

        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new InvalidOperationException(
                "PostgreSQL connection string is missing. Set ConnectionStrings:DefaultConnection or DATABASE_URL.");
        }

        var connString = NormalizeConnectionString(raw);
        DataSource = NpgsqlDataSource.Create(connString);
    }

    private static string NormalizeConnectionString(string input)
    {
        if (!input.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !input.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            return input;
        }

        var uri = new Uri(input);
        var userInfo = uri.UserInfo.Split(':', 2);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = uri.AbsolutePath.TrimStart('/'),
            Username = Uri.UnescapeDataString(userInfo[0]),
            Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty,
            SslMode = SslMode.Require,
            NoResetOnClose = true
        };

        return builder.ConnectionString;
    }

    public async Task SeedDemoDataAsync(PasswordService passwordService)
    {
        await using var conn = await DataSource.OpenConnectionAsync();

        await using var countCmd = new NpgsqlCommand("select count(*) from demo.users;", conn);
        var userCount = (long)(await countCmd.ExecuteScalarAsync() ?? 0L);
        if (userCount > 0)
        {
            return;
        }

        var demoUserId = Guid.NewGuid();
        var adminUserId = Guid.NewGuid();
        var demoHash = passwordService.Hash("Demo@1234");
        var adminHash = passwordService.Hash("Admin@1234");

        await using var insertUsers = new NpgsqlCommand(@"
            insert into demo.users (id, full_name, email, password_hash, role, currency)
            values
              (@demoId, 'Demo User', 'demo@financetracker.app', @demoHash, 'User', 'USD'),
              (@adminId, 'Admin User', 'admin@financetracker.app', @adminHash, 'Admin', 'USD')
            on conflict do nothing;", conn);
        insertUsers.Parameters.AddWithValue("demoId", demoUserId);
        insertUsers.Parameters.AddWithValue("demoHash", demoHash);
        insertUsers.Parameters.AddWithValue("adminId", adminUserId);
        insertUsers.Parameters.AddWithValue("adminHash", adminHash);
        await insertUsers.ExecuteNonQueryAsync();

        // Attach any existing unowned sample transactions to the demo user
        await using var claimOrphans = new NpgsqlCommand(
            "update demo.transactions set user_id = @demoId where user_id is null;", conn);
        claimOrphans.Parameters.AddWithValue("demoId", demoUserId);
        var claimed = await claimOrphans.ExecuteNonQueryAsync();

        if (claimed == 0)
        {
            await using var seedTx = new NpgsqlCommand(@"
                insert into demo.transactions (user_id, title, amount, type, category, transaction_date, notes)
                values
                  (@demoId, 'Monthly Salary', 3500.00, 'Income', 'Salary', now() - interval '10 days', 'Primary paycheck'),
                  (@demoId, 'Freelance Web API', 850.00, 'Income', 'Freelance', now() - interval '5 days', 'Client milestone'),
                  (@demoId, 'Apartment Rent', 1200.00, 'Expense', 'Housing', now() - interval '8 days', 'Monthly rent'),
                  (@demoId, 'Groceries', 145.50, 'Expense', 'Food', now() - interval '3 days', 'Weekly grocery run'),
                  (@demoId, 'Internet & Power', 95.00, 'Expense', 'Utilities', now() - interval '2 days', 'Monthly utility bills');", conn);
            seedTx.Parameters.AddWithValue("demoId", demoUserId);
            await seedTx.ExecuteNonQueryAsync();
        }

        var currentMonth = DateTime.UtcNow.ToString("yyyy-MM");
        await using var seedBudgets = new NpgsqlCommand(@"
            insert into demo.budgets (user_id, category, monthly_limit, month_year)
            values
              (@demoId, 'Housing', 1300.00, @month),
              (@demoId, 'Food', 400.00, @month),
              (@demoId, 'Utilities', 150.00, @month),
              (@demoId, 'Entertainment', 200.00, @month)
            on conflict do nothing;", conn);
        seedBudgets.Parameters.AddWithValue("demoId", demoUserId);
        seedBudgets.Parameters.AddWithValue("month", currentMonth);
        await seedBudgets.ExecuteNonQueryAsync();
    }

    public async Task<(bool Ok, string Detail)> CheckHealthAsync()
    {
        try
        {
            await using var conn = await DataSource.OpenConnectionAsync();
            await using var cmd = new NpgsqlCommand("select count(*) from demo.users;", conn);
            var count = Convert.ToInt64(await cmd.ExecuteScalarAsync());
            return (true, $"Connected (demo.users count: {count})");
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public ValueTask DisposeAsync() => DataSource.DisposeAsync();
}
