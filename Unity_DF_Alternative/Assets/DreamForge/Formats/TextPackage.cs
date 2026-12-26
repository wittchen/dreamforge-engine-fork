// SPDX-License-Identifier: GPL-3.0-only
// The package of one game's German texts (docs/translation.md, "The package"): texte.txt as it is, locked with a key made
// from entries of the original's own RES files, all of which are needed. Written by tools/game_text, read by the game list.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using DreamForge.Core;

namespace DreamForge.Formats
{
    [NotOriginal(NotOriginalKind.Addition, "German texts the player can load; the original has them in English only")]
    public sealed class TextPackage
    {
        const string Magic = "DFTEXTPK";
        const int Version = 1;
        /// <summary>Mixed into the key, so that it fits nothing else. No secret: what keeps the texts locked is the original.</summary>
        const string KeyText = "DreamForge German texts 1";
        const int MaxNotice = 1 << 16, MaxEntries = 256;

        /// <summary>The key of the game the texts belong to (data-path.txt's).</summary>
        public string Game { get; private set; }
        /// <summary>What the translation is and under which terms, in plain text; it goes into the folder with it.</summary>
        public string Notice { get; private set; }
        /// <summary>The entries of the RES files whose raw bytes together open the package, in this order.</summary>
        public IReadOnlyList<(int Res, int Entry)> Entries { get; private set; }

        byte[] locked;

        /// <summary>Reads a package. Throws InvalidDataException when it is no whole package of this version.</summary>
        public static TextPackage Open(byte[] file)
        {
            using var r = new BinaryReader(new MemoryStream(file, false));
            try
            {
                if (Encoding.ASCII.GetString(r.ReadBytes(Magic.Length)) != Magic) throw new InvalidDataException("no package of German texts");
                int version = r.ReadUInt16();
                if (version != Version) throw new InvalidDataException($"a text package of version {version}; this program reads version {Version}");
                var package = new TextPackage { Notice = PackageLock.Text(r, MaxNotice), Game = PackageLock.Text(r, 64) };
                int count = r.ReadInt32();
                if (count < 1 || count > MaxEntries) throw new InvalidDataException($"{count} entries");
                var entries = new (int, int)[count];
                for (int i = 0; i < count; i++) entries[i] = (r.ReadByte(), r.ReadInt32());
                package.Entries = entries;
                int length = r.ReadInt32();
                if (length < PackageLock.Extra || length != file.Length - r.BaseStream.Position) throw new InvalidDataException("the package is cut off");
                package.locked = r.ReadBytes(length);
                return package;
            }
            catch (EndOfStreamException) { throw new InvalidDataException("the package ends inside its head"); }
            catch (ArgumentException e) { throw new InvalidDataException("the package's head holds broken text", e); }
        }

        /// <summary>The bytes of texte.txt; null when <paramref name="originals"/>, the raw bytes of <see cref="Entries"/>, aren't the ones it was locked with.</summary>
        public byte[] Read(IReadOnlyList<byte[]> originals)
        {
            byte[] packed = PackageLock.Unlock(locked, Key(Game, Entries, originals));
            if (packed == null) return null;
            using var deflate = new DeflateStream(new MemoryStream(packed, false), CompressionMode.Decompress);
            var texts = new MemoryStream();
            deflate.CopyTo(texts);
            return texts.ToArray();
        }

        /// <summary>The package of <paramref name="texts"/>, the bytes of texte.txt; the same input gives the same bytes.</summary>
        public static byte[] Write(string game, string notice, byte[] texts, IReadOnlyList<(int Res, int Entry)> entries, IReadOnlyList<byte[]> originals)
        {
            if (entries.Count < 1 || entries.Count > MaxEntries) throw new ArgumentException($"{entries.Count} entries");
            var packed = new MemoryStream();
            // 3 is SmallestSize, as in HdPackage.
            using (var deflate = new DeflateStream(packed, (CompressionLevel)3, true)) deflate.Write(texts, 0, texts.Length);
            byte[] locked = PackageLock.Lock(packed.ToArray(), Key(game, entries, originals));
            var all = new MemoryStream();
            using var w = new BinaryWriter(all);
            w.Write(Encoding.ASCII.GetBytes(Magic));
            w.Write((ushort)Version);
            foreach (string text in new[] { notice, game })
            {
                byte[] bytes = new UTF8Encoding(false).GetBytes(text);
                w.Write(bytes.Length); w.Write(bytes);
            }
            w.Write(entries.Count);
            foreach (var (res, entry) in entries) { w.Write((byte)res); w.Write(entry); }
            w.Write(locked.Length); w.Write(locked);
            return all.ToArray();
        }

        static byte[] Key(string game, IReadOnlyList<(int Res, int Entry)> entries, IReadOnlyList<byte[]> originals) =>
            PackageLock.Key(KeyText, game + "\0" + string.Concat(entries.Select((e, i) => $"RES{e.Res}\0{e.Entry}\0{originals[i].Length}\0")), originals.ToArray());
    }
}
