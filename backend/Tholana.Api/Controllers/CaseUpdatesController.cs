using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Tholana.Api.Data;
using Tholana.Api.DTOs;
using Tholana.Api.Models;
using Tholana.Api.Services;

namespace Tholana.Api.Controllers;

/// <summary>
/// Lets a reporter (or a moderator) tell Tholana that a person was found, located or found deceased, that there is
/// new information, or that a report should be closed. Nothing changes publicly until a moderator approves it,
/// and Found Deceased needs two different moderators.
/// </summary>
[ApiController]
[Authorize]
public sealed class CaseUpdatesController(
    TholanaDbContext database,
    UserManager<AppUser> userManager,
    CaseStatusService statusService) : ControllerBase
{
    private static readonly string[] RequestTypes = ["FoundSafe", "Located", "FoundDeceased", "NewInformation", "CloseReport"];
    private static readonly string[] OpenStatuses = ["Pending", "AwaitingSecondApproval"];

    private static string Label(string type) => type switch
    {
        "FoundSafe" => "Found safe",
        "Located" => "Person located",
        "FoundDeceased" => "Found deceased",
        "NewInformation" => "New information",
        "CloseReport" => "Close report",
        _ => type
    };

    private static bool IsUrgent(string type) => type is "FoundSafe" or "Located" or "FoundDeceased";

    private static string Limit(string value, int max) => value.Length > max ? value[..max] : value;

    [HttpPost("api/cases/{caseId:int}/updates")]
    public async Task<IActionResult> Create(int caseId, CreateCaseUpdateRequest request, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId)) return Unauthorized();

        var type = request.RequestType.Trim();
        if (!RequestTypes.Contains(type))
            return BadRequest(new { message = "Choose a valid update type." });

        var item = await database.MissingPersonCases.FirstOrDefaultAsync(c => c.Id == caseId, cancellationToken);
        var isModerator = User.IsInRole("Moderator") || User.IsInRole("Administrator");
        if (item is null || (item.CreatedByUserId != userId && !isModerator))
            return NotFound(new { message = "Case not found." });
        if (item.ReviewStatus != "Approved" || item.CaseStatus != "Active")
            return Conflict(new { message = "Updates can only be sent for an approved case that is still active." });

        var evidence = request.EvidenceNote?.Trim();
        if (type == "FoundDeceased" && (evidence is null || evidence.Length < 10))
            return BadRequest(new { message = "For Found Deceased, say who confirmed it, for example the SAPS investigating officer and the case number." });

        var alreadyOpen = await database.CaseUpdateRequests
            .AnyAsync(r => r.CaseId == caseId && OpenStatuses.Contains(r.Status), cancellationToken);
        if (alreadyOpen)
            return Conflict(new { message = "There is already an update request waiting for review on this case." });

        var now = DateTimeOffset.UtcNow;
        var update = new CaseUpdateRequest
        {
            CaseId = item.Id,
            RequestType = type,
            Note = request.Note.Trim(),
            EvidenceNote = string.IsNullOrWhiteSpace(evidence) ? null : evidence,
            Status = "Pending",
            RequestedByUserId = userId,
            CreatedAt = now
        };
        database.CaseUpdateRequests.Add(update);
        await database.SaveChangesAsync(cancellationToken);

        database.AuditLogs.Add(new AuditLog
        {
            ActorUserId = userId,
            Action = "CaseUpdateRequested",
            EntityType = "MissingPersonCase",
            EntityId = item.Id.ToString(),
            Notes = $"{Label(type)} update requested. Awaiting moderator review.",
            CreatedAt = now
        });

        // Tell every moderator and administrator, and confirm to the person who asked.
        var staffIds = (await userManager.GetUsersInRoleAsync("Moderator"))
            .Concat(await userManager.GetUsersInRoleAsync("Administrator"))
            .Select(u => u.Id)
            .Where(id => id != userId)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        foreach (var staffId in staffIds)
        {
            database.Notifications.Add(new Notification
            {
                UserId = staffId,
                CaseId = item.Id,
                Title = IsUrgent(type) ? "Urgent: case update request" : "Case update request",
                Message = Limit($"{item.CaseReference}: {Label(type)} was requested. Open the Update requests list.", 480),
                CreatedAt = now
            });
        }
        database.Notifications.Add(new Notification
        {
            UserId = userId,
            CaseId = item.Id,
            Title = "Update received",
            Message = Limit($"Your update for {item.CaseReference} was received. A moderator will review it. If a person is in danger or has been located, also call SAPS.", 480),
            CreatedAt = now
        });
        await database.SaveChangesAsync(cancellationToken);

        return Accepted(new
        {
            update.Id,
            update.Status,
            message = "Update received. A moderator will review it. Nothing changes publicly until it is approved. If a person is in danger or has been located, also call SAPS."
        });
    }

    [HttpGet("api/cases/{caseId:int}/updates")]
    public async Task<ActionResult<IReadOnlyList<CaseUpdateRequestDto>>> ListForCase(int caseId, CancellationToken cancellationToken)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var item = await database.MissingPersonCases.AsNoTracking().FirstOrDefaultAsync(c => c.Id == caseId, cancellationToken);
        var isModerator = User.IsInRole("Moderator") || User.IsInRole("Administrator");
        if (item is null || (item.CreatedByUserId != userId && !isModerator))
            return NotFound(new { message = "Case not found." });

        var rows = await database.CaseUpdateRequests.AsNoTracking()
            .Where(r => r.CaseId == caseId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
        return Ok(rows.Select(r => new CaseUpdateRequestDto(r.Id, r.CaseId, r.RequestType, r.Note, r.Status, r.CreatedAt, r.DecisionReason)).ToList());
    }

    [HttpGet("api/admin/updates/pending")]
    [Authorize(Roles = "Moderator,Administrator")]
    public async Task<ActionResult<IReadOnlyList<ModeratorUpdateRequestDto>>> Pending(CancellationToken cancellationToken)
    {
        var rows = await database.CaseUpdateRequests.AsNoTracking()
            .Include(r => r.Case)
            .Where(r => OpenStatuses.Contains(r.Status) && r.Case != null)
            .ToListAsync(cancellationToken);

        var requesterIds = rows.Select(r => r.RequestedByUserId).Distinct().ToList();
        var names = await database.Users.AsNoTracking()
            .Where(u => requesterIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, cancellationToken);

        var items = rows
            .OrderByDescending(r => IsUrgent(r.RequestType))
            .ThenBy(r => r.CreatedAt)
            .Select(r => new ModeratorUpdateRequestDto(
                r.Id, r.CaseId, r.Case!.CaseReference, r.Case.PersonName, r.RequestType, r.Note, r.EvidenceNote, r.Status,
                names.GetValueOrDefault(r.RequestedByUserId) ?? "Unavailable account",
                r.RequestedByUserId, r.Case.CreatedByUserId, r.FirstReviewerUserId, r.CreatedAt, r.FirstReviewedAt))
            .ToList();
        return Ok(items);
    }

    [HttpPost("api/admin/updates/{id:int}/approve")]
    [Authorize(Roles = "Moderator,Administrator")]
    public async Task<IActionResult> Approve(int id, ReviewUpdateRequest request, CancellationToken cancellationToken)
    {
        var reviewerId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "unknown";
        var update = await database.CaseUpdateRequests.Include(r => r.Case).FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (update?.Case is null) return NotFound(new { message = "Update request not found." });
        if (!OpenStatuses.Contains(update.Status)) return Conflict(new { message = "This update request has already been decided." });

        var item = update.Case;
        if (reviewerId == update.RequestedByUserId || reviewerId == item.CreatedByUserId)
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "You cannot review an update that you requested, or for a report that you submitted. Ask a different moderator." });
        if (item.ReviewStatus != "Approved" || item.CaseStatus != "Active")
            return Conflict(new { message = "This case is no longer an active approved alert." });

        var type = update.RequestType;
        var evidence = request.EvidenceNote?.Trim();
        var needsEvidence = type is "FoundSafe" or "Located" or "FoundDeceased";
        var alreadyHasEvidence = !string.IsNullOrWhiteSpace(update.EvidenceNote);
        if (needsEvidence && (evidence is null || evidence.Length < 10) && !(type == "FoundDeceased" && alreadyHasEvidence && evidence is null))
            return BadRequest(new { message = "Record how this was confirmed, for example a call back to the reporter or the name of the SAPS officer (at least 10 characters)." });
        if (!string.IsNullOrWhiteSpace(evidence))
        {
            var joined = string.IsNullOrWhiteSpace(update.EvidenceNote) ? evidence : $"{update.EvidenceNote} | {evidence}";
            update.EvidenceNote = Limit(joined, 500);
        }

        var now = DateTimeOffset.UtcNow;

        // Found Deceased is the most serious change, so two different moderators must confirm it.
        if (type == "FoundDeceased" && update.Status == "Pending")
        {
            update.Status = "AwaitingSecondApproval";
            update.FirstReviewerUserId = reviewerId;
            update.FirstReviewedAt = now;
            database.AuditLogs.Add(new AuditLog
            {
                ActorUserId = reviewerId,
                Action = "CaseUpdateFirstApproval",
                EntityType = "MissingPersonCase",
                EntityId = item.Id.ToString(),
                Notes = "First approval for Found Deceased recorded. A different moderator must confirm.",
                CreatedAt = now
            });
            await database.SaveChangesAsync(cancellationToken);
            return Ok(new { update.Id, update.Status, message = "First approval recorded. A different moderator must also confirm before the status changes." });
        }

        if (type == "FoundDeceased" && update.FirstReviewerUserId == reviewerId)
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "A different moderator must give the second approval." });

        string? targetStatus = null;
        var ownerMessage = "Your update was approved.";
        switch (type)
        {
            case "FoundSafe":
                targetStatus = "FoundSafe";
                ownerMessage = "Your update was approved. The alert was closed as Found Safe. Thank you.";
                break;
            case "FoundDeceased":
                targetStatus = "FoundDeceased";
                ownerMessage = "Your update was approved and the case was closed. We are sorry for your loss.";
                break;
            case "CloseReport":
                targetStatus = "Closed";
                ownerMessage = "Your report was closed.";
                break;
            case "Located":
                ownerMessage = "Your information was reviewed and passed on to the contact recorded by the moderator. Please also stay in touch with SAPS.";
                break;
            case "NewInformation":
                var combined = $"{item.Description}\n\nUpdate ({now:dd MMM yyyy}): {update.Note}";
                if (combined.Length > 2000)
                    return BadRequest(new { message = "Adding this information would make the description too long. Ask the reporter to edit the report instead." });
                item.Description = combined;
                item.UpdatedAt = now;
                ownerMessage = "Your new information was added to the alert.";
                break;
        }

        update.Status = "Approved";
        update.FinalReviewerUserId = reviewerId;
        update.ReviewedAt = now;
        update.DecisionReason = string.IsNullOrWhiteSpace(request.Reason) ? null : Limit(request.Reason.Trim(), 500);

        database.AuditLogs.Add(new AuditLog
        {
            ActorUserId = reviewerId,
            Action = "CaseUpdateApproved",
            EntityType = "MissingPersonCase",
            EntityId = item.Id.ToString(),
            Notes = $"{Label(type)} update approved. Confirmation recorded: {(string.IsNullOrWhiteSpace(update.EvidenceNote) ? "none required" : "yes")}.",
            CreatedAt = now
        });

        foreach (var recipient in new[] { update.RequestedByUserId, item.CreatedByUserId }.Distinct(StringComparer.Ordinal))
        {
            database.Notifications.Add(new Notification
            {
                UserId = recipient,
                CaseId = item.Id,
                Title = "Update approved",
                Message = Limit(ownerMessage, 480),
                CreatedAt = now
            });
        }

        // For status changes the shared service saves everything above together with the status change.
        if (targetStatus is not null)
            await statusService.ApplyAsync(item, targetStatus, reviewerId, $"Update request #{update.Id} ({Label(type)}).", cancellationToken);
        else
            await database.SaveChangesAsync(cancellationToken);

        return Ok(new { update.Id, update.Status, message = "Update approved and recorded in the audit trail." });
    }

    [HttpPost("api/admin/updates/{id:int}/reject")]
    [Authorize(Roles = "Moderator,Administrator")]
    public async Task<IActionResult> Reject(int id, ReviewUpdateRequest request, CancellationToken cancellationToken)
    {
        var reason = request.Reason?.Trim() ?? string.Empty;
        if (reason.Length < 5)
            return BadRequest(new { message = "Give a short reason for rejecting this update (at least 5 characters)." });

        var reviewerId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "unknown";
        var update = await database.CaseUpdateRequests.Include(r => r.Case).FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (update?.Case is null) return NotFound(new { message = "Update request not found." });
        if (!OpenStatuses.Contains(update.Status)) return Conflict(new { message = "This update request has already been decided." });
        if (reviewerId == update.RequestedByUserId || reviewerId == update.Case.CreatedByUserId)
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "You cannot review an update that you requested, or for a report that you submitted. Ask a different moderator." });

        var now = DateTimeOffset.UtcNow;
        update.Status = "Rejected";
        update.FinalReviewerUserId = reviewerId;
        update.ReviewedAt = now;
        update.DecisionReason = Limit(reason, 500);

        database.AuditLogs.Add(new AuditLog
        {
            ActorUserId = reviewerId,
            Action = "CaseUpdateRejected",
            EntityType = "MissingPersonCase",
            EntityId = update.CaseId.ToString(),
            Notes = $"{Label(update.RequestType)} update rejected: {Limit(reason, 300)}",
            CreatedAt = now
        });
        database.Notifications.Add(new Notification
        {
            UserId = update.RequestedByUserId,
            CaseId = update.CaseId,
            Title = "Update not approved",
            Message = Limit($"Your {Label(update.RequestType).ToLowerInvariant()} update was not approved: {reason}", 480),
            CreatedAt = now
        });
        await database.SaveChangesAsync(cancellationToken);
        return Ok(new { update.Id, update.Status, message = "Update rejected." });
    }
}
