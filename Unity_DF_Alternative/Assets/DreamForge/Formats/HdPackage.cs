// SPDX-License-Identifier: GPL-3.0-only
// The HD package of one game (docs/hd-textures.md, "Package format"): finished HD pictures, each locked with a key made
// from the raw bytes of the original's own RES entry, so without the original no picture comes out. Written by
// tools/hd_package, read by the game list. Reader and writer are here, side by side.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using DreamForge.Core;

namespace DreamForge.Formats
{
    /// <summary>One picture of a package's directory.</summary>
    public sealed class HdPackageEntry
    {
        /// <summary>The number of the RES file, 0 to 9.</summary>
        public int Res;
        /// <summary>The entry in the RES file whose raw bytes unlock the picture.</summary>
        public int Entry;
        /// <summary>The file name in the HD folder's RES folder: "19.png", "7_0.png" or "1008_p15.png".</summary>
        public string Name;
        /// <summary>Where the locked picture lies in the package.</summary>
        public long Offset;
        public int Length;

        public string ResName => "RES" + Res;
    }

    [NotOriginal(NotOriginalKind.Addition, "HD pictures the player can load; the original has only its own art")]
    public sealed class HdPackage
    {
        const string Magic = "DFHDPACK";
        const int Version = 1;
        /// <summary>Mixed into every key, so that keys made here fit nothing else. No secret: what keeps a picture locked is the original's entry.</summary>
        const string KeyText = "DreamForge HD picture 1";
        const int IvSize = 16, CheckSize = 32, MaxNotice = 1 << 16, MaxPictures = 1 << 16, MaxLocked = 1 << 26;

        // The RES number and nothing but digits, so that a name can't lead out of the folder. \z, not $: that would allow a line break.
        static readonly Regex NameForm = new Regex(@"\A(0|[1-9][0-9]{0,4})(_p?(0|[1-9][0-9]{0,4}))?\.png\z", RegexOptions.CultureInvariant);

        /// <summary>The key of the game the pictures belong to (data-path.txt's).</summary>
        public string Game { get; private set; }
        /// <summary>Whose work is in the pictures and under which licence, in plain text; it goes into the HD folder with them.</summary>
        public string Notice { get; private set; }
        public IReadOnlyList<HdPackageEntry> Entries { get; private set; }

        Stream from;

        /// <summary>Whether <paramref name="name"/> is a picture's file name in a RES folder; <paramref name="entry"/> is the RES entry it starts with.</summary>
        public static bool IsPictureName(string name, out int entry)
        {
            entry = -1;
            var m = NameForm.Match(name ?? "");
            return m.Success && int.TryParse(m.Groups[1].Value, out entry);
        }

        // ---- reading ----

        /// <summary>
        /// Reads the directory of the package in <paramref name="from"/>, which stays open for <see cref="Read"/>. Throws
        /// InvalidDataException when it is no whole package of this version or names a file outside the RES folders.
        /// </summary>
        public static HdPackage Open(Stream from)
        {
            var package = new HdPackage { from = from };
            from.Position = 0;
            using var r = new BinaryReader(from, new UTF8Encoding(false, true), true);
            try
            {
                if (Encoding.ASCII.GetString(r.ReadBytes(Magic.Length)) != Magic) throw new InvalidDataException("no HD package");
                int version = r.ReadUInt16();
                if (version != Version) throw new InvalidDataException($"an HD package of version {version}; this program reads version {Version}");
                package.Notice = Text(r, MaxNotice);
                package.Game = Text(r, 64);
                int count = r.ReadInt32();
                if (count < 0 || count > MaxPictures) throw new InvalidDataException($"{count} pictures");
                var entries = new List<HdPackageEntry>(count);
                var names = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < count; i++)
                {
                    var e = new HdPackageEntry { Res = r.ReadByte(), Name = Text(r, 32), Offset = r.ReadInt64(), Length = r.ReadInt32() };
                    if (e.Res > 9 || !IsPictureName(e.Name, out e.Entry)) throw new InvalidDataException($"picture {i} has a name that isn't allowed");
                    if (!names.Add(e.ResName + "/" + e.Name)) throw new InvalidDataException($"{e.ResName}/{e.Name} is there twice");
                    if (e.Length < IvSize + CheckSize || e.Length > MaxLocked || e.Offset < 0 || e.Offset > from.Length - e.Length)
                        throw new InvalidDataException($"{e.ResName}/{e.Name} lies outside the package");
                    entries.Add(e);
                }
                package.Entries = entries;
            }
            catch (EndOfStreamException) { throw new InvalidDataException("the package ends inside its directory"); }
            catch (ArgumentException e) { throw new InvalidDataException("the package's directory holds broken text", e); }
            return package;
        }

