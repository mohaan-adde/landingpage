using portal.Data;
using portal.Models;

namespace portal.Services;

public interface IAuditLogService
{
    Task LogAsync(string action, string performedBy, string details, string? ipAddress = null);
}

public class AuditLogService(PortalDbContext dbContext) : IAuditLogService
{
    public async Task LogAsync(string action, string performedBy, string details, string? ipAddress = null)
    {
        try
        {
            var log = new AuditLog
            {
                Action = action,
                PerformedBy = performedBy,
                Details = details,
                IpAddress = ipAddress,
                TimestampUtc = DateTime.UtcNow
            };
            dbContext.AuditLogs.Add(log);
            await dbContext.SaveChangesAsync();
        }
        catch
        {
            // Logging should not break main request pipeline
        }
    }
}
