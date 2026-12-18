using Microsoft.Data.Sqlite;

namespace Top.Workspace.Core.Data;

/// <summary>
/// Предоставляет подключение к защищённой SQLite базе данных TOP Workspace.
/// Путь к файлу БД задаётся через конструктор или переменную окружения TOP_WORKSPACE_DB.
/// </summary>
public sealed class DatabaseConnection : IDisposable
{
    private readonly string _connectionString;
    private SqliteConnection? _connection;

    public DatabaseConnection(string? databasePath = null)
    {
        _connectionString = databasePath is not null
            ? $"Data Source={databasePath}"
            : $"Data Source={Environment.GetEnvironmentVariable("TOP_WORKSPACE_DB") ?? "/Users/davidkac/Downloads/practice_databases_pack/TOP_Workspace/top_workspace.db"}";
    }

    public SqliteConnection Connection => _connection ??= new SqliteConnection(_connectionString);

    public void Open() => Connection.Open();

    public void Dispose()
    {
        if (_connection != null)
        {
            _connection.Dispose();
            _connection = null;
        }
    }
}