        static string Text(BinaryReader r, int most)
        {
            int n = r.ReadInt32();
            if (n < 0 || n > most) throw new InvalidDataException($"a text of {n} bytes");
            var bytes = r.ReadBytes(n);
            if (bytes.Length != n) throw new EndOfStreamException();
            return new UTF8Encoding(false, true).GetString(bytes);
        }

        /// <summary>
        /// Unlocks one picture with <paramref name="original"/>, the raw bytes of its RES entry (<see cref="ResFile.ReadEntry"/>).
        /// Null when they aren't the ones it was locked with (another edition of the game) or the picture is damaged.
        /// </summary>
        public HdPicture Read(HdPackageEntry e, byte[] original)
        {
            var locked = new byte[e.Length];
            from.Position = e.Offset;
            for (int got = 0; got < locked.Length;)
            {
                int n = from.Read(locked, got, locked.Length - got);
                if (n <= 0) throw new EndOfStreamException();
                got += n;
            }
            byte[] packed = Unlock(locked, Key(Game, e, original));
            return packed == null ? null : Unpack(packed);
        }

        // ---- writing ----

        /// <summary>A picture for <see cref="Write"/>, already locked (<see cref="Lock"/>), so that a whole game's needn't be in memory unpacked.</summary>
        public sealed class Locked
        {
            internal HdPackageEntry Entry;
            internal byte[] Bytes;
        }

        /// <summary>Packs and locks the picture for "RES<paramref name="res"/>/<paramref name="name"/>" with the raw bytes of its RES entry.</summary>
        public static Locked Lock(string game, int res, string name, HdPicture picture, byte[] original)
        {
            if (res < 0 || res > 9 || !IsPictureName(name, out int entry)) throw new ArgumentException($"RES{res}/{name} is no picture's name");
            if (original == null || original.Length == 0) throw new ArgumentException($"RES{res}/{name}: its entry in the original is empty, so nothing could lock it");
            var e = new HdPackageEntry { Res = res, Entry = entry, Name = name };
            byte[] bytes = Lock(Pack(picture), Key(game, e, original));
            e.Length = bytes.Length;
            return new Locked { Entry = e, Bytes = bytes };
        }

        /// <summary>Writes a package. The same pictures give the same bytes, whatever order they come in.</summary>
        public static void Write(Stream to, string game, string notice, IEnumerable<Locked> pictures)
        {
            var sorted = new List<Locked>(pictures);
            sorted.Sort((a, b) => a.Entry.Res != b.Entry.Res ? a.Entry.Res.CompareTo(b.Entry.Res)
                                : a.Entry.Entry != b.Entry.Entry ? a.Entry.Entry.CompareTo(b.Entry.Entry)
                                : string.CompareOrdinal(a.Entry.Name, b.Entry.Name));
            var utf8 = new UTF8Encoding(false);
            byte[] noticeBytes = utf8.GetBytes(notice), gameBytes = utf8.GetBytes(game);
            long at = Magic.Length + 2 + 4 + noticeBytes.Length + 4 + gameBytes.Length + 4;
            foreach (var p in sorted) at += 1 + 4 + p.Entry.Name.Length + 8 + 4;
            using var w = new BinaryWriter(to, utf8, true);
            w.Write(Encoding.ASCII.GetBytes(Magic));
            w.Write((ushort)Version);
            w.Write(noticeBytes.Length); w.Write(noticeBytes);
            w.Write(gameBytes.Length); w.Write(gameBytes);
            w.Write(sorted.Count);
            foreach (var p in sorted)
            {
                w.Write((byte)p.Entry.Res);
                w.Write(p.Entry.Name.Length); w.Write(Encoding.ASCII.GetBytes(p.Entry.Name));
                w.Write(at); w.Write(p.Bytes.Length);
                at += p.Bytes.Length;
            }
            foreach (var p in sorted) w.Write(p.Bytes);
        }

        // ---- a picture's bytes ----
        // u8 form (0 numbered colours, 1 RGBA), u16 width, u16 height; form 0: u8 1 when number 0 is the transparent one,
        // u16 number of colours, 3 bytes each; then the points, top row first. All of it deflated.

        static byte[] Pack(HdPicture p)
        {
            using var ms = new MemoryStream();
            // 3 is SmallestSize, which netstandard2.1 has no name for; packages are only written on .NET, which knows it.
            using (var w = new BinaryWriter(new DeflateStream(ms, (CompressionLevel)3, true)))
            {
                w.Write((byte)(p.Colours != null ? 0 : 1));
                w.Write((ushort)p.Width); w.Write((ushort)p.Height);
                if (p.Colours != null)
                {
                    w.Write((byte)(p.HasTransparent ? 1 : 0));
                    w.Write((ushort)(p.Colours.Length / 3)); w.Write(p.Colours);
                }
                w.Write(p.Points);
            }
            return ms.ToArray();
        }

