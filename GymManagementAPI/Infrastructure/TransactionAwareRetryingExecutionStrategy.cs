using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace GymManagementAPI.Infrastructure
{
    /// <summary>
    /// SQL Server retry-on-failure (EnableRetryOnFailure) for the remote database host: a dropped connection, a
    /// failover or a throttling error is retried with back-off instead of failing the request.
    /// <para>
    /// EF Core's retrying strategy refuses to run inside a transaction the code opened itself (it can't replay the
    /// earlier statements of that transaction). A few services open one (create member + account, register...).
    /// Inside such a transaction this strategy simply doesn't retry (the same behaviour as without retries); every
    /// other query and save, which is almost all of the traffic, is retried.
    /// </para>
    /// </summary>
    public sealed class TransactionAwareRetryingExecutionStrategy(
        ExecutionStrategyDependencies dependencies, int maxRetryCount, TimeSpan maxRetryDelay)
        : SqlServerRetryingExecutionStrategy(dependencies, maxRetryCount, maxRetryDelay, errorNumbersToAdd: null)
    {
        private readonly ExecutionStrategyDependencies _dependencies = dependencies;

        private bool InUserTransaction => _dependencies.CurrentContext.Context?.Database.CurrentTransaction is not null;

        /// <summary>
        /// The base class throws here when a user transaction is open; we allow it (see <see cref="ShouldRetryOn"/>).
        /// (RetriesOnFailure is deliberately not overridden: EF reads it while building its own services.)
        /// </summary>
        protected override void OnFirstExecution() => ExceptionsEncountered.Clear();

        /// <summary>Never retry inside a user transaction: its earlier statements are gone.</summary>
        protected override bool ShouldRetryOn(Exception exception)
            => !InUserTransaction && base.ShouldRetryOn(exception);
    }
}
