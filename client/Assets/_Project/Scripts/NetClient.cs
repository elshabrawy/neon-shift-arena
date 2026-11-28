using System;
using System.Collections.Generic;
using LiteNetLib;
using NeonShift.Core;
using NeonShift.Protocol;

namespace NeonShift.Client
{
    /// <summary>Connection to the Neon Shift server: online 1v1 (lockstep) and leaderboards. Call Poll() every frame.</summary>
    public sealed class NetClient
    {
        public enum State { Idle, Connecting, Connected, Waiting, Playing, Failed, RivalLeft }

        public State St { get; private set; } = State.Idle;
        public uint Seed { get; private set; }
        public int MyIndex { get; private set; }
        public byte Sig0 { get; private set; }
        public byte Sig1 { get; private set; }
        public string RivalName { get; private set; } = "";
        public Action<byte> OnEmote;
        public Action<byte, List<BoardEntry>> OnBoard;

        NetManager _net;
        NetPeer _peer;
        readonly EventBasedNetListener _listener = new EventBasedNetListener();
        readonly Dictionary<int, PlayerInput> _remote = new Dictionary<int, PlayerInput>();
        readonly List<byte[]> _pending = new List<byte[]>();
        PlayerInfo _me;

        public NetClient()
        {
            _listener.PeerConnectedEvent += p =>
            {
                _peer = p;
                St = State.Connected;
                Send(Lockstep.Hello(_me));
                foreach (var m in _pending) Send(m);
                if (_pending.Exists(m => m.Length > 0 && m[0] == Lockstep.MsgFindMatch)) St = State.Waiting;
                _pending.Clear();
            };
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
                        RivalName = s.index == 0 ? s.name1 : s.name0;
                        _remote.Clear(); St = State.Playing;
                        break;
                    case Lockstep.MsgInput:
                        var i = Lockstep.ReadInput(d); _remote[i.tick] = i.input; break;
                    case Lockstep.MsgEmote:
                        OnEmote?.Invoke(d.Length > 1 ? d[1] : (byte)0); break;
                    case Lockstep.MsgLeft:
                        St = State.RivalLeft; break;
                    case Lockstep.MsgBoard:
                        var b = Lockstep.ReadBoard(d); OnBoard?.Invoke(b.board, b.entries); break;
                }
            };
        }

        /// <summary>Connect (or reuse the connection) and send a request once connected.</summary>
        public void Request(string address, PlayerInfo me, byte[] message)
        {
            _me = me;
            if (_peer != null && (St == State.Connected || St == State.Waiting)) { Send(message); if (message[0] == Lockstep.MsgFindMatch) St = State.Waiting; return; }
            _pending.Add(message);
            if (St == State.Connecting) return;
            Stop(keepPending: true);
            var (host, port) = Lockstep.ParseAddress(address);
            _net = new NetManager(_listener) { AutoRecycle = true, DisconnectTimeout = 8000 };
            _net.Start();
            _net.Connect(host, port, Lockstep.ConnectKey);
            St = State.Connecting;
        }

        public void FindMatch(string address, PlayerInfo me) => Request(address, me, Lockstep.FindMatch());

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

        /// <summary>Leave the current match but keep the connection for leaderboards.</summary>
        public void LeaveMatch()
        {
            if (St == State.Playing || St == State.Waiting) { Stop(); }
        }

        public void Stop(bool keepPending = false)
        {
            if (_net != null)
            {
                if (_peer != null && St == State.Playing) Send(Lockstep.Left());
                _net.Stop();
            }
            _net = null; _peer = null; St = State.Idle; _remote.Clear();
            if (!keepPending) _pending.Clear();
        }
    }
}
