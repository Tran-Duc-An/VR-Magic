// Read-only exporter for Chivalry 2 data tables, curves and settings.
//   ChivExtract list   <folder> <regex>                     print matching package paths
//   ChivExtract export <folder> <outFolder> <patternsFile> [script]  write one JSON file per matching package
//                                                          (script: include the blueprint script stored in the file)
//   ChivExtract names  <folder> <regex> [pathRegex]         print packages whose name table matches, with the matching names
//   ChivExtract text   <folder> <outFolder> <regex>         save matching .ini files as text
//   ChivExtract table  <exported.json> <out.csv>            turn an exported data table into a CSV
//   ChivExtract diff   <known.csv> <new.csv> [out.csv]      compare every cell of known.csv with new.csv
// <folder> is the game's Paks folder, or a folder with loose .uasset files.
// It never writes to <folder>.
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
using CUE4Parse.Encryption.Aes;
using CUE4Parse.FileProvider;
using CUE4Parse.UE4.Objects.Core.Misc;
using CUE4Parse.UE4.Versions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length >= 3 && args[0] == "table") return Table(args[1], args[2]);
if (args.Length >= 3 && args[0] == "diff") return Diff(args[1], args[2], args.Length > 3 ? args[3] : null);
if (args.Length < 3 || (args[0] != "list" && args[0] != "export" && args[0] != "names" && args[0] != "text") || ((args[0] == "export" || args[0] == "text") && args.Length < 4))
{
    Console.Error.WriteLine("list <folder> <regex>  |  export <folder> <outFolder> <patternsFile>  |  table <json> <csv>  |  diff <known.csv> <new.csv> [out.csv]");
    return 2;
}

string folder = Path.GetFullPath(args[1]);
bool hasPaks = Directory.EnumerateFiles(folder, "*.pak").Any();
var provider = new DefaultFileProvider(new DirectoryInfo(folder),
    hasPaks ? SearchOption.TopDirectoryOnly : SearchOption.AllDirectories, new VersionContainer(EGame.GAME_UE4_25),
    StringComparer.OrdinalIgnoreCase);
provider.ReadScriptData = args[0] == "export" && args.Length > 4 && args[4] == "script";
provider.Initialize();
if (hasPaks)
{
#if LEGACY
    // Downloads the decompression DLLs next to the program if they are not there yet.
    CUE4Parse.Compression.ZlibHelper.Initialize(Path.Combine(AppContext.BaseDirectory, "zlib-ng2.dll"));
    CUE4Parse.Compression.OodleHelper.Initialize(Path.Combine(AppContext.BaseDirectory, "oodle-data-shared.dll"));
#endif
    // The community notes say the archives open with an all-zero key.
    int mounted = provider.SubmitKey(new FGuid(), new FAesKey("0x" + new string('0', 64)));
    mounted += provider.Mount();
    Console.Error.WriteLine($"Archives mounted: {provider.MountedVfs.Count}, waiting for a key: {provider.UnloadedVfs.Count}");
}
Console.Error.WriteLine($"Files visible: {provider.Files.Count}");
if (provider.Files.Count == 0) return 3;

var packages = provider.Files.Keys.Where(k => k.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase))
    .OrderBy(k => k, StringComparer.OrdinalIgnoreCase).ToList();

if (args[0] == "list")
{
    var rx = new Regex(args[2], RegexOptions.IgnoreCase);
    foreach (string p in packages.Where(p => rx.IsMatch(p))) Console.WriteLine(p);
    return 0;
}

if (args[0] == "names")
{
    // Property names, asset names and imports all stand in the header (.uasset or .umap) as plain text.
    var rx = new Regex(args[2], RegexOptions.IgnoreCase | RegexOptions.Compiled);
    var pathRx = args.Length > 3 ? new Regex(args[3], RegexOptions.IgnoreCase) : null;
    var token = new Regex(@"[A-Za-z0-9_/.\- ]{3,}", RegexOptions.Compiled);
    var files = provider.Files.Where(f => (f.Key.EndsWith(".uasset", StringComparison.OrdinalIgnoreCase) || f.Key.EndsWith(".umap", StringComparison.OrdinalIgnoreCase))
        && (pathRx == null || pathRx.IsMatch(f.Key))).ToList();
    var found = new System.Collections.Concurrent.ConcurrentBag<string>();
    int unreadable = 0;
    Parallel.ForEach(files, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, f =>
    {
        try
        {
            string header = Encoding.Latin1.GetString(f.Value.Read());
            if (!rx.IsMatch(header)) return;
            var names = token.Matches(header).Select(m => m.Value).Where(n => rx.IsMatch(n)).Distinct().OrderBy(n => n, StringComparer.Ordinal);
            found.Add(f.Key + "\t" + string.Join(" | ", names));
        }
        catch { Interlocked.Increment(ref unreadable); }
    });
    foreach (string hit in found.OrderBy(x => x, StringComparer.OrdinalIgnoreCase)) Console.WriteLine(hit);
    Console.Error.WriteLine($"Searched {files.Count}, unreadable {unreadable}, matching {found.Count}");
    return 0;
}

