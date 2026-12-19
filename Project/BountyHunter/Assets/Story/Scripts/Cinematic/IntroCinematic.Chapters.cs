using System;
using System.Collections;
using System.Collections.Generic;
using CyberpunkCity;
using Districts;
using UnityEngine;
using Voices;

namespace Story
{
    /// <summary>
    /// Chapter films: a short flight over the real district (from high above it, then down one of its streets) with
    /// a title card and the narrator, played when the story first takes the hunter into that part of the city.
    /// "subs", "slums", "rich" and "hotel" (the last hotel, before the end). Hold Space to skip.
    /// </summary>
    public partial class IntroCinematic
    {
        /// <summary>
        /// Plays the chapter film <paramref name="id"/> ("subs", "slums", "rich" or "hotel"). Returns true if it
        /// started. <paramref name="done"/> is called exactly once: when the film ends (or is skipped), or straight
        /// away if it can't play (unknown id, or another cinematic is already playing).
        /// </summary>
        public static bool PlayChapter(string id, Action done)
        {
            var key = (id ?? "").Trim().ToLowerInvariant();
            if (!ChapterText.ContainsKey(key) || Current != null)
            {
                try { done?.Invoke(); }
                catch (Exception e) { Debug.LogException(e); }
                return false;
            }
            var c = PlayFilm("chapter-" + key, PlayerHero, done);
            c._film = () => c.Chapter(key);
            return true;
        }

        /// <summary>The chapters' title cards and narration (text, and how the narrator says it).</summary>
        static readonly Dictionary<string, (string big, string small, (string text, string spoken)[] lines)> ChapterText =
            new Dictionary<string, (string, string, (string, string)[])>
            {
                ["subs"] = ("THE SUBS", "CHAPTER TWO", new[]
                {
                    ("The Subs. Fences, lawns and quiet streets, for the people who still have something to lose.", (string)null),
                    ("Smugglers, fences and forgers hide behind the hedges. HSC calls them pests, and sends hunters like you.",
                     "Smugglers, fences and forgers hide behind the hedges. H.S.C. calls them pests, and sends hunters like you."),
                }),
                ["slums"] = ("THE SLUMS", "CHAPTER THREE", new[]
                {
                    ("The Slums. You were born here, long before HSC owned your name.", "The Slums. You were born here, long before H.S.C. owned your name."),
                    ("The streets remember you, even if you don't remember them.", (string)null),
                    ("Crime bosses run the blocks. HSC runs the crime bosses.", "Crime bosses run the blocks. H.S.C. runs the crime bosses."),
                }),
                ["rich"] = ("THE RICH DISTRICT", "CHAPTER FOUR", new[]
                {
                    ("The Rich district. Clean air, gold glass, and prices three times higher for anyone who doesn't belong.", (string)null),
                    ("Up here, criminals give orders from penthouses, and HSC sends them flowers.", "Up here, criminals give orders from penthouses, and H.S.C. sends them flowers."),
                    ("Somewhere up there are the people who decided what your life was worth.", (string)null),
                }),
                ["hotel"] = ("THE HOTEL", "FINAL CHAPTER", new[]
                {
                    ("The hotel. Marchetti owns the top floors, and HSC keeps a room up there it never puts on a bill.",
                     "The hotel. Marchetti owns the top floors, and H.S.C. keeps a room up there it never puts on a bill."),
                    ("Floor after floor of guards, cameras, and people who owe HSC a favour.", "Floor after floor of guards, cameras, and people who owe H.S.C. a favour."),
                    ("Whatever they took from you, it's up there.", (string)null),
                }),
            };

        IEnumerator Chapter(string key)
        {
            var (big, small, lines) = ChapterText[key];
            foreach (var (text, spoken) in lines)
                try { VoiceBank.Prefetch(VoiceCast.Narrator, spoken ?? text); }
                catch (Exception e) { Debug.LogException(e); }
            ClearSet();
            CityLook();
            if (key == "hotel") HotelFlight();
            else ZoneFlight(key == "subs" ? ZoneId.Subs : key == "slums" ? ZoneId.Slums : ZoneId.Rich);
            Also(FadeBlack(0f, 1.6f));
            Also(TitleCard(big, small, 1.1f, 4.4f));
            yield return Wait(5.6f);
            for (int i = 0; i < lines.Length; i++)
            {
                if (i == 1) NextChapterShot();
                yield return Narrate(lines[i].text, lines[i].spoken);
            }
            yield return Wait(1.2f);
            yield return FadeBlack(1f, 0.9f);
        }

        Action _chapterNext;

        /// <summary>Cuts to the chapter's second shot (once).</summary>
        void NextChapterShot()
        {
            var next = _chapterNext;
            _chapterNext = null;
            next?.Invoke();
        }

