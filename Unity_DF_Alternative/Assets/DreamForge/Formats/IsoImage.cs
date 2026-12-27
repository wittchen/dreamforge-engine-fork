// SPDX-License-Identifier: GPL-3.0-only
// ISO 9660 CD images (ECMA-119): the primary volume descriptor's folder tree and the files' bytes. The Steam and GOG
// releases ship each game's disc as such an image; tools/iso_extract.py reads the same parts in Python.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using DreamForge.Core;

namespace DreamForge.Formats
{
    /// <summary>One file or folder in an ISO 9660 image.</summary>
    public sealed class IsoEntry
    {
        /// <summary>The name as on the disc, without the ";1" version and without a trailing dot.</summary>
        public string Name;
        /// <summary>The path from the image's root, folders separated by '/', without a leading '/'.</summary>
        public string Path;
        public bool IsDirectory;
        /// <summary>An associated file (flag bit 2), left out of the tree.</summary>
        public bool Associated;
        /// <summary>The first sector (<see cref="IsoImage.SectorSize"/> bytes) of the data.</summary>
        public long Sector;
        /// <summary>Bytes of the data; for a folder, of its records.</summary>
        public long Size;
        /// <summary>A folder's entries in the image's order; empty for a file.</summary>
        public readonly List<IsoEntry> Children = new List<IsoEntry>();
    }

    /// <summary>
    /// An ISO 9660 image opened for reading: its volume name and its folder tree from the primary volume descriptor
    /// (no Joliet, Rock Ridge or UDF names), and each file's bytes. The image is untrusted: every sector, size and name is
    /// checked while the tree is read, and a broken one throws <see cref="InvalidDataException"/>. So does an image this reader
    /// would read wrongly: other logical blocks than 2048 bytes, extended attribute records, interleaved files, several extents.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "reads the game's CD image; the original reads its disc through DOS")]
    public sealed class IsoImage : IDisposable
    {
        public const int SectorSize = 2048;

        /// <summary>Volume descriptors start at sector 16; this many are looked at for the primary one.</summary>
        const int FirstDescriptor = 16, DescriptorsLooked = 32;
        /// <summary>Limits against a broken or hostile image: folder depth, bytes of one folder's records and of all, entries in all.</summary>
        const int MaxDepth = 32, MaxFolderBytes = 1 << 22, MaxAllFolderBytes = 1 << 26, MaxEntries = 100000;

        /// <summary>Names Windows keeps for devices, with or without an extension.</summary>
        static readonly HashSet<string> DeviceNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
        };

        readonly Stream stream;
        readonly bool ownsStream;
        int entries;
        long folderBytes;

        /// <summary>The volume name from the primary volume descriptor, trailing spaces removed.</summary>
        public string VolumeId { get; }
        /// <summary>The root folder; its <see cref="IsoEntry.Path"/> is empty.</summary>
        public IsoEntry Root { get; }

        /// <summary>Opens the image file read-only. Throws <see cref="InvalidDataException"/> when it is no ISO 9660 image or is broken.</summary>
        public static IsoImage Open(string path)
        {
            var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            try { return new IsoImage(file, true); }
            catch { file.Dispose(); throw; }
        }

