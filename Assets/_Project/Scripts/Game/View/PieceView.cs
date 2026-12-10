using System.Collections.Generic;
using Match3.Core;
using Match3.Motion;
using UnityEngine;

namespace Match3.Game
{
    /// <summary>
    /// A piece on screen. x/y are "snappy" springs (swaps) or a gravity fall along a path; scale is a spring
    /// ("playful" pop and landing squash, "crisp" clear). Every command starts from the current position and velocity.
    /// </summary>
    public sealed class PieceView : MonoBehaviour
    {
        private SpriteRenderer sr;
        private Body x, y, scale, squash;
        private float cell = 1f;
        private float baseScale = 0.88f;

        // Fall along a path, in cell units: straight steps fall freely, diagonal ones slide down a 45° ramp (FallMath.StepPath).
        private float[] pathX, pathY;
        private int pathSeg;
        private Vector2 pathEnd;
        private float fallV;
        private bool falling;

        // Bounce swap: go to `bounceTarget`, then back home.
        private Vector2? bounceHome;
        private bool clearing;
        private bool flying, clearOnArrival;
        private SpecialRig rig;

        public Piece Piece { get; private set; }
        /// <summary>A special's layers and their motion; null for plain pieces.</summary>
        public SpecialRig Rig => rig;
        public bool Settled { get; private set; }
        /// <summary>On its cell and not moving; cosmetic springs (pop, squash) may still run.</summary>
        public bool Placed => !falling && !bounceHome.HasValue && !clearing && x.Settled && y.Settled;

        public void Init(Piece piece, Vector2 pos, float cellSize, int order)
        {
            sr = gameObject.AddComponent<SpriteRenderer>();
            sr.sortingOrder = order;
            sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask; // new pieces enter from the board edge, not above it
            cell = cellSize;
            x = new Body(FeelPresets.Swap, pos.x);
            y = new Body(FeelPresets.Swap, pos.y);
            scale = new Body(FeelPresets.Pop, 1f);
            squash = new Body(FeelPresets.Pop, 0f);
            SetPiece(piece);
            Apply();
        }

        public void SetPiece(Piece piece)
        {
            Piece = piece;
            sr.sprite = PlaceholderArt.For(piece);
            rig = SpecialRig.Sync(this, sr, piece, cell, rig); // a layered special swaps in its still layer
            // Art has ~12% padding baked in, the placeholder shapes more; both end up at about 85% of a cell.
            baseScale = PlaceholderArt.IsArt(sr.sprite) ? 1.12f : 0.88f;
            name = piece.ToString();
        }

        public Vector2 Position => new Vector2(x.Value, y.Value);
        public Vector2 Velocity => new Vector2(x.Velocity, y.Velocity);

        /// <summary>Knocks the squash spring (negative flattens): the flash pot's charge, the clapper's clack.</summary>
        public void Punch(float velocity) => squash.Kick(velocity);

        public float SquashVelocity => squash.Velocity;

        public void SwapTo(Vector2 pos)
        {
            falling = false;
            bounceHome = null;
            x.To(pos.x, FeelPresets.Swap);
            y.To(pos.y, FeelPresets.Swap);
            Settled = false;
        }

        public void BounceSwap(Vector2 there, Vector2 home)
        {
            SwapTo(there);
            bounceHome = home;
        }

        public void FlyTo(Vector2 pos)
        {
            flying = true;
            falling = false;
            x.To(pos.x, FeelPresets.Flight);
            y.To(pos.y, FeelPresets.Flight);
            Settled = false;
        }

        /// <summary>Flown to its target (by <see cref="FlyTo"/>) and come to rest there.</summary>
        public bool Arrived => flying && x.Settled && y.Settled;

        /// <summary>Flies on, then clears itself once it has arrived (the drone: it vanishes where it strikes, not on the way).</summary>
        public void ClearOnArrival() => clearOnArrival = true;

        public void FollowPath(IReadOnlyList<Vector2> points)
        {
            if (points.Count < 2) return;
            pathX = new float[points.Count];
            pathY = new float[points.Count];
            for (var i = 0; i < points.Count; i++)
            {
                pathX[i] = points[i].x / cell;
                pathY[i] = points[i].y / cell;
            }
            pathSeg = 0;
            pathEnd = points[points.Count - 1];
            falling = true;
            fallV = Mathf.Min(y.Velocity, 0f) / cell; // keep any downward speed, in cells/s
            x.Snap(x.Value);
            Settled = false;
        }

        public void PopIn()
        {
            scale.Snap(0f);
            scale.To(1f, FeelPresets.Pop);
            Settled = false;
        }

        public void Clear()
        {
            clearing = true;
            scale.To(0f, FeelPresets.Clear);
            Settled = false;
        }

        private void Update()
        {
            var dt = Time.deltaTime;
            if (falling) StepFall(dt);
            else
            {
                x.Step(dt);
                y.Step(dt);
                if (bounceHome.HasValue && x.Settled && y.Settled)
                {
                    var home = bounceHome.Value;
                    bounceHome = null;
                    x.To(home.x);
                    y.To(home.y);
                }
            }
            if (clearOnArrival && Arrived)
            {
                clearOnArrival = false;
                Clear();
            }
            scale.Step(dt);
            squash.Step(dt);
            Apply();

            if (clearing && (scale.Value <= 0.02f || MotionSettings.ReducedMotion))
            {
                Destroy(gameObject);
                return;
            }
            Settled = !falling && !bounceHome.HasValue && x.Settled && y.Settled && scale.Settled && squash.Settled && !clearing;
        }

        private void StepFall(float dt)
        {
            if (MotionSettings.ReducedMotion)
            {
                Land(pathEnd, 0f);
                return;
            }
            // Fall in cell units so gravity stays "cells per second squared" at any board size.
            var yc = y.Value / cell;
            var landed = FallMath.StepPath(pathX, pathY, ref yc, ref fallV, ref pathSeg, FeelPresets.FallGravity, dt, out var xc, out var impact);
            y.Snap(yc * cell);
            x.Snap(xc * cell);
            if (landed) Land(pathEnd, impact);
        }

        private void Land(Vector2 at, float impactCellsPerSecond)
        {
            falling = false;
            x.Snap(at.x);
            y.Snap(at.y);
            // Squash from the impact; the "playful" spring brings it back with one small bounce.
            squash.Kick(-impactCellsPerSecond * 0.04f);
        }

        private void Apply()
        {
            transform.localPosition = new Vector3(x.Value, y.Value + (rig != null ? rig.Rise : 0f), 0f); // a flyer is drawn above its spot
            var s = Mathf.Max(scale.Value, 0f);
            var q = clearing ? 0f : Mathf.Clamp(squash.Value, -0.3f, 0.3f); // negative = flattened
            var lifted = rig != null ? rig.Lift : 1f;
            var facing = rig != null ? rig.Facing : 1f; // a flyer turns round to face where it flies
            transform.localScale = new Vector3(s * (1f - q) * facing, s * (1f + q), 1f) * (cell * baseScale * lifted);
        }
    }
}
