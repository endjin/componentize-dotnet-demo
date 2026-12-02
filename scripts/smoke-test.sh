#!/usr/bin/env bash
# Builds each sample, runs it with Wasmtime, and checks its output.
#
# Usage: scripts/smoke-test.sh [sample...]
#   With no arguments, tests every sample. Sample names are the folder names, e.g.
#   scripts/smoke-test.sh hello-world wasi-sockets
#
# Environment:
#   SKIP_BUILD=1   run the existing build outputs without rebuilding
#   CONFIGURATION  build configuration (default Debug)
#   HTTP_PORT      port for the wasi-http-server test (default 3000)
#   AIS_PORT       port for the local AIS replay (default 15631)
#
# console-http-request, console-http-request-rx and wasi-sockets need internet access.
# Logs for each sample are written to artifacts/smoke-test/<sample>.log.

set -uo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
LOGS="$ROOT/artifacts/smoke-test"
HTTP_PORT="${HTTP_PORT:-3000}"
AIS_PORT="${AIS_PORT:-15631}"
CONFIGURATION="${CONFIGURATION:-Debug}"

ALL_SAMPLES=(hello-world console-http-request console-http-request-rx wasi-sockets wasi-http-server Ais.Net.Receiver.Host.Wasi)
SAMPLES=("${@:-${ALL_SAMPLES[@]}}")

mkdir -p "$LOGS"
declare -A RESULTS
FAILED=0

# expect <log> <pattern>...: each extended regex must match at least one line of the log.
expect() {
    local log="$1"; shift
    local pattern
    for pattern in "$@"; do
        if ! grep -Eq -- "$pattern" "$log"; then
            echo "    missing expected output: $pattern"
            return 1
        fi
    done
}

build() {
    [[ "${SKIP_BUILD:-}" == "1" ]] && return 0
    echo "    dotnet build"
    (cd "$ROOT/$1" && dotnet build -nologo -v quiet -c "$CONFIGURATION") >> "$2" 2>&1
}

test_hello-world() {
    timeout 30 wasmtime run bin/$CONFIGURATION/net10.0/wasi-wasm/publish/hello.wasm >> "$1" 2>&1 &&
        expect "$1" '^Hello, World!$'
}

test_console-http-request() {
    timeout 60 wasmtime run -S http dist/console.wasm >> "$1" 2>&1 &&
        expect "$1" '^4[0-2]$'
}

test_console-http-request-rx() {
    timeout 60 wasmtime run -S http dist/console.wasm >> "$1" 2>&1 &&
        expect "$1" '^(Received: 4[01]|The Answer .* is 42)$' '^Completed fetching random numbers$'
}

test_wasi-sockets() {
    timeout 60 wasmtime run -S inherit-network=y -S allow-ip-name-lookup=y dist/wasi-sockets.wasm >> "$1" 2>&1 &&
        expect "$1" '^Resolved example\.com to ' '^HTTP/1\.1 200'
}

test_wasi-http-server() {
    local log="$1" response="" status=1
    wasmtime serve -S cli bin/$CONFIGURATION/net10.0/wasi-wasm/publish/wasi-http-server.wasm --addr "127.0.0.1:$HTTP_PORT" > "$log.server" 2>&1 &
    local server=$!

    # Bound each request too: a server that accepts the connection but never responds must not hang the test.
    for _ in $(seq 1 60); do
        if response="$(curl -fsS --connect-timeout 2 --max-time 10 "http://127.0.0.1:$HTTP_PORT/" 2>/dev/null)"; then
            echo "curl: $response" >> "$log"
            [[ "$response" == "Hello, World!" ]] && status=0
            break
        fi
        sleep 0.5
    done

    sleep 0.5 # let any trap after the response reach the log
    kill "$server" 2>/dev/null
    wait "$server" 2>/dev/null
    cat "$log.server" >> "$log"

    # A trap such as "resource has children" is logged after the response has been sent.
    [[ $status -eq 0 ]] && ! grep -qi "error" "$log.server" || { echo "    no 'Hello, World!' response, or the server logged an error"; return 1; }
}

test_Ais.Net.Receiver.Host.Wasi() {
    local log="$1"
    # Replay the recording once, then close the connection.
    perl "$ROOT/scripts/nmea-replay.pl" "$ROOT/scripts/testdata/sample.nm4" "$AIS_PORT" --once --interval 0.05 &
    local replay=$!
    sleep 1

    # "localhost" checks the DNS lookup path as well as the TCP connection. The receiver never exits
    # on its own (it keeps reconnecting), so stop it after the replay has finished.
    timeout 8 wasmtime run -S inherit-network=y -S allow-ip-name-lookup=y \
        dist/Ais.Net.Receiver.Host.Wasi.wasm localhost "$AIS_PORT" >> "$log" 2>&1
    local status=$?

    kill "$replay" 2>/dev/null
    wait "$replay" 2>/dev/null

    [[ $status -eq 124 ]] || { echo "    exited early with code $status"; return 1; }

    expect "$log" \
        'Connection established' \
        'The AIS source closed the connection' \
        'Type 1  MMSI=265547250 Pos=\(57\.66035, 11\.83298\)' \
        'Type 5  MMSI=[0-9]+ Name=' \
        'Type 18 MMSI=' \
        'Type 19 MMSI=' \
        'Type 24 MMSI=' \
        'Type 27 MMSI=' &&
        ! grep -E 'Could not decode' "$log"
}

for sample in "${SAMPLES[@]}"; do
    if ! declare -F "test_$sample" > /dev/null; then
        echo "Unknown sample: $sample (expected one of: ${ALL_SAMPLES[*]})"
        exit 2
    fi

    log="$LOGS/$sample.log"
    : > "$log"
    echo "==> $sample"

    if build "$sample" "$log" && (cd "$ROOT/$sample" && "test_$sample" "$log"); then
        RESULTS[$sample]="PASS"
    else
        RESULTS[$sample]="FAIL"
        FAILED=$((FAILED + 1))
        echo "    --- last lines of $log ---"
        tail -n 20 "$log" | sed 's/^/    /'
    fi
done

echo
echo "Summary"
for sample in "${SAMPLES[@]}"; do
    printf '  %-28s %s\n' "$sample" "${RESULTS[$sample]}"
done

exit "$FAILED"
