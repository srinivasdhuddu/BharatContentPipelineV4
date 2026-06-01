// Bharat Cinema OS - Phase D5.5 - stk_bridge native shared library
// public C ABI header.
//
// Locked C ABI mirrors D5.3's StkNativeBridge P/Invoke declarations.
// Re-spec'd here for the C++ side so the contract is single-sourced
// at build time too.
//
// Both functions return 0 on success, non-zero on error. PCM out is
// 16-bit signed little-endian mono; outLenBytes will be set to
// (round(sampleRateHz * durSec) * 2) on success, regardless of
// platform endianness.

#ifndef STK_BRIDGE_H
#define STK_BRIDGE_H

#ifdef __cplusplus
extern "C" {
#endif

#if defined(_WIN32)
  #define STK_BRIDGE_API __declspec(dllexport)
#else
  #define STK_BRIDGE_API __attribute__((visibility("default")))
#endif

// --- D5.1 reference: Karplus-Strong plucked string ---------------
// instrumentTag   : ASCII tag (e.g. "sitar", "veena"); folded into seed mix
// f0              : fundamental in Hz, (0, +inf)
// durSec          : duration in seconds, (0, +inf)
// sampleRateHz    : SR in Hz, (0, +inf)
// decayPerSample  : in (0, 1]; typical 0.996..0.9998
// seed            : determinism seed
// outPcm          : caller-allocated buffer, capacity outCap bytes
// outCap          : buffer length in bytes
// outLenBytes     : receives actual bytes written on success
//
// Returns 0 on success, nonzero error code on failure.
STK_BRIDGE_API int stk_bridge_plucked_synth(
    const char*   instrumentTag,
    double        f0,
    double        durSec,
    int           sampleRateHz,
    double        decayPerSample,
    long long     seed,
    unsigned char* outPcm,
    int           outCap,
    int*          outLenBytes);

// --- D5.2 reference: banded-waveguide bar/membrane ---------------
// instrumentTag   : "tabla" | "mridangam"; resolves frozen modal bank
// f0              : root mode frequency, Hz
// durSec          : duration, seconds
// sampleRateHz    : SR in Hz
// seed            : determinism seed
// outPcm, outCap, outLenBytes: as above
STK_BRIDGE_API int stk_bridge_banded_synth(
    const char*   instrumentTag,
    double        f0,
    double        durSec,
    int           sampleRateHz,
    long long     seed,
    unsigned char* outPcm,
    int           outCap,
    int*          outLenBytes);

#ifdef __cplusplus
} // extern "C"
#endif

#endif // STK_BRIDGE_H