string outDir = Path.GetFullPath(args[2]);
if (outDir.StartsWith(folder, StringComparison.OrdinalIgnoreCase))
{
    Console.Error.WriteLine("Refusing to write inside the game folder.");
    return 2;
}
Directory.CreateDirectory(outDir);
if (args[0] == "text")
{
    var rx = new Regex(args[3], RegexOptions.IgnoreCase);
    foreach (var f in provider.Files.Where(f => f.Key.EndsWith(".ini", StringComparison.OrdinalIgnoreCase) && rx.IsMatch(f.Key)))
    {
        string file = Path.Combine(outDir, f.Key.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, f.Value.Read());
        Console.WriteLine(f.Key);
    }
    return 0;
}
var index = new StringBuilder("pattern,package,status,detail\n");
int ok = 0, failed = 0;
var done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
foreach (string line in File.ReadAllLines(args[3]).Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] != '#'))
{
    var rx = new Regex(line, RegexOptions.IgnoreCase);
    var hits = packages.Where(p => rx.IsMatch(p)).ToList();
    if (hits.Count == 0) { index.AppendLine($"{Csv(line)},,NO MATCH,"); Console.WriteLine($"NO MATCH  {line}"); }
    foreach (string p in hits.Where(done.Add))
    {
        try
        {
            string json = JsonConvert.SerializeObject(provider.LoadPackage(p).GetExports(), Formatting.Indented);
            string file = Path.Combine(outDir, Path.ChangeExtension(p, ".json").Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, json);
            index.AppendLine($"{Csv(line)},{Csv(p)},OK,{json.Length}");
            ok++;
        }
        catch (Exception e)
        {
            index.AppendLine($"{Csv(line)},{Csv(p)},FAILED,{Csv(e.GetBaseException().Message)}");
            Console.WriteLine($"FAILED  {p}: {e.GetBaseException().Message}");
            failed++;
        }
    }
}
File.WriteAllText(Path.Combine(outDir, "_index.csv"), index.ToString());
Console.WriteLine($"Exported {ok}, failed {failed}. See _index.csv");
return failed > 0 ? 1 : 0;

static string Csv(string s) => "\"" + s.Replace("\"", "\"\"").ReplaceLineEndings(" ") + "\"";

static int Table(string jsonFile, string csvFile)
{
    var rows = JArray.Parse(File.ReadAllText(jsonFile)).OfType<JObject>().Select(e => e["Rows"] as JObject).FirstOrDefault(x => x != null);
    if (rows == null) { Console.Error.WriteLine("No data table in this file."); return 3; }
    var columns = rows.Properties().SelectMany(p => ((JObject)p.Value).Properties().Select(c => c.Name)).Distinct().ToList();
    var csv = new StringBuilder("Row," + string.Join(",", columns.Select(Csv)) + "\n");
    foreach (var row in rows.Properties())
        csv.Append(Csv(row.Name)).Append(',').AppendJoin(',', columns.Select(c => Cell(row.Value[c]))).Append('\n');
    File.WriteAllText(csvFile, csv.ToString());
    Console.WriteLine($"{rows.Count} rows, {columns.Count} columns");
    return 0;
}

static string Cell(JToken? t) => t switch
{
    null => "",
    JValue { Type: JTokenType.Float } v => Math.Round((double)v, 4).ToString(CultureInfo.InvariantCulture),
    JValue v => Csv(Convert.ToString(v.Value, CultureInfo.InvariantCulture) ?? ""),
    _ => Csv(t.ToString(Formatting.None))
};

static int Diff(string knownFile, string newFile, string? outFile)
{
    var known = ReadCsv(knownFile);
    var fresh = ReadCsv(newFile);
    var report = new StringBuilder("Row,Column,Known,New,Result\n");
    int same = 0, changed = 0, missing = 0;
    foreach (var (row, cells) in known)
        foreach (var (column, before) in cells)
        {
            string? now = fresh.TryGetValue(row, out var other) && other.TryGetValue(column, out var value) ? value : null;
            bool equal = now != null && (now == before || (Num(now, out double a) && Num(before, out double b) && Math.Abs(a - b) < 0.0011));
            if (equal) { same++; continue; }
            if (now == null) missing++; else changed++;
            report.AppendLine($"{Csv(row)},{Csv(column)},{Csv(before)},{Csv(now ?? "")},{(now == null ? "MISSING" : "CHANGED")}");
        }
    if (outFile != null) File.WriteAllText(outFile, report.ToString()); else Console.Write(report);
    Console.WriteLine($"Same {same}, changed {changed}, missing {missing}");
    return 0;
}

static bool Num(string s, out double d) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d);

static Dictionary<string, Dictionary<string, string>> ReadCsv(string file)
{
    var lines = File.ReadAllLines(file).Where(l => l.Length > 0).Select(Split).ToList();
    return lines.Skip(1).ToDictionary(c => c[0], c => lines[0].Skip(1).Zip(c.Skip(1)).ToDictionary(x => x.First, x => x.Second));
}

static List<string> Split(string line)
{
    var cells = new List<string>();
    var cell = new StringBuilder();
    bool quoted = false;
    for (int i = 0; i < line.Length; i++)
    {
        char c = line[i];
        if (quoted && c == '"' && i + 1 < line.Length && line[i + 1] == '"') { cell.Append('"'); i++; }
        else if (c == '"') quoted = !quoted;
        else if (c == ',' && !quoted) { cells.Add(cell.ToString()); cell.Clear(); }
        else cell.Append(c);
    }
    cells.Add(cell.ToString());
    return cells;
}
