using System.Collections.Generic;
using System.Linq;
using SRMultiplayer.Features;
using SRMultiplayer.Networking;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

namespace SRMultiplayer.Ai
{
    /// <summary>Opens and closes the AI player's menu with its key.</summary>
    public class AiMenu : MonoBehaviour
    {
        public const string Label = "AI Player";

        public static ColumnScreen Open() => ColumnScreen.Open<AiScreen>(SRSingleton<PauseMenu>.Instance.optionsUI, Label);

        private void Update()
        {
            if (!Controls.WasPressed(Controls.AiPlayer)) return;
            if (AiScreen.Current != null)
            {
                if (!Controls.IsForMenus()) AiScreen.Current.Close(); // the player may have it on a button that does something else in menus
            }
            // As for the game's map: not in a menu, and not while time flies
            else if (Globals.GameLoaded && SRInput.Instance.GetInputMode() == SRInput.InputMode.DEFAULT && !SRSingleton<SceneContext>.Instance.TimeDirector.IsFastForwarding()) Open();
        }
    }

    /// <summary>Where the players bring the AI player here, tell it what to do and send it away.</summary>
    public class AiScreen : ColumnScreen
    {
        private enum Page { Home, Ranch, Feed, Corrals, Wild, Areas, Kinds, Items, Amount }

        /// <summary>A corral with slimes in it, for choosing which ones to feed.</summary>
        private class Corral
        {
            public string Id, Slimes;
            public int Part; // of the ranch
        }

        /// <summary>What it can bring, by kind.</summary>
        private static readonly KeyValuePair<string, System.Func<Identifiable.Id, bool>>[] s_Kinds =
        {
            new KeyValuePair<string, System.Func<Identifiable.Id, bool>>("Plorts", Identifiable.IsPlort),
            new KeyValuePair<string, System.Func<Identifiable.Id, bool>>("Fruit", Identifiable.IsFruit),
            new KeyValuePair<string, System.Func<Identifiable.Id, bool>>("Vegetables", Identifiable.IsVeggie),
            new KeyValuePair<string, System.Func<Identifiable.Id, bool>>("Chickens", Identifiable.IsAnimal),
            new KeyValuePair<string, System.Func<Identifiable.Id, bool>>("Slimes", Identifiable.IsSlime),
            new KeyValuePair<string, System.Func<Identifiable.Id, bool>>("Other things", id => !s_Kinds.Take(OtherKind).Any(kind => kind.Value(id)))
        };
        private const int OtherKind = 5; // its place there

        private static readonly int[] s_Amounts = { 1, 5, 10, 20, 50, WildTasks.MostToBring };

        private const int ItemsOnPage = 7;
        private const float GordoWithin = 40; // metres from the player
        private const int KindsNamed = 2, LongestSlimes = 42; // of the slimes in a corral, and how many letters a button has room for
        private const float HighestSlime = 15; // metres above the plot

        // Chosen for as long as the players are in this world
        private static bool s_Sells;
        private static readonly HashSet<string> s_LeftOut = new HashSet<string>(); // the corrals not to feed

        private Page m_Page;
        private int m_Part;
        private List<Corral> m_Corrals = new List<Corral>();
        private List<Identifiable.Id> m_Items = new List<Identifiable.Id>(); // all it can bring, by name
        private Dictionary<Identifiable.Id, int> m_InSilos = new Dictionary<Identifiable.Id, int>();
        private int m_Kind, m_FirstItem;
        private Identifiable.Id m_Item;
        private TMP_Text m_Doing;
        private bool m_IsNew = true; // the key that opened it is still down

        public static AiScreen Current { get; private set; }

        internal static void Forget()
        {
            s_Sells = false;
            s_LeftOut.Clear();
        }

        protected override void Prepare() => Current = this;

        protected override void Refresh()
        {
            m_IsNew &= Controls.IsHeld(Controls.AiPlayer) || Controls.WasReleased(Controls.AiPlayer);
            if (m_Doing == null || m_Doing.text == Doing) return;
            m_Doing.text = Doing;
            FitWindow();
        }

        protected override bool IsTooEarly => m_IsNew || base.IsTooEarly;

        private static string Doing => AiStatus.Doing.Length > 0 ? AiStatus.Doing : "Waiting for something to do";

        public override void OnDestroy()
        {
            if (Current == this) Current = null;
            base.OnDestroy();
        }

        public override void OnCancelPressed()
        {
            if (m_Page == Page.Home) base.OnCancelPressed();
            else Show(Before(m_Page));
        }

        /// <summary>The page that leads to this one.</summary>
        private static Page Before(Page page)
        {
            switch (page)
            {
                case Page.Feed: return Page.Ranch;
                case Page.Corrals: return Page.Feed;
                case Page.Areas: case Page.Kinds: return Page.Wild;
                case Page.Items: return Page.Kinds;
                case Page.Amount: return Page.Items;
                default: return Page.Home;
            }
        }

