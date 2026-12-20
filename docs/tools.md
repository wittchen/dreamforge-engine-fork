# Tools

Tools for analysing the original games, checking the engine against them and preparing assets. None of them is needed to build or run the engine. Research as of 9 December 2026; all links checked then.

## Key findings

- **Strahd's Possession has a source reconstruction:** [eDOSmancer/revenloft-re](https://github.com/eDOSmancer/revenloft-re) (MIT). C and assembler source of `CODE.1` and `CODE.2` that the original Watcom tools build into byte-identical files, split into layers (core, platform, resources, engine, game), with tests. It is our reference for the original behaviour of Strahd. It plans a native port with improvements behind switches that are off by default.
  Building revenloft-re as a reference program needs the original Watcom C/C++32 10.0a and 9.5 (patches A and B); they are no longer sold and no legal download is known, and Open Watcom 2 builds only the DOS programs while every revenloft-re test needs the reference built with the original compilers. A native build on macOS fails (GNU linker scripts, game addresses below 2 GB; in a Linux container under Rosetta `MAP_32BIT` is ignored). On a real x86-64 Linux machine (Fedora) the 64-bit SDL program's memory needs are met: `tools/p32probe/p32probe.c`, built with `gcc -O0 -no-pie`, put its 768 MB `MAP_32BIT` arena and the image below 2 GB and exited 0 (December 2026), so there only the original compilers are missing. Without them the reference program, every revenloft-re test driver and both Linux builds (`HOST=1`, `SDL=1`) stop, as they need the verified reference; `make OW2=1` builds only DOS programs for DOSBox-X, not byte-identical. revenloft-re's audio tests are the exception: `make audio-test` builds its portable audio engine natively with gcc and clang (`tests/audio/audio.mk`), without Watcom. Comparisons with the original therefore run by hand in DOSBox and against revenloft-re's checked-in expected outputs (checked December 2026).
