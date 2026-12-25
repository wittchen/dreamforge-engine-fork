// SPDX-License-Identifier: GPL-3.0-only
using DreamForge.Formats;
using DreamForge.Simulation;
using UnityEngine;

namespace DreamForge.World
{
    /// <summary>
    /// The moving part of a door cell: a leaf in the middle of the cell in two halves, each with its box collider, that
    /// slide sideways into the walls. The phase lives in the door record of the simulation's level, which steps it; the leaf
    /// follows the record and stops a click's ray where a half stands, unless fully open (phase 0). In one wall set of M
    /// the leaf stands still, shows a picture per phase and stops no click (<see cref="InitPictures"/>).
    /// </summary>
    public sealed class Door : MonoBehaviour
    {
        BoxCollider lowBox, highBox;

        // The door record (phase in byte 6), the two halves and the direction from the low half to the
        // high one.
        CellRecord record;
        Transform lowHalf, highHalf;
        Vector3 lowToHigh;
        float cellSize;
        int shownPhase = -1;
        // A leaf that stands still and changes its picture instead (LevelLayout.PictureDoorsWallSet): each half's own
        // materials, and one per picture 1 to 4.
        Material[] lowOwn, highOwn, lowPictures, highPictures;

        /// <summary>
        /// The door of <paramref name="doorRecord"/>: <paramref name="low"/> and <paramref name="high"/>
        /// are the two halves of the leaf (built closed, with their colliders), <paramref name="lowToHigh"/> the world
        /// direction from the low half to the high one. Each half slides out by 1/2 - phase/16 of the cell.
        /// </summary>
        public void Init(float cellSize, CellRecord doorRecord, Transform low, Transform high, Vector3 lowToHigh)
        {
            this.cellSize = cellSize;
            lowBox = low.GetComponent<BoxCollider>();
            highBox = high.GetComponent<BoxCollider>();
            record = doorRecord;
            lowHalf = low;
            highHalf = high;
            this.lowToHigh = lowToHigh.normalized;
            Apply();
        }

        /// <summary>
        /// Makes the door one whose leaf stands still and shows a picture per phase, for the
        /// low and the high half (<see cref="PictureOf"/> 1 to <see cref="DoorLeaves.Pictures"/> at index 0 on).
        /// </summary>
        public void InitPictures(Material[] low, Material[] high)
        {
            lowPictures = low;
            highPictures = high;
            lowOwn = lowHalf.GetComponent<MeshRenderer>().sharedMaterials;
            highOwn = highHalf.GetComponent<MeshRenderer>().sharedMaterials;
            lowBox.enabled = highBox.enabled = false;   // webs: a click goes through to what is behind them, as in the original (0x36d34)
            Apply();
        }

        /// <summary>The picture (1 to <see cref="DoorLeaves.Pictures"/>) such a door shows at phase <paramref name="phase"/>, 0 for its own textures (closed) (0x492b4).</summary>
        public static int PictureOf(int phase) => phase >= DoorLeaves.Closed ? 0 : DoorLeaves.Pictures - (phase >> 1);

        static void ShowPicture(Transform half, Material[] own, Material[] pictures, int picture)
        {
            var mats = (Material[])own.Clone();
            if (picture > 0) for (int i = 0; i < mats.Length; i++) mats[i] = pictures[picture - 1];   // both rows show the same
            half.GetComponent<MeshRenderer>().sharedMaterials = mats;
        }

        void Update()
        {
            if (record.Arg6 != shownPhase) Apply();
        }

        void Apply()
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
                return;
            }
            float shift = (0.5f - DoorLeaves.HalfWidth(record.Arg6)) * cellSize;
            lowHalf.localPosition = -lowToHigh * shift;
            highHalf.localPosition = lowToHigh * shift;
            lowBox.enabled = highBox.enabled = record.Arg6 != DoorLeaves.Open;
        }
    }
}
