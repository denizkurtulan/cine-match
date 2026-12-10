using System.Collections.Generic;
using Match3.Core;
using UnityEngine;

namespace Match3.Game
{
    /// <summary>Something a level can bring for the first time, with the words that introduce it.</summary>
    public sealed class SetFeature
    {
        public readonly string Key;
        public readonly string Title;
        public readonly string Body;
        public SetFeature(string key, string title, string body) { Key = key; Title = title; Body = body; }
    }

    /// <summary>
    /// "New on set": the first time a level has cardboard, unlit tiles, curtains, film tape, lost props, colour gels,
    /// sandbags or the popcorn machine, a card introduces it before play. Each is introduced once; at most one card per level (the first new one).
    /// </summary>
    public static class NewOnSet
    {
        public static readonly SetFeature Cardboard = new SetFeature("cardboard", "Cardboard flats", "Match next to them to knock them down, one layer a time.");
        public static readonly SetFeature Dark = new SetFeature("dark", "Unlit stage", "Clear pieces on the dark tiles to light the stage.");
        public static readonly SetFeature Curtain = new SetFeature("curtain", "Curtains", "The piece behind can't move. Match next to it to open the curtain.");
        public static readonly SetFeature Tape = new SetFeature("tape", "Film tape", "Taped pieces stay put. Match them where they are to cut the tape.");
        public static readonly SetFeature Props = new SetFeature("props", "Lost props", "Bring the film cans down to the bottom of the board.");
        public static readonly SetFeature Machine = new SetFeature("machine", "Popcorn machine", "Tap it, then tap a tile to heat everything around it.");

        public static readonly IReadOnlyList<SetFeature> All = new[] { Cardboard, Dark, Curtain, Tape, Props, Machine };

        /// <summary>The features a level has, in the order above.</summary>
        public static List<SetFeature> In(LevelData level, int machines)
        {
            var found = new HashSet<SetFeature>();
            var board = BoardText.Parse(level.Layout);
            foreach (var p in board.AllPositions())
            {
                var cell = board[p];
                if (cell.Cardboard > 0) found.Add(Cardboard);
                if (cell.Dark) found.Add(Dark);
                if (cell.Curtain) found.Add(Curtain);
                if (cell.Tape > 0) found.Add(Tape);
                if (cell.Piece != null && cell.Piece.IsProp) found.Add(Props);
            }
            if (machines > 0) found.Add(Machine);
            var ordered = new List<SetFeature>();
            foreach (var f in All) if (found.Contains(f)) ordered.Add(f);
            return ordered;
        }

        /// <summary>The first feature of the level the player has not been introduced to, or null. No machine card while the power bar is off.</summary>
        public static SetFeature FirstUnseen(LevelAsset level)
        {
            foreach (var f in In(level.ToLevelData(), GameController.PowersOn ? level.machines : 0))
                if (!Tutorial.Seen(f.Key)) return f;
            return null;
        }

        /// <summary>The icon the card shows for a feature.</summary>
        public static Sprite Icon(SetFeature f)
        {
            if (f == Cardboard) return PlaceholderArt.Cardboard(2);
            if (f == Dark) return PlaceholderArt.DarkOverlay();
            if (f == Curtain) return PlaceholderArt.Curtain();
            if (f == Tape) return PlaceholderArt.Tape(2);
            if (f == Props) return PlaceholderArt.Prop();
            return PlaceholderArt.MachineIcon();
        }
    }
}
