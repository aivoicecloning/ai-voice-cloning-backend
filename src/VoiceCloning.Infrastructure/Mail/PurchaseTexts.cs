using System.Text.Json;

namespace VoiceCloning.Infrastructure.Mail;

/// <summary>The words of the letters to buyers in the languages of the website, from PurchaseTexts.json.</summary>
internal sealed record PurchaseTexts(
    string Subject, string Intro, string Order, string Date, string Plan, string Tokens, string PerMonth, string Price,
    string Renews, string Agreed, string Withdraw, string Documents, string Seller,
    string WithdrawalSubject, string WithdrawalIntro, string Name, string Next)
{
    private const string Default = "en";

    private static readonly IReadOnlyDictionary<string, PurchaseTexts> All = Read();

    public static IEnumerable<string> Languages => All.Keys;

    /// <returns>The texts and the beginning of the paths of the website in the same language.</returns>
    public static (PurchaseTexts Texts, string PathPrefix) Find(string? locale) =>
        locale is not null && locale != Default && All.TryGetValue(locale, out var texts) ? (texts, $"/{locale}") : (All[Default], "");

    private static Dictionary<string, PurchaseTexts> Read()
    {
        using var file = typeof(PurchaseTexts).Assembly.GetManifestResourceStream("PurchaseTexts.json")!;
        return JsonSerializer.Deserialize<Dictionary<string, PurchaseTexts>>(file, JsonSerializerOptions.Web)!;
    }
}
