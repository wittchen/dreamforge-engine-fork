// SPDX-License-Identifier: GPL-3.0-only
// The way of a game's own texts into German (docs/translation.md), for Menzoberranzan and Stone Prophet:
//
//   game_text read GAME              lays the texts out: begriffe.txt (the names) and blatt-NN.txt (all else, scene by scene)
//   game_text check GAME [SHEET...]  measures and checks what is filled in, all of it or the sheets named; pruefung.txt says what
//   game_text build GAME             checks all and writes what is right to texte.txt, the file the game reads
//   game_text package GAME [FOLDER]  packs texte.txt for the players into FOLDER (default: where texte.txt lies), and checks it (Packing.cs)
//
// GAME: menzo or prophet. The game's files are found as the engine finds them (DREAMFORGE_DATA_PATH or data-path.txt at the
// repository's root) and only read. Everything else written lies in the folder beside the game's, named after it with "_de":
// the sheets in its folder arbeit, texte.txt in it. read never touches a file in which something was filled in. A nummern.txt
// beside begriffe.txt gives names by their number (Glossary.cs); all three commands read it, and it goes before begriffe.txt.
//
// The sheets hold the game's texts, the file and the package their translation: none goes into the repository. The output here is
// numbers only.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DreamForge.Formats;
using DreamForge.GameTextTool;
using DreamForge.Games;
using DreamForge.Simulation;

string[] games = { Menzoberranzan.Profile.Key, StoneProphet.Profile.Key };
if (args.Length < 2 || !games.Contains(args[1]) || args[0] != "check" && args.Length > (args[0] == "package" ? 3 : 2))
{
    Console.Error.WriteLine($"usage: game_text read|check|build|package {string.Join("|", games)}, check also with the sheets to check (blatt-03), package with the folder to write to");
    return 2;
}
string key = args[1];
for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
    if (File.Exists(Path.Combine(d.FullName, "tools", "game_text", "Program.cs")))
        DataPaths.HostCandidates = new[] { Path.Combine(d.FullName, DataPaths.FileName) };
string folder = DataPaths.GermanFolder(key, null);
if (folder == null) return Fail($"no folder of {key} in {DataPaths.FileName}");
if (args[0] == "package") return Packing.Run(key, folder, Path.GetFullPath(args.Length > 2 ? args[2] : folder)) is string problem ? Fail(problem) : 0;
string work = Path.Combine(folder, "arbeit"), list = Path.Combine(work, Glossary.FileName);
var catalog = new Catalog(key);
var sheets = Sheets.Split(catalog);

switch (args[0])
{
    case "read": return Read();
    case "check": return Check();
    case "build": return Build();
    default: return Fail($"no command {args[0]}");
}

string SheetPath(int k) => Path.Combine(work, $"blatt-{k + 1:00}.txt");

int Read()
{
    Directory.CreateDirectory(work);
    string terms = Glossary.Write(catalog, Glossary.FromStrahd(), out int names, out int filled);
    if (File.Exists(list)) Console.WriteLine($"{Glossary.FileName}: there already, left as it is");
    else
    {
        New(list, terms);
        Console.WriteLine($"{Glossary.FileName}: {names} names, {filled} of them filled in");
    }
    var glossary = new Glossary(list);
    int written = 0, renewed = 0, kept = 0;
    for (int k = 0; k < sheets.Count; k++)
    {
        string sheet = Sheets.Write(catalog, glossary, sheets[k], k + 1), path = SheetPath(k);
        if (!File.Exists(path)) { New(path, sheet); written++; }
        else if (File.ReadAllText(path) is var old && old != sheet && Sheets.WithoutTerms(old) == Sheets.WithoutTerms(sheet)) { DataPaths.WriteWhole(path, sheet); renewed++; }
        else kept++;
    }
    Console.WriteLine($"{sheets.Count} sheets: {written} written, {renewed} empty ones written anew with the list's terms, {kept} left as they are");
    for (int k = 0; k < sheets.Count; k++) Console.WriteLine($"  blatt-{k + 1:00}: {sheets[k].Sum(s => s.Texts.Count)} texts, {sheets[k].Sum(s => s.Length)} characters");
    void Count(string what, IEnumerable<string> texts) { var all = texts.ToList(); Console.WriteLine($"  {what}: {all.Count} texts, {all.Sum(s => s.Length)} characters"); }
    foreach (var (section, texts) in catalog.Names)
        Count(section, texts.SelectMany(x => section == Catalog.Items || section == Catalog.Figures ? new[] { x.English } : Enumerable.Repeat(x.English, x.Numbers.Count)));
    Count("conversations", catalog.Conversations.SelectMany(s => s.Texts).Select(x => x.English));
    Count("beside them, named by no script", catalog.Beside.Values.SelectMany(s => s.Texts).Select(x => x.English));
    foreach (var s in catalog.Others) Count(s.Title, s.Texts.Select(x => x.English));
    Count("credits and lines never shown, stay English", catalog.Stay.Select(catalog.StringOf));
    return 0;
}

