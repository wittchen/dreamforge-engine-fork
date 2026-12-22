// SPDX-License-Identifier: GPL-3.0-only
using DreamForge.Formats;
using DreamForge.Simulation;
using UnityEngine;

namespace DreamForge.World
{
    /// <summary>
    /// The moving part of a door cell and a box collider filling the cell.
    /// Slide-up doors (M): the cell's faces; opening slides them up out of the way; the door blocks until fully open
    /// and again as soon as it starts to close.
    /// Split-sideways doors (S, <see cref="InitSplit"/>): a leaf in the middle of the cell in two halves that slide
    /// sideways into the walls; the phase lives in the door record of the simulation's level, which steps it; the leaf
    /// follows the record and blocks unless fully open (phase 0). In one wall set of M the leaf stands still and shows a
    /// picture per phase instead (<see cref="InitPictures"/>).
    /// </summary>
    public sealed class Door : MonoBehaviour
    {
        /// <summary>
        /// INFERRED from data, not in docs: every door record in M starts at position 8 (byte 0x06) on a wall
        /// cell with the blocking bit set, so 8 is taken as closed and 0 as open.
        /// </summary>
        public const int ClosedPosition = 8;

        /// <summary>
        /// NOT FROM DATA: how the game animates a door is unknown (speed byte 0x07 is 0 in every M door).
        /// A placeholder: the door slides up by its full height over this many seconds.
        /// </summary>
        public const float SlideSeconds = 0.6f;

        public Vector2Int Cell { get; private set; }
        /// <summary>Where the door is heading: true = open.</summary>
        public bool WantsOpen => record != null ? record.Arg7 == 0xFF || (record.Arg7 == 0 && record.Arg6 == DoorLeaves.Open) : wantsOpen;
        /// <summary>0 = closed, 1 = fully open.</summary>
        public float Openness => record != null ? (DoorLeaves.Closed - record.Arg6) / (float)DoorLeaves.Closed : openness;
        public bool IsFullyOpen => Openness >= 1f;
        /// <summary>Set by the level: true while the party stands in the door's way (a door won't move or close on them).</summary>
        public System.Func<bool> Occupied;

        bool wantsOpen;
        float openness;
        float height;
        BoxCollider box;

        // Split-sideways: the door record (phase in byte 6), the two halves and the direction from the low half to the
        // high one.
        CellRecord record;
        Transform lowHalf, highHalf;
        Vector3 lowToHigh;
        float cellSize;
        int shownPhase = -1;
        // A leaf that stands still and changes its picture instead (LevelLayout.PictureDoorsWallSet): each half's own
        // materials, and one per picture 1 to 4.
        Material[] lowOwn, highOwn, lowPictures, highPictures;

        public void Init(Vector2Int cell, float cellSize, float wallHeight)
        {
            Cell = cell;
            height = wallHeight;
            this.cellSize = cellSize;
            box = gameObject.AddComponent<BoxCollider>();
            box.center = LevelGeometryBuilder.GridToWorld(cell.x + 0.5f, cell.y + 0.5f, cellSize, wallHeight / 2f);
            box.size = new Vector3(cellSize, wallHeight, cellSize);
            Apply();
        }

        /// <summary>
        /// Makes this a split-sideways door after <see cref="Init"/>: <paramref name="low"/> and <paramref name="high"/>
        /// are the two halves of the leaf (built closed), <paramref name="lowToHigh"/> the world direction from the low
        /// half to the high one. Each half slides out by 1/2 - phase/16 of the cell.
        /// </summary>
        public void InitSplit(CellRecord doorRecord, Transform low, Transform high, Vector3 lowToHigh)
        {
            record = doorRecord;
            lowHalf = low;
            highHalf = high;
            this.lowToHigh = lowToHigh.normalized;
            shownPhase = -1;
            Apply();
        }

        /// <summary>
        /// Makes the split door (<see cref="InitSplit"/>) one whose leaf stands still and shows a picture per phase, for the
        /// low and the high half (<see cref="PictureOf"/> 1 to <see cref="Pictures"/> at index 0 on).
        /// </summary>
        public void InitPictures(Material[] low, Material[] high)
        {
            lowPictures = low;
            highPictures = high;
            lowOwn = lowHalf.GetComponent<MeshRenderer>().sharedMaterials;
            highOwn = highHalf.GetComponent<MeshRenderer>().sharedMaterials;
            Apply();
        }

        /// <summary>How many pictures a door that changes its picture has between closed and open.</summary>
        public const int Pictures = 4;

        /// <summary>The picture (1 to <see cref="Pictures"/>) such a door shows at phase <paramref name="phase"/>, 0 for its own textures (closed) (0x492b4).</summary>
        public static int PictureOf(int phase) => phase >= DoorLeaves.Closed ? 0 : Pictures - (phase >> 1);

        static void ShowPicture(Transform half, Material[] own, Material[] pictures, int picture)
        {
            var mats = (Material[])own.Clone();
            if (picture > 0) for (int i = 0; i < mats.Length; i++) mats[i] = pictures[picture - 1];   // both rows show the same
            half.GetComponent<MeshRenderer>().sharedMaterials = mats;
        }

        /// <summary>Slide-up doors: where to head. Split-sideways doors move only in the simulation; this does nothing there.</summary>
        public void SetOpen(bool open)
        {
            if (record == null) wantsOpen = open;
        }

        /// <summary>Jumps to the end of the current movement (for tests and level setup). Slide-up doors only.</summary>
        public void Finish()
        {
            if (record != null) return;
            if (!wantsOpen && Occupied != null && Occupied()) return;
            openness = wantsOpen ? 1f : 0f;
            Apply();
        }

        void Update()
        {
            if (record != null)
            {
                if (record.Arg6 != shownPhase) Apply();
                return;
            }
            float target = wantsOpen ? 1f : 0f;
            if (Mathf.Approximately(openness, target)) return;
            if (!wantsOpen && Occupied != null && Occupied()) return;   // wait until the cell is clear
            openness = Mathf.MoveTowards(openness, target, Time.deltaTime / SlideSeconds);
            Apply();
        }

        void Apply()
        {
            if (record != null)
            {
                shownPhase = record.Arg6;
                if (lowPictures != null)
                {
                    bool stands = record.Arg6 != DoorLeaves.Open;
                    lowHalf.localPosition = highHalf.localPosition = Vector3.zero;
                    lowHalf.gameObject.SetActive(stands);
                    highHalf.gameObject.SetActive(stands);
                    if (stands)
                    {
                        ShowPicture(lowHalf, lowOwn, lowPictures, PictureOf(record.Arg6));
                        ShowPicture(highHalf, highOwn, highPictures, PictureOf(record.Arg6));
                    }
                    box.enabled = stands;
                    return;
                }
                float shift = (0.5f - DoorLeaves.HalfWidth(record.Arg6)) * cellSize;
                if (lowHalf != null) lowHalf.localPosition = -lowToHigh * shift;
                if (highHalf != null) highHalf.localPosition = lowToHigh * shift;
                box.enabled = record.Arg6 != DoorLeaves.Open;
                return;
            }
            transform.localPosition = Vector3.up * (openness * height);
            // Block unless fully open; a closing door blocks at once.
            box.enabled = !(wantsOpen && IsFullyOpen);
            // The box moves with the door; keep it in the cell.
            box.center = new Vector3(box.center.x, height / 2f - transform.localPosition.y, box.center.z);
        }
    }
}
