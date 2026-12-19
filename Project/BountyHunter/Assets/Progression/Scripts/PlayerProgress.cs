using System;
using System.Collections.Generic;
using UnityEngine;

namespace Progression
{
    /// <summary>Everything progression saves with the game.</summary>
    [Serializable]
    public class ProgressData
    {
        public int level = 1;
        public long xp;
        public int skillPoints;
        public List<NamedInt> ranks = new List<NamedInt>();
        public List<string> abilities = new List<string>();
        public string selectedAbility;
        public List<NamedDouble> stats = new List<NamedDouble>();
        public List<NamedInt> featTiers = new List<NamedInt>();
        public List<string> discovered = new List<string>();
    }

    [Serializable] public struct NamedInt { public string id; public int value; }
    [Serializable] public struct NamedDouble { public string id; public double value; }

    /// <summary>
    /// The player's level, XP, skill points, skill ranks, unlocked abilities, feats and lifetime stats.
    /// Earn XP with <see cref="AddXp"/> (bounties, driving, exploring... see <see cref="XpRewards"/>), count things
    /// with <see cref="AddStat"/> (feats pay skill points at milestones), spend points with <see cref="Upgrade"/> /
    /// <see cref="UnlockAbility"/>. Every level up gives <see cref="PointsPerLevel"/> skill point(s).
    /// </summary>
    public static class PlayerProgress
    {
        public const int MaxLevel = 50;
        public const int PointsPerLevel = 1;

        public static int Level { get; private set; } = 1;
        /// <summary>XP into the current level.</summary>
        public static long Xp { get; private set; }
        public static int SkillPoints { get; private set; }

        static readonly Dictionary<string, int> _ranks = new Dictionary<string, int>();
        static readonly List<string> _abilities = new List<string>();
        static readonly Dictionary<string, double> _stats = new Dictionary<string, double>();
        static readonly Dictionary<string, int> _featTiers = new Dictionary<string, int>();
        static readonly HashSet<string> _discovered = new HashSet<string>();
        static string _selectedAbility;

        /// <summary>Anything changed (HUD, skills window, the player's stats and abilities).</summary>
        public static event Action Changed;
        /// <summary>XP earned: amount, what for.</summary>
        public static event Action<long, string> XpGained;
        /// <summary>Reached a new level: level, skill points it gave.</summary>
        public static event Action<int, int> LeveledUp;
        /// <summary>Reached a feat milestone: feat, tier (1 = first), skill points it gave.</summary>
        public static event Action<FeatDef, int, int> FeatReached;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Reset();
            Changed = null;
            XpGained = null;
            LeveledUp = null;
            FeatReached = null;
        }

        static void Reset()
        {
            Level = 1;
            Xp = 0;
            SkillPoints = 0;
            _ranks.Clear();
            _abilities.Clear();
            _stats.Clear();
            _featTiers.Clear();
            _discovered.Clear();
            _selectedAbility = null;
        }

        // ================================================================== levels

        /// <summary>XP needed to go from <paramref name="level"/> to the next one.</summary>
        public static long XpToNext(int level)
        {
            if (level >= MaxLevel) return 0;
            int k = Mathf.Max(0, level - 1);
            return 500L + 175L * k + 6L * k * k;
        }

        /// <summary>XP needed for the current level (0 at max level).</summary>
        public static long XpNeeded => XpToNext(Level);
        public static float LevelFraction => Level >= MaxLevel ? 1f : Mathf.Clamp01(Xp / (float)Mathf.Max(1, XpNeeded));

        public static long TotalXp
        {
            get
            {
                long t = Xp;
                for (int l = 1; l < Level; l++) t += XpToNext(l);
                return t;
            }
        }

