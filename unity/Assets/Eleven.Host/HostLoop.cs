using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Eleven.Presentation;
using Eleven.Simulation;
using Eleven.Simulation.Harness;
using UnityEngine;
using UnityEngine.UIElements;
using Pose = Eleven.Presentation.Pose;

namespace Eleven.Host
{
    /// <summary>
    /// The thin Unity host. It owns the fixed-step loop, feeds the simulation owned commands from
    /// the touch adapter, and draws interpolated state. The simulation itself never sees Unity
    /// time, physics or input (INV-2).
    ///
    /// Loop: real time accumulates and is spent in whole simulation ticks; whatever is left over
    /// becomes the interpolation factor between the previous and current tick. A frame longer
    /// than <see cref="MaxFrameSeconds"/> (the tab was in the background, the app was paused or
    /// the device stalled) is dropped rather than caught up, so the simulation never advances
    /// for time nobody saw. At most <see cref="MaxStepsPerFrame"/> ticks run per frame; any
    /// backlog beyond that is dropped too.
    /// </summary>
    public sealed partial class HostLoop : MonoBehaviour
    {
        private const double MaxFrameSeconds = 0.25;
        private const int MaxStepsPerFrame = 8;
        private const int TraceEveryTicks = 60;
        private const int ReplayCheckEveryTicks = 300;

        private readonly List<Command> _commands = new List<Command>(1);
        private readonly List<SimEvent> _events = new List<SimEvent>();
        private readonly FramePacing _pacing = new FramePacing();

        // The last ten seconds, for THIS FELT WRONG (#44). It only reads the simulator.
        private readonly FeelRecorder _feel = new FeelRecorder();

        // The feel test bench's applied values (#45). The config and the practice start come from
        // them; APPLY / RETRY replaces them whole and starts a fresh run.
        private BenchCandidate _bench = BenchCandidate.Reference;

        private SimConfig _config;
        private Simulator _simulator;
        private CommandRecording _recording;
        private PitchView _view;
        private TouchAdapter _input;
        private UiRoot _ui;
        private string _uiMode = "toolkit";
        private Specimen _specimen;
        private Hud _hud;
        private int _resultLines;

        // THIS FELT WRONG's capture, taken at the press and kept once the note sheet closes (#53).
        private FeelCapture _pending;
        private Rect _saveTold;
        private bool _saveActiveTold;
        private HudLayout _layout;
        private string _buildId;
        private double _loadSeconds;
        private bool _trace;
        private bool _paused;
        private double _lastTime;
        private double _accumulator;
        // Every footballer's position at the last step, by index, to draw between steps.
        private Vector2[] _previousAll = new Vector2[0];
        private Vector2 _previousKeeper;
        private Vector3 _previousBall;
        private GUIStyle _buttonStyle;
        private Vector2Int _styledFor;
        private int _framesSinceTrace;
        private double _lastTraceTime;
        private bool _modalWasOpen;

        // How the pitch is shown (#72): the controlled team's attacked end up the screen. Practice
        // attacks the +x goal; the bench's Pitch view shows 180°, a second half's switched ends, to
        // test the half-time flip. Presentation only: no simulation state.
        private PitchOrientation _orientation = PitchOrientation.Practice;

        // What the last ACTION gesture became, shown on the disc for a moment (#28).
        private string _lastGesture = "";
        private double _lastGestureUntil;
        private readonly float[] _safeInsets = new float[4];

