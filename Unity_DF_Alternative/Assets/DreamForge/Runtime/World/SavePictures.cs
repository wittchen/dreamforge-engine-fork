// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using DreamForge.Core;
using DreamForge.Simulation;
using UnityEngine;

namespace DreamForge.World
{
    /// <summary>
    /// A game's slots with a small picture of the 3D view put beside the files of each save written (<see cref="SaveGames.PictureFile"/>),
    /// also of a quick save; the menu over the play screen shows it (<see cref="MenuOverlayView"/>). A save is written without
    /// one when it can't be taken.
    /// </summary>
    [NotOriginal(NotOriginalKind.Addition, "Thomas, 25.12.2026: a save is known by its picture, name and date; the original's lists hold names only")]
    public sealed class SavePictures : ISaveStore
    {
        const int Rows = 192;

        readonly ISaveStore store;
        readonly Func<Camera> eye;

        public SavePictures(ISaveStore store, Func<Camera> eye)
        {
            this.store = store;
            this.eye = eye;
        }

        public bool Exists(int slot) => store.Exists(slot);
        public DateTime? SavedAt(int slot) => store.SavedAt(slot);
        public byte[] ReadFile(int slot, string name) => store.ReadFile(slot, name);
        public IReadOnlyDictionary<string, byte[]> ReadSlot(int slot) => store.ReadSlot(slot);

        public bool ReplaceSlot(int slot, IReadOnlyDictionary<string, byte[]> files)
        {
            var all = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in files) all[f.Key] = f.Value;
            if (TryTake(eye()) is { } picture) all[SaveGames.PictureFile] = picture;
            return store.ReplaceSlot(slot, all);
        }

        /// <summary>The picture a save made now gets, as a PNG; null, with a line in the log, when it can't be taken.</summary>
        public static byte[] TryTake(Camera camera)
        {
            try { return Take(camera); }
            catch (Exception e)
            {
                Debug.LogWarning($"[SIM] no picture of the view for a save: {e.GetType().Name}: {e.Message}");
                return null;
            }
        }

        // What the camera shows in its part of the window, as a PNG; null without a camera.
        static byte[] Take(Camera camera)
        {
            if (camera == null) return null;
            var part = camera.rect;
            int columns = Mathf.Max(1, Mathf.RoundToInt(Rows * (part.width * Screen.width) / (part.height * Screen.height)));
            var window = RenderTexture.GetTemporary(Screen.width, Screen.height, 24);
            var small = RenderTexture.GetTemporary(columns, Rows, 0);
            var picture = new Texture2D(columns, Rows, TextureFormat.RGB24, false);
            var target = camera.targetTexture;
            var active = RenderTexture.active;
            try
            {
                camera.targetTexture = window;
                camera.Render();
                Graphics.Blit(window, small, part.size, part.position);
                RenderTexture.active = small;
                picture.ReadPixels(new Rect(0, 0, columns, Rows), 0, 0);
                return picture.EncodeToPNG();
            }
            finally
            {
                camera.targetTexture = target;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(window);
                RenderTexture.ReleaseTemporary(small);
                UnityEngine.Object.Destroy(picture);
            }
        }
    }
}