        /// <summary>High over the district, circling it; then (on the second line) a glide down one of its streets.</summary>
        void ZoneFlight(ZoneId zone)
        {
            FindZoneStreet(zone, out var a, out var b);
            var center = CityZones.HasLayout ? CityZones.LabelPoint(zone) : (a + b) * 0.5f;
            float span = 160f;
            foreach (var (z, r) in CityZones.Regions)
                if (z == zone && r.Contains(new Vector2(center.x, center.z))) { span = Mathf.Max(r.width, r.height); break; }
            center.y = GroundAt(center, a.y);
            float radius = Mathf.Clamp(span * 0.42f, 70f, 150f);
            float a0 = UnityEngine.Random.Range(0f, 360f);
            // High enough to clear every roof on the circle.
            float h = center.y + 55f;
            for (int i = 0; i <= 12; i++)
            {
                var p = Orbit(center, radius, a0 + i * 5f, 0f);
                h = Mathf.Max(h, RoofAt(p) + 22f);
            }
            float height = h - center.y;
            ShotF(16f, t =>
            {
                var p = Orbit(center, radius, a0 + t * 60f, height - t * 6f);
                var look = center + Vector3.up * 4f;
                return (p, Look(p, look), 50f);
            });
            _chapterNext = () =>
            {
                var dir = (b - a).normalized;
                float clear = 0f;
                for (int i = 0; i <= 8; i++) clear = Mathf.Max(clear, RoofAt(Vector3.Lerp(a, b, i / 8f)) - a.y);
                float hi = Mathf.Max(26f, clear + 8f), lo = Mathf.Max(13f, clear + 4f);
                _flash = 0.15f;
                ShotF(16f, t =>
                {
                    var p = Vector3.Lerp(a, b, 0.1f + t * 0.75f) + Vector3.up * Mathf.Lerp(hi, lo, t);
                    var look = p + dir * 40f + Vector3.down * Mathf.Lerp(hi * 0.55f, lo * 0.5f, t);
                    return (p, Look(p, look), 52f);
                });
            };
        }

        /// <summary>Up the hotel's front from across the street; then (on the second line) round its roof.</summary>
        void HotelFlight()
        {
            var f = StoryHotel();
            if (f == null || f.root == null) { ZoneFlight(ZoneId.Rich); return; }
            var bounds = new Bounds(f.door, Vector3.one);
            foreach (var r in f.root.GetComponentsInChildren<Renderer>())
                if (r.enabled && !(r is ParticleSystemRenderer)) bounds.Encapsulate(r.bounds);
            float top = Mathf.Max(bounds.max.y, f.door.y + 20f);
            var outw = f.outward;
            outw.y = 0f;
            outw = outw.sqrMagnitude > 1e-4f ? outw.normalized : Vector3.back;
            var side = Vector3.Cross(Vector3.up, outw);
            var door = f.door;
            float back = Mathf.Max(34f, (top - door.y) * 0.55f);
            ShotF(16f, t =>
            {
                var p = door + outw * back + side * Mathf.Lerp(-10f, 6f, t) + Vector3.up * Mathf.Lerp(3f, (top - door.y) * 0.45f, t);
                var look = door + Vector3.up * Mathf.Lerp((top - door.y) * 0.35f, (top - door.y) * 0.85f, t);
                return (p, Look(p, look), 48f);
            });
            var roof = Mathf.Max(bounds.extents.x, bounds.extents.z) > 3f ? new Vector3(bounds.center.x, top, bounds.center.z) : new Vector3(door.x, top, door.z) - outw * 6f;
            // The crown from the street side, a little above the roof line with the skyline behind it. (An orbit had
            // to clear the taller towers round the hotel and ended up looking straight down at the streets.) The
            // street axis in front of the door is the open air the first shot already flew through.
            var crest = door + outw * (back * 1.15f) + Vector3.up * (top - door.y + 9f);
            _chapterNext = () =>
            {
                _flash = 0.15f;
                ShotF(16f, t =>
                {
                    var p = crest + side * Mathf.Lerp(-12f, 12f, t) + Vector3.up * Mathf.Lerp(0f, 3f, t) - outw * (back * 0.25f * t);
                    return (p, Look(p, roof + Vector3.up * 2f), 46f);
                });
            };
        }

        /// <summary>The hotel the story uses (the one its missions picked; else the nearest in the Rich district).</summary>
        static Facility StoryHotel()
        {
            Facility best = null;
            foreach (var f in CityFacilities.OfKind(FacilityKind.Hotel))
                if (StoryState.HasFlag("story-hotel:" + f.id)) return f;
            var from = CityPlayerSpawner.Player != null ? CityPlayerSpawner.Player.transform.position : Vector3.zero;
            float bestD = float.MaxValue;
            foreach (var f in CityFacilities.OfKind(FacilityKind.Hotel))
            {
                float d = (f.door - from).sqrMagnitude + (f.zone == ZoneId.Rich ? 0f : 1e9f);
                if (d < bestD) { bestD = d; best = f; }
            }
            return best;
        }

        static Vector3 Orbit(Vector3 c, float radius, float deg, float up) =>
            c + new Vector3(Mathf.Sin(deg * Mathf.Deg2Rad), 0f, Mathf.Cos(deg * Mathf.Deg2Rad)) * radius + Vector3.up * up;

        /// <summary>The highest thing under <paramref name="p"/> (roofs, trees, the ground).</summary>
        static float RoofAt(Vector3 p) =>
            Physics.Raycast(new Vector3(p.x, 900f, p.z), Vector3.down, out var hit, 1500f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : p.y;

        static float GroundAt(Vector3 p, float fallback)
        {
            // The lowest of a few hits round the point: the street, not a roof.
            float y = float.MaxValue;
            foreach (var o in new[] { Vector3.zero, new Vector3(6f, 0f, 0f), new Vector3(-6f, 0f, 0f), new Vector3(0f, 0f, 6f), new Vector3(0f, 0f, -6f) })
                if (Physics.Raycast(new Vector3(p.x + o.x, 900f, p.z + o.z), Vector3.down, out var hit, 1500f, ~0, QueryTriggerInteraction.Ignore))
                    y = Mathf.Min(y, hit.point.y);
            return y < float.MaxValue ? y : fallback;
        }

        // ================================================================== the script (baked by Tools ▸ Voices ▸ Bake Voice Lines)

        [VoiceScript]
        static IEnumerable<ScriptedLine> ChapterScript()
        {
            foreach (var kv in ChapterText)
                foreach (var (text, spoken) in kv.Value.lines)
                    yield return new ScriptedLine(VoiceCast.Narrator, text, spoken, "Chapter: " + kv.Key);
        }
    }
}
