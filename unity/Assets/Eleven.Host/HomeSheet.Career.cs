using System;
using System.Collections.Generic;
using Eleven.Presentation;
using Eleven.Simulation.Harness;
using UnityEngine;
using UnityEngine.UIElements;

namespace Eleven.Host
{
    using Club = Eleven.Career.Club;
    using World = Eleven.Career.World;

    /// <summary>
    /// Home's career pages (#168): New career, then the hub over #167's session. What the hub
    /// says comes from <see cref="CareerHub"/>; the host plays the matches.
    /// </summary>
    internal sealed partial class HomeSheet
    {
        /// <summary>The career being played, if any.</summary>
        public Func<CareerSession> Career = () => null;

        /// <summary>Start a career: its world, seed, club, role and slot (#171).</summary>
        public Action<World, ulong, int, CareerRole, int> StartCareer = (world, seed, club, role, slot) => { };

        /// <summary>A slot as the list shows it (#171).</summary>
        public Func<int, Eleven.Career.SlotSummary> SlotSummary = slot => new Eleven.Career.SlotSummary();

        /// <summary>Continue the career in a slot: loaded, at its hub.</summary>
        public Action<int> ContinueSlot = slot => { };

        /// <summary>The slot of the career in play, or −1 with none.</summary>
        public Func<int> CareerSlot = () => -1;

        /// <summary>Save now, on the hub: what happened, in words.</summary>
        public Func<string> CareerSaveNow = () => "";

        /// <summary>Play (or watch) the human's fixture: Home closes and the match starts.</summary>
        public System.Action CareerPlay = () => { };

        /// <summary>Quick-sim the matchday.</summary>
        public System.Action CareerSimulate = () => { };

        /// <summary>Roll into the next season.</summary>
        public System.Action CareerNextSeason = () => { };

        private static readonly string[] Roles = { "Player-manager", "Manager only" };

        private UiKit.Surface _newCareerPage;
        private UiKit.Surface _hubPage;
        private Picker _careerPicker;
        private UiKit.Segmented _roles;
        private UiKit.Action _careerBack;
        private UiKit.Action _careerStart;
        private UiKit.Action _hubHome;
        private UiKit.Action _hubSimulate;
        private UiKit.Action _hubPrimary;
        private Label _hubStanding;
        private Label _hubNext;
        private Label _hubOut;
        private Label _hubPicks;

        // Your squad (#179): the rows, the footballer chosen to swap, and the page's actions.
        private UiKit.Surface _squadPage;
        private ScrollView _squadList;
        private UiKit.Action _hubSquad, _squadAuto, _squadBack;
        private readonly List<(int Player, UiKit.Action Row)> _squadRows = new List<(int, UiKit.Action)>();
        private int _squadSelected;
        private Label _hubCondition;

        // The season's review (#194), until your club's first match of the new season.
        private Label _hubReview;

        // Your club's training (#196): its line, and the action that cycles it.
        private Label _hubTraining;
        private ScrollView _hubScroll;

        // Your club's money (#198): its balance, wages and wage budget.
        private Label _hubFinance;
        private Label _hubBoard;
        private Label _hubContracts;
        private Label _hubTransfers;
        private UiKit.Action _hubTrain;
        private Label _hubResults;
        private Label _hubSummary;
        private VisualElement _hubTable;
        private List<Club> _careerClubs = new List<Club>();
        private World _careerWorld;
        private ulong _careerSeed;
        private int _careerClub;
        private int _careerRole;

        // The slots (#171): five rows, each its words and its action; the slot a new career goes into.
        private UiKit.Surface _slotsPage;
        private readonly Label[] _slotText = new Label[Eleven.Career.SaveSlots.Count];
        private readonly UiKit.Action[] _slotAction = new UiKit.Action[Eleven.Career.SaveSlots.Count];
        private UiKit.Action _slotsBack;
        private UiKit.Action _hubSave;
        private Label _hubStatus;
        private int _newSlot;

