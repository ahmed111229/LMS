using System.Collections.Concurrent;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using LMS.Models.Entities;
using LMS.Data;
using Microsoft.EntityFrameworkCore;

namespace LMS.Hubs
{
    [Authorize]
    public class LiveSessionHub : Hub
    {
        private const int MaxSignalPayload = 64 * 1024;
        private const int MaxIceCandidateLength = 8 * 1024;
        private const int MaxChatMessageLength = 2000;

        // Tracks which sessions each connection actually joined, so hub methods can
        // reject commands from callers that never joined the session.
        private static readonly ConcurrentDictionary<string, ConcurrentDictionary<int, byte>> JoinedSessions = new();

        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public LiveSessionHub(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
        {
            _db = db;
            _userManager = userManager;
        }

        private bool TryGetUserId(out int userId) =>
            int.TryParse(Context.UserIdentifier, out userId) && userId > 0;

        private ConcurrentDictionary<int, byte> GetJoined() =>
            JoinedSessions.GetOrAdd(Context.ConnectionId, _ => new ConcurrentDictionary<int, byte>());

        private bool IsMember(int sessionId) => GetJoined().ContainsKey(sessionId);

        private async Task<bool> CanUserAccessSessionAsync(LiveSession session, int userId)
        {
            var user = await _userManager.FindByIdAsync(userId.ToString());
            if (user == null || !user.IsActive) return false;

            var roles = await _userManager.GetRolesAsync(user);
            if (roles.Contains("Admin")) return true;

            if (roles.Contains("Instructor"))
            {
                var instructor = await _db.InstructorProfiles.AsNoTracking()
                    .FirstOrDefaultAsync(i => i.UserId == userId);
                if (instructor != null && await _db.Courses
                        .AnyAsync(c => c.Id == session.CourseId && c.InstructorId == instructor.Id))
                    return true;
            }

            if (roles.Contains("CourseSupervisor"))
            {
                var supervisor = await _db.SupervisorProfiles.AsNoTracking()
                    .FirstOrDefaultAsync(s => s.UserId == userId);
                if (supervisor != null && await _db.CourseSupervisors
                        .AnyAsync(cs => cs.CourseId == session.CourseId && cs.SupervisorId == supervisor.Id))
                    return true;
            }

            if (roles.Contains("Student"))
            {
                return await _db.Enrollments.AnyAsync(e =>
                    e.StudentId == userId && e.CourseId == session.CourseId &&
                    e.Status == EnrollmentStatus.Active && !e.IsDeleted);
            }

            return false;
        }

        private async Task<bool> IsHostAsync(int userId)
        {
            var user = await _userManager.FindByIdAsync(userId.ToString());
            if (user == null || !user.IsActive) return false;
            var roles = await _userManager.GetRolesAsync(user);
            return roles.Any(r => r is "Admin" or "Instructor" or "CourseSupervisor");
        }

        private async Task<LiveSession?> GetLiveSessionAsync(int sessionId) =>
            await _db.LiveSessions.AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == sessionId && !s.IsDeleted && s.Status == LiveSessionStatus.Live);

        public async Task JoinSession(int sessionId)
        {
            if (!TryGetUserId(out var userId)) return;

            var session = await GetLiveSessionAsync(sessionId);
            if (session == null || !await CanUserAccessSessionAsync(session, userId)) return;

            var user = await _userManager.FindByIdAsync(userId.ToString());
            if (user == null) return;

            GetJoined()[sessionId] = 0;
            await Groups.AddToGroupAsync(Context.ConnectionId, $"session_{sessionId}");

            await Clients.Group($"session_{sessionId}").SendAsync("UserJoined", new
            {
                UserId = userId,
                FullName = user.FullName,
                IsHost = await IsHostAsync(userId)
            });
        }

        public async Task LeaveSession(int sessionId)
        {
            if (!IsMember(sessionId)) return;

            GetJoined().TryRemove(sessionId, out _);
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"session_{sessionId}");

            if (TryGetUserId(out var userId))
                await Clients.Group($"session_{sessionId}").SendAsync("UserLeft", new { UserId = userId });
        }

        // WebRTC signaling is only relayed between participants of the same session.
        private async Task<bool> CanSignalAsync(int sessionId, int targetUserId)
        {
            if (!IsMember(sessionId) || targetUserId <= 0 || !TryGetUserId(out var userId)) return false;

            var session = await GetLiveSessionAsync(sessionId);
            return session != null &&
                   await CanUserAccessSessionAsync(session, userId) &&
                   await CanUserAccessSessionAsync(session, targetUserId);
        }

