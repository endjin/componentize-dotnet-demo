<#
Builds the componentize-dotnet samples with the 'ZeroFailed.Build.DotNet' extension, then runs
scripts/smoke-test.sh, which runs each WebAssembly component with Wasmtime and checks its output.

Run it in the dev container: the smoke tests need Linux, bash, perl, curl and wasmtime.
#>

$zerofailedExtensions = @(
    @{
        Name = "ZeroFailed.Build.DotNet"
        GitRepository = "https://github.com/zerofailed/ZeroFailed.Build.DotNet"
        GitRef = "main"
    }
)

# Load the tasks and process
. ZeroFailed.tasks -ZfPath $here/.zf

#
# Build process control options
#
$SkipInit = $false
$SkipVersion = $false
$SkipBuild = $false
$CleanBuild = $Clean
$SkipTest = $false
$SkipAnalysis = $true       # No SBOM (Covenant) for these samples
$SkipPackage = $false

$SolutionToBuild = (Resolve-Path (Join-Path $here "componentize-dotnet-demo.slnx")).Path

# There are no .NET test projects: the samples are tested by running them (see RunSmokeTests).
$SkipDotNetTests = $true
$SkipTestReport = $true

# The samples are WebAssembly components, not NuGet packages (see PackageWasmComponents).
$SkipNuGetPackages = $true
$SkipNuspecPackages = $true

# Set ZF_BUILD_SKIP_SMOKE_TESTS=true to build without running the samples, e.g. outside the dev container.
$SkipSmokeTests = [bool]::Parse(($env:ZF_BUILD_SKIP_SMOKE_TESTS ?? "false"))

# Customise the build process
task . FullBuild

#
# Build Process Extensibility Points
#

# GitVersion.Tool targets an older .NET runtime than the dev container has (.NET 11 only), so let it
# roll forward to the latest major version while versioning runs.
task PreVersion {
    $script:previousRollForward = $env:DOTNET_ROLL_FORWARD
    $env:DOTNET_ROLL_FORWARD = "Major"
}
task PostVersion {
    $env:DOTNET_ROLL_FORWARD = $script:previousRollForward
}

task PreBuild InstallWasiSdk

# Synopsis: Download wasi-sdk once, before the solution build
# componentize-dotnet downloads wasi-sdk to ~/.wasi-sdk the first time a project builds. When the
# solution builds its projects in parallel, they all download and extract it into the same folder
# at once, and the build fails. So run that step for one project first.
task InstallWasiSdk {
    exec {
        dotnet msbuild (Join-Path $here "hello-world/hello.csproj") -restore -target:ObtainWasiSdk -nologo -verbosity:$LogLevel
    }
}

task PostTest RunSmokeTests

# Synopsis: Run each sample with Wasmtime and check its output
task RunSmokeTests -If { !$SkipSmokeTests } {
    $missing = @("bash", "perl", "curl", "wasmtime") | Where-Object { !(Get-Command $_ -ErrorAction Ignore) }
    if ($missing) {
        throw "The smoke tests need $($missing -join ', '). Run the build in the dev container, or set ZF_BUILD_SKIP_SMOKE_TESTS=true."
    }

    # The solution has already been built, so the script only runs and checks the samples.
    $env:SKIP_BUILD = "1"
    $env:CONFIGURATION = $Configuration
    try {
        exec { bash (Join-Path $here "scripts/smoke-test.sh") }
    }
    finally {
        Remove-Item env:SKIP_BUILD, env:CONFIGURATION -ErrorAction Ignore
    }
}

task PostPackage PackageWasmComponents

# Synopsis: Copy each sample's WebAssembly component to the packages folder
task PackageWasmComponents {
    $components = @(
        "hello-world/bin/$Configuration/net10.0/wasi-wasm/publish/hello.wasm"
        "wasi-http-server/bin/$Configuration/net10.0/wasi-wasm/publish/wasi-http-server.wasm"
        "console-http-request/dist/console.wasm"
        "console-http-request-rx/dist/console.wasm"
        "wasi-sockets/dist/wasi-sockets.wasm"
        "Ais.Net.Receiver.Host.Wasi/dist/Ais.Net.Receiver.Host.Wasi.wasm"
    )

    # ZeroFailed may have made PackagesDir absolute already, so resolve it rather than join it.
    $destination = Join-Path ([IO.Path]::GetFullPath($PackagesDir, $here)) "wasm"
    New-Item -ItemType Directory -Path $destination -Force | Out-Null

    foreach ($component in $components) {
        $source = Join-Path $here $component
        if (!(Test-Path $source)) {
            throw "WebAssembly component not found: $component"
        }

        # Name each copy after its sample folder: two samples produce 'console.wasm'.
        $sample = ($component -split '/')[0]
        Copy-Item $source (Join-Path $destination "$sample.wasm")
        Write-Build Green "Packaged $sample.wasm"
    }
}
