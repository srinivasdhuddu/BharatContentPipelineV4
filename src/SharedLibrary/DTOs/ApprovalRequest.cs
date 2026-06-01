using SharedLibrary.Enums;

namespace SharedLibrary.DTOs;

public class ApprovalRequest
{
    public bool    Approved       { get; set; }
    public string? RejectionNote  { get; set; }
    /// <summary>
    /// Optional — if null, approves/rejects all language variants.
    /// If specified, only acts on these languages.
    /// </summary>
    public List<Language>? Languages { get; set; }
}
