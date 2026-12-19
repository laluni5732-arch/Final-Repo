using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using GameHUD;
using Story;
using UnityEngine;

namespace Coop
{
    /// <summary>
    /// Crew missions in a co-op session: story missions and HSC gigs played together.
    /// - Whoever goes through a mission (or gig) door runs it in their game, exactly as in single player; the crew hears
    ///   about it (<see cref="Msg.MissionOpen"/>) with everything needed to build the same arena in the same place.
    /// - Crewmates standing at the door go in with them; the others get a CREW beacon at the door to join while it runs.
    /// - Inside, everyone fights the owner's enemies (copies in the others' games, hits go to the owner), the owner's
    ///   game tells the crew how far the mission has got (<see cref="Msg.MissionStatus"/>), and props used by a
    ///   crewmate are used in the owner's game (<see cref="Msg.MissionUse"/>).
    /// - Harder with a crew: the enemies are scaled for the hunters inside (more of them, more health, harder hits).
    /// - When the owner walks out with the job done (<see cref="Msg.MissionClose"/>) everyone inside comes out and is paid;
    ///   if it was their own next story mission too, it counts for them.
    /// Players only see, fight beside and revive the ones in the same place (<see cref="CoopPlayer.space"/>).
    ///
    /// The host's story (protocol 13): a guest is in the host's world, so they play the host's story. The host's game
    /// sends where its story is (<see cref="Msg.StoryProgress"/>); a guest's game shows that mission (its door, the
    /// tracker) instead of its own, and only the host's game hands missions out and moves the story on. A guest leads
    /// the host's mission in only with the host at the door (so they come in too), and never the finale. Leaving puts
    /// the guest's own story back where it was (<see cref="StoryMissions.ReturnToOwnStory"/>); what they earned stays.
    /// </summary>
    sealed class CoopMissions
    {
        sealed class Open
        {
            public CrewMissionSpec spec;
            public CrewMissionStatus? status;
            public int version;
            public GameObject beacon;
        }

        /// <summary>Where the host's story is (guests).</summary>
        struct HostStory
        {
            public int index;
            public bool active;
            public string hospital, hotel;
        }

        readonly CoopSession _s;
        readonly NetWriter _w = new NetWriter();
        readonly Dictionary<int, Open> _open = new Dictionary<int, Open>();
        bool _active;
        int _announcedOwn, _appliedToken, _appliedVersion;
        HostStory? _hostStory;
        bool _storyDirty, _storyAnnounced;
        string _homeNote;

        /// <summary>A crewmate this close to the door when they go in takes you in with them.</summary>
        const float FollowRange = 14f;

        public CoopMissions(CoopSession s) { _s = s; }

        // ================================================================== session start / end

        public void Begin()
        {
            End();
            _active = true;
            _announcedOwn = 0;
            _appliedToken = _appliedVersion = 0;
            _hostStory = null;
            _storyDirty = _storyAnnounced = false;
            _homeNote = null;
            StoryMissions.CrewOpened += OnOwnOpened;
            StoryMissions.CrewProgress += OnOwnProgress;
            StoryMissions.CrewClosed += OnOwnClosed;
            StoryMissions.CrewUseRequested += OnUseRequested;
            StoryMissions.ProgressChanged += OnOwnStoryChanged;
            StoryMissions.CrewCount = CountIn;
            StoryMissions.JoinCrewAt = JoinAt;
            StoryMissions.CrewLeadCheck = LeadCheck;
            StoryMissions.HostLevel = HostLevel;
            BountyHunters.RemoteSpace = SpaceOfHunter;
        }

