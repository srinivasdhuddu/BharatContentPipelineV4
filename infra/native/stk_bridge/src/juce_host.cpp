// Bharat Cinema OS - Phase D5.5 - optional JUCE realtime monitor.
//
// This translation unit is COMPILED INTO stk_bridge ONLY when CMake
// is configured with -DBCP_STK_BRIDGE_WITH_JUCE=ON. It does NOT
// affect the locked C ABI; it is purely a Live-monitoring shim
// that lets engineers stream synth output to a real audio device
// for human listening tests. It must not be linked into shipping
// builds — by default the option is OFF and this file is excluded.
//
// The realtime side is intentionally minimal: it loads JUCE's
// AudioDeviceManager, opens the system default output, and runs
// a callback that fills the host buffer by deinterleaving from
// a pre-rendered PCM blob produced by stk_bridge_*_synth().
//
// We isolate the JUCE dependency here so the core stk_bridge
// library remains dependency-free C++17 and stays portable to any
// host that has only a C compiler + libc.

#if defined(BCP_STK_BRIDGE_WITH_JUCE)

#include "stk_bridge.h"

#include <juce_audio_devices/juce_audio_devices.h>
#include <atomic>
#include <vector>

namespace bcp::stk_bridge::juce_monitor {

class PcmPlayerCallback final : public juce::AudioIODeviceCallback {
public:
    void setPcm(std::vector<int16_t> pcm) {
        const std::lock_guard<std::mutex> g(mu_);
        buf_ = std::move(pcm);
        cur_.store(0, std::memory_order_release);
    }

    void audioDeviceIOCallbackWithContext(
        const float* const* /*inputChannelData*/,
        int /*numInputChannels*/,
        float* const* outputChannelData,
        int numOutputChannels,
        int numSamples,
        const juce::AudioIODeviceCallbackContext& /*context*/) override
    {
        const std::lock_guard<std::mutex> g(mu_);
        size_t pos = cur_.load(std::memory_order_acquire);
        for (int n = 0; n < numSamples; ++n) {
            float s = (pos < buf_.size())
                ? static_cast<float>(buf_[pos++]) / 32768.0f
                : 0.0f;
            for (int ch = 0; ch < numOutputChannels; ++ch)
                if (outputChannelData[ch]) outputChannelData[ch][n] = s;
        }
        cur_.store(pos, std::memory_order_release);
    }

    void audioDeviceAboutToStart(juce::AudioIODevice*) override {}
    void audioDeviceStopped() override {}

private:
    std::mutex             mu_;
    std::vector<int16_t>   buf_;
    std::atomic<size_t>    cur_{0};
};

} // namespace bcp::stk_bridge::juce_monitor

#endif // BCP_STK_BRIDGE_WITH_JUCE
