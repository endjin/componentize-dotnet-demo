# .NET 11 SDK on Ubuntu, plus the WebAssembly component tooling the samples use.
FROM mcr.microsoft.com/devcontainers/dotnet:11.0

ARG WASMTIME_VERSION=51.0.0
ARG WASM_TOOLS_VERSION=1.263.0
ARG WAC_VERSION=0.12.0

# The NativeAOT-LLVM compiler (Microsoft.DotNet.ILCompiler.LLVM) links with the
# system linker toolchain, so make sure the native build prerequisites are present.
RUN apt-get update \
    && export DEBIAN_FRONTEND=noninteractive \
    && apt-get install -y --no-install-recommends clang lld xz-utils ca-certificates curl \
    && rm -rf /var/lib/apt/lists/*

RUN set -eux; \
    case "$(uname -m)" in \
      x86_64)  ARCH=x86_64 ;; \
      aarch64) ARCH=aarch64 ;; \
      *) echo "Unsupported architecture: $(uname -m)"; exit 1 ;; \
    esac; \
    tmp="$(mktemp -d)"; cd "$tmp"; \
    # Wasmtime runtime
    curl -fsSL "https://github.com/bytecodealliance/wasmtime/releases/download/v${WASMTIME_VERSION}/wasmtime-v${WASMTIME_VERSION}-${ARCH}-linux.tar.xz" | tar -xJ; \
    install -m 0755 "wasmtime-v${WASMTIME_VERSION}-${ARCH}-linux/wasmtime" /usr/local/bin/wasmtime; \
    # wasm-tools (inspect components, e.g. `wasm-tools component wit`)
    curl -fsSL "https://github.com/bytecodealliance/wasm-tools/releases/download/v${WASM_TOOLS_VERSION}/wasm-tools-${WASM_TOOLS_VERSION}-${ARCH}-linux.tar.gz" | tar -xz; \
    install -m 0755 "wasm-tools-${WASM_TOOLS_VERSION}-${ARCH}-linux/wasm-tools" /usr/local/bin/wasm-tools; \
    # WebAssembly Compositions (wac)
    curl -fsSL -o wac "https://github.com/bytecodealliance/wac/releases/download/v${WAC_VERSION}/wac-cli-${ARCH}-unknown-linux-musl"; \
    install -m 0755 wac /usr/local/bin/wac; \
    cd /; rm -rf "$tmp"; \
    wasmtime --version; wasm-tools --version; wac --version
