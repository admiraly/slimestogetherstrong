#if DEBUG
using HarmonyLib;
using Lidgren.Network;
using SRMultiplayer.Networking;
using SRMultiplayer.Packets;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEngine;

namespace SRMultiplayer.Debugging
{
    /// <summary>
    /// Test builds only: AutoTest's speed command. Between "speed start" and "speed stop" it measures what the mod costs on this game:
    /// messages and bytes by packet type, the time and garbage of the mod's own code by part, and the CPU time of the game's threads.
    /// It wraps the mod's methods with Harmony, so the mod's own code has no measuring in it, and leaves the test logs out while it measures.
    /// A part's time doesn't include the parts called from it: an actor's update that sends counts once as an update and once as a send.
    /// </summary>
    public static class SpeedProbe
    {
        private enum Part { Receive, Send, Actors, Players, Drones, Ui, Patches, Other, Log }

        private struct Open
        {
            public Part Part;
            public long Start, Inner;
            public ulong StartGarbage, InnerGarbage;
        }

        private struct Count
        {
            public int Messages, Dropped;
            public long Bytes;
        }

        // Boehm's own counter: every byte ever handed out, by any thread
        [DllImport("libmonobdwgc-2.0.so")]
        private static extern UIntPtr GC_get_total_bytes();

        private static readonly int s_Parts = Enum.GetValues(typeof(Part)).Length;
        private static readonly Open[] s_Open = new Open[64];
        private static int s_Depth;
        private static readonly long[] s_Ticks = new long[s_Parts], s_FrameTicks = new long[s_Parts];
        private static readonly ulong[] s_Garbage = new ulong[s_Parts];
        private static readonly int[] s_Calls = new int[s_Parts];
        private static readonly List<float>[] s_Frames = Enumerable.Range(0, s_Parts + 1).Select(_ => new List<float>(20000)).ToArray(); // ms per frame; the last one is all parts together
        private static readonly Dictionary<string, Count> s_Sent = new Dictionary<string, Count>(), s_Received = new Dictionary<string, Count>();
        private static readonly string[] s_TestLogs = { "SLIMECUES", "ACTORFX", "EATTRACE", "EXPLOSION" };

        private static bool s_Installed, s_On;
        private static string s_Places;
        private static float s_StartTime;
        private static ulong s_StartGarbage;
        private static int s_StartCollections, s_StartFrame;
        private static Dictionary<string, double> s_StartCpu;
        private static long s_StartPacketsOut, s_StartPacketsIn, s_StartBytesOut, s_StartBytesIn;

        public static void Run(string[] a)
        {
            if (a[1] == "start") Start();
            else if (a[1] == "stop") Stop(a.Length > 2 ? a[2] : "");
            else if (a[1] == "places") s_Places = a[2];
            else ComparePackets();
        }

