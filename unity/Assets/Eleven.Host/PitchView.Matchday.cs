using System.Collections.Generic;
using Eleven.Presentation;
using Eleven.Simulation;
using UnityEngine;
using Pose = Eleven.Presentation.Pose;

namespace Eleven.Host
{
    internal sealed partial class PitchView
    {
        private GameObject _ground;
        private Sprite _football, _ballPointer;
        private bool _clubs;
        private readonly TeamSheet[] _sheets = { new TeamSheet(), new TeamSheet(), new TeamSheet(), new TeamSheet() };

        // One reusable texture per team/keeper, not one allocation per player or per match.
        private sealed class TeamSheet
        {
            private Texture2D _atlas;
            private Strip _strip;
            public Sprite Pointer { get; private set; }
            private const int Size = MatchArt.Size, Looks = 3;
            private readonly Sprite[,,] _frames = new Sprite[ActionSprites.All.Length, 8, Looks];

            public void Wear(Strip strip)
            {
                bool create = _atlas == null;
                if (!create && strip.Equals(_strip)) return;
                _strip = strip;
                if (Pointer != null)
                {
                    Object.Destroy(Pointer.texture);
                    Object.Destroy(Pointer);
                }
                Pointer = Tile("Team cue", Size, Size, MatchArt.Pointer(strip));
                if (create) _atlas = PixelTexture("Players", Size * 8, Size * ActionSprites.All.Length * Looks);
                var pixels = new Color32[_atlas.width * _atlas.height];
                foreach (Pose pose in ActionSprites.All)
                for (int d = 0; d < 8; d++)
                for (int look = 0; look < Looks; look++)
                {
                    int x = d * Size, y = ((int)pose * Looks + look) * Size;
                    Rgba[] frame = MatchArt.Player(pose, d, strip, look);
                    for (int i = 0; i < frame.Length; i++)
                    {
                        Rgba c = frame[i];
                        pixels[(y + i / Size) * _atlas.width + x + i % Size] = new Color32(c.R, c.G, c.B, c.A);
                    }
                    if (create) _frames[(int)pose, d, look] = Sprite.Create(_atlas, new Rect(x, y, Size, Size),
                        new Vector2(0.5f, 0.4f), Size, 0, SpriteMeshType.FullRect);
                }
                _atlas.SetPixels32(pixels);
                _atlas.Apply(false, false);
            }

            public Sprite Frame(Drawn player, int up) =>
                _frames[(int)player.Pose, ((int)ActionSprites.Facing(player.Facing) / 45 + up * 2 + 8) % 8, player.Look];
        }

