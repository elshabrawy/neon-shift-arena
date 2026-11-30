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
        /// <summary>(rating, change, season) after connecting and after every ranked match.</summary>
        public Action<int, int, int> OnRating;
        /// <summary>Private room code you created, or "" when a join code was not found.</summary>
        public Action<string> OnRoomCode;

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
                if (_pending.Exists(IsMatchMsg)) St = State.Waiting;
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
                    case Lockstep.MsgRating:
                        var rt = Lockstep.ReadRating(d); OnRating?.Invoke(rt.rating, rt.delta, rt.season); break;
                    case Lockstep.MsgRoomCode:
                        var code = Lockstep.ReadRoomCode(d);
                        if (code.Length == 0 && St == State.Waiting) St = State.Connected;
                        OnRoomCode?.Invoke(code); break;
                }
            };
        }

        /// <summary>Connect (or reuse the connection) and send a request once connected.</summary>
        public void Request(string address, PlayerInfo me, byte[] message)
        {
            _me = me;
            if (_peer != null && (St == State.Connected || St == State.Waiting)) { Send(message); if (IsMatchMsg(message)) St = State.Waiting; return; }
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
        public void CreateRoom(string address, PlayerInfo me) => Request(address, me, Lockstep.CreateRoom());
        public void JoinRoom(string address, PlayerInfo me, string code) => Request(address, me, Lockstep.JoinRoom(code));

        static bool IsMatchMsg(byte[] m) => m.Length > 0 && (m[0] == Lockstep.MsgFindMatch || m[0] == Lockstep.MsgCreateRoom || m[0] == Lockstep.MsgJoinRoom);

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
