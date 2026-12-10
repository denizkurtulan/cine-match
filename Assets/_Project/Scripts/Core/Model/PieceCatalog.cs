namespace Match3.Core
{
    /// <summary>Theme names in one place, so the theme can change without touching rules.</summary>
    public static class PieceCatalog
    {
        public const string TapeName = "Film tape";
        public const string PropName = "Lost prop";

        public static string DisplayName(PieceColor c)
        {
            switch (c)
            {
                case PieceColor.Red: return "Popcorn";
                case PieceColor.Yellow: return "Cola";
                case PieceColor.Blue: return "Crew cap";
                case PieceColor.Green: return "Ticket";
                default: return "Jewel";
            }
        }

        public static string DisplayName(SpecialKind k)
        {
            switch (k)
            {
                case SpecialKind.Spotlight: return "Spotlight";
                case SpecialKind.Drone: return "Stunt pigeon";
                case SpecialKind.Pyro: return "Pyro";
                case SpecialKind.Clapper: return "Clapper";
                default: return "";
            }
        }
    }
}
