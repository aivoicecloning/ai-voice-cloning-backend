namespace VoiceCloning.Application.Billing;

/// <summary>What a person may do besides spending tokens. The defaults are for those who have not paid.</summary>
public sealed record PlanLimits
{
    public int Voices { get; init; } = 2;

    /// <summary>With the default one.</summary>
    public int Projects { get; init; } = 3;

    /// <summary>How many recordings can be made at the same time.</summary>
    public int ActiveJobs { get; init; } = 1;

    /// <summary>Several texts can be voiced by one request.</summary>
    public bool SeveralTexts { get; init; }

    /// <summary>The REST API and the MCP server.</summary>
    public bool Api { get; init; }

    /// <summary>How many voices can be trained in 30 days.</summary>
    public int Trainings { get; init; }

    public PlanLimits Join(PlanLimits other) => new()
    {
        Voices = Math.Max(Voices, other.Voices),
        Projects = Math.Max(Projects, other.Projects),
        ActiveJobs = Math.Max(ActiveJobs, other.ActiveJobs),
        SeveralTexts = SeveralTexts || other.SeveralTexts,
        Api = Api || other.Api,
        Trainings = Math.Max(Trainings, other.Trainings),
    };
}
