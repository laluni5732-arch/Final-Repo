using System;
using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using UnityEngine;

namespace Coop
{
    /// <summary>
    /// Bounty bodies in a shared world (protocol 11). Every game has its own copy of a crew bounty's body
    /// (<see cref="BountyBody"/>); this keeps them in step:
    /// - whoever changes it (picks it up, puts it down, stows it in a trunk, rides off with it) tells the others
    ///   (<see cref="Msg.BodyState"/>, through the host);
    /// - one hunter carries it at a time: a guest asks the host first (<see cref="Msg.BodyGrab"/>); the host says who
    ///   has it, and that hunter's game plays the lift. The host's own grabs are decided on the spot;
    /// - a hunter who leaves with it on their shoulder drops it where they were;
    /// - a guest who just joined gets every body's state (after the crew snapshot that made the bodies).
    /// Turning it in needs no message of its own: the crew payout (CrewRequest / CrewUpdate) takes it away everywhere.
    /// </summary>
    sealed class CoopBodies
    {
        readonly CoopSession _s;
        readonly NetWriter _w = new NetWriter();
        bool _active;
        float _nextHeal;

        struct Known
        {
            public BodyMode mode;
            public byte carrier;
            public int vehicleNet;
            public byte seat;
            public Vector3 point;
        }

        /// <summary>Guest: the latest state the host gave for each body (to put it back if a scene load took it away).</summary>
        readonly Dictionary<string, Known> _known = new Dictionary<string, Known>();

        public CoopBodies(CoopSession s) { _s = s; }

        public static bool IsBodyMessage(Msg type) => type == Msg.BodyState || type == Msg.BodyGrab;

        // ================================================================== session start / end

        public void Begin()
        {
            End();
            _active = true;
            _known.Clear();
            BountyBody.LocalChanged += OnLocalChanged;
            BountyBody.GrabRequest = RequestGrab;
            BountyBody.RemoteAnchor = AnchorOf;
            BountyBody.PlayerName = NameOf;
        }

        public void End()
        {
            if (!_active) return;
            _active = false;
            BountyBody.LocalChanged -= OnLocalChanged;
            if (BountyBody.GrabRequest == (Func<BountyBody, bool>)RequestGrab) BountyBody.GrabRequest = null;
            if (BountyBody.RemoteAnchor == (Func<byte, Transform>)AnchorOf) BountyBody.RemoteAnchor = null;
            if (BountyBody.PlayerName == (Func<byte, string>)NameOf) BountyBody.PlayerName = null;
            _known.Clear();
            // Bodies a crewmate had over their shoulder or on their bike: they drop where they were.
            foreach (var b in new List<BountyBody>(BountyBody.All.Values))
            {
                if (b == null) continue;
                b.GrabPending = false;
                if (!b.HeldByLocal && (b.Mode == BodyMode.Carried || b.Mode == BodyMode.Bike)) b.DropHere(b.Position, Vector3.zero);
            }
        }

        // ================================================================== hooks for BountyBody

        bool RequestGrab(BountyBody b)
        {
            if (!_active || b == null || !Shared(b)) return false;
            if (CoopSession.IsHost) return false;   // the host's world is the real one: decided here and now
            _w.Reset(Msg.BodyGrab).String(b.Id);
            _s.SendWorld(_w, true);
            return true;
        }

        static Transform AnchorOf(byte id)
        {
            var p = CoopSession.Find(id);
            if (p == null || p.isLocal || p.avatar == null || !p.avatar.isActiveAndEnabled) return null;
            return p.avatar.transform;
        }

        static string NameOf(byte id)
        {
            var p = CoopSession.Find(id);
            return p != null ? p.profile.DisplayName : null;
        }

        /// <summary>A crew bounty's body (every hunter in the world has a copy). A guest's own solo body isn't shared.</summary>
        static bool Shared(BountyBody b) => b != null && b.Definition != null && BountyManager.IsCrewOpen(b.Definition);

        // ================================================================== sending

        void OnLocalChanged(BountyBody b)
        {
            if (!_active || !Shared(b)) return;
            Write(b);
            _s.SendWorld(_w, true);   // host → everyone; guest → the host, who passes it on
            if (!CoopSession.IsHost)
            {
                var point = b.Mode == BodyMode.Trunk && b.Vehicle != null ? BountyBody.TrunkPoint(b.Vehicle) : b.Position;
                _known[b.Id] = new Known { mode = b.Mode, carrier = b.Carrier, vehicleNet = b.VehicleNet, seat = (byte)Mathf.Clamp(b.Seat, 0, 255), point = point };
            }
        }

