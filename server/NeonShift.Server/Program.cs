using LiteNetLib;
using NeonShift.Protocol;

// Neon Shift relay server: pairs players into 1v1 rooms and relays lockstep inputs.
// Both clients simulate the same deterministic match, so the server stays tiny and cheap.
var listener = new EventBasedNetListener();
var server = new NetManager(listener) { AutoRecycle = true, DisconnectTimeout = 8000 };
var waiting = new Queue<(NetPeer peer, byte sig)>();
var partner = new Dictionary<NetPeer, NetPeer>();
var rng = new Random();

listener.ConnectionRequestEvent += req => req.AcceptIfKey(Lockstep.ConnectKey);
listener.PeerConnectedEvent += peer => Console.WriteLine($"+ {peer} ({server.ConnectedPeersCount} online)");

listener.PeerDisconnectedEvent += (peer, info) =>
{
    Console.WriteLine($"- {peer} ({info.Reason})");
    if (partner.Remove(peer, out var other))
    {
        partner.Remove(other);
        other.Send(Lockstep.Left(), DeliveryMethod.ReliableOrdered);
    }
    var keep = waiting.Where(w => w.peer != peer).ToList();
    waiting.Clear(); keep.ForEach(waiting.Enqueue);
};

listener.NetworkReceiveEvent += (peer, reader, _, method) =>
{
    var data = reader.GetRemainingBytes();
    if (data.Length == 0) return;
    switch (data[0])
    {
        case Lockstep.MsgHello:
            if (partner.ContainsKey(peer) || waiting.Any(w => w.peer == peer)) return;
            byte sig = data.Length > 1 ? data[1] : (byte)0;
            if (waiting.Count > 0)
            {
                var (a, sigA) = waiting.Dequeue();
                partner[a] = peer; partner[peer] = a;
                uint seed = (uint)rng.Next(1, int.MaxValue);
                a.Send(Lockstep.Start(seed, 0, sigA, sig), DeliveryMethod.ReliableOrdered);
                peer.Send(Lockstep.Start(seed, 1, sigA, sig), DeliveryMethod.ReliableOrdered);
                Console.WriteLine($"match {a} vs {peer}, seed {seed}");
            }
            else waiting.Enqueue((peer, sig));
            break;

        case Lockstep.MsgInput:
        case Lockstep.MsgEmote:
        case Lockstep.MsgHash:
            if (partner.TryGetValue(peer, out var other)) other.Send(data, DeliveryMethod.ReliableOrdered);
            break;

        case Lockstep.MsgLeft:
            if (partner.Remove(peer, out var o)) { partner.Remove(o); o.Send(Lockstep.Left(), DeliveryMethod.ReliableOrdered); }
            break;
    }
};

server.Start(Lockstep.Port);
Console.WriteLine($"Neon Shift relay server on UDP {Lockstep.Port}. Ctrl+C to stop.");
while (true) { server.PollEvents(); Thread.Sleep(2); }
