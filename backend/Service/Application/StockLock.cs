namespace Service.Application;

/// <summary>
/// Changes that read a stock level or an amount paid and write the new value (sales, deliveries,
/// stock counts, payments to suppliers) run one at a time, so two of them at the same moment cannot
/// overwrite each other. Enough for one API instance on one SQLite file, which is how the store runs.
/// </summary>
internal static class StockLock
{
    private static readonly SemaphoreSlim Gate = new(1, 1);

    /// <summary>Waits for the lock; dispose the result to release it.</summary>
    public static async Task<IDisposable> AcquireAsync(CancellationToken ct)
    {
        await Gate.WaitAsync(ct);
        return new Releaser();
    }

    private sealed class Releaser : IDisposable
    {
        private int released;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref released, 1) == 0)
            {
                Gate.Release();
            }
        }
    }
}
