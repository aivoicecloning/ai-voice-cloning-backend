using System.Text.RegularExpressions;
using VoiceCloning.Application.Common;
using VoiceCloning.Domain.Analytics;

namespace VoiceCloning.Application.Analytics;

public sealed record AnalyticsUsersSummary(
    IReadOnlyList<AnalyticsUserRow> Rows, int Total, IReadOnlyList<NamedCount> Countries,
    IReadOnlyList<NamedCount> Tools);
