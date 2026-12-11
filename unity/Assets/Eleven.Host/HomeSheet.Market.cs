using System;
using System.Collections.Generic;
using System.Linq;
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
        private Label _marketHeading, _marketMoney, _marketCount;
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
            int end = Math.Min(_marketIndex + MarketPageSize, _marketRows.Count);
            _marketCount.text = _marketRows.Count > 0
                ? $"{_marketIndex + 1}–{end} of {_marketRows.Count} · Select a player for details"
                : _marketBudget.Selected == 1 ? "No players at this position fit your budget." : "No players at this position.";
            for (int i = _marketIndex; i < end; i++)
            {
                MarketRow quote = _marketRows[i];
                Label details = UiKit.Text(_theme, TypeScale.Body, quote.Details, Role.OnAction);
                details.style.display = DisplayStyle.None;
                UiKit.Action row = UiKit.MakeAction(_ui, _theme, ActionRole.Supporting, quote.Summary, () =>
                {
                    bool open = details.style.display.value == DisplayStyle.None;
                    details.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
                    if (open) details.schedule.Execute(() => _marketScroll.ScrollTo(details));
                    if (_trace) Log($"ELEVEN market details player={quote.PlayerId} open={(open ? 1 : 0)}");
                });
                row.Body.style.alignItems = Align.Stretch;
                row.Body.style.paddingTop = row.Body.style.paddingBottom = Spacing.Xs;
                row.Label.style.unityTextAlign = TextAnchor.MiddleLeft;
                row.Body.Add(details);
                row.Element.style.marginBottom = Spacing.S;
                if (_trace) row.Element.RegisterCallback<NavigationSubmitEvent>(_ =>
                    Log($"ELEVEN market submit player={quote.PlayerId} ring={row.Focus.style.display.value}"));
                _marketList.Add(row.Element);
                _marketButtons.Add(row);
            }

            UiKit.SetEnabled(_marketPrevious, _marketIndex > 0);
            UiKit.SetEnabled(_marketNext, end < _marketRows.Count);
            _reported = false;
            _scrim.schedule.Execute(Report).StartingIn(100);
        }

        private List<VisualElement> MarketFocusOrder()
        {
            var order = new List<VisualElement> { _marketContracts.Element, _marketTransferList.Element };
            foreach (UiKit.Raised r in _marketPosition.Segments) order.Add(r.Element);
            foreach (UiKit.Raised r in _marketBudget.Segments) order.Add(r.Element);
            foreach (UiKit.Action row in _marketButtons) order.Add(row.Element);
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
