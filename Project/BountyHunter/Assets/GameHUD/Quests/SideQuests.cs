using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameHUD
{
    /// <summary>
    /// A side quest: someone in the city who wants something done. Subclass it, register the instance with
    /// <see cref="SideQuests.Register"/> and the quest tracker (left side of the HUD) shows its title, what to do
    /// next and how far away that is while it's <see cref="Active"/>. Keep the quest's progress somewhere that's
    /// saved (e.g. a <c>Progression.PlayerProgress</c> stat).
    /// </summary>
    public abstract class SideQuest
    {
        /// <summary>Short unique id ("drunk_beer").</summary>
        public abstract string Id { get; }
        public abstract string Title { get; }
        /// <summary>Accepted and not finished yet (shown in the tracker).</summary>
        public abstract bool Active { get; }
        /// <summary>Finished (for good).</summary>
        public abstract bool Done { get; }
        /// <summary>What to do next ("Buy a Case of Beer at a 24/7 store").</summary>
        public abstract string Objective { get; }
        /// <summary>Where the next step happens (null: nowhere in particular).</summary>
        public virtual Vector3? Target => null;
        public virtual Color Accent => new Color(1f, 0.78f, 0.25f);
        /// <summary>The small label above the title ("SIDE QUEST", "TUTORIAL  3 / 9").</summary>
        public virtual string Kicker => "SIDE QUEST";
        /// <summary>When several quests are active the tracker shows the highest priority one (the tutorial first).</summary>
        public virtual int Priority => 0;
        /// <summary>Shown in the big tracker (bigger box and text): the tutorial, so new players can't miss it.</summary>
        public virtual bool Large => false;
    }

    /// <summary>Every side quest in the game, and which one the tracker shows.</summary>
    public static class SideQuests
    {
        static readonly List<SideQuest> _all = new List<SideQuest>();

        /// <summary>A quest was accepted, moved on to its next step, or finished: (quest, "accepted" / "step" / "done").</summary>
        public static event Action<SideQuest, string> Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _all.Clear(); Changed = null; }

        public static IReadOnlyList<SideQuest> All => _all;

        public static void Register(SideQuest q)
        {
            if (q != null && !_all.Contains(q)) _all.Add(q);
        }

        /// <summary>The quest the tracker shows: the active one with the highest priority, first registered on a tie (null if none).</summary>
        public static SideQuest Tracked
        {
            get
            {
                SideQuest best = null;
                foreach (var q in _all)
                    if (q.Active && (best == null || q.Priority > best.Priority)) best = q;
                return best;
            }
        }

        public static void Unregister(SideQuest q) => _all.Remove(q);

        public static void Notify(SideQuest q, string what)
        {
            try { Changed?.Invoke(q, what); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }
}
