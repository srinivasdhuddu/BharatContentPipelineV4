// Bharat Cinema OS - Epic L1 - PerformanceContractAuditFailedException.
// Thrown by PerformanceContractAuditor.Audit(...) when any of the
// eight signed attestations fails AND the caller did NOT pass
// acceptSlideshow=true. There is no quiet downgrade - operator must
// explicitly elect F0-Slideshow.

using System;

namespace SharedLibrary.Intelligence.NoIllusion.V1;

public sealed class PerformanceContractAuditFailedException : InvalidOperationException
{
    public string FailedAttestation { get; }
    public string AttestationReason { get; }

    public PerformanceContractAuditFailedException(string failedAttestation, string attestationReason)
        : base($"{PerformanceContractAuditor.Ns}|attestation-failed|attestation={failedAttestation}|reason={attestationReason}")
    {
        FailedAttestation = failedAttestation;
        AttestationReason = attestationReason;
    }
}
