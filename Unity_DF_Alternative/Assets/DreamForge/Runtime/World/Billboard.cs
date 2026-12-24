// SPDX-License-Identifier: GPL-3.0-only
using System.Collections.Generic;
using DreamForge.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace DreamForge.World
{
    /// <summary>A sprite card that turns to face each camera before that camera renders.</summary>
    public interface ICameraFacing
    {
        /// <summary>What it shows: the thing's kind and its number in the state's list. The cards of one thing share it.</summary>
        (SpriteKind Kind, int Index) Shows { get; }
        /// <summary>Where that thing stands in the world; its height does not matter.</summary>
        Vector3 Place { get; }
        /// <summary>Turns the card; it stands <paramref name="nearer"/> world units nearer the camera than its thing (<see cref="SpriteFacing.Nearer"/>).</summary>
        void FaceCamera(Camera cam, float nearer);
    }

    /// <summary>
    /// Turns every registered sprite card to face each camera just before it renders. Hooked to
    /// <see cref="RenderPipelineManager.beginCameraRendering"/> (URP and other scriptable pipelines) and
    /// <see cref="Camera.onPreCull"/> (the built-in pipeline). OnWillRenderObject is not used: under URP it gets
    /// no Camera.current in normal frames, so the cards never turned and went edge-on from the side.
    /// Cards in each other's way get the original's order here (Simulation.SpriteOrder).
    /// </summary>
    public static class SpriteFacing
    {
        static readonly List<ICameraFacing> cards = new List<ICameraFacing>();
        /// <summary>The cards that are shown.</summary>
        public static IReadOnlyList<ICameraFacing> Cards => cards;
        static bool hooked;
        static readonly SpriteOrder order = new SpriteOrder();
        static GameState game;
        static float cellSize = 1;

        /// <summary>The game whose things the cards show and the size of its cells; null: the cards keep no order.</summary>
        public static void Of(GameState state, float cell)
        {
            game = state;
            cellSize = cell;
        }

        public static void Add(ICameraFacing card)
        {
            cards.Add(card);
            if (hooked) return;
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            Camera.onPreCull += Face;
            hooked = true;
        }

        public static void Remove(ICameraFacing card)
        {
            cards.Remove(card);
            if (cards.Count > 0 || !hooked) return;
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            Camera.onPreCull -= Face;
            hooked = false;
        }

        static void OnBeginCamera(ScriptableRenderContext context, Camera cam) => Face(cam);

        /// <summary>Faces every card to <paramref name="cam"/> (also for tests that render by hand).</summary>
        public static void Face(Camera cam)
        {
            if (cam == null) return;
            PutInOrder(cam);
            for (int i = 0; i < cards.Count; i++)
            {
                var (kind, index) = cards[i].Shows;
                cards[i].FaceCamera(cam, (float)order.NearerOf(kind, index) * cellSize);
            }
        }

        static void PutInOrder(Camera cam)
        {
            order.Clear();
            Vector3 f = cam.transform.forward, eye = cam.transform.position;
            f.y = 0;
            if (game == null || cam.orthographic || f.sqrMagnitude <= 1e-6f) return;
            f.Normalize();
            foreach (var card in cards)
            {
                var (kind, index) = card.Shows;
                Vector3 d = (card.Place - eye) / cellSize;
                order.Add(kind, index, d.x * f.x + d.z * f.z, d.x * f.z - d.z * f.x, game.View.WallScale, game.DrawList);
            }
            order.Sort();
        }

        /// <summary>
        /// Moves <paramref name="card"/> <paramref name="nearer"/> world units towards the eye of <paramref name="cam"/> and
        /// makes it as much smaller, so its picture stays as it is on the screen and only what it hides changes.
        /// </summary>
        public static void Nearer(Transform card, Camera cam, float nearer)
        {
            if (nearer <= 0) return;
            Vector3 f = cam.transform.forward, eye = cam.transform.position;
            f.y = 0;
            float depth = Vector3.Dot(card.position - eye, f.normalized);
            if (depth <= nearer) return;
            float part = 1 - nearer / depth;
            card.position = eye + (card.position - eye) * part;
            card.localScale *= part;
        }

        /// <summary>The rotation that turns a card (front facing -Z) about the vertical axis to face <paramref name="cam"/>.</summary>
        public static bool Facing(Camera cam, out Quaternion rotation)
        {
            Vector3 f = cam.transform.forward;
            f.y = 0;
            rotation = f.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(f, Vector3.up) : Quaternion.identity;
            return f.sqrMagnitude > 1e-6f;
        }
    }
}