- **A second Strahd project,** [Hyperbog/RLOFT](https://github.com/Hyperbog/RLOFT), has no licence: read it, don't copy from it.
- **[rea](https://github.com/morluto/rea) can't read our programs:** its Ghidra backend rejects LE/LX files (DOS/4GW).
- **[retrokit](https://github.com/nautilusbits/retrokit) covers the gap:** a Ghidra 12.x toolkit for 32-bit DOS games with its own LE/LX loader, Watcom calling conventions, Watcom run-time signatures, Miles/AIL detection and an MCP server for AI agents.
- **Menzoberranzan and Stone Prophet can borrow Strahd's names:** all three games share one engine family, so a function matcher (BinDiff) should carry function names from the Strahd reconstruction over to the other two programs. Not tried yet.
- **The Miles sound system source is public:** [Wohlstand/ail32-sandbox](https://github.com/Wohlstand/ail32-sandbox), [Tronix286/AIL2](https://github.com/Tronix286/AIL2). No need to reverse-engineer the `A32*.DLL` drivers, XMI or `.BNK`. John Miles's release AIL 2.14 has been public domain since 26 May 2000 (revenloft-re `src/platform/audio/pfa_int.h`, which read the Tronix286 mirror). Among its files, `XMIDI.ASM` holds the music sequencer, `YAMAHA.INC` the FM driver for the OPL chips and `DMASOUND.ASM` the digital driver that plays Creative Voice files; revenloft-re's audio engine is written from what they describe, not translated from them, and its frequency, velocity and operator tables were checked byte for byte against the game's `A32*.DLL` (revenloft-re `docs/REFACTOR.md`). The fork's sound follows revenloft-re, see [formats/sound.md](formats/sound.md).
- **Strahd ships 16 AIL/32 drivers** (`A32*.DLL`, in both the install and the CD folder) and two for the Gravis Ultrasound (`GUSDIG32.DLL`, `GUSMID32.DLL`); the player picks the devices in the game's setup, which writes `SOUND.CFG`. After revenloft-re (`docs/REFACTOR.md`): FM music A32ADLIB and A32SBFM (OPL2), A32SP2FM (OPL3), A32SP1FM and A32PASFM (two OPL2 chips for stereo), A32PASOP and A32ALGFM; digital sound A32SBDG, A32SBPDG, A32PASDG and A32ALGDG; MT-32 and General MIDI A32MT32, GUSMID32 and A32ARXM. A32ARDG, A32SPKR and A32TANDY are in the folder too; revenloft-re's list doesn't name them (not checked). Which drivers M and P ship is not checked.
- **DOSBox-X has a debugger an agent can drive:** the Homebrew build includes the debugger, and [caiiiycuk/dosbox-x-mcp-server](https://github.com/caiiiycuk/dosbox-x-mcp-server) connects it to MCP.

## Tools by task

| Task | Tool | What for |
|---|---|---|
| Read the programs | [Ghidra](https://github.com/NationalSecurityAgency/ghidra) + [retrokit](https://github.com/nautilusbits/retrokit) | Disassembler and decompiler; retrokit adds LE loading, Watcom and MCP |
| | [ghidra-lx-loader](https://github.com/yetmorecode/ghidra-lx-loader) | Alternative LE/LX loader with Watcom ABI |
| | [GhiOWat](https://github.com/0xBEEEF/GhiOWat), [Open Watcom v2](https://github.com/open-watcom/open-watcom-v2) | Recognise Watcom library code; build test programs with the same compiler family |
| | [le_disasm](https://github.com/mefistotelis/le_disasm), [radare2](https://github.com/radareorg/radare2) | Second opinion on the disassembly |
| Match functions between games | [BinDiff](https://github.com/google/bindiff) + [BinExport](https://github.com/google/binexport) | Carry names from Strahd to Menzo and Stone Prophet |
| Let an agent read the programs | retrokit MCP, [GhidraMCP](https://github.com/LaurieWired/GhidraMCP), [ghidra-mcp](https://github.com/bethington/ghidra-mcp) | Decompile, rename, look up from Claude Code |
| Run and watch the original | [DOSBox-X](https://github.com/joncampbell123/dosbox-x) + [dosbox-x-mcp-server](https://github.com/caiiiycuk/dosbox-x-mcp-server) | Breakpoints, memory watch, memory dumps, CPU trace |
| | [dosbox-automation](https://github.com/dosbox-automation/dosbox-automation) + [dosbox-mcp](https://github.com/dosbox-automation/dosbox-mcp) | Scripted input, frame capture, memory search: reference pictures from the original |
| | [DOSBox Staging](https://github.com/dosbox-staging/dosbox-staging) | Play the original |
| Find game variables in memory | DOSBox-X `MEMDUMPBIN` + diff | Dump twice, compare |
| | [Bit Slicer](https://github.com/zorgiepoo/Bit-Slicer) (macOS), [PINCE](https://github.com/korcankaraokcu/PINCE), [scanmem](https://github.com/scanmem/scanmem) (Linux) | Memory scanners |
| Describe and diff binary files | [ImHex](https://github.com/WerWolv/ImHex) | Pattern language for saves and levels, file diff |
| | [Kaitai Struct](https://kaitai.io/) | Format descriptions that generate C# readers |
| | [Hex Fiend](https://github.com/HexFiend/HexFiend) | Fast Mac hex editor with diff |
| Music and sound | [libADLMIDI](https://github.com/Wohlstand/libADLMIDI), [OPL3 Bank Editor](https://github.com/Wohlstand/OPL3BankEditor) | Play XMI with the games' AIL banks; convert banks |
| | [ymfm](https://github.com/aaronsgiles/ymfm), [Nuked-OPL3](https://github.com/nukeykt/Nuked-OPL3), [NukedOpl (C#)](https://github.com/SaxxonPike/NukedOpl) | OPL emulation for the engine |
| | [ScummVM Miles drivers](https://github.com/scummvm/scummvm/blob/master/audio/miles_adlib.cpp), [XMI format](https://moddingwiki.shikadi.net/wiki/XMI_Format) | How others play Miles music |
| | [Munt](https://github.com/munt/munt), [MeltySynth](https://github.com/sinshu/meltysynth) | MT-32 emulation; SoundFont synth in C# |
| Upscale sprites and textures | [chaiNNer](https://github.com/chaiNNer-org/chaiNNer) + [OpenModelDB](https://openmodeldb.info/) | Batch upscaling with alpha-aware models, Apple Silicon (MPS) and AMD (ROCm, NCNN). On AMD, NCNN runs but gives some non-NVIDIA users black pictures; PyTorch with ROCm only by manual setup |
| | `tools/hd_upscale.py` with PyTorch's ROCm build | AMD route for the repository's own upscaler: PyTorch for ROCm keeps the `torch.cuda` interface; written and run on CUDA, not measured on AMD yet. See [hd-textures.md](hd-textures.md#amd-gpus-rocm) |
| | [Upscayl](https://github.com/upscayl/upscayl), [Real-ESRGAN](https://github.com/xinntao/Real-ESRGAN) | Simpler alternatives; Upscayl and Real-ESRGAN-ncnn-vulkan have four built-in models, others need an NCNN conversion |
| Redraw with an image model | [ComfyUI](https://github.com/Comfy-Org/ComfyUI) on ROCm | SDXL + Tile ControlNet, SeedVR2; batches over HTTP. See [hd-textures.md](hd-textures.md#redrawing-with-an-image-model-comfyui) |
| | xBRZ (in DOSBox-X) | Non-AI baseline |
| Compare pictures | [odiff](https://github.com/dmtrKovalenko/odiff), [pixelmatch](https://github.com/mapbox/pixelmatch) | Original frame against engine frame |
| Unity | [Unity Test Framework](https://docs.unity3d.com/Packages/com.unity.test-framework@latest), [Unity-MCP](https://github.com/CoplayDev/unity-mcp) | Tests; let an agent drive the editor |

## Projects to learn from

| Project | Why |
|---|---|
| [revenloft-re](https://github.com/eDOSmancer/revenloft-re) | Strahd source, layer split, platform interface, tests |
| [LoftRES](https://github.com/LaZar00/LoftRES), [LoftANM](https://github.com/LaZar00/LoftANM) | RES and ANM tools for the Ravenloft games |
| [Daggerfall Unity](https://github.com/Interkarma/daggerfall-unity) | Unity remake of a DOS RPG that reads the player's own data |
| [The Force Engine](https://github.com/luciusDXL/TheForceEngine) | Modern engine for a DOS game: resolution, mods |
| [Syndicate Wars port](https://github.com/swfans/swars), [OpenDUNE](https://github.com/OpenDUNE/OpenDUNE) | Watcom/DOS programs turned into portable source |
| [ScummVM Kyra engine](https://github.com/scummvm/scummvm/tree/master/engines/kyra) | Clean remake of a grid dungeon crawler (Eye of the Beholder) |

## Left out

- Paid: IDA Pro, Binary Ninja, 010 Editor, Topaz Gigapixel.
- [rea](https://github.com/morluto/rea): no LE support (see above).

## Open questions

- Does retrokit's LE loader handle `CODE.1` and `CODE.2` as they ship, bound to DOS/4GW?
- Does the BinDiff export work with the current Ghidra 12 release?
- Which upscaling model works best on the games' sprites and textures? Needs a trial; candidates and the trial run are in [hd-textures.md](hd-textures.md#choosing-a-model).
