using Npgsql;

namespace Focal.Web.Data;

public static class DatabaseConnectionHelper
{
    public static string ResolveRawConnectionString(IConfiguration configuration)
    {
        var envUrl = Environment.GetEnvironmentVariable("DATABASE_URL");
        if (!string.IsNullOrWhiteSpace(envUrl))
        {
            return envUrl.Trim();
        }

        return configuration.GetConnectionString("DefaultConnection")?.Trim()
            ?? "Data Source=focal.db";
    }

    public static bool IsPostgresConnection(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString)) return false;

        return connectionString.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
            || connectionString.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase)
            || connectionString.Contains("Host=", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Converts a Supabase PostgreSQL URI (postgresql://user:pass@host:port/db) or key-value
    /// connection string into an Npgsql connection string tuned for Supabase connection pooling.
    /// </summary>
    public static string NormalizePostgresConnectionString(string raw)
    {
        NpgsqlConnectionStringBuilder builder;

        if (raw.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
            || raw.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            var uri = new Uri(raw);
            var userInfo = uri.UserInfo.Split(':', 2);
            var username = userInfo.Length > 0 ? Uri.UnescapeDataString(userInfo[0]) : string.Empty;
            var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty;
            var database = uri.AbsolutePath.TrimStart('/');

            builder = new NpgsqlConnectionStringBuilder
            {
                Host = uri.Host,
                Port = uri.Port > 0 ? uri.Port : 5432,
                Database = string.IsNullOrWhiteSpace(database) ? "postgres" : database,
                Username = username,
                Password = password
            };
        }
        else
        {
            builder = new NpgsqlConnectionStringBuilder(raw);
        }

        // Supabase requires TLS and benefits from bounded pooling on free/session poolers.
        builder.SslMode = SslMode.Require;
        builder.Pooling = true;
        if (builder.MaxPoolSize > 15)
        {
            builder.MaxPoolSize = 15;
        }

        return builder.ConnectionString;
    }

    /// <summary>
    /// Enables PostgreSQL Row Level Security on all tables in the exposed public schema
    /// (with no permissive anon/authenticated Data API policies) so Supabase's PostgREST
    /// Data API cannot expose user data while FOCAL's server-side EF Core connection works normally.
    /// </summary>
    public const string SupabaseRlsLockdownSql = """
        DO $$
        DECLARE
            tbl TEXT;
        BEGIN
            FOREACH tbl IN ARRAY ARRAY[
                'AspNetRoles',
                'AspNetUsers',
                'AspNetRoleClaims',
                'AspNetUserClaims',
                'AspNetUserLogins',
                'AspNetUserRoles',
                'AspNetUserTokens',
                'UserPreferences',
                'Subjects',
                'StudyTasks',
                'StudyPlanItems',
                'FocusSessions',
                'SessionReflections'
            ]
            LOOP
                IF EXISTS (
                    SELECT 1 FROM information_schema.tables
                    WHERE table_schema = 'public' AND table_name = tbl
                ) THEN
                    EXECUTE format('ALTER TABLE public.%I ENABLE ROW LEVEL SECURITY;', tbl);
                END IF;
            END LOOP;
        END $$;
        """;
}
