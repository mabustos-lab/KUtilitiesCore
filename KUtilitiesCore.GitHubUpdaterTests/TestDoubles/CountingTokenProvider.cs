using KUtilitiesCore.GitHubUpdater.Interface;

namespace KUtilitiesCore.GitHubUpdaterTests.TestDoubles
{
    /// <summary>
    /// Proveedor de token de prueba: entrega una secuencia de tokens (el último se repite) o lanza,
    /// y cuenta las llamadas.
    /// </summary>
    public sealed class CountingTokenProvider : IGitHubTokenProvider
    {
        private readonly string?[] _tokens;
        private readonly Exception? _exception;
        private int _calls;

        public CountingTokenProvider(params string?[] tokens) => _tokens = tokens.Length == 0 ? new string?[] { null } : tokens;

        public CountingTokenProvider(Exception exception)
        {
            _exception = exception;
            _tokens = new string?[] { null };
        }

        /// <summary>Número de veces que se consultó el proveedor.</summary>
        public int Calls => Volatile.Read(ref _calls);

        public ValueTask<string?> GetTokenAsync(CancellationToken cancellationToken = default)
        {
            int index = Interlocked.Increment(ref _calls) - 1;
            if (_exception != null) throw _exception;
            return new ValueTask<string?>(_tokens[Math.Min(index, _tokens.Length - 1)]);
        }
    }
}