        public void End()
        {
            if (!_active) return;
            _active = false;
            StoryMissions.CrewOpened -= OnOwnOpened;
            StoryMissions.CrewProgress -= OnOwnProgress;
            StoryMissions.CrewClosed -= OnOwnClosed;
            StoryMissions.CrewUseRequested -= OnUseRequested;
            StoryMissions.ProgressChanged -= OnOwnStoryChanged;
            if (StoryMissions.CrewCount == (System.Func<int, int>)CountIn) StoryMissions.CrewCount = null;
            if (StoryMissions.JoinCrewAt == (System.Func<Vector3, string, bool>)JoinAt) StoryMissions.JoinCrewAt = null;
            if (StoryMissions.CrewLeadCheck == (System.Func<Vector3, bool, string>)LeadCheck) StoryMissions.CrewLeadCheck = null;
            if (StoryMissions.HostLevel == (System.Func<int>)HostLevel) StoryMissions.HostLevel = null;
            if (BountyHunters.RemoteSpace == (System.Func<IBountyHunter, int>)SpaceOfHunter) BountyHunters.RemoteSpace = null;
            // A crewmate's arena only exists while they're here to run it: out we come (paid if the job was done).
            var spec = StoryMissions.CrewSpec;
            if (StoryMissions.Following && spec != null) StoryMissions.CrewEnded(spec.token, false);
            foreach (var o in _open.Values) RemoveBeacon(o);
            _open.Clear();
            // A guest leaving the host's world: their own story again, where they left it.
            _hostStory = null;
            _homeNote = StoryMissions.ReturnToOwnStory();
        }

        /// <summary>After <see cref="End"/>: where the guest's own story picks up again (null if they weren't on the host's).</summary>
        public string TakeHomeNote()
        {
            var n = _homeNote;
            _homeNote = null;
            return n;
        }

        // ================================================================== per frame

        public void Tick()
        {
            if (!_active) return;
            // Guests: on the host's story (again after a load, which brings our own back from the save).
            if (CoopSession.State == CoopState.Connected && _hostStory.HasValue && (_storyDirty || !StoryState.Borrowed) && ReadyForHostStory())
                FollowHostStory();

            // Our own arena (we were in one when the session started, or the news went out before anyone was here).
            var mine = StoryMissions.OwnsArena ? StoryMissions.CrewSpec : null;
            if (mine != null && _announcedOwn != mine.token) OnOwnOpened(mine);

            // Following someone: their latest news (also what arrived while we were walking in).
            var following = StoryMissions.Following ? StoryMissions.CrewSpec : null;
            if (following != null && _open.TryGetValue(following.token, out var fo) && fo.status.HasValue &&
                (_appliedToken != following.token || _appliedVersion != fo.version))
            {
                _appliedToken = following.token;
                _appliedVersion = fo.version;
                StoryMissions.CrewStatus(fo.status.Value);
            }

            // Beacons at the doors of the crew's missions, out on the street.
            bool inCity = CityPlayerSpawner.Player != null && GameMenu.GameFlow.InGame;
            foreach (var o in _open.Values)
            {
                bool want = inCity && o.spec != null && o.spec.owner != CoopSession.LocalId && CoopSession.Find(o.spec.owner) != null;
                if (want && o.beacon == null) BuildBeacon(o);
                else if (!want && o.beacon != null) RemoveBeacon(o);
            }
        }

        /// <summary>The crew mission with this token (null if we don't know it).</summary>
        public CrewMissionSpec SpecOf(int token) => token != 0 && _open.TryGetValue(token, out var o) ? o.spec : null;

        /// <summary>Hunters in arena <paramref name="token"/>: us (we're in it when asked) and everyone whose state says so.</summary>
        static int CountIn(int token)
        {
            int n = 1;
            foreach (var p in CoopSession.Players)
                if (!p.isLocal && p.hasState && p.space == token && token != 0) n++;
            return n;
        }

        static int SpaceOfHunter(IBountyHunter h) => h is RemotePlayer rp && rp != null && rp.Player != null ? rp.Player.space : 0;

        /// <summary>Our story door is where a crewmate runs that same mission: join theirs (it counts for us too).</summary>
        bool JoinAt(Vector3 door, string missionId)
        {
            foreach (var o in _open.Values)
            {
                var s = o.spec;
                if (s == null || s.gig || s.owner == CoopSession.LocalId || s.missionId != missionId) continue;
                var d = s.doorPos - door;
                d.y = 0f;
                if (d.sqrMagnitude > 10f * 10f) continue;
                return StoryMissions.JoinCrew(s, o.status);
            }
            return false;
        }

