using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using VoiceCloning.Api.Contracts;
using VoiceCloning.Api.Infrastructure;
using VoiceCloning.Application.Billing;
using VoiceCloning.Application.Common;

namespace VoiceCloning.Api.Controllers;

[ApiController]
[Route("api/billing")]
public sealed class BillingController(IOrderService orders, ICurrentUser currentUser) : ControllerBase
{
    private const int MaxNotificationBytes = 64 * 1024;

    [HttpGet("packages")]
    [ResponseCache(Duration = 300)]
    public Task<IReadOnlyList<TokenPackage>> Packages(CancellationToken ct) => orders.GetPackagesAsync(ct);

    /// <summary>The buyer is taken from the session and the price from the settings, never from the request.</summary>
    [HttpPost("orders")]
    [EnableRateLimiting(Policies.Expensive)]
    public async Task<CheckoutResponse> CreateOrder(CreateOrderRequest request, CancellationToken ct)
    {
        var user = await currentUser.GetSignedInAsync(ct);
        if (!Url.IsLocalUrl(request.ReturnPath))
        {
            throw AppException.Validation("return_path_invalid", "The return path must be on this site.");
        }

        var returnUrl = new Uri(new Uri($"{Request.Scheme}://{Request.Host}"), request.ReturnPath);
        var checkout = await orders.CreateAsync(
            user, new NewOrder(request.PackageId, request.Currency, request.Email, request.Locale, request.PromoCode, returnUrl, request.TermsVersion, request.Agreement), ct);
        return new CheckoutResponse(checkout.OrderId, checkout.Url);
    }

    /// <summary>Asked by the website when the buyer has come back from the payment page.</summary>
    [HttpGet("orders/{id:guid}")]
    public async Task<OrderView> GetOrder(Guid id, CancellationToken ct) =>
        await orders.GetAsync(id, (await currentUser.GetSignedInAsync(ct)).Id, ct);

    /// <summary>Purchases of the last days, which the buyer can withdraw from.</summary>
    [HttpGet("orders")]
    public async Task<IReadOnlyList<PurchaseView>> ListPurchases([FromServices] IWithdrawalService withdrawals, CancellationToken ct) =>
        await withdrawals.ListAsync((await currentUser.GetSignedInAsync(ct)).Id, ct);

    /// <summary>Withdraws from the contract. The confirmation comes by email, the money is returned by the seller.</summary>
    [HttpPost("orders/{id:guid}/withdrawal")]
    [EnableRateLimiting(Policies.Expensive)]
    public async Task<NoContentResult> Withdraw(
        Guid id, WithdrawalRequest request, [FromServices] IWithdrawalService withdrawals, CancellationToken ct)
    {
        await withdrawals.WithdrawAsync(id, await currentUser.GetSignedInAsync(ct), request.Name, request.Email, ct);
        return NoContent();
    }

    /// <summary>Stops the payments. The tokens stay until the end of the paid time.</summary>
    [HttpDelete("subscription")]
    [EnableRateLimiting(Policies.Expensive)]
    public async Task<NoContentResult> CancelSubscription(
        [FromServices] ISubscriptionCancellation subscriptions, CancellationToken ct)
    {
        await subscriptions.CancelAsync((await currentUser.GetSignedInAsync(ct)).Id, ct);
        return NoContent();
    }

    /// <summary>Available only while test payments are enabled.</summary>
    [HttpPost("orders/{id:guid}/test-payment")]
    public async Task<NoContentResult> ConfirmTestPayment(Guid id, CancellationToken ct)
    {
        var user = await currentUser.GetSignedInAsync(ct);
        await orders.ConfirmTestPaymentAsync(id, user.Id, ct);
        return NoContent();
    }

    /// <summary>Notifications of the payment gateway.</summary>
    [HttpPost("notifications")]
    [RequestSizeLimit(MaxNotificationBytes)]
    public async Task<IActionResult> Notify(
        [FromServices] IPaymentNotificationReader reader, [FromServices] IPaymentNotificationHandler handler,
        CancellationToken ct)
    {
        using var stream = new StreamReader(Request.Body, Encoding.UTF8);
        var body = await stream.ReadToEndAsync(ct);
        var result = reader.Read(body, Request.Headers["X-Gateway-Timestamp"], Request.Headers["X-Gateway-Signature"]);
        if (result.Status == NotificationStatus.Unauthenticated)
        {
            return Unauthorized();
        }

        if (result.Status == NotificationStatus.Malformed)
        {
            return BadRequest();
        }

        if (result.Notification is { } notification)
        {
            await handler.HandleAsync(notification, ct);
        }

        return NoContent();
    }
}
