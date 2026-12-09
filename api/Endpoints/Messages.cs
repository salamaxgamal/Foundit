using System.Security.Claims;
using Foundit.Api.Data;
using Foundit.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Foundit.Api.Endpoints;

public static class MessagesEndpoints
{
    public static void Map(WebApplication app)
    {
        // Lists the signed-in user's notifications from the database.
        app.MapGet("/api/notifications", async (ClaimsPrincipal principal, AppDb db, CancellationToken ct) =>
        {
            var userId = CurrentUser.Id(principal);
            var rows = await db.Notifications.AsNoTracking().Where(notification => notification.UserId == userId)
                .OrderByDescending(notification => notification.CreatedAt).Take(100).ToListAsync(ct);
            return Results.Ok(rows.Select(notification => new NotificationSummary(notification.Id, notification.MatchId,
                notification.NotificationType, notification.Title, notification.Body, notification.ReadAt, notification.CreatedAt)));
        }).RequireAuthorization();

        // Marks one of the user's notifications as read.
        app.MapPatch("/api/notifications/{id:long}/read", async (
            ulong id, ClaimsPrincipal principal, AppDb db, CancellationToken ct) =>
        {
            var userId = CurrentUser.Id(principal);
            var notification = await db.Notifications.FirstOrDefaultAsync(entry => entry.Id == id && entry.UserId == userId, ct);
            if (notification is null) return Results.NotFound();
            notification.ReadAt ??= DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization();

        // Reads a match message thread and marks incoming messages as read.
        app.MapGet("/api/matches/{matchId:long}/messages", async (
            ulong matchId, ClaimsPrincipal principal, AppDb db, CancellationToken ct) =>
        {
            var userId = CurrentUser.Id(principal);
            var match = await db.Matches.Include(entry => entry.LostReport).Include(entry => entry.FoundReport)
                .FirstOrDefaultAsync(entry => entry.Id == matchId, ct);
            if (match is null) return Results.NotFound();
            if (match.LostReport.UserId != userId && match.FoundReport.UserId != userId) return Results.Forbid();
            var messages = await db.Messages.Include(message => message.Sender).Where(message => message.MatchId == matchId)
                .OrderBy(message => message.SentAt).ToListAsync(ct);
            var unread = messages.Where(message => message.RecipientId == userId && message.ReadAt is null).ToArray();
            foreach (var message in unread) message.ReadAt = DateTime.UtcNow;
            if (unread.Length > 0) await db.SaveChangesAsync(ct);
            return Results.Ok(messages.Select(message => new MessageSummary(message.Id, message.MatchId,
                message.SenderId, message.Sender.FullName, message.RecipientId, message.MessageBody, message.ReadAt, message.SentAt)));
        }).RequireAuthorization();

        // Sends a message to the other participant in a claimed match.
        app.MapPost("/api/matches/{matchId:long}/messages", async (
            ulong matchId, MessageRequest request, ClaimsPrincipal principal, AppDb db, CancellationToken ct) =>
        {
            var userId = CurrentUser.Id(principal);
            var body = request.MessageBody?.Trim() ?? "";
            if (body.Length is < 1 or > 4000) return Results.BadRequest(new { error = "Message must be between 1 and 4,000 characters." });
            var match = await db.Matches.Include(entry => entry.LostReport).Include(entry => entry.FoundReport)
                .FirstOrDefaultAsync(entry => entry.Id == matchId, ct);
            if (match is null) return Results.NotFound();
            if (match.LostReport.UserId != userId && match.FoundReport.UserId != userId) return Results.Forbid();
            if (match.MatchStatus is not ("contacted" or "confirmed"))
                return Results.Conflict(new { error = "Messages open after a claim is contacted." });
            var recipientId = match.LostReport.UserId == userId ? match.FoundReport.UserId : match.LostReport.UserId;
            var message = new Message
            {
                MatchId = matchId,
                SenderId = userId,
                RecipientId = recipientId,
                MessageBody = body
            };
            db.Messages.Add(message);
            db.Notifications.Add(new Notification
            {
                UserId = recipientId,
                MatchId = matchId,
                NotificationType = "new_message",
                Title = "New message",
                Body = "You received a message about a claimed item."
            });
            await db.SaveChangesAsync(ct);
            await db.Entry(message).Reference(entry => entry.Sender).LoadAsync(ct);
            return Results.Ok(new MessageSummary(message.Id, message.MatchId, message.SenderId,
                message.Sender.FullName, message.RecipientId, message.MessageBody, message.ReadAt, message.SentAt));
        }).RequireAuthorization();
    }
}