        protected override string StateKey() => string.Join("|", AiStatus.State, AiStatus.Order, AiStatus.State == AiState.Here ? null : AiStatus.Doing, Globals.IsMultiplayer, m_Page, s_Sells, s_LeftOut.Count, m_FirstItem, m_Page == Page.Wild ? GordoHere()?.Gordo.GetEatenCount() : null);

        /// <summary>Switches page; it is built in the next frame, so that a button never destroys itself.</summary>
        private void Show(Page page)
        {
            m_Page = page;
            if (page == Page.Feed) m_Corrals = Corrals();
            if (page == Page.Kinds)
            {
                m_Items = Wild.Kinds().OrderBy(id => Identifiable.GetName(id), System.StringComparer.CurrentCulture).ToList();
                m_InSilos = Storage.InSilos();
                m_FirstItem = 0;
            }
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null); // a controller starts at the top again
        }

        protected override void Fill()
        {
            switch (AiStatus.State)
            {
                case AiState.Coming:
                    m_Page = Page.Home;
                    Text("The AI player is on its way. Its copy of the game has to start first.");
                    Button("Cancel", () => AiStatus.Ask(Order.SendAway));
                    break;
                case AiState.Here:
                    switch (m_Page)
                    {
                        case Page.Ranch: RanchPage(); break;
                        case Page.Feed: FeedPage(); break;
                        case Page.Corrals: CorralsPage(); break;
                        case Page.Wild: WildPage(); break;
                        case Page.Areas: AreasPage(); break;
                        case Page.Kinds: KindsPage(); break;
                        case Page.Items: ItemsPage(); break;
                        case Page.Amount: AmountPage(); break;
                        default: HomePage(); break;
                    }
                    break;
                default:
                    m_Page = Page.Home;
                    if (AiStatus.State == AiState.Failed) Text($"The AI player isn't here: {AiStatus.Doing}.");
                    Text(Globals.IsClient
                        ? "The AI player helps you both. It runs as a second, hidden copy of the game on the host's PC."
                        : "The AI player helps you. It runs as a second, hidden copy of the game on this PC, which needs memory and processor time of its own.");
                    if (!Globals.IsMultiplayer) Text("While it is here, the game goes on when you open a menu, and there are no achievements, as in multiplayer.");
                    Button("Add the AI player", () => AiStatus.Ask(Order.Call));
                    break;
            }
        }

        private void HomePage()
        {
            m_Doing = Text(Doing);
            Task("Follow me and help", Order.Follow);
            Task("Come to me", Order.Come);
            Task("Go home", Order.GoHome);
            Task(AiStatus.Order == Order.Wait ? "Wait here" : "Stop and wait here", Order.Wait);
            Button("Work on the ranch", () => Show(Page.Ranch));
            Button("Go out into the wild", () => Show(Page.Wild));
            Button("Send the AI player away", () => AiStatus.Ask(Order.SendAway));
        }

        private void RanchPage()
        {
            string plorts = s_Sells ? Errands.SellPlorts : "";
            Text("What it can do on the ranch:");
            Task("Do all of this, over and over", Order.RunRanch, plorts);
            Task("Collect plorts", Order.Plorts, plorts);
            Button("Feed the slimes", () => Show(Page.Feed));
            Task("Harvest the gardens", Order.Harvest);
            Task("Collect the extra chickens", Order.Chickens);
            Task("Clear up and bring slimes back", Order.ClearUp, plorts);
            PlortsChoice();
            Back();
        }

        private void PlortsChoice() => Choice("Sells", s_Sells ? "Plorts: sell them" : "Plorts: store them in the silos", () => s_Sells = !s_Sells);

        private void Back() => Button("Back", () => Show(Before(m_Page)));

        private void FeedPage()
        {
            Text(m_Corrals.Count > 0 ? "It feeds the slimes in:" : "There are no slimes in the corrals.");
            foreach (var part in m_Corrals.GroupBy(c => c.Part).OrderBy(p => p.Key))
            {
                int all = part.Count(), chosen = part.Count(IsChosen);
                Button($"{RanchParts.NameOf(part.Key)}: {(chosen == all ? "all corrals" : chosen == 0 ? "no corral" : $"{chosen} of {all} corrals")}", () =>
                {
                    m_Part = part.Key;
                    Show(Page.Corrals);
                });
            }
            var ids = m_Corrals.Where(IsChosen).Select(c => c.Id).ToList();
            if (ids.Count > 0) Task("Feed them", Order.Feed, ids.Count == m_Corrals.Count ? "" : string.Join(",", ids));
            Back();
        }

        private void CorralsPage()
        {
            Text($"{RanchParts.NameOf(m_Part)}: which slimes should it feed?");
            foreach (var corral in m_Corrals.Where(c => c.Part == m_Part))
            {
                Choice(corral.Id, $"{(IsChosen(corral) ? "Feed" : "Leave out")}: {corral.Slimes}", () =>
                {
                    if (!s_LeftOut.Remove(corral.Id)) s_LeftOut.Add(corral.Id);
                });
            }
            Back();
        }

