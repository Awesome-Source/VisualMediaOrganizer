using Apollo.Core.Interfaces;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace Apollo.Sqlite
{
    /// <summary>
    /// Holds one open connection. Not thread-safe: create one accessor per unit of work.
    /// </summary>
    public class SqliteDataBaseAccessor : IDatabaseAccessor, IDisposable
    {
        private bool _alreadyDisposed = false;
        private readonly SqliteConnection _connection;
        private readonly ILogger _logger;

        public SqliteDataBaseAccessor(IDatabaseConnectionConfiguration configuration, ILogger logger)
        {
            _logger = logger;
            _connection = new SqliteConnection(configuration.ConnectionString);
            _connection.Open();
        }

        public void ExecuteInTransaction(Action<IWithinTransactionExecutor> queryAction)
        {
            ExecuteInTransaction<object?>(executor =>
            {
                queryAction(executor);
                return null;
            });
        }

        public T ExecuteInTransaction<T>(Func<IWithinTransactionExecutor, T> queryFunction)
        {
            return RunInTransaction(queryFunction, deferred: false);
        }

        public T ExecuteInReadTransaction<T>(Func<IWithinTransactionExecutor, T> queryFunction)
        {
            return RunInTransaction(queryFunction, deferred: true);
        }

        public int ExecuteOutsideTransaction(string statement)
        {
            var executor = new SqliteWithinTransactionExecutor(_connection, null);
            return executor.ExecuteNonQuery(statement);
        }

        public int ExecuteNonQuery(string statement, Dictionary<string, object?>? parameters = null)
        {
            return ExecuteInTransaction(withinTransactionExecutor => withinTransactionExecutor.ExecuteNonQuery(statement, parameters));
        }

        public List<T> ExecuteQuery<T>(string statement, Func<IRowParser, T> parseFunction, Dictionary<string, object?>? parameters = null)
        {
            return ExecuteInReadTransaction(withinTransactionExecutor => withinTransactionExecutor.ExecuteQuery(statement, parseFunction, parameters));
        }

        /// <summary>Copies the whole database into the target database using the SQLite online backup API.</summary>
        public void BackupTo(IDatabaseConnectionConfiguration target)
        {
            using var targetConnection = new SqliteConnection(target.ConnectionString);
            targetConnection.Open();
            _connection.BackupDatabase(targetConnection);
            _logger.LogInformation("Database backed up to {Target}", targetConnection.DataSource);
        }

        private T RunInTransaction<T>(Func<IWithinTransactionExecutor, T> queryFunction, bool deferred)
        {
            using var transaction = _connection.BeginTransaction(deferred);
            try
            {
                var withinTransactionExecutor = new SqliteWithinTransactionExecutor(_connection, transaction);
                var returnValue = queryFunction(withinTransactionExecutor);
                transaction.Commit();
                return returnValue;
            }
            catch (Exception exception)
            {
                _logger.LogDebug(exception, "Rolling back transaction");
                try
                {
                    transaction.Rollback();
                }
                catch (Exception rollbackException)
                {
                    _logger.LogError(rollbackException, "Rollback failed");
                }

                throw;
            }
        }

        private void Dispose(bool disposing)
        {
            if (_alreadyDisposed)
            {
                return;
            }

            if (disposing)
            {
                _connection.Close();
                _connection.Dispose();
            }

            _alreadyDisposed = true;
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }
    }
}
