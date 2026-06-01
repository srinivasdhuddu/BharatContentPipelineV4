// Bharat Cinema OS - Phase D5.5 - stk_bridge native shared library
// implementation.
//
// Pure C++17 port of the locked D5.1 KarplusStrongStringKernel and
// D5.2 BandedWaveguideBarKernel C# kernels. Identical SplitMix64
// seed mix, identical xorshift64* noise generator, identical
// delay-line averaging-filter loop, identical 16-bit signed LE
// PCM serialisation. Built as `stk_bridge.{dll,so,dylib}` exposing
// the locked C ABI declared in <stk_bridge.h>.
//
// Byte-tolerance contract (locked in D5.3 architecture plan):
//   - MaxAbsDeltaInt16   <= 8         (~ -75 dBFS, sub-perceptual)
//   - MeanAbsDeltaDouble <= 1.0
//   - MismatchRatio      <= 0.05
//
// In practice this pure C++ port should produce BIT-IDENTICAL
// bytes against the C# kernel when the host platform's IEEE-754
// double arithmetic matches (true on x64 + arm64 with default
// rounding). The tolerance band exists only to absorb platforms
// where extended-precision intermediates would otherwise leak
// in (e.g. legacy x87).
//
// JUCE-host wrapping is optional and lives in juce_host.cpp,
// gated behind CMake option BCP_STK_BRIDGE_WITH_JUCE. The core
// library here has NO JUCE / NO STK dependency — it can build on
// any C++17 toolchain.

#include "stk_bridge.h"

#include <cmath>
#include <cstdint>
#include <cstring>
#include <string>
#include <unordered_map>
#include <vector>

