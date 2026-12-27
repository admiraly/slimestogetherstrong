using Lidgren.Network;
using System;
using System.Threading;

namespace SRMultiplayer.Networking
{
    /// <summary>
    /// Asks the router to open the hosting port (UPnP) and keeps it open until stopped. Routers can take seconds
    /// to answer, so everything runs on its own thread.
    /// </summary>
    public sealed class PortMapper
    {
        public enum MappingStatus
        {
            Off,
            Trying,
            Open,
            Failed
        }

        private const int LeaseSeconds = 3600;
        private static readonly TimeSpan RenewEvery = TimeSpan.FromMinutes(30);

        private readonly NetUPnP m_UPnP;
        private readonly int m_Port;
        private readonly PortMapper m_Previous;
        private readonly ManualResetEvent m_Stop = new ManualResetEvent(false);
        private readonly Thread m_Thread;
        private volatile MappingStatus m_Status = MappingStatus.Trying;
        private volatile string m_PublicAddress;

        public MappingStatus Status => m_Status;
        public string PublicAddress => m_PublicAddress;

        /// <param name="previous">The mapper of the last hosting session, which may still be closing the same port.</param>
        public PortMapper(NetUPnP upnp, int port, PortMapper previous)
        {
            m_UPnP = upnp;
            m_Port = port;
            m_Previous = previous;
            m_Thread = new Thread(Run) { IsBackground = true, Name = "Port mapping" };
            m_Thread.Start();
        }

        /// <summary>Closes the port in the background. Returns at once.</summary>
        public void Stop() => m_Stop.Set();

        /// <summary>Waits until the port is closed, for when the game is about to exit.</summary>
        public void WaitUntilClosed(TimeSpan timeout) => m_Thread.Join(timeout);

        private void Run()
        {
            try
            {
                m_Previous?.m_Thread.Join();
                // Lidgren gives the router 6 seconds to answer discovery.
                for (int i = 0; i < 70 && m_UPnP.Status == UPnPStatus.Discovering; i++)
                {
                    if (m_Stop.WaitOne(100)) return;
                }

                do
                {
                    bool open = m_UPnP.ForwardPort(m_Port, "Slime Rancher co-op", m_Port, LeaseSeconds);
                    if (open && m_PublicAddress == null) m_PublicAddress = m_UPnP.GetExternalIP()?.ToString();
                    m_Status = open ? MappingStatus.Open : MappingStatus.Failed;
                    SRMP.Log("UPnP port mapping " + (open ? "open" : "failed (" + m_UPnP.Status + ")"));
                }
                while (!m_Stop.WaitOne(RenewEvery));

                if (m_Status == MappingStatus.Open) SRMP.Log("UPnP port mapping deleted: " + m_UPnP.DeleteForwardingRule(m_Port));
            }
            catch (Exception e)
            {
                m_Status = MappingStatus.Failed;
                SRMP.Log("UPnP port mapping failed: " + e.Message);
            }
        }
    }
}
