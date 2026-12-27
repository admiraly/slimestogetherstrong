using HarmonyLib;
using SRMultiplayer.Packets;

namespace SRMultiplayer.Patches
{
    [HarmonyPatch(typeof(SlimeAppearanceCarousel))]
    [HarmonyPatch("ConfirmSlimeAppearance")]
    class SlimeAppearanceCarousel_ConfirmSlimeAppearance
    {
        static void Postfix(SlimeAppearanceCarousel __instance, int index)
        {
            if (!Globals.IsMultiplayer) return;

            new PacketWorldSlimeLook()
            {
                Slime = (ushort)__instance.currentSlime.IdentifiableId,
                Look = (byte)__instance.currentAppearances[index].SaveSet,
                Chosen = true
            }.Send();
        }
    }
}
