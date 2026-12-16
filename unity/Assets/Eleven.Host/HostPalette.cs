using Eleven.Presentation;
using UnityEngine;

namespace Eleven.Host
{
    /// <summary>
    /// Semantic colour tokens for the spike host. Everything the host draws takes its colour
    /// from here; nothing else hard-codes a colour.
    /// </summary>
    internal static class HostPalette
    {
        public static readonly Color Pitch = new Color32(0x2E, 0x6B, 0x3A, 0xFF);
        // The pitch's mown shade (#58), straight from the domain tokens.
        public static readonly Color PitchMown = Domain.PitchMown.ToColor();
        public static readonly Color PitchLine = new Color32(0xF2, 0xF2, 0xF2, 0xFF);
        public static readonly Color Ball = new Color32(0xF7, 0xE2, 0x6B, 0xFF);
        public static readonly Color BallShadow = new Color(0f, 0f, 0f, 0.35f);
        // The player. Light green, 3.4:1 against the pitch (WCAG 1.4.11 asks 3:1 for graphics).
        public static readonly Color Player = new Color32(0x99, 0xCC, 0x44, 0xFF);
        // The keeper (#69), straight from the domain tokens: sky blue, 3.8:1 against the pitch.
        public static readonly Color Keeper = Domain.Keeper.ToColor();
        // The match's opponents (#87), from the domain tokens: a salmon outfielder and an orchid keeper.
        public static readonly Color Opponent = Domain.Opponent.ToColor();
        public static readonly Color OpponentKeeper = Domain.OpponentKeeper.ToColor();
        // The controlled footballer's marker in a 2v2 match (#95): a halo of the pitch lines' white under him.
        public static readonly Color Marker = Domain.PitchLine.ToColor();
        // Who SWITCH would take (#136): the same white, faint, so it never reads as the controlled one.
        public static readonly Color NextMarker = new Color(Marker.r, Marker.g, Marker.b, 0.35f);
        // A standing challenge in reach (#135): the controlled footballer's challengeRange, in the ball's yellow, faint.
        public static readonly Color ChallengeReach = new Color(Ball.r, Ball.g, Ball.b, 0.3f);
        // The match controls (#28's): the ACTION label and the discs. The UI around the match takes
        // its colours from the visual system's roles (#48, #53).
        public static readonly Color Pad = Theme.Dark[Role.SurfacePage].WithAlpha(0.7).ToColor();
        public static readonly Color KickPad = Theme.Dark[Role.ActionPrimary].ToColor();
        public static readonly Color Charging = Theme.Dark[Role.Selection].ToColor();
        public static readonly Color HudText = Color.white;
        public static readonly Color ControlIdle = new Color(1f, 1f, 1f, 0.35f);
        public static readonly Color ControlActive = new Color(1f, 1f, 1f, 0.7f);
        public static readonly Color ControlOutline = new Color(0f, 0f, 0f, 0.7f);
    }
}
