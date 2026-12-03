using System.Diagnostics;
using System.Text;

namespace KUtilitiesCore.GitHubUpdaterTests.TestDoubles
{
    /// <summary>
    /// Captura la salida de <see cref="Trace"/> mientras viva; se retira al hacer <see cref="Dispose"/>.
    /// Las clases que lo usen deben marcarse con <c>[DoNotParallelize]</c> (los escuchas son globales).
    /// </summary>
    public sealed class TraceCapture : IDisposable
    {
        private readonly CaptureListener _listener = new();

        public TraceCapture()
        {
            Trace.Listeners.Add(_listener);
        }

        /// <summary>Todo el texto capturado.</summary>
        public string Output => _listener.Text;

        public void Dispose() => Trace.Listeners.Remove(_listener);

        private sealed class CaptureListener : TraceListener
        {
            private readonly StringBuilder _sb = new();
            private readonly object _gate = new();

            public string Text { get { lock (_gate) return _sb.ToString(); } }

            public override void Write(string? message) { lock (_gate) _sb.Append(message); }

            public override void WriteLine(string? message) { lock (_gate) _sb.AppendLine(message); }
        }
    }
}