        // ================================================================== the host's story (guests play it)

        /// <summary>
        /// Guest: can our game switch to the host's story now? Not before we're in the city, not before the intro and the
        /// tutorial are done (they're ours, at home), and not while our own story mission is running (finish it or leave
        /// it first: it counts for our own story).
        /// </summary>
        static bool ReadyForHostStory()
        {
            if (!GameMenu.GameFlow.InGame || CityPlayerSpawner.Player == null) return false;
            if (!StoryState.TutorialDone || Tutorial.Running) return false;
            if (!StoryState.Borrowed && StoryMissions.OwnsArena && !StoryGigs.InGig) return false;
            return true;
        }

        void FollowHostStory()
        {
            var hs = _hostStory.Value;
            _storyDirty = false;
            var host = CoopSession.Host;
            string name = host != null ? host.profile.DisplayName : "Your crewmate";
            StoryMissions.FollowHostStory(name, hs.index, hs.active, hs.hospital, hs.hotel);
            if (_storyAnnounced) return;
            _storyAnnounced = true;
            var m = StoryMissions.Mission;
            string what = m == null ? name + " has finished the story"
                        : "You're on " + name + "'s story: mission " + m.number + ", " + m.title;
            int home = BountyManager.HomeOpenCount;
            Toast(what + ". Your own missions" + (home > 0 ? " and " + home + " contract" + (home == 1 ? "" : "s") : "") +
                  " wait for you back in your world.");
        }

        /// <summary>
        /// Guest at the door of the host's story mission: may we take it in? Only with the host right here (on foot, on
        /// the street), so they follow us in and it moves their story on; and the finale is theirs to start.
        /// Null = go ahead.
        /// </summary>
        static string LeadCheck(Vector3 door, bool finale)
        {
            if (CoopSession.State != CoopState.Connected) return null;
            var host = CoopSession.Host;
            if (host == null) return null;
            string name = host.profile.DisplayName;
            if (finale) return "This is " + name + "'s ending: " + name + " goes in first. Follow them through the door.";
            if (!host.hasState || host.space != 0 || (host.flags & CoopPlayer.FlagAway) != 0 || (host.flags & CoopPlayer.FlagAlive) == 0)
                return name + "'s story mission: go in together. Meet " + name + " here at the door.";
            if ((host.flags & CoopPlayer.FlagDriving) != 0) return name + " has to get out of the car to come in with you.";
            var d = host.position - door;
            bool near = Mathf.Abs(d.y) <= 4f && new Vector2(d.x, d.z).sqrMagnitude < FollowRange * FollowRange;
            return near ? null : name + "'s story mission: go in together. " + name + " has to be right here at the door.";
        }

        static int HostLevel()
        {
            var host = CoopSession.Host;
            return host != null ? host.profile.level : 0;
        }

        /// <summary>Host: our story moved on (or a guest just joined): tell the guests.</summary>
        void OnOwnStoryChanged()
        {
            if (!_active || !CoopSession.IsHost) return;
            WriteStory();
            _s.SendWorld(_w, true);
        }

        void WriteStory()
        {
            StoryMissions.CrewStory(out int index, out bool active, out string hospital, out string hotel);
            _w.Reset(Msg.StoryProgress).Int(index).Bool(active).String(hospital ?? "").String(hotel ?? "");
        }

        // ================================================================== our own missions → the crew

        void OnOwnOpened(CrewMissionSpec spec)
        {
            if (!_active || spec == null) return;
            spec.owner = CoopSession.LocalId;
            spec.ownerName = CoopProfile.Local().DisplayName;
            _announcedOwn = spec.token;
            var o = Get(spec.token);
            o.spec = spec;
            o.status = StoryMissions.OwnStatus;
            o.version++;
            WriteOpen(spec);
            _s.SendWorld(_w, true);
            if (o.status.HasValue)
            {
                WriteStatus(o.status.Value);
                _s.SendWorld(_w, true);
            }
        }

