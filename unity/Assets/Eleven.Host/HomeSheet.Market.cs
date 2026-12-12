using System;
using System.Collections.Generic;
using System.Linq;
using Eleven.Career;
using Eleven.Presentation;
using Eleven.Simulation.Harness;
using UnityEngine;
using UnityEngine.UIElements;
using FootballPosition = Eleven.Career.Position;

namespace Eleven.Host
{
    internal sealed partial class HomeSheet
    {
        private const int MarketPageSize = 8;
        private static readonly string[] PositionNames =
        {
            "Goalkeeper", "Centre-back", "Full-back", "Defensive midfield",
            "Central midfield", "Wide midfield", "Attacking midfield", "Striker",
        };

        private UiKit.Surface _marketPage;
        private UiKit.Action _hubMarket, _marketBack, _marketPrevious, _marketNext;
        private UiKit.Segmented _marketPosition, _marketBudget;
        private ScrollView _marketScroll;
        private VisualElement _marketList;
        private Label _marketHeading, _marketMoney, _marketCount, _shortlistSummary;
        private readonly Dictionary<VisualElement, List<VisualElement>> _bidFocus = new Dictionary<VisualElement, List<VisualElement>>();
        private readonly List<UiKit.Action> _marketButtons = new List<UiKit.Action>();
        private List<MarketRow> _marketRows = new List<MarketRow>();
        private int _marketIndex;

        private void BuildMarketPage()
        {
            _marketPage = Page("Market page", "Transfer market");
            _marketScroll = UiKit.MakeScroll();
            _marketScroll.style.flexShrink = 1;
            _marketScroll.style.minHeight = 0;
            // Keep the focus ring inside the clipped viewport at the edges of the list.
            _marketScroll.contentContainer.style.paddingLeft = _marketScroll.contentContainer.style.paddingRight = Spacing.S;
            _marketScroll.contentContainer.style.paddingTop = _marketScroll.contentContainer.style.paddingBottom = Spacing.S;
            _marketPage.Content.Add(_marketScroll);

            _marketContracts = UiKit.MakeAction(_ui, _theme, ActionRole.Navigation, "Contracts", OpenContracts);
            _marketTransferList = UiKit.MakeAction(_ui, _theme, ActionRole.Navigation, "Transfer list", OpenTransferList);
            VisualElement clubActions = UiKit.Row(Spacing.S);
            clubActions.style.flexWrap = Wrap.Wrap;
            clubActions.Add(_marketContracts.Element);
            clubActions.Add(_marketTransferList.Element);
            UiKit.Gaps(clubActions);
            _marketScroll.Add(clubActions);
            _shortlistSummary = UiKit.Text(_theme, TypeScale.Small, "");
            _marketScroll.Add(_shortlistSummary);
            _marketHeading = Heading("Position");
            _marketScroll.Add(_marketHeading);
            _marketPosition = UiKit.MakeSegmented(_ui, _theme, CareerHub.PositionCodes.ToArray(), 0, _ => FilterMarket());
            _marketScroll.Add(_marketPosition.Element);
            if (_trace) _marketPosition.Element.RegisterCallback<FocusInEvent>(e =>
            {
                int i = _marketPosition.Segments.FindIndex(r => r.Element == e.target);
                if (i >= 0) Log($"ELEVEN market position focus index={i} ring={_marketPosition.Segments[i].Focus.style.display.value}");
            });
            _marketMoney = UiKit.Text(_theme, TypeScale.Small, "");
            _marketScroll.Add(_marketMoney);
            _marketBudget = UiKit.MakeSegmented(_ui, _theme, new[] { "All prices", "Within budget" }, 0, _ => FilterMarket());
            _marketScroll.Add(_marketBudget.Element);
            _marketCount = Heading("");
            _marketScroll.Add(_marketCount);
            _marketList = new VisualElement();
            _marketScroll.Add(_marketList);

            _marketPrevious = UiKit.MakeAction(_ui, _theme, ActionRole.Utility, "Previous", () => PageMarket(-1));
            _marketNext = UiKit.MakeAction(_ui, _theme, ActionRole.Utility, "Next", () => PageMarket(1));
            _marketBack = UiKit.MakeAction(_ui, _theme, ActionRole.Navigation, "Back", CloseMarket);
            _marketPage.Actions.Add(_marketPrevious.Element);
            _marketPage.Actions.Add(_marketNext.Element);
            _marketPage.Actions.Add(_marketBack.Element);
            _marketPage.Actions.style.flexWrap = Wrap.Wrap;
            UiKit.Gaps(_marketPage.Actions);
            _marketPage.Element.style.display = DisplayStyle.None;
            _scrim.Add(_marketPage.Element);
            _marketPage.Body.RegisterCallback<GeometryChangedEvent>(_ => Report());
        }