Checker Examine(List<int> chosen)
{
    var checker = new Checker(catalog, new Glossary(list));
    if (chosen == null) checker.Names();
    Dictionary<string, string> german = new Dictionary<string, string>(), remarks = new Dictionary<string, string>();
    var some = chosen ?? Enumerable.Range(0, sheets.Count).ToList();
    foreach (int k in some) if (File.Exists(SheetPath(k))) Sheets.Read(SheetPath(k), german, remarks);
    checker.Texts(some.SelectMany(k => sheets[k]).ToList(), german, remarks);
    var report = new List<string> { $"# {catalog.Profile.Title}: Prüfung, {(chosen == null ? "alles" : string.Join(", ", args.Skip(2)))}", "", $"## Fehler ({checker.Problems.Count})" };
    report.AddRange(checker.Problems);
    report.AddRange(new[] { "", $"## Fehlt ({checker.Missing.Count})", string.Join(", ", checker.Missing.Select(x => x.Id)) });
    report.AddRange(new[] { "", $"## Gespräche, die deshalb ganz englisch bleiben ({checker.Held.Count})" });
    report.AddRange(checker.Held.Select(s => s.Title));
    report.AddRange(new[] { "", $"## Zum Ansehen ({checker.Notes.Count})" });
    report.AddRange(checker.Notes);
    Directory.CreateDirectory(work);
    DataPaths.WriteWhole(Path.Combine(work, "pruefung.txt"), string.Join("\n", report) + "\n");
    Console.WriteLine($"{key}: {checker.Good.Count} texts right, {checker.Problems.Count} problems, {checker.Missing.Count} missing, {checker.Held.Count} conversations held back, {checker.Notes.Count} to look at (pruefung.txt)");
    return checker;
}

int Check()
{
    List<int> chosen = null;
    if (args.Length > 2)
    {
        chosen = args.Skip(2).Select(a => Enumerable.Range(0, sheets.Count).Where(k => Path.GetFileName(SheetPath(k)).StartsWith(a + ".") || Path.GetFileName(SheetPath(k)) == a).DefaultIfEmpty(-1).First()).ToList();
        if (chosen.Contains(-1)) return Fail($"no such sheet; there are blatt-01 to blatt-{sheets.Count:00}");
    }
    var checker = Examine(chosen);
    return checker.Problems.Count + checker.Missing.Count == 0 ? 0 : 1;
}

int Build()
{
    var checker = Examine(null);
    var entries = checker.Entries();
    string text = GameTranslation.Write(key, entries);
    // the engine's own reading has to give every text back
    var read = GameTranslation.Parse(text, key);
    foreach (var e in entries.Where(e => e.Source != GameTranslation.Short))
        if (read.Of(e.Source, e.Number, catalog.OriginalOf(e)) != (e.German.Length > 0 ? e.German : catalog.OriginalOf(e))) return Fail($"{e.Source} {e.Number} doesn't come back from the file");
    DataPaths.WriteWhole(Path.Combine(folder, GameTranslation.FileName), text);
    Console.WriteLine($"{GameTranslation.FileName}: {entries.Count} lines, {entries.Count(e => e.German.Length == 0)} of them stay as in the original on purpose");
    return checker.Problems.Count + checker.Missing.Count == 0 ? 0 : 1;
}

static void New(string path, string text)
{
    using var to = new StreamWriter(new FileStream(path, FileMode.CreateNew), new System.Text.UTF8Encoding(false));
    to.Write(text);
}

static int Fail(string why)
{
    Console.Error.WriteLine("error: " + why);
    return 1;
}
