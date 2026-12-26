using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Billing;
using VoiceCloning.Domain.Identity;

namespace VoiceCloning.Application.Billing;

public interface IOrderService
{
    Task<IReadOnlyList<TokenPackage>> GetPackagesAsync(CancellationToken ct);
    Task<Checkout> CreateAsync(User user, NewOrder request, CancellationToken ct);
    Task<OrderView> GetAsync(Guid orderId, Guid userId, CancellationToken ct);
    Task ConfirmTestPaymentAsync(Guid orderId, Guid userId, CancellationToken ct);
}
