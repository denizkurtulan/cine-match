using System;
using Match3.Core;
using Match3.Motion;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Match3.Game
{
    /// <summary>
    /// Touch/mouse: press a piece, move a third of a cell → one swipe in the dominant direction; release on the
    /// same cell without moving → tap. Keyboard: arrows move a focus cell, Space taps, Shift+arrow swipes.
    /// Everything goes through Swipe/Tap, which do nothing while disabled.
    /// </summary>
    public sealed class BoardInput : MonoBehaviour
    {
        private const float SwipeThresholdCells = 0.35f;

        private GridPos? pressCell;
        private Vector2 pressWorld;
        private bool swipedThisPress;
        private GridPos focus;
        private SpriteRenderer focusMarker;
        private Body focusX, focusY;

        public BoardLayout Layout;
        public Camera Camera;
        public bool Enabled;

        public event Action<GridPos, GridPos> Swiped;
        public event Action<GridPos> Tapped;

        public void Swipe(GridPos from, GridPos to)
        {
            if (Enabled) Swiped?.Invoke(from, to);
        }

        public void Tap(GridPos cell)
        {
            if (Enabled) Tapped?.Invoke(cell);
        }

        public void ResetFor(BoardLayout layout)
        {
            Layout = layout;
            pressCell = null;
            focus = new GridPos(0, 0);
            if (focusMarker == null)
            {
                var go = new GameObject("focus");
                go.transform.SetParent(transform, false);
                focusMarker = go.AddComponent<SpriteRenderer>();
                focusMarker.sprite = PlaceholderArt.Cell();
                focusMarker.color = new Color(PlaceholderArt.Accent.r, PlaceholderArt.Accent.g, PlaceholderArt.Accent.b, 0.35f);
                focusMarker.sortingOrder = 1;
            }
            focusMarker.enabled = false;
            var w = layout.CellToWorld(focus);
            focusX = new Body(FeelPresets.Swap, w.x);
            focusY = new Body(FeelPresets.Swap, w.y);
        }

        private void Update()
        {
            if (Layout == null || Camera == null) return;
            HandlePointer();
            HandleKeyboard();
            if (focusMarker != null && focusMarker.enabled)
            {
                focusX.Step(Time.deltaTime);
                focusY.Step(Time.deltaTime);
                focusMarker.transform.localPosition = new Vector3(focusX.Value, focusY.Value, 0f);
                focusMarker.transform.localScale = Vector3.one * Layout.CellSize;
            }
        }

        private void HandlePointer()
        {
            var pointer = Pointer.current;
            if (pointer == null) return;
            var world = (Vector2)Camera.ScreenToWorldPoint(pointer.position.ReadValue());

            if (pointer.press.wasPressedThisFrame)
            {
                swipedThisPress = false;
                pressCell = Layout.TryWorldToCell(world, out var cell) ? cell : (GridPos?)null;
                pressWorld = world;
            }

            if (pressCell.HasValue && pointer.press.isPressed && !swipedThisPress)
            {
                var delta = world - pressWorld;
                if (delta.magnitude >= SwipeThresholdCells * Layout.CellSize)
                {
                    swipedThisPress = true;
                    var dir = Mathf.Abs(delta.x) >= Mathf.Abs(delta.y)
                        ? (delta.x > 0 ? GridPos.Right : GridPos.Left)
                        : (delta.y > 0 ? GridPos.Up : GridPos.Down);
                    Swipe(pressCell.Value, pressCell.Value + dir);
                }
            }

            if (pointer.press.wasReleasedThisFrame)
            {
                if (pressCell.HasValue && !swipedThisPress && Layout.TryWorldToCell(world, out var releaseCell) && releaseCell == pressCell.Value)
                    Tap(releaseCell);
                pressCell = null;
            }
        }

        private void HandleKeyboard()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            GridPos? dir = null;
            if (kb.leftArrowKey.wasPressedThisFrame) dir = GridPos.Left;
            else if (kb.rightArrowKey.wasPressedThisFrame) dir = GridPos.Right;
            else if (kb.upArrowKey.wasPressedThisFrame) dir = GridPos.Up;
            else if (kb.downArrowKey.wasPressedThisFrame) dir = GridPos.Down;

            if (dir.HasValue)
            {
                focusMarker.enabled = true;
                var next = focus + dir.Value;
                if (kb.shiftKey.isPressed) Swipe(focus, next);
                if (Layout.TryWorldToCell(Layout.CellToWorld(next), out _)) MoveFocus(next);
            }
            if (kb.spaceKey.wasPressedThisFrame)
            {
                focusMarker.enabled = true;
                Tap(focus);
            }
        }

        private void MoveFocus(GridPos cell)
        {
            focus = cell;
            var w = Layout.CellToWorld(cell);
            focusX.To(w.x);
            focusY.To(w.y);
        }
    }
}
