using System;
using System.Collections.Generic;
using LiteNetLib;
using NeonShift.Core;
using NeonShift.Protocol;

namespace NeonShift.Client
{
    /// <summary>Online 1v1 over the lockstep relay server. Call Poll() every frame.</summary>
    public sealed class NetClient
    {
        public enum State { Idle, Connecting, Waiting, Playing, Failed, RivalLeft }

        public State St { get; private set; } = State.Idle;
        public uint Seed { get; private set; }
        public int MyIndex { get; private set; }
        public byte Sig0 { get; private set; }
        public byte Sig1 { get; private set; }
        public Action<byte> OnEmote;

        NetManager _net;
        NetPeer _peer;
        readonly EventBasedNetListener _listener = new EventBasedNetListener();
        readonly Dictionary<int, PlayerInput> _remote = new Dictionary<int, PlayerInput>();
        byte _sig;

        public NetClient()
        {
            _listener.PeerConnectedEvent += p => { _peer = p; St = State.Waiting; Send(Lockstep.Hello(_sig)); };
            _listener.PeerDisconnectedEvent += (p, info) => St = St == State.Playing ? State.RivalLeft : State.Failed;
            _listener.NetworkReceiveEvent += (p, reader, ch, m) =>
            {
                var d = reader.GetRemainingBytes();
                if (d.Length == 0) return;
                switch (d[0])
                {
                    case Lockstep.MsgStart:
                        var s = Lockstep.ReadStart(d);
                        Seed = s.seed; MyIndex = s.index; Sig0 = s.sig0; Sig1 = s.sig1;
                        _remote.Clear(); St = State.Playing;
                        break;
                    case Lockstep.MsgInput:
                        var i = Lockstep.ReadInput(d); _remote[i.tick] = i.input; break;
                    case Lockstep.MsgEmote:
                        OnEmote?.Invoke(d.Length > 1 ? d[1] : (byte)0); break;
                    case Lockstep.MsgLeft:
                        St = State.RivalLeft; break;
                }
            };
        }

        public void Connect(string host, byte signature)
        {
            Stop();
            _sig = signature;
            _net = new NetManager(_listener) { AutoRecycle = true, DisconnectTimeout = 6000, UnconnectedMessagesEnabled = false };
            _net.Start();
            _net.Connect(host, Lockstep.Port, Lockstep.ConnectKey);
            St = State.Connecting;
        }

        public void Poll() => _net?.PollEvents();

        void Send(byte[] data) => _peer?.Send(data, DeliveryMethod.ReliableOrdered);
        public void SendInput(int tick, PlayerInput input) => Send(Lockstep.Input(tick, input));
        public void SendEmote(byte kind) => Send(Lockstep.Emote(kind));

        public bool TryTakeRemote(int tick, out PlayerInput input)
        {
            if (!_remote.TryGetValue(tick, out input)) return false;
            _remote.Remove(tick);
            return true;
        }

        public void Stop()
        {
            if (_net != null)
            {
                if (_peer != null && St == State.Playing) Send(Lockstep.Left());
                _net.Stop();
            }
            _net = null; _peer = null; St = State.Idle; _remote.Clear();
        }
    }
}
