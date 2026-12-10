using Match3.Core;
using UnityEngine;

namespace Match3.Game
{
    /// <summary>
    /// Square cells, as large as the safe area allows after the HUD reserves and a side margin, centered.
    /// All values in world units.
    /// </summary>
    public sealed class BoardLayout
    {
        private readonly int width, height;

        public float CellSize { get; }
        public Rect BoardRect { get; }

        public BoardLayout(int width, int height, Rect safeArea, float topReserved, float bottomReserved, float side = 0f)
        {
            this.width = width;
            this.height = height;
            var avail = new Rect(safeArea.x + side, safeArea.y + bottomReserved, safeArea.width - 2f * side, safeArea.height - topReserved - bottomReserved);
            CellSize = Mathf.Min(avail.width / width, avail.height / height);
            var size = new Vector2(CellSize * width, CellSize * height);
            BoardRect = new Rect(avail.center - size * 0.5f, size);
        }

        public Vector2 CellToWorld(GridPos p) =>
            new Vector2(BoardRect.xMin + (p.X + 0.5f) * CellSize, BoardRect.yMin + (p.Y + 0.5f) * CellSize);

        public bool TryWorldToCell(Vector2 w, out GridPos p)
        {
            var x = Mathf.FloorToInt((w.x - BoardRect.xMin) / CellSize);
            var y = Mathf.FloorToInt((w.y - BoardRect.yMin) / CellSize);
            p = new GridPos(x, y);
            return x >= 0 && y >= 0 && x < width && y < height;
        }
    }
}
