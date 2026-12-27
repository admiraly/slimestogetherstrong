using Lidgren.Network;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;

namespace SRMultiplayer.Packets
{
    /// <summary>
    /// How a type of packet travels: its number, then its public fields in alphabetical order. The bytes are those of Lidgren's
    /// WriteAllFields, but the fields are looked up once per type and compiled, not looked up again for every packet.
    /// </summary>
    public sealed class PacketFormat
    {
        private static readonly Dictionary<Type, PacketFormat> s_Formats = new Dictionary<Type, PacketFormat>();

        public readonly PacketType Type;
        public readonly Action<NetOutgoingMessage, object> WriteFields;
        public readonly Action<NetIncomingMessage, object> ReadFields;

        private PacketFormat(Type packet)
        {
            Type = packet.GetCustomAttribute<PacketAttribute>().Type;
            var fields = packet.GetFields(BindingFlags.Public | BindingFlags.Instance);
            NetUtility.SortMembersList(fields);
            WriteFields = Compile<Action<NetOutgoingMessage, object>>(packet, typeof(NetOutgoingMessage), il =>
            {
                foreach (var field in fields)
                {
                    il.Emit(OpCodes.Ldarg_0);
                    il.Emit(OpCodes.Ldarg_1);
                    il.Emit(OpCodes.Ldfld, field);
                    il.Emit(OpCodes.Call, NetBuffer.s_writeMethods[field.FieldType]);
                }
            });
            ReadFields = Compile<Action<NetIncomingMessage, object>>(packet, typeof(NetIncomingMessage), il =>
            {
                foreach (var field in fields)
                {
                    il.Emit(OpCodes.Ldarg_1);
                    il.Emit(OpCodes.Ldarg_0);
                    il.Emit(OpCodes.Call, NetBuffer.s_readMethods[field.FieldType]);
                    il.Emit(OpCodes.Stfld, field);
                }
            });
        }

        private static T Compile<T>(Type packet, Type message, Action<ILGenerator> body) where T : Delegate
        {
            var method = new DynamicMethod(packet.Name, null, new[] { message, typeof(object) }, packet, true);
            var il = method.GetILGenerator();
            body(il);
            il.Emit(OpCodes.Ret);
            return (T)method.CreateDelegate(typeof(T));
        }

        /// <summary>The format of this type of packet. Call it on the game's main thread only.</summary>
        public static PacketFormat Of(Type packet)
        {
            if (!s_Formats.TryGetValue(packet, out var format)) s_Formats[packet] = format = new PacketFormat(packet);
            return format;
        }
    }
}
