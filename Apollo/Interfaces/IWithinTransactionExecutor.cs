namespace Apollo.Core.Interfaces
{
    public interface IWithinTransactionExecutor
    {
        /// <summary>Executes a statement and returns the number of affected rows.</summary>
        int ExecuteNonQuery(string statement, Dictionary<string, object?>? parameters = null);
        List<T> ExecuteQuery<T>(string statement, Func<IRowParser, T> parseFunction, Dictionary<string, object?>? parameters = null);
    }
}
