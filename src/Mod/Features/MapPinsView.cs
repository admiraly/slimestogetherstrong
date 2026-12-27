using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SRMultiplayer.Features
{
    /// <summary>
    /// Shows the pins on the game's map. The key for them places one where the mouse points, or in the middle of the screen with a controller,
    /// and takes away the one that is there already. So does clicking on a pin.
    /// </summary>
    public class MapPinsView : MonoBehaviour
    {
        private class Marker : MonoBehaviour, IPointerClickHandler
        {
            public int ID;

            public void OnPointerClick(PointerEventData click)
            {
                if (click.button == PointerEventData.InputButton.Left) MapPins.Remove(ID);
            }
        }

        private readonly Dictionary<int, RectTransform> m_Markers = new Dictionary<int, RectTransform>();
        private MapUI m_Map;
        private RectTransform m_Surface; // what the game's own markers are on, as large as the map's picture
        private Camera m_Camera;
        private GameObject m_Crosshair;
        private TMP_Text m_Hint;
        private int m_Shown = -1;
        private float m_Zoom;

        private void Awake()
        {
            m_Map = GetComponent<MapUI>();
            m_Surface = (RectTransform)m_Map.mapMarkerSection.transform;
            var canvas = GetComponent<Canvas>();
            m_Camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;

            m_Crosshair = NewImage("SlimesTogetherCrosshair", m_Map.scrollRect.transform, MapPinPictures.Crosshair).gameObject;
            ((RectTransform)m_Crosshair.transform).sizeDelta = new Vector2(36, 36);

            var label = m_Map.currentLocationNameText;
            m_Hint = Instantiate(label, m_Map.scrollRect.transform.parent, false);
            m_Hint.name = "SlimesTogetherMapHint";
            m_Hint.raycastTarget = false;
            m_Hint.enableWordWrapping = false;
            m_Hint.alignment = TextAlignmentOptions.BottomLeft;
            m_Hint.fontSize = label.fontSize * 0.8f;
            var place = m_Hint.rectTransform;
            place.anchorMin = place.anchorMax = place.pivot = Vector2.zero;
            place.anchoredPosition = new Vector2(50, 45);
        }

        private void Update()
        {
            bool byController = InputDirector.UsingGamepad(); // then there is no mouse pointer
            m_Crosshair.SetActive(byController);
            string key = Controls.KeyName(Controls.MapPin);
            m_Hint.text = key == null ? "" : $"<b>{key}</b>  Place or remove a pin";

            if (Controls.WasPressed(Controls.MapPin))
            {
                if (byController) PlaceOrRemove(Middle());
                else if (IsOnMap(Pointer)) PlaceOrRemove(Pointer);
            }
        }

        // After the game has moved and zoomed the map
        private void LateUpdate()
        {
            float zoom = m_Map.scrollRect.GetCurrentZoom();
            if (m_Shown == MapPins.Version && m_Zoom == zoom) return;
            m_Shown = MapPins.Version;
            m_Zoom = zoom;

            foreach (int gone in m_Markers.Keys.Where(id => !MapPins.All.ContainsKey(id)).ToList())
            {
                Destroy(m_Markers[gone].gameObject);
                m_Markers.Remove(gone);
            }
            float width = 0.9f * (zoom * m_Map.markerZoomSlopeOffset.x + m_Map.markerZoomSlopeOffset.y); // as the game sizes its own markers
            foreach (var pin in MapPins.All)
            {
                if (!m_Markers.TryGetValue(pin.Key, out var marker)) m_Markers.Add(pin.Key, marker = NewMarker(pin.Key, pin.Value));
                marker.sizeDelta = new Vector2(width, width * MapPinPictures.Pin(0).rect.height / MapPinPictures.Pin(0).rect.width);
            }
        }

        private void PlaceOrRemove(Vector2 screenPoint)
        {
            var there = m_Markers.Where(m => IsAt(m.Value, screenPoint)).ToList();
            if (there.Count > 0)
            {
                MapPins.Remove(there.OrderBy(m => (RectTransformUtility.WorldToScreenPoint(m_Camera, m.Value.TransformPoint(m.Value.rect.center)) - screenPoint).sqrMagnitude).First().Key);
                return;
            }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(m_Surface, screenPoint, m_Camera, out var at);
            at -= new Vector2(m_Surface.rect.xMin, m_Surface.rect.yMax);
            if (at.x >= 0 && at.x <= MapPins.MapSize.x && at.y <= 0 && at.y >= -MapPins.MapSize.y) MapPins.Place(at);
        }

        // A little around it counts too. Its tip is where it was placed, so doing the same again removes it
        private bool IsAt(RectTransform marker, Vector2 screenPoint)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(marker, screenPoint, m_Camera, out var at);
            var area = marker.rect;
            float margin = area.width * 0.2f;
            return new Rect(area.x - margin, area.y - margin, area.width + 2 * margin, area.height + 2 * margin).Contains(at);
        }

        private Vector2 Middle()
        {
            var view = m_Map.scrollRect.viewport;
            return RectTransformUtility.WorldToScreenPoint(m_Camera, view.TransformPoint(view.rect.center));
        }

        // And not on one of the map's buttons
        private bool IsOnMap(Vector2 screenPoint)
        {
            if (!RectTransformUtility.RectangleContainsScreenPoint(m_Map.scrollRect.viewport, screenPoint, m_Camera)) return false;
            var under = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = screenPoint }, under);
            return under.Count == 0 || under[0].gameObject.transform.IsChildOf(m_Map.scrollRect.transform);
        }

        private RectTransform NewMarker(int id, MapPins.Pin pin)
        {
            var image = NewImage("SlimesTogetherPin", m_Surface, MapPinPictures.Pin(pin.Player));
            image.raycastTarget = true;
            image.gameObject.AddComponent<Marker>().ID = id;
            var place = image.rectTransform;
            place.anchorMin = place.anchorMax = new Vector2(0, 1);
            place.pivot = new Vector2(0.5f, 0);
            place.anchoredPosition = new Vector2(pin.X, pin.Y);
            return place;
        }

        private static Image NewImage(string name, Transform parent, Sprite sprite)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.transform.SetParent(parent, false);
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

#if DEBUG
        internal static Vector2? TestPointer; // in screen pixels, in place of the mouse
        private static Vector2 Pointer => TestPointer ?? (Vector2)Input.mousePosition;

        internal string ForTests() => string.Join(" ", m_Markers.OrderBy(m => m.Key).Select(m => System.FormattableString.Invariant($"{m.Key}@{m.Value.anchoredPosition.x:0},{m.Value.anchoredPosition.y:0}")));

        /// <summary>Clicks on this pin with the mouse; false if something covers it.</summary>
        internal bool Click(int id)
        {
            var pin = m_Markers[id];
            var click = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, position = RectTransformUtility.WorldToScreenPoint(m_Camera, pin.TransformPoint(pin.rect.center)) };
            var under = new List<RaycastResult>();
            EventSystem.current.RaycastAll(click, under);
            ExecuteEvents.ExecuteHierarchy(under.Count == 0 ? pin.gameObject : under[0].gameObject, click, ExecuteEvents.pointerClickHandler);
            return under.Count == 0 || under[0].gameObject == pin.gameObject;
        }
#else
        private static Vector2 Pointer => Input.mousePosition;
#endif
    }
}