        // ---------------------------------------------------------------- in the wild

        private void WildPage()
        {
            Text("What it can do in the wild, wherever you have been already:");
            Button("Bring me something", () => Show(Page.Kinds));
            Button("Collect all there is in an area", () => Show(Page.Areas));
            var gordo = GordoHere();
            if (gordo != null) Task($"Feed the {WildTasks.NameOf(gordo.Gordo)} here until it pops ({gordo.Gordo.GetEatenCount()} of {gordo.Gordo.GetTargetCount()})", Order.FeedGordo, gordo.ID);
            else Text("Go near a gordo to have it fed.");
            Back();
        }

        /// <summary>The gordo that the player is at, or null.</summary>
        private static NetworkGordo GordoHere() => WildTasks.NearestGordo(SRSingleton<SceneContext>.Instance.Player.transform.position, GordoWithin);

        private void AreasPage()
        {
            Text("Where should it collect the fruit, vegetables, plorts and crafting materials?");
            foreach (var area in Wild.Areas) Task(Wild.NameOf(area), Order.Collect, s_Sells ? Errands.SellPlorts : "", (int)area);
            PlortsChoice();
            Back();
        }

        private void KindsPage()
        {
            Text("What should it bring?");
            for (int i = 0; i < s_Kinds.Length; i++)
            {
                int kind = i;
                if (!m_Items.Any(s_Kinds[kind].Value)) continue;
                Button(s_Kinds[kind].Key, () =>
                {
                    m_Kind = kind;
                    m_FirstItem = 0;
                    Show(Page.Items);
                });
            }
            Back();
        }

        private void ItemsPage()
        {
            Text("What should it bring?");
            var items = m_Items.Where(s_Kinds[m_Kind].Value).ToList();
            foreach (var id in items.Skip(m_FirstItem).Take(ItemsOnPage))
            {
                Button(Identifiable.GetName(id) + (m_InSilos.TryGetValue(id, out int count) ? $" ({count} in the silos)" : ""), () =>
                {
                    m_Item = id;
                    Show(Page.Amount);
                });
            }
            if (items.Count > ItemsOnPage) Button("More", () => m_FirstItem = m_FirstItem + ItemsOnPage < items.Count ? m_FirstItem + ItemsOnPage : 0);
            Back();
        }

        private void AmountPage()
        {
            Text($"{Identifiable.GetName(m_Item)}: how many?");
            foreach (int amount in s_Amounts) Task(amount.ToString(), Order.Bring, "", amount, m_Item);
            Back();
        }

        private static bool IsChosen(Corral corral) => !s_LeftOut.Contains(corral.Id);

        /// <summary>All corrals with slimes, also those far away from here.</summary>
        private static List<Corral> Corrals()
        {
            var slimes = Globals.Actors.Values.Where(actor => actor != null && !actor.IsUsedUp && Identifiable.IsSlime((Identifiable.Id)actor.Ident)).ToList();
            var corrals = new List<Corral>();
            foreach (var entry in SRSingleton<SceneContext>.Instance.GameModel.AllLandPlots().OrderBy(p => p.Key, System.StringComparer.Ordinal))
            {
                var plot = entry.Value.typeId == LandPlot.Id.CORRAL && entry.Value.gameObj != null ? entry.Value.gameObj.GetComponentInChildren<LandPlot>(true) : null;
                if (plot == null) continue;
                var kinds = slimes.Where(s => Mathf.Abs(s.transform.position.y - plot.transform.position.y) < HighestSlime && Ranch.IsOn(plot, s.transform.position))
                    .GroupBy(s => (Identifiable.Id)s.Ident).OrderByDescending(kind => kind.Count()).ToList();
                if (kinds.Count == 0) continue;
                string Named(int most) => string.Join(", ", kinds.Take(most).Select(kind => $"{kind.Count()} {Identifiable.GetName(kind.Key)}")) + (kinds.Count > most ? " and others" : "");
                corrals.Add(new Corral()
                {
                    Id = entry.Key,
                    Part = RanchParts.Of(plot.gameObject),
                    Slimes = Named(KindsNamed).Length <= LongestSlimes ? Named(KindsNamed) : Named(1)
                });
            }
            return corrals;
        }

        /// <summary>The menu closes, so that the player can watch. It stays selected when what it says changes.</summary>
        private void Task(string label, Order order, string where = "", int count = 0, Identifiable.Id item = Identifiable.Id.NONE) => Choice($"{order} {count}", label, () =>
        {
            AiStatus.Ask(order, where, item, count);
            Close();
        });

        /// <summary>A button that changes what it says. By its own name it stays selected.</summary>
        private void Choice(string name, string label, UnityAction change) => Button(label, change).name = name;
    }
}
