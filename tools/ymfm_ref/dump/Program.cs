// SPDX-License-Identifier: GPL-3.0-only
// "scripts <file>": the register scripts of OplChipTests as text (script <name> <2|3> <samples> <writes>, then one
// "<sample> <register> <value>" per write, register -1 = reset); "hashes": the C# port's hash per script, in the
// format ymref prints (tools/ymfm_ref/README.md).
using System;
using System.IO;
using System.Linq;
using DreamForge.Tests.Audio;

var scripts = OplChipTests.Scripts().ToList();
if (args.Length == 2 && args[0] == "scripts")
{
    using var w = new StreamWriter(args[1]) { NewLine = "\n" };
    foreach (var s in scripts)
    {
        w.WriteLine($"script {s.Name} {(s.Opl3 ? 3 : 2)} {s.Samples} {s.Writes.Count}");
        foreach (var x in s.Writes)
            w.WriteLine($"{x.At} {x.Register} {x.Value}");
    }
    return 0;
}
if (args.Length == 1 && args[0] == "hashes")
{
    foreach (var s in scripts)
        Console.WriteLine($"{s.Name} {OplChipTests.Render(s).Hash:x16}");
    return 0;
}
Console.Error.WriteLine("usage: scripts <file> | hashes");
return 2;
