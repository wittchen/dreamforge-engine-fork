// SPDX-License-Identifier: GPL-3.0-only
using System;
using DreamForge.Formats;
using DreamForge.Simulation;
using UnityEngine;

namespace DreamForge.World
{
    /// <summary>
    /// The HD pictures of the sky in the 3D view (docs/hd-textures.md, "Sky"): Simulation.HdSky's layers on quads of their
    /// own, right over the picture behind the view (<see cref="ViewBackdropView"/>) and under everything else, one over the
    /// window's sky and one over the rows above the window that mouse look shows. They are see-through where the picture
    /// behind already shows the same, and hidden while no HD picture is in the sky. Made only when the HD folder has a file
    /// for the sky.
    /// </summary>
    public sealed class HdSkyView
    {
        /// <summary>A layer's quad, a child of the picture behind the view's; its texture is made when it first shows.</summary>
        sealed class Part
        {
            readonly HdSky.Layer layer;
            readonly GameObject quad;
            readonly Mesh mesh;
            readonly Material material;
            Texture2D texture;

            /// <param name="top">The window row of the layer's first row, negative above the window.</param>
            public Part(string name, HdSky.Layer layer, int top, Transform window, Material behind)
            {
                this.layer = layer;
                material = new Material(behind) { name = name, hideFlags = HideFlags.DontSave };
                material.renderQueue = behind.renderQueue + 1;
                material.SetFloat("_ShadePicture", 1f);      // sharp pixels; the picture behind has no wall shading
                quad = ViewBackdropView.Quad(name, window, material, out mesh);
                const float size = ViewBackdrop.Size;      // the parent is a unit quad over the window's rows
                quad.transform.localPosition = new Vector3(0f, 0.5f - (top + layer.Rows / 2f) / size, 0f);
                quad.transform.localScale = new Vector3(1f, layer.Rows / size, 1f);
                quad.SetActive(false);
            }

            /// <summary>Shows the layer as it stands; <paramref name="changed"/>: its pixels are others.</summary>
            public void Show(bool changed)
            {
                if (changed && layer.Shown)
                {
                    if (texture == null)
                    {
                        texture = new Texture2D(HdSky.Layer.Width, layer.Height, TextureFormat.RGBA32, mipChain: false, linear: false)
                        {
                            name = material.name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave,
                        };
                        material.mainTexture = texture;
                    }
                    texture.SetPixelData(layer.Px, 0);
                    texture.Apply(false);
                }
                if (quad.activeSelf != layer.Shown) quad.SetActive(layer.Shown);
            }

            public void Hide() { if (quad.activeSelf) quad.SetActive(false); }

            public void Destroy()
            {
                UnityEngine.Object.Destroy(mesh);
                UnityEngine.Object.Destroy(material);
                if (texture != null) UnityEngine.Object.Destroy(texture);
                if (quad != null) UnityEngine.Object.Destroy(quad);
            }
        }

        readonly HdSky sky;
        readonly Part window, above;
        readonly HdArt art;
        readonly string res;
        int set = -1;
        Palette shown;

        /// <param name="res">The file of the sky pictures (ViewLayout.SkyPictures), and so their HD folder's name.</param>
        /// <param name="quad">The quad of the picture behind the view, <paramref name="behind"/> its material.</param>
        public HdSkyView(HdArt art, string res, Transform quad, Material behind)
        {
            this.art = art;
            this.res = res;
            sky = new HdSky(File);
            window = new Part("HD sky", sky.Window, 0, quad, behind);
            above = new Part("HD sky above", sky.Above, -sky.Above.Rows, quad, behind);
        }

        HdSkyPixels File(int entry)
        {
            var image = art.InPaletteSet(res, entry, set);
            if (image == null) return null;
            var rgba = new byte[image.Pixels.Length * 4];
            for (int i = 0; i < image.Pixels.Length; i++)
            {
                var c = image.Pixels[i];
                (rgba[i * 4], rgba[i * 4 + 1], rgba[i * 4 + 2], rgba[i * 4 + 3]) = (c.r, c.g, c.b, c.a);
            }
            return new HdSkyPixels(image.Width, image.Height, rgba);
        }

        /// <summary>
        /// The HD files are those of palette set <paramref name="set"/> of <paramref name="colors"/>, the level's or the
        /// region's; the picture behind is drawn in <paramref name="shown"/>, which may be brighter or that of a party that
        /// sees in the dark.
        /// </summary>
        public void SetColours(ColorsFile colors, int set, Palette shown)
        {
            if (set == this.set && shown == this.shown) return;
            this.set = set;
            this.shown = shown;
            sky.SetColours(shown, set >= 0 && set < colors.Count ? colors.Get(set) : shown);
        }

        /// <summary>
        /// Follows the picture behind the view as just drawn on <paramref name="picture"/>, and on <paramref name="strip"/> the
        /// rows above the window (null while mouse look doesn't tilt up).
        /// </summary>
        public void Refresh(IndexedCanvas picture, IndexedCanvas strip)
        {
            window.Show(sky.Compose(picture, sky.Window));
            if (strip != null) above.Show(sky.Compose(strip, sky.Above));
            else above.Hide();
        }

        /// <summary>Frees the quads, their meshes, materials and textures; the HD pictures belong to <see cref="HdArt"/>.</summary>
        public void Destroy()
        {
            window.Destroy();
            above.Destroy();
        }
    }
}
