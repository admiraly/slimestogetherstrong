using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SRMultiplayer
{
    /// <summary>
    /// A screen of the mod's own: one column of texts, buttons and fields. Built from a copy of the game's Options screen, so it gets the
    /// game's panel, fonts, sounds and controller navigation.
    /// </summary>
    public abstract class ColumnScreen : BaseUI
    {
        // Canvas units: space kept for the title, and the margin round the content.
        private const float TitleSpace = 90, Margin = 30, ScreenEdge = 20;
        private const float MinWidth = 640, ColumnPadding = 24;
        private const float ReadSeconds = 0.5f;

        protected Transform m_Column;
        private Transform m_Templates;
        private Button m_ButtonTemplate;
        private TMP_Text m_LabelTemplate;
        private string m_State;
        private float m_SettledAt; // when what the player presses is meant for the page as it is now

        public static bool IsOpen { get; private set; }

        public static T Open<T>(GameObject optionsPrefab, string title) where T : ColumnScreen
        {
            var go = Instantiate(optionsPrefab);
            go.name = typeof(T).Name;
            // Immediately, so PauseMenu.WaitFor finds our BaseUI and not the one being removed.
            DestroyImmediate(go.GetComponent<OptionsUI>());
            var main = go.transform.Find("MainPanel");
            DestroyImmediate(main.Find("TabsPanel").gameObject);
            var content = main.Find("ContentPanel");
            var other = content.Find("OtherPanel");
            foreach (var child in content.Cast<Transform>().Where(c => c != other).ToList()) DestroyImmediate(child.gameObject);
            other.gameObject.SetActive(true);
            // The tab area is gone: let the content fill the window under the title.
            Stretch(content, Margin, TitleSpace);
            Stretch(other, 0, 0);
            Stretch(other.Find("MiscPanel"), 0, 0);

            var close = main.Find("CloseButton").GetComponent<Button>();
            var screen = go.AddComponent<T>();
            close.onClick = new Button.ButtonClickedEvent();
            close.onClick.AddListener(screen.Close);
            screen.Init(main.Find("Title").GetComponent<TMP_Text>(), title, other.Find("MiscPanel"));
            if (go.GetComponentInChildren<UIInputLocker>(true) == null) go.AddComponent<UIInputLocker>(); // so that the player stands still, also when it's opened without the pause menu
            return screen;
        }

        private static void Stretch(Transform t, float margin, float top)
        {
            var r = (RectTransform)t;
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(margin, margin);
            r.offsetMax = new Vector2(-margin, -top);
        }

        private void Init(TMP_Text title, string text, Transform column)
        {
            IsOpen = true;
            foreach (var x in title.GetComponents<XlateText>()) DestroyImmediate(x);
            title.text = text;
            m_Column = column;
            var layout = column.GetComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.padding = new RectOffset((int)ColumnPadding, (int)ColumnPadding, (int)ColumnPadding, (int)ColumnPadding);

            // Keep one button and one label to copy from, then clear the column.
            m_Templates = new GameObject("SRMP_Templates").transform;
            m_Templates.SetParent(transform, false);
            m_Templates.gameObject.SetActive(false);
            m_ButtonTemplate = Instantiate(column.Find("ResetProfileButton").gameObject, m_Templates).GetComponent<Button>();
            m_LabelTemplate = Instantiate(column.Find("TutorialsRow/Text").gameObject, m_Templates).GetComponent<TMP_Text>();
            foreach (var x in m_LabelTemplate.GetComponents<XlateText>()) DestroyImmediate(x);
            m_LabelTemplate.alignment = TextAlignmentOptions.Left;
            m_LabelTemplate.enableWordWrapping = true;

            Prepare();
            Rebuild();
        }

        /// <summary>Before the page is built for the first time.</summary>
        protected abstract void Prepare();

        /// <summary>Everything the page shows apart from typed text; the page is rebuilt when it changes.</summary>
        protected abstract string StateKey();

        /// <summary>Puts the page's texts, buttons and fields into the empty column.</summary>
        protected abstract void Fill();

        public override void OnDestroy()
        {
            IsOpen = false;
            base.OnDestroy();
        }

        public override void Update()
        {
            base.Update();
            // Never rebuild under a player who is typing: the field (and its caret) would be destroyed. A click needs the same button from its beginning to its end.
            if (StateKey() != m_State && !Typing() && !Input.GetMouseButton(0) && !Input.GetMouseButtonUp(0)) Rebuild();
            Refresh();
        }

        /// <summary>For what changes too often to build the page again each time.</summary>
        protected virtual void Refresh() { }

        /// <summary>Whether what the player presses now isn't meant for this page.</summary>
        protected virtual bool IsTooEarly => Time.realtimeSinceStartup < m_SettledAt;

        /// <summary>For another page: a controller starts at its top.</summary>
        protected static void Deselect()
        {
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        private bool Typing() => m_Column.GetComponentsInChildren<InputField>().Any(f => f.isFocused);

        private void Rebuild()
        {
            m_State = StateKey();
            var selected = EventSystem.current?.currentSelectedGameObject;
            string selectedName = selected != null && selected.transform.IsChildOf(m_Column) ? selected.name : null;
            foreach (var child in m_Column.Cast<Transform>().ToList()) DestroyImmediate(child.gameObject);
            Fill();

            LinkPage();
            var keep = selectedName == null ? null : m_Column.GetComponentsInChildren<Selectable>().FirstOrDefault(s => s.name == selectedName);
            // As in the game's own screens: with a pad, the input module selects InitSelected.Current when nothing is selected.
            var first = m_Column.GetComponentsInChildren<Selectable>().FirstOrDefault(s => s.IsActive());
            if (first != null) first.gameObject.AddComponent<InitSelected>();
            if (keep != null) EventSystem.current?.SetSelectedGameObject(keep.gameObject);
            else if (selectedName != null) m_SettledAt = Time.realtimeSinceStartup + ReadSeconds; // it changed by itself: another button is selected now
            FitWindow();
        }

        /// <summary>Sizes the window to the page, like the game's own small dialogs, instead of the Options screen's size.</summary>
        protected void FitWindow()
        {
            var column = (RectTransform)m_Column;
            LayoutRebuilder.ForceRebuildLayoutImmediate(column);
            var main = (RectTransform)column.parent.parent.parent; // MiscPanel / OtherPanel / ContentPanel / MainPanel
            main.anchorMin = main.anchorMax = new Vector2(0.5f, 0.5f);
            var canvas = ((RectTransform)main.root).rect;
            float width = Mathf.Max(MinWidth, LayoutUtility.GetPreferredWidth(column) + 2 * Margin);
            if (canvas.width > 0) width = Mathf.Min(width, canvas.width - ScreenEdge);
            main.sizeDelta = new Vector2(width, main.sizeDelta.y);
            LayoutRebuilder.ForceRebuildLayoutImmediate(column); // how high the texts are depends on how wide they can be
            float height = TitleSpace + LayoutUtility.GetPreferredHeight(column) + Margin;
            if (canvas.height > 0) height = Mathf.Min(height, canvas.height - ScreenEdge);
            main.sizeDelta = new Vector2(width, height);
        }

        /// <summary>
        /// Up and down move between the column's items; rows with several controls keep left and right inside the row.
        /// </summary>
        private void LinkPage()
        {
            var groups = m_Column.Cast<Transform>()
                .Select(c => c.GetComponentsInChildren<Selectable>(false).Where(s => s.IsActive()).ToList())
                .Where(g => g.Count > 0).ToList();
            for (int i = 0; i < groups.Count; i++)
            {
                var above = i > 0 ? groups[i - 1][0] : null;
                foreach (var s in groups[i])
                {
                    var nav = s.navigation;
                    nav.mode = Navigation.Mode.Explicit;
                    nav.selectOnUp = above;
                    nav.selectOnDown = i < groups.Count - 1 ? groups[i + 1][0] : null;
                    nav.selectOnLeft = nav.selectOnRight = null;
                    s.navigation = nav;
                }
            }
        }

        protected Button Button(string label, UnityAction onClick) =>
            NativeMultiplayerMenu.CloneButton(m_ButtonTemplate, m_Column, label, () => { if (!IsTooEarly) onClick(); });

        protected TMP_Text Text(string text)
        {
            var t = Instantiate(m_LabelTemplate.gameObject, m_Column).GetComponent<TMP_Text>();
            t.gameObject.SetActive(true);
            t.richText = false;
            t.text = text;
            return t;
        }

        protected Vector2 ButtonSize => ((RectTransform)m_ButtonTemplate.transform).rect.size;

        /// <summary>The column doesn't size its children, so anything new gets its size set here.</summary>
        protected static void Size(Transform t, float width, float height)
        {
            ((RectTransform)t).sizeDelta = new Vector2(width, height);
            var le = t.GetComponent<LayoutElement>() ?? t.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = height;
            le.flexibleHeight = 0;
        }
    }
}
