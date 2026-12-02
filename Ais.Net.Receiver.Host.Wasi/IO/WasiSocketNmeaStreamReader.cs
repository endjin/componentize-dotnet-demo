using Ais.Net.Receiver.Host.Wasi.Logging;
using Ais.Net.Receiver.Receiver;

namespace Ais.Net.Receiver.Host.Wasi.IO;

/// <summary>
/// WASI-compatible implementation of <see cref="INmeaStreamReader"/> that uses WASI socket primitives.
/// </summary>
public sealed class WasiSocketNmeaStreamReader : INmeaStreamReader
{
    private readonly ILogger logger;
    private readonly TimeSpan connectTimeout;
    private WasiTcpClient? tcpClient;
    private WasiLineReader? reader;

    public WasiSocketNmeaStreamReader(ILogger logger, TimeSpan connectTimeout)
    {
        this.logger = logger;
        this.connectTimeout = connectTimeout;
    }

    /// <summary>
    /// Gets a value indicating whether the reader is connected and the remote host has not closed the stream.
    /// </summary>
    public bool Connected => this.reader is { EndOfStream: false };

    /// <summary>
    /// Connects to the specified host and port.
    /// </summary>
    public async Task ConnectAsync(string host, int port, CancellationToken cancellationToken)
    {
        // The receiver reconnects by calling ConnectAsync again, so release any earlier connection.
        await this.DisposeAsync().ConfigureAwait(false);

        try
        {
            this.tcpClient = new WasiTcpClient(this.logger);
            await this.tcpClient.ConnectAsync(host, port, this.connectTimeout, cancellationToken).ConfigureAwait(false);
            this.reader = new WasiLineReader(this.tcpClient.InputStream!, this.logger);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            this.logger.Error(ex.Message);
            await this.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>
    /// Reads a line from the stream as raw bytes (NMEA sentences are ASCII), or returns
    /// <see langword="null"/> at the end of the stream.
    /// </summary>
    public ValueTask<ReadOnlyMemory<byte>?> ReadLineAsync(CancellationToken cancellationToken) =>
        this.reader?.ReadLineAsync(cancellationToken) ?? ValueTask.FromResult<ReadOnlyMemory<byte>?>(null);

    public ValueTask DisposeAsync()
    {
        this.reader = null;
        this.tcpClient?.Dispose();
        this.tcpClient = null;
        return ValueTask.CompletedTask;
    }
}
