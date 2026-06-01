# stk_bridge — native synth host (Phase D5.5)

Pure-C++17 port of the locked D5.1 Karplus-Strong string and D5.2
banded-waveguide bar/membrane kernels. Built as a shared library
named `stk_bridge.{dll,so,dylib}` and exporting the two C-ABI
entrypoints that `SharedLibrary.Intelligence.Bse.Native.V1.StkNativeBridge`
P/Invokes into.

## Contract (locked in D5.3)

```c
int stk_bridge_plucked_synth(
    const char*    instrumentTag,
    double         f0,
    double         durSec,
    int            sampleRateHz,
    double         decayPerSample,
    long long      seed,
    unsigned char* outPcm,
    int            outCap,
    int*           outLenBytes);

int stk_bridge_banded_synth(
    const char*    instrumentTag,
    double         f0,
    double         durSec,
    int            sampleRateHz,
    long long      seed,
    unsigned char* outPcm,
    int            outCap,
    int*           outLenBytes);
```

PCM is 16-bit signed little-endian mono. `outLenBytes` is set to
`round(sampleRateHz * durSec) * 2` on success.

## Why a pure port (and not stock STK/JUCE)?

D5.3 froze a byte-tolerance band of **MaxAbsDeltaInt16 ≤ 8**
(≈ −75 dBFS, sub-perceptual). Stock STK uses different PRNG seeding
and convolution kernels; reaching that tolerance against the C#
reference would be impossible without re-implementing the math.
This file ports the **exact** SplitMix64 + xorshift64* + delay-line
math from the C# kernels, so the resulting PCM matches bit-for-bit
on any platform with IEEE-754 default rounding (x64 / arm64).

JUCE stays an **optional realtime monitor** under
`-DBCP_STK_BRIDGE_WITH_JUCE=ON` — a Live engineer convenience, not
part of the production critical path.

## Build (no JUCE)

### Windows
```powershell
cd infra/native/stk_bridge
cmake -B build -G "Visual Studio 17 2022" -A x64
cmake --build build --config Release
# build/Release/stk_bridge.dll
```

### Linux / macOS
```bash
cd infra/native/stk_bridge
cmake -B build -DCMAKE_BUILD_TYPE=Release
cmake --build build -j
# build/libstk_bridge.{so,dylib}
```

## Build with JUCE realtime monitor (Live only)

```bash
cmake -B build -DBCP_STK_BRIDGE_WITH_JUCE=ON \
                -Djuce_DIR=/path/to/juce/cmake/lib/cmake/juce
cmake --build build -j
```

## Wiring into the .NET test suite

Copy the produced `stk_bridge.dll` (Windows) / `libstk_bridge.so`
(Linux) onto a directory on `PATH` / `LD_LIBRARY_PATH`, then:

```powershell
$env:RUN_REAL_STK = '1'
$env:RUN_PHASE_D_STK_E2E = '1'
dotnet test tests/IntegrationTests/IntegrationTests.csproj `
  --filter "FullyQualifiedName~PhaseDStkBridgeLiveTests"
```

When the artifact is present, `PhaseDStkBridgeLiveTests` will
flip from honest-skip to live-validation, comparing the native
output to the C# reference against the locked tolerance band
(`PcmTolerance.IsWithin(maxAbs:8, maxMean:1.0, maxMismatch:0.05)`).

## Determinism / Reproducibility

| Axis              | Value                              |
|-------------------|------------------------------------|
| C++ standard      | C++17 (no exceptions used)         |
| FP model          | IEEE-754, default rounding         |
| PRNG              | SplitMix64 seed + xorshift64* step |
| PCM encoding      | int16 LE, mono                     |
| Tolerance vs C#   | MaxAbsDeltaInt16 ≤ 8               |

## Why is the deterministic gate file-content based?

The deterministic gate `PhaseDJuceHostLockGate` runs without a
C++ toolchain present. It pins:

- file presence (CMakeLists, header, sources, README),
- ABI symbol names in the header,
- magic constants in `stk_bridge.cpp` matching the C# kernels,
- CMake target / option names,
- that the native lib is still absent from runtime probe
  (mirroring D5.3-G10's "flip witness" pattern).

The actual end-to-end byte-tolerance validation lives in the
Live suite gated by `RUN_REAL_STK=1`.
