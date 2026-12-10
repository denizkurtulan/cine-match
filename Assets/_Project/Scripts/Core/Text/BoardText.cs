using System;
using System.Collections.Generic;
using System.Text;

namespace Match3.Core
{
    /// <summary>
    /// Board layout grammar. Whitespace-separated tokens, newline-separated rows, first line = top row.
    /// _ playable cell without piece · . gap · R Y B G P colored piece · H/V spotlight · D drone · X pyro ·
    /// K clapper · Q lost prop · 1 2 3 cardboard layers · r y b g p colour gel of that colour · S sandbag ·
    /// suffix ! = dark tile, suffix # = curtain (both only on _ or a piece) · suffix ~ = one layer of film tape,
    /// = two layers (only on _ or a colored piece). Suffixes are read in any order and written as "R!#~".
    /// </summary>
    public static class BoardText
    {
        private const string ColorLetters = "RYBGP"; // in PieceColor order
        private const string GelLetters = "rybgp"; // in PieceColor order

        public static Board Parse(string text)
        {
            if (text == null) throw new FormatException("layout is null");
            var lines = new List<string[]>();
            foreach (var raw in text.Replace("\r", "").Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0) continue;
                lines.Add(line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
            }
            if (lines.Count == 0) throw new FormatException("layout is empty");

            var width = lines[0].Length;
            var height = lines.Count;
            var board = new Board(width, height);
            for (var row = 0; row < height; row++)
            {
                if (lines[row].Length != width)
                    throw new FormatException($"row {row + 1} has {lines[row].Length} tokens, expected {width}");
                var y = height - 1 - row;
                for (var x = 0; x < width; x++)
                    ParseToken(board, new GridPos(x, y), lines[row][x], row + 1, x + 1);
            }
            return board;
        }

        private static void ParseToken(Board board, GridPos p, string token, int row, int col)
        {
            var cell = board[p];
            var dark = false;
            var curtain = false;
            var tape = 0;
            for (var i = 1; i < token.Length; i++)
            {
                if (token[i] == '!' && !dark) dark = true;
                else if (token[i] == '#' && !curtain) curtain = true;
                else if ((token[i] == '~' || token[i] == '=') && tape == 0) tape = token[i] == '~' ? 1 : 2;
                else throw new FormatException($"unknown token '{token}' at row {row}, column {col}");
            }
            var c = token[0];
            var colorIndex = ColorLetters.IndexOf(c);
            var gelIndex = GelLetters.IndexOf(c);
            if (colorIndex >= 0)
                cell.Piece = Piece.Colored(board.NextPieceId(), (PieceColor)colorIndex);
            else if (gelIndex >= 0)
                cell.Gel = (PieceColor)gelIndex;
            else
                switch (c)
                {
                    case '_': break;
                    case '.': cell.Kind = CellKind.Gap; break;
                    case 'H': cell.Piece = Piece.MakeSpecial(board.NextPieceId(), SpecialKind.Spotlight, LineAxis.Horizontal); break;
                    case 'V': cell.Piece = Piece.MakeSpecial(board.NextPieceId(), SpecialKind.Spotlight, LineAxis.Vertical); break;
                    case 'D': cell.Piece = Piece.MakeSpecial(board.NextPieceId(), SpecialKind.Drone); break;
                    case 'X': cell.Piece = Piece.MakeSpecial(board.NextPieceId(), SpecialKind.Pyro); break;
                    case 'K': cell.Piece = Piece.MakeSpecial(board.NextPieceId(), SpecialKind.Clapper); break;
                    case 'Q': cell.Piece = Piece.MakeProp(board.NextPieceId()); break;
                    case '1':
                    case '2':
                    case '3': cell.Cardboard = c - '0'; break;
                    case 'S': cell.Sandbag = true; break;
                    default: throw new FormatException($"unknown token '{token}' at row {row}, column {col}");
                }
            if (dark)
            {
                if (cell.Kind == CellKind.Gap || IsBlock(cell))
                    throw new FormatException($"dark tile not allowed on '{token[0]}' at row {row}, column {col}");
                cell.Dark = true;
            }
            if (curtain)
            {
                if (cell.Kind == CellKind.Gap || IsBlock(cell))
                    throw new FormatException($"curtain not allowed on '{token[0]}' at row {row}, column {col}");
                cell.Curtain = true;
            }
            if (tape > 0)
            {
                if (cell.Kind == CellKind.Gap || IsBlock(cell) || (cell.Piece != null && !cell.Piece.IsColored))
                    throw new FormatException($"tape not allowed on '{token[0]}' at row {row}, column {col}");
                cell.Tape = tape;
            }
        }

        /// <summary>Cardboard, a gel or a sandbag: a cell that takes no suffix.</summary>
        private static bool IsBlock(Cell cell) => cell.Cardboard > 0 || cell.Gel != null || cell.Sandbag;

        public static string Format(Board board)
        {
            var sb = new StringBuilder();
            for (var y = board.Height - 1; y >= 0; y--)
            {
                for (var x = 0; x < board.Width; x++)
                {
                    if (x > 0) sb.Append(' ');
                    var cell = board[new GridPos(x, y)];
                    sb.Append(Token(cell));
                    if (cell.Dark) sb.Append('!');
                    if (cell.Curtain) sb.Append('#');
                    if (cell.Tape > 0) sb.Append(cell.Tape == 1 ? '~' : '=');
                }
                if (y > 0) sb.Append('\n');
            }
            return sb.ToString();
        }

        private static char Token(Cell cell)
        {
            if (cell.Kind == CellKind.Gap) return '.';
            if (cell.Cardboard > 0) return (char)('0' + cell.Cardboard);
            if (cell.Gel != null) return GelLetters[(int)cell.Gel.Value];
            if (cell.Sandbag) return 'S';
            var p = cell.Piece;
            if (p == null) return '_';
            if (p.IsProp) return 'Q';
            switch (p.Special)
            {
                case SpecialKind.Spotlight: return p.Axis == LineAxis.Horizontal ? 'H' : 'V';
                case SpecialKind.Drone: return 'D';
                case SpecialKind.Pyro: return 'X';
                case SpecialKind.Clapper: return 'K';
                default: return ColorLetters[(int)p.Color];
            }
        }
    }
}