        /// <summary>Gives XP (levels up as many times as it covers).</summary>
        public static void AddXp(long amount, string reason = null)
        {
            if (amount <= 0) return;
            if (Level >= MaxLevel) { Raise(() => XpGained?.Invoke(amount, reason)); return; }
            Xp += amount;
            Raise(() => XpGained?.Invoke(amount, reason));
            while (Level < MaxLevel && Xp >= XpNeeded)
            {
                Xp -= XpNeeded;
                Level++;
                SkillPoints += PointsPerLevel;
                int lv = Level;
                Raise(() => LeveledUp?.Invoke(lv, PointsPerLevel));
                SetStatAtLeast(Feats.LevelStat, Level);
            }
            if (Level >= MaxLevel) Xp = 0;
            RaiseChanged();
        }

        /// <summary>Gives skill points straight away (rewards, debug).</summary>
        public static void AddSkillPoints(int points)
        {
            if (points <= 0) return;
            SkillPoints += points;
            RaiseChanged();
        }

        // ================================================================== skills

        public static int RankOf(string skillId) => skillId != null && _ranks.TryGetValue(skillId, out int r) ? r : 0;
        public static int RankOf(SkillDef s) => s != null ? RankOf(s.id) : 0;

        /// <summary>Why the next rank of a skill can't be bought right now (null = it can).</summary>
        public static string CheckUpgrade(SkillDef s)
        {
            if (s == null) return "Unknown skill.";
            int r = RankOf(s);
            if (r >= s.MaxRank) return "Maxed out.";
            if (Level < s.LevelFor(r + 1)) return "Needs level " + s.LevelFor(r + 1) + ".";
            if (SkillPoints < s.CostFor(r + 1)) return "Needs " + s.CostFor(r + 1) + " skill point" + (s.CostFor(r + 1) == 1 ? "" : "s") + ".";
            return null;
        }

        public static bool Upgrade(SkillDef s)
        {
            if (CheckUpgrade(s) != null) return false;
            int r = RankOf(s);
            SkillPoints -= s.CostFor(r + 1);
            _ranks[s.id] = r + 1;
            RaiseChanged();
            return true;
        }

        /// <summary>Points spent on skills (refundable by <see cref="Respec"/>).</summary>
        public static int PointsInSkills
        {
            get
            {
                int n = 0;
                foreach (var s in SkillTree.All)
                    for (int r = 1; r <= RankOf(s); r++) n += s.CostFor(r);
                return n;
            }
        }

        /// <summary>Refunds every skill rank (abilities stay unlocked).</summary>
        public static void Respec()
        {
            SkillPoints += PointsInSkills;
            _ranks.Clear();
            RaiseChanged();
        }

        // ================================================================== abilities

        public static IReadOnlyList<string> UnlockedAbilities => _abilities;
        public static bool HasAbility(string id) => id != null && _abilities.Contains(id);

        public static string CheckUnlock(AbilityUnlock a)
        {
            if (a == null) return "Unknown ability.";
            if (HasAbility(a.id)) return "Already unlocked.";
            if (Level < a.level) return "Needs level " + a.level + ".";
            if (SkillPoints < a.cost) return "Needs " + a.cost + " skill points.";
            return null;
        }

        public static bool UnlockAbility(AbilityUnlock a)
        {
            if (CheckUnlock(a) != null) return false;
            SkillPoints -= a.cost;
            _abilities.Add(a.id);
            RaiseChanged();
            return true;
        }

        /// <summary>Id of the active ability the player last selected (restored on load).</summary>
        public static string SelectedAbility
        {
            get => _selectedAbility;
            set { _selectedAbility = value; }
        }

        // ================================================================== stats & feats

        public static double Stat(string id) => id != null && _stats.TryGetValue(id, out double v) ? v : 0d;

        /// <summary>Adds to a lifetime counter (feats check their milestones).</summary>
        public static void AddStat(string id, double amount)
        {
            if (string.IsNullOrEmpty(id) || amount <= 0d) return;
            _stats[id] = Stat(id) + amount;
            CheckFeats(id);
        }

