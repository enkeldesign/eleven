using System.Linq;
using Xunit;

namespace Eleven.Presentation.Tests
{
    public class MatchdayTests
    {
        [Fact]
        public void Ball_direction_has_a_shaft_and_tip_distinct_from_team_triangles()
        {
            var arrow = MatchArt.BallPointer();
            int size = MatchArt.Size;
            Assert.Equal(size * size, arrow.Length);
            Assert.Contains(Domain.Ball, arrow);
            Assert.True(arrow[11 * size + 22].A > 0);
            Assert.True(arrow[11 * size + 2].A > 0);
            Assert.Equal(0, arrow[4 * size + 2].A);
            Assert.True(arrow[4 * size + 12].A > 0);
        }

        [Fact]
        public void Every_pair_has_separate_shirts_and_a_non_colour_cue()
        {
            foreach (var a in Kit.All)
            foreach (var b in Kit.All)
            {
                var home = new Strip(a.Colour, Kit.White);
                var away = Strip.Change(home, b.Colour, Kit.Black);
                Assert.Equal(a.Colour, home.Shirt);
                Assert.True(Rgba.Contrast(home.Shirt, away.Shirt) >= 1.8);
                Assert.False(home.Hooped);
                Assert.True(away.Hooped);
                foreach (var strip in new[] { home, away })
                    foreach (var grass in new[] { Domain.Pitch, Domain.PitchMown })
                        Assert.True(Rgba.Contrast(strip.Trim, grass) >= 3);
            }
        }

        [Fact]
        public void Defenders_and_team_mates_have_different_edge_shapes_even_in_monochrome()
        {
            var a = MatchArt.Pointer(new Strip(Kit.Navy, Kit.Red));
            var b = MatchArt.Pointer(new Strip(Kit.Navy, Kit.Red, true));
            Assert.Contains(Kit.White, a);
            Assert.Contains(Kit.White, b);
            Assert.Contains(Kit.Navy, b);
            Assert.True(a.Zip(b, (x, y) => x.A != y.A).Count(d => d) >= 24);
        }

        [Fact]
        public void Players_keep_their_kit_and_look_where_they_are_going()
        {
            var strip = new Strip(Kit.Blue, Kit.Orange);
            foreach (Pose p in ActionSprites.All)
            {
                var frames = Enumerable.Range(0, 8).Select(d => MatchArt.Player(p, d, strip)).ToArray();
                foreach (Rgba[] frame in frames)
                {
                    Assert.Equal(MatchArt.Size * MatchArt.Size, frame.Length);
                    Assert.Contains(strip.Shirt, frame);
                    Assert.Contains(strip.Shorts, frame);
                    Assert.Contains(strip.Trim, frame);
                    Assert.Contains(ActionSprites.Outline, frame);
                    Assert.Contains(Domain.BallShadow, frame);
                }
                Assert.False(frames[0].SequenceEqual(frames[4]));
                Assert.False(frames[2].SequenceEqual(frames[6]));
            }
        }
    }
}
