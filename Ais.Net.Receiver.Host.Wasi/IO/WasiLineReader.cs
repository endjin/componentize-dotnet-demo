using ImportsWorld;
using ImportsWorld.wit.Imports.wasi.io.v0_2_0;
using Ais.Net.Receiver.Host.Wasi.Logging;

namespace Ais.Net.Receiver.Host.Wasi.IO;

/// <summary>
/// Reads newline-terminated lines of raw bytes from a WASI input stream.
/// </summary>
public sealed class WasiLineReader
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(20);

    private readonly IStreamsImports.InputStream inputStream;
    private readonly ILogger logger;
    private readonly ulong readSize;
    private byte[] buffer;
    private int start;
    private int end;

    public WasiLineReader(IStreamsImports.InputStream inputStream, ILogger logger, int readSize = 4096)
    {
        this.inputStream = inputStream;
        this.logger = logger;
        this.readSize = (ulong)readSize;
        this.buffer = new byte[readSize * 2];
    }

    /// <summary>
    /// Gets a value indicating whether the remote host has closed the stream.
    /// </summary>
    public bool EndOfStream { get; private set; }

    /// <summary>
    /// Reads the next line, without its trailing <c>\r\n</c> or <c>\n</c>. Returns
    /// <see langword="null"/> when the stream has closed and no data is left.
    /// </summary>
    public async ValueTask<ReadOnlyMemory<byte>?> ReadLineAsync(CancellationToken cancellationToken)
    {
        int searchFrom = this.start;

        while (true)
        {
            int newline = Array.IndexOf(this.buffer, (byte)'\n', searchFrom, this.end - searchFrom);

            if (newline >= 0)
            {
                int lineEnd = newline > this.start && this.buffer[newline - 1] == '\r' ? newline - 1 : newline;

                // Copy the line out: the buffer is reused for the next read.
                byte[] line = this.buffer.AsSpan(this.start, lineEnd - this.start).ToArray();
                this.start = newline + 1;
                return line;
            }

            searchFrom = this.end;

            if (this.EndOfStream)
            {
                if (this.start == this.end)
                {
                    return null;
                }

                byte[] last = this.buffer.AsSpan(this.start, this.end - this.start).ToArray();
                this.start = this.end;
                return last;
            }

            byte[] chunk = this.Read();

            if (chunk.Length == 0)
            {
                if (!this.EndOfStream)
                {
                    await Task.Delay(PollInterval, cancellationToken).ConfigureAwait(false);
                }

                continue;
            }

            int consumed = this.start;
            this.Append(chunk);
            searchFrom -= consumed;
        }
    }

    /// <summary>
    /// Reads whatever bytes are available now, without blocking.
    /// </summary>
    private byte[] Read()
    {
        try
        {
            return this.inputStream.Read(this.readSize);
        }
        catch (WitException e) when (e.Value is IStreamsImports.StreamError error)
        {
            if (error.Tag == IStreamsImports.StreamError.Tags.Closed)
            {
                this.logger.Info("The AIS source closed the connection");
            }
            else
            {
                this.logger.Error($"Reading from the AIS source failed: {error.AsLastOperationFailed.ToDebugString()}");
            }

            this.EndOfStream = true;
            return [];
        }
    }

    /// <summary>
    /// Moves unread bytes to the front of the buffer, grows it if needed, and appends <paramref name="chunk"/>.
    /// </summary>
    private void Append(byte[] chunk)
    {
        int unread = this.end - this.start;

        if (unread + chunk.Length > this.buffer.Length)
        {
            byte[] larger = new byte[Math.Max(this.buffer.Length * 2, unread + chunk.Length)];
            Array.Copy(this.buffer, this.start, larger, 0, unread);
            this.buffer = larger;
        }
        else if (this.start > 0)
        {
            Array.Copy(this.buffer, this.start, this.buffer, 0, unread);
        }

        this.start = 0;
        this.end = unread;

        chunk.CopyTo(this.buffer, this.end);
        this.end += chunk.Length;
    }
}
