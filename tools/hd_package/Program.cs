// SPDX-License-Identifier: GPL-3.0-only
// Packs a game's finished HD pictures into the package the game list offers as "Get HD pictures" (docs/hd-textures.md,
// "Package format"), and checks it:
//
//   hd_package GAME HD_FOLDER OUT_FOLDER     GAME: strahd, menzo or prophet; HD_FOLDER: with RES0 ... RES8 in it
//
// It takes every RES<n>/<picture>.png of HD_FOLDER, locks it with the raw bytes of its entry in the player's own RES<n>
// (the game's folders as the engine finds them: DREAMFORGE_DATA_PATH or data-path.txt at the repository's root) and
// writes OUT_FOLDER/<the file the game's profile names>. Then it unpacks the package into a temporary folder with the
// engine's own code and compares every picture with the file it came from: size, transparency and each visible point.
// The last line is the entry for the game's profile (GameProfile.HdPictures). Exit code 0 only when all of it is right.
//
// The package holds game art, though locked: it never goes into the repository.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using DreamForge.Formats;
using DreamForge.Games;
using DreamForge.HdPackageTool;
using DreamForge.Simulation;

if (args.Length != 3)
{
    Console.Error.WriteLine("usage: hd_package GAME HD_FOLDER OUT_FOLDER");
    return 2;
}
string key = args[0], hdFolder = Path.GetFullPath(args[1]), outFolder = Path.GetFullPath(args[2]);
var profile = GameProfile.All.FirstOrDefault(p => p.Key == key);
if (profile?.HdPictures == null) return Fail($"no game \"{key}\" with an HD package; there are {string.Join(", ", GameProfile.All.Where(p => p.HdPictures != null).Select(p => p.Key))}");
if (!Directory.Exists(hdFolder)) return Fail("no such HD folder");

for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
    if (File.Exists(Path.Combine(d.FullName, "tools", "hd_package", "Program.cs")))
        DataPaths.HostCandidates = new[] { Path.Combine(d.FullName, DataPaths.FileName) };

// ---- pack ----

var pictures = new List<HdPackage.Locked>();
var sources = new List<(int Res, string Name, string File)>();
long pngs = 0;
int rgba = 0;
for (int res = 0; res <= 9; res++)
{
    string folder = Path.Combine(hdFolder, "RES" + res);
    if (!Directory.Exists(folder)) continue;
    string path = DataPaths.Resolve(key, "RES" + res, null, out _);
    if (path == null) return Fail($"the game's RES{res} isn't found (data-path.txt)");
    var original = ResFile.Open(path);
    foreach (string file in Directory.EnumerateFiles(folder).OrderBy(f => f, StringComparer.Ordinal))
    {
        string name = Path.GetFileName(file);
        if (!HdPackage.IsPictureName(name, out int entry)) { Console.WriteLine($"left out, no picture's name: RES{res}/{name}"); continue; }
        if (entry >= original.Entries.Count) return Fail($"RES{res}/{name}: the game's RES{res} has no such entry");
        byte[] png = File.ReadAllBytes(file);
        byte[] points = Read(png, out int w, out int h);
        var picture = HdPicture.FromRgba(w, h, points);
        if (picture.Colours == null) rgba++;
        pictures.Add(HdPackage.Lock(key, res, name, picture, original.ReadEntry(original.Entries[entry])));
        sources.Add((res, name, file));
        pngs += png.Length;
    }
}
if (pictures.Count == 0) return Fail("no pictures there");
Directory.CreateDirectory(outFolder);
string package = Path.Combine(outFolder, profile.HdPictures.File);
using (var to = File.Create(package)) HdPackage.Write(to, key, Notice.Of(profile), pictures);
byte[] sha;
using (var from = File.OpenRead(package)) sha = SHA256.HashData(from);
var info = new HdPackageInfo { Release = profile.HdPictures.Release, File = profile.HdPictures.File, Size = new FileInfo(package).Length, Sha256 = Convert.ToHexStringLower(sha), Pictures = pictures.Count };
Console.WriteLine($"{key}: {info.Pictures} pictures ({rgba} of them as RGBA), {pngs / 1e6:0.0} MB as PNG files, {info.Size / 1e6:0.0} MB as {info.File}");

// ---- check ----

string temp = Path.Combine(Path.GetTempPath(), "dreamforge-hd-package-" + Guid.NewGuid().ToString("N"));
try
{
    var result = HdInstall.Unpack(package, info, key, temp);
    if (result.Written != info.Pictures) return Fail($"only {result.Written} pictures came out, {result.NotMatching} didn't fit the original");
    long unpacked = 0;
    int wrong = 0;
    foreach (var (res, name, file) in sources)
    {
        byte[] after = File.ReadAllBytes(Path.Combine(temp, "RES" + res, name));
        unpacked += after.Length;
        string difference = Compare(File.ReadAllBytes(file), after);
        if (difference == null) continue;
        wrong++;
        Console.WriteLine($"RES{res}/{name}: {difference}");
    }
    if (wrong > 0) return Fail($"{wrong} pictures came out different");
    if (!HdInstall.Look(temp, info).InPlace) return Fail("the unpacked folder doesn't count as complete");
    Console.WriteLine($"{key}: all {result.Written} came out the same, point by point; {unpacked / 1e6:0.0} MB as PNG files");
}
finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
Console.WriteLine($"HdPictures = new HdPackageInfo {{ Release = \"{info.Release}\", File = \"{info.File}\", Size = {info.Size}, Sha256 = \"{info.Sha256}\", Pictures = {info.Pictures} }},");
return 0;

static int Fail(string why)
{
    Console.Error.WriteLine("error: " + why);
    return 1;
}

static byte[] Read(byte[] png, out int w, out int h) => PngReader.Rgba(png, out w, out h);

// Null when the two show the same: the colour under a wholly transparent point may differ.
static string Compare(byte[] before, byte[] after)
{
    byte[] a = Read(before, out int w, out int h), b = Read(after, out int w2, out int h2);
    if (w != w2 || h != h2) return $"{w2} x {h2} instead of {w} x {h}";
    for (int i = 0; i < a.Length; i += 4)
        if (a[i + 3] != b[i + 3] || (a[i + 3] != 0 && (a[i] != b[i] || a[i + 1] != b[i + 1] || a[i + 2] != b[i + 2])))
            return $"point {i / 4 % w},{i / 4 / w} differs";
    return null;
}
