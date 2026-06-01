// DOC.1 — Per-service README generator.
//
// Walks `src/*Service/`, extracts:
//   • `<TargetFramework>` + `<PackageReference>` from the .csproj
//   • the last 5 rows in §9 of BHARAT_PIPELINE_TRACKER.md whose body mentions
//     the service name
// and writes `src/<ServiceName>/README.md` (overwrite).
//
// CI runs this on every PR via .github/workflows/docs-gen.yml; the workflow
// commits any drift back to the PR branch.
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

var rootArgIdx = Array.IndexOf(args, "--root");
var root = rootArgIdx >= 0 && rootArgIdx + 1 < args.Length
    ? Path.GetFullPath(args[rootArgIdx + 1])
    : Directory.GetCurrentDirectory();

var srcDir = Path.Combine(root, "src");
var trackerPath = Path.Combine(root, "BHARAT_PIPELINE_TRACKER.md");
var trackerText = File.Exists(trackerPath) ? File.ReadAllText(trackerPath) : string.Empty;

if (!Directory.Exists(srcDir))
{
    Console.Error.WriteLine($"src/ not found under {root}");
    return 1;
}

var written = 0;
foreach (var dir in Directory.EnumerateDirectories(srcDir).OrderBy(p => p))
{
    var name = Path.GetFileName(dir);
    if (!name.EndsWith("Service", StringComparison.Ordinal) &&
        !name.Equals("ApiGateway", StringComparison.Ordinal) &&
        !name.Equals("SharedLibrary", StringComparison.Ordinal)) continue;

    var csproj = Directory.EnumerateFiles(dir, "*.csproj").FirstOrDefault();
    if (csproj is null) continue;

    var doc = XDocument.Load(csproj);
    var ns  = doc.Root!.Name.Namespace;
    var tfm = doc.Descendants(ns + "TargetFramework").FirstOrDefault()?.Value ?? "(unknown)";
    var pkgs = doc.Descendants(ns + "PackageReference")
        .Select(p => $"- `{p.Attribute("Include")?.Value}` @ {p.Attribute("Version")?.Value ?? "(unspecified)"}")
        .ToList();

    var changelogRows = ExtractRecentChangelog(trackerText, name, take: 5);
    var sb = new StringBuilder();
    sb.AppendLine($"<!-- DOC.1 — auto-generated; edit via tools/DocsGen, not by hand. -->");
    sb.AppendLine($"# {name}");
    sb.AppendLine();
    sb.AppendLine($"_Target framework_: **{tfm}**");
    sb.AppendLine();
    sb.AppendLine("## Package references");
    if (pkgs.Count == 0) sb.AppendLine("_(none)_");
    else foreach (var p in pkgs) sb.AppendLine(p);
    sb.AppendLine();
    sb.AppendLine($"## Recent changelog (latest 5 mentions in `BHARAT_PIPELINE_TRACKER.md`)");
    if (changelogRows.Count == 0) sb.AppendLine("_(none yet)_");
    else foreach (var r in changelogRows) sb.AppendLine($"- {r}");
    sb.AppendLine();
    sb.AppendLine($"## Runbook");
    sb.AppendLine($"See [`docs/runbooks/{name.ToLowerInvariant()}.md`](../../docs/runbooks/{name.ToLowerInvariant()}.md).");

    var outPath = Path.Combine(dir, "README.md");
    File.WriteAllText(outPath, sb.ToString());
    written++;
    Console.WriteLine($"  wrote {Path.GetRelativePath(root, outPath)}");
}

Console.WriteLine($"DocsGen complete — {written} README(s) regenerated.");
return 0;

static List<string> ExtractRecentChangelog(string trackerText, string serviceName, int take)
{
    if (string.IsNullOrEmpty(trackerText)) return new();
    var rowRe = new Regex(@"^\| (20\d{2}-\d{2}-\d{2}) \|[^|]*\|[^|]*\| (.+?) \| .+\|$",
        RegexOptions.Multiline | RegexOptions.Compiled);
    var matches = rowRe.Matches(trackerText)
        .Where(m => m.Groups[2].Value.Contains(serviceName, StringComparison.OrdinalIgnoreCase))
        .Select(m => $"`{m.Groups[1].Value}` — {Truncate(m.Groups[2].Value, 240)}")
        .Take(take)
        .ToList();
    return matches;
}

static string Truncate(string s, int n) => s.Length <= n ? s : s[..n] + "…";