        private void OpenMarket()
        {
            CareerSession s = Career();
            if (s == null) return;
            UiKit.Select(_theme, _marketPosition, 0);
            UiKit.Select(_theme, _marketBudget, 0);
            _marketMoney.text = CareerHub.FinanceLine(s) + " Within budget checks the fee and weekly wage.";
            RefreshShortlist();
            FilterMarket();
            ShowPage(Shown.Market);
            _marketScroll.scrollOffset = Vector2.zero;
            if (_ui.KeyboardFocus) _marketContracts.Element.Focus();
        }

        private void CloseMarket()
        {
            ShowHub(null);
            if (_ui.KeyboardFocus) _hubMarket.Element.Focus();
        }

        private void FilterMarket()
        {
            int position = _marketPosition.Selected;
            _marketHeading.text = "Position · " + PositionNames[position];
            _marketRows = CareerMarket.Rows(Career(), (FootballPosition)position, _marketBudget.Selected == 1);
            _marketIndex = 0;
            ShowMarketRows();
        }

        private void PageMarket(int step)
        {
            _marketIndex += step * MarketPageSize;
            ShowMarketRows();
            VisualElement first = _marketButtons[0].Element;
            _marketScroll.schedule.Execute(() =>
            {
                first.Focus();
                _marketScroll.ScrollTo(first);
            });
        }

        private void ShowMarketRows()
        {
            _marketList.Clear();
            _marketButtons.Clear();
            _bidFocus.Clear();
            int end = Math.Min(_marketIndex + MarketPageSize, _marketRows.Count);
            _marketCount.text = _marketRows.Count > 0
                ? $"{_marketIndex + 1}–{end} of {_marketRows.Count} · Select a player for details"
                : _marketBudget.Selected == 1 ? "No players at this position fit your budget." : "No players at this position.";
            for (int i = _marketIndex; i < end; i++)
            {
                MarketRow quote = _marketRows[i];
                Label details = UiKit.Text(_theme, TypeScale.Body, quote.Details, Role.OnAction);
                details.style.display = DisplayStyle.None;
                VisualElement editor = new VisualElement();
                editor.style.display = DisplayStyle.None;
                UiKit.Action row = UiKit.MakeAction(_ui, _theme, ActionRole.Supporting, quote.Summary, () =>
                {
                    bool open = details.style.display.value == DisplayStyle.None;
                    details.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
                    editor.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
                    if (open) details.schedule.Execute(() => _marketScroll.ScrollTo(details));
                    if (_trace) Log($"ELEVEN market details player={quote.PlayerId} open={(open ? 1 : 0)} {details.text.Split('\n')[0]}");
                });
                row.Body.style.alignItems = Align.Stretch;
                row.Body.style.paddingTop = row.Body.style.paddingBottom = Spacing.Xs;
                row.Label.style.unityTextAlign = TextAnchor.MiddleLeft;
                row.Body.Add(details);
                row.Element.style.marginBottom = Spacing.S;
                if (_trace) row.Element.RegisterCallback<NavigationSubmitEvent>(_ =>
                    Log($"ELEVEN market submit player={quote.PlayerId} ring={row.Focus.style.display.value}"));
                _marketList.Add(row.Element);
                _marketList.Add(editor);
                AddBidEditor(quote, row, editor);
                _marketButtons.Add(row);
            }

            UiKit.SetEnabled(_marketPrevious, _marketIndex > 0);
            UiKit.SetEnabled(_marketNext, end < _marketRows.Count);
            _reported = false;
            _scrim.schedule.Execute(Report).StartingIn(100);
        }

