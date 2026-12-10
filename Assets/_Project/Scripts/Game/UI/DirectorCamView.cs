using Match3.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Match3.Game
{
    public enum DirectorMood { Idle, Happy, Worried, Cheer, Sad, Pleased, Excited, Impatient, Encourage }

    /// <summary>
    /// The director watching the take on a monitor at the top of the board: a stage arch whose window shows him on video
    /// (<see cref="DirectorFootage"/>), nothing else. He watches the board, neutral; what he does is decided by the cut
    /// (<see cref="DirectorCut"/>, his reactions) over his lasting state (<see cref="DirectorBrain"/>), and the footage plays
    /// it. Hidden when the clips are missing.
    /// </summary>
    public sealed class DirectorCamView : MonoBehaviour
    {
        public Image frame;
        public Image lens;               // the window he is seen through (masked, the arch's shape)
        /// <summary>The clips' 512 px square inside the window (masked: his shoulders run out of it).</summary>
        public RectTransform stage;
        /// <summary>The same square outside the mask: the part above his neck is drawn again here, over the rim.</summary>
        public RectTransform overRim;
        /// <summary>The warm stage light behind him in the monitor's window.</summary>
        public static readonly Color StageLight = new Color(0.886f, 0.643f, 0.251f);

        /// <summary>The face the cut and his state show (the footage plays it as clips).</summary>
        public DirectorMood Mood { get; private set; } = DirectorMood.Idle;

        private readonly DirectorBrain brain = new DirectorBrain();
        private int mostMoves;
        private DirectorFootage footage;
        private DirectorMood lastState = DirectorMood.Idle;

        public DirectorBrain Brain => brain;
        public DirectorFootage Footage => footage;

        /// <summary>The clock he runs on (the cut's): real time unless a test drives it, so a slow machine cannot make him
        /// impatient in the middle of a test.</summary>
        public static System.Func<float> Clock
        {
            get => DirectorCut.Clock;
            set => DirectorCut.Clock = value;
        }
        public static float RealClock() => DirectorCut.RealClock();

        /// <summary>Looking up at the player (a reaction or a lasting state) instead of at the board.</summary>
        public bool AtPlayer { get; private set; }

        public bool HasArt => DirectorFootage.Available;

        public void Show()
        {
            gameObject.SetActive(HasArt);
            Mood = DirectorMood.Idle;
            brain.Start(Clock());
            lastState = DirectorMood.Idle;
            mostMoves = 0;
            AtPlayer = false;
            if (gameObject.activeSelf) footage = DirectorFootage.Attach(this);
        }

        /// <summary>A move was made: he looks where (what it earned goes to the cut, from GameController).</summary>
        public void Saw(MoveResult result, Match3Game game)
        {
            if (result == null || game == null) return;
            Vector2? at = null;
            foreach (var e in result.Events)
            {
                switch (e)
                {
                    case Swapped s: at = at ?? new Vector2((s.A.X + s.B.X) * 0.5f, (s.A.Y + s.B.Y) * 0.5f); break;
                    case MachineFired m: at = at ?? new Vector2(m.Target.X, m.Target.Y); break;
                    case BoosterUsed b: at = at ?? new Vector2(b.At.X, b.At.Y); break;
                    case SpecialActivated a: at = at ?? new Vector2(a.At.X, a.At.Y); break;
                }
            }
            var w = Mathf.Max(1, game.Board.Width - 1);
            var h = Mathf.Max(1, game.Board.Height - 1);
            var p = at ?? new Vector2(w * 0.5f, h * 0.5f);
            brain.Moved(Clock(), p.x / w * 2f - 1f, p.y / h * 2f - 1f);
            Think();
        }

        /// <summary>The level after a move (or more moves bought): his lasting state follows the goals and the moves left.</summary>
        public void Follow(Match3Game game)
        {
            if (game == null) return;
            mostMoves = Mathf.Max(mostMoves, game.MovesLeft);
            brain.Follow(Clock(), DirectorBrain.Progress(game), game.MovesLeft, mostMoves, game.State);
            Think();
        }

        /// <summary>The face shown: the cut's reaction while one shows, else his lasting state. Entering worry or impatience
        /// is told to the cut once, for its clip.</summary>
        private void Think()
        {
            var now = Clock();
            brain.Tick(now);
            var cut = DirectorCut.Main;
            if (brain.Mood != lastState)
            {
                if (brain.Mood == DirectorMood.Worried) cut.Raise(DirectorEvent.Worried, now);
                else if (brain.Mood == DirectorMood.Impatient) cut.Raise(DirectorEvent.Impatient, now);
                lastState = brain.Mood;
            }
            Mood = cut.Face(now) ?? brain.Mood;
            AtPlayer = cut.AtPlayer(now) || brain.AtPlayer;
        }

        private void Update() => Think(); // the brain's holds run out on the clock
    }
}