        void OnOwnProgress(CrewMissionStatus st)
        {
            if (!_active || !_open.TryGetValue(st.token, out var o) || o.spec == null || o.spec.owner != CoopSession.LocalId) return;
            o.status = st;
            o.version++;
            WriteStatus(st);
            _s.SendWorld(_w, true);
        }

        void OnOwnClosed(int token, bool complete)
        {
            if (!_active) return;
            if (_open.TryGetValue(token, out var o)) { RemoveBeacon(o); _open.Remove(token); }
            if (_announcedOwn == token) _announcedOwn = 0;
            _w.Reset(Msg.MissionClose).Int(token).Bool(complete);
            _s.SendWorld(_w, true);
        }

        /// <summary>We used a prop in a crewmate's arena: their game uses theirs.</summary>
        void OnUseRequested(int token, int step, int prop)
        {
            if (!_active || !_open.TryGetValue(token, out var o) || o.spec == null) return;
            _w.Reset(Msg.MissionUse).Int(token).Int(step).Int(prop);
            if (CoopSession.IsHost)
            {
                var owner = CoopSession.Find(o.spec.owner);
                if (owner != null && !owner.isLocal) _s.SendTo(owner.peer, _w, true);
            }
            else _s.SendWorld(_w, true);
        }

        // ================================================================== network

        public static bool IsMissionMessage(Msg type) => (type >= Msg.MissionOpen && type <= Msg.MissionUse) || type == Msg.StoryProgress;

        /// <summary>Host: a crew-mission message from guest <paramref name="from"/>.</summary>
        public void OnHostMessage(CoopPlayer from, Msg type, NetReader r, byte[] raw)
        {
            if (!_active) return;
            switch (type)
            {
                case Msg.MissionOpen:
                {
                    var spec = ReadOpen(r);
                    spec.owner = from.id;   // nobody opens missions for someone else
                    if (string.IsNullOrEmpty(spec.ownerName)) spec.ownerName = from.profile.DisplayName;
                    WriteOpen(spec);
                    _s.RelayFrom(from.peer, _w, true);
                    RemoteOpened(spec);
                    break;
                }
                case Msg.MissionStatus:
                {
                    var st = ReadStatus(r);
                    if (!_open.TryGetValue(st.token, out var o) || o.spec == null || o.spec.owner != from.id) return;
                    _s.RelayRaw(raw, from.peer, true);
                    RemoteStatus(o, st);
                    break;
                }
                case Msg.MissionClose:
                {
                    int token = r.Int();
                    bool complete = r.Bool();
                    if (!_open.TryGetValue(token, out var o) || o.spec == null || o.spec.owner != from.id) return;
                    _s.RelayRaw(raw, from.peer, true);
                    RemoteClosed(token, complete);
                    break;
                }
                case Msg.MissionUse:
                {
                    int token = r.Int(), step = r.Int(), prop = r.Int();
                    if (!_open.TryGetValue(token, out var o) || o.spec == null) return;
                    if (o.spec.owner == CoopSession.LocalId) StoryMissions.CrewUse(token, step, prop);
                    else
                    {
                        var owner = CoopSession.Find(o.spec.owner);
                        if (owner != null && !owner.isLocal && owner.peer != from.peer) _s.SendRawTo(owner.peer, raw, true);
                    }
                    break;
                }
            }
        }

