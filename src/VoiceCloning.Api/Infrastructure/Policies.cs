namespace VoiceCloning.Api.Infrastructure;

internal static class Policies
{
    public const string Admin = "admin";
    public const string Read = "api-read";
    public const string Create = "api-create";
    public const string Library = "api-library";
    public const string Manage = "api-manage";

    /// <summary>For stopping work: either the creator of new work or a library manager may do it.</summary>
    public const string Control = "api-control";

    /// <summary>Limits what costs us money, disk space or processor time: new guests, uploads and new recordings.</summary>
    public const string Expensive = "expensive";
    public const string Analytics = "analytics";
}
