using System.Net;
using System.Net.Sockets;

namespace SRMultiplayer
{
    public static class PrivateNetwork
    {
        /// <summary>Whether the address is this computer, the local network or a VPN such as Tailscale, rather than the internet.</summary>
        public static bool Contains(IPAddress address)
        {
            if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
            if (IPAddress.IsLoopback(address)) return true;
            var b = address.GetAddressBytes();
            if (address.AddressFamily == AddressFamily.InterNetworkV6)
                return address.IsIPv6LinkLocal || (b[0] & 0xFE) == 0xFC; // fc00::/7
            return b[0] == 10
                || b[0] == 172 && b[1] >= 16 && b[1] <= 31
                || b[0] == 192 && b[1] == 168
                || b[0] == 169 && b[1] == 254
                || b[0] == 100 && b[1] >= 64 && b[1] <= 127; // Tailscale
        }
    }
}
