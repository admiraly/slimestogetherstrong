using System.Collections.Generic;
using System.Linq;
using InControl;
using SRMultiplayer.Networking;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SRMultiplayer.Features
{
    /// <summary>
    /// The buttons on the map that take the player home and to the other players. Each can also be pressed with a key. With several others there,
    /// that key is for the one nearest to the middle of the map's view.
    /// </summary>
    public class TeleportButtons : MonoBehaviour
    {
        private class Choice
        {
            public byte? Friend; // null: home
            public Button Button;
            public TMP_Text Text;
            public LayoutElement Size;
        }

        private readonly List<Choice> m_Choices = new List<Choice>(); // the last one is home
        private MapUI m_Map;
        private RectTransform m_Column;

        private void Awake()
        {
            m_Map = GetComponent<MapUI>();
            m_Column = new GameObject("SlimesTogetherTeleports", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter)).GetComponent<RectTransform>();
            m_Column.SetParent(m_Map.scrollRect.transform.parent, false);
            m_Column.anchorMin = m_Column.anchorMax = m_Column.pivot = new Vector2(1, 0);
            m_Column.anchoredPosition = new Vector2(-50, 45);
            var layout = m_Column.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 12;
            layout.childAlignment = TextAnchor.LowerRight;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            var fitter = m_Column.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        private void Update()
        {
            var friends = Globals.Players.Values.Where(p => !p.IsLocal && p.HasLoaded).OrderBy(p => Ai.AiStatus.IsAi(p)).ThenBy(p => p.ID).Select(p => (byte?)p.ID).ToList();
            var all = friends.Append(null);
            if (!m_Choices.Select(c => c.Friend).SequenceEqual(all))
            {
                foreach (var choice in m_Choices) Destroy(choice.Button.gameObject);
                m_Choices.Clear();
                m_Choices.AddRange(all.Select(NewChoice));
            }

            var nearest = friends.Count > 1 ? friends.OrderBy(FromMiddle).First() : friends.FirstOrDefault();
            foreach (var choice in m_Choices)
            {
                var action = choice.Friend == null ? Controls.TeleportHome : choice.Friend == nearest ? Controls.TeleportToFriend : null;
                string obstacle = Teleport.Obstacle(choice.Friend);
                string key = action == null || obstacle != null ? null : Controls.KeyName(action);
                choice.Button.interactable = obstacle == null;
                choice.Text.text = (key == null ? "" : key + "   ") + (obstacle ?? (choice.Friend == null ? "Teleport home" : "Teleport to " + Globals.Players[choice.Friend.Value].Username));
                choice.Size.preferredWidth = choice.Text.preferredWidth + 60;
            }

            // Both asked for in every frame, so that neither misses its key going down
            bool home = Controls.WasPressed(Controls.TeleportHome), friend = Controls.WasPressed(Controls.TeleportToFriend);
            if (home) Choose(null);
            else if (friend && nearest != null) Choose(nearest);
        }

        private float FromMiddle(byte? friend)
        {
            var marker = Globals.Players[friend.Value].PlayerObj.GetComponent<NetworkPlayerDisplayOnMap>().GetMarker();
            var view = m_Map.scrollRect.viewport;
            return marker.gameObject.activeSelf ? ((Vector2)view.InverseTransformPoint(marker.transform.position) - view.rect.center).sqrMagnitude : float.MaxValue; // not on the map
        }

        private void Choose(byte? friend)
        {
            if (Teleport.Obstacle(friend) != null) return;
            Teleport.Instance.Go(friend);
            m_Map.Close();
        }

        private Choice NewChoice(byte? friend)
        {
            var button = Instantiate(SRSingleton<GameContext>.Instance.UITemplates.teleportButtonPrefab, m_Column, false).GetComponent<Button>();
            button.name = "SlimesTogetherTeleport";
            button.navigation = new Navigation() { mode = Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                EventSystem.current.SetSelectedGameObject(null); // or the menu keys would press it again when the map is next open
                Choose(friend);
            });
            var text = button.GetComponentInChildren<TMP_Text>();
            text.richText = false; // names come from the network
            text.enableWordWrapping = false;
            var size = button.gameObject.AddComponent<LayoutElement>();
            size.preferredHeight = 64;
            return new Choice() { Friend = friend, Button = button, Text = text, Size = size };
        }

#if DEBUG
        internal string ForTests() => string.Join(" | ", m_Choices.Select(c => (c.Button.interactable ? "" : "off: ") + c.Text.text));

        /// <summary>Clicks on the button with this number; false if something covers it.</summary>
        internal bool Click(int number)
        {
            var canvas = GetComponent<Canvas>();
            var button = (RectTransform)m_Choices[number].Button.transform;
            var click = new PointerEventData(EventSystem.current)
            {
                button = PointerEventData.InputButton.Left,
                position = RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, button.TransformPoint(button.rect.center))
            };
            var under = new List<RaycastResult>();
            EventSystem.current.RaycastAll(click, under);
            if (under.Count == 0 || !under[0].gameObject.transform.IsChildOf(button)) return false;
            ExecuteEvents.ExecuteHierarchy(under[0].gameObject, click, ExecuteEvents.pointerClickHandler);
            return true;
        }
#endif
    }
}
