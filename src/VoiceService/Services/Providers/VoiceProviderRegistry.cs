// Cinema OS A.1 (KAN-15) — Voice provider registry. Lookup by id; injected into
// the multi-speaker synthesizer + controller. Built from the DI-registered set of
// IVoiceProvider instances at startup.

using SharedLibrary.Voice;

namespace VoiceService.Services.Providers;

public interface IVoiceProviderRegistry
{
    IReadOnlyList<IVoiceProvider> All { get; }
    IVoiceProvider Get(string id);
    bool TryGet(string id, out IVoiceProvider provider);
}

public sealed class VoiceProviderRegistry : IVoiceProviderRegistry
{
    private readonly Dictionary<string, IVoiceProvider> _byId;

    public VoiceProviderRegistry(IEnumerable<IVoiceProvider> providers)
    {
        _byId = providers.ToDictionary(p => p.Id, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<IVoiceProvider> All => _byId.Values.ToList();

    public IVoiceProvider Get(string id) =>
        _byId.TryGetValue(id, out var p)
            ? p
            : throw new KeyNotFoundException($"Voice provider '{id}' not registered. " +
                $"Available: {string.Join(", ", _byId.Keys)}");

    public bool TryGet(string id, out IVoiceProvider provider)
    {
        if (_byId.TryGetValue(id, out var p)) { provider = p; return true; }
        provider = null!;
        return false;
    }
}
