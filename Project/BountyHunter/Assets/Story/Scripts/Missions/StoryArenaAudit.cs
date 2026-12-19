using System;
using System.Collections.Generic;
using System.Text;
using Districts;
using UnityEngine;

namespace Story
{
    /// <summary>
    /// Checks every mission arena for things in the walls or in each other: builds each arena the forty missions and
    /// the HSC gigs use (far off, out of sight), places their props the way the runner does (<see cref="StoryArenas.PlaceProp"/>),
    /// logs what's wrong and throws it all away again. Play mode only (the arenas are built from play-mode pieces).
    /// Tools ▸ Story ▸ Audit Mission Arenas, or call <see cref="Run"/> from a test.
    /// </summary>
    public static class StoryArenaAudit
    {
        /// <summary>Builds and checks them all. Returns the number of problems logged (-1: not in play mode).</summary>
        public static int Run(bool logMoves = false)
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[Arena audit] Run it in play mode.");
                return -1;
            }
            var todo = new List<MissionDef>();
            var seen = new HashSet<string>();
            foreach (var m in StoryMissionList.All) Add(m, todo, seen);
            foreach (ZoneId z in Enum.GetValues(typeof(ZoneId)))
            {
                StoryGigs.Range(z, out int min, out int max);
                for (int seed = 0; seed < 60; seed++) Add(StoryGigs.Make(z, seed, (min + max) / 2), todo, seen);
            }
            int problems = 0, i = 0;
            var report = new StringBuilder();
            foreach (var m in todo)
            {
                var at = new Vector3(-30000f + (i++) * 200f, 0f, -30000f);
                var issues = new List<string>();
                var notes = new List<string>();
                StoryArena a = null;
                try
                {
                    a = StoryArenas.Build(m, at, Vector3.back, at + Vector3.back * 3f, Quaternion.identity, "Audit Hotel");
                    if (a == null) { issues.Add("didn't build"); }
                    else
                    {
                        StoryArenas.AuditLayout(a, issues);
                        foreach (var s in m.steps)
                        {
                            if (s.kind == StepKind.Use && a.loot == null)
                            {
                                var pose = StoryArenas.UsePose(a);
                                StoryArenas.PlaceProp(a, s.prop, pose, out var go);
                                StoryArenas.AuditProp(a, go, pose, issues, notes);
                            }
                            else if (s.kind == StepKind.Multi)
                                for (int k = 0; k < Mathf.Max(1, s.count); k++)
                                {
                                    var pose = StoryArenas.MultiPose(a, k);
                                    StoryArenas.PlaceProp(a, s.prop, pose, out var go);
                                    StoryArenas.AuditProp(a, go, pose, issues, notes);
                                }
                        }
                    }
                }
                catch (Exception e)
                {
                    issues.Add("threw " + e.GetType().Name + ": " + e.Message);
                    Debug.LogException(e);
                }
                finally
                {
                    if (a != null && a.root != null) UnityEngine.Object.DestroyImmediate(a.root.gameObject);
                }
                problems += issues.Count;
                if (issues.Count == 0 && (!logMoves || notes.Count == 0)) continue;
                report.Append("\n").Append(Name(m)).Append(':');
                foreach (var s in issues) report.Append("\n   ! ").Append(s);
                if (logMoves) foreach (var s in notes) report.Append("\n   - ").Append(s);
            }
            string head = "[Arena audit] " + todo.Count + " arena set-ups checked, " + problems + " problem(s).";
            if (problems > 0) Debug.LogWarning(head + report);
            else Debug.Log(head + report);
            return problems;
        }

        /// <summary>One of each arena / variant / prop set-up.</summary>
        static void Add(MissionDef m, List<MissionDef> todo, HashSet<string> seen)
        {
            if (m == null) return;
            var key = new StringBuilder().Append(m.arena).Append('/').Append(m.variant).Append('/').Append(m.hazards);
            foreach (var s in m.steps)
                if (s.kind == StepKind.Use || s.kind == StepKind.Multi) key.Append('/').Append(s.kind).Append(s.prop).Append(s.count);
            if (seen.Add(key.ToString())) todo.Add(m);
        }

        static string Name(MissionDef m) =>
            m.arena + " v" + m.variant + " (" + (m.number > 0 ? "mission " + m.number + " " + m.id : m.id) + ")";
    }
}