        void Write(BountyBody b)
        {
            var point = b.Mode == BodyMode.Ground ? b.Position : b.Mode == BodyMode.Trunk && b.Vehicle != null ? BountyBody.TrunkPoint(b.Vehicle) : b.Position;
            _w.Reset(Msg.BodyState).String(b.Id).Byte((byte)b.Mode).Byte(b.Carrier).Int(b.VehicleNet).Byte((byte)Mathf.Clamp(b.Seat, 0, 255)).Vec3(point);
        }

        /// <summary>Host: every crew body's state, for a guest who just joined.</summary>
        public void SendAllTo(ulong peer)
        {
            if (!_active) return;
            foreach (var b in BountyBody.All.Values)
            {
                if (b == null || !Shared(b) || b.Mode == BodyMode.Gone) continue;
                Write(b);
                _s.SendTo(peer, _w, true);
            }
        }

        // ================================================================== receiving

        public void OnHostMessage(CoopPlayer from, Msg type, NetReader r, byte[] raw)
        {
            if (!_active) return;
            if (type == Msg.BodyGrab)
            {
                string id = r.String();
                var b = BountyBody.Find(id);
                if (b == null || !Shared(b)) return;
                if ((b.Mode == BodyMode.Ground || b.Mode == BodyMode.Trunk) && !b.Animating)
                {
                    // Theirs: everyone (them included) hears who has it; their game plays the lift.
                    b.ApplyNetwork(BodyMode.Carried, from.id, -1, 0, b.Position, false);
                }
                // (Taken already: the state that goes back says by whom.)
                Write(b);
                if (b.Carrier == from.id) _s.SendWorld(_w, true);
                else _s.SendTo(from.peer, _w, true);
                return;
            }
            if (type != Msg.BodyState) return;
            var st = Read(r, out string bountyId);
            var body = BountyBody.Find(bountyId);
            if (body == null)
            {
                body = Make(bountyId, st.point);
                if (body == null) return;
            }
            // Only the hunter who has it says where it goes next (anything else is stale): put them right.
            if (body.Carrier != from.id)
            {
                Write(body);
                _s.SendTo(from.peer, _w, true);
                return;
            }
            Apply(body, st);
            _s.RelayRaw(raw, from.peer, true);
        }

        public void OnClientMessage(Msg type, NetReader r)
        {
            if (!_active || type != Msg.BodyState) return;
            var st = Read(r, out string bountyId);
            _known[bountyId] = st;
            var body = BountyBody.Find(bountyId) ?? Make(bountyId, st.point);
            if (body == null) return;
            // Our own pick-up echoed back while we're already lifting it: nothing to do.
            if (st.mode == BodyMode.Carried && st.carrier == CoopSession.LocalId && body.HeldByLocal) { body.GrabPending = false; return; }
            Apply(body, st);
        }

        static Known Read(NetReader r, out string bountyId)
        {
            bountyId = r.String();
            return new Known
            {
                mode = (BodyMode)r.Byte(),
                carrier = r.Byte(),
                vehicleNet = r.Int(),
                seat = r.Byte(),
                point = r.Vec3(),
            };
        }

        static BountyBody Make(string bountyId, Vector3 point)
        {
            var def = BountyManager.Find(bountyId);
            if (def == null || !BountyManager.IsCrewOpen(def)) return null;
            return BountyBody.Lying(def, point);
        }

        static void Apply(BountyBody b, Known st)
        {
            if (st.mode == BodyMode.Gone) { b.Remove(); return; }
            b.ApplyNetwork(st.mode, st.carrier, st.vehicleNet, st.seat, st.point, st.carrier == CoopSession.LocalId && st.carrier != 255);
        }

        // ================================================================== players leaving, scene loads

        /// <summary>A hunter left: a body they had drops where they were (the host tells everyone).</summary>
        public void OnPlayerLeft(byte id)
        {
            if (!_active) return;
            foreach (var b in new List<BountyBody>(BountyBody.All.Values))
            {
                if (b == null || b.Carrier != id || (b.Mode != BodyMode.Carried && b.Mode != BodyMode.Bike)) continue;
                b.DropHere(b.Position, Vector3.zero);
                if (CoopSession.IsHost && Shared(b))
                {
                    Write(b);
                    _s.SendWorld(_w, true);
                }
            }
        }

        public void Tick()
        {
            if (!_active || CoopSession.IsHost || Time.unscaledTime < _nextHeal) return;
            _nextHeal = Time.unscaledTime + 1f;
            if (CityPlayerController.Active == null || _known.Count == 0) return;
            // Guest: a scene load (joining from the menu) took our copies away: back where the host says they are.
            foreach (var kv in _known)
            {
                if (kv.Value.mode == BodyMode.Gone || BountyBody.Find(kv.Key) != null) continue;
                var b = Make(kv.Key, kv.Value.point);
                if (b != null) Apply(b, kv.Value);
            }
        }
    }
}