        private void RefreshShortlist()
        {
            CareerSession session = Career();
            Club club = session.World.Clubs.Single(c => c.Id == session.Club);
            var offers = club.Shortlist.Select((bid, i) =>
            {
                Player player = session.World.Players.Single(p => p.Id == bid.PlayerId);
                return FormattableString.Invariant($"{i + 1}. {player.FirstName} {player.LastName} · up to {bid.MaximumFee:N0}k");
            });
            _shortlistSummary.text = club.Shortlist.Count == 0 ? "Shortlist empty" : "Shortlist, in buying order\n" + string.Join("\n", offers);
        }

        private void AddBidEditor(MarketRow quote, UiKit.Action row, VisualElement editor)
        {
            CareerSession session = Career();
            Club club = session.World.Clubs.Single(c => c.Id == session.Club);
            Player target = session.World.Players.Single(p => p.Id == quote.PlayerId);
            TransferBid Existing() => club.Shortlist.Find(b => b.PlayerId == quote.PlayerId);
            int release = Existing()?.ReleaseIfFull ?? 0;
            List<Player> expiring = session.World.Players.Where(p => p.ClubId == club.Id && p.ContractYears == 1).OrderBy(p => p.Id).ToList();
            string RoomChoice()
            {
                Player leaving = expiring.Find(p => p.Id == release);
                return leaving == null ? "If full: wait" : "If full: release " + leaving.FirstName + " " + leaving.LastName;
            }
            Label scoutStatus = UiKit.Text(_theme, TypeScale.Small, "");
            string ScoutLabel() => quote.Assigned ? "Stop scouting" : quote.Known ? "Fully scouted" : "Scout player";
            UiKit.Action scout = null;
            scout = UiKit.MakeAction(_ui, _theme, ActionRole.Supporting, ScoutLabel(), () =>
            {
                if (quote.Assigned) Scouting.Stop(club, target.Id);
                else if (!Scouting.Assign(club, target))
                {
                    scoutStatus.text = "Three assignments are active. Stop one to scout another player.";
                    return;
                }
                quote.Assigned = club.ScoutAssignments.Contains(target.Id);
                Relabel(scout, ScoutLabel());
                Relabel(row, quote.Summary);
                scoutStatus.text = quote.Assigned ? "Scouting " + quote.Name + "." : "Assignment stopped.";
                if (quote.Known && !quote.Assigned)
                {
                    UiKit.SetEnabled(scout, false);
                    if (_ui.KeyboardFocus) row.Element.Focus();
                }
                if (_trace) scout.Element.schedule.Execute(() =>
                {
                    Vector2 centre = scout.Element.worldBound.center * _ui.PixelsPerPoint;
                    Log(FormattableString.Invariant($"ELEVEN scouting player={target.Id} assigned={(quote.Assigned ? 1 : 0)} at={centre.x:F0},{centre.y:F0}"));
                }).StartingIn(100);
            });
            UiKit.SetEnabled(scout, quote.Assigned || !quote.Known);
            editor.Add(scout.Element);
            editor.Add(scoutStatus);
            if (_trace) scout.Element.RegisterCallback<FocusInEvent>(_ => Log($"ELEVEN scout focus player={target.Id} ring={scout.Focus.style.display.value}"));
            editor.Add(UiKit.Text(_theme, TypeScale.Small, "Maximum transfer fee (thousands)"));
            var fee = UiKit.MakeTextInput(_theme, "Maximum fee for " + quote.Name, 10);
            fee.Field.style.minHeight = Interaction.MinTarget;
            fee.Field.value = (Existing()?.MaximumFee ?? quote.Asking).ToString(System.Globalization.CultureInfo.InvariantCulture);
            editor.Add(fee.Element);
            UiKit.Action room = null;
            room = UiKit.MakeAction(_ui, _theme, ActionRole.Supporting, RoomChoice(), () =>
            {
                int next = expiring.FindIndex(p => p.Id == release) + 1;
                release = next < expiring.Count ? expiring[next].Id : 0;
                Relabel(room, RoomChoice());
            });
            editor.Add(room.Element);
            UiKit.SetEnabled(room, expiring.Count > 0);
            Label message = UiKit.Text(_theme, TypeScale.Small, "");
            UiKit.Action remove = null;
            UiKit.Action save = UiKit.MakeAction(_ui, _theme, ActionRole.Supporting, "Save bid", () =>
            {
                if (!int.TryParse(fee.Field.value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int limit) || limit < 1)
                {
                    message.text = "Enter a whole number from 1 to 2147483647.";
                    return;
                }
                if (!Transfers.SetBid(club, target, limit))
                {
                    message.text = "Your shortlist holds five targets. Remove one before adding another.";
                    return;
                }
                Existing().ReleaseIfFull = release;
                UiKit.SetEnabled(remove, true);
                message.text = "Bid saved for " + quote.Name + ".";
                RefreshShortlist();
                if (_trace) Log($"ELEVEN bid saved player={target.Id} limit={limit} count={club.Shortlist.Count}");
            });
            editor.Add(save.Element);
            remove = UiKit.MakeAction(_ui, _theme, ActionRole.Utility, "Remove bid", () =>
            {
                club.Shortlist.RemoveAll(b => b.PlayerId == target.Id);
                UiKit.SetEnabled(remove, false);
                if (_ui.KeyboardFocus) save.Element.Focus();
                message.text = "Bid removed.";
                RefreshShortlist();
                if (_trace) Log($"ELEVEN bid removed player={target.Id} count={club.Shortlist.Count}");
            });
            UiKit.SetEnabled(remove, Existing() != null);
            editor.Add(remove.Element);
            editor.Add(message);
            _bidFocus[row.Element] = new List<VisualElement> { scout.Element, fee.Field, room.Element, save.Element, remove.Element };
            editor.RegisterCallback<FocusInEvent>(e =>
            {
                if (e.target is VisualElement focused) _marketScroll.ScrollTo(focused);
            });
            if (!_trace) return;
            fee.Field.RegisterCallback<FocusInEvent>(_ => Log($"ELEVEN fee focus player={target.Id} ring={fee.Focus.style.display.value}"));
            save.Element.RegisterCallback<FocusInEvent>(_ => Log($"ELEVEN bid focus player={target.Id} ring={save.Focus.style.display.value}"));
            remove.Element.RegisterCallback<FocusInEvent>(_ => remove.Element.schedule.Execute(() =>
            {
                Vector2 centre = remove.Element.worldBound.center * _ui.PixelsPerPoint;
                float min = _bidFocus[row.Element].Min(e => Mathf.Min(e.worldBound.width, e.worldBound.height));
                Log(FormattableString.Invariant($"ELEVEN remove bid player={target.Id} at={centre.x:F0},{centre.y:F0} minTarget={min:F1}"));
            }).StartingIn(100));
        }

