namespace Apollo.Core.Interfaces
{
    public interface IDatabaseAccessor
    {
        int ExecuteNonQuery(string statement, Dictionary<string, object?>? parameters = null);
        List<T> ExecuteQuery<T>(string statement, Func<IRowParser, T> parseFunction, Dictionary<string, object?>? parameters = null);

        /// <summary>Runs the function in an immediate (write) transaction.</summary>
        T ExecuteInTransaction<T>(Func<IWithinTransactionExecutor, T> queryFunction);

        /// <summary>Runs the action in an immediate (write) transaction.</summary>
        void ExecuteInTransaction(Action<IWithinTransactionExecutor> queryAction);

        /// <summary>Runs the function in a deferred (read-only) transaction that does not take the write lock up front.</summary>
        T ExecuteInReadTransaction<T>(Func<IWithinTransactionExecutor, T> queryFunction);

        /// <summary>Executes a statement outside of any transaction (for statements the database refuses inside one).</summary>
        int ExecuteOutsideTransaction(string statement);
    }
}