        /// <summary>Reads the tree from a seekable <paramref name="image"/>; with <paramref name="ownsStream"/> it is closed on Dispose.</summary>
        public IsoImage(Stream image, bool ownsStream = false)
        {
            if (image == null || !image.CanSeek || !image.CanRead) throw new ArgumentException("needs a readable, seekable stream", nameof(image));
            stream = image;
            this.ownsStream = ownsStream;

            byte[] pvd = null;
            for (int i = 0; i < DescriptorsLooked; i++)
            {
                byte[] d = ReadAt((long)(FirstDescriptor + i) * SectorSize, SectorSize);
                if (d == null || d[1] != 'C' || d[2] != 'D' || d[3] != '0' || d[4] != '0' || d[5] != '1') break;
                if (d[0] == 1) { pvd = d; break; }
                if (d[0] == 255) break;
            }
            if (pvd == null) throw new InvalidDataException("no ISO 9660 primary volume descriptor");
            int block = BitConverter.ToUInt16(pvd, 128);
            if (block != SectorSize) throw new InvalidDataException($"logical blocks of {block} bytes, this reader takes {SectorSize}");
            VolumeId = Encoding.ASCII.GetString(pvd, 40, 32).TrimEnd(' ', '\0');
            Root = Record(pvd, 156, 34, "", "root folder") ?? throw new InvalidDataException("the root folder's record is broken");
            if (!Root.IsDirectory) throw new InvalidDataException("the root record is no folder");
            Root.Name = Root.Path = "";
            ReadFolder(Root, 0, new HashSet<long>());
        }

        /// <summary>Every entry below <paramref name="folder"/> (default: the root), depth first, each folder before its entries.</summary>
        public IEnumerable<IsoEntry> Walk(IsoEntry folder = null)
        {
            foreach (var e in (folder ?? Root).Children)
            {
                yield return e;
                if (e.IsDirectory)
                    foreach (var below in Walk(e)) yield return below;
            }
        }

        /// <summary>The entry at <paramref name="path"/> ('/' between folders), ignoring case; null if there is none.</summary>
        public IsoEntry Find(string path)
        {
            var e = Root;
            foreach (string part in path.Split(new[] { '/', '\\' }, StringSplitOptions.RemoveEmptyEntries))
            {
                IsoEntry next = null;
                foreach (var c in e.Children)
                    if (string.Equals(c.Name, part, StringComparison.OrdinalIgnoreCase)) { next = c; break; }
                if (next == null) return null;
                e = next;
            }
            return e;
        }

        /// <summary>
        /// Writes the file <paramref name="file"/>'s bytes to <paramref name="to"/>, reporting the bytes written so far to
        /// <paramref name="copied"/> after each piece. Throws <see cref="OperationCanceledException"/> when cancelled.
        /// </summary>
        public void CopyTo(IsoEntry file, Stream to, Action<long> copied = null, CancellationToken cancel = default)
        {
            if (file == null || file.IsDirectory) throw new ArgumentException("needs a file", nameof(file));
            var buffer = new byte[1 << 20];
            long done = 0;
            stream.Seek(file.Sector * SectorSize, SeekOrigin.Begin);
            while (done < file.Size)
            {
                cancel.ThrowIfCancellationRequested();
                int n = stream.Read(buffer, 0, (int)Math.Min(buffer.Length, file.Size - done));
                if (n <= 0) throw new EndOfStreamException($"the image ends inside {file.Path}");
                to.Write(buffer, 0, n);
                done += n;
                copied?.Invoke(done);
            }
        }

        /// <summary>The file's bytes, for small files.</summary>
        public byte[] ReadAllBytes(IsoEntry file)
        {
            using var to = new MemoryStream();
            CopyTo(file, to);
            return to.ToArray();
        }

        public void Dispose()
        {
            if (ownsStream) stream.Dispose();
        }

