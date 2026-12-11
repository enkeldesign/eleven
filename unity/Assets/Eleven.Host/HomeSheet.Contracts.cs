using System;
using System.Collections.Generic;
using System.Linq;
using Eleven.Career;
using Eleven.Presentation;
using Eleven.Simulation.Harness;
using UnityEngine;
using UnityEngine.UIElements;

namespace Eleven.Host
{
    internal sealed partial class HomeSheet
    {
        private UiKit.Surface _decisionsPage;
        private ScrollView _decisionsScroll;
        private UiKit.Action _marketContracts, _marketTransferList, _decisionsBack;
        private readonly List<UiKit.Segmented> _decisionRows = new List<UiKit.Segmented>();

        private void BuildDecisionPage()
        {
            _decisionsPage = Page("Club market decisions", "Expiring contracts");
            _decisionsScroll = UiKit.MakeScroll();
            _decisionsScroll.style.flexShrink = 1;
            _decisionsScroll.style.minHeight = 0;
            _decisionsScroll.contentContainer.style.paddingLeft = _decisionsScroll.contentContainer.style.paddingRight = Spacing.S;
            _decisionsScroll.contentContainer.style.paddingTop = _decisionsScroll.contentContainer.style.paddingBottom = Spacing.S;
            _decisionsPage.Content.Add(_decisionsScroll);
            _decisionsBack = UiKit.MakeAction(_ui, _theme, ActionRole.Navigation, "Back", CloseDecisions);
            _decisionsPage.Actions.Add(_decisionsBack.Element);
            _decisionsPage.Element.style.display = DisplayStyle.None;
            _scrim.Add(_decisionsPage.Element);
            _decisionsPage.Body.RegisterCallback<GeometryChangedEvent>(_ => Report());
        }

        private void OpenContracts()
        {
            CareerSession session = Career();
            Club club = session.World.Clubs.Single(c => c.Id == session.Club);
            List<Contracts.Decision> estimates = Contracts.Plan(session.World, club, club.Division, false);
            ResetDecisionPage("Expiring contracts");
            if (estimates.Count == 0)
                _decisionsScroll.Add(Heading("No contracts expire this season."));
            else
                _decisionsScroll.Add(UiKit.Text(_theme, TypeScale.Small, "Choose before the season ends. Estimates use your current division and wage budget."));
            foreach (Contracts.Decision estimate in estimates.OrderBy(d => d.Player.Id))
            {
                Player player = estimate.Player;
                string terms = FormattableString.Invariant($"Now {player.Wage:N0}k/week · Renewal {estimate.Wage:N0}k/week for {estimate.Years} season{(estimate.Years == 1 ? "" : "s")}");
                string forecast = estimate.Renew ? " · Auto would renew" : " · Auto would release";
                AddDecision(player, terms + forecast, new[] { "Auto", "Renew", "Release" },
                    (int)Contracts.Choice(club, player.Id), i => Contracts.SetChoice(club, player, (ContractChoice)i), "contract");
            }

            ShowDecisions(Shown.Contracts);
        }

        private void OpenTransferList()
        {
            CareerSession session = Career();
            Club club = session.World.Clubs.Single(c => c.Id == session.Club);
            ResetDecisionPage("Your transfer list");
            _decisionsScroll.Add(UiKit.Text(_theme, TypeScale.Small, "Offer players at their current value. You can withdraw them before a transfer window."));
            foreach (Player player in session.World.Players.Where(p => p.ClubId == club.Id && p.ContractYears > 0).OrderBy(p => p.Id))
            {
                string price = FormattableString.Invariant($"Value {Transfers.Value(player, club.Division):N0}k");
                AddDecision(player, price, new[] { "Unlisted", "For sale" }, club.TransferList.Contains(player.Id) ? 1 : 0, i =>
                {
                    if (i == 1) club.TransferList.Add(player.Id);
                    else club.TransferList.Remove(player.Id);
                }, "listing");
            }
            ShowDecisions(Shown.TransferList);
        }

        private void ResetDecisionPage(string title)
        {
            _decisionsPage.Title.text = title;
            _decisionRows.Clear();
            _decisionsScroll.Clear();
        }

        private void AddDecision(Player player, string detail, string[] options, int selected, Action<int> choose, string traceName)
        {
            _decisionsScroll.Add(Heading(player.FirstName + " " + player.LastName));
            _decisionsScroll.Add(UiKit.Text(_theme, TypeScale.Small, detail));
            var choices = UiKit.MakeSegmented(_ui, _theme, options, selected, i =>
            {
                choose(i);
                if (_trace) Log($"ELEVEN {traceName} player={player.Id} choice={options[i]}");
            });
            if (_trace) choices.Element.RegisterCallback<FocusInEvent>(e =>
            {
                UiKit.Raised option = choices.Segments.Find(r => r.Element == e.target);
                if (option != null) Log($"ELEVEN {traceName} focus player={player.Id} option={option.Element.name} ring={option.Focus.style.display.value}");
            });
            _decisionRows.Add(choices);
            _decisionsScroll.Add(choices.Element);
        }

        private void ShowDecisions(Shown page)
        {
            ShowPage(page);
            _decisionsScroll.scrollOffset = Vector2.zero;
            if (_ui.KeyboardFocus) DecisionFocusOrder()[0].Focus();
        }

        private void CloseDecisions()
        {
            UiKit.Action opener = _page == Shown.TransferList ? _marketTransferList : _marketContracts;
            ShowPage(Shown.Market);
            if (_ui.KeyboardFocus) opener.Element.Focus();
        }

        private List<VisualElement> DecisionFocusOrder()
        {
            var order = new List<VisualElement>();
            foreach (UiKit.Segmented row in _decisionRows)
                foreach (UiKit.Raised option in row.Segments) order.Add(option.Element);
            order.Add(_decisionsBack.Element);
            return order;
        }

        private void ReportDecisions(Func<UiKit.Raised, string> at)
        {
            string secondOption = _decisionRows.Count == 0 ? "0,0" : at(_decisionRows[0].Segments[1]);
            float min = DecisionFocusOrder().Min(e => Mathf.Min(e.worldBound.width, e.worldBound.height));
            if (_page == Shown.TransferList)
            {
                Log(FormattableString.Invariant($"ELEVEN transfer list shown count={_decisionRows.Count} offer={secondOption} back={at(_decisionsBack)} minTarget={min:F1}"));
                return;
            }
            Log(FormattableString.Invariant($"ELEVEN contracts shown count={_decisionRows.Count} renew={secondOption} back={at(_decisionsBack)} minTarget={min:F1}"));
        }
    }
}
