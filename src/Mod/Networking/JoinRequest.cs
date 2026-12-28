using Lidgren.Network;
using System;
using System.Collections.Generic;

namespace SRMultiplayer.Networking
{
    /// <summary>
    /// The first message a guest sends. The host reads it before it knows who is asking, so nothing in it can be trusted.
    /// </summary>
    public sealed class JoinRequest
    {
        public int Protocol;
        public string Version;
        public string Code;
        public Guid PlayerId;
        public string Username;
        public List<string> Mods = new List<string>();
        public List<byte> Dlcs = new List<byte>();

        public void Write(NetBuffer message)
        {
            message.Write(Protocol); // always first, so any two releases can tell each other apart
            message.Write(Version);
            message.Write(Code);
            message.Write(PlayerId.ToByteArray());
            message.Write(Username);
            message.Write(Mods.Count);
            foreach (var mod in Mods) message.Write(mod);
            message.Write(Dlcs.Count);
            foreach (var dlc in Dlcs) message.Write(dlc);
        }

        /// <summary>
        /// Reads a request, throwing if it's malformed. When the protocol, the version or the code isn't one of the host's, reads no further.
        /// </summary>
        public static JoinRequest Read(NetBuffer message, int hostProtocol, string hostVersion, params string[] hostCodes)
        {
            var request = new JoinRequest { Protocol = message.ReadInt32() };
            if (request.Protocol != hostProtocol) return request;
            request.Version = message.ReadString();
            if (request.Version != hostVersion) return request;
            request.Code = message.ReadString();
            if (Array.IndexOf(hostCodes, request.Code) < 0) return request;

            request.PlayerId = new Guid(message.ReadBytes(16));
            request.Username = message.ReadString();
            int mods = message.ReadCount();
            for (int i = 0; i < mods; i++) request.Mods.Add(message.ReadString());
            int dlcs = message.ReadCount();
            for (int i = 0; i < dlcs; i++) request.Dlcs.Add(message.ReadByte());
            return request;
        }
    }
}
