using System.Security.Claims;
using SuccessInvoice.Domain.Constants;

namespace SuccessInvoice.Infrastructure.Identity;

public interface ICurrentUserService
{
    Guid? UserId { get; }
    string? Email { get; }
    bool IsAuthenticated { get; }
    bool IsAdmin { get; }
    string? IpAddress { get; }
    string CorrelationId { get; }
}

public sealed class CurrentUserService(IHttpContextAccessor httpContextAccessor) : ICurrentUserService
{
    private HttpContext? Context => httpContextAccessor.HttpContext;

    public Guid? UserId
    {
        get
        {
            var raw = Context?.User.FindFirstValue(ClaimTypes.NameIdentifier)
                      ?? Context?.User.FindFirstValue("sub");
            return Guid.TryParse(raw, out var id) ? id : null;
        }
    }

    public string? Email =>
        Context?.User.FindFirstValue(ClaimTypes.Email)
        ?? Context?.User.FindFirstValue("email");

    public bool IsAuthenticated => Context?.User.Identity?.IsAuthenticated == true && UserId.HasValue;

    public bool IsAdmin => Context?.User.IsInRole(AppRoles.Admin) == true;

    public string? IpAddress => Context?.Connection.RemoteIpAddress?.ToString();

    public string CorrelationId =>
        Context?.Items["CorrelationId"] as string
        ?? Context?.TraceIdentifier
        ?? Guid.NewGuid().ToString("N");
}

