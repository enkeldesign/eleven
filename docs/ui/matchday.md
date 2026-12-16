# Club match presentation (#222)

Open ELEVEN at the plain address. Quick match and both career roles share a
match view. Practice retains the instrumentation, disc comparison and #101
reference sheet, including test matches started there.

The match view uses the same world, team order, player IDs, action poses,
match states and ACTION surface as the game. The manager's club occupies
simulation side one even for an away fixture. The second side wears a band
and takes a change shirt below 1.8:1 shirt-to-shirt contrast. Both teams
have bright trim. Player info shows a signature skill out of 20 from the
attributes used in play and energy as 100% minus current fatigue. Names
follow simulation IDs, including the bench. Goal credit uses LastPlayedBy,
as MatchRecorder does. A different club from the credited side indicates
an own goal. No rating is disclosed for a rival.

## Working defaults

- Try `?home=1&clubView=10` or `?home=1&clubView=16`. Start at 11 metres
  half-extent on the short axis when playing. Pan at fixed scale and keep
  the selected player in frame. A yellow arrow points to the ball
  when it leaves the clear playing area. Watched games retain the wider adaptive camera.
- Held steering continues through player changes. Release to stop steering.
  The departing player's action and aftertouch end on the switch. Close
  down the ball for an automatic standing tackle. FLICK SLIDE marks the
  window for a directional slide. Tap remains a quick pass.
- The [SWOS manual](https://www.abandonwaredos.com/docawd.php?idg=3299&sf=sensibleworldofsoccermanual.txt&sg=Sensible+World+of+Soccer+96%2F97&st=manual)
  informed the link between squad and on-field strengths.
  [SSC ’22](https://apps.apple.com/us/app/ssc-22-super-soccer-champs/id1451802899)
  informed visible sprint feedback and the separation between touch controls and play.
  These choices await feel review.

## Art inventory

All new art is original to ELEVEN. MatchArt.cs constructs the 24 px
footballers, shadows and strips. GroundArt.cs holds the lettering, stadium
panorama, terrace with boards, net and ball. PitchView.Matchday.cs places
the tiles and builds chalk geometry from match dimensions. No imported
game artwork, fonts or recordings. Four reusable atlases, eight headings,
three appearances, twelve actions each. No animation clock or changes to
the simulation. Goal replay transport is separate work in #119.

## Short screens and the touchline

A teammate outside the view has a solid pointer in his kit. A rival's has
a forked tail. Both get a chalk edge. Short landscape at enlarged type
separates the two commands and moves player detail into Pause. Page Up
and Page Down scroll the dashboard or Quick match help from the keyboard.

When watching as manager, the CPU still plays every footballer. Switch
and thumb controls are absent. An explicit substitution or plan (#223)
rides with the same team controller that carries the CPU manager's choice.
The instruction replaces only the requested duty before command recording.
