using Microsoft.Extensions.DependencyInjection;

namespace VoiceCloning.Application.Billing;

internal static class BillingDependencyInjection
{
    public static IServiceCollection AddBillingModule(this IServiceCollection services) =>
        services
            .AddScoped<IWalletCleanup>(sp => sp.GetRequiredService<IWalletRepository>())
            .AddScoped<WalletService>()
            .AddScoped<IWalletReader>(sp => sp.GetRequiredService<WalletService>())
            .AddScoped<ISignUpBonus>(sp => sp.GetRequiredService<WalletService>())
            .AddScoped<IPurchaseBilling>(sp => sp.GetRequiredService<WalletService>())
            .AddScoped<ISpeechBilling>(sp => sp.GetRequiredService<WalletService>())
            .AddScoped<SubscriptionService>()
            .AddScoped<ISubscriptionReader>(sp => sp.GetRequiredService<SubscriptionService>())
            .AddScoped<ISubscriptionCancellation>(sp => sp.GetRequiredService<SubscriptionService>())
            .AddScoped<ISubscriptionPayments>(sp => sp.GetRequiredService<SubscriptionService>())
            .AddScoped<IPlanService, PlanService>()
            .AddScoped<IWithdrawalService, WithdrawalService>()
            .AddScoped<IPurchaseNotifier, PurchaseNotifier>()
            .AddScoped<OrderService>()
            .AddScoped<IOrderService>(sp => sp.GetRequiredService<OrderService>())
            .AddScoped<IPaymentNotificationHandler>(sp => sp.GetRequiredService<OrderService>());
}
