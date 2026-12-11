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
        private UiKit.Surface _contractsPage;
        private ScrollView _contractsScroll;
        private UiKit.Action _marketContracts, _contractsBack;
        private readonly List<UiKit.Segmented> _contractRows = new List<UiKit.Segmented>();

        private void BuildContractsPage()
        {
            _contractsPage = Page("Contracts page", "Expiring contracts");
            _contractsScroll = UiKit.MakeScroll();
            _contractsScroll.style.flexShrink = 1;
            _contractsScroll.style.minHeight = 0;
            _contractsScroll.contentContainer.style.paddingLeft = _contractsScroll.contentContainer.style.paddingRight = Spacing.S;
            _contractsScroll.contentContainer.style.paddingTop = _contractsScroll.contentContainer.style.paddingBottom = Spacing.S;
            _contractsPage.Content.Add(_contractsScroll);
            _contractsBack = UiKit.MakeAction(_ui, _theme, ActionRole.Navigation, "Back", CloseContracts);
            _contractsPage.Actions.Add(_contractsBack.Element);
            _contractsPage.Element.style.display = DisplayStyle.None;
            _scrim.Add(_contractsPage.Element);
            _contractsPage.Body.RegisterCallback<GeometryChangedEvent>(_ => Report());
        }

        private void OpenContracts()
        {
            CareerSession session = Career();
            Club club = session.World.Clubs.Single(c => c.Id == session.Club);
            List<Contracts.Decision> estimates = Contracts.Plan(session.World, club, club.Division, false);
            _contractRows.Clear();
            _contractsScroll.Clear();
            if (estimates.Count == 0)
                _contractsScroll.Add(Heading("No contracts expire this season."));
            else
                _contractsScroll.Add(UiKit.Text(_theme, TypeScale.Small, "Choose before the season ends. Estimates use your current division and wage budget."));
            foreach (Contracts.Decision estimate in estimates.OrderBy(d => d.Player.Id))
            {
                Player player = estimate.Player;
                _contractsScroll.Add(Heading(player.FirstName + " " + player.LastName));
                string terms = FormattableString.Invariant($"Now {player.Wage:N0}k/week · Renewal {estimate.Wage:N0}k/week for {estimate.Years} season{(estimate.Years == 1 ? "" : "s")}");
                _contractsScroll.Add(UiKit.Text(_theme, TypeScale.Small, terms + (estimate.Renew ? " · Auto would renew" : " · Auto would release")));
                var choices = UiKit.MakeSegmented(_ui, _theme, new[] { "Auto", "Renew", "Release" },
                    (int)Contracts.Choice(club, player.Id), i =>
                    {
                        Contracts.SetChoice(club, player, (ContractChoice)i);
                        if (_trace) Log($"ELEVEN contract player={player.Id} choice={Contracts.Choice(club, player.Id)}");
                    });
                if (_trace) choices.Element.RegisterCallback<FocusInEvent>(e =>
                {
                    UiKit.Raised option = choices.Segments.Find(r => r.Element == e.target);
                    if (option != null) Log($"ELEVEN contract focus player={player.Id} option={option.Element.name} ring={option.Focus.style.display.value}");
                });
                _contractRows.Add(choices);
                _contractsScroll.Add(choices.Element);
            }

            ShowPage(Shown.Contracts);
            _contractsScroll.scrollOffset = Vector2.zero;
            if (_ui.KeyboardFocus) ContractsFocusOrder()[0].Focus();
        }

        private void CloseContracts()
        {
            ShowPage(Shown.Market);
            if (_ui.KeyboardFocus) _marketContracts.Element.Focus();
        }

        private List<VisualElement> ContractsFocusOrder()
        {
            var order = new List<VisualElement>();
            foreach (UiKit.Segmented row in _contractRows)
                foreach (UiKit.Raised option in row.Segments) order.Add(option.Element);
            order.Add(_contractsBack.Element);
            return order;
        }

        private void ReportContracts(Func<UiKit.Raised, string> at)
        {
            string renew = _contractRows.Count == 0 ? "0,0" : at(_contractRows[0].Segments[1]);
            float min = ContractsFocusOrder().Min(e => Mathf.Min(e.worldBound.width, e.worldBound.height));
            Log(FormattableString.Invariant($"ELEVEN contracts shown count={_contractRows.Count} renew={renew} back={at(_contractsBack)} minTarget={min:F1}"));
        }
    }
}
