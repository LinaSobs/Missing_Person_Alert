using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Tholana.Api.Controllers;
using Tholana.Api.Data;
using Tholana.Api.DTOs;
using Tholana.Api.Hubs;
using Tholana.Api.Models;

namespace Tholana.Api.Services;

/// <summary>
/// Changes a case to Found Safe, Found Deceased or Closed: hides the related sightings, writes the audit entry,
/// notifies the owner and area subscribers, and pushes the change to connected browsers.
/// Anything the caller changed on the tracked entities is saved in the same step.
/// </summary>
public sealed class CaseStatusService(TholanaDbContext database, IHubContext<AlertHub> hub)
{
    public async Task<AlertDto> ApplyAsync(MissingPersonCase item, string status, string actorId, string detail, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var previous = item.CaseStatus;
        item.CaseStatus = status;
        item.UpdatedAt = now;

        // Sightings are kept for the audit trail but hidden from the public once a case is resolved or closed.
        var relatedSightings = await database.Sightings
            .Where(s => s.CaseId == item.Id && (s.ReviewStatus == "Reviewed" || s.ReviewStatus == "Pending"))
            .ToListAsync(cancellationToken);
        foreach (var sighting in relatedSightings)
        {
            sighting.ReviewStatus = "HiddenCaseResolved";
            sighting.ReviewedAt = now;
            sighting.ReviewedByUserId = actorId;
        }

        var notes = $"{previous} -> {status}; suppressed {relatedSightings.Count} related sighting(s) from public display. {detail}".Trim();
        database.AuditLogs.Add(new AuditLog
        {
            ActorUserId = actorId,
            Action = "CaseStatusChanged",
            EntityType = "MissingPersonCase",
            EntityId = item.Id.ToString(),
            Notes = notes.Length > 950 ? notes[..950] : notes,
            CreatedAt = now
        });

        var areaSubscriptions = await database.AreaSubscriptions.AsNoTracking().ToListAsync(cancellationToken);
        var recipients = areaSubscriptions
            .Where(s => string.Equals(s.AreaName.Trim(), item.PublicAreaName.Trim(), StringComparison.OrdinalIgnoreCase))
            .Select(s => s.UserId)
            .Append(item.CreatedByUserId)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var message = status switch
        {
            "FoundSafe" => "The case status has been updated to Found Safe by an application moderator.",
            "FoundDeceased" => "The case status has been updated to Found Deceased by an application moderator.",
            "Closed" => "The case has been closed by an application moderator.",
            _ => $"The case status has been updated to {status}."
        };

        var notifications = recipients.Select(userId => new Notification
        {
            UserId = userId,
            CaseId = item.Id,
            Title = "Case status updated",
            Message = message,
            CreatedAt = now
        }).ToList();
        database.Notifications.AddRange(notifications);
        await database.SaveChangesAsync(cancellationToken);

        var alert = CasesController.ToPublicAlert(item);
        await hub.Clients.All.SendAsync("CaseStatusChanged", alert, cancellationToken);
        foreach (var notification in notifications)
        {
            await hub.Clients.User(notification.UserId).SendAsync(
                "NotificationReceived",
                new NotificationDto(notification.Id, notification.CaseId, notification.Title, notification.Message, notification.IsRead, notification.CreatedAt),
                cancellationToken);
        }

        return alert;
    }
}
