# Reference hashes of the OPL core from ymfm

The OPL core (`Unity_DF_Alternative/Assets/DreamForge/Audio/Opl/`) is a C# translation of ymfm's OPL2 and OPL3 parts.
`dotnet/DreamForge.Tests/Audio/OplChipTests.cs` renders eleven register scripts made in the test and compares an
FNV-1a 64 hash of the samples with the hash ymfm itself gives for the same script. This folder makes those reference
hashes. ymfm is not in this repository: it is compiled locally from the unchanged copy that revenloft-re keeps in
`src/thirdparty/ymfm` (commit `30a28718b39e9de98632a1b985ebdff4a1fd8196`, BSD-3-Clause, `LICENSES/ymfm.txt`), into
`build/`, which git ignores. revenloft-re itself is only read, never built or changed.

| File | What it is |
|---|---|
| `ymref.cpp` | Renders the scripts on ymfm's `ym3812` / `ymf262` behind revenloft-re's wrapper logic (`src/platform/audio/pfa_opl.cpp`) and prints `<name> <hash>` per script |
| `dump/` | Writes the scripts of `OplChipTests.Scripts()` as text (`scripts <file>`) or prints the C# port's hashes (`hashes`) |
| `opl-scripts.txt` | The eleven scripts as text: `script <name> <2\|3> <samples> <writes>`, then `<sample> <register> <value>` per write (register -1 = reset) |
| `expected.txt` | ymfm's hash per script; `OplChipTests.ScriptHashes` holds the same values |

Made on 20.12.2026 with Apple clang 21.0.0 on macOS (arm64).

## Steps, from the repository root

Needs a C++14 compiler and a local clone of revenloft-re (`<revenloft-re>` below). Runs without sound; throttle it like
every check (`taskpolicy -b nice -n 15` on macOS).

1. Only when `OplChipTests.Scripts()` changed: write the scripts anew.
   `tools/dotnet_lock.sh dotnet run -m:1 --project tools/ymfm_ref/dump -- scripts tools/ymfm_ref/opl-scripts.txt`
2. Copy ymfm into the ignored build folder:
   `mkdir -p tools/ymfm_ref/build/ymfm && cp <revenloft-re>/src/thirdparty/ymfm/*.h <revenloft-re>/src/thirdparty/ymfm/*.cpp <revenloft-re>/src/thirdparty/ymfm/*.ipp tools/ymfm_ref/build/ymfm/`
3. Compile (ymfm_opl.cpp also defines the Y8950 and OPL4, which need the ADPCM and PCM files to link):
   `clang++ -std=c++14 -O1 -w -I tools/ymfm_ref/build/ymfm tools/ymfm_ref/ymref.cpp tools/ymfm_ref/build/ymfm/ymfm_opl.cpp tools/ymfm_ref/build/ymfm/ymfm_adpcm.cpp tools/ymfm_ref/build/ymfm/ymfm_pcm.cpp -o tools/ymfm_ref/build/ymref`
4. Render: `tools/ymfm_ref/build/ymref tools/ymfm_ref/opl-scripts.txt > tools/ymfm_ref/expected.txt`
5. Compare with the port: `tools/dotnet_lock.sh dotnet run -m:1 --project tools/ymfm_ref/dump -- hashes | diff - tools/ymfm_ref/expected.txt`
   No output means the port gives ymfm's bits. A new or changed script's hash goes into `OplChipTests.ScriptHashes` only
   from `expected.txt`, never from the port.
