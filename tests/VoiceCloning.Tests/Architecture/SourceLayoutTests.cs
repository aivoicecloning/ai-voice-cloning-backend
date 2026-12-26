using System.Text.RegularExpressions;
using VoiceCloning.Application.Common;
using VoiceCloning.Infrastructure.Persistence;

namespace VoiceCloning.Tests.Architecture;

/// <summary>Keeps every type in its own file and interfaces apart from implementations, see docs/architecture.md.</summary>
public sealed partial class SourceLayoutTests
{
    private const string Application = "VoiceCloning.Application";

    private static readonly Source[] Sources = ReadSources();

    /// <param name="Path">Begins with the project and has forward slashes.</param>
    private sealed record Source(string Path, (string Kind, string Name)[] Types)
    {
        public string Name => System.IO.Path.GetFileNameWithoutExtension(Path);
        public bool IsApplication => Path.StartsWith(Application + "/", StringComparison.Ordinal);
        public bool IsAbstraction => Path.Contains("/Abstractions/", StringComparison.Ordinal);
        public bool IsPort => Path.Contains("/Abstractions/Ports/", StringComparison.Ordinal);
    }

    /// <summary>Namespaces are file-scoped, so only top-level types begin in the first column.</summary>
    [GeneratedRegex(@"^(?:(?:public|internal|file|static|sealed|abstract|partial|readonly|unsafe|ref)\s+)*(class|interface|record(?:\s+(?:class|struct))?|enum|struct|delegate\s+\S+)\s+([A-Za-z_]\w*)", RegexOptions.Multiline)]
    private static partial Regex Declaration();

    [Fact]
    public void Every_file_has_one_type_and_its_name()
    {
        Assert.All(Sources, source => Assert.True(source.Types.Length <= 1,
            $"{source.Path} has several types, give each its own file: {string.Join(", ", source.Types.Select(t => t.Name))}"));
        Assert.All(Sources.Where(s => s.Types.Length == 1 && s.Name is not ("Program" or "DependencyInjection")), source =>
            Assert.True(source.Types[0].Name == source.Name, $"{source.Path} contains {source.Types[0].Name}, name the file after it"));
    }

    [Fact]
    public void Application_keeps_interfaces_and_nothing_else_in_Abstractions()
    {
        var types = Sources.Where(s => s.IsApplication).SelectMany(s => s.Types, (source, type) => (source, type)).ToArray();
        Assert.Contains(types, t => t.type.Kind == "interface");
        Assert.All(types, t => Assert.True(t.type.Kind == "interface" == t.source.IsAbstraction,
            t.source.IsAbstraction
                ? $"{t.source.Path} is not an interface, move it out of Abstractions"
                : $"{t.source.Path} is an interface, move it to Abstractions"));
    }

    [Fact]
    public void Only_interfaces_that_Infrastructure_implements_are_ports()
    {
        var ports = typeof(AppDbContext).Assembly.GetTypes().Where(t => t.IsClass).SelectMany(t => t.GetInterfaces())
            .Where(i => i.Assembly == typeof(IUnitOfWork).Assembly).Select(i => i.Name).ToHashSet();
        Assert.NotEmpty(ports);
        // Common is not divided: its few abstractions serve all modules.
        var interfaces = Sources.Where(s => s.IsAbstraction && !s.Path.StartsWith($"{Application}/Common/", StringComparison.Ordinal));
        Assert.All(interfaces, source => Assert.True(source.IsPort == ports.Contains(source.Name),
            source.IsPort
                ? $"{source.Path} is not implemented by Infrastructure, move it out of Ports"
                : $"{source.Path} is implemented by Infrastructure, move it to Ports"));
    }

    private static Source[] ReadSources()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null && !File.Exists(Path.Combine(folder.FullName, "VoiceCloning.slnx"))) folder = folder.Parent;
        var root = Path.Combine(folder?.FullName ?? throw new InvalidOperationException("VoiceCloning.slnx is not found"), "src");

        string[] projects = [Application, "VoiceCloning.Api", "VoiceCloning.Infrastructure"];
        var sources = projects
            .SelectMany(p => Directory.EnumerateFiles(Path.Combine(root, p), "*.cs", SearchOption.AllDirectories))
            .Select(file => (file, path: Path.GetRelativePath(root, file).Replace('\\', '/')))
            .Where(f => !f.path.Split('/').Any(part => part is "bin" or "obj" or "Migrations"))
            .Select(f => new Source(f.path, [.. Declaration().Matches(File.ReadAllText(f.file))
                .Select(m => (m.Groups[1].Value, m.Groups[2].Value))]))
            .ToArray();
        Assert.All(projects, p => Assert.Contains(sources, s => s.Path.StartsWith(p + "/", StringComparison.Ordinal)));
        return sources;
    }
}