        static HdPicture Unpack(byte[] packed)
        {
            using var r = new BinaryReader(new DeflateStream(new MemoryStream(packed, false), CompressionMode.Decompress));
            int form = r.ReadByte(), w = r.ReadUInt16(), h = r.ReadUInt16();
            if (form > 1 || w == 0 || h == 0 || w > HdPicture.MaxSide || h > HdPicture.MaxSide) throw new InvalidDataException($"a picture of form {form}, {w} x {h}");
            if (form == 1) return new HdPicture(w, h, null, false, Bytes(r, w * h * 4));
            bool transparent = r.ReadByte() != 0;
            byte[] colours = Bytes(r, r.ReadUInt16() * 3);
            byte[] points = Bytes(r, w * h);
            foreach (byte k in points)
                if (k * 3 >= colours.Length) throw new InvalidDataException("a point has a colour number the picture doesn't have");
            return new HdPicture(w, h, colours, transparent, points);
        }

        static byte[] Bytes(BinaryReader r, int n)
        {
            var b = r.ReadBytes(n);
            if (b.Length != n) throw new InvalidDataException("the picture ends too early");
            return b;
        }

        // ---- the lock ----
        // AES-256-CBC, then HMAC-SHA256 over the start value and the encrypted bytes (Unity's runtime has no AES-GCM). The start
        // value comes from the picture itself, so the same input gives the same bytes and two pictures under one key still differ.
        // AesManaged and SHA256Managed by name, not through their Create(): that finds the class by reflection, where the build's stripping can have removed it.

        static byte[] Key(string game, HdPackageEntry e, byte[] original)
        {
            using var h = new HMACSHA256(Encoding.ASCII.GetBytes(KeyText));
            byte[] about = Encoding.UTF8.GetBytes($"{game}\0{e.ResName}\0{e.Entry}\0{e.Name}\0");
            h.TransformBlock(about, 0, about.Length, null, 0);
            h.TransformFinalBlock(original, 0, original.Length);
            return h.Hash;
        }

        static byte[] Derive(byte[] key, string use)
        {
            using var h = new HMACSHA256(key);
            return h.ComputeHash(Encoding.ASCII.GetBytes(use));
        }

        static byte[] Lock(byte[] plain, byte[] key)
        {
            byte[] checkKey = Derive(key, "check"), iv = new byte[IvSize];
            using (var h = new HMACSHA256(Derive(key, "start"))) Array.Copy(h.ComputeHash(plain), iv, IvSize);
            using var aes = new AesManaged { Key = Derive(key, "encrypt"), IV = iv, Mode = CipherMode.CBC, Padding = PaddingMode.PKCS7 };
            using var lockIt = aes.CreateEncryptor();
            byte[] body = lockIt.TransformFinalBlock(plain, 0, plain.Length);
            var all = new byte[IvSize + CheckSize + body.Length];
            iv.CopyTo(all, 0);
            Check(checkKey, iv, 0, body, 0, body.Length).CopyTo(all, IvSize);
            body.CopyTo(all, IvSize + CheckSize);
            return all;
        }

        /// <summary>The packed picture, or null when the key or the bytes are wrong; nothing is decrypted before the check has passed.</summary>
        static byte[] Unlock(byte[] all, byte[] key)
        {
            int start = IvSize + CheckSize;
            byte[] check = Check(Derive(key, "check"), all, 0, all, start, all.Length - start);
            int differs = 0;
            for (int i = 0; i < CheckSize; i++) differs |= check[i] ^ all[IvSize + i];
            if (differs != 0) return null;
            var iv = new byte[IvSize];
            Array.Copy(all, iv, IvSize);
            using var aes = new AesManaged { Key = Derive(key, "encrypt"), IV = iv, Mode = CipherMode.CBC, Padding = PaddingMode.PKCS7 };
            using var unlock = aes.CreateDecryptor();
            return unlock.TransformFinalBlock(all, start, all.Length - start);
        }

        static byte[] Check(byte[] key, byte[] iv, int ivAt, byte[] body, int bodyAt, int bodyLength)
        {
            using var h = new HMACSHA256(key);
            h.TransformBlock(iv, ivAt, IvSize, null, 0);
            h.TransformFinalBlock(body, bodyAt, bodyLength);
            return h.Hash;
        }
    }
}