        // Reads a folder's records into its children, and the folders below it.
        void ReadFolder(IsoEntry folder, int depth, HashSet<long> seen)
        {
            if (depth > MaxDepth) throw new InvalidDataException($"folders nested deeper than {MaxDepth} at {folder.Path}");
            if (!seen.Add(folder.Sector)) throw new InvalidDataException($"the folder {folder.Path} is its own ancestor");
            if (folder.Size > MaxFolderBytes) throw new InvalidDataException($"the folder {folder.Path} has {folder.Size} bytes of records");
            if ((folderBytes += folder.Size) > MaxAllFolderBytes) throw new InvalidDataException($"the folders hold more than {MaxAllFolderBytes} bytes of records");
            byte[] data = ReadAt(folder.Sector * SectorSize, (int)folder.Size)
                       ?? throw new InvalidDataException($"the folder {folder.Path} lies outside the image");
            int pos = 0;
            while (pos < data.Length)
            {
                int length = data[pos];
                if (length == 0)
                {
                    pos = (pos / SectorSize + 1) * SectorSize;   // records don't cross a sector: the rest is padding
                    continue;
                }
                var e = Record(data, pos, length, folder.Path, folder.Path.Length == 0 ? "the root folder" : folder.Path)
                     ?? throw new InvalidDataException($"a broken record in {(folder.Path.Length == 0 ? "the root folder" : folder.Path)}");
                pos += length;
                if (e.Name == null || e.Associated) continue;   // "." and "..", and a file's associated file (flag 4), which has the same name as its file
                if (++entries > MaxEntries) throw new InvalidDataException($"more than {MaxEntries} entries");
                if (e.Sector * SectorSize + e.Size > stream.Length) throw new InvalidDataException($"{e.Path} lies outside the image");
                folder.Children.Add(e);
            }
            foreach (var c in folder.Children)
                if (c.IsDirectory) ReadFolder(c, depth + 1, seen);
            seen.Remove(folder.Sector);   // only ancestors count: two folders side by side may share a sector
        }

        // One directory record at data[pos..pos+length); null when it is broken. Its Name is null for "." and "..".
        static IsoEntry Record(byte[] data, int pos, int length, string parent, string where)
        {
            if (length < 34 || pos + length > data.Length) return null;
            int nameLength = data[pos + 32];
            if (33 + nameLength > length) return null;
            byte flags = data[pos + 25];
            if ((flags & 0x80) != 0) throw new InvalidDataException($"a file in {where} spans several extents, which this reader doesn't join");
            if (data[pos + 1] != 0) throw new InvalidDataException($"a record in {where} has an extended attribute record, which this reader doesn't skip");
            if (data[pos + 26] != 0 || data[pos + 27] != 0) throw new InvalidDataException($"a file in {where} is interleaved, which this reader doesn't join");
            var e = new IsoEntry
            {
                Sector = BitConverter.ToUInt32(data, pos + 2),
                Size = BitConverter.ToUInt32(data, pos + 10),
                IsDirectory = (flags & 0x02) != 0,
                Associated = (flags & 0x04) != 0,
            };
            if (nameLength == 1 && (data[pos + 33] == 0 || data[pos + 33] == 1)) return e;
            string name = Encoding.ASCII.GetString(data, pos + 33, nameLength);
            int version = name.IndexOf(';');
            if (version >= 0) name = name.Substring(0, version);
            name = name.TrimEnd('.');
            if (!IsPlainName(name)) throw new InvalidDataException($"a name in {where} is not a plain file name");
            e.Name = name;
            e.Path = parent.Length == 0 ? name : parent + "/" + name;
            return e;
        }

        // A name that is the same file name on Windows, Linux and macOS: printable ASCII without < > : " / \ | ? *, no space
        // or dot at its end, not "." or "..", and no device name of Windows.
        static bool IsPlainName(string name)
        {
            if (name.Length == 0 || name == "." || name == ".." || name[name.Length - 1] == ' ' || name[name.Length - 1] == '.') return false;
            foreach (char c in name)
                if (c < 0x20 || c > 0x7E || "<>:\"/\\|?*".IndexOf(c) >= 0) return false;
            int dot = name.IndexOf('.');
            return !DeviceNames.Contains(dot < 0 ? name : name.Substring(0, dot));
        }

        // count bytes at offset, or null when they aren't all in the image.
        byte[] ReadAt(long offset, int count)
        {
            if (offset < 0 || offset + count > stream.Length) return null;
            var buffer = new byte[count];
            stream.Seek(offset, SeekOrigin.Begin);
            int done = 0;
            while (done < count)
            {
                int n = stream.Read(buffer, done, count - done);
                if (n <= 0) return null;
                done += n;
            }
            return buffer;
        }
    }
}
