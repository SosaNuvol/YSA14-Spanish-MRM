using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

namespace Ysa14.Tests.Dsm;

/// <summary>
/// Keeps facades and controllers on DsmFlow. The raw DSM calls below either never print (so the outcome
/// never reaches the DSM logs) or skip the parent link that the analytics need.
/// </summary>
public class DsmRulesSourceTests
{
    private static readonly (Regex Pattern, string Use)[] Forbidden =
    [
        (new(@"\.InitWithCaller\("), "DsmFlow.Begin<T>(nameof(Class)) or HttpContext.BeginDsm<T>(nameof(Controller))"),
        (new(@"\.CaptureAndSetHeaders\("), "HttpContext.BeginDsm<T>(...)"),
        (new(@"\benvelope\.Success\("), "envelope.Succeed(...)"),
        (new(@"\.SetState\("), "envelope.Fail(code, message)"),
        (new(@"\.CaptureException\("), "envelope.Error(ex)"),
        (new(@"\.ReBase\("), "envelope.FailWith(child)"),
        (new(@"\.AddValidationErrors?\(|\.ApplyValidationErrors\("), "envelope.Invalid(...)"),
    ];

    [Fact]
    public void FacadesAndControllers_UseDsmFlow()
    {
        var root = FindSolutionFolder();
        var files = Directory.EnumerateFiles(Path.Combine(root, "Ysa14.Business", "Facades"), "*.cs", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(Path.Combine(root, "Ysa14.WebApi.Host", "Controllers"), "*.cs", SearchOption.AllDirectories));

        var violations = new List<string>();
        foreach (var file in files)
        {
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].TrimStart().StartsWith("//")) continue;
                foreach (var (pattern, use) in Forbidden)
                {
                    if (pattern.IsMatch(lines[i]))
                        violations.Add($"{Path.GetRelativePath(root, file)}:{i + 1} use {use}: {lines[i].Trim()}");
                }
            }
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    // Starts from this source file, not the build output: the deploy script builds the tests under
    // Deployments\prod\artifacts, which has no Ysa14.slnx above it.
    private static string FindSolutionFolder([CallerFilePath] string sourceFile = "")
    {
        for (var dir = new FileInfo(sourceFile).Directory; dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Ysa14.slnx"))) return dir.FullName;
        }
        throw new InvalidOperationException($"Could not find Ysa14.slnx above {sourceFile}.");
    }
}
