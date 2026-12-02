using System.Text;
using ImportsWorld;
using ImportsWorld.wit.Imports.wasi.io.v0_2_0;
using ImportsWorld.wit.Imports.wasi.sockets.v0_2_0;
using System.Runtime.CompilerServices;
using System.Collections.Generic;

namespace WasiMainWrapper;

public static class Program
{
    private const string HostName = "example.com";

    /// <summary>
    /// Resolves a host name to its first IPv4 address using the WASI ip-name-lookup interface.
    /// </summary>
    private static async Task<(byte, byte, byte, byte)> ResolveIPv4Async(INetworkImports.Network network, string hostName, CancellationToken cancellationToken = default)
    {
        using IIpNameLookupImports.ResolveAddressStream addresses = IIpNameLookupImports.ResolveAddresses(network, hostName);

        while (true)
        {
            try
            {
                INetworkImports.IpAddress? address = addresses.ResolveNextAddress();

                if (address is null)
                {
                    throw new InvalidOperationException($"No IPv4 address found for {hostName}");
                }

                if (address.Tag == INetworkImports.IpAddress.Tags.Ipv4)
                {
                    return address.AsIpv4;
                }
            }
            catch (WitException e) when (e.Value.ToString()!.Contains("WOULD_BLOCK"))
            {
                await Task.Delay(10, cancellationToken);
            }
        }
    }

    private static async Task<(IStreamsImports.InputStream Input, IStreamsImports.OutputStream Output)> ConnectAsync(INetworkImports.Network network, INetworkImports.IpSocketAddress remoteAddress, CancellationToken cancellationToken = default)
    {
        Console.WriteLine("CreateTcpSocket");
        ITcpImports.TcpSocket tcpSocket = ITcpCreateSocketImports.CreateTcpSocket(INetworkImports.IpAddressFamily.IPV4);

        Console.WriteLine("Starting connection...");
        tcpSocket.StartConnect(network, remoteAddress);

        Console.WriteLine("Waiting for connection to complete...");
        while (true)
        {
            try
            {
                var streams = tcpSocket.FinishConnect();
                Console.WriteLine("Connection established!");
                return streams;
            }
            catch (WitException e) when (e.Value.ToString()!.Contains("WOULD_BLOCK"))
            {
                Console.WriteLine("Connection in progress, waiting...");
                await Task.Delay(100, cancellationToken);
            }
        }
    }

    private static async IAsyncEnumerable<byte[]> ReadChunksAsync(IStreamsImports.InputStream inputStream, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        const ulong READ_SIZE = 1024UL;
        while (!cancellationToken.IsCancellationRequested)
        {
            byte[] chunk;
            try
            {
                chunk = inputStream.BlockingRead(READ_SIZE);
            }
            catch (WitException e) when (e.Value.ToString()!.Contains("WOULD_BLOCK"))
            {
                Console.WriteLine("Waiting for more data...");
                await Task.Delay(100, cancellationToken);
                continue;
            }
            catch (WitException e) when (e.Value is IStreamsImports.StreamError)
            {
                yield break;
            }

            if (chunk is [] or null)
                yield break;

            Console.WriteLine($"Received chunk with {chunk.Length} bytes");
            yield return chunk;
        }
    }

    private static async Task<List<byte>> ReadResponseAsync(IStreamsImports.InputStream inputStream, CancellationToken cancellationToken = default)
    {
        List<byte> responseData = new();
        await foreach (var chunk in ReadChunksAsync(inputStream, cancellationToken))
        {
            responseData.AddRange(chunk);
        }
        return responseData;
    }

    public static async Task<int> MainAsync(string[] args)
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));

            Console.WriteLine("InstanceNetwork");
            INetworkImports.Network network = IInstanceNetworkImports.InstanceNetwork();

            Console.WriteLine($"Resolving {HostName}");
            (byte, byte, byte, byte) ip = await ResolveIPv4Async(network, HostName, cts.Token);
            Console.WriteLine($"Resolved {HostName} to {ip.Item1}.{ip.Item2}.{ip.Item3}.{ip.Item4}");

            Console.WriteLine("Create remoteAddress");
            INetworkImports.IpSocketAddress remoteAddress = INetworkImports.IpSocketAddress.Ipv4(new INetworkImports.Ipv4SocketAddress(80, ip));

            (IStreamsImports.InputStream Input, IStreamsImports.OutputStream Output) streams = await ConnectAsync(network, remoteAddress, cts.Token);
            
            Console.WriteLine("Connected to the HTTP server via WASI sockets.");

            string request = 
                "GET / HTTP/1.1\r\n" +
                $"Host: {HostName}\r\n" +
                "User-Agent: WASI-Client/1.0\r\n" +
                "Connection: close\r\n" +
                "\r\n";

            Console.WriteLine("Sending request:");
            Console.WriteLine(request);
            
            streams.Output.BlockingWriteAndFlush(Encoding.ASCII.GetBytes(request));

            List<byte> responseData = await ReadResponseAsync(streams.Input, cts.Token);

            string response = Encoding.ASCII.GetString(responseData.ToArray());
            
            Console.WriteLine($"Received data: {responseData.Count} bytes");
            Console.WriteLine(response);

            return 0;
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine("Operation timed out");
            return 1;
        }
        catch (WitException e)
        {
            Console.WriteLine($"WASI error: {e.Value}");
            return 1;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"An error occurred: {ex.Message}");
            return 1;
        }
    }

    public static int Main(string[] args)
    {
        return PollWasiEventLoopUntilResolved((Thread)null!, MainAsync(args));

        [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "PollWasiEventLoopUntilResolved")]
        static extern T PollWasiEventLoopUntilResolved<T>(Thread t, Task<T> mainTask);
    }
}