        private List<VisualElement> MarketFocusOrder()
        {
            var order = new List<VisualElement> { _marketContracts.Element, _marketTransferList.Element };
            foreach (UiKit.Raised r in _marketPosition.Segments) order.Add(r.Element);
            foreach (UiKit.Raised r in _marketBudget.Segments) order.Add(r.Element);
            foreach (UiKit.Action row in _marketButtons)
            {
                order.Add(row.Element);
                foreach (VisualElement control in _bidFocus[row.Element])
                    if (control.resolvedStyle.display != DisplayStyle.None && control.visible && control.worldBound.height > 0 && control.enabledInHierarchy)
                        order.Add(control);
            }
            if (_marketPrevious.Enabled) order.Add(_marketPrevious.Element);
            if (_marketNext.Enabled) order.Add(_marketNext.Element);
            order.Add(_marketBack.Element);
            return order;
        }

        private void ReportMarket(Func<UiKit.Raised, string> at)
        {
            string first = _marketButtons.Count == 0 ? "0,0" : at(_marketButtons[0]);
            int id = _marketButtons.Count == 0 ? 0 : _marketRows[_marketIndex].PlayerId;
            float target = MarketFocusOrder().Min(e => Mathf.Min(e.worldBound.width, e.worldBound.height));
            Log(FormattableString.Invariant(
                $"ELEVEN market shown pos={_marketPosition.Selected} budget={_marketBudget.Selected} count={_marketRows.Count} start={_marketIndex} first={first} id={id} budgetOn={at(_marketBudget.Segments[1])} next={at(_marketNext)} back={at(_marketBack)} minTarget={target:F1} contracts={at(_marketContracts)} transferList={at(_marketTransferList)}"));
        }
    }
}
