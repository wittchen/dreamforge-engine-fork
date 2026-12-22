// SPDX-License-Identifier: GPL-3.0-only
using DreamForge.Formats;
using DreamForge.Simulation;
using UnityEngine;

namespace DreamForge.World
{
    /// <summary>
    /// A sprite with several views (docs/formats/types.md: shape = base + frame x views + view). Like
    /// <see cref="Billboard"/> it turns to face the camera, and it shows the view for the angle between the
    /// thing's heading and the direction to the camera.
    ///
    /// INFERRED from data, not in docs:
    /// - Views are evenly spaced around the circle, and the view number rises clockwise seen from above.
    ///   View 0 is the front. A Gnoll's six views show it facing the viewer, facing the viewer's left, a
    ///   three-quarter back view facing left, its back, then the same on the right.
    /// - A spawn's facing (0-7) is a heading of facing x 45 degrees clockwise from y+1 (the same as the
    ///   player's yaw). NPCs standing against a wall face away from it: wall at x-1, facing 2; at x+1,
    ///   facing 6; at y-1, facing 0 (11 of the 14 NPCs that stand against exactly one wall).
    ///
    /// With the original's rules (<see cref="InitOriginal"/>, SpriteLayout.Views = Original) the picture comes from
    /// <see cref="SpriteFrames"/>: per number of views, measured from the spawn (or from the first piece of an object
    /// group), with frames that <see cref="WorldStep"/> moves on, and the card set back towards the camera.
    /// </summary>
    public sealed class SpriteViews : MonoBehaviour, ICameraFacing
    {
        Material[] materials;
        Vector3[] scales;
        float heading;
        MeshRenderer meshRenderer;

        // The original's rules: pictures per frame, the angle's inputs, the card's anchor, the animation.
        bool original;
        Material[][] frameMaterials;
        Vector3[][] frameScales;
        int facing, dirFrames, frame, picture = -1;
        bool twoLayer, hideEmpty;
        Vector3 anchor, viewFrom;
        float towardsCamera;
        NpcType idleType;
        IdleState idle;
        ObjectType objectType;
        int objectTypeIndex;
        SpriteLayout layout;

        public int CurrentView { get; private set; } = -1;
        public int ViewCount => materials?.Length ?? 0;
        /// <summary>One material per view (null where the view is an empty stub); with the original's rules every picture of every frame.</summary>
        public System.Collections.Generic.IReadOnlyList<Material> Views => materials;
        public float Heading => heading;
        /// <summary>The animation frame shown (original's rules; 0 otherwise).</summary>
        public int Frame => frame;
        /// <summary>True when <see cref="WorldStep"/> can change the picture.</summary>
        public bool Animated => original && (idleType != null || objectType != null) && frameMaterials.Length > 1;

        /// <summary>
        /// Sets the card up with the original's rules (SpriteLayout.Views = Original).
        /// </summary>
        /// <param name="pictures">Per animation frame, one material per picture (null where the picture is an empty stub).</param>
        /// <param name="pictureScales">The card's scale for each of them.</param>
        /// <param name="spawnFacing">Facing 0-7 the view is measured against (an object group's: its last piece's).</param>
        /// <param name="views">The type's number of views (dir_frames).</param>
        /// <param name="anchorLocal">The card's position (top centre of the canvas) before it is set back to the camera.</param>
        /// <param name="viewFromLocal">Where the angle to the camera is measured from (the spawn, or a group's first piece).</param>
        /// <param name="towardsCameraWorld">How far the card moves towards the camera along the camera's view.</param>
        /// <param name="emptyShowsNothing">An empty picture hides the card (otherwise the first drawn picture of the frame).</param>
        public void InitOriginal(Material[][] pictures, Vector3[][] pictureScales, int spawnFacing, int views, bool isTwoLayer,
                                 Vector3 anchorLocal, Vector3 viewFromLocal, float towardsCameraWorld, bool emptyShowsNothing)
        {
            original = true;
            frameMaterials = pictures;
            frameScales = pictureScales;
            facing = spawnFacing;
            dirFrames = views;
            twoLayer = isTwoLayer;
            anchor = anchorLocal;
            viewFrom = viewFromLocal;
            towardsCamera = towardsCameraWorld;
            hideEmpty = emptyShowsNothing;
            heading = spawnFacing * 45f;
            materials = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.SelectMany(pictures, p => p));
            meshRenderer = GetComponent<MeshRenderer>();
        }

        /// <summary>With the simulation: the state's list (WorldClicks.SightFigure or SightFixture) and number whose frame this sprite shows.</summary>
        public int StateKind { get; private set; }
        public int StateIndex { get; private set; } = -1;

        public void FollowState(int kind, int index)
        {
            StateKind = kind;
            StateIndex = index;
        }

        /// <summary>Shows frame <paramref name="f"/> (the state's); a frame this sprite has no pictures for keeps the one shown.</summary>
        public void ShowFrame(int f)
        {
            if (!original || f == frame || f < 0 || f >= frameMaterials.Length) return;
            frame = f;
            if (picture >= 0) ShowPicture(picture);
        }