namespace bcp::stk_bridge {

// ─── error codes ────────────────────────────────────────────────
constexpr int OK                          = 0;
constexpr int ERR_INSTRUMENT_TAG_NULL     = 1;
constexpr int ERR_INSTRUMENT_TAG_EMPTY    = 2;
constexpr int ERR_FUNDAMENTAL_NON_POS     = 3;
constexpr int ERR_DURATION_NON_POS        = 4;
constexpr int ERR_SAMPLE_RATE_NON_POS     = 5;
constexpr int ERR_DECAY_OUT_OF_RANGE      = 6;
constexpr int ERR_OUT_BUFFER_NULL         = 7;
constexpr int ERR_OUT_LEN_PTR_NULL        = 8;
constexpr int ERR_OUT_BUFFER_TOO_SMALL    = 9;
constexpr int ERR_UNKNOWN_INSTRUMENT      = 10;
constexpr int ERR_DELAY_LINE_TOO_SHORT    = 11;
constexpr int ERR_MODE_ABOVE_NYQUIST      = 12;

// ─── deterministic PRNG (identical to C#) ───────────────────────
static inline uint64_t splitmix(uint64_t x) noexcept {
    x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9ULL;
    x = (x ^ (x >> 27)) * 0x94D049BB133111EBULL;
    return x ^ (x >> 31);
}

// Bit-pun double to int64 (used inside the seed mix).
static inline int64_t double_to_int64_bits(double d) noexcept {
    int64_t out;
    std::memcpy(&out, &d, sizeof(out));
    return out;
}

// Plucked (D5.1) seed mix: same five-axis fold as C#.
static inline uint64_t seed_mix_plucked(
    int64_t seed, const char* tag, int sr, double f0, double decay) noexcept {
    uint64_t x = static_cast<uint64_t>(seed);
    x ^= 0x9E3779B97F4A7C15ULL;
    x = splitmix(x);
    for (const char* p = tag; *p; ++p)
        x = splitmix(x ^ static_cast<uint64_t>(static_cast<unsigned char>(*p)));
    x = splitmix(x ^ static_cast<uint64_t>(sr));
    x = splitmix(x ^ static_cast<uint64_t>(double_to_int64_bits(f0)));
    x = splitmix(x ^ static_cast<uint64_t>(double_to_int64_bits(decay)));
    if (x == 0ULL) x = 0xDEADBEEFCAFEF00DULL;
    return x;
}

// Banded (D5.2) per-mode seed mix.
static inline uint64_t seed_mix_banded(
    int64_t seed, const char* tag, int sr, double f0, int modeIdx) noexcept {
    uint64_t x = static_cast<uint64_t>(seed);
    x ^= 0x9E3779B97F4A7C15ULL;
    x = splitmix(x);
    for (const char* p = tag; *p; ++p)
        x = splitmix(x ^ static_cast<uint64_t>(static_cast<unsigned char>(*p)));
    x = splitmix(x ^ static_cast<uint64_t>(sr));
    x = splitmix(x ^ static_cast<uint64_t>(double_to_int64_bits(f0)));
    x = splitmix(x ^ static_cast<uint64_t>(modeIdx + 1));
    if (x == 0ULL) x = 0xDEADBEEFCAFEF00DULL;
    return x;
}

// xorshift64* one step → noise in [-1, +1).
static inline double next_noise(uint64_t& state) noexcept {
    state ^= state << 13;
    state ^= state >> 7;
    state ^= state << 17;
    double u = static_cast<double>(state >> 11) * (1.0 / 9007199254740992.0);
    return u * 2.0 - 1.0;
}

// ─── int16 LE serialisation (portable) ──────────────────────────
static inline void write_i16_le(unsigned char* dst, int16_t s) noexcept {
    dst[0] = static_cast<unsigned char>(static_cast<uint16_t>(s) & 0xFFu);
    dst[1] = static_cast<unsigned char>((static_cast<uint16_t>(s) >> 8) & 0xFFu);
}

static inline int16_t clamp_to_i16(double y) noexcept {
    double c = y > 1.0 ? 1.0 : (y < -1.0 ? -1.0 : y);
    double r = std::round(c * 32767.0);
    if (r >  32767.0) r =  32767.0;
    if (r < -32768.0) r = -32768.0;
    return static_cast<int16_t>(r);
}

// ─── banded modal preset bank ───────────────────────────────────
struct Mode { double ratio, gain, decay; };

static const std::unordered_map<std::string, std::vector<Mode>>& banded_presets() {
    static const std::unordered_map<std::string, std::vector<Mode>> P = {
        {"tabla", {
            {1.00, 1.00, 0.9985},
            {2.00, 0.85, 0.9978},
            {3.00, 0.70, 0.9970},
            {4.00, 0.55, 0.9960},
            {5.00, 0.40, 0.9950},
        }},
        {"mridangam", {
            {1.00, 1.00, 0.9982},
            {2.01, 0.80, 0.9975},
            {3.02, 0.65, 0.9965},
            {4.03, 0.50, 0.9955},
            {5.04, 0.35, 0.9945},
        }},
    };
    return P;
}

} // namespace bcp::stk_bridge

// ─── C ABI: plucked ────────────────────────────────────────────
extern "C" STK_BRIDGE_API int stk_bridge_plucked_synth(
    const char*    instrumentTag,
    double         f0,
    double         durSec,
    int            sampleRateHz,
    double         decayPerSample,
    long long      seed,
    unsigned char* outPcm,
    int            outCap,
    int*           outLenBytes)
{
    using namespace bcp::stk_bridge;
    if (!instrumentTag)       return ERR_INSTRUMENT_TAG_NULL;
    if (*instrumentTag == 0)  return ERR_INSTRUMENT_TAG_EMPTY;
    if (!(f0 > 0.0))          return ERR_FUNDAMENTAL_NON_POS;
    if (!(durSec > 0.0))      return ERR_DURATION_NON_POS;
    if (sampleRateHz <= 0)    return ERR_SAMPLE_RATE_NON_POS;
    if (!(decayPerSample > 0.0 && decayPerSample <= 1.0))
                              return ERR_DECAY_OUT_OF_RANGE;
    if (!outPcm)              return ERR_OUT_BUFFER_NULL;
    if (!outLenBytes)         return ERR_OUT_LEN_PTR_NULL;

    int sampleCount = static_cast<int>(std::round(sampleRateHz * durSec));
    int needed = sampleCount * 2;
    if (outCap < needed) return ERR_OUT_BUFFER_TOO_SMALL;

    int L = static_cast<int>(std::round(static_cast<double>(sampleRateHz) / f0));
    if (L < 2) return ERR_DELAY_LINE_TOO_SHORT;

    std::vector<double> delay(static_cast<size_t>(L));
    uint64_t state = seed_mix_plucked(seed, instrumentTag, sampleRateHz, f0, decayPerSample);
    for (int i = 0; i < L; ++i) delay[i] = next_noise(state);

    int idx = 0;
    for (int n = 0; n < sampleCount; ++n) {
        int i0 = ((n - L)     % L + L) % L;
        int i1 = ((n - L - 1) % L + L) % L;
        double y = (delay[i0] + delay[i1]) * 0.5 * decayPerSample;
        delay[n % L] = y;
        write_i16_le(outPcm + idx, clamp_to_i16(y));
        idx += 2;
    }
    *outLenBytes = needed;
    return OK;
}