        public static Texture2D PixelTexture(string name, int width, int height, Rgba[] art = null)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
            };
            if (art != null)
            {
                var pixels = new Color32[art.Length];
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = new Color32(art[i].R, art[i].G, art[i].B, art[i].A);
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
            }
            return texture;
        }

        private static Sprite Tile(string name, int width, int height, Rgba[] art) =>
            Sprite.Create(PixelTexture(name, width, height, art), new Rect(0, 0, width, height),
                new Vector2(0.5f, 0.5f), width, 0, SpriteMeshType.FullRect);

        private TeamSheet Team(Color kit) =>
            _sheets[kit == HostPalette.Player ? 0 : kit == HostPalette.Opponent ? 1 : kit == HostPalette.Keeper ? 2 : 3];

        public void ClubMatch(bool shown, Strip home = default, Strip away = default, bool watching = false)
        {
            _clubs = shown;
            _followPlayer = shown && !watching;
            if (shown && _ground == null) Ground();
            if (_ground != null) _ground.SetActive(shown);
            SpriteRenderer ball = _ball.GetComponent<SpriteRenderer>();
            ball.sprite = shown ? _football : _discSprite;
            ball.color = shown ? Color.white : HostPalette.Ball;
            if (!shown) return;
            _sheets[0].Wear(home);
            _sheets[1].Wear(away);
            _sheets[2].Wear(new Strip(Domain.Keeper, Kit.Navy));
            _sheets[3].Wear(new Strip(Domain.OpponentKeeper, Kit.Black, true));
        }

        private void Ground()
        {
            _ballPointer = Tile("Ball direction", MatchArt.Size, MatchArt.Size, MatchArt.BallPointer());
            _football = Tile("Match ball", 12, 12, MatchArt.Football());
            _ground = new GameObject("Matchday");
            Transform root = _ground.transform;
            root.SetParent(_root, false);
            float end = (float)_config.GoalLineX;
            float radius = (float)Simulator.RestartDistance;
            float penalty = (float)Simulator.PenaltyAreaDepth;
            float spot = end - (float)Simulator.PenaltyMark;
            float arc = Mathf.Acos((spot - (end - penalty)) / radius);
            Sprite crowd = Tile("Terrace", MatchArt.StandWidth, MatchArt.StandHeight, MatchArt.Terrace());
            Sprite net = Tile("Goal net", 120, 40, MatchArt.Net());
            var v = new List<Vector3>();
            var t = new List<int>();
            Arc(0, radius, 0, Mathf.PI * 2, 96);
            Mark(0);
            foreach (int side in new[] { -1, 1 })
            {
                Box(side, penalty, (float)Simulator.PenaltyAreaHalfWidth);
                Box(side, (float)Simulator.GoalArea, (float)(_config.GoalWidth / 2 + Simulator.GoalArea));
                Mark(side * spot);
                float mid = side == 1 ? Mathf.PI : 0;
                Arc(side * spot, radius, mid - arc, mid + arc, 32);
                Place(net, "Mesh", side * ((float)_config.FrameAxisX + 1.24f), 0, -90 * side, 2 * (float)_config.PostAxisY, 2.48f);
                for (int i = -3; i <= 3; i++)
                    Place(crowd, "End", side * (end + 6.8f), i * 12f, -90 * side, 12, 4.4f);
                for (int i = -4; i <= 4; i++)
                    Place(crowd, "Stand", i * (2 * end / 9), side * (PitchHalfWidth + 5.2f), side == 1 ? 0 : 180, 2 * end / 9, 4.4f);
            }

            var mesh = new Mesh { name = "Chalk" };
            mesh.SetVertices(v);
            var colours = new Color32[v.Count];
            for (int i = 0; i < colours.Length; i++) colours[i] = HostPalette.PitchLine;
            mesh.colors32 = colours;
            mesh.SetTriangles(t, 0);
            _ground.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = _ground.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = SpriteMaterial();
            renderer.sortingOrder = 1;

            void Place(Sprite tile, string title, float x, float y, int angle, float w, float h)
            {
                Transform part = Shape(root, tile, title, Color.white, 1, 1);
                part.localPosition = new Vector3(x, y, 0);
                part.localScale = new Vector3(w, h * tile.rect.width / tile.rect.height, 1);
                part.localRotation = Quaternion.Euler(0, 0, angle);
            }

            void Box(int side, float depth, float width)
            {
                float front = side * (end - depth);
                float half = LineWidth / 2;
                Quad(v, t, front - half, front + half, -width, width, end, PitchHalfWidth);
                foreach (float y in new[] { width, -width })
                    Quad(v, t, Mathf.Min(front, side * end), Mathf.Max(front, side * end), y - half, y + half, end, PitchHalfWidth);
            }

            void Mark(float x) => Quad(v, t, x - 0.17f, x + 0.17f, -0.17f, 0.17f, end, PitchHalfWidth);

            void Arc(float cx, float r, float start, float stop, int n)
            {
                for (int i = 0; i <= n; i++)
                {
                    float a = Mathf.Lerp(start, stop, (float)i / n);
                    Vector3 centre = new Vector3(cx, 0, 0);
                    Vector3 normal = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                    int k = v.Count;
                    v.Add(centre + normal * (r - LineWidth / 2));
                    v.Add(centre + normal * (r + LineWidth / 2));
                    if (i == 0) continue;
                    t.Add(k - 2); t.Add(k); t.Add(k - 1);
                    t.Add(k - 1); t.Add(k); t.Add(k + 1);
                }
            }
        }
    }
}