        /// <summary>The NPC type whose idle animation <see cref="WorldStep"/> plays (frame and timer start at 0).</summary>
        public void AnimateNpc(NpcType type)
        {
            idleType = type;
            idle = new IdleState();
        }

        /// <summary>The object type whose frames <see cref="WorldStep"/> steps through.</summary>
        public void AnimateObject(int typeIndex, ObjectType type, SpriteLayout spriteLayout)
        {
            objectTypeIndex = typeIndex;
            objectType = type;
            layout = spriteLayout;
        }

        /// <param name="views">One material per view; null where the view is an empty stub.</param>
        /// <param name="headingDegrees">Yaw the thing faces: 0 = y+1, 90 = x+1.</param>
        public void Init(Material[] views, Vector3[] viewScales, float headingDegrees)
        {
            materials = views;
            scales = viewScales;
            heading = headingDegrees;
            meshRenderer = GetComponent<MeshRenderer>();
        }

        /// <summary>The view shown to a camera at <paramref name="cameraPos"/> (world space).</summary>
        public int ViewFor(Vector3 cameraPos)
        {
            int n = materials.Length;
            Vector3 d = cameraPos - transform.position;
            float toCamera = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float a = Mathf.Repeat(heading - toCamera, 360f);
            int v = Mathf.RoundToInt(a / (360f / n)) % n;
            if (materials[v] != null) return v;
            // An empty view: the nearest drawn one, the neighbour towards the back first. Documented for
            // monsters whose views 2 and 4 are empty (13 six-view NPC types in M): the back view, 3, is used.
            int back = n / 2;
            for (int k = 1; k <= n / 2; k++)
            {
                int a1 = (v + k) % n, a2 = (v - k + n) % n;
                int d1 = Mathf.Min(Mathf.Abs(a1 - back), n - Mathf.Abs(a1 - back));
                int d2 = Mathf.Min(Mathf.Abs(a2 - back), n - Mathf.Abs(a2 - back));
                int first = d1 <= d2 ? a1 : a2, second = first == a1 ? a2 : a1;
                if (materials[first] != null) return first;
                if (materials[second] != null) return second;
            }
            return v;
        }

        public void Show(int view)
        {
            if (view == CurrentView || materials[view] == null) return;
            CurrentView = view;
            meshRenderer.sharedMaterial = materials[view];
            transform.localScale = scales[view];
        }

        void OnEnable() => SpriteFacing.Add(this);
        void OnDisable() => SpriteFacing.Remove(this);

        /// <summary>Billboards the card to <paramref name="cam"/> and shows the view for the camera's angle.</summary>
        public void FaceCamera(Camera cam)
        {
            if (this == null || materials == null) return;
            bool faced = SpriteFacing.Facing(cam, out var r);
            if (faced) transform.rotation = r;
            if (!original)
            {
                Show(ViewFor(cam.transform.position));
                return;
            }
            // The original projects a sprite as if it stood 1/8 cell nearer (view_project_point): the card moves
            // towards the camera along its view, which gives the same column, size and hiding by walls.
            var parent = transform.parent;
            Vector3 at = parent != null ? parent.TransformPoint(anchor) : anchor;
            Vector3 f = cam.transform.forward;
            f.y = 0;
            transform.position = faced ? at - f.normalized * towardsCamera : at;
            Vector3 from = parent != null ? parent.TransformPoint(viewFrom) : viewFrom;
            Vector3 d = cam.transform.position - from;
            double toCamera = System.Math.Atan2(d.x, d.z) * (180.0 / System.Math.PI);
            if (WallShadeView.Beyond(cam, at)) { meshRenderer.enabled = false; return; }
            ShowPicture(SpriteFrames.PictureOffset(SpriteFrames.ViewAngle(facing, toCamera), dirFrames, twoLayer));
        }

        /// <summary>Shows picture <paramref name="p"/> of the current frame (original's rules).</summary>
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
            if (CurrentView == shown && meshRenderer.sharedMaterial == mats[shown]) return;
            CurrentView = shown;
            meshRenderer.sharedMaterial = mats[shown];
            transform.localScale = frameScales[frame][shown];
        }

        /// <summary>
        /// One world step of the original (about 110 ms, see SpriteFrames.WorldStepSeconds): an NPC's idle animation
        /// or an object's next frame. The picture changes at once when the frame does.
        /// </summary>
        public void WorldStep()
        {
            if (!original) return;
            int next = frame;
            if (idleType != null)
            {
                SpriteFrames.StepIdle(ref idle, idleType);
                next = idle.Frame;
            }
            else if (objectType != null) next = SpriteFrames.StepObject(frame, objectTypeIndex, objectType, layout);
            if (next == frame || next < 0 || next >= frameMaterials.Length) return;
            frame = next;
            if (picture >= 0) ShowPicture(picture);
        }
    }
}
