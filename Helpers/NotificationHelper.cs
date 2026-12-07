using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using LMS.Data;
using LMS.Models.Entities;
using LMS.Hubs;

namespace LMS.Helpers
{
    public static class NotificationHelper
    {
        // Only local relative links are allowed, so a stored notification can
        // never navigate the browser to javascript:, data:, or an external site.
        private static string? SanitizeActionUrl(string? url)
        {
            if (string.IsNullOrWhiteSpace(url)) return null;

            var value = url.Trim();
            if (value.Length > 500 || !value.StartsWith('/') || value.StartsWith("//") ||
                value.Contains('\\') || value.Any(char.IsControl))
                return null;

            return value;
        }

        public static async Task SendNotification(ApplicationDbContext db, int userId, string title, string message,
            NotificationType type = NotificationType.Info, NotificationPriority priority = NotificationPriority.Normal,
            string? actionUrl = null, string? referenceId = null, string? referenceType = null,
            IHubContext<NotificationHub>? hubContext = null)
        {
            actionUrl = SanitizeActionUrl(actionUrl);

            var notification = new Notification
            {
                UserId = userId,
                Title = title,
                Message = message,
                Type = type,
                Priority = priority,
                ActionUrl = actionUrl,
                ReferenceId = referenceId,
                ReferenceType = referenceType,
                IsRead = false,
                IsSent = false
            };
            db.Notifications.Add(notification);
            await db.SaveChangesAsync();

            if (hubContext != null)
            {
                await hubContext.Clients.Group($"user_{userId}").SendAsync("ReceiveNotification", new
                {
                    id = notification.Id,
                    title = notification.Title,
                    message = notification.Message,
                    type = notification.Type.ToString(),
                    priority = notification.Priority.ToString(),
                    actionUrl = notification.ActionUrl,
                    createdAt = notification.CreatedAt.ToString("yyyy-MM-dd HH:mm")
                });
            }
        }

        public static async Task SendBulkNotification(ApplicationDbContext db, List<int> userIds, string title, string message,
            NotificationType type = NotificationType.Info, NotificationPriority priority = NotificationPriority.Normal,
            string? actionUrl = null,
            IHubContext<NotificationHub>? hubContext = null)
        {
            actionUrl = SanitizeActionUrl(actionUrl);

            var notifications = userIds.Select(userId => new Notification
            {
                UserId = userId,
                Title = title,
                Message = message,
                Type = type,
                Priority = priority,
                ActionUrl = actionUrl,
                IsRead = false,
                IsSent = false
            }).ToList();

            db.Notifications.AddRange(notifications);
            await db.SaveChangesAsync();

            if (hubContext != null)
            {
                foreach (var userId in userIds)
                {
                    await hubContext.Clients.Group($"user_{userId}").SendAsync("ReceiveNotification", new
                    {
                        title,
                        message,
                        type = type.ToString(),
                        priority = priority.ToString(),
                        actionUrl,
                        createdAt = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm")
                    });
                }
            }
        }

        public static async Task NotifyCourseStudents(ApplicationDbContext db, int courseId, string title, string message,
            NotificationType type = NotificationType.Course,
            IHubContext<NotificationHub>? hubContext = null)
        {
            var enrolledUserIds = await db.Enrollments
                .Where(e => e.CourseId == courseId && e.Status == EnrollmentStatus.Active)
                .Select(e => e.StudentId)
                .ToListAsync();

            await SendBulkNotification(db, enrolledUserIds, title, message, type, actionUrl: $"/Student/Courses/Details/{courseId}", hubContext: hubContext);
        }

        public static async Task NotifyInstructors(ApplicationDbContext db, string title, string message, NotificationType type = NotificationType.Info,
            IHubContext<NotificationHub>? hubContext = null)
        {
            var instructorUserIds = await db.InstructorProfiles.Select(i => i.UserId).ToListAsync();
            await SendBulkNotification(db, instructorUserIds, title, message, type, hubContext: hubContext);
        }

        public static async Task NotifyAdmins(ApplicationDbContext db, string title, string message, NotificationType type = NotificationType.System, NotificationPriority priority = NotificationPriority.High,
            IHubContext<NotificationHub>? hubContext = null)
        {
            var adminRoleId = await db.Roles.Where(r => r.Name == "Admin").Select(r => r.Id).FirstOrDefaultAsync();
            if (adminRoleId == 0) return;

            var adminUserIds = await db.UserRoles
                .Where(ur => ur.RoleId == adminRoleId)
                .Select(ur => ur.UserId)
                .ToListAsync();

            await SendBulkNotification(db, adminUserIds, title, message, type, priority, hubContext: hubContext);
        }
    }
}
