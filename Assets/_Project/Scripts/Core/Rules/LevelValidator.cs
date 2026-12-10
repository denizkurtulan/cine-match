using System;
using System.Collections.Generic;
using System.Linq;

namespace Match3.Core
{
    /// <summary>Checks a level before it is played or saved. An empty list means valid. Messages are Turkish (editor UI).</summary>
    public static class LevelValidator
    {
        public static IReadOnlyList<string> Validate(LevelData level)
        {
            var errors = new List<string>();
            if (level.Width < 1 || level.Width > 9 || level.Height < 1 || level.Height > 11)
                errors.Add("Tahta en fazla 9×11 olabilir.");

            Board board = null;
            try
            {
                board = BoardText.Parse(level.Layout);
            }
            catch (FormatException e)
            {
                errors.Add("Düzen okunamadı: " + e.Message);
            }
            if (board != null && (board.Width != level.Width || board.Height != level.Height))
                errors.Add("Düzen boyutu tanımla uyuşmuyor.");
            if (board != null && (board.Width > 9 || board.Height > 11) && !errors.Contains("Tahta en fazla 9×11 olabilir."))
                errors.Add("Tahta en fazla 9×11 olabilir.");

            if (level.ColorCount < 4 || level.ColorCount > 5) errors.Add("Renk sayısı 4 ile 5 arasında olmalı.");
            if (level.Moves < 1) errors.Add("Hamle sayısı en az 1 olmalı.");
            var goals = level.Goals ?? Array.Empty<Goal>();
            if (goals.Count < 1 || goals.Count > 3) errors.Add("1 ile 3 arasında hedef olmalı.");

            foreach (var goal in goals)
            {
                if (goal.Type != GoalType.LightAllDark && goal.Target < 1) errors.Add("Hedef sayısı en az 1 olmalı.");
                if (goal.Type == GoalType.CollectColor && (int)goal.Color >= level.ColorCount)
                    errors.Add("Hedef rengi seviyenin renkleri arasında değil.");
                if (board == null) continue;
                if (goal.Type == GoalType.ClearCardboard && goal.Target > board.AllPositions().Count(p => board[p].Cardboard > 0))
                    errors.Add("Karton hedefi tahtadaki karton sayısından fazla.");
                if (goal.Type == GoalType.ClearGels && goal.Target > board.AllPositions().Count(p => board[p].Gel != null))
                    errors.Add("Jel hedefi tahtadaki jel sayısından fazla.");
                if (goal.Type == GoalType.ClearSandbags && goal.Target > board.AllPositions().Count(p => board[p].Sandbag))
                    errors.Add("Kum torbası hedefi tahtadaki kum torbası sayısından fazla.");
                if (goal.Type == GoalType.OpenCurtains && goal.Target > board.AllPositions().Count(p => board[p].Curtain))
                    errors.Add("Perde hedefi tahtadaki perde sayısından fazla.");
                if (goal.Type == GoalType.CutTape && goal.Target > board.AllPositions().Sum(p => board[p].Tape))
                    errors.Add("Film bandı hedefi tahtadaki bant katmanı sayısından fazla.");
                if (goal.Type == GoalType.DropProps && !board.AllPositions().Any(p => board[p].Piece != null && board[p].Piece.IsProp))
                    errors.Add("Kayıp eşya hedefi var ama tahtada kayıp eşya yok.");
                if (goal.Type == GoalType.LightAllDark && !board.AllPositions().Any(p => board[p].Dark))
                    errors.Add("Karanlık sahne hedefi var ama karanlık kare yok.");
            }

            if (board != null && board.AllPositions().Any(p => board[p].Gel != null && (int)board[p].Gel.Value >= level.ColorCount))
                errors.Add("Jel rengi seviyenin renkleri arasında değil.");
            if (board != null && board.AllPositions().Any(p => board[p].Tape > 0 && board[p].Curtain))
                errors.Add("Film bandı ile perde aynı karede olamaz.");
            if (board != null && MatchFinder.Find(board).Count > 0) errors.Add("Sabit taşlar arasında hazır eşleşme var.");

            if (errors.Count == 0)
            {
                try
                {
                    BoardGenerator.Create(level, new SeededRandom(level.Seed));
                }
                catch (InvalidOperationException)
                {
                    errors.Add("Bu düzenle oynanabilir tahta üretilemiyor.");
                }
            }
            return errors;
        }
    }
}
