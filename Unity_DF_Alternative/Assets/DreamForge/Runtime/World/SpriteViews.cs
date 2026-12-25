// SPDX-License-Identifier: GPL-3.0-only
using DreamForge.Formats;
using DreamForge.Simulation;
using UnityEngine;

namespace DreamForge.World
{
    /// <summary>
    /// A sprite with several views (docs/formats/types.md: shape = base + frame x views + view), with the original's rules:
    /// it turns to face the camera, set back towards it, and shows the picture of its frame (<see cref="ShowFrame"/>) for the
    /// angle between the thing's facing and the direction to the camera (<see cref="SpriteFrames"/>), measured from the
    /// spawn or from the first piece of an object group.
    ///
    /// INFERRED from data, not in docs: view 0 is the front, and the view number rises clockwise seen from above; a facing
    /// (0-7) is a heading of facing x 45 degrees clockwise from y+1 (the same as the player's yaw). NPCs standing against a
    /// wall face away from it: wall at x-1, facing 2; at x+1, facing 6; at y-1, facing 0 (11 of M's 14 NPCs that stand
    /// against exactly one wall).
    /// </summary>
    public sealed class SpriteViews : MonoBehaviour, ICameraFacing
    {
        Material[] materials;
        MeshRenderer meshRenderer;

        // Pictures per frame, the angle's inputs, the card's anchor.
        Material[][] frameMaterials;
        Vector3[][] frameScales;
        int facing, dirFrames, frame, picture = -1;
        bool twoLayer, hideEmpty;
        Vector3 anchor, viewFrom;
        float towardsCamera;
        float[] lowered;
        /// <summary>It is on the floor (Simulation.GroundShadow.SetDown).</summary>
        public bool OnFloor { get; private set; }
        /// <summary>The fixture this stands on, with which it is set down (Simulation.GroundShadow.StandsOn); null for none.</summary>
        public SpriteViews StandsOn { get; set; }

        public int CurrentView { get; private set; } = -1;
        /// <summary>Every picture of every frame (null where the picture is an empty stub).</summary>
        public System.Collections.Generic.IReadOnlyList<Material> Views => materials;
        /// <summary>The animation frame shown.</summary>
        public int Frame => frame;

        /// <summary>
        /// Sets the card up.
        /// </summary>
        /// <param name="pictures">Per animation frame, one material per picture (null where the picture is an empty stub).</param>
        /// <param name="pictureScales">The card's scale for each of them.</param>
        /// <param name="spawnFacing">Facing 0-7 the view is measured against (an object group's: its last piece's).</param>
        /// <param name="views">The type's number of views (dir_frames).</param>
        /// <param name="anchorLocal">The card's position (top centre of the canvas) before it is set back to the camera.</param>
        /// <param name="viewFromLocal">Where the angle to the camera is measured from (the spawn, or a group's first piece).</param>
        /// <param name="towardsCameraWorld">How far the card moves towards the camera along the camera's view.</param>
        /// <param name="emptyShowsNothing">An empty picture hides the card (otherwise the first drawn picture of the frame).</param>
        /// <param name="onFloor">It is on the floor.</param>
        /// <param name="loweredBy">How far each picture of a frame is set down from the anchor (Simulation.GroundShadow.SetDown).</param>
        public void Init(Material[][] pictures, Vector3[][] pictureScales, int spawnFacing, int views, bool isTwoLayer,
                         Vector3 anchorLocal, Vector3 viewFromLocal, float towardsCameraWorld, bool emptyShowsNothing, bool onFloor, float[] loweredBy)
        {
            frameMaterials = pictures;
            frameScales = pictureScales;
            facing = spawnFacing;
            dirFrames = views;
            twoLayer = isTwoLayer;
            anchor = anchorLocal;
            viewFrom = viewFromLocal;
            towardsCamera = towardsCameraWorld;
            hideEmpty = emptyShowsNothing;
            OnFloor = onFloor;
            lowered = loweredBy;
            materials = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.SelectMany(pictures, p => p));
            meshRenderer = GetComponent<MeshRenderer>();
        }

        /// <summary>The fixture or floor item this sprite shows.</summary>
        public (SpriteKind Kind, int Index) Shows { get; set; }
        public Vector3 Place => transform.parent != null ? transform.parent.TransformPoint(anchor) : anchor;

        /// <summary>Shows frame <paramref name="f"/> (the state's); a frame this sprite has no pictures for keeps the one shown.</summary>
        public void ShowFrame(int f)
        {
            if (f == frame || f < 0 || f >= frameMaterials.Length) return;
            frame = f;
            if (picture >= 0) ShowPicture(picture);
        }

        void OnEnable() => SpriteFacing.Add(this);
        void OnDisable() => SpriteFacing.Remove(this);

        /// <summary>Billboards the card to <paramref name="cam"/> and shows the view for the camera's angle.</summary>
        public void FaceCamera(Camera cam, float nearer)
        {
            if (this == null || materials == null) return;
            bool faced = SpriteFacing.Facing(cam, out var r);
            if (faced) transform.rotation = r;
            // The original projects a sprite as if it stood 1/8 cell nearer (view_project_point): the card moves
            // towards the camera along its view, which gives the same column, size and hiding by walls.
            var parent = transform.parent;
            Vector3 at = Place;
            Vector3 f = cam.transform.forward;
            f.y = 0;
            transform.position = faced ? at - f.normalized * towardsCamera : at;
            if (WallShadeView.Beyond(cam, at)) { meshRenderer.enabled = false; return; }
            ShowPicture(PictureFor(cam));
            transform.position += Vector3.down * ((CurrentView >= 0 ? lowered[CurrentView] : 0) + (StandsOn != null ? StandsOn.lowered[StandsOn.PictureFor(cam)] : 0));
            if (faced) SpriteFacing.Nearer(transform, cam, nearer);
        }

        /// <summary>Which picture of a frame <paramref name="cam"/> sees.</summary>
        int PictureFor(Camera cam)
        {
            Vector3 from = transform.parent != null ? transform.parent.TransformPoint(viewFrom) : viewFrom;
            Vector3 d = cam.transform.position - from;
            double toCamera = System.Math.Atan2(d.x, d.z) * (180.0 / System.Math.PI);
            return SpriteFrames.PictureOffset(SpriteFrames.ViewAngle(facing, toCamera), dirFrames, twoLayer);
        }

        /// <summary>Shows picture <paramref name="p"/> of the current frame.</summary>
        void ShowPicture(int p)
        {
            picture = p;
            var mats = frameMaterials[frame];
            int shown = p < mats.Length && mats[p] != null ? p : -1;
            if (shown < 0 && !hideEmpty)
                for (int k = 0; k < mats.Length && shown < 0; k++) if (mats[k] != null) shown = k;
            if (shown < 0)
            {
                meshRenderer.enabled = false;   // the original draws nothing from this side
                CurrentView = -1;
                return;
            }
            meshRenderer.enabled = true;
            transform.localScale = frameScales[frame][shown];
            if (CurrentView == shown && meshRenderer.sharedMaterial == mats[shown]) return;
            CurrentView = shown;
            meshRenderer.sharedMaterial = mats[shown];
        }
    }
}
