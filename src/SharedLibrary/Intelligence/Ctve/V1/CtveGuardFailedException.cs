// Bharat Cinema OS - Epic CTVE-6 - CtveGuardFailedException.
// Thrown by CtveDemoGate.Authorise(...) when any of the five
// CTVE signatures fails to verify or when the bundle's Pass
// flag is false. I4 EEVEE-Next runner is REQUIRED to invoke
// Authorise(...) before ffmpeg mp4 assembly: any failure here
// means no mp4. No silent fallback.
// Ns cinema.ctve.gate.

using System;

namespace SharedLibrary.Intelligence.Ctve.V1;

public sealed class CtveGuardFailedException : InvalidOperationException
{
    public string FailingGuard { get; }
    public string GuardReason { get; }

    public CtveGuardFailedException(string failingGuard, string guardReason)
        : base($"{CtveDemoGate.Ns}|guard-failed|guard={failingGuard}|reason={guardReason}")
    {
        FailingGuard = failingGuard;
        GuardReason = guardReason;
    }
}
