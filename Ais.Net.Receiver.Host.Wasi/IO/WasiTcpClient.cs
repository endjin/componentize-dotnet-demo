using System.Net;
using System.Net.Sockets;
using ImportsWorld;
using ImportsWorld.wit.Imports.wasi.io.v0_2_0;
using ImportsWorld.wit.Imports.wasi.sockets.v0_2_0;
using Ais.Net.Receiver.Host.Wasi.Logging;

namespace Ais.Net.Receiver.Host.Wasi.IO;

/// <summary>
/// A TcpClient-like class that works with WASI socket primitives (IPv4 only).
/// </summary>
public sealed class WasiTcpClient : IDisposable
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(10);

    private readonly ILogger logger;
    private ITcpImports.TcpSocket? tcpSocket;
    private (IStreamsImports.InputStream Input, IStreamsImports.OutputStream Output)? streams;

    public WasiTcpClient(ILogger logger)
    {
        this.logger = logger;
    }

    /// <summary>
    /// Gets the stream of bytes received from the remote host, or <see langword="null"/> before
    /// <see cref="ConnectAsync"/> completes.
    /// </summary>
    public IStreamsImports.InputStream? InputStream => this.streams?.Input;

    /// <summary>
    /// Connects to <paramref name="host"/>, which can be an IPv4 address or a host name. Resolving a
    /// host name needs Wasmtime's <c>-S allow-ip-name-lookup=y</c> flag.
    /// </summary>
    /// <exception cref="TimeoutException">The connection did not complete within <paramref name="timeout"/>.</exception>
    public async Task ConnectAsync(string host, int port, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);

        try
        {
            INetworkImports.Network network = IInstanceNetworkImports.InstanceNetwork();

            (byte, byte, byte, byte) ip = await this.ResolveIPv4Async(network, host, timeoutCts.Token).ConfigureAwait(false);

            this.logger.Info($"Connecting to {ip.Item1}.{ip.Item2}.{ip.Item3}.{ip.Item4}:{port}");

            INetworkImports.IpSocketAddress remoteAddress =
                INetworkImports.IpSocketAddress.Ipv4(new INetworkImports.Ipv4SocketAddress((ushort)port, ip));

            this.tcpSocket = ITcpCreateSocketImports.CreateTcpSocket(INetworkImports.IpAddressFamily.IPV4);
            this.tcpSocket.StartConnect(network, remoteAddress);

            this.logger.Debug("Waiting for connection to complete...");

            while (true)
            {
                try
                {
                    this.streams = this.tcpSocket.FinishConnect();
                    this.logger.Info("Connection established");
                    return;
                }
                catch (WitException e) when (e.Value is INetworkImports.ErrorCode.WOULD_BLOCK)
                {
                    await Task.Delay(PollInterval, timeoutCts.Token).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"Could not connect to {host}:{port} within {timeout.TotalSeconds:0} seconds.");
        }
        catch (WitException e)
        {
            throw new SocketException(0, $"Could not connect to {host}:{port}: {e.Value}");
        }
    }

    private async Task<(byte, byte, byte, byte)> ResolveIPv4Async(INetworkImports.Network network, string host, CancellationToken cancellationToken)
    {
        if (IPAddress.TryParse(host, out IPAddress? parsed))
        {
            byte[] bytes = parsed.GetAddressBytes();

            if (bytes.Length != 4)
            {
                throw new ArgumentException($"Only IPv4 addresses are supported: {host}", nameof(host));
            }

            return (bytes[0], bytes[1], bytes[2], bytes[3]);
        }

        this.logger.Debug($"Resolving {host}");

        using IIpNameLookupImports.ResolveAddressStream addresses = IIpNameLookupImports.ResolveAddresses(network, host);

        while (true)
        {
            try
            {
                INetworkImports.IpAddress? address = addresses.ResolveNextAddress()
                    ?? throw new SocketException(0, $"No IPv4 address found for {host}");

                if (address.Tag == INetworkImports.IpAddress.Tags.Ipv4)
                {
                    return address.AsIpv4;
                }
            }
            catch (WitException e) when (e.Value is INetworkImports.ErrorCode.WOULD_BLOCK)
            {
                await Task.Delay(PollInterval, cancellationToken).ConfigureAwait(false);
            }
            catch (WitException e) when (e.Value is INetworkImports.ErrorCode.PERMANENT_RESOLVER_FAILURE)
            {
                throw new SocketException(0, $"Could not resolve {host}. If DNS is blocked, run Wasmtime with -S allow-ip-name-lookup=y.");
            }
        }
    }

    public void Dispose()
    {
        // The streams are children of the socket, so they must be dropped first.
        if (this.streams is { } s)
        {
            s.Input.Dispose();
            s.Output.Dispose();
            this.streams = null;
        }

        this.tcpSocket?.Dispose();
        this.tcpSocket = null;
    }
}
