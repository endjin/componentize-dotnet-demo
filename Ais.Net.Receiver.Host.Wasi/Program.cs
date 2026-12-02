using System.Globalization;
using System.Reactive.Linq;
using System.Runtime.CompilerServices;
using System.Text;

using Ais.Net.Models.Abstractions;
using Ais.Net.Receiver.Host.Wasi.IO;
using Ais.Net.Receiver.Host.Wasi.Logging;
using Ais.Net.Receiver.Receiver;

namespace Ais.Net.Receiver.Host.Wasi;

public static class Program
{
    // The Norwegian Coastal Administration's public AIS feed.
    private const string DefaultHost = "153.44.253.27";
    private const int DefaultPort = 5631;

    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);

    public static async Task<int> MainAsync(string[] args)
    {
        // Set AIS_LOG_LEVEL (Debug, Info, Warning, Error, Critical, None) to change verbosity,
        // e.g. `wasmtime run --env AIS_LOG_LEVEL=Debug ...`
        LogLevel logLevel = Enum.TryParse(Environment.GetEnvironmentVariable("AIS_LOG_LEVEL"), ignoreCase: true, out LogLevel level)
            ? level
            : LogLevel.Info;

        ConsoleLogger logger = new() { MinimumLevel = logLevel };

        // Pass a host (IPv4 address or host name) and port to use another source,
        // e.g. a local replay of a recorded .nm4 file.
        string host = args.Length > 0 ? args[0] : DefaultHost;
        int port = args.Length > 1 ? int.Parse(args[1], CultureInfo.InvariantCulture) : DefaultPort;

        logger.Info($"AIS source: {host}:{port} (log level {logLevel})");

        INmeaReceiver receiver = new NetworkStreamNmeaReceiver(
            new WasiSocketNmeaStreamReader(logger, ConnectTimeout),
            host: host,
            port: port,
            timeProvider: TimeProvider.System,
            // A live feed reconnects until the receiver is stopped. The wait before each attempt grows
            // by retryPeriodicity, and retryAttemptLimit caps it (here at 5 x 2 s = 10 s).
            retryAttemptLimit: 5,
            retryPeriodicity: TimeSpan.FromSeconds(2));

        ReceiverHost receiverHost = new(receiver, TimeProvider.System);

        receiverHost.Messages.Subscribe(message =>
        {
            logger.Info(Describe(message));
            logger.Debug($"Raw: {message}");
        });

        receiverHost.Errors.Subscribe(error =>
        {
            logger.Warning($"Could not decode line ({error.Exception.GetType().Name}: {error.Exception.Message}): {error.Line}");
            logger.Debug($"Stack trace: {error.Exception.StackTrace}");
        });

        // Combine each vessel's position reports with its name and ship type, which arrive in
        // separate, less frequent messages (types 5, 19 and 24).
        IObservable<IGroupedObservable<uint, IAisMessage>> byVessel = receiverHost.Messages.GroupBy(m => m.Mmsi);

        IObservable<(uint Mmsi, IVesselNavigation Navigation, IVesselName Name, ShipType ShipType)> vesselNavigationWithNameStream =
            from perVesselMessages in byVessel
            let vesselNavigationUpdates = perVesselMessages.OfType<IVesselNavigation>()
            let vesselNames = perVesselMessages.OfType<IVesselName>()
            let shipTypes = perVesselMessages.OfType<IShipType>()
            let vesselLocationsWithNames = vesselNavigationUpdates.CombineLatest(vesselNames, shipTypes, (navigation, name, shipType) => (navigation, name, shipType))
            from vesselLocationAndName in vesselLocationsWithNames
            select (perVesselMessages.Key, vesselLocationAndName.navigation, vesselLocationAndName.name, vesselLocationAndName.shipType.ShipType);

        vesselNavigationWithNameStream.Subscribe(
            update => logger.Info(
                $"Vessel update: MMSI={update.Mmsi}, Name={CleanName(update.Name.VesselName)}, " +
                $"Pos=({update.Navigation.Position?.Latitude:F5}, {update.Navigation.Position?.Longitude:F5}), " +
                $"Course={update.Navigation.CourseOverGround}, Type={update.ShipType}"),
            error => logger.Debug($"Vessel stream error: {error.GetType().Name}: {error.Message}"));

        // Runs until the process is stopped.
        try
        {
            await receiverHost.StartAsync(CancellationToken.None);
            return 0;
        }
        catch (Exception ex)
        {
            logger.Critical($"Stopped receiving: {ex.Message}");
            return 1;
        }
    }

    public static int Main(string[] args)
    {
        // Required to run async code in WASM until threading support is added
        return PollWasiEventLoopUntilResolved((Thread)null!, MainAsync(args));

        [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "PollWasiEventLoopUntilResolved")]
        static extern T PollWasiEventLoopUntilResolved<T>(Thread t, Task<T> mainTask);
    }

    /// <summary>
    /// Builds a one-line summary of a message, e.g.
    /// <c>Type 1  MMSI=265547250 Pos=(57.66035, 11.83298) SOG=13.9 COG=40.4</c>.
    /// </summary>
    private static string Describe(IAisMessage message)
    {
        StringBuilder text = new($"Type {message.MessageType,-2} MMSI={message.Mmsi}");

        if (message is IVesselName name)
        {
            text.Append($" Name={CleanName(name.VesselName)}");
        }

        if (message is IShipType shipType)
        {
            text.Append($" ShipType={shipType.ShipType}");
        }

        if (message is IVesselNavigation navigation)
        {
            text.Append($" Pos=({navigation.Position?.Latitude:F5}, {navigation.Position?.Longitude:F5})");
            text.Append($" SOG={navigation.SpeedOverGround} COG={navigation.CourseOverGround}");
        }

        return text.ToString();
    }

    // AIS pads names with '@'.
    private static string CleanName(string name) => name.Replace("@", string.Empty).Trim();
}
