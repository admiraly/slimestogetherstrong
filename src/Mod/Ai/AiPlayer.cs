using System;
using SRMultiplayer.Packets;
using UnityEngine;

namespace SRMultiplayer.Ai
{
    /// <summary>The AI player itself, in its own copy of the game: does what it was last asked for, and tells everyone what that is.</summary>
    public class AiPlayer : MonoBehaviour
    {
        public static AiPlayer Instance { get; private set; }

        private Job m_Job;
        private Order m_Order;
        private int m_Number; // of the last order
        private string m_Doing = "", m_Told;
        private bool m_Awake;

        private void Awake()
        {
            Instance = this;
            enabled = AiGame.Active;
        }

        /// <summary>What everyone sees it is doing. Empty: waiting for something to do.</summary>
        internal static void Say(string doing)
        {
#if DEBUG
            if (doing != Instance.m_Doing) SRMP.Log("says: " + doing, "AI");
#endif
            Instance.m_Doing = doing;
        }

        /// <summary>What the players should know once it has stopped, if anything: why it didn't do all of it, for example.</summary>
        internal static string Conclusion { get; set; }

        internal void OnOrder(PacketAiOrder order)
        {
            if (!AiGame.Active) return;
            SRMP.Log($"Asked by player {order.Player}: {(Order)order.Order} {order.Where} {order.Item} {order.Count}", "AI");
            Begin((Order)order.Order, Tasks.For(order), order.Number);
        }

        private void Begin(Order order, System.Collections.IEnumerator steps, int number = 0)
        {
            Hands.ReleaseAll();
            if (Globals.GameLoaded) Features.Teleport.Instance.Cancel(); // or the last job's would still take it away
            m_Order = order;
            m_Number = number;
            m_Doing = "";
            Conclusion = null;
            m_Told = null;
            m_Job = steps == null ? null : new Job(steps);
        }

#if DEBUG
        internal void BeginForTests(System.Collections.IEnumerator steps) => Begin(Order.Wait, steps);
#endif

        /// <summary>It fell into the slime sea, or would be knocked out in another way: it starts again from home, with everything it has.</summary>
        internal void OnKnockedOut()
        {
            SRMP.Log($"Knocked out at {Body.Position}, going home", "AI");
            Features.Teleport.Instance.ArriveHome();
        }

        private void Update()
        {
            if (!Globals.GameLoaded || !Globals.ClientLoaded)
            {
                if (m_Awake) Begin(Order.Wait, null);
                m_Awake = false;
                return;
            }
            if (!m_Awake) Body.Awake();
            m_Awake = true;

            if (SRInput.Instance.GetInputMode() != SRInput.InputMode.DEFAULT) // time flies, for example
            {
                Hands.ReleaseAll();
                return;
            }
            try
            {
                Body.Update(Time.deltaTime);
                if (m_Job != null && !m_Job.Continue(Time.deltaTime)) End();
            }
            catch (Exception e)
            {
                SRMP.Log($"{m_Order} failed: {e}", "AI");
                Conclusion = "Something went wrong, so I stopped";
                End();
            }
            Tell();
        }

        /// <summary>The job is done, or can't go on.</summary>
        private void End()
        {
            m_Doing = Conclusion ?? "";
            SRMP.Log($"{m_Order} ended: {(m_Doing.Length > 0 ? m_Doing : "done")}", "AI");
            Hands.ReleaseAll();
            m_Job = null;
            m_Order = Order.Wait;
        }

        private void Tell()
        {
            string now = (byte)m_Order + m_Doing;
            if (now == m_Told) return;
            m_Told = now;
            new PacketAiState() { Number = m_Number, Order = (byte)m_Order, Doing = m_Doing }.Send();
        }
    }
}