        /// <summary>Raises a counter to at least <paramref name="value"/> (e.g. the highest level reached).</summary>
        public static void SetStatAtLeast(string id, double value)
        {
            if (string.IsNullOrEmpty(id) || value <= Stat(id)) return;
            _stats[id] = value;
            CheckFeats(id);
        }

        /// <summary>Milestones of a feat already reached.</summary>
        public static int FeatTier(FeatDef f) => f != null && _featTiers.TryGetValue(f.id, out int t) ? t : 0;

        static void CheckFeats(string statId)
        {
            bool any = false;
            foreach (var f in Feats.All)
            {
                if (f.stat != statId) continue;
                double v = Stat(statId);
                int tier = FeatTier(f);
                while (tier < f.thresholds.Length && v >= f.thresholds[tier])
                {
                    int points = f.points[Mathf.Min(tier, f.points.Length - 1)];
                    tier++;
                    _featTiers[f.id] = tier;
                    SkillPoints += points;
                    any = true;
                    var feat = f;
                    int t = tier;
                    Raise(() => FeatReached?.Invoke(feat, t, points));
                    long xp = f.xpPerTier * t;
                    if (xp > 0) AddXp(xp, feat.title);
                }
            }
            if (any) RaiseChanged();
        }

        // ================================================================== places

        public static bool IsDiscovered(string key) => key != null && _discovered.Contains(key);

        /// <summary>Marks a place found (returns true the first time).</summary>
        public static bool Discover(string key)
        {
            if (string.IsNullOrEmpty(key) || !_discovered.Add(key)) return false;
            AddStat(Feats.PlacesStat, 1d);
            RaiseChanged();
            return true;
        }

        public static int DiscoveredCount => _discovered.Count;

        // ================================================================== save / load

        public static ProgressData Capture()
        {
            var d = new ProgressData { level = Level, xp = Xp, skillPoints = SkillPoints, selectedAbility = _selectedAbility };
            foreach (var kv in _ranks) d.ranks.Add(new NamedInt { id = kv.Key, value = kv.Value });
            d.abilities.AddRange(_abilities);
            foreach (var kv in _stats) d.stats.Add(new NamedDouble { id = kv.Key, value = kv.Value });
            foreach (var kv in _featTiers) d.featTiers.Add(new NamedInt { id = kv.Key, value = kv.Value });
            d.discovered.AddRange(_discovered);
            return d;
        }

        /// <summary>Loads a save's progression (null = a new game at level 1).</summary>
        public static void Load(ProgressData d)
        {
            Reset();
            if (d != null)
            {
                Level = Mathf.Clamp(d.level, 1, MaxLevel);
                Xp = Math.Max(0, d.xp);
                SkillPoints = Math.Max(0, d.skillPoints);
                _selectedAbility = d.selectedAbility;
                if (d.ranks != null)
                    foreach (var r in d.ranks)
                    {
                        var s = SkillTree.Find(r.id);
                        if (s != null) _ranks[r.id] = Mathf.Clamp(r.value, 0, s.MaxRank);
                    }
                if (d.abilities != null) foreach (var a in d.abilities) if (!string.IsNullOrEmpty(a) && !_abilities.Contains(a)) _abilities.Add(a);
                if (d.stats != null) foreach (var s in d.stats) if (!string.IsNullOrEmpty(s.id)) _stats[s.id] = s.value;
                if (d.featTiers != null) foreach (var f in d.featTiers) if (!string.IsNullOrEmpty(f.id)) _featTiers[f.id] = f.value;
                if (d.discovered != null) foreach (var k in d.discovered) if (!string.IsNullOrEmpty(k)) _discovered.Add(k);
            }
            RaiseChanged();
        }

        // ================================================================== events

        public static void RaiseChanged() => Raise(() => Changed?.Invoke());

        static void Raise(Action a)
        {
            try { a(); }
            catch (Exception e) { Debug.LogException(e); }
        }
    }
}
