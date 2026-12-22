using Microsoft.AspNetCore.Mvc;
using VoiceCloning.Api.Contracts;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;

namespace VoiceCloning.Api.Controllers;

[ApiController]
[Route("api/billing")]
public sealed class BillingController(OrderService orders, CurrentUser currentUser) : ControllerBase
{
    [HttpGet("packages")]
    public IReadOnlyList<TokenPackage> Packages() => orders.Packages;

    [HttpPost("orders")]
    public async Task<CheckoutResponse> CreateOrder(CreateOrderRequest request, CancellationToken ct)
    {
        var user = await currentUser.GetAsync(ct);
        if (user.IsGuest)
        {
            throw new AppException(ErrorKind.Unauthorized, "sign_in_required", "Sign in to buy tokens.");
        }

        if (!Url.IsLocalUrl(request.ReturnPath))
        {
            throw AppException.Validation("return_path_invalid", "The return path must be on this site.");
        }

        var returnUrl = new Uri(new Uri($"{Request.Scheme}://{Request.Host}"), request.ReturnPath);
        var checkout = await orders.CreateAsync(user.Id, request.PackageId, returnUrl, ct);
        return new CheckoutResponse(checkout.OrderId, checkout.Url);
    }

    /// <summary>Available only while test payments are enabled.</summary>
    [HttpPost("orders/{id:guid}/test-payment")]
    public async Task<NoContentResult> ConfirmTestPayment(Guid id, CancellationToken ct)
    {
        var user = await currentUser.GetAsync(ct);
        await orders.ConfirmTestPaymentAsync(id, user.Id, ct);
        return NoContent();
    }
}
