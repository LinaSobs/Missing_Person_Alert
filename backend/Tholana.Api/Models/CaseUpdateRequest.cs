namespace Tholana.Api.Models;

/// <summary>
/// A request to change an approved case: the person was found, was located, was found deceased,
/// there is new information, or the report should be closed. A moderator must approve it.
/// Found Deceased needs two different moderators.
/// </summary>
public sealed class CaseUpdateRequest
{
    public int Id { get; set; }
    public int CaseId { get; set; }
    public MissingPersonCase? Case { get; set; }

    /// <summary>FoundSafe, Located, FoundDeceased, NewInformation or CloseReport.</summary>
    public string RequestType { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;

    /// <summary>How the update was confirmed, for example the SAPS officer's name and case number.</summary>
    public string? EvidenceNote { get; set; }

    /// <summary>Pending, AwaitingSecondApproval, Approved or Rejected.</summary>
    public string Status { get; set; } = "Pending";
    public string RequestedByUserId { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string? FirstReviewerUserId { get; set; }
    public DateTimeOffset? FirstReviewedAt { get; set; }
    public string? FinalReviewerUserId { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string? DecisionReason { get; set; }
}
