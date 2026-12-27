// SPDX-License-Identifier: GPL-3.0-only
// Builds small ISO 9660 images for the setup's tests (ECMA-119: primary volume descriptor, folder records, file data).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace DreamForge.Tests.Setup
{
    /// <summary>A folder tree written as an ISO 9660 image; <see cref="RecordAt"/> tells where each entry's record lies, for tests that break one.</summary>
    sealed class TinyIso
    {
        public const int Sector = 2048;

        public abstract class Node { public string Name; }
        public sealed class FileNode : Node { public byte[] Data; }
        public sealed class DirNode : Node { public readonly List<Node> Children = new List<Node>(); }

        public static DirNode IsoDir(string name, params Node[] children)
        {
            var d = new DirNode { Name = name };
            d.Children.AddRange(children);
            return d;
        }

        public static FileNode IsoFile(string name, byte[] data) => new FileNode { Name = name, Data = data };
        public static FileNode IsoFile(string name, string text) => IsoFile(name, Encoding.ASCII.GetBytes(text));

        /// <summary>The image's bytes.</summary>
        public byte[] Bytes;
        /// <summary>The byte offset of each entry's record in its folder, by path ("A/B"); also the folder's own sector by "path/".</summary>
        public readonly Dictionary<string, long> RecordAt = new Dictionary<string, long>();
        public readonly Dictionary<string, long> SectorOf = new Dictionary<string, long>();

        /// <summary>Writes <paramref name="root"/>'s children as the image's root folder. File names get ";1" unless they hold a ';'.</summary>
        public static TinyIso Make(DirNode root, string volume = "TEST")
        {
            var iso = new TinyIso();
            var dirs = new List<(DirNode Dir, string Path, DirNode Parent)>();
            var queue = new Queue<(DirNode, string, DirNode)>();
            queue.Enqueue((root, "", root));
            while (queue.Count > 0)
            {
                var (d, path, parent) = queue.Dequeue();
                dirs.Add((d, path, parent));
                foreach (var c in d.Children.OfType<DirNode>()) queue.Enqueue((c, Join(path, c.Name), d));
            }
            var size = new Dictionary<DirNode, int>();
            foreach (var (d, _, _) in dirs) size[d] = Layout(Names(d)).Size;

            var sector = new Dictionary<Node, long>();
            long next = 18;
            foreach (var (d, _, _) in dirs) { sector[d] = next; next += size[d] / Sector; }
            var files = new List<FileNode>();
            void CollectFiles(DirNode d)
            {
                foreach (var c in d.Children)
                    if (c is FileNode f) files.Add(f);
                    else CollectFiles((DirNode)c);
            }
            CollectFiles(root);
            foreach (var f in files) { sector[f] = next; next += (f.Data.Length + Sector - 1) / Sector; }

            var image = new byte[next * Sector];
            // Primary volume descriptor and the set terminator.
            int pvd = 16 * Sector;
            image[pvd] = 1;
            Encoding.ASCII.GetBytes("CD001").CopyTo(image, pvd + 1);
            image[pvd + 6] = 1;
            Encoding.ASCII.GetBytes(volume.PadRight(32)).CopyTo(image, pvd + 40);
            BitConverter.GetBytes((ushort)Sector).CopyTo(image, pvd + 128);
            WriteRecord(image, pvd + 156, new byte[] { 0 }, sector[root], size[root], true);
            int term = 17 * Sector;
            image[term] = 255;
            Encoding.ASCII.GetBytes("CD001").CopyTo(image, term + 1);
            image[term + 6] = 1;

            foreach (var (d, path, parent) in dirs)
            {
                var names = Names(d);
                var offsets = Layout(names).Offsets;
                long at = sector[d] * Sector;
                iso.SectorOf[path + "/"] = sector[d];
                WriteRecord(image, (int)(at + offsets[0]), new byte[] { 0 }, sector[d], size[d], true);
                WriteRecord(image, (int)(at + offsets[1]), new byte[] { 1 }, sector[parent], size[parent], true);
                for (int i = 0; i < d.Children.Count; i++)
                {
                    var c = d.Children[i];
                    long recordAt = at + offsets[i + 2];
                    iso.RecordAt[Join(path, c.Name)] = recordAt;
                    if (c is DirNode cd) WriteRecord(image, (int)recordAt, names[i + 2], sector[cd], size[cd], true);
                    else WriteRecord(image, (int)recordAt, names[i + 2], sector[c], ((FileNode)c).Data.Length, false);
                }
            }
            foreach (var f in files) f.Data.CopyTo(image, sector[f] * Sector);
            iso.Bytes = image;
            return iso;
        }

        static string Join(string path, string name) => path.Length == 0 ? name : path + "/" + name;

        // ".", "..", then each child's name as written on the disc.
        static List<byte[]> Names(DirNode d)
        {
            var names = new List<byte[]> { new byte[] { 0 }, new byte[] { 1 } };
            foreach (var c in d.Children)
                names.Add(Encoding.ASCII.GetBytes(c is FileNode && !c.Name.Contains(';') ? c.Name + ";1" : c.Name));
            return names;
        }

        static int RecordLength(byte[] name) => (33 + name.Length + 1) & ~1;

        // Record offsets in the folder, never crossing a sector, and the folder's size in whole sectors.
        static (List<int> Offsets, int Size) Layout(List<byte[]> names)
        {
            var offsets = new List<int>();
            int pos = 0;
            foreach (var n in names)
            {
                int len = RecordLength(n);
                if (pos % Sector + len > Sector) pos = (pos / Sector + 1) * Sector;
                offsets.Add(pos);
                pos += len;
            }
            return (offsets, (pos + Sector - 1) / Sector * Sector);
        }

        static void WriteRecord(byte[] image, int at, byte[] name, long sector, long size, bool directory)
        {
            int len = RecordLength(name);
            image[at] = (byte)len;
            BitConverter.GetBytes((uint)sector).CopyTo(image, at + 2);
            BitConverter.GetBytes((uint)size).CopyTo(image, at + 10);
            image[at + 18] = 95; image[at + 19] = 1; image[at + 20] = 1;   // 1995-01-01
            image[at + 25] = (byte)(directory ? 2 : 0);
            image[at + 28] = 1;
            image[at + 32] = (byte)name.Length;
            name.CopyTo(image, at + 33);
        }
    }
}
