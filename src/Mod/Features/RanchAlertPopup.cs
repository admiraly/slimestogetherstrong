using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SRMultiplayer.Features
{
    /// <summary>
    /// Shows a ranch alert the way the game announces new mail. Built from a copy of that announcement, and waits its turn among the game's own.
    /// </summary>
    public class RanchAlertPopup : MonoBehaviour, PopupDirector.Popup
    {
        private const float Seconds = 6, TooLateAfterSeconds = 60;

        private PopupDirector m_Director;
        private float m_End;

        private void Awake()
        {
            m_End = Time.time + Seconds;
            m_Director = SRSingleton<SceneContext>.Instance.PopupDirector;
            m_Director.PopupActivated(this);
        }

        private void Update()
        {
            if (Time.time >= m_End) Destroyer.Destroy(gameObject, "RanchAlertPopup.Update");
        }

        private void OnDestroy()
        {
            m_Director.PopupDeactivated(this);
        }

        public bool ShouldClear() => false;

        public class Creator : PopupDirector.PopupCreator
        {
            private readonly RanchAlerts.Kind m_Kind;
            private readonly int m_Part;
            private readonly Identifiable.Id m_Id;
            private readonly float m_Raised = Time.unscaledTime;

            public Creator(RanchAlerts.Kind kind, int part, Identifiable.Id id)
            {
                m_Kind = kind;
                m_Part = part;
                m_Id = id;
            }

            public override bool ShouldClear() => Time.unscaledTime - m_Raised > TooLateAfterSeconds;

            public override bool Equals(object other) => other is Creator creator && (creator.m_Kind, creator.m_Part, creator.m_Id).Equals((m_Kind, m_Part, m_Id));

            public override int GetHashCode() => (m_Kind, m_Part, m_Id).GetHashCode();

            public override void Create()
            {
                // Built while inactive, so that the mail's own script never runs
                var workshop = new GameObject("SlimesTogetherWorkshop");
                workshop.SetActive(false);
                var popup = Instantiate(SRSingleton<GameContext>.Instance.UITemplates.mailPrefab, workshop.transform, false);
                popup.name = "SlimesTogetherRanchAlert";
                DestroyImmediate(popup.GetComponent<MailPopupUI>());

                var main = popup.transform.Find("UIContainer/MainPanel");
                main.Find("EntryImage").GetComponent<Image>().sprite = Icon();
                Write(main.Find("AnnounceHeader"), "Ranch Alert!");
                Write(main.Find("IntroPanel/Intro"), Text());
                Write(main.Find("Hint"), RanchParts.NameOf(m_Part));

                popup.AddComponent<RanchAlertPopup>();
                popup.transform.SetParent(null, false);
                Destroy(workshop);
            }

            private static void Write(Transform label, string text)
            {
                var translated = label.GetComponent<XlateText>();
                if (translated != null) DestroyImmediate(translated);
                label.GetComponent<TMP_Text>().text = text;
            }

            private string Text()
            {
                switch (m_Kind)
                {
                    case RanchAlerts.Kind.DroneEmpty: return "A drone's battery is empty";
                    case RanchAlerts.Kind.SlimeEscaped: return $"{Identifiable.GetName(m_Id)} escaped its corral";
                    default: return "A Tarr is on the ranch";
                }
            }

            private Sprite Icon()
            {
                var lookup = SRSingleton<GameContext>.Instance.LookupDirector;
                switch (m_Kind)
                {
                    case RanchAlerts.Kind.DroneEmpty: return lookup.GetGadgetDefinition(Gadget.Id.DRONE).icon;
                    case RanchAlerts.Kind.SlimeEscaped when Identifiable.IsLargo(m_Id): // the game has no pictures of single largos
                        return SRSingleton<SceneContext>.Instance.PediaDirector.entryDict[PediaDirector.Id.LARGO_SLIME].icon;
                    case RanchAlerts.Kind.SlimeEscaped: return lookup.GetIcon(m_Id);
                    default: return lookup.GetIcon(Identifiable.Id.TARR_SLIME);
                }
            }
        }
    }
}
