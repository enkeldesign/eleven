namespace Eleven.Presentation
{
    /// <summary>
    /// ELEVEN's primitive palette (#48): matchday, pitch, programme and floodlights. It is a design
    /// hypothesis for Erik's device review, not an approved brand palette. Components never read
    /// these directly; they read <see cref="Role"/>s through a <see cref="Theme"/>.
    /// </summary>
    public static class Primitives
    {
        /// <summary>Cool match-programme and touchline neutral.</summary>
        public static readonly Rgba Chalk50 = Rgba.Hex("#F4F5EE");

        /// <summary>Raised light surface.</summary>
        public static readonly Rgba Paper0 = Rgba.Hex("#FCFDF8");

        /// <summary>Near-black with a cool navy cast.</summary>
        public static readonly Rgba Ink900 = Rgba.Hex("#11151C");

        /// <summary>Muted essential text, about 4.5:1 against Chalk.</summary>
        public static readonly Rgba Slate500 = Rgba.Hex("#68707C");

        /// <summary>Primary action: kit and floodlight blue.</summary>
        public static readonly Rgba Royal300 = Rgba.Hex("#6C83FF");

        /// <summary>Selection and football accent, not the pitch itself.</summary>
        public static readonly Rgba Grass300 = Rgba.Hex("#B3DB6B");

        /// <summary>Supporting and sheet-opening action.</summary>
        public static readonly Rgba Violet200 = Rgba.Hex("#C6A8FF");

        /// <summary>Information.</summary>
        public static readonly Rgba Sky300 = Rgba.Hex("#77C7D8");

        /// <summary>Warning and attention.</summary>
        public static readonly Rgba Gold300 = Rgba.Hex("#F0C95A");

        /// <summary>Success.</summary>
        public static readonly Rgba Green400 = Rgba.Hex("#69C57A");

        /// <summary>Danger and destructive actions.</summary>
        public static readonly Rgba Red400 = Rgba.Hex("#DF5C6C");

        /// <summary>Dark context: the page, a cool navy-black.</summary>
        public static readonly Rgba Night900 = Rgba.Hex("#141922");

        /// <summary>Dark context: raised surfaces.</summary>
        public static readonly Rgba Night800 = Rgba.Hex("#1D2430");

        /// <summary>Dark context: muted essential text. An Opus starting value, for review with the rest.</summary>
        public static readonly Rgba Slate300 = Rgba.Hex("#9AA3B0");

        // Buttons (Erik, 2026-11-02): darker and desaturated, white text at 5:1 or better.
        public static readonly Rgba Royal700 = Rgba.Hex("#4E60A8");
        public static readonly Rgba Violet700 = Rgba.Hex("#6E5596");
        public static readonly Rgba Sky700 = Rgba.Hex("#2F6B7C");
        public static readonly Rgba Grass700 = Rgba.Hex("#4D6B2E");
        public static readonly Rgba Slate700 = Rgba.Hex("#3A4250");
        public static readonly Rgba Red700 = Rgba.Hex("#A23B4B");

        /// <summary>Every primitive with its name, for tests and the specimen.</summary>
        public static readonly (string Name, Rgba Colour)[] All =
        {
            ("chalk-50", Chalk50), ("paper-0", Paper0), ("ink-900", Ink900), ("slate-500", Slate500),
            ("royal-300", Royal300), ("grass-300", Grass300), ("violet-200", Violet200), ("sky-300", Sky300),
            ("gold-300", Gold300), ("green-400", Green400), ("red-400", Red400),
            ("night-900", Night900), ("night-800", Night800), ("slate-300", Slate300),
            ("royal-700", Royal700), ("violet-700", Violet700), ("sky-700", Sky700),
            ("grass-700", Grass700), ("slate-700", Slate700), ("red-700", Red700),
        };
    }

    /// <summary>
    /// The football domain's own colours: the pitch, its lines, the ball and the players. They are
    /// kept apart from generic UI roles. A component never takes its colour from here, and a theme
    /// never redefines these.
    /// </summary>
    public static class Domain
    {
        public static readonly Rgba Pitch = Rgba.Hex("#2E6B3A");

        /// <summary>
        /// The pitch's second, mown shade (#58): with <see cref="Pitch"/> it draws the mown pattern
        /// that makes movement readable under a following camera. 1.23:1 against the pitch, quiet
        /// enough never to compete with the play, which reads at 3:1 or more on both shades.
        /// </summary>
        public static readonly Rgba PitchMown = Rgba.Hex("#275C32");
        public static readonly Rgba PitchLine = Rgba.Hex("#F2F2F2");
        public static readonly Rgba Ball = Rgba.Hex("#F7E26B");
        public static readonly Rgba BallShadow = Rgba.Hex("#00000059");

        /// <summary>The controlled player, 3.4:1 against the pitch (WCAG 1.4.11 asks 3:1 for graphics).</summary>
        public static readonly Rgba Player = Rgba.Hex("#99CC44");

        /// <summary>
        /// The keeper (#69), sky blue: 3.8:1 against the pitch and 4.7:1 against its mown shade. Its hue
        /// sits on the blue–yellow axis, so it stays apart from the green player and the yellow ball
        /// for red–green colour blindness too; his place in goal tells him apart as well.
        /// </summary>
        public static readonly Rgba Keeper = Rgba.Hex("#7FD3F7");

        /// <summary>
        /// The match's opponents (#87): a salmon outfielder and an orchid keeper, each 3:1 or more
        /// against both grass shades, and far in hue from the player's green, the keeper's blue and
        /// the ball's yellow.
        /// </summary>
        public static readonly Rgba Opponent = Rgba.Hex("#FF9988");

        public static readonly Rgba OpponentKeeper = Rgba.Hex("#F0A0F0");

        // Match programme and player sprites (#222).
        public static readonly Rgba StadiumDusk = Rgba.Hex("#363665");
        public static readonly Rgba StadiumGlow = Rgba.Hex("#BD557D");
        public static readonly Rgba StadiumSunset = Rgba.Hex("#FF9871");
        public static readonly Rgba CoverTurfDark = Rgba.Hex("#12815B");
        public static readonly Rgba CoverTurfLight = Rgba.Hex("#27A667");
        public static readonly Rgba SkinCopper = Rgba.Hex("#AA583C");
        public static readonly Rgba SkinSun = Rgba.Hex("#FFD098");

        public static readonly (string Name, Rgba Colour)[] All =
        {
            ("Pitch", Pitch), ("PitchMown", PitchMown), ("PitchLine", PitchLine), ("Ball", Ball), ("BallShadow", BallShadow), ("Player", Player), ("Keeper", Keeper),
            ("Opponent", Opponent), ("OpponentKeeper", OpponentKeeper),
            ("StadiumDusk", StadiumDusk),
            ("StadiumGlow", StadiumGlow),
            ("StadiumSunset", StadiumSunset),
            ("CoverTurfDark", CoverTurfDark),
            ("CoverTurfLight", CoverTurfLight),
            ("SkinCopper", SkinCopper),
            ("SkinSun", SkinSun),
        };
    }

    /// <summary>
    /// The kit tier (#157): the colours clubs wear, one a career kit token (<c>Eleven.Career.KitColour</c>),
    /// by its name. The world stores the token; the design system holds the colour, so a kit
    /// follows the palette. Like the domain tier, components never take their colour from here.
    /// </summary>
    public static class Kit
    {
        public static readonly Rgba Red = Rgba.Hex("#C8323C");
        public static readonly Rgba Blue = Rgba.Hex("#2F55C8");
        public static readonly Rgba White = Rgba.Hex("#F4F5EE");
        public static readonly Rgba Black = Rgba.Hex("#1A1D22");
        public static readonly Rgba Yellow = Rgba.Hex("#F2CC3A");
        public static readonly Rgba Green = Rgba.Hex("#2E8C4A");
        public static readonly Rgba SkyBlue = Rgba.Hex("#7CC3E8");
        public static readonly Rgba Orange = Rgba.Hex("#EE8A2C");
        public static readonly Rgba Purple = Rgba.Hex("#6E4AA8");
        public static readonly Rgba Maroon = Rgba.Hex("#7A1F2E");
        public static readonly Rgba Navy = Rgba.Hex("#1C2D5A");
        public static readonly Rgba Grey = Rgba.Hex("#9AA3B0");

        public static readonly (string Name, Rgba Colour)[] All =
        {
            ("Red", Red), ("Blue", Blue), ("White", White), ("Black", Black), ("Yellow", Yellow), ("Green", Green),
            ("SkyBlue", SkyBlue), ("Orange", Orange), ("Purple", Purple), ("Maroon", Maroon), ("Navy", Navy), ("Grey", Grey),
        };
    }
}
