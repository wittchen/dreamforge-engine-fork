// SPDX-License-Identifier: GPL-3.0-only
// The lock of the packages a player can load (HdPackage, TextPackage; docs/hd-textures.md, "Package format"): a key made
// from the raw bytes of the original's own entries, so without the original nothing comes out.
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using DreamForge.Core;

namespace DreamForge.Formats
{
    [NotOriginal(NotOriginalKind.Addition, "HD pictures and German texts the player can load; the original has only its own")]
    static class PackageLock
    {
        const int IvSize = 16, CheckSize = 32;
        /// <summary>What <see cref="Lock"/> puts before the encrypted bytes.</summary>
        public const int Extra = IvSize + CheckSize;

        // AES-256-CBC, then HMAC-SHA256 over the start value and the encrypted bytes (Unity's runtime has no AES-GCM). The start
        // value comes from the content itself, so the same input gives the same bytes and two contents under one key still differ.
        // AesManaged and SHA256Managed by name, not through their Create(): that finds the class by reflection, where the build's stripping can have removed it.

        /// <summary><paramref name="keyText"/>: the kind of package, no secret; <paramref name="about"/>: what the originals are and what they unlock.</summary>
        public static byte[] Key(string keyText, string about, params byte[][] originals)
        {
            using var h = new HMACSHA256(Encoding.ASCII.GetBytes(keyText));
            byte[] aboutBytes = Encoding.UTF8.GetBytes(about);
            h.TransformBlock(aboutBytes, 0, aboutBytes.Length, null, 0);
            foreach (byte[] original in originals) h.TransformBlock(original, 0, original.Length, null, 0);
            h.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
            return h.Hash;
        }

        static byte[] Derive(byte[] key, string use)
        {
            using var h = new HMACSHA256(key);
            return h.ComputeHash(Encoding.ASCII.GetBytes(use));
        }

        public static byte[] Lock(byte[] plain, byte[] key)
        {
            byte[] checkKey = Derive(key, "check"), iv = new byte[IvSize];
            using (var h = new HMACSHA256(Derive(key, "start"))) Array.Copy(h.ComputeHash(plain), iv, IvSize);
            using var aes = new AesManaged { Key = Derive(key, "encrypt"), IV = iv, Mode = CipherMode.CBC, Padding = PaddingMode.PKCS7 };
            using var lockIt = aes.CreateEncryptor();
            byte[] body = lockIt.TransformFinalBlock(plain, 0, plain.Length);
            var all = new byte[Extra + body.Length];
            iv.CopyTo(all, 0);
            Check(checkKey, iv, 0, body, 0, body.Length).CopyTo(all, IvSize);
            body.CopyTo(all, Extra);
            return all;
        }

        /// <summary>What was locked, or null when the key or the bytes are wrong; nothing is decrypted before the check has passed.</summary>
        public static byte[] Unlock(byte[] all, byte[] key)
        {
            byte[] check = Check(Derive(key, "check"), all, 0, all, Extra, all.Length - Extra);
            int differs = 0;
            for (int i = 0; i < CheckSize; i++) differs |= check[i] ^ all[IvSize + i];
            if (differs != 0) return null;
            var iv = new byte[IvSize];
            Array.Copy(all, iv, IvSize);
            using var aes = new AesManaged { Key = Derive(key, "encrypt"), IV = iv, Mode = CipherMode.CBC, Padding = PaddingMode.PKCS7 };
            using var unlock = aes.CreateDecryptor();
            return unlock.TransformFinalBlock(all, Extra, all.Length - Extra);
        }

        static byte[] Check(byte[] key, byte[] iv, int ivAt, byte[] body, int bodyAt, int bodyLength)
        {
            using var h = new HMACSHA256(key);
            h.TransformBlock(iv, ivAt, IvSize, null, 0);
            h.TransformFinalBlock(body, bodyAt, bodyLength);
            return h.Hash;
        }

        /// <summary>A text of a package's head: its length in bytes, then UTF-8.</summary>
        public static string Text(BinaryReader r, int most)
        {
            int n = r.ReadInt32();
            if (n < 0 || n > most) throw new InvalidDataException($"a text of {n} bytes");
            var bytes = r.ReadBytes(n);
            if (bytes.Length != n) throw new EndOfStreamException();
            return new UTF8Encoding(false, true).GetString(bytes);
        }
    }
}
