using System;
using System.Configuration;
using System.Data;
using System.Data.EntityClient;
using System.Data.SqlClient;
using System.IO;

namespace ServiceDesk.Infrastructure
{
    /// <summary>
    /// Доступ к строке подключения. Ключевая особенность: строка подключения
    /// ВСЕГДА перечитывается с диска (App.config рядом с .exe) без перезапуска
    /// приложения — см. <see cref="Reload"/>.
    /// </summary>
    public static class Db
    {
        public const string EntityConnectionName = "ServiceDeskRostelecomEntities";

        private static string _sqlConnectionString;
        private static string _entityConnectionString;

        /// <summary>Строка подключения SqlClient (без метаданных EF).</summary>
        public static string SqlConnectionString
        {
            get
            {
                if (string.IsNullOrWhiteSpace(_sqlConnectionString))
                    Reload();
                return _sqlConnectionString;
            }
        }

        /// <summary>Полная EntityClient-строка для DbContext.</summary>
        public static string EntityConnectionString
        {
            get
            {
                if (string.IsNullOrWhiteSpace(_entityConnectionString))
                    Reload();
                return _entityConnectionString;
            }
        }

        /// <summary>
        /// Принудительно перечитывает App.config с диска, обновляет секцию
        /// connectionStrings и заново вычисляет рабочие строки подключения.
        /// </summary>
        public static void Reload()
        {
            ConfigurationManager.RefreshSection("connectionStrings");
            ConfigurationManager.RefreshSection("entityFramework");

            var cfg = ConfigurationManager.ConnectionStrings[EntityConnectionName];
            if (cfg == null || string.IsNullOrWhiteSpace(cfg.ConnectionString))
                throw new InvalidOperationException(
                    "В App.config не найдена строка подключения «" + EntityConnectionName + "».");

            _entityConnectionString = cfg.ConnectionString;
            _sqlConnectionString = ExtractSqlConnectionString(cfg);
        }

        private static string ExtractSqlConnectionString(ConnectionStringSettings cfg)
        {
            string raw = cfg.ConnectionString.Trim();

            bool looksLikeEntity =
                string.Equals(cfg.ProviderName, "System.Data.EntityClient", StringComparison.OrdinalIgnoreCase)
                || raw.IndexOf("metadata=", StringComparison.OrdinalIgnoreCase) >= 0;

            if (looksLikeEntity)
            {
                try
                {
                    var ecb = new EntityConnectionStringBuilder(raw);
                    if (!string.IsNullOrWhiteSpace(ecb.ProviderConnectionString))
                        return ecb.ProviderConnectionString;
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException(
                        "Не удалось разобрать Entity Framework строку подключения: " + ex.Message, ex);
                }
            }

            return raw;
        }

        /// <summary>Открывает новое соединение SqlClient по актуальной строке.</summary>
        public static SqlConnection OpenConnection()
        {
            var cn = new SqlConnection(SqlConnectionString);
            cn.Open();
            return cn;
        }

        /// <summary>Проверка доступности сервера/БД по актуальной строке.</summary>
        public static bool TryTestConnection(out string error)
        {
            error = null;
            try
            {
                using (var cn = new SqlConnection(SqlConnectionString))
                {
                    cn.Open();
                    using (var cmd = new SqlCommand("SELECT 1", cn))
                        cmd.ExecuteScalar();
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static string ServerName
        {
            get { return SafeProp(b => b.DataSource, "—"); }
        }

        public static string DatabaseName
        {
            get { return SafeProp(b => b.InitialCatalog, "—"); }
        }

        public static string AuthMode
        {
            get
            {
                return SafeProp(b => b.IntegratedSecurity ? "Windows-аутентификация" : "SQL-аутентификация",
                                "не определена");
            }
        }

        /// <summary>Короткая подпись для строки состояния: «СЕРВЕР / БД».</summary>
        public static string EndpointDisplay
        {
            get { return ServerName + "  /  " + DatabaseName; }
        }

        private static string SafeProp(Func<SqlConnectionStringBuilder, string> selector, string fallback)
        {
            try
            {
                var b = new SqlConnectionStringBuilder(SqlConnectionString);
                string v = selector(b);
                return string.IsNullOrWhiteSpace(v) ? fallback : v;
            }
            catch
            {
                return fallback;
            }
        }

        /// <summary>Путь к файлу конфигурации (для подсказки пользователю).</summary>
        public static string ConfigPath
        {
            get
            {
                try
                {
                    return AppDomain.CurrentDomain.SetupInformation.ConfigurationFile;
                }
                catch
                {
                    return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ServiceDesk.exe.config");
                }
            }
        }

        /// <summary>Устанавливает контекст сессии для триггеров аудита на указанном соединении.</summary>
        public static void SetCurrentUserId(SqlConnection cn, SqlTransaction tx, int employeeId)
        {
            using (var cmd = new SqlCommand("sys.sp_set_session_context", cn, tx))
            {
                cmd.CommandType = CommandType.StoredProcedure;
                cmd.Parameters.Add("@key", SqlDbType.NVarChar, 128).Value = "CurrentUserId";
                cmd.Parameters.Add("@value", SqlDbType.Int).Value = employeeId;
                cmd.ExecuteNonQuery();
            }
        }

        /// <summary>
        /// Создаёт новый экземпляр ADO-контекста (<see cref="ServiceDeskRostelecomEntities"/>)
        /// по актуальной строке подключения из App.config. Именно этот вызов
        /// используется при нажатии «Обновить» — контекст пересоздаётся без перезапуска.
        /// </summary>
        public static ADO.ServiceDeskRostelecomEntities CreateContext()
        {
            return new ADO.ServiceDeskRostelecomEntities(EntityConnectionString);
        }
    }
}
