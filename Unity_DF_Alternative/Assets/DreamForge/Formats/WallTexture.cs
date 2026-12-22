// SPDX-License-Identifier: GPL-3.0-only
// Walls and floor/ceiling tiles in RES4 (EH type 5 in M and P, type 6 in S): docs/formats/images.md, "Walls and tiles";
// entry header and compression: docs/formats/resources.md.
using System;
using System.IO;

namespace DreamForge.Formats
{
    /// <summary>An 8-bit image of palette indices, stored top row first.</summary>
    public sealed class IndexedImage
    {
        public int Width { get; }
        public int Height { get; }
        /// <summary>Width x Height palette indices; pixel (x, y) is Pixels[y * Width + x], y = 0 at the top.</summary>
        public byte[] Pixels { get; }

        public IndexedImage(int width, int height, byte[] pixels)
        {
            if (pixels == null || pixels.Length != width * height)
                throw new ArgumentException("pixel count does not match the size");
            Width = width;
            Height = height;
            Pixels = pixels;
        }

        /// <summary>RGBA, 4 bytes per pixel, same order as Pixels (top row first). Alpha is always 255.</summary>
        public byte[] ToRgba(Palette palette)
        {
            var o = new byte[Pixels.Length * 4];
            for (int i = 0; i < Pixels.Length; i++)
            {
                int p = Pixels[i] * 3;
                o[i * 4] = palette.Rgb[p];
                o[i * 4 + 1] = palette.Rgb[p + 1];
                o[i * 4 + 2] = palette.Rgb[p + 2];
                o[i * 4 + 3] = 255;
            }
            return o;
        }
    }

    public enum WallTextureKind { Wall, Tile }

    /// <summary>How the 64 x 64 bytes of a tile are laid out. The docs leave this unconfirmed.</summary>
    public enum TileOrder { RowMajor, ColumnMajor }

    /// <summary>How a game stores walls, tiles and column shapes in RES4; each game's profile sets it.</summary>
    public sealed class TextureLayout
    {
        /// <summary>EH type of walls and tiles: 5 in M and P, 6 in S.</summary>
        public int TextureType;
        /// <summary>EH type of column shapes: 6 in M and P, 7 in S.</summary>
        public int ShapeType;
        /// <summary>Wall height in pixels: 192 in M and P, 128 in S.</summary>
        public int WallHeight;
        /// <summary>M, P: a wall starts with a u16 holding its column height (192).</summary>
        public bool WallHeightPrefix;
        /// <summary>Unpacked size a tile entry states: 4,098 in M and P (4,096 stored), 4,096 in S.</summary>
        public int TileStatedSize;
        /// <summary>
        /// Wall textures side by side on one wall face: 2 in M and P (left and right half, the default), 1 in S
        /// (one texture covers the face; revenloft-re src/engine/view/raycast.c:75, 96 take 64 columns per cell).
        /// </summary>
        public int TexturesAcrossFace = 2;
        /// <summary>The texture number of the header's texture tables that means "draw nothing"; the levels of wall sets have none.</summary>
        public int NothingNumber = LevelTextures.NothingNumber;

        public int WallStatedSize => (WallHeightPrefix ? 2 : 0) + WallTexture.WallWidth * WallHeight;
        public bool IsTexture(ResEntry e) => e.Kind == ResEntryKind.Eh && e.Type == TextureType;
        public bool IsWall(ResEntry e) => IsTexture(e) && e.UnpackedSize == WallStatedSize;
        public bool IsTile(ResEntry e) => IsTexture(e) && e.UnpackedSize == TileStatedSize;
        public bool IsShape(ResEntry e) => e.Kind == ResEntryKind.Eh && e.Type == ShapeType;
    }

    public sealed class WallTexture
    {
        public const int WallWidth = 64;   // walls are 64 columns; their height is the game's (TextureLayout)
        public const int TileSide = 64;    // tiles are 64 x 64 stored bytes in every game

        public int EntryIndex { get; }
        public WallTextureKind Kind { get; }
        public IndexedImage Image { get; }

        WallTexture(int index, WallTextureKind kind, IndexedImage image)
        {
            EntryIndex = index;
            Kind = kind;
            Image = image;
        }

        /// <summary>
        /// Decodes a wall or tile entry as <paramref name="layout"/> describes it. Walls become 64 wide x
        /// layout.WallHeight tall; tiles become 64 x 64 in <paramref name="tileOrder"/>.
        /// Only the entry's own bytes are read. Throws InvalidDataException on anything else.
        /// </summary>
        public static WallTexture Decode(ResFile file, ResEntry e, TextureLayout layout, TileOrder tileOrder = TileOrder.RowMajor)
        {
            if (!layout.IsTexture(e))
                throw new InvalidDataException($"entry {e.Index} is not an EH type-{layout.TextureType} entry");

            WallTextureKind kind;
            if (e.UnpackedSize == layout.WallStatedSize) kind = WallTextureKind.Wall;
            else if (e.UnpackedSize == layout.TileStatedSize) kind = WallTextureKind.Tile;
            else throw new InvalidDataException($"entry {e.Index}: unpacked size {e.UnpackedSize} is neither a wall nor a tile");

            byte[] src = file.ReadPayload(e);
            var r = ResCompression.Decode(src, e.Compression, e.DecodedSize, out byte[] data);
            if (!r.Ok)
                throw new InvalidDataException($"entry {e.Index}: {r.Message}");

            return new WallTexture(e.Index, kind,
                kind == WallTextureKind.Wall ? Wall(e.Index, data, layout) : Tile(data, tileOrder));
        }

        static IndexedImage Wall(int index, byte[] data, TextureLayout layout)
        {
            int h = layout.WallHeight, start = 0;
            if (layout.WallHeightPrefix)
            {
                int stated = data[0] | data[1] << 8;
                if (stated != h)
                    throw new InvalidDataException($"entry {index}: wall column height {stated}, expected {h}");
                start = 2;
            }
            // Stored column by column, each top to bottom: pixel (x, y) = data[start + x * h + y].
            var px = new byte[WallWidth * h];
            for (int x = 0; x < WallWidth; x++)
            for (int y = 0; y < h; y++)
                px[y * WallWidth + x] = data[start + x * h + y];
            return new IndexedImage(WallWidth, h, px);
        }

        static IndexedImage Tile(byte[] data, TileOrder order)
        {
            var px = new byte[TileSide * TileSide];
            if (order == TileOrder.RowMajor)
                Buffer.BlockCopy(data, 0, px, 0, px.Length);
            else
                for (int x = 0; x < TileSide; x++)
                for (int y = 0; y < TileSide; y++)
                    px[y * TileSide + x] = data[x * TileSide + y];
            return new IndexedImage(TileSide, TileSide, px);
        }
    }
}
