namespace Top.Workspace.Core.Data;

/// <summary>Creates the portable SQLite schema required by the Kanban application.</summary>
public static class DatabaseInitializer
{
    public static void Initialize(DatabaseConnection database)
    {
        using var command = database.Connection.CreateCommand();
        command.CommandText = """
            PRAGMA foreign_keys = ON;
            CREATE TABLE IF NOT EXISTS users (id INTEGER PRIMARY KEY, login TEXT NOT NULL, full_name TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS projects (id INTEGER PRIMARY KEY, name TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS teams (id INTEGER PRIMARY KEY, name TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS project_teams (project_id INTEGER NOT NULL, team_id INTEGER NOT NULL, access_role TEXT NOT NULL, PRIMARY KEY(project_id,team_id));
            CREATE TABLE IF NOT EXISTS task_statuses (id INTEGER PRIMARY KEY, code TEXT NOT NULL UNIQUE, name TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS board_columns (id INTEGER PRIMARY KEY, project_id INTEGER NOT NULL, name TEXT NOT NULL, position INTEGER NOT NULL, status_id INTEGER NOT NULL);
            CREATE TABLE IF NOT EXISTS tasks (
                id INTEGER PRIMARY KEY AUTOINCREMENT, project_id INTEGER NOT NULL, board_column_id INTEGER, status_id INTEGER NOT NULL,
                title TEXT NOT NULL, description TEXT, reporter_id INTEGER NOT NULL, primary_assignee_id INTEGER,
                priority TEXT NOT NULL DEFAULT 'medium', due_date TEXT, created_at TEXT NOT NULL, updated_at TEXT NOT NULL, is_archived INTEGER NOT NULL DEFAULT 0
            );
            CREATE TABLE IF NOT EXISTS task_participants (task_id INTEGER NOT NULL, user_id INTEGER NOT NULL, participant_role TEXT NOT NULL, contribution_pct NUMERIC, PRIMARY KEY(task_id,user_id,participant_role));
            CREATE TABLE IF NOT EXISTS tags (id INTEGER PRIMARY KEY AUTOINCREMENT, name TEXT NOT NULL UNIQUE, color_hex TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS task_tags (task_id INTEGER NOT NULL, tag_id INTEGER NOT NULL, PRIMARY KEY(task_id,tag_id));
            CREATE TABLE IF NOT EXISTS task_comments (id INTEGER PRIMARY KEY AUTOINCREMENT, task_id INTEGER NOT NULL, author_id INTEGER NOT NULL, body TEXT NOT NULL, created_at TEXT NOT NULL);
            CREATE TABLE IF NOT EXISTS task_history (id INTEGER PRIMARY KEY AUTOINCREMENT, task_id INTEGER NOT NULL, changed_by INTEGER, field_name TEXT NOT NULL, old_value TEXT, new_value TEXT, changed_at TEXT NOT NULL);
            INSERT OR IGNORE INTO users (id,login,full_name,FullName) VALUES (1,'user','Пользователь','Пользователь');
            INSERT OR IGNORE INTO projects VALUES (1,'Мой проект');
            INSERT OR IGNORE INTO task_statuses VALUES (1,'backlog','К выполнению'),(2,'in_progress','В работе'),(3,'review','На проверке'),(4,'done','Готово');
            INSERT OR IGNORE INTO board_columns VALUES (1,1,'К выполнению',1,1),(2,1,'В работе',2,2),(3,1,'На проверке',3,3),(4,1,'Готово',4,4);
            DROP VIEW IF EXISTS v_task_contribution_check;
            CREATE VIEW v_task_contribution_check AS
                SELECT t.id AS task_id,
                       COALESCE(SUM(CASE WHEN tp.participant_role IN ('primary','co_executor') THEN tp.contribution_pct ELSE 0 END),0) AS total_pct,
                       CASE WHEN COALESCE(SUM(CASE WHEN tp.participant_role IN ('primary','co_executor') THEN tp.contribution_pct ELSE 0 END),0)=100 THEN 'OK' ELSE 'INVALID' END AS check_status
                FROM tasks t LEFT JOIN task_participants tp ON tp.task_id=t.id GROUP BY t.id;
            """;
        command.ExecuteNonQuery();
        using var check = database.Connection.CreateCommand();
        check.CommandText = "PRAGMA table_info(tasks)";
        using var reader = check.ExecuteReader();
        bool archived = false;
        while (reader.Read()) if (reader.GetString(1) == "is_archived") archived = true;
        reader.Close();
        if (!archived) { using var upgrade = database.Connection.CreateCommand(); upgrade.CommandText = "ALTER TABLE tasks ADD COLUMN is_archived INTEGER NOT NULL DEFAULT 0"; upgrade.ExecuteNonQuery(); }
    }
}
