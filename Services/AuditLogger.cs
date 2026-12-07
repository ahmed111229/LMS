using Serilog;

namespace LMS.Services
{
    public interface IAuditLogger
    {
        void Log(string action, string? entity = null, string? details = null);
    }

    /// <summary>
    /// Structured audit trail for privileged actions. Written through Serilog
    /// alongside normal application logs, with no raw secrets or request bodies.
    /// </summary>
    public sealed class AuditLogger : IAuditLogger
    {
        private readonly IHttpContextAccessor _accessor;

        public AuditLogger(IHttpContextAccessor accessor)
        {
            _accessor = accessor;
        }

        public void Log(string action, string? entity = null, string? details = null)
        {
            var http = _accessor.HttpContext;
            var userId = http?.User?.Identity?.Name ?? "anonymous";
            var ip = http?.Connection.RemoteIpAddress?.ToString() ?? "unknown";

            Serilog.Log.Information(
                "AUDIT {Action} by {User} from {Ip} on {Entity}: {Details}",
                action, userId, ip, entity ?? "-", details ?? "-");
        }
    }
}
