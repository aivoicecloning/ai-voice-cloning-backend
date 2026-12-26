using System.Text.RegularExpressions;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Analytics;

namespace VoiceCloning.Application.Analytics;

public sealed record AnalyticsUsersFilter(string? User, string? Ip, string? Country, string? Tool);
