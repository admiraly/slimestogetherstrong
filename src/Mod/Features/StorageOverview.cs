using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SRMultiplayer.Features
{
    /// <summary>Opens and closes the overview of everything in storage with its key.</summary>
    public class StorageOverview : MonoBehaviour
    {
        private void Update()
        {
            if (!Controls.WasPressed(Controls.Storage)) return;
            if (StorageScreen.Current != null)
            {
                if (!Controls.IsForMenus()) StorageScreen.Current.Close(); // the player may have it on a button that does something else in menus
            }
            // As for the game's map: not in a menu, and not while time flies
            else if (Globals.GameLoaded && SRInput.Instance.GetInputMode() == SRInput.InputMode.DEFAULT && !SRSingleton<SceneContext>.Instance.TimeDirector.IsFastForwarding()) StorageScreen.Open();
        }
    }

    /// <summary>
    /// What all silos and the refinery hold, and where. Only to look at. Built from a copy of the refinery's own screen, so it has the game's look,
    /// sounds and scrolling.
    /// </summary>
    public class StorageScreen : BaseUI
    {
        private const int Columns = 3;
        private const float CardWidth = 360, HeadHeight = 86, RefreshSeconds = 0.5f;

        public static StorageScreen Current { get; private set; }

        private static RefineryUI s_Original;

        private class Card
        {
            public GameObject Object;
            public Image Icon;
            public TMP_Text Name, Total, Places;
        }

        private GameObject m_CardOriginal;
        private Transform m_List;
        private readonly List<GameObject> m_Rows = new List<GameObject>();
        private readonly List<Card> m_Cards = new List<Card>();
        private float m_CardSpacing, m_NextRefresh;

        public static void Open()
        {
            if (s_Original == null) s_Original = Resources.FindObjectsOfTypeAll<RefineryUI>().First(ui => !ui.gameObject.scene.IsValid());

            // Built while inactive, so that the refinery's own script never runs
            var workshop = new GameObject("SlimesTogetherWorkshop");
            workshop.SetActive(false);
            var copy = Instantiate(s_Original.gameObject, workshop.transform, false);
            copy.name = "SlimesTogetherStorage";
            var screen = copy.AddComponent<StorageScreen>();
            screen.Build(copy.GetComponent<RefineryUI>());
            copy.transform.SetParent(null, false);
            Destroy(workshop);
        }

        private void Build(RefineryUI original)
        {
            Current = this;
            statusArea = original.statusArea;
            m_CardOriginal = original.inventoryEntryPrefab;
            m_List = original.inventoryGridPanel.transform;
            DestroyImmediate(original);

            var main = transform.Find("MainPanel");
            var title = main.Find("TitlePanel/Title");
            DestroyImmediate(title.GetComponent<XlateText>());
            title.GetComponent<TMP_Text>().text = "Storage";
            main.Find("TitlePanel/TitleIcon").GetComponent<Image>().sprite = SRSingleton<SceneContext>.Instance.PediaDirector.entryDict[PediaDirector.Id.SILO].icon;
            var close = main.Find("CloseButton").GetComponent<Button>();
            close.onClick = new Button.ButtonClickedEvent();
            close.onClick.AddListener(Close);

            // The original's cards are all of the same height. Here each row is as high as it needs to be, as an item can be in many places
            var grid = m_List.GetComponent<GridLayoutGroup>();
            var padding = grid.padding;
            var spacing = grid.spacing;
            float added = Columns * (CardWidth - grid.cellSize.x);
            DestroyImmediate(grid);
            var list = m_List.gameObject.AddComponent<VerticalLayoutGroup>();
            list.padding = padding;
            list.spacing = spacing.y;
            list.childForceExpandHeight = false;
            m_CardSpacing = spacing.x;
            foreach (string part in new[] { "TitlePanel", "MainBody", "MainBody/InventoryPanel", "MainBody/InventoryPanel/Content", "Status" }) Widen(main.Find(part).GetComponent<LayoutElement>(), added);
            m_List.parent.GetComponent<ScrollByMenuKeys>().scrollWithMainMenuKeysAlso = true; // there is nothing to select here
            Refresh();
        }

        private static void Widen(LayoutElement element, float by)
        {
            if (element.minWidth > 0) element.minWidth += by;
            if (element.preferredWidth > 0) element.preferredWidth += by;
        }

        public override void Update()
        {
            base.Update();
            if (Time.unscaledTime >= m_NextRefresh) Refresh(); // in multiplayer the world goes on behind it
        }

        public override void OnDestroy()
        {
            if (Current == this) Current = null;
            base.OnDestroy();
        }

        private void Refresh()
        {
            m_NextRefresh = Time.unscaledTime + RefreshSeconds;
            var items = Storage.Count();
            while (m_Cards.Count < items.Count) m_Cards.Add(NewCard(m_Cards.Count));
            for (int i = 0; i < m_Cards.Count; i++)
            {
                var card = m_Cards[i];
                card.Object.SetActive(i < items.Count);
                if (i % Columns == 0) m_Rows[i / Columns].SetActive(i < items.Count);
                if (i >= items.Count) continue;
                card.Icon.sprite = SRSingleton<GameContext>.Instance.LookupDirector.GetIcon(items[i].Id);
                card.Name.text = items[i].Name;
                card.Total.text = items[i].Total.ToString();
                card.Places.text = string.Join("\n", items[i].Places.Select(p => $"{p.Key}  <b>{p.Value}</b>"));
            }
            statusArea.text = items.Count == 0 ? "The silos and the refinery are empty." : "";
        }

#if DEBUG
        internal string ForTests() => statusArea.text + string.Join(" | ", m_Cards.Where(c => c.Object.activeInHierarchy).Select(c => $"{c.Name.text} {c.Total.text}: {c.Places.text.Replace("\n", ", ").Replace("<b>", "").Replace("</b>", "").Replace("  ", " ")}"));
#endif

        private Card NewCard(int index)
        {
            if (index % Columns == 0)
            {
                var row = new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                row.transform.SetParent(m_List, false);
                var layout = row.GetComponent<HorizontalLayoutGroup>();
                layout.spacing = m_CardSpacing;
                layout.childForceExpandWidth = layout.childForceExpandHeight = false;
                m_Rows.Add(row);
            }

            var card = Instantiate(m_CardOriginal, m_Rows[index / Columns].transform, false);
            var width = card.AddComponent<LayoutElement>();
            width.minWidth = width.preferredWidth = CardWidth;
            card.GetComponent<VerticalLayoutGroup>().childForceExpandHeight = false;
            card.transform.Find("Content").gameObject.AddComponent<LayoutElement>().preferredHeight = HeadHeight;
            var name = card.transform.Find("Content/Name");
            var total = Instantiate(name, name.parent, false);
            total.name = "Total";
            name.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            var places = card.transform.Find("CountsOuterPanel/CountsPanel/Counts").GetComponent<TMP_Text>();
            places.alignment = TextAlignmentOptions.Right;
            places.enableWordWrapping = false;
            var tab = card.transform.Find("CountsOuterPanel").GetComponent<HorizontalLayoutGroup>(); // as wide as what is in it
            tab.padding = new RectOffset();
            tab.childAlignment = TextAnchor.UpperRight;
            tab.childControlWidth = tab.childControlHeight = true;
            tab.childForceExpandWidth = tab.childForceExpandHeight = false;
            var result = new Card() { Object = card, Icon = card.transform.Find("Content/Icon").GetComponent<Image>(), Name = name.GetComponent<TMP_Text>(), Total = total.GetComponent<TMP_Text>(), Places = places };
            result.Total.fontStyle |= FontStyles.Bold;
            result.Total.enableWordWrapping = false;
            return result;
        }
    }
}