        /// <summary>Guest: a crew-mission message from the host (or relayed by it).</summary>
        public void OnClientMessage(Msg type, NetReader r)
        {
            if (!_active) return;
            switch (type)
            {
                case Msg.MissionOpen:
                {
                    var spec = ReadOpen(r);
                    if (spec.owner == CoopSession.LocalId) return;   // ours, echoed
                    RemoteOpened(spec);
                    break;
                }
                case Msg.MissionStatus:
                {
                    var st = ReadStatus(r);
                    if (_open.TryGetValue(st.token, out var o) && o.spec != null && o.spec.owner != CoopSession.LocalId) RemoteStatus(o, st);
                    break;
                }
                case Msg.MissionClose:
                {
                    int token = r.Int();
                    bool complete = r.Bool();
                    if (_open.TryGetValue(token, out var o) && o.spec != null && o.spec.owner != CoopSession.LocalId) RemoteClosed(token, complete);
                    break;
                }
                case Msg.MissionUse:
                {
                    int token = r.Int(), step = r.Int(), prop = r.Int();
                    if (_open.TryGetValue(token, out var o) && o.spec != null && o.spec.owner == CoopSession.LocalId) StoryMissions.CrewUse(token, step, prop);
                    break;
                }
                case Msg.StoryProgress:
                {
                    // The host's story moved on: ours follows it as soon as we can (Tick).
                    _hostStory = new HostStory { index = r.Int(), active = r.Bool(), hospital = r.String(), hotel = r.String() };
                    _storyDirty = true;
                    break;
                }
            }
        }

        void RemoteOpened(CrewMissionSpec spec)
        {
            if (spec == null || spec.token == 0) return;
            var o = Get(spec.token);
            bool fresh = o.spec == null;
            o.spec = spec;
            if (!fresh) return;
            string who = string.IsNullOrEmpty(spec.ownerName) ? "Your crewmate" : spec.ownerName;
            string what = spec.gig ? "an HSC gig" : "a mission";
            // Right there at the door with them: in we go together.
            if (NearDoor(spec) && StoryMissions.CanJoinCrew)
            {
                Toast("You follow " + who + " in: " + spec.title + ".");
                StoryMissions.JoinCrew(spec, o.status);
            }
            else Toast(who + " started " + what + ": " + spec.title + ". Join them at the CREW beacon on your map.");
        }

        void RemoteStatus(Open o, CrewMissionStatus st)
        {
            o.status = st;
            o.version++;
            var f = StoryMissions.Following ? StoryMissions.CrewSpec : null;
            if (f != null && f.token == st.token)
            {
                _appliedToken = st.token;
                _appliedVersion = o.version;
                StoryMissions.CrewStatus(st);
            }
        }

        void RemoteClosed(int token, bool complete)
        {
            if (_open.TryGetValue(token, out var o)) { RemoveBeacon(o); _open.Remove(token); }
            StoryMissions.CrewEnded(token, complete);
        }

        /// <summary>Host: everything a guest who just joined needs to know about the missions running now.</summary>
        public void SendAllTo(ulong peer)
        {
            if (!_active) return;
            // Where our story is: they play it while they're here.
            WriteStory();
            _s.SendTo(peer, _w, true);
            // Ours first (we may have been inside before anyone was here to tell).
            var mine = StoryMissions.OwnsArena ? StoryMissions.CrewSpec : null;
            if (mine != null)
            {
                mine.owner = CoopSession.LocalId;
                mine.ownerName = CoopProfile.Local().DisplayName;
                var o = Get(mine.token);
                o.spec = mine;
                o.status = StoryMissions.OwnStatus;
                _announcedOwn = mine.token;
            }
            foreach (var o in _open.Values)
            {
                if (o.spec == null) continue;
                WriteOpen(o.spec);
                _s.SendTo(peer, _w, true);
                if (o.status.HasValue)
                {
                    WriteStatus(o.status.Value);
                    _s.SendTo(peer, _w, true);
                }
            }
        }

        /// <summary>A player left: their missions close with them (crewmates inside come out, paid if it was done).</summary>
        public void OnPlayerLeft(byte id)
        {
            if (!_active) return;
            var gone = new List<int>();
            foreach (var kv in _open) if (kv.Value.spec != null && kv.Value.spec.owner == id) gone.Add(kv.Key);
            foreach (int token in gone) RemoteClosed(token, false);
        }

        // ================================================================== beacons

        static bool NearDoor(CrewMissionSpec s)
        {
            if (BountyHunters.LocalSpace != 0) return false;
            var me = CityPlayerSpawner.Player;
            if (me == null) return false;
            var d = me.transform.position - s.doorPos;
            if (Mathf.Abs(d.y) > 4f) return false;
            d.y = 0f;
            return d.sqrMagnitude < FollowRange * FollowRange;
        }

