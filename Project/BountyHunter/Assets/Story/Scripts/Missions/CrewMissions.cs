using UnityEngine;

namespace Story
{
    /// <summary>
    /// Co-op: a mission or gig arena as the crew sees it. Whoever goes through a mission door runs the mission in their
    /// game (its enemies, its steps); this is everything another hunter's game needs to build the same room in the same
    /// place and come in with them (<see cref="StoryMissions.JoinCrew"/>).
    /// </summary>
    public sealed class CrewMissionSpec
    {
        /// <summary>The arena's place (<see cref="Bounties.BountyHunters.LocalSpace"/> for everyone inside it).</summary>
        public int token;
        /// <summary>Co-op player id of the hunter whose game runs it (set by co-op).</summary>
        public byte owner;
        public string ownerName = "";
        public bool gig;
        /// <summary>Story missions: the mission's id.</summary>
        public string missionId = "";
        /// <summary>Gigs: what they're made from (<see cref="StoryGigs.Make(Districts.ZoneId, int, int)"/>).</summary>
        public int zone, seed, level;
        public Vector3 above, outward, exit;
        public Quaternion exitRot = Quaternion.identity;
        public string facility = "";
        /// <summary>The door on the street (crewmates join there).</summary>
        public Vector3 doorPos, doorForward;
        public string title = "";
        public Color color = Color.white;
    }

    /// <summary>Co-op: how far the owner's game has got with a crew mission.</summary>
    public struct CrewMissionStatus
    {
        public int token;
        public int step;
        public bool stepStarted, allDone, finale;
        /// <summary>The props of a "use several" step that have been used (bit per prop).</summary>
        public int used;
        /// <summary>What the owner's tracker says (counts, timers).</summary>
        public string objective;

        public bool SameAs(CrewMissionStatus o) =>
            token == o.token && step == o.step && stepStarted == o.stepStarted && allDone == o.allDone && finale == o.finale &&
            used == o.used && objective == o.objective;
    }
}
