// SPDX-License-Identifier: GPL-3.0-only
// The sources [PortedFrom] may name, each pinned to one exact file or commit (docs/architecture.md, "Provenance").
using System.Collections.Generic;

namespace DreamForge.Games
{
    /// <summary>One source of ported code: which game it is, and the exact file or commit its places refer to.</summary>
    public sealed class PortSource
    {
        /// <summary>The game whose program it is; null for a source of no game (the FM chip emulator).</summary>
        public readonly string Game;
        /// <summary>The commit, or "sha256:" and the program file's checksum.</summary>
        public readonly string Pin;
        /// <summary>
        /// True: the source is a program read by its machine code, so a place in it is an address ("0x000495dc") and
        /// nothing else. The names a reader gives its functions are his own and are not cited.
        /// </summary>
        public readonly bool ByAddress;

        public PortSource(string game, string pin, bool byAddress = false)
        {
            Game = game;
            Pin = pin;
            ByAddress = byAddress;
        }
    }

    public static class PortSources
    {
        /// <summary>By the id that <see cref="DreamForge.Core.PortedFromAttribute.Source"/> holds.</summary>
        public static readonly IReadOnlyDictionary<string, PortSource> All = new Dictionary<string, PortSource>
        {
            ["revenloft-re"] = new PortSource("Strahd's Possession", "10017b3"),
            // The German edition's two programs, where they differ from the English ones (StrahdGerman).
            ["strahd-de-code1"] = new PortSource("Strahd's Possession, German", "sha256:8cef7c7ab5361e9287fb22f920b016ad6d88d64348edac2cfcbb1adfeb045aa7", byAddress: true),
            ["strahd-de-code2"] = new PortSource("Strahd's Possession, German", "sha256:28b354cceea3001b68fae8d31bd239a80aeb7ee73854ba08b3f29a73bdc1ae9d", byAddress: true),
            // The game's second program, CODE.2 of the user's own copy: the checksum says which build the addresses are of.
            ["menzo-code2"] = new PortSource("Menzoberranzan", "sha256:4a4fa725dddea00cb62ff44f44c48999cf6ed4c899b16c21826e8141ec7fda96", byAddress: true),
            // Its first program, the character creation, of the same copy.
            ["menzo-code1"] = new PortSource("Menzoberranzan", "sha256:905590c145176f93cef1651eb6b34a2253758aea94e1a621205402f0b7e2bda9", byAddress: true),
            // Stone Prophet, version 1.1: its first program (the start and the films) and its second one (the game).
            ["prophet-code1"] = new PortSource("Stone Prophet", "sha256:004d042a70c620187ebbf3686d63bdbf7e8d2ffc35e1f20ffbac2f7d6126224a", byAddress: true),
            ["prophet-code2"] = new PortSource("Stone Prophet", "sha256:00e225ec8f141a8fdb72ff0547fe93b2ea3aabdb4ec3b59d9261a5268de9203e", byAddress: true),
            ["ymfm"] = new PortSource(null, "30a28718b39e9de98632a1b985ebdff4a1fd8196"),
        };
    }
}
