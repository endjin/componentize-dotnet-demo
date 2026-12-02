# componentize-dotnet-demo

Exploring componentize-dotnet via various examples from [James Sturtevant](https://github.com/jsturtevant) and [Eric Gregory](https://github.com/ericgregory), and exploring the use of existing .NET libraries such as [Reactive Extensions for .NET](https://github.com/dotnet/reactive) (Rx .NET) and [Ais.Net](https://github.com/ais-dotnet)

## Background Reading

- 📄 [Simplifying components for .NET/C# developers with componentize-dotnet](https://bytecodealliance.org/articles/simplifying-components-for-dotnet-developers-with-componentize-dotnet)
- 📄 [Distributing WebAssembly components using OCI registries](https://opensource.microsoft.com/blog/2024/09/25/distributing-webassembly-components-using-oci-registries/)
- 🗂️ [componentize-dotnet](https://github.com/bytecodealliance/componentize-dotnet)
- 🗂️ [csharp-components-demos](https://github.com/jsturtevant/csharp-components-demos)
- 📺 [Exploring C# Wasm Components - James Sturtevant, Microsoft](https://www.youtube.com/watch?v=cwWb-bE3c4o)
- 📺 [Contain Yourself: Wasm and the OCI Spec - Taylor Thomas, Cosmonic & James Sturtevant, Microsoft](https://www.youtube.com/watch?v=Y8ZDBOR_2Ms)

## Toolchain versions

| Component | Version | Set in |
|---|---|---|
| .NET SDK | 11.0.100 (rolls forward to later 11.0 feature bands) | `global.json` |
| Target framework | `net10.0` | each `.csproj` |
| [componentize-dotnet](https://www.nuget.org/packages/BytecodeAlliance.Componentize.DotNet.Wasm.SDK) | 0.8.0-preview00011 | `Directory.Packages.props` |
| NativeAOT-LLVM (`Microsoft.DotNet.ILCompiler.LLVM`) | 10.0.0-rc.1.26355.1 | `Directory.Packages.props` |
| wasi-sdk | 29 (downloaded automatically by the first build to `~/.wasi-sdk`) | componentize-dotnet |
| Wasmtime | 51.0.0 | `.devcontainer/Dockerfile` |
| wasm-tools | 1.263.0 | `.devcontainer/Dockerfile` |
| wac | 0.12.0 | `.devcontainer/Dockerfile` |

> [!NOTE]
> The samples are built with the .NET 11 SDK but still target `net10.0`. The NativeAOT-LLVM compiler that componentize-dotnet uses to produce WebAssembly is only published for the .NET 10 runtime (on the [dotnet-experimental](https://dev.azure.com/dnceng/public/_artifacts/feed/dotnet-experimental) feed). When a .NET 11 build of `Microsoft.DotNet.ILCompiler.LLVM` is published, change `TargetFramework` and the version in `Directory.Packages.props`.

All package versions are in [`Directory.Packages.props`](Directory.Packages.props) (NuGet central package management). The single [`nuget.config`](nuget.config) maps the NativeAOT-LLVM packages to the dotnet-experimental feed, and everything else to nuget.org.

## Getting started with the dev container (recommended)

The [`.devcontainer`](.devcontainer) folder defines a Linux container with the .NET 11 SDK, Wasmtime, wasm-tools and wac already installed.

1. Install [Docker](https://www.docker.com/products/docker-desktop/) and [VS Code](https://code.visualstudio.com/) with the [Dev Containers](https://marketplace.visualstudio.com/items?itemName=ms-vscode-remote.remote-containers) extension, or use [GitHub Codespaces](https://github.com/features/codespaces).
2. Open this repository and select **Dev Containers: Reopen in Container**.
3. Build and run the demos below from the integrated terminal.

The first build of each project takes a few minutes. It restores the NativeAOT-LLVM packages (about 1 GB) and downloads wasi-sdk.

## Installing the prerequisites locally

If you prefer not to use the dev container, install:

- [.NET 11 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/11.0)
- [Wasmtime](https://wasmtime.dev/) - `winget install BytecodeAlliance.Wasmtime` (Windows) or `curl https://wasmtime.dev/install.sh -sSf | bash` (Linux/macOS)
- Optional: [wasm-tools](https://github.com/bytecodealliance/wasm-tools/releases), to inspect components (for example, `wasm-tools component wit`)
- Optional: [WebAssembly Compositions (wac)](https://github.com/bytecodealliance/wac/releases), to compose components

You no longer need Rust, cargo-binstall or the `wasi-experimental` workload. componentize-dotnet includes its own copies of wasm-tools and wac for the build, and downloads wasi-sdk the first time you build.

The commands below use Linux paths. On Windows, use `\` as the path separator.

## Hello World demo

Shows how to compile a simple hello world application to WASM.

```bash
cd hello-world
dotnet build
```

To run `hello.wasm`:

```bash
wasmtime bin/Debug/net10.0/wasi-wasm/publish/hello.wasm
```

And you should see:

```text
Hello, World!
```

## wasi-http-server demo

Shows how to reference a WebAssembly Interface Type (WIT) artifact in an OCI registry. See `wasi-http-server.csproj` for the details.

```bash
cd wasi-http-server
dotnet build
```

To run `wasi-http-server.wasm`, use `wasmtime serve` and enable the CLI capability:

```bash
wasmtime serve -S cli bin/Debug/net10.0/wasi-wasm/publish/wasi-http-server.wasm --addr 127.0.0.1:3000
```

In another terminal, run:

```bash
curl http://127.0.0.1:3000/
```

You should see:

```text
Hello, World!
```

The dev container forwards port 3000, so you can also open http://127.0.0.1:3000/ in a browser on the host.

## console-http-request demo

Shows how to make an HTTP request while running in a WASI environment.

```bash
cd console-http-request
dotnet build
```

To see the WIT Components in the WASM file, run:

```bash
wasm-tools component wit dist/console.wasm
```

<details><summary><b>Show WebAssembly Interface Types (WIT) from the console WASM component.</b></summary>

```wit
package root:component;

world root {
  import wasi:io/poll@0.2.6;
  import wasi:clocks/monotonic-clock@0.2.6;
  import wasi:io/error@0.2.6;
  import wasi:io/streams@0.2.6;
  import wasi:http/types@0.2.0;
  import wasi:http/outgoing-handler@0.2.0;
  import wasi:cli/environment@0.2.6;
  import wasi:cli/exit@0.2.6;
  import wasi:cli/stdin@0.2.6;
  import wasi:cli/stdout@0.2.6;
  import wasi:cli/stderr@0.2.6;
  import wasi:cli/terminal-input@0.2.6;
  import wasi:cli/terminal-output@0.2.6;
  import wasi:cli/terminal-stdin@0.2.6;
  import wasi:cli/terminal-stdout@0.2.6;
  import wasi:cli/terminal-stderr@0.2.6;
  import wasi:clocks/wall-clock@0.2.6;
  import wasi:filesystem/types@0.2.6;
  import wasi:filesystem/preopens@0.2.6;
  import wasi:random/random@0.2.6;

  export wasi:cli/run@0.2.6;
}
package wasi:io@0.2.6 {
  interface poll {
    resource pollable {
      block: func();
    }

    poll: func(in: list<borrow<pollable>>) -> list<u32>;
  }
  interface error {
    resource error;
  }
  interface streams {
    use error.{error};
    use poll.{pollable};

    resource input-stream {
      read: func(len: u64) -> result<list<u8>, stream-error>;
      blocking-read: func(len: u64) -> result<list<u8>, stream-error>;
      subscribe: func() -> pollable;
    }

    resource output-stream {
      check-write: func() -> result<u64, stream-error>;
      write: func(contents: list<u8>) -> result<_, stream-error>;
      blocking-write-and-flush: func(contents: list<u8>) -> result<_, stream-error>;
      flush: func() -> result<_, stream-error>;
      blocking-flush: func() -> result<_, stream-error>;
      subscribe: func() -> pollable;
    }

    variant stream-error {
      last-operation-failed(error),
      closed,
    }
  }
}


package wasi:clocks@0.2.6 {
  interface monotonic-clock {
    use wasi:io/poll@0.2.6.{pollable};

    type duration = u64;

    type instant = u64;

    now: func() -> instant;

    subscribe-instant: func(when: instant) -> pollable;

    subscribe-duration: func(when: duration) -> pollable;
  }
  interface wall-clock {
    record datetime {
      seconds: u64,
      nanoseconds: u32,
    }

    now: func() -> datetime;
  }
}


package wasi:http@0.2.0 {
  interface types {
    use wasi:io/poll@0.2.6.{pollable};
    use wasi:io/streams@0.2.6.{input-stream, output-stream};

    resource outgoing-request {
      constructor(headers: headers);
      body: func() -> result<outgoing-body>;
      set-method: func(method: method) -> result;
      set-path-with-query: func(path-with-query: option<string>) -> result;
      set-scheme: func(scheme: option<scheme>) -> result;
      set-authority: func(authority: option<string>) -> result;
    }

    resource request-options;

    resource future-incoming-response {
      subscribe: func() -> pollable;
      get: func() -> option<result<result<incoming-response, error-code>>>;
    }

    record DNS-error-payload {
      rcode: option<string>,
      info-code: option<u16>,
    }

    record TLS-alert-received-payload {
      alert-id: option<u8>,
      alert-message: option<string>,
    }

    record field-size-payload {
      field-name: option<string>,
      field-size: option<u32>,
    }

    variant error-code {
      DNS-timeout,
      DNS-error(DNS-error-payload),
      destination-not-found,
      destination-unavailable,
      destination-IP-prohibited,
      destination-IP-unroutable,
      connection-refused,
      connection-terminated,
      connection-timeout,
      connection-read-timeout,
      connection-write-timeout,
      connection-limit-reached,
      TLS-protocol-error,
      TLS-certificate-error,
      TLS-alert-received(TLS-alert-received-payload),
      HTTP-request-denied,
      HTTP-request-length-required,
      HTTP-request-body-size(option<u64>),
      HTTP-request-method-invalid,
      HTTP-request-URI-invalid,
      HTTP-request-URI-too-long,
      HTTP-request-header-section-size(option<u32>),
      HTTP-request-header-size(option<field-size-payload>),
      HTTP-request-trailer-section-size(option<u32>),
      HTTP-request-trailer-size(field-size-payload),
      HTTP-response-incomplete,
      HTTP-response-header-section-size(option<u32>),
      HTTP-response-header-size(field-size-payload),
      HTTP-response-body-size(option<u64>),
      HTTP-response-trailer-section-size(option<u32>),
      HTTP-response-trailer-size(field-size-payload),
      HTTP-response-transfer-coding(option<string>),
      HTTP-response-content-coding(option<string>),
      HTTP-response-timeout,
      HTTP-upgrade-failed,
      HTTP-protocol-error,
      loop-detected,
      configuration-error,
      internal-error(option<string>),
    }

    resource fields {
      from-list: static func(entries: list<tuple<field-key, field-value>>) -> result<fields, header-error>;
      entries: func() -> list<tuple<field-key, field-value>>;
    }

    type headers = fields;

    type field-key = string;

    type field-value = list<u8>;

    resource incoming-response {
      status: func() -> status-code;
      headers: func() -> headers;
      consume: func() -> result<incoming-body>;
    }

    resource incoming-body {
      %stream: func() -> result<input-stream>;
      finish: static func(this: incoming-body) -> future-trailers;
    }

    type status-code = u16;

    resource outgoing-body {
      write: func() -> result<output-stream>;
      finish: static func(this: outgoing-body, trailers: option<trailers>) -> result<_, error-code>;
    }

    variant method {
      get,
      head,
      post,
      put,
      delete,
      connect,
      options,
      trace,
      patch,
      other(string),
    }

    variant scheme {
      HTTP,
      HTTPS,
      other(string),
    }

    resource future-trailers;

    variant header-error {
      invalid-syntax,
      forbidden,
      immutable,
    }

    type trailers = fields;
  }
  interface outgoing-handler {
    use types.{outgoing-request, request-options, future-incoming-response, error-code};

    handle: func(request: outgoing-request, options: option<request-options>) -> result<future-incoming-response, error-code>;
  }
}


package wasi:cli@0.2.6 {
  interface environment {
    get-environment: func() -> list<tuple<string, string>>;

    get-arguments: func() -> list<string>;
  }
  interface exit {
    exit: func(status: result);
  }
  interface stdin {
    use wasi:io/streams@0.2.6.{input-stream};

    get-stdin: func() -> input-stream;
  }
  interface stdout {
    use wasi:io/streams@0.2.6.{output-stream};

    get-stdout: func() -> output-stream;
  }
  interface stderr {
    use wasi:io/streams@0.2.6.{output-stream};

    get-stderr: func() -> output-stream;
  }
  interface terminal-input {
    resource terminal-input;
  }
  interface terminal-output {
    resource terminal-output;
  }
  interface terminal-stdin {
    use terminal-input.{terminal-input};

    get-terminal-stdin: func() -> option<terminal-input>;
  }
  interface terminal-stdout {
    use terminal-output.{terminal-output};

    get-terminal-stdout: func() -> option<terminal-output>;
  }
  interface terminal-stderr {
    use terminal-output.{terminal-output};

    get-terminal-stderr: func() -> option<terminal-output>;
  }
  interface run {
    run: func() -> result;
  }
}


package wasi:filesystem@0.2.6 {
  interface types {
    use wasi:io/streams@0.2.6.{input-stream, output-stream};
    use wasi:clocks/wall-clock@0.2.6.{datetime};

    resource descriptor {
      read-via-stream: func(offset: filesize) -> result<input-stream, error-code>;
      write-via-stream: func(offset: filesize) -> result<output-stream, error-code>;
      append-via-stream: func() -> result<output-stream, error-code>;
      advise: func(offset: filesize, length: filesize, advice: advice) -> result<_, error-code>;
      get-flags: func() -> result<descriptor-flags, error-code>;
      set-size: func(size: filesize) -> result<_, error-code>;
      read: func(length: filesize, offset: filesize) -> result<tuple<list<u8>, bool>, error-code>;
      read-directory: func() -> result<directory-entry-stream, error-code>;
      stat: func() -> result<descriptor-stat, error-code>;
      stat-at: func(path-flags: path-flags, path: string) -> result<descriptor-stat, error-code>;
      open-at: func(path-flags: path-flags, path: string, open-flags: open-flags, %flags: descriptor-flags) -> result<descriptor, error-code>;
      readlink-at: func(path: string) -> result<string, error-code>;
      unlink-file-at: func(path: string) -> result<_, error-code>;
      metadata-hash: func() -> result<metadata-hash-value, error-code>;
      metadata-hash-at: func(path-flags: path-flags, path: string) -> result<metadata-hash-value, error-code>;
    }

    resource directory-entry-stream {
      read-directory-entry: func() -> result<option<directory-entry>, error-code>;
    }

    type filesize = u64;

    enum error-code {
      access,
      would-block,
      already,
      bad-descriptor,
      busy,
      deadlock,
      quota,
      exist,
      file-too-large,
      illegal-byte-sequence,
      in-progress,
      interrupted,
      invalid,
      io,
      is-directory,
      loop,
      too-many-links,
      message-size,
      name-too-long,
      no-device,
      no-entry,
      no-lock,
      insufficient-memory,
      insufficient-space,
      not-directory,
      not-empty,
      not-recoverable,
      unsupported,
      no-tty,
      no-such-device,
      overflow,
      not-permitted,
      pipe,
      read-only,
      invalid-seek,
      text-file-busy,
      cross-device,
    }

    enum advice {
      normal,
      sequential,
      random,
      will-need,
      dont-need,
      no-reuse,
    }

    flags descriptor-flags {
      read,
      write,
      file-integrity-sync,
      data-integrity-sync,
      requested-write-sync,
      mutate-directory,
    }

    enum descriptor-type {
      unknown,
      block-device,
      character-device,
      directory,
      fifo,
      symbolic-link,
      regular-file,
      socket,
    }

    type link-count = u64;

    record descriptor-stat {
      %type: descriptor-type,
      link-count: link-count,
      size: filesize,
      data-access-timestamp: option<datetime>,
      data-modification-timestamp: option<datetime>,
      status-change-timestamp: option<datetime>,
    }

    flags path-flags {
      symlink-follow,
    }

    flags open-flags {
      create,
      directory,
      exclusive,
      truncate,
    }

    record metadata-hash-value {
      lower: u64,
      upper: u64,
    }

    record directory-entry {
      %type: descriptor-type,
      name: string,
    }
  }
  interface preopens {
    use types.{descriptor};

    get-directories: func() -> list<tuple<descriptor, string>>;
  }
}


package wasi:random@0.2.6 {
  interface random {
    get-random-bytes: func(len: u64) -> list<u8>;
  }
}
```
</details>

To run `console.wasm`, tell Wasmtime to enable the HTTP interface:

```bash
wasmtime run -S http dist/console.wasm
```

## console-http-request-rx demo

Shows how to use Reactive Extensions for .NET to make several HTTP requests while running in a WASI environment.

```bash
cd console-http-request-rx
dotnet build
```

To run `console.wasm`, tell Wasmtime to enable the HTTP interface:

```bash
wasmtime run -S http dist/console.wasm
```

## wasi-sockets demo

Shows how to make an HTTP request using the WASI sockets interfaces. The demo resolves `example.com` with `wasi:sockets/ip-name-lookup`, opens a TCP connection with `wasi:sockets/tcp`, and sends a raw HTTP/1.1 request.

```bash
cd wasi-sockets
dotnet build
```

To run `wasi-sockets.wasm`, use Wasmtime's capability flags to allow network access and DNS lookups:

```bash
wasmtime run -S inherit-network=y -S allow-ip-name-lookup=y dist/wasi-sockets.wasm
```

## Ais.Net.Receiver.Host.Wasi demo

This demo showcases how to take an existing, mature .NET Application, and providing an alternative, custom WASI based implementation of the TCP connectivity subsystem, so the application can run as a WASM app with working TCP connectivity. 

We create `WasiSocketNmeaStreamReader`, a WASI-based implementation of `INmeaStreamReader` that closely mimics the .NET based `TcpClientNmeaStreamReader` from the [Ais.Net.Receiver](https://github.com/ais-dotnet/Ais.Net.Receiver) library. It uses the WASI sockets API to connect to the Norwegian Coastal Administration's TCP endpoint to receive maritime vessel tracking data, and processes raw AIS AIVDM/AIVDO sentences (standardized maritime vessel tracking messages).

Technical Benefits:

- Allows AIS data (GPS for Marine Vessels) processing in WebAssembly environments
- Demonstrates how network-dependent .NET libraries can be adapted for WASI
- Shows practical use of the WASI sockets API with real-world data sources
- The data stream covers vessel movements approximately 40-60 nautical miles from the Norwegian coastline, collected from over 50 coastal base stations.

The Data ingested by the AIS.Net.Receiver is licensed under the [Norwegian license for public data (NLOD)](https://data.norge.no/nlod/en/2.0)

```bash
cd Ais.Net.Receiver.Host.Wasi
dotnet build
```

To run `Ais.Net.Receiver.Host.Wasi.wasm`, use Wasmtime's capability flags to allow network access:

```bash
wasmtime run -S inherit-network=y dist/Ais.Net.Receiver.Host.Wasi.wasm
```

The demo connects to `153.44.253.27:5631` by default and prints one line for each decoded message:

```text
[2026-12-01 20:08:32.272] [Info] Connection established
[2026-12-01 20:08:32.311] [Info] Type 1  MMSI=265547250 Pos=(57.66035, 11.83298) SOG=13.9 COG=40.4
[2026-12-01 20:08:32.469] [Info] Type 18 MMSI=338087471 Pos=(40.68454, -74.07213) SOG=0.1 COG=79.6
[2026-12-01 20:08:32.831] [Info] Type 5  MMSI=351759000 Name=EVER DIADEM ShipType=CargoAll
```

When it has received a vessel's position, name and ship type, it also prints a `Vessel update` line that combines them. The receiver runs until you stop it (Ctrl+C). If the connection fails or closes, it keeps trying to reconnect, waiting up to 10 seconds between attempts. Each connection attempt times out after 10 seconds.

To use another NMEA source, pass a host and port after the module. The host can be an IPv4 address or a host name. A host name needs DNS access, so add `-S allow-ip-name-lookup=y`:

```bash
wasmtime run -S inherit-network=y -S allow-ip-name-lookup=y dist/Ais.Net.Receiver.Host.Wasi.wasm localhost 15631
```

If your network blocks the public feed, replay the recorded sample instead. In a second terminal, from the repository root, run:

```bash
perl scripts/nmea-replay.pl scripts/testdata/sample.nm4 15631
```

To see the raw decoded messages, and details of any line that could not be decoded, set the log level:

```bash
wasmtime run -S inherit-network=y --env AIS_LOG_LEVEL=Debug dist/Ais.Net.Receiver.Host.Wasi.wasm
```

### Run on a Raspberry Pi

Copy the output to your Pi:

```bash
scp dist/Ais.Net.Receiver.Host.Wasi.wasm pi@pi:~/
```

SSH into your Pi, and install Wasmtime:

```bash
curl https://wasmtime.dev/install.sh -sSf | bash
```

Run the WASM module:

```bash
wasmtime run -S inherit-network=y Ais.Net.Receiver.Host.Wasi.wasm
```

## Testing the samples

[`scripts/smoke-test.sh`](scripts/smoke-test.sh) builds each sample, runs it with Wasmtime and checks its output. Run it from the repository root, in the dev container:

```bash
scripts/smoke-test.sh                            # all samples
scripts/smoke-test.sh hello-world wasi-sockets   # selected samples
SKIP_BUILD=1 scripts/smoke-test.sh               # use the existing build outputs
```

The AIS test replays [`scripts/testdata/sample.nm4`](scripts/testdata/sample.nm4) from a local server, so it does not need the public feed. `console-http-request`, `console-http-request-rx` and `wasi-sockets` need internet access. Each sample's log is written to `artifacts/smoke-test/`.

## Building with ZeroFailed

[`build.ps1`](build.ps1) runs the whole build with [ZeroFailed](https://github.com/zerofailed/ZeroFailed) and its [.NET extension](https://github.com/zerofailed/ZeroFailed.Build.DotNet). Run it in the dev container:

```bash
pwsh ./build.ps1                          # Debug build
pwsh ./build.ps1 -Configuration Release
```

It does the following, as configured in [`.zf/config.ps1`](.zf/config.ps1):

1. Works out the version with GitVersion (see [`GitVersion.yml`](GitVersion.yml)).
2. Downloads wasi-sdk, then builds [`componentize-dotnet-demo.slnx`](componentize-dotnet-demo.slnx).
3. Runs `scripts/smoke-test.sh` against the build outputs. To skip this step, for example outside the dev container, set `ZF_BUILD_SKIP_SMOKE_TESTS=true`.
4. Copies each sample's `.wasm` component to `_packages/wasm/`, named after its sample folder.

[`.zf/extensions.lock.json`](.zf/extensions.lock.json) records the exact version of each ZeroFailed extension. To move to newer extensions, delete `.zf/extensions/`, run the build, and commit the updated lock file.

The [build workflow](.github/workflows/build.yml) builds the dev container and runs `build.ps1 -Configuration Release` in it on every push to `main` and on every pull request. It uploads the `.wasm` components and the smoke test logs as build artifacts.

## Upgrading from the .NET 10 preview versions of these samples

The samples were first written for .NET 10 Preview 2 and componentize-dotnet 0.7. If you have code based on those versions, these are the changes needed for the current toolchain:

- **Generated WIT bindings.** wit-bindgen now uses PascalCase namespaces and adds a direction suffix to the generated types:
  - `ProxyWorld.wit.imports...` is now `ProxyWorld.wit.Imports...`, and `wit.exports` is now `wit.Exports`.
  - Interfaces have an `Imports` or `Exports` suffix. For example, `IStreams` is now `IStreamsImports`, and `IIncomingHandler` is now `IIncomingHandlerExports`.
  - The class that implements an export is named after that interface. For example, `IncomingHandlerImpl` is now `IncomingHandlerExportsImpl`.
  - Free functions are static methods on the interface. For example, `TcpCreateSocketInterop.CreateTcpSocket(...)` is now `ITcpCreateSocketImports.CreateTcpSocket(...)`.
- **Resource ownership.** Wasmtime enforces the component model's resource ownership rules. Drop a child resource, such as the `output-stream` from `outgoing-body.write()`, before you finish its parent. Otherwise the call traps with `resource has children`.
- **DNS in wasi-sockets.** Wasmtime blocks `ip-name-lookup` unless you pass `-S allow-ip-name-lookup=y`.
- **Ais.Net.Receiver 1.x.** `INmeaStreamReader.ReadLineAsync` returns `ValueTask<ReadOnlyMemory<byte>?>` (raw bytes) instead of `Task<string?>`, and `NetworkStreamNmeaReceiver` and `ReceiverHost` require a `TimeProvider`. For a live feed, the receiver now reconnects until it is stopped: `retryAttemptLimit` caps the wait between attempts, not the number of attempts.
- **Project files.** You don't need `MSBuildEnableWorkloadResolver` or a `PackageReference Update="Microsoft.DotNet.ILCompiler.LLVM"`. Reference the runtime-specific compiler package, `runtime.$(NETCoreSdkPortableRuntimeIdentifier).Microsoft.DotNet.ILCompiler.LLVM`, and pin both compiler packages to the same version. `Directory.Packages.props` does this with `CentralPackageTransitivePinningEnabled`.