        private void Awake()
        {
            Application.runInBackground = false;
            _buildId = Application.version;
            string url = Application.absoluteURL ?? "";
            _trace = url.Contains("trace");
            ReadMatchOptions(url);

            _config = _bench.Config;
            _simulator = new Simulator(_config, _bench.PracticeStart());
            _recording = CommandRecording.StartFrom(_simulator);
            _feel.Start(_simulator);
            _poses.Clear();
            // The player keeps every key (WebGLInput.captureAllKeyboardInput stays at its default):
            // keyboard focus and activation are Unity's UI's (#53). A text field raises the phone's
            // keyboard.
            EnableMobileKeyboard();
            // ?pitch=stripes or ?pitch=plain: the comparators for the mown pattern (#58).
            PitchView.Mowing mowing = url.Contains("pitch=stripes") ? PitchView.Mowing.Stripes
                : url.Contains("pitch=plain") ? PitchView.Mowing.Plain : PitchView.Mowing.Crosscut;
            // ?ahead=10: the least up-field view, in metres, the camera zooms out to give (#72).
            float ahead = 0;
            int aheadAt = url.IndexOf("ahead=", StringComparison.Ordinal);
            if (aheadAt >= 0) float.TryParse(url.Substring(aheadAt + 6).Split('&')[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out ahead);
            // ?maxview=25: the widest view, in metres either side of the play area's centre (#31).
            float maxView = PitchView.MaxHalfExtent;
            int maxViewAt = url.IndexOf("maxview=", StringComparison.Ordinal);
            if (maxViewAt >= 0) float.TryParse(url.Substring(maxViewAt + 8).Split('&')[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out maxView);
            _view = new PitchView(_config, transform, mowing, Mathf.Clamp(ahead, 0, 40), Mathf.Clamp(maxView, 7, 60));
            // ?zoomOut=0.3&zoomIn=1.5&zoomHold=0.1&pan=0.25: the camera's easing (#139); 0 follows at once.
            _view.ClubView = (float)UrlNumber(url, "clubView=", 11, 7, 17.5f);
            _view.Ease.OutSeconds = UrlNumber(url, "zoomOut=", _view.Ease.OutSeconds, 0, 5);
            _view.Ease.InSeconds = UrlNumber(url, "zoomIn=", _view.Ease.InSeconds, 0, 10);
            _view.Ease.Hold = UrlNumber(url, "zoomHold=", _view.Ease.Hold, 0, 0.5);
            _view.Ease.PanSeconds = UrlNumber(url, "pan=", _view.Ease.PanSeconds, 0, 5);
            // ?switching=auto|ball|manual: how automatic switching players is (#136).
            if (url.Contains("switching=ball")) _switchMode = SwitchMode.OnTheBall;
            else if (url.Contains("switching=manual")) _switchMode = SwitchMode.Manual;
            // ?cues=15: how far outside the view, in metres, a footballer is cued at the edge; 0 for none (#102).
            int cuesAt = url.IndexOf("cues=", StringComparison.Ordinal);
            if (cuesAt >= 0 && float.TryParse(url.Substring(cuesAt + 5).Split('&')[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float cues))
            {
                _view.CueReach = Mathf.Clamp(cues, 0, 40);
            }

            // ?sprites=0: the footballers as discs, as before the action sprites (#101), for comparison.
            _view.Sprites = !url.Contains("sprites=0");
            // ?safe=47,0,34,0: safe-area insets to try, in points: top, right, bottom, left (#31).
            // A browser on a desktop has none, so this stands in for a notch and a home indicator.
            int safeAt = url.IndexOf("safe=", StringComparison.Ordinal);
            if (safeAt >= 0)
            {
                string[] parts = url.Substring(safeAt + 5).Split('&', '#')[0].Split(',');
                for (int i = 0; i < 4 && i < parts.Length; i++)
                {
                    float.TryParse(parts[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _safeInsets[i]);
                }
            }
            _input = new TouchAdapter(SpikeScenario.ControllerId, _bench.ActionSurface, _bench.Split, _bench.Fire);
            // ?controls=split or ?controls=one-fire: start on Candidate B (#76) or C (#77), before
            // the first step. A link for a device comparison, and the route to a candidate where
            // the bench's Touch tab has no room (a landscape phone, until #31).
            int controlsAt = url.IndexOf("controls=", StringComparison.Ordinal);
            ControlCandidate? asked = controlsAt >= 0 ? TouchCandidates.Named(url.Substring(controlsAt + 9).Split('&', '#')[0]) : null;
            if (asked.HasValue) _input.Switch(asked.Value);
            _view.Orient(_orientation);
            _input.Orient(_orientation);
            _input.Delivered += GestureDelivered;
            // ?noui: measurement only (#48), the frame without the UI.
            // ?textscale=1.5: enlarged text, until settings exist to choose it (#48).
            int textScaleAt = url.IndexOf("textscale=", StringComparison.Ordinal);
            if (textScaleAt >= 0 && float.TryParse(url.Substring(textScaleAt + 10).Split('&')[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float textScale))
            {
                UiRoot.TextScale = Mathf.Clamp(textScale, 0.5f, 3f);
            }

            UiRoot.ReducedMotion = PrefersReducedMotion();

            // Frame cost (#48): ?ui=empty builds the UI Toolkit panel with nothing in it.
            _uiMode = url.Contains("ui=empty") ? "empty" : "toolkit";
            if (!url.Contains("noui")) BuildUi();

            // A capture kept on an earlier visit stays exportable: SAVE CAPTURE offers the newest one.
            if (_hud != null && HasKeptCapture()) _hud.ShowSave();

            // ?specimen (or ?specimen=dark): the visual system's specimen over the match (#48).
            if (_ui != null && url.Contains("specimen")) _specimen = new Specimen(_ui, url.Contains("specimen=dark"));
            if (_trace)
            {
                _input.PressLogged += press => Log($"ELEVEN press {press}");
                _input.ReleaseLogged += release => Log($"ELEVEN release {release}");
            }
            RememberPrevious();
            UpdateLayout(force: true);
            _lastTime = Time.realtimeSinceStartupAsDouble;
            _loadSeconds = PageSeconds();

            Log(FormattableString.Invariant($"ELEVEN host ready build={_buildId} tickRate={_config.TickRate} config={_config.Hash:x16} loadMs={_loadSeconds * 1000:F0}"));
            Log(FormattableString.Invariant($"ELEVEN bench knobs={BenchCandidate.Knobs.Count} preset={ActivePreset()} config={_config.Hash:x16} start={_simulator.StateHash():x16}"));
            Log(FormattableString.Invariant($"ELEVEN pitch mowing={_view.Grass.ToString().ToLowerInvariant()} band={PitchView.MownBand}m goal={_view.Goal}"));
            Log($"ELEVEN controls candidate={_input.Name} {_input.Describe()}");

            if (url.Contains("autorun")) RunScenario();

            // ?sheet=1: the action sprites' sheet (#101), every pose in every kit, for the screenshot regression.
            if (url.Contains("sheet=1"))
            {
                _view.ShowSheet(true);
                Log(FormattableString.Invariant($"ELEVEN sprites sheet shown={_view.SheetShown} poses={ActionSprites.All.Length} size={ActionSprites.Size}"));

                // What the sheet should look like, from the generator itself: the smoke compares the
                // drawn pixels with these, so a change in the drawing (filtering, turn, colour, scale)
                // fails it. The art itself is pinned in .NET (ActionSpriteTests).
                foreach (Pose pose in ActionSprites.All)
                {
                    var rows = new string[ActionSprites.Size];
                    for (int r = 0; r < rows.Length; r++) rows[r] = ActionSprites.Row(pose, r);
                    Log($"ELEVEN sprites grid pose={(int)pose} rows={string.Join("|", rows)}");
                }

                var kits = new List<string>();
                foreach (Rgba kit in PitchView.SheetKits) kits.Add($"{kit.ToHex()}/{ActionSprites.Shorts(kit).ToHex()}");
                Log($"ELEVEN sprites colours o={ActionSprites.Outline.ToHex()} h={ActionSprites.Hair.ToHex()} f={ActionSprites.Skin.ToHex()} b={ActionSprites.Boot.ToHex()} g={ActionSprites.Glove.ToHex()} kits={string.Join(",", kits)}");
            }

            // ?mode=match: straight into a 1v1 match (#87), as from the bench's play switch;
            // ?mode=match2, a 2v2 match (#95); ?mode=match5, a 5v5 match (#103); ?mode=match11, eleven a side (#106).
            if (url.Contains("mode=match2")) StartMatch("address", 2);
            else if (url.Contains("mode=match5")) StartMatch("address", 5);
            else if (url.Contains("mode=match11")) StartMatch("address", 10);
            else if (url.Contains("mode=match")) StartMatch("address", 1);

            // The plain address, or ?home=1, opens on Home (#160); any other address as before.
            if (_home != null && QuickMatch.ShowsHome(url)) _home.Show("address");
        }

        private void OnDestroy() => _input?.Dispose();

        private void OnApplicationPause(bool paused)
        {
            _paused = paused;
            _accumulator = 0;
            _pacing.Clear();
            _lastTime = Time.realtimeSinceStartupAsDouble;
        }

        private void Update()
        {
            _framesSinceTrace++;
            UpdateLayout(force: false);

            // A sheet opening cancels a gesture in progress, so none ends as a phantom command when
            // it closes (#28).
            bool modal = _hud != null && _hud.ModalOpen;
            if (modal && !_modalWasOpen) _input.Clear();
            _modalWasOpen = modal;

            double now = Time.realtimeSinceStartupAsDouble;
            double frame = now - _lastTime;
            _lastTime = now;

            // Play waits while the note sheet is open, as it did under the browser's prompt (#44),
            // and while a match is paused (#87).
            // And while Home is open (#160): its page covers the pitch.
            bool waiting = (_hud != null && (_hud.SheetOpen || (_hud.Home != null && _hud.Home.Open))) || (_match && _matchPaused);
            if (_paused || waiting || frame > MaxFrameSeconds) _accumulator = 0;
            else
            {
                _accumulator += frame;
                _pacing.Record(now, frame);
            }

            double tick = _config.TickSeconds;
            int steps = 0;
            while (_accumulator >= tick && steps < MaxStepsPerFrame)
            {
                StepOnce();
                _accumulator -= tick;
                steps++;
            }

            if (_accumulator >= tick) _accumulator = 0;

            // A press on ACTION shapes the ball while the controlled player's kick winds up or its
            // aftertouch window is open: the simulation's window, not a second duration (#28).
            PlayerState controlled = _simulator.PeekState().Players[Controlled(_simulator.PeekState())];
            _input.ShapingOpen = controlled.WindUpTicks > 0 || controlled.AftertouchTicks > 0;

            _specimen?.Tick(_simulator.Tick);
            if (_hud != null)
            {
                _hud.Tick(_buildId, _loadSeconds, _pacing.Dropped, _pacing.CoveredSeconds);
                TellPageWhereSaveIs();
                PollCopy();
            }

            float alpha = (float)(_accumulator / tick);
            SimState state = _simulator.PeekState();
            Vector2? keeper = Keeper(state, out Vec2 at) ? Vector2.Lerp(_previousKeeper, ToVector(at), alpha) : (Vector2?)null;
            int me = Controlled(state);
            if (_match) RenderSides(state, me, alpha);
            DrawPoses(state, me);

            // Pause means stop (#139): the camera's easing holds while play is paused or waiting.
            _view.Frozen = _paused || waiting;
            _view.Render(
                Vector2.Lerp(Previous(me, state), ToVector(state.Players[me].Position), alpha),
                keeper,
                Vector3.Lerp(_previousBall, ToVector(state.Ball.Position), alpha),
                _layout);

            // The sheet's cells on screen (#101), when they move: for the smoke's comparison.
            if (_view.SheetShown > 0)
            {
                string cells = _view.SheetReport(_layout);
                if (cells != _sheetCells)
                {
                    _sheetCells = cells;
                    Log($"ELEVEN sprites cells={cells}");
                }
            }
        }

        private string _sheetCells;

        private void StepOnce()
        {
            RememberPrevious();

            // The step's cost (#106) is the whole football tick, as the CLI budget times it: the
            // keepers' and the CPU's perception and decisions, then the simulation's step.
            _stepWatch.Restart();
            _commands.Clear();
            Command human = WithPlan(WithSubstitution(WithSwitch(_input.CommandFor(_simulator.Tick))));
            // A watched career match (Codex on #178): both sides are CPU, the kick-off taker on the
            // human's controller too, so a human command would double his and both would be lost.
            if (!Watching) _commands.Add(human);

            // The keeper's brain decides his command on what he perceives (#69, INV-9), and it is
            // recorded with the player's, so a replay never runs it.
            KeeperControllers.Append(_simulator, _commands);
            AppendMatchControllers();
            if (Watching) Touchline.Direct(_simulator.PeekState(), _commands, human);
            _events.Clear();
            _recording.Record(_commands); // as passed, before the simulation applies any assistance (INV-10)
            _simulator.Step(_commands, _events);
            _stepWatch.Stop();
            if (_match) TimeStep(_stepWatch.Elapsed.TotalMilliseconds);
            _poses.Observe(_simulator.PeekState(), _events, _config);

            ObserveChallenge(_simulator.PeekState());

            // Who SWITCH would take now (#136), for the marker: read, never written back.
            _nextId = _match && _perSide > 1 && _switcher != null ? _switcher.Next(_simulator) : 0;
            _feel.Record(_simulator, _commands, _events);
            ObserveMatch();

            if (!_trace) return;

            foreach (SimEvent e in _events) Log($"ELEVEN event {e}");
            if (_simulator.Tick % TraceEveryTicks == 0)
            {
                double now = Time.realtimeSinceStartupAsDouble;
                double fps = _framesSinceTrace / Math.Max(1e-6, now - _lastTraceTime);
                _framesSinceTrace = 0;
                _lastTraceTime = now;
                SimState s = _simulator.PeekState();
                PlayerState traced = s.Players[Controlled(s)];
                Log(FormattableString.Invariant($"ELEVEN trace tick={s.Tick} player={traced.Position.X:F2},{traced.Position.Y:F2} ball={s.Ball.Position.X:F2},{s.Ball.Position.Y:F2},{s.Ball.Position.Z:F2} fps={fps:F1} hash={_simulator.StateHash():x16} view={_view.Visibility(_layout)} dropped={_pacing.Dropped} frames={_pacing.Frames} interval={_pacing.IntervalSeconds * 1000:F1} hud={_hud?.BuildSize ?? "none"} model={ModelName(_config.ControlModel)} keeper={KeeperTrace(s)} switching={NameOf(_switchMode)} next={_nextId}@{_view.NextReport(_layout)}"));
                Log($"ELEVEN view tick={s.Tick} {_view.Report(_layout)}");
            }

            if (_simulator.Tick % ReplayCheckEveryTicks == 0) CheckReplay();
        }

        /// <summary>
        /// A gesture's command went to a tick (#28): shown on the ACTION disc for a moment, with the
        /// time from the finger lifting to the command, and traced for the smoke test.
        /// </summary>
        private void GestureDelivered(ActionReport report)
        {
            double latency = (TouchAdapter.Now - report.ReleaseTime) * 1000;
            _lastGesture = report.Gesture == ActionGesture.Tap || report.Gesture == ActionGesture.Pass
                ? FormattableString.Invariant($"PASS\n{latency:F0} ms")
                : FormattableString.Invariant($"KICK {report.Strength * 100:F0}%\n{latency:F0} ms");
            _lastGestureUntil = Time.realtimeSinceStartupAsDouble + 1.2;
            if (!_trace) return;
            Log(FormattableString.Invariant(
                $"ELEVEN action gesture={report.Gesture.ToString().ToLowerInvariant()} strength={report.Strength:F3} direction={report.Direction.X:F2},{report.Direction.Y:F2} latency={latency:F1}ms tick={_simulator.Tick}"));
        }

        /// <summary>Trace mode: replays the session's recording headlessly and compares it with the live state.</summary>
        private void CheckReplay()
        {
            Simulator replay = _recording.Replay(_config);
            bool match = replay.Tick == _simulator.Tick && replay.StateHash() == _simulator.StateHash();
            Log($"ELEVEN recording from={_recording.StartTick} steps={_recording.StepCount} bytes={_recording.Encode().Length} replay={(match ? "match" : "MISMATCH")}");
        }

        private void RememberPrevious()
        {
            SimState state = _simulator.PeekState();
            if (_previousAll.Length != state.Players.Length) _previousAll = new Vector2[state.Players.Length];
            for (int i = 0; i < state.Players.Length; i++) _previousAll[i] = ToVector(state.Players[i].Position);
            _previousBall = ToVector(state.Ball.Position);
            if (Keeper(state, out Vec2 at)) _previousKeeper = ToVector(at);
        }

        // The keeper's position (#69), when practice has one.
        private static bool Keeper(SimState state, out Vec2 at)
        {
            at = Vec2.Zero;
            int keeper = ActionPoses.HomeKeeper(state);
            if (keeper < 0) return false;
            int id = state.Keepers[keeper].PlayerId;
            foreach (PlayerState p in state.Players)
            {
                if (p.Id == id) at = p.Position;
            }

            return true;
        }

        // For the smoke test: where the keeper is and his phase, or none.
        private static string KeeperTrace(SimState state) =>
            Keeper(state, out Vec2 at)
                ? FormattableString.Invariant($"{at.X:F2},{at.Y:F2},{state.Keepers[ActionPoses.HomeKeeper(state)].Phase.ToString().ToLowerInvariant()}")
                : "none";

        // RESET: practice's fresh start, or in a match a new match from its kick-off (#87).
        private void ResetMatch()
        {
            // In a career match it reads HUB, and goes there (#168).
            if (_match && _careerMatch)
            {
                GoHub();
                return;
            }

            // In a quick match it reads HOME, and goes there (#160).
            if (_match && _quick)
            {
                GoHome();
                return;
            }

            if (_match)
            {
                StartMatch("reset", _perSide);
                return;
            }

            ResetPractice();
        }

        private void ResetPractice()
        {
            _simulator = new Simulator(_config, _bench.PracticeStart());
            _recording = CommandRecording.StartFrom(_simulator);
            _feel.Start(_simulator);
            _poses.Clear();
            _input.Clear();
            RememberPrevious();
            Log("ELEVEN reset");
        }

        /// <summary>
        /// THIS FELT WRONG (#44, #53): the capture of the last ten seconds is taken at the press, so
        /// the window ends where the player pressed; then the note sheet opens, and play waits.
        /// Only reads the simulation.
        /// </summary>
        private void FeltWrongPressed()
        {
            if (_pending != null) return;
            _pending = _feel.Capture(_simulator, _buildId, ActivePreset(), $"{_input.Describe()} switching={NameOf(_switchMode)}", "");
            _input.Clear();
            Log($"ELEVEN capture pressed tick={_simulator.Tick}");
            _hud.OpenNote();
        }

        /// <summary>
        /// The note sheet closed: the capture, with the note if there is one, this build and the
        /// config, is kept on the device for SAVE CAPTURE and announced. The CI smoke test replays the
        /// kept bytes with .NET, as a player would export them (#50).
        /// </summary>
        private void KeepFeltWrong(string note)
        {
            FeelCapture capture = _pending;
            _pending = null;
            if (capture == null) return;
            capture.Note = note ?? "";
            byte[] bytes = capture.Encode();
            double seconds = capture.StepCount * _config.TickSeconds;
            long end = capture.StartTick + capture.StepCount;
            string name = FormattableString.Invariant($"eleven-felt-wrong-{SafeName(_buildId)}-t{end}.elfc");
            string summary = FormattableString.Invariant($"the last {seconds:F0} s");
            bool kept = KeepCapture(bytes, name, summary);
            Log(FormattableString.Invariant(
                $"ELEVEN capture ticks={capture.StartTick}..{end} steps={capture.StepCount} bytes={bytes.Length} name={name} note={capture.Note.Length}"));
            _hud.ShowStatus(kept
                ? $"Captured {summary}, kept on this device."
                : $"Captured {summary}, not kept on this device (storage unavailable): save it now.");
            _hud.ShowSave();
        }

        /// <summary>
        /// APPLY / RETRY (#45): the bench's candidate, already whole and valid, becomes the applied
        /// values, a new immutable config and a fresh run from the standard practice start. Nothing
        /// here touches the running simulation: it is replaced.
        /// </summary>
        private void ApplyBench(BenchCandidate candidate)
        {
            double started = Time.realtimeSinceStartupAsDouble;
            int changes = candidate.ChangesFrom(_bench);
            _bench = candidate;
            _config = _match ? MatchConfig() : candidate.Config;
            _view.Use(_config);
            _input.Use(candidate.ActionSurface, candidate.Split, candidate.Fire);
            ResetMatch();
            _accumulator = 0;
            double milliseconds = (Time.realtimeSinceStartupAsDouble - started) * 1000;

            Log(FormattableString.Invariant(
                $"ELEVEN bench applied changes={changes} preset={ActivePreset().Replace(' ', '_')} config={_config.Hash:x16} start={_simulator.StateHash():x16} hostMs={milliseconds:F1}"));
            _hud.ShowStatus(FormattableString.Invariant($"Applied {changes} change{(changes == 1 ? "" : "s")}, fresh run in {Math.Max(1, milliseconds):F0} ms."));
        }

        /// <summary>
        /// The live FREE ↔ ATTACHED switch (#60), between steps. The run goes on from the same state
        /// under the new model: nothing in the state is touched, and gestures in progress, or a kick
        /// queued for the next tick, carry over to the new simulator. Only the model changes in the
        /// applied values; pending bench edits stay pending. The run's recording and the felt-wrong
        /// recorder start a new segment here, since each holds one config.
        /// </summary>
        private void SwitchModel(ControlModel model)
        {
            if (_config.ControlModel == model) return;
            ulong before = _simulator.StateHash();
            _bench = _bench.WithControlModel(model);
            _simulator = ControlSwitch.To(_simulator, model);
            // The run's own config under the new model: a match's keeps its halves (#87).
            _config = _simulator.Config;
            _view.Use(_config);
            _recording = CommandRecording.StartFrom(_simulator);
            _feel.Start(_simulator);
            _poses.Clear();

            Log(FormattableString.Invariant(
                $"ELEVEN model switched to={ModelName(model)} tick={_simulator.Tick} before={before:x16} after={_simulator.StateHash():x16} config={_config.Hash:x16}"));
            _hud.ShowStatus(model == ControlModel.Attached
                ? "Ball control: ATTACHED from now. The run goes on."
                : "Ball control: FREE from now. The run goes on.");
        }

        /// <summary>
        /// The bench's Pitch view (#72): 180° shows a second half, with the ends switched, so the
        /// controlled team attacks −x, still up the screen. A view and input mapping change between
        /// frames: no step and no command, and gestures in progress are cancelled, so a held stick
        /// can't reverse the player. The tick and the state hash are logged either side.
        /// </summary>
        private void SwitchView(bool secondHalf)
        {
            PitchOrientation to = secondHalf ? PitchOrientation.Practice.Flipped : PitchOrientation.Practice;
            if (to == _orientation) return;
            long tick = _simulator.Tick;
            ulong before = _simulator.StateHash();
            _orientation = to;
            _input.Orient(to);
            _view.Orient(to);
            Log(FormattableString.Invariant(
                $"ELEVEN view flipped to={to} tick={tick} before={before:x16} after={_simulator.StateHash():x16} steps={_simulator.Tick - tick}"));
            _hud?.ShowStatus(secondHalf
                ? "Pitch view 180°: ends switched, attacking up."
                : "Pitch view 0°: attacking up.");
        }

        /// <summary>
        /// The bench's touch controls (#28, #76, #77): Candidate A, B or C, at once. Only the touch adapter
        /// changes, between frames: no step and no command, the config, the state and possession
        /// untouched. A gesture in progress is cancelled, and fingers already down are ignored until
        /// they lift. The tick and the state hash are logged either side.
        /// </summary>
        private void SwitchControls(ControlCandidate to)
        {
            if (to == _input.Active) return;
            long tick = _simulator.Tick;
            ulong before = _simulator.StateHash();
            _input.Switch(to);
            Log(FormattableString.Invariant(
                $"ELEVEN controls switched to={_input.Name} tick={tick} before={before:x16} after={_simulator.StateHash():x16} steps={_simulator.Tick - tick} config={_config.Hash:x16}"));
            _hud?.ShowStatus(to == ControlCandidate.Split ? "Controls B: PASS and KICK. The run goes on."
                : to == ControlCandidate.OneFire ? "Controls C: one FIRE. Tap to pass, hold to kick. The run goes on."
                : "Controls A: one ACTION surface. The run goes on.");
        }

        // Where the named presets are kept on the device (#46).
        private const string PresetsKey = "eleven.presets";

        // The preset a capture records (#46): the saved preset the running values are, the
        // technical reference, or "unsaved".
        private string ActivePreset() => BenchSheet.PresetNameOf(_bench, _input.Active, ReadStored(PresetsKey));

        private static string ModelName(ControlModel model) => model switch
        {
            ControlModel.Free => "free",
            ControlModel.Attached => "attached",
            _ => "off",
        };

        private static string SafeName(string s)
        {
            var chars = s.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (!char.IsLetterOrDigit(chars[i]) && chars[i] != '-') chars[i] = '-';
            }

            return new string(chars);
        }

        /// <summary>Runs the whole issue 1 scenario inside this build and shows its hashes.</summary>
        private void RunScenario()
        {
            // In a match this action is PAUSE / RESUME (#87).
            if (_match)
            {
                TogglePause();
                return;
            }

            double started = Time.realtimeSinceStartupAsDouble;
            ScenarioRun run = ScenarioRunner.Run(SpikeScenario.Config());
            double milliseconds = (Time.realtimeSinceStartupAsDouble - started) * 1000;

            ulong final = run.TickHashes[run.TickHashes.Count - 1];
            ulong digest = run.SequenceDigest();
            _resultLines = HudLayout.MaxResultLines;
            _hud?.ShowResult(milliseconds, digest, final);
            UpdateLayout(force: false);
            Log(FormattableString.Invariant($"ELEVEN scenario name={SpikeScenario.Name} digest={digest:x16} final={final:x16} hashes={run.TickHashes.Count} events={run.Events.Count} config={run.Config.Hash:x16} ms={milliseconds:F0}"));
        }

        /// <summary>
        /// The UI around the match (#48), in UI Toolkit from code. Presses on it reach the UI, not the
        /// stick or the ACTION surface.
        /// </summary>
        private void BuildUi()
        {
            double started = Time.realtimeSinceStartupAsDouble;
            string step = "panel";
            try
            {
                // Reset and Run sit over the pitch: the pitch context gives them chalk borders.
                _ui = new UiRoot(transform, Theme.Pitch);
                step = "scale";
                _ui.SetPixelsPerPoint(PixelsPerPoint());
                step = "actions";
                if (_uiMode == "empty")
                {
                    Log("ELEVEN ui ready font=none pixelsPerPoint=0 ms=0 panel=empty");
                    return;
                }

                _hud = new Hud(_ui, _trace, Relayout, ResetMatch, RunScenario, FeltWrongPressed, SaveCapture, KeepFeltWrong, VisibleRange, () => _bench, ApplyBench, SwitchModel,
                    () => _orientation != PitchOrientation.Practice, SwitchView, () => (int)_input.Active, index => SwitchControls((ControlCandidate)index),
                    () => ReadStored(PresetsKey), text => WriteStored(PresetsKey, text), () => _buildId,
                    () => PlayIndex, SwitchPlay, () => _switchRequested = _match && !Watching && _perSide > 1, AskSubstitution,
                    () => (int)_switchMode, SwitchSwitching, CopyCapturePressed, AskPlan);
                _input.OverUi = _ui.IsOverUi;

                // Home (#160), over the HUD: Quick match with the world's clubs, or practice.
                _home = new HomeSheet(_ui, _trace, QuickMatch.Clubs(QuickMatch.World), () => _buildId, ReadStored(QuickKey),
                    text => WriteStored(QuickKey, text), KickOff, PractiseFromHome);
                _hud.AttachHome(_home);

                // The career's pages (#168) over #167's session.
                _home.Career = () => _career;
                _home.StartCareer = StartCareer;
                _home.SlotSummary = slot => _saves.Summary(slot);
                _home.ContinueSlot = ContinueSlot;
                _home.CareerSlot = () => _career == null ? -1 : _careerSlot;
                _home.CareerSaveNow = () => Autosave("manual");
                _home.CareerPlay = CareerPlay;
                _home.CareerSimulate = CareerSimulate;
                _home.CareerNextSeason = CareerNextSeason;
                if (_trace)
                {
                    // Whether pointer input reaches UI Toolkit at all, and where (#48 spike).
                    _ui.Root.RegisterCallback<PointerDownEvent>(e => Log(FormattableString.Invariant($"ELEVEN ui pointer down at={e.position.x:F0},{e.position.y:F0} target={(e.target as VisualElement)?.name}")), TrickleDown.TrickleDown);
                    _ui.Root.RegisterCallback<PointerUpEvent>(e => Log(FormattableString.Invariant($"ELEVEN ui pointer up at={e.position.x:F0},{e.position.y:F0}")), TrickleDown.TrickleDown);
                    _ui.Root.RegisterCallback<ClickEvent>(e => Log($"ELEVEN ui click target={(e.target as VisualElement)?.name}"), TrickleDown.TrickleDown);
                }
                // The label's laid-out size once it has one: zero means the font draws nothing.
                Label label = _hud.Run.Label;
                EventCallback<GeometryChangedEvent> measured = null;
                measured = _ =>
                {
                    label.UnregisterCallback(measured);
                    Log(FormattableString.Invariant($"ELEVEN ui text \"{label.text}\" width={label.layout.width:F1} height={label.layout.height:F1}"));
                };
                label.RegisterCallback(measured);
                double milliseconds = (Time.realtimeSinceStartupAsDouble - started) * 1000;
                string font = _ui.Font != null ? _ui.Font.name.Replace(' ', '_') : "none";
                Log(FormattableString.Invariant(
                    $"ELEVEN ui ready font={font} pixelsPerPoint={_ui.PixelsPerPoint:F2} ms={milliseconds:F1} panel={(_ui.Root.panel != null ? "yes" : "no")}"));
            }
            catch (Exception e)
            {
                Log($"ELEVEN ui failed at {step}: {e.GetType().Name}: {e.Message}");
            }
        }

        // The page starts SAVE CAPTURE's share in its own release handler, where the browser's
        // user-gesture requirement holds (ADR-0003), so it is told where the action is and whether a
        // press there saves, whenever either changes.
        private void TellPageWhereSaveIs()
        {
            Rect save = _layout.SaveCaptureButton;
            Rect copy = _layout.CopyCaptureButton;
            bool active = _hud.SaveActive;
            if (save == _saveTold && copy == _copyTold && active == _saveActiveTold) return;
            _saveTold = save;
            _copyTold = copy;
            _saveActiveTold = active;
            PlaceSaveCapture(save.x, save.y, save.width, save.height, _layout.ScreenWidth, _layout.ScreenHeight, active ? 1 : 0);
            PlaceCopyCapture(copy.x, copy.y, copy.width, copy.height, _layout.ScreenWidth, _layout.ScreenHeight, active ? 1 : 0);
        }

        private Rect _copyTold;

        // COPY CAPTURE (#137) was activated in Unity: the page copies the newest capture as text,
        // unless its own release handler already did for this press. The HUD says how it went
        // once the page knows (Codex on #146): a clipboard write can fail or take a moment.
        private void CopyCapturePressed()
        {
            CopyCapture();
            _copyWaitingSince = Time.realtimeSinceStartupAsDouble;
            Log("ELEVEN capture copy pressed");
        }

        private double _copyWaitingSince = -1;

        // While a copy is under way: its outcome, said once. Given 5 s, a copy not done has failed.
        private void PollCopy()
        {
            if (_copyWaitingSince < 0) return;
            int state = CopyState();
            bool late = Time.realtimeSinceStartupAsDouble - _copyWaitingSince > 5;
            if (state == 0 && !late) return;
            _copyWaitingSince = -1;
            bool copied = state == 1;
            _hud?.ShowStatus(copied ? "Capture copied as text: paste it into a message." : "Couldn't copy the capture. Use SAVE CAPTURE instead.");
            Log($"ELEVEN capture copy {(copied ? "copied" : "failed")} state={state}");
        }

        // The HUD measured an element needing another size: lay out again if anything moves.
        private void Relayout()
        {
            if (!Layout().SamePlaces(_layout)) UpdateLayout(true);
        }

        private HudLayout Layout()
        {
            // An action is at least 44 pt high on any screen (#31).
            HudNeeds needs = _hud?.Needs ?? new HudNeeds();
            needs.Target = 44f * (_ui != null ? _ui.PixelsPerPoint : 1f);
            return HudLayout.For(Screen.width, Screen.height, SafeArea(), _resultLines, needs);
        }

        // The screen's safe area, in pixels with the origin at the bottom left, less any insets
        // ?safe= asks to try (#31).
        private Rect SafeArea()
        {
            Rect safe = Screen.safeArea;
            float s = PixelsPerPoint();
            float top = _safeInsets[0] * s, right = _safeInsets[1] * s, bottom = _safeInsets[2] * s, left = _safeInsets[3] * s;
            return new Rect(safe.x + left, safe.y + bottom, Mathf.Max(0, safe.width - left - right), Mathf.Max(0, safe.height - top - bottom));
        }

        private void UpdateLayout(bool force)
        {
            if (!force && _layout.ScreenWidth == Screen.width && _layout.ScreenHeight == Screen.height
                && _layout.ResultLines == _resultLines) return;

            // A new screen size, as when the device turns (#76): a finger held across it was pressed
            // in the old screen's coordinates, so its lift would read as a flick along a line nobody
            // drew, and a held stick would steer the wrong way. Gestures in progress are cancelled,
            // and those fingers are ignored until they lift. Not when only the result panel's size
            // changed: the screen is the same, and a held stick keeps steering.
            bool resized = _layout.ScreenWidth != 0 && (_layout.ScreenWidth != Screen.width || _layout.ScreenHeight != Screen.height);
            _layout = Layout();
            _input.Place(_layout, PixelsPerPoint());
            _view.PixelsPerPoint = PixelsPerPoint();
            if (resized)
            {
                _input.Clear();
                Log($"ELEVEN gestures cancelled reason=resize screen={Screen.width}x{Screen.height}");
            }
            if (_ui != null && _hud != null)
            {
                _ui.SetPixelsPerPoint(PixelsPerPoint());
                _hud.Place(_layout);
            }
            Log($"ELEVEN layout {_layout.Describe()}");
        }

        // The match controls (#28's) are the only thing still drawn with IMGUI.
        private void OnGUI()
        {
            // Not over a sheet: the note sheet or the test bench covers the match.
            if (Event.current.type != EventType.Repaint || (_hud != null && _hud.ModalOpen)) return;
            if (Named && (_matchPaused || Watching)) return;
            EnsureStyles();

            // The stick's vector is measured from where the thumb landed; its base is drawn as near
            // there as fits in the stick zone, with the knob offset the same way.
            Vector2 origin = _input.StickActive ? _input.StickOrigin : _layout.StickRest;
            Vector2 stickCentre = _layout.KeepInStickZone(origin);
            Vector2 knob = stickCentre + (_input.StickActive ? _input.StickKnob - _input.StickOrigin : Vector2.zero);
            Disc(stickCentre, _layout.StickRadius, Named ? HostPalette.Pad : HostPalette.ControlIdle);
            Disc(knob, _layout.StickRadius * 0.45f, Named ? HostPalette.Marker : HostPalette.ControlActive);

            double charge = _input.Charge;
            bool recent = Time.realtimeSinceStartupAsDouble < _lastGestureUntil;
            string kicking = _input.Shaping ? "SHAPE"
                : _input.ActionHeld && charge > 0 ? FormattableString.Invariant($"HOLD\n{charge * 100:F0}%")
                : null;
            if (_input.Active == ControlCandidate.Split)
            {
                // B (#76): PASS, a disc at the thumb's rest, and KICK, the rest of the right-hand
                // area, marked beside PASS.
                Disc(_layout.PassCentre, _layout.PassRadius, _input.PassHeld ? HostPalette.ControlActive : HostPalette.ControlIdle);
                bool passShown = recent && _lastGesture.StartsWith("PASS", StringComparison.Ordinal);
                GUI.Label(Square(_layout.PassCentre, _layout.PassRadius), passShown ? _lastGesture : "PASS", _buttonStyle);

                string kickLabel = kicking ?? (recent && !passShown ? _lastGesture : "KICK");
                if (_layout.KickMarkerRadius > 0)
                {
                    Disc(_layout.KickMarker, _layout.KickMarkerRadius, _input.ActionHeld || _input.Shaping ? HostPalette.ControlActive : HostPalette.ControlIdle);
                    GUI.Label(Square(_layout.KickMarker, _layout.KickMarkerRadius), kickLabel, _buttonStyle);
                }
                else
                {
                    var beside = new Rect(_layout.ActionZone.xMin, _layout.PassCentre.y - _layout.PassRadius, _layout.PassCentre.x - _layout.PassRadius - _layout.ActionZone.xMin, _layout.PassRadius * 2);
                    GUI.Label(beside, kickLabel, _buttonStyle);
                }

                return;
            }

            // ACTION (#28) or C's FIRE (#77): the whole right-hand area takes the gestures; the disc
            // marks where the thumb rests and says what the surface is doing.
            bool active = _input.ActionHeld || _input.Shaping;
            SimState state = _simulator.PeekState();
            bool slide = Named && !_input.ShapingOpen && _simulator.CanSlide(state.Players[Controlled(state)].Id);
            Disc(_layout.KickCentre, _layout.KickRadius, Named
                ? (active || slide ? HostPalette.Charging : HostPalette.KickPad)
                : (active ? HostPalette.ControlActive : HostPalette.ControlIdle));
            string label = slide ? "FLICK\nSLIDE" : kicking ?? (recent ? _lastGesture : _input.Active == ControlCandidate.OneFire ? "FIRE" : "ACTION");
            GUI.Label(Square(_layout.KickCentre, _layout.KickRadius), label, _buttonStyle);
        }

        private static Rect Square(Vector2 centre, float radius) => new Rect(centre.x - radius, centre.y - radius, radius * 2, radius * 2);

        private void EnsureStyles()
        {
            var screen = new Vector2Int(_layout.ScreenWidth, _layout.ScreenHeight);
            if (_buttonStyle != null && _styledFor == screen) return;

            _buttonStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = _layout.FontSize,
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
            };
            _buttonStyle.normal.textColor = HostPalette.HudText;
            _styledFor = screen;
        }

        private void Disc(Vector2 centre, float radius, Color colour)
        {
            GUI.color = Named ? HostPalette.Marker : HostPalette.ControlOutline;
            float outline = radius + Mathf.Max(2f, radius * 0.06f);
            GUI.DrawTexture(new Rect(centre.x - outline, centre.y - outline, outline * 2, outline * 2), _view.Disc);
            GUI.color = colour;
            GUI.DrawTexture(new Rect(centre.x - radius, centre.y - radius, radius * 2, radius * 2), _view.Disc);
            GUI.color = Color.white;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")]
        private static extern double ElevenPageMilliseconds();

        [DllImport("__Internal")]
        private static extern int ElevenKeepCapture(byte[] bytes, int length, string name, string summary);

        [DllImport("__Internal")]
        private static extern int ElevenHasKeptCapture();

        [DllImport("__Internal")]
        private static extern void ElevenSaveCapture();

        [DllImport("__Internal")]
        private static extern void ElevenPlaceSaveCapture(float x, float y, float width, float height, int screenWidth, int screenHeight, int active);

        [DllImport("__Internal")]
        private static extern void ElevenCopyCapture();

        [DllImport("__Internal")]
        private static extern int ElevenCopyState();

        [DllImport("__Internal")]
        private static extern void ElevenPlaceCopyCapture(float x, float y, float width, float height, int screenWidth, int screenHeight, int active);

        [DllImport("__Internal")]
        private static extern float ElevenCanvasCssWidth();

        [DllImport("__Internal")]
        private static extern float ElevenVisibleTop();

        [DllImport("__Internal")]
        private static extern float ElevenVisibleBottom();

        // The part of the canvas the page shows, top and bottom in points (#55).
        private static Vector2 VisibleRange() => new Vector2(ElevenVisibleTop(), ElevenVisibleBottom());

        [DllImport("__Internal")]
        private static extern int ElevenPrefersReducedMotion();

        private static bool PrefersReducedMotion() => ElevenPrefersReducedMotion() != 0;

        // From navigation start, so a cold load includes the download and the engine's start-up.
        private static double PageSeconds() => ElevenPageMilliseconds() / 1000;

        // Screen pixels per CSS pixel, so a UI point is a CSS pixel. Measured against Screen.width,
        // the size Unity renders at, not the canvas element's backing size, which lags at start-up.
        private static float PixelsPerPoint()
        {
            float css = ElevenCanvasCssWidth();
            return css > 0 ? Screen.width / css : 1f;
        }

        private static void EnableMobileKeyboard() => WebGLInput.mobileKeyboardSupport = true;

        // Storage and share/download are browser services with no UI (#53): the page keeps the
        // capture, and SAVE CAPTURE hands it to the share sheet or a download.
        private static bool KeepCapture(byte[] bytes, string name, string summary) => ElevenKeepCapture(bytes, bytes.Length, name, summary) != 0;

        private static bool HasKeptCapture() => ElevenHasKeptCapture() != 0;

        [DllImport("__Internal")]
        private static extern string ElevenReadStored(string key);

        [DllImport("__Internal")]
        private static extern int ElevenWriteStored(string key, string value);

        // A text the page keeps on the device (#46): the named presets.
        private static string ReadStored(string key) => ElevenReadStored(key) ?? "";

        private static bool WriteStored(string key, string value) => ElevenWriteStored(key, value) != 0;

        private static void SaveCapture() => ElevenSaveCapture();

        private static void PlaceSaveCapture(float x, float y, float width, float height, int screenWidth, int screenHeight, int active) =>
            ElevenPlaceSaveCapture(x, y, width, height, screenWidth, screenHeight, active);

        private static void CopyCapture() => ElevenCopyCapture();

        private static int CopyState() => ElevenCopyState();

        private static void PlaceCopyCapture(float x, float y, float width, float height, int screenWidth, int screenHeight, int active) =>
            ElevenPlaceCopyCapture(x, y, width, height, screenWidth, screenHeight, active);
#else
        private static double PageSeconds() => Time.realtimeSinceStartupAsDouble;

        private static float PixelsPerPoint() => Screen.dpi > 0 ? Screen.dpi / 96f : 1f;

        // Outside the web build the whole screen shows.
        private static Vector2 VisibleRange() => new Vector2(0, Screen.height / PixelsPerPoint());

        private static bool PrefersReducedMotion() => false;

        private static void EnableMobileKeyboard() { }

        // Outside the web build there is no page: captures go to persistent data, which is the save.
        private static bool KeepCapture(byte[] bytes, string name, string summary)
        {
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.persistentDataPath, name), bytes);
            return true;
        }

        private static bool HasKeptCapture() => false;

        // Outside the web build, kept texts last as long as the player runs.
        private static readonly Dictionary<string, string> s_stored = new Dictionary<string, string>();

        private static string ReadStored(string key) => s_stored.TryGetValue(key, out string value) ? value : "";

        private static bool WriteStored(string key, string value)
        {
            s_stored[key] = value;
            return true;
        }

        private static void SaveCapture() { }

        private static void CopyCapture() { }

        // Outside the web build there is no page to copy to.
        private static int CopyState() => 2;

        private static void PlaceCopyCapture(float x, float y, float width, float height, int screenWidth, int screenHeight, int active) { }

        private static void PlaceSaveCapture(float x, float y, float width, float height, int screenWidth, int screenHeight, int active) { }
#endif

        private static Vector2 ToVector(Vec2 v) => new Vector2((float)v.X, (float)v.Y);

        private static Vector3 ToVector(Vec3 v) => new Vector3((float)v.X, (float)v.Y, (float)v.Z);

        private static void Log(string message) => Debug.Log(message);

        // A number from the address after `key` (e.g. "pan="), clamped, or the fallback.
        private static double UrlNumber(string url, string key, double fallback, double min, double max)
        {
            int at = url.IndexOf(key, StringComparison.Ordinal);
            if (at < 0 || (at > 0 && url[at - 1] != '?' && url[at - 1] != '&')) return fallback;
            if (!double.TryParse(url.Substring(at + key.Length).Split('&')[0], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double value)) return fallback;
            return Math.Max(min, Math.Min(max, value));
        }
    }
}
