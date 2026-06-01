namespace SharedLibrary.Enums;

/// <summary>
/// Pipeline job lifecycle states.
/// </summary>
public enum JobStatus
{
    Pending             = 0,
    GeneratingScript    = 1,
    ScriptReady         = 2,
    Translating         = 3,
    TranslationReady    = 4,
    GeneratingVoice     = 5,
    VoiceReady          = 6,
    GeneratingVideo     = 7,
    VideoReady          = 8,
    AwaitingApproval    = 9,
    Approved            = 10,
    Rejected            = 11,
    Uploading           = 12,
    Completed           = 13,
    Failed              = 14
}