        public async Task SendOffer(int sessionId, int targetUserId, string offer)
        {
            if (string.IsNullOrWhiteSpace(offer) || offer.Length > MaxSignalPayload ||
                !await CanSignalAsync(sessionId, targetUserId)) return;

            await Clients.User(targetUserId.ToString()).SendAsync("ReceiveOffer", new
            {
                FromUserId = Context.UserIdentifier,
                Offer = offer
            });
        }

        public async Task SendAnswer(int sessionId, int targetUserId, string answer)
        {
            if (string.IsNullOrWhiteSpace(answer) || answer.Length > MaxSignalPayload ||
                !await CanSignalAsync(sessionId, targetUserId)) return;

            await Clients.User(targetUserId.ToString()).SendAsync("ReceiveAnswer", new
            {
                FromUserId = Context.UserIdentifier,
                Answer = answer
            });
        }

        public async Task SendIceCandidate(int sessionId, int targetUserId, string candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate) || candidate.Length > MaxIceCandidateLength ||
                !await CanSignalAsync(sessionId, targetUserId)) return;

            await Clients.User(targetUserId.ToString()).SendAsync("ReceiveIceCandidate", new
            {
                FromUserId = Context.UserIdentifier,
                Candidate = candidate
            });
        }

        public async Task SendChatMessage(int sessionId, string message)
        {
            if (!TryGetUserId(out var userId) || !IsMember(sessionId)) return;
            if (string.IsNullOrWhiteSpace(message) || message.Length > MaxChatMessageLength) return;

            var session = await GetLiveSessionAsync(sessionId);
            if (session == null || !await CanUserAccessSessionAsync(session, userId)) return;

            var user = await _userManager.FindByIdAsync(userId.ToString());
            if (user == null || (session.AllowChat == false && !await IsHostAsync(userId))) return;

            await Clients.Group($"session_{sessionId}").SendAsync("ReceiveChatMessage", new
            {
                UserId = userId,
                FullName = user.FullName,
                Message = message,
                Timestamp = DateTime.UtcNow.ToString("HH:mm")
            });
        }

        private async Task<bool> CanModerateAsync(int sessionId, int targetUserId)
        {
            if (!TryGetUserId(out var userId) || targetUserId <= 0 || !IsMember(sessionId)) return false;
            if (!await IsHostAsync(userId)) return false;

            var session = await GetLiveSessionAsync(sessionId);
            return session != null && await CanUserAccessSessionAsync(session, userId);
        }

        public async Task MuteUser(int sessionId, int targetUserId)
        {
            if (!await CanModerateAsync(sessionId, targetUserId)) return;
            await Clients.Group($"session_{sessionId}").SendAsync("UserMuted", new { UserId = targetUserId });
        }

        public async Task RemoveUser(int sessionId, int targetUserId)
        {
            if (!await CanModerateAsync(sessionId, targetUserId)) return;
            await Clients.Group($"session_{sessionId}").SendAsync("UserRemoved", new { UserId = targetUserId });
        }

        private async Task<bool> CanBroadcastStateAsync(int sessionId)
        {
            if (!TryGetUserId(out var userId) || !IsMember(sessionId)) return false;
            var session = await GetLiveSessionAsync(sessionId);
            return session != null && await CanUserAccessSessionAsync(session, userId);
        }

        public async Task ToggleMicrophone(int sessionId, bool isMuted)
        {
            if (!TryGetUserId(out var userId) || !await CanBroadcastStateAsync(sessionId)) return;
            await Clients.Group($"session_{sessionId}").SendAsync("UserToggledMic", new { UserId = userId, IsMuted = isMuted });
        }

        public async Task ToggleCamera(int sessionId, bool isOff)
        {
            if (!TryGetUserId(out var userId) || !await CanBroadcastStateAsync(sessionId)) return;
            await Clients.Group($"session_{sessionId}").SendAsync("UserToggledCam", new { UserId = userId, IsOff = isOff });
        }

        public async Task StartScreenShare(int sessionId)
        {
            if (!TryGetUserId(out var userId) || !await CanBroadcastStateAsync(sessionId)) return;
            await Clients.Group($"session_{sessionId}").SendAsync("UserStartedScreenShare", new { UserId = userId });
        }

        public async Task StopScreenShare(int sessionId)
        {
            if (!TryGetUserId(out var userId) || !await CanBroadcastStateAsync(sessionId)) return;
            await Clients.Group($"session_{sessionId}").SendAsync("UserStoppedScreenShare", new { UserId = userId });
        }

        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            if (TryGetUserId(out var userId))
            {
                foreach (var sessionId in GetJoined().Keys)
                {
                    await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"session_{sessionId}");
                    await Clients.Group($"session_{sessionId}").SendAsync("UserLeft", new { UserId = userId });
                }
            }

            JoinedSessions.TryRemove(Context.ConnectionId, out _);
            await base.OnDisconnectedAsync(exception);
        }
    }
}