// ─── C ABI: banded ─────────────────────────────────────────────
extern "C" STK_BRIDGE_API int stk_bridge_banded_synth(
    const char*    instrumentTag,
    double         f0,
    double         durSec,
    int            sampleRateHz,
    long long      seed,
    unsigned char* outPcm,
    int            outCap,
    int*           outLenBytes)
{
    using namespace bcp::stk_bridge;
    if (!instrumentTag)       return ERR_INSTRUMENT_TAG_NULL;
    if (*instrumentTag == 0)  return ERR_INSTRUMENT_TAG_EMPTY;
    if (!(f0 > 0.0))          return ERR_FUNDAMENTAL_NON_POS;
    if (!(durSec > 0.0))      return ERR_DURATION_NON_POS;
    if (sampleRateHz <= 0)    return ERR_SAMPLE_RATE_NON_POS;
    if (!outPcm)              return ERR_OUT_BUFFER_NULL;
    if (!outLenBytes)         return ERR_OUT_LEN_PTR_NULL;

    const auto& P = banded_presets();
    auto it = P.find(std::string(instrumentTag));
    if (it == P.end()) return ERR_UNKNOWN_INSTRUMENT;
    const auto& modes = it->second;
    int K = static_cast<int>(modes.size());

    int sampleCount = static_cast<int>(std::round(sampleRateHz * durSec));
    int needed = sampleCount * 2;
    if (outCap < needed) return ERR_OUT_BUFFER_TOO_SMALL;

    std::vector<std::vector<double>> delays(static_cast<size_t>(K));
    std::vector<int> Ls(static_cast<size_t>(K));
    double gainSum = 0.0;

    for (int k = 0; k < K; ++k) {
        double f_k = f0 * modes[k].ratio;
        if (f_k * 2.0 > sampleRateHz) return ERR_MODE_ABOVE_NYQUIST;
        int L_k = static_cast<int>(std::round(static_cast<double>(sampleRateHz) / f_k));
        if (L_k < 2) return ERR_DELAY_LINE_TOO_SHORT;
        Ls[k] = L_k;
        delays[k].resize(static_cast<size_t>(L_k));
        uint64_t state = seed_mix_banded(seed, instrumentTag, sampleRateHz, f0, k);
        for (int i = 0; i < L_k; ++i) delays[k][i] = next_noise(state);
        gainSum += modes[k].gain;
    }
    double invGainSum = 1.0 / gainSum;

    int idx = 0;
    for (int n = 0; n < sampleCount; ++n) {
        double yTotal = 0.0;
        for (int k = 0; k < K; ++k) {
            int L  = Ls[k];
            int i0 = ((n - L)     % L + L) % L;
            int i1 = ((n - L - 1) % L + L) % L;
            double y_k = (delays[k][i0] + delays[k][i1]) * 0.5 * modes[k].decay;
            delays[k][n % L] = y_k;
            yTotal += modes[k].gain * y_k;
        }
        yTotal *= invGainSum;
        write_i16_le(outPcm + idx, clamp_to_i16(yTotal));
        idx += 2;
    }
    *outLenBytes = needed;
    return OK;
}
