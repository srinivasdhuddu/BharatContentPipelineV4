using System;

namespace SharedLibrary.Narrative.Vm;

/// <summary>
/// BNOS — thrown by <see cref="INarrativeValidator"/>s with <c>HardFail = true</c>
/// or by the VM itself when execution preconditions are violated.
/// </summary>
public sealed class NarrativeVmException : Exception
{
    /// <summary>The id of the node being executed when the failure occurred (may be empty for setup failures).</summary>
    public string NodeId { get; }

    /// <summary>The wall-clock position when the failure occurred.</summary>
    public int CurrentTimeSeconds { get; }

    /// <summary>The validator label, if a validator triggered the failure.</summary>
    public string? ValidatorLabel { get; }

    public NarrativeVmException(
        string message,
        string nodeId = "",
        int currentTimeSeconds = 0,
        string? validatorLabel = null,
        Exception? inner = null)
        : base(message, inner)
    {
        NodeId = nodeId;
        CurrentTimeSeconds = currentTimeSeconds;
        ValidatorLabel = validatorLabel;
    }
}
