using HarmonyLib;
using MonomiPark.SlimeRancher.DataModel;
using SRMultiplayer.Packets;

namespace SRMultiplayer.Patches
{
    [HarmonyPatch(typeof(InstrumentDirector))]
    [HarmonyPatch("UnlockInstrument")]
    class InstrumentDirector_UnlockInstrument
    {
        static void Prefix(InstrumentDirector __instance, InstrumentModel.Instrument instrument, out bool __state) => __state = !__instance.IsUnlocked(instrument);

        static void Postfix(InstrumentModel.Instrument instrument, bool __state)
        {
            if (!Globals.IsServer || Globals.HandlePacket || !__state) return;

            new PacketWorldInstrument() { Instrument = (byte)instrument, New = true }.Send();
        }
    }

    [HarmonyPatch(typeof(InstrumentDirector))]
    [HarmonyPatch("SelectInstrument")]
    class InstrumentDirector_SelectInstrument
    {
        static void Postfix(InstrumentModel.Instrument instrument)
        {
            if (!Globals.IsMultiplayer || Globals.HandlePacket) return;

            new PacketWorldInstrument() { Instrument = (byte)instrument }.Send();
        }
    }
}