        private void BuildCareerPages()
        {
            // New career: a new world's clubs, the role, then Start.
            _newCareerPage = Page("New career page", "New career");
            ScrollView list = UiKit.MakeScroll();
            list.style.flexShrink = 1;
            list.style.minHeight = 0;
            _newCareerPage.Content.Add(list);
            Label about = UiKit.Text(_theme, TypeScale.Body, "A new world of 36 clubs in three divisions, saved on this device after every fixture.", Role.Text);
            about.style.marginBottom = Spacing.M;
            list.Add(about);
            _careerPicker = MakePicker("Your club", StepCareerClub);
            list.Add(_careerPicker.Element);
            list.Add(Heading("Your role"));
            _roles = UiKit.MakeSegmented(_ui, _theme, Roles, 0, index =>
            {
                _careerRole = index;
                Log($"ELEVEN home pick role={index}");
            });
            list.Add(_roles.Element);
            _careerBack = UiKit.MakeAction(_ui, _theme, ActionRole.Utility, "Back", OpenCareer);
            _careerStart = UiKit.MakeAction(_ui, _theme, ActionRole.Primary, "Start", StartPressed);

            // The slots (#171): each slot's career, or Empty, with Continue or New career.
            _slotsPage = Page("Slots page", "Career");
            ScrollView slots = UiKit.MakeScroll();
            slots.style.flexShrink = 1;
            slots.style.minHeight = 0;
            _slotsPage.Content.Add(slots);
            Label saved = UiKit.Text(_theme, TypeScale.Body, "Five careers, saved on this device after every fixture.", Role.Text);
            saved.style.marginBottom = Spacing.M;
            slots.Add(saved);
            for (int i = 0; i < Eleven.Career.SaveSlots.Count; i++)
            {
                int slot = i;
                VisualElement row = UiKit.Row(Spacing.S);
                row.style.alignItems = Align.Center;
                row.style.marginBottom = Spacing.S;
                _slotText[i] = UiKit.Text(_theme, TypeScale.Body, "", Role.Text);
                _slotText[i].style.flexGrow = 1;
                _slotText[i].style.flexShrink = 1;
                _slotAction[i] = UiKit.MakeAction(_ui, _theme, ActionRole.Supporting, $"Slot {i + 1}", () => SlotPressed(slot));
                row.Add(_slotText[i]);
                row.Add(_slotAction[i].Element);
                UiKit.Gaps(row);
                slots.Add(row);
            }

            _slotsBack = UiKit.MakeAction(_ui, _theme, ActionRole.Utility, "Back", ShowHome);
            _slotsPage.Actions.Add(_slotsBack.Element);
            UiKit.Gaps(_slotsPage.Actions);
            _slotsPage.Element.style.display = DisplayStyle.None;
            _newCareerPage.Actions.Add(_careerBack.Element);
            _newCareerPage.Actions.Add(_careerStart.Element);
            UiKit.Gaps(_newCareerPage.Actions);
            _newCareerPage.Element.style.display = DisplayStyle.None;

            // The hub: the matchday, the standing, the next fixture, the table and the results.
            _hubPage = Page("Hub page", "Season");
            ScrollView hub = _hubScroll = UiKit.MakeScroll();
            hub.style.flexShrink = 1;
            hub.style.minHeight = 0;
            _hubPage.Content.Add(hub);
            _hubStanding = UiKit.Text(_theme, TypeScale.Body, "", Role.Text);
            _hubStanding.style.unityFontStyleAndWeight = FontStyle.Bold;
            _hubStanding.style.marginBottom = Spacing.Xs;
            hub.Add(_hubStanding);
            _hubNext = UiKit.Text(_theme, TypeScale.Body, "", Role.Text);
            _hubNext.style.marginBottom = Spacing.M;
            hub.Add(_hubNext);
            // Who's out (#176): injured or banned, shown only when someone is.
            _hubOut = UiKit.Text(_theme, TypeScale.Small, "", Role.Text);
            _hubOut.style.marginBottom = Spacing.M;
            _hubOut.style.display = DisplayStyle.None;
            hub.Add(_hubOut);
            // Your picks out of your next match (#179), shown only when one is.
            _hubPicks = UiKit.Text(_theme, TypeScale.Small, "", Role.Text);
            _hubPicks.style.marginBottom = Spacing.M;
            _hubPicks.style.display = DisplayStyle.None;
            hub.Add(_hubPicks);
            // Your XI below full condition (#177), lowest first.
            _hubCondition = UiKit.Text(_theme, TypeScale.Small, "", Role.Text);
            _hubCondition.style.marginBottom = Spacing.M;
            _hubCondition.style.display = DisplayStyle.None;
            hub.Add(_hubCondition);
            // The season's review (#194): your risers, retirements and youth, until your first match.
            _hubReview = UiKit.Text(_theme, TypeScale.Small, "", Role.Text);
            _hubReview.style.marginBottom = Spacing.M;
            _hubReview.style.display = DisplayStyle.None;
            hub.Add(_hubReview);
            // Your club's training (#196), always shown.
            _hubTraining = UiKit.Text(_theme, TypeScale.Small, "", Role.Text);
            _hubTraining.style.marginBottom = Spacing.M;
            hub.Add(_hubTraining);
            // Your club's money (#198), always shown.
            _hubFinance = UiKit.Text(_theme, TypeScale.Small, "", Role.Text);
            _hubFinance.style.marginBottom = Spacing.M;
            hub.Add(_hubFinance);
            // Your club's board (#200), always shown.
            _hubBoard = UiKit.Text(_theme, TypeScale.Small, "", Role.Text);
            _hubBoard.style.marginBottom = Spacing.M;
            hub.Add(_hubBoard);
            // Your club's contracts ending this season (#201), when any are.
            _hubContracts = UiKit.Text(_theme, TypeScale.Small, "", Role.Text);
            _hubContracts.style.marginBottom = Spacing.M;
            _hubContracts.style.display = DisplayStyle.None;
            hub.Add(_hubContracts);
            // The last window's transfers (#203), when it made any.
            _hubTransfers = UiKit.Text(_theme, TypeScale.Small, "", Role.Text);
            _hubTransfers.style.marginBottom = Spacing.M;
            _hubTransfers.style.display = DisplayStyle.None;
            hub.Add(_hubTransfers);
            _hubSummary = UiKit.Text(_theme, TypeScale.Body, "", Role.Text);
            _hubSummary.style.marginBottom = Spacing.M;
            _hubSummary.style.display = DisplayStyle.None;
            hub.Add(_hubSummary);
            hub.Add(Heading("Table"));
            _hubTable = new VisualElement { name = "Table", pickingMode = PickingMode.Ignore };
            _hubTable.style.marginBottom = Spacing.M;
            hub.Add(_hubTable);
            hub.Add(Heading("Your last results"));
            _hubResults = UiKit.Text(_theme, TypeScale.Small, "", Role.Text);
            hub.Add(_hubResults);
            _hubStatus = UiKit.Text(_theme, TypeScale.Small, "", Role.TextMuted);
            _hubStatus.style.marginTop = Spacing.M;
            hub.Add(_hubStatus);
            _hubHome = UiKit.MakeAction(_ui, _theme, ActionRole.Utility, "Home", ShowHome);
            _hubSave = UiKit.MakeAction(_ui, _theme, ActionRole.Utility, "Save", HubSave);
            _hubSimulate = UiKit.MakeAction(_ui, _theme, ActionRole.Supporting, "Simulate", HubSimulate);
            _hubSquad = UiKit.MakeAction(_ui, _theme, ActionRole.Utility, "Squad", ShowSquad);
            _hubMarket = UiKit.MakeAction(_ui, _theme, ActionRole.Utility, "Transfer market", OpenMarket, "Market");
            _hubTrain = UiKit.MakeAction(_ui, _theme, ActionRole.Utility, "Training", HubTraining);
            _hubTrain.Element.RegisterCallback<FocusInEvent>(_ => RevealTraining());
            _hubTrain.Element.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode != KeyCode.PageDown && e.keyCode != KeyCode.PageUp) return;
                float step = _hubScroll.contentViewport.layout.height * 0.8f;
                ScrollTraining(e.keyCode == KeyCode.PageDown ? step : -step);
                e.StopPropagation();
            });
            _hubPrimary = UiKit.MakeAction(_ui, _theme, ActionRole.Primary, "Play", HubPrimary);
            _hubPage.Actions.Add(_hubHome.Element);
            _hubPage.Actions.Add(_hubSave.Element);
            _hubPage.Actions.Add(_hubSquad.Element);
            _hubPage.Actions.Add(_hubMarket.Element);
            _hubPage.Actions.Add(_hubTrain.Element);
            _hubPage.Actions.Add(_hubSimulate.Element);
            _hubPage.Actions.Add(_hubPrimary.Element);
            _hubPage.Actions.style.flexWrap = Wrap.Wrap;
            UiKit.Gaps(_hubPage.Actions);
            _hubPage.Element.style.display = DisplayStyle.None;

            // Your squad (#179): every footballer of your club; tap one, then who takes his place.
            _squadPage = Page("Squad page", "Squad");
            _squadList = UiKit.MakeScroll();
            _squadList.style.flexShrink = 1;
            _squadList.style.minHeight = 0;
            _squadPage.Content.Add(_squadList);

            // Where a focused row sits in the list (Codex on #187), for the smoke: once laid out, its
            // top and bottom in the list against the scroll's offset and viewport.
            _squadList.RegisterCallback<FocusInEvent>(e =>
            {
                if (!(e.target is VisualElement row) || !_squadList.contentContainer.Contains(row)) return;
                _squadList.schedule.Execute(() =>
                {
                    int index = _squadRows.FindIndex(r => r.Row.Element == row);
                    Log(FormattableString.Invariant(
                        $"ELEVEN squad focus row={index} rows={_squadRows.Count} top={row.layout.yMin:F0} bottom={row.layout.yMax:F0} offset={_squadList.scrollOffset.y:F0} view={_squadList.contentViewport.layout.height:F0} content={_squadList.contentContainer.layout.height:F0}"));
                }).StartingIn(100);
            });
            _squadAuto = UiKit.MakeAction(_ui, _theme, ActionRole.Supporting, "Auto", SquadAuto);
            _squadBack = UiKit.MakeAction(_ui, _theme, ActionRole.Utility, "Back", SquadBack);
            _squadPage.Actions.Add(_squadBack.Element);
            _squadPage.Actions.Add(_squadAuto.Element);
            UiKit.Gaps(_squadPage.Actions);
            _squadPage.Element.style.display = DisplayStyle.None;

            BuildMarketPage();
            BuildDecisionPage();
            _scrim.Add(_newCareerPage.Element);
            _scrim.Add(_squadPage.Element);
            _squadPage.Body.RegisterCallback<GeometryChangedEvent>(_ => Report());
            _scrim.Add(_hubPage.Element);
            _scrim.Add(_slotsPage.Element);
            _newCareerPage.Body.RegisterCallback<GeometryChangedEvent>(_ => Report());
            _hubPage.Body.RegisterCallback<GeometryChangedEvent>(_ => Report());
            _slotsPage.Body.RegisterCallback<GeometryChangedEvent>(_ => Report());
        }

        // Career on Home: the five slots (#171).
        private void OpenCareer()
        {
            RefreshSlots();
            ShowPage(Shown.Slots);
        }

        private void RefreshSlots()
        {
            for (int i = 0; i < Eleven.Career.SaveSlots.Count; i++)
            {
                Eleven.Career.SlotSummary s = SlotSummary(i);
                _slotText[i].text = CareerHub.SlotLine(i, s, Career(), CareerSlot());
                Relabel(_slotAction[i], CareerHub.SlotOffer(i, s, Career(), CareerSlot()) == SlotChoice.New ? "New career" : "Continue");
            }
        }

        private void SlotPressed(int slot)
        {
            SlotChoice offer = CareerHub.SlotOffer(slot, SlotSummary(slot), Career(), CareerSlot());
            Log(FormattableString.Invariant($"ELEVEN home slot={slot} {offer.ToString().ToLowerInvariant()}"));
            if (offer == SlotChoice.New) NewCareer(slot);
            else if (offer == SlotChoice.Resume) ShowHub("resume");
            else ContinueSlot(slot);
        }

        // New career into a slot: a new world's clubs, from a seed taken now.
        private void NewCareer(int slot)
        {
            _newSlot = slot;
            _careerSeed = (ulong)DateTime.UtcNow.Ticks;
            _careerWorld = CareerSession.NewWorld(_careerSeed);
            _careerClubs = QuickMatch.Clubs(_careerWorld);
            _careerClub = _careerClubs[0].Id;
            _careerRole = 0;
            UiKit.Select(_theme, _roles, 0);
            ShowClub(_careerPicker, _careerClubs[0]);
            ShowPage(Shown.NewCareer);
        }

        private void StepCareerClub(int step)
        {
            int at = _careerClubs.FindIndex(c => c.Id == _careerClub);
            at = (at + step + _careerClubs.Count) % _careerClubs.Count;
            _careerClub = _careerClubs[at].Id;
            ShowClub(_careerPicker, _careerClubs[at]);
            Log($"ELEVEN home pick career={at} club={_careerClub}");
        }

        private void StartPressed()
        {
            StartCareer(_careerWorld, _careerSeed, _careerClub, (CareerRole)_careerRole, _newSlot);
            ShowHub(null);
        }

        /// <summary>Opens the hub, Home's sheet with it if it is closed. <paramref name="via"/> says how, for the log; null keeps the last.</summary>
        public void ShowHub(string via)
        {
            if (via != null) _via = via;
            OpenSheet();
            RefreshHub();
            ShowPage(Shown.Hub);
        }

        private static string ActionName(HubAction action) => action switch
        {
            HubAction.Play => "Play",
            HubAction.Watch => "Watch",
            HubAction.NextMatchday => "Next matchday",
            _ => "Next season",
        };

        // The hub's lines from the session: CareerHub says them.
        private void RefreshHub()
        {
            CareerSession s = Career();
            if (s == null) return;
            _hubPage.Title.text = CareerHub.Header(s);
            _hubStanding.text = CareerHub.Standing(s);
            _hubNext.text = CareerHub.NextLine(s);
            string outs = CareerHub.OutLine(s);
            _hubOut.text = outs;
            _hubOut.style.display = outs.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            string picksOut = CareerHub.PickLine(s);
            _hubPicks.text = picksOut;
            _hubPicks.style.display = picksOut.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            string condition = CareerHub.ConditionLine(s);
            _hubCondition.text = condition;
            _hubCondition.style.display = condition.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            string review = CareerHub.ReviewLine(s);
            _hubReview.text = review;
            _hubReview.style.display = review.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            string advice = CareerHub.AssistantTrainingLine(s);
            _hubTraining.text = CareerHub.TrainingLine(s) + (advice.Length > 0 ? "\n" + advice : "");
            Relabel(_hubTrain, s.NextTraining == Eleven.Career.TrainingIntensity.Assistant ? "Delegate training" : $"Train: {s.NextTraining}");
            _hubFinance.text = CareerHub.FinanceLine(s);
            _hubBoard.text = CareerHub.BoardLine(s);
            string contracts = CareerHub.ContractLine(s);
            _hubContracts.text = (contracts.Length > 0 ? contracts + "\n" : "") + CareerHub.TransferListLine(s) + "\n" + CareerHub.ScoutingLine(s);
            _hubContracts.style.display = DisplayStyle.Flex;
            string transfers = CareerHub.TransferLine(s);
            _hubTransfers.text = transfers;
            _hubTransfers.style.display = transfers.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            string summary = CareerHub.Summary(s);
            _hubSummary.text = summary;
            _hubSummary.style.display = summary.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            List<string> results = CareerHub.ResultLines(s, 3);
            _hubResults.text = results.Count > 0 ? string.Join("\n", results) : "None yet.";

            _hubTable.Clear();
            foreach (HubRow row in CareerHub.TableRows(s)) _hubTable.Add(TableRow(row));

            HubAction action = CareerHub.Action(s);
            Relabel(_hubPrimary, ActionName(action));
            bool fixture = action == HubAction.Play || action == HubAction.Watch;
            _hubSimulate.Element.style.display = fixture ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // A table row's cells, at fixed widths so the columns line up: place, club, played,
        // difference and points. The human's row is bold and marked, not only coloured.
        private VisualElement TableRow(HubRow row)
        {
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.style.flexDirection = FlexDirection.Row;
            line.style.alignItems = Align.Center;
            line.style.minHeight = 20 * UiRoot.TextScale;
            var mark = new VisualElement { pickingMode = PickingMode.Ignore };
            mark.style.width = mark.style.height = Spacing.S;
            mark.style.marginRight = Spacing.Xs;
            UiKit.Radius(mark, Spacing.S / 2f);
            mark.style.backgroundColor = row.Mine ? _theme[Role.TextHeading].ToColor() : new Color(0, 0, 0, 0);
            line.Add(mark);
            string[] cells = row.Text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            float[] widths = { 24, 52, 28, 36, 32 };
            for (int i = 0; i < cells.Length && i < widths.Length; i++)
            {
                Label cell = UiKit.Text(_theme, TypeScale.Small, cells[i], Role.Text);
                cell.style.width = widths[i] * UiRoot.TextScale;
                cell.style.unityTextAlign = i == 1 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
                cell.style.marginRight = Spacing.Xs;
                if (row.Mine) cell.style.unityFontStyleAndWeight = FontStyle.Bold;
                line.Add(cell);
            }

            return line;
        }

        private static void Relabel(UiKit.Action action, string text)
        {
            if (action.Text == text) return;
            action.Text = text;
            action.Name = text;
            action.Element.name = text;
            action.Label.text = UiKit.Display(text, TypeScale.Label);
        }

        private void HubPrimary()
        {
            CareerSession s = Career();
            if (s == null) return;
            HubAction action = CareerHub.Action(s);
            Log($"ELEVEN hub action {action}");
            switch (action)
            {
                case HubAction.Play:
                case HubAction.Watch:
                    Close();
                    CareerPlay();
                    return;
                case HubAction.NextMatchday:
                    CareerSimulate();
                    break;
                default:
                    CareerNextSeason();
                    break;
            }

            ShowHub(null);
        }

        private void HubSave()
        {
            Log("ELEVEN hub action Save");
            SetCareerStatus(CareerSaveNow());
        }

        /// <summary>What the hub says about the last save or load.</summary>
        public void SetCareerStatus(string text) => _hubStatus.text = text;

        private void HubSimulate()
        {
            Log("ELEVEN hub action Simulate");
            CareerSimulate();
            ShowHub(null);
        }

        // SQUAD on the hub (#179): your squad's rows, nobody chosen.
        // The training action stays in the footer. Bring the plan it controls into view, and
        // allow a keyboard reader to page through it when text scaling makes it taller than the viewport.
        private void RevealTraining()
        {
            ScrollTraining(_hubTraining.worldBound.yMin - _hubScroll.contentViewport.worldBound.yMin);
        }

        private void ScrollTraining(float delta)
        {
            _hubScroll.scrollOffset += new Vector2(0, delta);
            if (_trace) _hubScroll.schedule.Execute(() =>
            {
                Rect plan = _hubTraining.worldBound, view = _hubScroll.contentViewport.worldBound;
                Log(FormattableString.Invariant($"ELEVEN training view start={plan.yMin - view.yMin:F0} end={plan.yMax - view.yMin:F0} height={view.height:F0}"));
            });
        }

        // Select the training setting named on the button before advancing the matchday.
        private void HubTraining()
        {
            CareerSession s = Career();
            if (s == null) return;
            Log(FormattableString.Invariant($"ELEVEN hub action Training to={s.CycleTraining()}"));
            RefreshHub();
            _hubScroll.schedule.Execute(RevealTraining);
            _reported = false;
            _scrim.schedule.Execute(Report).StartingIn(100);
        }

        private void ShowSquad()
        {
            if (Career() == null) return;
            _squadSelected = 0;
            RefreshSquad();
            ShowPage(Shown.Squad);
        }

        // The rows: the three groups, or, with a footballer chosen, who can take his place.
        private void RefreshSquad()
        {
            CareerSession s = Career();
            if (s == null) return;
            _squadList.Clear();
            _squadRows.Clear();
            void Add(SquadRow r, System.Action onClick)
            {
                UiKit.Action row = UiKit.MakeAction(_ui, _theme, ActionRole.Supporting, r.Text, onClick);
                row.Element.style.marginBottom = Spacing.Xs;
                row.Body.style.alignItems = Align.FlexStart;
                row.Label.style.unityTextAlign = TextAnchor.MiddleLeft;
                _squadList.Add(row.Element);
                _squadRows.Add((r.Player, row));
            }

            if (_squadSelected == 0)
            {
                Relabel(_squadBack, "Back");
                List<SquadRow> rows = CareerHub.SquadRows(s);
                foreach ((SquadGroup group, string title) in new[] { (SquadGroup.Xi, "XI"), (SquadGroup.Bench, "Bench"), (SquadGroup.NotPicked, "Not picked") })
                {
                    _squadList.Add(Heading(title));
                    foreach (SquadRow r in rows.FindAll(x => x.Group == group)) Add(r, () => SquadChoose(r.Player));
                }

                return;
            }

            Relabel(_squadBack, "Cancel");
            SquadRow me = CareerHub.SquadRows(s).Find(x => x.Player == _squadSelected);
            _squadList.Add(Heading(me != null ? $"Swap {me.Name} with" : "Swap with"));
            foreach (SquadRow r in CareerHub.SwapCandidates(s, _squadSelected)) Add(r, () => SquadSwap(r.Player));
        }

        private void SquadChoose(int player)
        {
            Log(FormattableString.Invariant($"ELEVEN squad chose player={player}"));
            _squadSelected = player;
            RefreshSquad();
            _reported = false;
            _scrim.schedule.Execute(Report).StartingIn(100);
        }

        private void SquadSwap(int player)
        {
            CareerSession s = Career();
            if (s == null) return;
            bool ok = s.Swap(_squadSelected, player);
            Log(FormattableString.Invariant($"ELEVEN squad swap a={_squadSelected} b={player} ok={(ok ? 1 : 0)}"));
            _squadSelected = 0;
            RefreshSquad();
            _reported = false;
            _scrim.schedule.Execute(Report).StartingIn(100);
        }

        private void SquadAuto()
        {
            Career()?.AutoPick();
            Log("ELEVEN squad auto");
            _squadSelected = 0;
            RefreshSquad();
            _reported = false;
            _scrim.schedule.Execute(Report).StartingIn(100);
        }

        private void SquadBack()
        {
            if (_squadSelected != 0)
            {
                _squadSelected = 0;
                RefreshSquad();
                _reported = false;
                _scrim.schedule.Execute(Report).StartingIn(100);
                return;
            }

            ShowHub(null);
        }

        private List<VisualElement> CareerFocusOrder()
        {
            var order = new List<VisualElement>();
            if (_page == Shown.Contracts || _page == Shown.TransferList) return DecisionFocusOrder();
            if (_page == Shown.Market) return MarketFocusOrder();
            if (_page == Shown.Squad)
            {
                foreach ((int Player, UiKit.Action Row) entry in _squadRows) order.Add(entry.Row.Element);
                order.Add(_squadBack.Element);
                order.Add(_squadAuto.Element);
                return order;
            }

            if (_page == Shown.NewCareer)
            {
                order.Add(_careerPicker.Previous.Element);
                order.Add(_careerPicker.Next.Element);
                foreach (UiKit.Raised role in _roles.Segments) order.Add(role.Element);
                order.Add(_careerBack.Element);
                order.Add(_careerStart.Element);
                return order;
            }

            if (_page == Shown.Slots)
            {
                foreach (UiKit.Action a in _slotAction) order.Add(a.Element);
                order.Add(_slotsBack.Element);
                return order;
            }

            order.Add(_hubHome.Element);
            order.Add(_hubSave.Element);
            order.Add(_hubSquad.Element);
            order.Add(_hubMarket.Element);
            order.Add(_hubTrain.Element);
            if (_hubSimulate.Element.resolvedStyle.display != DisplayStyle.None) order.Add(_hubSimulate.Element);
            order.Add(_hubPrimary.Element);
            return order;
        }

        // Where the shown career page's actions are, and what it says, for the smoke test.
        private void ReportCareer(Func<UiKit.Raised, string> at)
        {
            if (_page == Shown.Contracts || _page == Shown.TransferList)
            {
                ReportDecisions(at);
                return;
            }

            if (_page == Shown.Market)
            {
                ReportMarket(at);
                return;
            }
            if (_page == Shown.NewCareer)
            {
                Log(FormattableString.Invariant($"ELEVEN home shown page=newcareer clubs={_careerClubs.Count} club={_careerClub} role={_careerRole} start={at(_careerStart)}"));
                return;
            }

            if (_page == Shown.Squad)
            {
                string mode = _squadSelected == 0 ? "list" : "swap";
                string first = _squadRows.Count > 0 ? at(_squadRows[0].Row) : "0,0";
                int firstId = _squadRows.Count > 0 ? _squadRows[0].Player : 0;
                Log(FormattableString.Invariant($"ELEVEN squad shown mode={mode} selected={_squadSelected} rows={_squadRows.Count} first={first} firstId={firstId} back={at(_squadBack)} auto={at(_squadAuto)}"));
                return;
            }

            if (_page == Shown.Slots)
            {
                int empty = 0;
                for (int i = 0; i < Eleven.Career.SaveSlots.Count; i++) empty += SlotSummary(i).Empty ? 1 : 0;
                Log(FormattableString.Invariant($"ELEVEN home shown page=slots slots={Eleven.Career.SaveSlots.Count} empty={empty} first={at(_slotAction[0])} firstAction={_slotAction[0].Text.Replace(' ', '_')} firstOffer={CareerHub.SlotOffer(0, SlotSummary(0), Career(), CareerSlot())}"));
                return;
            }

            CareerSession s = Career();
            if (s == null) return;
            int played = s.Table().Find(r => r.Club == s.Club)?.Played ?? 0;
            Log(FormattableString.Invariant(
                $"ELEVEN hub shown via={_via} season={s.Season.Number} matchday={s.Season.Matchday + 1} played={played} action={CareerHub.Action(s)} primary={at(_hubPrimary)} simulate={at(_hubSimulate)} home={at(_hubHome)} save={at(_hubSave)} squad={at(_hubSquad)} market={at(_hubMarket)} train={at(_hubTrain)} nextTraining={s.NextTraining}"));
        }
    }
}