        /// <summary>Fills one packet of every type with random values: the bytes must be those Lidgren's reflection writes, and reading them must give the same values.</summary>
        private static void ComparePackets()
        {
            var random = new System.Random(1);
            float Number() => (float)(random.NextDouble() * 2000 - 1000);
            var values = new Dictionary<Type, Func<object>>
            {
                { typeof(string), () => "id " + random.Next() }, { typeof(bool), () => random.Next(2) == 0 }, { typeof(byte), () => (byte)random.Next(256) },
                { typeof(short), () => (short)random.Next(-32768, 32768) }, { typeof(ushort), () => (ushort)random.Next(65536) }, { typeof(int), () => random.Next(int.MinValue, int.MaxValue) },
                { typeof(float), () => Number() }, { typeof(double), () => random.NextDouble() * 1e9 }, { typeof(Vector3), () => new Vector3(Number(), Number(), Number()) },
                { typeof(Quaternion), () => Compression.DecompressQuaternion(Compression.CompressQuaternion(Quaternion.Euler(Number(), Number(), Number()))) }, // what comes out of a packet
            };
            var peer = new NetPeer(new NetPeerConfiguration("test"));
            int types = 0, wrong = 0;
            foreach (var type in typeof(Packet).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(Packet))))
            {
                types++;
                var fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
                for (int round = 0; round < 20; round++)
                {
                    object packet = Activator.CreateInstance(type), read = Activator.CreateInstance(type);
                    foreach (var field in fields) field.SetValue(packet, values[field.FieldType]());
                    NetOutgoingMessage before = peer.CreateMessage(), after = peer.CreateMessage();
                    before.WriteAllFields(packet, BindingFlags.Public | BindingFlags.Instance);
                    PacketFormat.Of(type).WriteFields(after, packet);
                    PacketFormat.Of(type).ReadFields(new NetIncomingMessage(NetIncomingMessageType.Data) { Data = after.Data, LengthBits = after.LengthBits }, read);
                    bool same = before.LengthBits == after.LengthBits && before.Data.Take(before.LengthBytes).SequenceEqual(after.Data.Take(after.LengthBytes))
                        && fields.All(f => f.FieldType == typeof(Quaternion) ? Quaternion.Angle((Quaternion)f.GetValue(packet), (Quaternion)f.GetValue(read)) < 0.1f : Equals(f.GetValue(packet), f.GetValue(read)));
                    if (same) continue;
                    wrong++;
                    AutoTest.Out($"packets {type.Name} differs");
                    break;
                }
            }
            AutoTest.Out($"packets types={types} wrong={wrong}");
        }

        private static void Start()
        {
            Install();
            s_Depth = 0;
            Array.Clear(s_Ticks, 0, s_Parts);
            Array.Clear(s_FrameTicks, 0, s_Parts);
            Array.Clear(s_Garbage, 0, s_Parts);
            Array.Clear(s_Calls, 0, s_Parts);
            foreach (var frames in s_Frames) frames.Clear();
            s_Sent.Clear();
            s_Received.Clear();
            var statistics = Connections().Select(c => c.Statistics).ToList();
            s_StartPacketsOut = statistics.Sum(s => s.SentPackets);
            s_StartPacketsIn = statistics.Sum(s => s.ReceivedPackets);
            s_StartBytesOut = statistics.Sum(s => s.SentBytes);
            s_StartBytesIn = statistics.Sum(s => s.ReceivedBytes);
            s_StartTime = Time.realtimeSinceStartup;
            s_StartFrame = Time.frameCount;
            s_StartCollections = GC.CollectionCount(0);
            s_StartGarbage = GC_get_total_bytes().ToUInt64();
            s_StartCpu = ThreadCpu();
            s_On = true;
        }

        private static void Stop(string name)
        {
            s_On = false;
            var garbage = GC_get_total_bytes().ToUInt64() - s_StartGarbage;
            var cpu = ThreadCpu();
            float seconds = Time.realtimeSinceStartup - s_StartTime;
            int frames = Time.frameCount - s_StartFrame;
            var actors = UnityEngine.Object.FindObjectsOfType<NetworkActor>();
            Line(name, $"window {seconds:0.0}s frames={frames} awakeActors mine={actors.Count(x => x.IsLocal)} others={actors.Count(x => !x.IsLocal)} asleep={actors.Count(x => x.GetComponent<Rigidbody>() is Rigidbody body && body.IsSleeping())}");
            Types(name, "sent", s_Sent, seconds);
            Types(name, "received", s_Received, seconds);
            var statistics = Connections().Select(c => c.Statistics).ToList();
            long packetsOut = statistics.Sum(s => s.SentPackets) - s_StartPacketsOut, packetsIn = statistics.Sum(s => s.ReceivedPackets) - s_StartPacketsIn;
            // 28 bytes: the IPv4 and UDP headers around every packet
            Line(name, $"wire packets/s sent={packetsOut / seconds:0.0} received={packetsIn / seconds:0.0} " +
                $"bytes/s sent={(statistics.Sum(s => s.SentBytes) - s_StartBytesOut + 28L * packetsOut) / seconds:0} received={(statistics.Sum(s => s.ReceivedBytes) - s_StartBytesIn + 28L * packetsIn) / seconds:0}");
            for (int i = 0; i <= s_Parts; i++)
            {
                var sorted = s_Frames[i].OrderBy(x => x).ToList();
                if (sorted.Count == 0 || sorted[sorted.Count - 1] == 0) continue;
                bool all = i == s_Parts;
                Line(name, $"part {(all ? "all" : ((Part)i).ToString())} ms/frame mean={sorted.Average():0.0000} median={sorted[sorted.Count / 2]:0.0000} p95={sorted[sorted.Count * 95 / 100]:0.0000} max={sorted[sorted.Count - 1]:0.000} " +
                    $"calls/frame={(all ? s_Calls.Sum() : s_Calls[i]) / (float)frames:0.0} garbage={(all ? s_Garbage.Aggregate((x, y) => x + y) : s_Garbage[i]) / 1024f / seconds:0.0}KB/s");
            }
            Line(name, $"game garbage={garbage / 1024f / seconds:0.0}KB/s collections={GC.CollectionCount(0) - s_StartCollections} " +
                "cpu " + string.Join(" ", cpu.Where(t => s_StartCpu.ContainsKey(t.Key) && t.Value - s_StartCpu[t.Key] > 0).OrderByDescending(t => t.Value - s_StartCpu[t.Key]).Take(4).Select(t => $"{t.Key}={(t.Value - s_StartCpu[t.Key]) * 1000 / frames:0.000}ms/frame")));
        }

        private static void Line(string name, string text) => AutoTest.Out($"speed {name} {text}");

        private static void Types(string name, string way, Dictionary<string, Count> counts, float seconds)
        {
            foreach (var kv in counts.OrderByDescending(x => x.Value.Bytes))
                Line(name, $"{way} {kv.Key} messages/s={kv.Value.Messages / seconds:0.00} bytes/s={kv.Value.Bytes / seconds:0.0}{(kv.Value.Dropped > 0 ? $" droppedUnsent/s={kv.Value.Dropped / seconds:0.00}" : "")}");
            Line(name, $"{way} ALL messages/s={counts.Values.Sum(x => x.Messages) / seconds:0.0} bytes/s={counts.Values.Sum(x => x.Bytes) / seconds:0}");
        }

        /// <summary>Once per frame, at its end.</summary>
        public static void Tick()
        {
            if (s_Places != null) Places();
            if (!s_On) return;
            s_Depth = 0; // a method that threw never closed its part
            long all = 0;
            for (int i = 0; i < s_Parts; i++)
            {
                s_Frames[i].Add(Milliseconds(s_FrameTicks[i]));
                all += s_FrameTicks[i];
                s_FrameTicks[i] = 0;
            }
            s_Frames[s_Parts].Add(Milliseconds(all));
        }

        /// <summary>
        /// Where every actor of a type is drawn, near or far. At the end of the frame, because in between physics may have pushed an actor
        /// another player owns, until the mod puts it back.
        /// </summary>
        private static void Places()
        {
            foreach (var actor in Globals.Actors.Values.Where(x => x != null && ((Identifiable.Id)x.Ident).ToString() == s_Places))
            {
                var at = actor.transform.position;
                AutoTest.Out($"place {s_Places}#{actor.ID} {at.x:0.000} {at.y:0.000} {at.z:0.000} owner={(actor.IsLocal ? "L" : "R" + actor.Owner)}");
            }
            AutoTest.Out($"places {s_Places} done");
            s_Places = null;
        }

        private static float Milliseconds(long ticks) => ticks * 1000f / Stopwatch.Frequency;

        private static List<NetConnection> Connections() =>
            Globals.IsServer ? NetworkServer.Instance.Connections : new List<NetConnection>(new[] { NetworkClient.Instance.Connection }.Where(c => c != null));

        /// <summary>CPU seconds of each of this process's threads. Unlike the time on the clock, it doesn't grow while other programs hold the CPU.</summary>
        private static Dictionary<string, double> ThreadCpu()
        {
            var cpu = new Dictionary<string, double>();
            var own = Process.GetCurrentProcess().Id.ToString();
            foreach (var folder in Directory.GetDirectories("/proc/self/task"))
            {
                var stat = File.ReadAllText(folder + "/stat"); // "id (name) state ..."; user and system time are the 14th and 15th fields, in 1/100 s
                var id = Path.GetFileName(folder);
                var fields = stat.Substring(stat.LastIndexOf(')') + 2).Split(' ');
                var name = id == own ? "main" : stat.Substring(stat.IndexOf('(') + 1, stat.LastIndexOf(')') - stat.IndexOf('(') - 1).Replace(' ', '_') + ":" + id;
                cpu[name] = (long.Parse(fields[11]) + long.Parse(fields[12])) / 100.0;
            }
            return cpu;
        }

        #region Wrapping the mod's methods
        private static void Install()
        {
            if (s_Installed) return;
            s_Installed = true;
            var harmony = new Harmony("slimestogetherstrong.speedprobe");
            const BindingFlags declared = BindingFlags.DeclaredOnly | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            var parts = new Dictionary<Type, Part>
            {
                { typeof(NetworkServer), Part.Receive }, { typeof(NetworkClient), Part.Receive }, { typeof(NetworkActor), Part.Actors }, { typeof(ActorPositionSender), Part.Actors },
                { typeof(NetworkPlayer), Part.Players }, { typeof(NetworkPlayerDisplayOnMap), Part.Players }, { typeof(NetworkDrone), Part.Drones },
                { typeof(NetworkGadgetSite), Part.Drones }, { typeof(Patches.DroneWatchdog), Part.Drones }, { typeof(ChatUI), Part.Ui }, { typeof(MultiplayerUI), Part.Ui },
            };
            var perFrame = new[] { "Update", "FixedUpdate", "LateUpdate", "OnGUI", "OnAnimatorIK" };
            foreach (var type in typeof(SpeedProbe).Assembly.GetTypes().Where(t => t.Namespace != typeof(SpeedProbe).Namespace && t != typeof(AutoTest)))
            {
                bool patches = type.Namespace == "SRMultiplayer.Patches";
                foreach (var method in type.GetMethods(declared))
                {
                    if (method.IsAbstract || method.IsGenericMethod || type.ContainsGenericParameters) continue;
                    if (perFrame.Contains(method.Name) && method.GetParameters().Length == 0) Wrap(harmony, method, parts.TryGetValue(type, out var part) ? part : patches ? Part.Patches : Part.Other);
                    else if (patches && (method.Name == "Prefix" || method.Name == "Postfix")) Wrap(harmony, method, Part.Patches);
                    else if ((type == typeof(NetworkServer) || type == typeof(NetworkClient)) && method.Name.StartsWith("Send") && method.GetParameters().Any(p => typeof(IPacket).IsAssignableFrom(p.ParameterType) || p.ParameterType == typeof(NetOutgoingMessage))) Wrap(harmony, method, Part.Send);
                }
            }
            harmony.Patch(AccessTools.Method(typeof(SRMP), nameof(SRMP.Log)), Own(nameof(BeforeLog)), Own(nameof(Exit)));
            harmony.Patch(AccessTools.Method(typeof(NetConnection), "EnqueueMessage"), Own(nameof(Enqueueing)), Own(nameof(Enqueued)));
            harmony.Patch(AccessTools.Method(typeof(NetworkHandlerServer), nameof(NetworkHandlerServer.HandlePacket)), Own(nameof(Handling)));
            harmony.Patch(AccessTools.Method(typeof(NetworkHandlerClient), nameof(NetworkHandlerClient.HandlePacket)), Own(nameof(Handling)));
        }

        private static HarmonyMethod Own(string name) => new HarmonyMethod(AccessTools.Method(typeof(SpeedProbe), name));

        private static void Wrap(Harmony harmony, MethodInfo method, Part part) => harmony.Patch(method, Own("Enter" + part), Own(nameof(Exit)));

        private static void EnterReceive() => Enter(Part.Receive);
        private static void EnterSend() => Enter(Part.Send);
        private static void EnterActors() => Enter(Part.Actors);
        private static void EnterPlayers() => Enter(Part.Players);
        private static void EnterDrones() => Enter(Part.Drones);
        private static void EnterUi() => Enter(Part.Ui);
        private static void EnterPatches() => Enter(Part.Patches);
        private static void EnterOther() => Enter(Part.Other);

        private static void Enter(Part part)
        {
            if (!s_On) return;
            ref var open = ref s_Open[s_Depth++];
            open.Part = part;
            open.Inner = 0;
            open.InnerGarbage = 0;
            open.StartGarbage = GC_get_total_bytes().ToUInt64();
            open.Start = Stopwatch.GetTimestamp();
        }

        private static void Exit()
        {
            if (!s_On || s_Depth == 0) return;
            long now = Stopwatch.GetTimestamp();
            ref var open = ref s_Open[--s_Depth];
            long ticks = now - open.Start;
            ulong garbage = GC_get_total_bytes().ToUInt64() - open.StartGarbage;
            int part = (int)open.Part;
            s_FrameTicks[part] += ticks - open.Inner;
            s_Ticks[part] += ticks - open.Inner;
            s_Garbage[part] += garbage - open.InnerGarbage;
            s_Calls[part]++;
            if (s_Depth == 0) return;
            s_Open[s_Depth - 1].Inner += ticks;
            s_Open[s_Depth - 1].InnerGarbage += garbage;
        }

        private static bool BeforeLog(string prefix)
        {
            Enter(Part.Log);
            return !s_On || !s_TestLogs.Contains(prefix); // Exit still runs when the log is left out
        }

        private static void Handling(PacketType type, NetIncomingMessage im)
        {
            if (s_On) Add(s_Received, type.ToString(), im.LengthBytes, false);
        }

        // Read before it is enqueued: afterwards Lidgren's own thread may have sent it and taken it apart already
        private static void Enqueueing(NetOutgoingMessage msg, ref KeyValuePair<string, int> __state)
        {
            if (!s_On) return;
            var type = msg.m_fragmentGroup != 0 && msg.m_fragmentChunkNumber > 0 ? "(rest of a large message)" : ((PacketType)(msg.m_data[0] | msg.m_data[1] << 8)).ToString();
            __state = new KeyValuePair<string, int>(type, msg.LengthBytes);
        }

        private static void Enqueued(NetSendResult __result, KeyValuePair<string, int> __state)
        {
            if (__state.Key != null) Add(s_Sent, __state.Key, __state.Value, __result == NetSendResult.Dropped);
        }

        private static void Add(Dictionary<string, Count> counts, string type, int bytes, bool dropped)
        {
            counts.TryGetValue(type, out var count);
            count.Messages++;
            count.Bytes += bytes + NetConstants.UnfragmentedMessageHeaderSize;
            if (dropped) count.Dropped++;
            counts[type] = count;
        }
        #endregion
    }
}
#endif