        void BuildBeacon(Open o)
        {
            var s = o.spec;
            try
            {
                var fwd = s.doorForward.sqrMagnitude > 0.01f ? s.doorForward.normalized : Vector3.forward;
                var side = Vector3.Cross(Vector3.up, fwd);
                // Beside the door (our own door for the same mission may stand on the very spot).
                var at = s.doorPos + side * 2.2f + fwd * 0.4f;
                string who = string.IsNullOrEmpty(s.ownerName) ? "CREWMATE" : s.ownerName.ToUpperInvariant();
                var color = new Color(0.35f, 1f, 0.6f);
                var p = StoryMissionRunner.BuildPost(at, fwd, "CREW " + (s.gig ? "GIG" : "MISSION"), s.title, who + " IS INSIDE", color, s.color, out var root);
                root.name = "Story Door - Crew " + s.token;
                var spec = s;
                p.prompt = () => "Join " + (string.IsNullOrEmpty(spec.ownerName) ? "your crewmate" : spec.ownerName) + ": " + spec.title;
                p.use = () =>
                {
                    if (!_open.TryGetValue(spec.token, out var cur)) return;
                    StoryMissions.JoinCrew(spec, cur.status);
                };
                var marker = MinimapMarker.Add(root.gameObject, MinimapIcon.Diamond, color, "+", "Crew: " + s.title, true, 24f, 32);
                marker.category = MapCategory.Quest;
                o.beacon = root.gameObject;
            }
            catch (System.Exception e) { Debug.LogException(e); }
        }

        static void RemoveBeacon(Open o)
        {
            if (o.beacon == null) return;
            o.beacon.SetActive(false);
            Object.Destroy(o.beacon);
            o.beacon = null;
        }

        Open Get(int token)
        {
            if (!_open.TryGetValue(token, out var o)) _open[token] = o = new Open();
            return o;
        }

        static void Toast(string text)
        {
            Debug.Log("[Coop] " + text);
            HUDMessages.Show(text, HUDTheme.Accent);
        }

        // ================================================================== messages

        void WriteOpen(CrewMissionSpec s)
        {
            _w.Reset(Msg.MissionOpen).Int(s.token).Byte(s.owner).String(s.ownerName ?? "").Bool(s.gig).String(s.missionId ?? "")
              .Int(s.zone).Int(s.seed).Int(s.level).Vec3(s.above).Vec3(s.outward).Vec3(s.exit).Quat(s.exitRot).String(s.facility ?? "")
              .Vec3(s.doorPos).Vec3(s.doorForward).String(s.title ?? "").Color(s.color);
        }

        static CrewMissionSpec ReadOpen(NetReader r) => new CrewMissionSpec
        {
            token = r.Int(), owner = r.Byte(), ownerName = r.String(), gig = r.Bool(), missionId = r.String(),
            zone = r.Int(), seed = r.Int(), level = r.Int(), above = r.Vec3(), outward = r.Vec3(), exit = r.Vec3(), exitRot = r.Quat(),
            facility = r.String(), doorPos = r.Vec3(), doorForward = r.Vec3(), title = r.String(), color = r.Color(),
        };

        void WriteStatus(CrewMissionStatus s)
        {
            byte flags = (byte)((s.stepStarted ? 1 : 0) | (s.allDone ? 2 : 0) | (s.finale ? 4 : 0));
            _w.Reset(Msg.MissionStatus).Int(s.token).Int(s.step).Byte(flags).Int(s.used).String(s.objective ?? "");
        }

        static CrewMissionStatus ReadStatus(NetReader r)
        {
            var s = new CrewMissionStatus { token = r.Int(), step = r.Int() };
            byte flags = r.Byte();
            s.stepStarted = (flags & 1) != 0;
            s.allDone = (flags & 2) != 0;
            s.finale = (flags & 4) != 0;
            s.used = r.Int();
            s.objective = r.String();
            return s;
        }
    }
}
