using System;
using System.Collections;
using System.Collections.Generic;
using Bounties;
using CyberpunkCity;
using Devices;
using Districts;
using UnityEngine;
using Voices;

namespace Story
{
    /// <summary>
    /// The films that aren't the intro: the memories on the memory chips (played with WATCH) and the three finale
    /// scenes on the hotel roof (the recognition, then sparing her or ending it). Same rules as the intro: built
    /// in code, hold Space to skip, the game's camera and HUD come back afterwards.
    /// </summary>
    public partial class IntroCinematic
    {
        Func<IEnumerator> _film;
        string _filmName = "";
        List<MemoryLine> _filmLines;

        /// <summary>Plays a memory chip's film (the player chose WATCH).</summary>
        public static IntroCinematic PlayMemory(MemoryRecord rec, Action done)
        {
            if (rec == null) { done?.Invoke(); return null; }
            if (Current != null) return Current;
            var c = PlayFilm("memory-" + rec.id, PlayerHero, done);
            c._filmLines = rec.lines;
            c._film = () => c.MemoryFilm(rec);
            return c;
        }

        /// <summary>One of the finale films on the hotel roof: "recognition", "spare" or "end".</summary>
        public static IntroCinematic PlayFinale(string which, Transform roof, Action done)
        {
            if (Current != null) return Current;
            var c = PlayFilm(which, PlayerHero, done);
            c._filmLines = FinaleLines(which);
            c._film = which switch
            {
                "spare" => () => c.Spare(roof),
                "end" => () => c.End(roof),
                _ => () => c.Recognition(roof),
            };
            return c;
        }

        static Characters.CharacterDefinition PlayerHero => Characters.PlayerCharacter.Local != null ? Characters.PlayerCharacter.Local.Definition : null;

        static IntroCinematic PlayFilm(string name, Characters.CharacterDefinition hero, Action done)
        {
            var c = Play(hero, Phase.None, done);
            c._filmName = name;
            return c;
        }

        /// <summary>Runs a film instead of the intro (called from <see cref="Run"/> once the screen is taken over).</summary>
        IEnumerator RunFilm()
        {
            try
            {
                if (_filmLines != null)
                    foreach (var l in _filmLines) VoiceBank.Prefetch(l.Voice, string.IsNullOrEmpty(l.spoken) ? l.text : l.spoken);
            }
            catch (Exception e) { Debug.LogException(e); }
            StartMusic();
            _musicWant = 0.4f;
            _letterboxWant = 1f;
            SceneName = _filmName;
            yield return Step(_film());
            if (_skip) { Voice.StopAll(); yield return FadeBlack(1f, 0.4f, true); }
            EndScene();
            StopMusic();
            SceneName = "";
            // Back to the game from black.
            ScreenFade.Run(0f, 0.15f, 0.9f, null);
            Finish();
        }

        // ================================================================== cast

        /// <summary>The father: the hunter picked on the select screen (or, once you play as her, the one you played before).</summary>
        Characters.CharacterDefinition FatherDef => StoryState.PlaysDaughter ? Characters.CharacterRoster.Find(StoryState.FormerCharacter) ?? _hero : _hero;

        static Characters.CharacterDefinition DaughterDef => Characters.CharacterRoster.Find("daughter");

        Bounties.BountyRig Dad(Transform parent, Vector3 pos, float yaw, string name = "Father")
        {
            var def = FatherDef;
            if (def != null && def.Id == "daughter") def = null;
            return CineKit.Hero(parent, pos, yaw, def, name);
        }

        /// <summary>The daughter: the scan model, a child (about 1.2 m) in the old memories.</summary>
        static Bounties.BountyRig Girl(Transform parent, Vector3 pos, float yaw, bool child, string name = "Daughter")
        {
            var def = DaughterDef;
            if (def == null || def.model == null) return CineKit.Person(parent, pos, yaw, DaughterLook(), name, child ? 0.66f : 0.94f);
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            holder.localPosition = pos;
            holder.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var rig = Characters.CharacterModels.Spawn(def, holder, child ? 0.42f : 0.55f, child ? 1.2f : 0f);
            if (rig != null) rig.AlwaysPose = true;
            return rig;
        }

        /// <summary>Turns a person into a hologram (the personality backups).</summary>
        static void Holo(Bounties.BountyRig rig, Color c, float strength = 1.4f)
        {
            if (rig == null) return;
            var m = CineKit.Holo(c, strength);
            foreach (var r in rig.GetComponentsInChildren<Renderer>())
            {
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++) ms[i] = m;
                r.sharedMaterials = ms;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        static Vector3 HeadOf(Bounties.BountyRig rig, Vector3 fallback) => rig != null && rig.Head != null ? rig.Head.position : fallback;

        IEnumerator Line(MemoryRecord r, int i)
        {
            if (r == null || i < 0 || i >= r.lines.Count) yield break;
            var l = r.lines[i];
            yield return Say(l.Voice, l.Name, l.Color, l.text, l.spoken);
        }

        IEnumerator Say(Speaker who, string name, string text, string spoken = null) =>
            Say(MemoryLibrary.VoiceOf(who), name ?? MemoryLibrary.NameOf(who), MemoryLibrary.ColorOf(who), text, spoken);

        /// <summary>The chip "boots": its label types out on black, then the memory fades in.</summary>
        IEnumerator ChipBoot(MemoryRecord rec)
        {
            SetBlack(1f);
            _bootPanel.gameObject.SetActive(true);
            _boot.color = rec.accent;
            var sb = new System.Text.StringBuilder();
            foreach (var l in new[] { "MEMORY CHIP  //  " + rec.label, "INTEGRITY CHECK ........ OK", "DECRYPTING ........ OK", "", "<b>" + rec.title.ToUpperInvariant() + "</b>" })
            {
                sb.AppendLine(l);
                _boot.text = sb.ToString();
                Sfx(CineKit.Beep, 0.25f);
                yield return Wait(0.3f);
            }
            yield return Wait(0.8f);
            _bootPanel.gameObject.SetActive(false);
            _boot.color = new Color(0.45f, 1f, 0.85f);
        }

        IEnumerator MemoryFilm(MemoryRecord rec)
        {
            yield return ChipBoot(rec);
            switch (rec.id)
            {
                case MemoryLibrary.Med0001: yield return MemOperation(rec, false); break;
                case MemoryLibrary.Med0002: yield return MemOperation(rec, true); break;
                case MemoryLibrary.CrashNight: yield return MemCrashNight(rec); break;
                case MemoryLibrary.TestFacility: yield return MemTestFacility(rec); break;
                case MemoryLibrary.Her: yield return MemBackup(rec, true); break;
                case MemoryLibrary.Him: yield return MemBackup(rec, false); break;
                case MemoryLibrary.WipeLog: yield return MemWipeLog(rec); break;
                case MemoryLibrary.Stalbert3026: yield return MemRallyTape(rec); break;
                case MemoryLibrary.Birthday: yield return MemBirthday(rec); break;
                case MemoryLibrary.FreeSynth: yield return MemFreeSynth(rec); break;
                case MemoryLibrary.TheBill: yield return MemTheBill(rec); break;
                case MemoryLibrary.Home: yield return MemHome(rec); break;
                case MemoryLibrary.Decommissioned: yield return MemDecommissioned(rec); break;
                case MemoryLibrary.Hunter0417: yield return MemHunter0417(rec); break;
                case MemoryLibrary.TheWatch: yield return MemTheWatch(rec); break;
                case MemoryLibrary.Trial40: yield return MemTrial40(rec); break;
                case MemoryLibrary.Orchestrated: yield return MemOrchestrated(rec); break;
                default:
                    for (int i = 0; i < rec.lines.Count; i++) yield return Line(rec, i);
                    break;
            }
        }

        // ================================================================== HSC-MED-0001 / 0002: the operating room

        IEnumerator MemOperation(MemoryRecord rec, bool her)
        {
            var s = NewSet(her ? "mem-0002" : "mem-0001");
            Stage(new Color(0.03f, 0.06f, 0.065f), new Color(0.05f, 0.09f, 0.1f), 0.02f,
                  new Color(0.3f, 0.4f, 0.41f), new Color(0.2f, 0.27f, 0.28f), new Color(0.07f, 0.09f, 0.09f));
            var cyan = new Color(0.3f, 0.9f, 0.95f);
            var steel = CineKit.Lit(new Color(0.6f, 0.62f, 0.65f), 0.9f, 0.7f);
            var dark = CineKit.Lit(new Color(0.08f, 0.09f, 0.1f), 0.3f, 0.6f);
            var wallM = CineKit.Lit(new Color(0.46f, 0.56f, 0.56f), 0f, 0.45f);
            CineKit.Box(s, new Vector3(0f, -0.1f, 0f), new Vector3(12f, 0.2f, 12f), CineKit.Lit(new Color(0.4f, 0.5f, 0.5f), 0f, 0.85f), shadows: false);
            CineKit.Box(s, new Vector3(0f, 3.45f, 0f), new Vector3(12f, 0.1f, 12f), CineKit.Lit(new Color(0.2f, 0.24f, 0.25f)), shadows: false);
            foreach (var (pos, size) in new[]
            {
                (new Vector3(0f, 1.7f, -5f), new Vector3(12f, 3.4f, 0.2f)), (new Vector3(0f, 1.7f, 5f), new Vector3(12f, 3.4f, 0.2f)),
                (new Vector3(-5f, 1.7f, 0f), new Vector3(0.2f, 3.4f, 12f)), (new Vector3(5f, 1.7f, 0f), new Vector3(0.2f, 3.4f, 12f)),
            })
                CineKit.Box(s, pos, size, wallM);
            CineKit.Box(s, new Vector3(0f, 2.6f, -4.88f), new Vector3(9.6f, 0.04f, 0.03f), CineKit.Glow(cyan, 3f), shadows: false);
            CineKit.Text3D(s, new Vector3(0f, 2.95f, -4.88f), Vector3.back, "HSC MEDICAL  //  OR-3", 0.2f, new Color(0.3f, 0.6f, 0.62f), DeviceFonts.Display, 6f);
            CineKit.Pillar(s, Vector3.zero, 0.45f, 0.8f, steel);
            CineKit.Box(s, new Vector3(0f, 0.86f, 0f), new Vector3(0.78f, 0.1f, 2.1f), dark);
            CineKit.Box(s, new Vector3(0f, 0.935f, 0f), new Vector3(0.7f, 0.05f, 2.0f), CineKit.Lit(new Color(0.2f, 0.42f, 0.42f), 0f, 0.5f));
            Bounties.BountyRig patient = her ? Girl(s, new Vector3(0f, 0.96f, 0.7f), 0f, true, "Patient") : Dad(s, new Vector3(0f, 0.96f, 0.95f), 0f, "Patient");
            if (patient != null) patient.Down = 1f;
            CineKit.Pillar(s, new Vector3(0f, 2.6f, -0.1f), 1.0f, 0.14f, steel);
            CineKit.Pillar(s, new Vector3(0f, 2.585f, -0.1f), 0.8f, 0.02f, CineKit.Glow(new Color(1f, 0.98f, 0.94f), 4f), false);
            CineKit.Spot(s, new Vector3(0f, 2.55f, -0.1f), new Vector3(0f, -1f, 0.05f), new Color(1f, 0.98f, 0.94f), 10f, 5f, 58f, true);
            var laser = CineKit.Glow(new Color(1f, 0.15f, 0.12f), 8f);
            var headPos = new Vector3(0f, 1.05f, her ? -0.25f : -0.62f);
            for (int side = -1; side <= 1; side += 2)
            {
                var b0 = new Vector3(side * 0.95f, 3.4f, -0.5f);
                var b1 = new Vector3(side * 0.8f, 2.35f, -0.4f);
                var b2 = new Vector3(side * 0.28f, 1.42f, headPos.z);
                Segment(s, b0, b1, 0.1f, steel);
                Segment(s, b1, b2, 0.07f, steel);
                CineKit.Ball(s, b2, 0.05f, laser);
            }
            string text = her
                ? "<b>HSC MEDICAL // RECORD HSC-MED-0002</b>\nATTENDING   DR. KALISKY\nPATIENT   [REDACTED]\nSEX   F      AGE   [REDACTED]\nCOMPATIBILITY   <color=#66ff99>PERFECT</color>\nSTATUS   STABLE\n<color=#ff4455>TOHRA AUTHORIZED</color>"
                : "<b>HSC MEDICAL // RECORD HSC-MED-0001</b>\nATTENDING   DR. KALISKY\nPATIENT   UNKNOWN\nAGE / SEX   UNKNOWN\nCOMPATIBILITY   <color=#ffcc55>PARTIAL</color>\nSTATUS   <color=#ff5566>CRITICAL</color>\nDOCUMENTS   BURNED";
            var monNormal = new Vector3(0.75f, 0f, 0.66f);
            var mon = Monitor(s, new Vector3(-1.55f, 0f, -0.7f), monNormal, text, her ? new Color(1f, 0.6f, 0.8f) : cyan, her);
            var docLook = HumanFactory.Staff(Outfit.Doctor, 7);
            docLook.build = HumanBuild.Male;
            docLook.hairStyle = 0;
            docLook.hair = new Color(0.55f, 0.55f, 0.56f);
            var doctor = CineKit.Person(s, new Vector3(0.82f, 0f, 0.05f), -90f, docLook, "Dr. Kalisky");   // beside the table, clear of the arms
            var nurseLook = HumanFactory.Staff(Outfit.Nurse, 11);
            nurseLook.build = HumanBuild.Female;
            var nurse = CineKit.Person(s, new Vector3(-0.8f, 0f, 0.95f), 140f, nurseLook, "Nurse");
            var chest = P(0f, 1.05f, her ? 0.1f : -0.3f);
            var face = P(0f, 1.1f, headPos.z);
            if (doctor != null) { doctor.HasLookTarget = true; doctor.LookTarget = chest; }
            if (nurse != null) { nurse.HasLookTarget = true; nurse.LookTarget = chest; }
            if (her && patient != null) { patient.HasLookTarget = true; patient.LookTarget = P(0.82f, 1.7f, 0.05f); }
            CineKit.PointAt(s, new Vector3(0f, 3.1f, 1.5f), new Color(0.6f, 0.9f, 0.9f), 0.45f, 2.5f);
            CineKit.SpotAt(s, new Vector3(-0.6f, 2.7f, 0.9f), new Vector3(0.82f, 1.65f, 0.05f), new Color(0.85f, 0.97f, 1f), 1.4f, 30f);
            CineKit.SpotAt(s, new Vector3(0.6f, 2.7f, -0.4f), new Vector3(-0.8f, 1.55f, 0.95f), new Color(0.85f, 0.97f, 1f), 1.2f, 30f);
            CineKit.PointAt(s, new Vector3(-1.3f, 1.4f, -0.4f), her ? new Color(1f, 0.5f, 0.75f) : cyan, 0.6f, 0.8f);
            Also(Beeps(her ? 0.7f : 0.85f));

            yield return Settle();   // still black: let the lying patient settle before reading heads
            var m = mon.position + Vector3.up * 1.45f;
            var n = monNormal.normalized;
            var docHead = HeadOf(doctor, P(0.82f, 1.7f, 0.05f));
            var nurseHead = HeadOf(nurse, P(-0.8f, 1.62f, 0.95f));
            var patientHead = HeadOf(patient, P(0f, 1.1f, headPos.z));
            var nurseFacing = Dir(140f);
            var c = P(0f, 1.15f, -0.2f);
            MonitorShot(6f, mon, n);
            Also(FadeBlack(0f, 1.2f));
            yield return Wait(0.8f);
            int i = 0;
            yield return Line(rec, i++);   // the archive
            ShotF(12f, t =>
            {
                float a = Mathf.Lerp(-12f, 38f, t) * Mathf.Deg2Rad;
                var p = c + new Vector3(Mathf.Sin(a) * 2.5f, 1.05f, Mathf.Cos(a) * 2.5f + 0.2f);
                return (p, Look(p, c), 46f);
            });
            yield return Line(rec, i++);
            yield return Line(rec, i++);
            if (!her)
            {
                Close(5f, nurseHead, nurseFacing, 1.1f, 0.3f, 32f);
                yield return Line(rec, i++);   // nurse: we're losing them
                var head = patientHead;
                // From above your chest, between the arms: what's left of your face.
                Shot(5f, head + new Vector3(0f, 0.75f, 0.45f), head, head + new Vector3(0f, 0.6f, 0.36f), head, 36f, 32f);
                _shake = 0.25f;
                yield return Line(rec, i++);   // where's my girl
                _shake = 0f;
                Close(6f, docHead, Vector3.left, 1.05f, 0.4f, 32f);
                yield return Line(rec, i++);   // sedate him, reconstruction
                Close(5f, nurseHead, nurseFacing, 1.0f, -0.3f, 30f);
                yield return Line(rec, i++);   // documents burned
                Shot(6f, P(1.5f, 2.3f, 2.6f), P(0f, 1.1f, -0.3f), P(1.2f, 2.15f, 2.1f), P(0f, 1.1f, -0.3f), 40f, 36f);
                yield return Line(rec, i++);   // no one will come looking. Begin.
                _flash = 0.6f;
            }
            else
            {
                face = patientHead;
                Shot(5f, face + new Vector3(-0.15f, 0.62f, 0.42f), face, face + new Vector3(-0.1f, 0.5f, 0.33f), face, 34f, 30f);
                yield return Line(rec, i++);   // where's my dad
                Close(5f, nurseHead, nurseFacing, 1.1f, 0.3f, 32f);
                yield return Line(rec, i++);   // amnesia
                Close(6f, docHead, Vector3.left, 1.05f, 0.4f, 32f);
                yield return Line(rec, i++);   // a perfect match
                Close(4f, nurseHead, nurseFacing, 1.0f, -0.3f, 30f);
                yield return Line(rec, i++);   // she's a child
                Close(7f, docHead, Vector3.left, 0.95f, 0.45f, 30f);
                yield return Line(rec, i++);   // TOHRA
                Shot(6f, face + new Vector3(0.12f, 0.55f, 0.38f), face, face + new Vector3(0.08f, 0.45f, 0.3f), face, 32f, 28f);
                yield return Line(rec, i++);   // a blue tie
                yield return Line(rec, i++);   // sleep now
                yield return FadeBlack(0.7f, 0.8f);
                if (patient != null) patient.HasLookTarget = false;
                _flash = 0.5f;
                yield return FadeBlack(0f, 0.6f);
            }
            MonitorShot(5f, mon, n);
            yield return Line(rec, i++);   // the system: compatibility
            yield return Wait(0.6f);
            yield return FadeBlack(1f, 1f);
        }

        // ================================================================== the night of the crash

        IEnumerator MemCrashNight(MemoryRecord rec)
        {
            var s = NewSet("mem-crash");
            Stage(new Color(0.006f, 0.008f, 0.014f), new Color(0.015f, 0.02f, 0.03f), 0.04f,
                  new Color(0.06f, 0.07f, 0.1f), new Color(0.04f, 0.04f, 0.06f), new Color(0.02f, 0.02f, 0.02f));
            CineKit.Box(s, new Vector3(0f, -0.05f, 0f), new Vector3(16f, 0.1f, 400f), CineKit.Lit(new Color(0.04f, 0.04f, 0.045f), 0f, 0.6f), shadows: false);
            var paint = CineKit.Glow(new Color(0.9f, 0.88f, 0.8f), 1.2f);
            const float speed = 18f;
            for (int i = 0; i < 30; i++)
                Rush(CineKit.Box(s, new Vector3(-1.85f, 0.006f, -100f + i * 8f), new Vector3(0.13f, 0.01f, 3f), paint, shadows: false).transform, speed);
            var lampMat = CineKit.Lit(new Color(0.12f, 0.12f, 0.13f), 0.6f, 0.5f);
            for (int i = 0; i < 10; i++)
            {
                var lamp = new GameObject("Lamp").transform;
                lamp.SetParent(s, false);
                float side = i % 2 == 0 ? 1f : -1f;
                lamp.localPosition = new Vector3(side * 5.4f, 0f, -100f + i * 24f);
                CineKit.Pillar(lamp, Vector3.zero, 0.16f, 7f, lampMat);
                CineKit.Box(lamp, new Vector3(-side * 1.5f, 6.92f, 0f), new Vector3(0.5f, 0.06f, 0.22f), CineKit.Glow(new Color(1f, 0.75f, 0.45f), 5f), shadows: false);
                CineKit.PointAt(lamp, new Vector3(-side * 1.5f, 6.6f, 0f), new Color(1f, 0.75f, 0.45f), 0.7f, 6.5f);
                Rush(lamp, speed);
            }
            CityRuntimeMaterials.Ensure();
            var carPaint = CityRuntimeMaterials.Paints != null && CityRuntimeMaterials.Paints.Length > 0 ? CityRuntimeMaterials.Paints[0] : CineKit.Lit(new Color(0.3f, 0.05f, 0.06f), 0.5f, 0.8f);
            var car = Vehicles.CarDisplay.BuildFilm(s, CityCarFactory.Kind.Sedan, carPaint, "Family Car").transform;
            var model = CityCarFactory.GetFilm(CityCarFactory.Kind.Sedan);
            Vector3 seat0 = model != null && model.seats != null && model.seats.Length > 0 ? model.seats[0] : new Vector3(-0.38f, 0.55f, 0.1f);
            Vector3 seat1 = model != null && model.seats != null && model.seats.Length > 1 ? model.seats[1] : new Vector3(0.38f, 0.55f, 0.1f);
            var dad = HumanDad(car, seat0, 0f);   // before HSC rebuilt him: the suit, the blue tie
            if (dad != null) { dad.Root.localPosition = seat0 - Vector3.up * dad.HipHeight; dad.Sit = 1f; dad.HasLookTarget = true; dad.LookTarget = car.TransformPoint(0f, 1.2f, 30f); }
            const float booster = 0.2f;
            seat1 += Vector3.up * booster;
            CineKit.Box(car, seat1 + new Vector3(0f, -booster * 0.5f - 0.02f, 0.04f), new Vector3(0.4f, booster, 0.42f), CineKit.Lit(new Color(0.12f, 0.13f, 0.16f), 0f, 0.3f));
            var girl = Girl(car, seat1, 0f, true);
            Vector3 girlHead = car.TransformPoint(seat1 + new Vector3(0f, 0.5f, 0f));
            if (girl != null)
            {
                girl.Root.localPosition = seat1 - Vector3.up * girl.HipHeight;
                girl.Sit = 1f;
                girl.HasLookTarget = true;
                girl.LookTarget = car.TransformPoint(seat0 + new Vector3(0f, 0.65f, 0f));
                girlHead = HeadOf(girl, girlHead);
            }
            CineKit.TeddyBear(car, seat1 + new Vector3(0f, 0.08f, 0.24f), Quaternion.Euler(-10f, 180f, 0f), 0.22f);
            var faces = (seat0 + seat1) * 0.5f + new Vector3(0f, 0.7f, 0f);
            CineKit.SpotAt(car, new Vector3(0f, 0.98f, 0.55f), faces, new Color(0.4f, 0.8f, 1f), 1.5f, 110f);
            CineKit.PointAt(car, new Vector3(0f, 1.05f, 0.55f), new Color(1f, 0.75f, 0.5f), 0.5f, 0.7f);
            CineKit.PointAt(car, new Vector3(0f, 1.18f, -0.35f), new Color(1f, 0.82f, 0.62f), 0.3f, 1.1f);   // the dome light, low
            CineKit.SpotAt(car, seat1 + new Vector3(-0.35f, 0.85f, 0.75f), seat1 + new Vector3(0f, 0.55f, 0f), new Color(1f, 0.85f, 0.7f), 0.9f, 35f);   // her face
            var road = s.gameObject.AddComponent<AudioSource>();
            road.clip = CineKit.Road;
            road.loop = true;
            road.spatialBlend = 0f;
            road.volume = 0.25f;
            road.Play();

            var mid = (seat0 + seat1 - Vector3.up * booster) * 0.5f;
            Shot(12f, car.TransformPoint(mid + new Vector3(0.15f, 0.8f, 2.75f)), car.TransformPoint(mid + new Vector3(-0.05f, 0.55f, 0f)),
                      car.TransformPoint(mid + new Vector3(0.05f, 0.76f, 2.35f)), car.TransformPoint(mid + new Vector3(-0.1f, 0.55f, 0f)), 36f, 32f);
            _shake = 0.1f;
            Also(FadeBlack(0f, 1.4f));
            yield return Wait(1f);
            int i0 = 0;
            yield return Line(rec, i0++);   // your tie's crooked
            if (dad != null) dad.LookTarget = girlHead;
            yield return Line(rec, i0++);   // fix it for me, bug
            var gh = girlHead;
            Shot(6f, car.TransformPoint(seat1 + new Vector3(-0.5f, 0.75f, 0.9f)), gh, car.TransformPoint(seat1 + new Vector3(-0.42f, 0.72f, 0.75f)), gh, 30f, 26f);
            yield return Line(rec, i0++);   // handsome
            if (dad != null) dad.LookTarget = car.TransformPoint(0f, 1.2f, 30f);
            yield return Line(rec, i0++);   // buckle up
            if (girl != null) girl.LookTarget = car.TransformPoint(4f, 1.2f, 12f);
            // Headlights from the right, from the back seat.
            Shot(4.5f, car.TransformPoint(mid + new Vector3(0.02f, 0.8f, -1.05f)), car.TransformPoint(1.4f, 1.0f, 7f),
                       car.TransformPoint(mid + new Vector3(0.04f, 0.78f, -0.9f)), car.TransformPoint(1.6f, 1.0f, 6f), 50f, 46f);
            var truck = new GameObject("Oncoming").transform;
            truck.SetParent(s, false);
            var beam = CineKit.Spot(truck, Vector3.zero, new Vector3(-1f, -0.05f, -2f), new Color(1f, 0.97f, 0.9f), 2f, 60f, 60f, false);
            for (int k = -1; k <= 1; k += 2)
                CineKit.Ball(truck, new Vector3(k * 0.9f, 0f, 0f), 0.4f, CineKit.Glow(new Color(1f, 0.97f, 0.9f), 10f));
            Also(Approach(truck, beam, new Vector3(18f, 1.3f, 36f), new Vector3(2.2f, 1.3f, 3f), 3.6f));
            Sfx(CineKit.Horn, 0.7f);
            yield return Line(rec, i0++);   // why isn't that truck stopping
            yield return Line(rec, i0++);   // hold on
            _flash = 1.4f;
            _shake = 1.6f;
            Sfx(CineKit.Crash, 1f);
            road.Stop();
            yield return Wait(0.3f);
            yield return FadeBlack(1f, 0.35f);
            _shake = 0f;
            yield return Wait(1.2f);

            // After: the wreck; you on your feet, her on the road; the emergency line.
            s = NewSet("mem-crash-after");
            Stage(new Color(0.012f, 0.01f, 0.01f), new Color(0.06f, 0.03f, 0.02f), 0.035f,
                  new Color(0.16f, 0.13f, 0.13f), new Color(0.1f, 0.075f, 0.065f), new Color(0.03f, 0.022f, 0.016f));
            CineKit.Box(s, new Vector3(0f, -0.05f, 0f), new Vector3(30f, 0.1f, 60f), CineKit.Lit(new Color(0.035f, 0.035f, 0.04f), 0f, 0.8f), shadows: false);
            var wreck = Vehicles.CarDisplay.BuildFilm(s, CityCarFactory.Kind.Sedan, CineKit.Lit(new Color(0.08f, 0.03f, 0.03f), 0.3f, 0.3f), "Wreck");
            LightsOff(wreck);
            wreck.transform.localPosition = new Vector3(2.4f, 0.92f, 5.2f);
            wreck.transform.localRotation = Quaternion.Euler(0f, 28f, 92f);
            CineKit.Fire(s, new Vector3(2.6f, 0f, 4.2f), 1.3f, 5f);
            CineKit.Fire(s, new Vector3(1.3f, 0f, 6.1f), 0.8f, 3f);
            var lying = Girl(s, new Vector3(-0.6f, 0f, 1.2f), 70f, true, "Daughter (hurt)");
            if (lying != null) lying.Down = 1f;
            var standing = HumanDad(s, new Vector3(-1.7f, 0f, 0.4f), 60f);
            var dadHead = P(-1.7f, 1.7f, 0.4f);
            if (standing != null) { standing.HasLookTarget = true; standing.LookTarget = P(-0.6f, 0.1f, 1.2f); dadHead = HeadOf(standing, dadHead); }
            CineKit.TeddyBear(s, new Vector3(0.6f, 0.05f, 1.6f), Quaternion.Euler(-78f, 25f, 0f), 0.26f);
            CineKit.Fire(s, new Vector3(0.65f, 0.06f, 1.65f), 0.14f, 0.2f);
            // The emergency line's refusal, as a red hologram over your wrist.
            var call = new GameObject("Call").transform;
            call.SetParent(s, false);
            call.localPosition = new Vector3(-1.2f, 1.35f, 0.75f);
            call.localRotation = Quaternion.Euler(0f, -45f, 0f);   // read the right way round from the fire's side
            CineKit.Panel(call, Vector3.zero, new Vector2(0.62f, 0.3f), Vector3.back, CineKit.Holo(new Color(1f, 0.2f, 0.2f), 1.3f));
            CineKit.Text3D(call, new Vector3(0f, 0f, -0.01f), Vector3.forward, "EMERGENCY  //  MEDICAL CARD NOT FOUND\nCALL ENDED", 0.04f, new Color(1f, 0.6f, 0.6f), DeviceFonts.Display, 0.6f, TextAnchor.MiddleCenter, 2);
            CineKit.SpotAt(s, new Vector3(-3f, 9f, -2f), new Vector3(-0.8f, 0f, 1f), new Color(0.35f, 0.45f, 0.65f), 0.7f, 60f, true);
            CineKit.PointAt(s, new Vector3(-1.2f, 1.4f, 0.5f), new Color(1f, 0.25f, 0.25f), 0.6f, 0.8f);
            // The fire lights you from the front; a street lamp from above lights her.
            CineKit.SpotAt(s, new Vector3(0.6f, 2.0f, 2.6f), s.InverseTransformPoint(dadHead), new Color(1f, 0.6f, 0.3f), 1.5f, 30f, true);
            CineKit.SpotAt(s, new Vector3(-2.6f, 6.5f, 2.4f), new Vector3(-0.6f, 0.1f, 1.2f), new Color(0.8f, 0.85f, 1f), 1.0f, 30f, true);
            // From the fire's side: you over her, the red refusal on your wrist, the wreck burning behind the camera.
            Shot(9f, P(1.3f, 1.85f, -1.7f), P(-1.0f, 1.15f, 0.6f), P(0.8f, 1.8f, -1.2f), P(-1.0f, 1.18f, 0.6f), 42f, 40f);   // all of you, her at your feet
            yield return FadeBlack(0f, 1.6f);
            yield return Line(rec, i0++);   // medical card not found
            Close(5f, dadHead, Dir(60f), 1.2f, -0.35f, 32f);   // in front of him, his face in the firelight
            yield return Line(rec, i0++);   // please

            // The van with no markings but one.
            var van = new GameObject("HSC Van").transform;
            van.SetParent(s, false);
            van.localPosition = new Vector3(-7f, 0f, 9f);
            van.localRotation = Quaternion.Euler(0f, 110f, 0f);
            // Gunmetal, not black, so the fire and the street lamp catch its edges.
            var black = CineKit.Lit(new Color(0.11f, 0.12f, 0.14f), 0.7f, 0.82f);
            CineKit.Box(van, new Vector3(0f, 1.25f, 0f), new Vector3(2.1f, 2.1f, 5.4f), black);
            CineKit.Box(van, new Vector3(0f, 0.95f, 2.75f), new Vector3(2f, 1.5f, 0.2f), black);
            CineKit.Box(van, new Vector3(0f, 1.75f, 2.66f), new Vector3(1.9f, 0.7f, 0.04f), CineKit.Lit(new Color(0.02f, 0.03f, 0.04f), 0.2f, 0.95f), Quaternion.Euler(-12f, 0f, 0f), false);   // windshield
            CineKit.Box(van, new Vector3(1.06f, 0.42f, 0f), new Vector3(0.02f, 0.05f, 5.2f), CineKit.Glow(new Color(0.3f, 0.85f, 1f), 3f), shadows: false);   // the HSC stripe
            CineKit.Box(van, new Vector3(-1.06f, 0.42f, 0f), new Vector3(0.02f, 0.05f, 5.2f), CineKit.Glow(new Color(0.3f, 0.85f, 1f), 3f), shadows: false);
            for (int k = -1; k <= 1; k += 2)
                CineKit.Pillar(van, new Vector3(k * 0.95f, 0f, k * 1.7f), 0.7f, 0.7f, CineKit.Lit(new Color(0.03f, 0.03f, 0.03f), 0f, 0.4f));
            CineKit.Text3D(van, new Vector3(1.06f, 1.5f, 0f), Vector3.left, "HSC", 0.6f, new Color(0.3f, 0.85f, 1f), DeviceFonts.Heavy, 3f);
            CineKit.SpotAt(s, new Vector3(-3.2f, 5.5f, 4.2f), new Vector3(-6.6f, 1.2f, 8.6f), new Color(0.7f, 0.8f, 1f), 1.0f, 40f, true);   // the street lamp on the van
            for (int k = -1; k <= 1; k += 2)
                CineKit.Ball(van, new Vector3(k * 0.75f, 0.8f, 2.86f), 0.22f, CineKit.Glow(new Color(0.85f, 0.95f, 1f), 8f));
            CineKit.Spot(van, new Vector3(0f, 0.8f, 3f), new Vector3(0f, -0.1f, 1f), new Color(0.85f, 0.95f, 1f), 12f, 30f, 60f, false);
            var techLook = HumanFactory.Staff(Outfit.Doctor, 23);
            techLook.top = techLook.bottom = new Color(0.06f, 0.06f, 0.07f);
            techLook.glow = new Color(0.3f, 0.85f, 1f);
            var tech1 = CineKit.Person(s, new Vector3(-4.6f, 0f, 6f), 150f, techLook, "Technician");
            var tech2 = CineKit.Person(s, new Vector3(-3.4f, 0f, 7.4f), 165f, HumanFactory.Staff(Outfit.Guard, 31), "Technician 2");
            if (tech1 != null) { tech1.HasLookTarget = true; tech1.LookTarget = P(-0.6f, 0.2f, 1.2f); }
            if (tech2 != null) { tech2.HasLookTarget = true; tech2.LookTarget = dadHead; }
            if (standing != null) standing.LookTarget = P(-4.6f, 1.6f, 6f);
            var t1Head = HeadOf(tech1, P(-4.6f, 1.7f, 6f));
            CineKit.SpotAt(s, s.InverseTransformPoint(t1Head) + new Vector3(0.6f, 0.9f, -1.4f), s.InverseTransformPoint(t1Head), new Color(0.75f, 0.9f, 1f), 1.3f, 26f);
            Shot(8f, P(1.5f, 0.6f, -2.5f), P(-4f, 1.3f, 6.5f), P(1.0f, 0.8f, -1.8f), P(-4.5f, 1.4f, 7f), 38f, 32f);
            yield return Line(rec, i0++);   // test vehicle on target
            Close(6f, t1Head, Dir(150f), 1.3f, 0.35f, 32f);   // the technician's face, the van behind him
            yield return Line(rec, i0++);   // take the girl
            yield return Wait(0.6f);
            yield return FadeBlack(1f, 1.2f);
        }

        // ================================================================== the testing facility

        IEnumerator MemTestFacility(MemoryRecord rec)
        {
            var s = NewSet("mem-facility");
            Stage(new Color(0.05f, 0.055f, 0.06f), new Color(0.08f, 0.09f, 0.1f), 0.015f,
                  new Color(0.42f, 0.45f, 0.48f), new Color(0.3f, 0.32f, 0.35f), new Color(0.1f, 0.1f, 0.11f));
            var white = CineKit.Lit(new Color(0.8f, 0.82f, 0.84f), 0f, 0.6f);
            CineKit.Box(s, new Vector3(0f, -0.1f, 0f), new Vector3(14f, 0.2f, 14f), white, shadows: false);
            CineKit.Box(s, new Vector3(0f, 5.1f, 0f), new Vector3(14f, 0.2f, 14f), white, shadows: false);
            CineKit.Box(s, new Vector3(-7f, 2.5f, 0f), new Vector3(0.2f, 5f, 14f), white);
            CineKit.Box(s, new Vector3(7f, 2.5f, 0f), new Vector3(0.2f, 5f, 14f), white);
            CineKit.Box(s, new Vector3(0f, 2.5f, -7f), new Vector3(14f, 5f, 0.2f), white);
            // The observation window (north) and the technicians behind it.
            CineKit.Box(s, new Vector3(0f, 0.9f, 7f), new Vector3(14f, 1.8f, 0.2f), white);
            CineKit.Box(s, new Vector3(0f, 4.3f, 7f), new Vector3(14f, 1.6f, 0.2f), white);
            CineKit.Box(s, new Vector3(0f, 2.6f, 7f), new Vector3(10f, 1.6f, 0.04f), CineKit.Holo(new Color(0.35f, 0.55f, 0.65f), 0.12f), shadows: false);   // the glass
            CineKit.Text3D(s, new Vector3(0f, 4.4f, 6.88f), Vector3.forward, "HSC TESTING FACILITY 9  //  CHAMBER B", 0.22f, new Color(0.2f, 0.4f, 0.5f), DeviceFonts.Display, 8f);
            var techLook = HumanFactory.Staff(Outfit.Doctor, 41);
            var t1 = CineKit.Person(s, new Vector3(-2f, 0.9f, 8.4f), 180f, techLook, "Technician");
            var t2 = CineKit.Person(s, new Vector3(1.8f, 0.9f, 8.6f), 190f, HumanFactory.Staff(Outfit.Doctor, 43), "Technician 2");
            // Her, in the restraint rings.
            var pink = new Color(1f, 0.4f, 0.78f);
            var subject = Girl(s, new Vector3(0f, 0f, 0f), 0f, false, "Subject 0002");
            var her = P(0f, 1.5f, 0f);
            if (subject != null) her = HeadOf(subject, her);
            if (t1 != null) { t1.HasLookTarget = true; t1.LookTarget = her; }
            if (t2 != null) { t2.HasLookTarget = true; t2.LookTarget = her; }
            // The restraint: three hollow rings of light round her (not discs: they used to cut through her face).
            var ringMat = CineKit.Glow(pink, 1.6f);
            for (int k = 0; k < 3; k++)   // knees, waist, chest: under her chin, never across her face
                GlowRing(s, new Vector3(0f, 0.35f + k * 0.42f, 0f), 0.6f - k * 0.05f, 0.026f, ringMat, 32);
            var glowLight = CineKit.Point(s, new Vector3(0f, 1.4f, 0.8f), pink, 1f, 6f);
            CineKit.Spot(s, new Vector3(0f, 4.9f, 0f), Vector3.down, new Color(0.9f, 0.95f, 1f), 8f, 7f, 50f, true);
            CineKit.PointAt(s, new Vector3(0f, 2.8f, 8.2f), new Color(0.6f, 0.8f, 1f), 0.6f, 1.5f);
            CineKit.PointAt(s, new Vector3(-0.6f, 3.3f, 7.6f), new Color(0.75f, 0.88f, 1f), 1.3f, 1.8f);   // the observation room, on the technicians' faces

            Shot(9f, P(0f, 2.6f, 6.3f), her, P(0f, 2.3f, 5.2f), her, 40f, 34f);
            Also(FadeBlack(0f, 1.2f));
            yield return Wait(0.8f);
            int i = 0;
            yield return Line(rec, i++);   // trial forty-one
            Also(Ramp(glowLight, 1f, 8f, 6f));
            Shot(6f, her + new Vector3(1.6f, 0.1f, 1.6f), her, her + new Vector3(1.0f, 0.05f, 1.0f), her, 34f, 28f);
            yield return Line(rec, i++);   // power climbing
            _shake = 0.6f;
            Shot(5f, her + new Vector3(-0.7f, 0f, 0.9f), her, her + new Vector3(-0.5f, 0f, 0.65f), her, 30f, 24f);
            yield return Line(rec, i++);   // make it stop, where's my dad
            var th = P(-2f, 2.5f, 8.4f);
            Shot(4f, P(-1.4f, 2.3f, 6.2f), th, P(-1.6f, 2.4f, 6.6f), th, 30f, 26f);
            yield return Line(rec, i++);   // shut her down
            _flash = 1.6f;
            _shake = 2f;
            Sfx(CineKit.Boom, 1f);
            Sfx(CineKit.Crash, 0.7f);
            yield return Wait(0.35f);
            yield return FadeBlack(1f, 0.3f);
            _shake = 0f;
            yield return Wait(1f);

            // The newspaper.
            s = NewSet("mem-clipping");
            Stage(new Color(0.02f, 0.02f, 0.02f), new Color(0.02f, 0.02f, 0.02f), 0f,
                  new Color(0.25f, 0.24f, 0.22f), new Color(0.18f, 0.17f, 0.16f), new Color(0.05f, 0.05f, 0.05f));
            var paper = new GameObject("Clipping").transform;
            paper.SetParent(s, false);
            paper.localPosition = new Vector3(0f, 1.5f, 2f);
            paper.localRotation = Quaternion.Euler(0f, 0f, -4f);
            CineKit.Box(paper, new Vector3(0f, 0f, 0.01f), new Vector3(1.5f, 2f, 0.01f), CineKit.Lit(new Color(0.85f, 0.82f, 0.72f), 0f, 0.1f), shadows: false);
            var ink = new Color(0.07f, 0.07f, 0.07f);
            CineKit.Text3D(paper, new Vector3(0f, 0.8f, 0f), Vector3.forward, "HELIX DAILY", 0.14f, ink, DeviceFonts.Heavy, 1.4f);
            CineKit.Box(paper, new Vector3(0f, 0.68f, 0.004f), new Vector3(1.35f, 0.012f, 0.002f), CineKit.Lit(ink), shadows: false);
            CineKit.Text3D(paper, new Vector3(0f, 0.45f, 0f), Vector3.forward, "ROGUE CYBORG LEVELS\nHSC TEST FACILITY", 0.085f, ink, DeviceFonts.Heavy, 1.42f, TextAnchor.MiddleCenter, 2);
            CineKit.Box(paper, new Vector3(0f, -0.15f, 0.004f), new Vector3(1.2f, 0.62f, 0.002f), CineKit.Lit(new Color(0.25f, 0.24f, 0.22f)), shadows: false);
            CineKit.Text3D(paper, new Vector3(0f, -0.15f, -0.002f), Vector3.forward, "[ smoke over Facility 9 ]", 0.05f, new Color(0.6f, 0.58f, 0.55f), DeviceFonts.Body, 1.2f);
            CineKit.Text3D(paper, new Vector3(0f, -0.7f, 0f), Vector3.forward, "No survivors. HSC urges citizens to stay indoors. \"The unit will be recovered,\" a spokesperson said.", 0.05f, ink, DeviceFonts.Body, 1.3f, TextAnchor.UpperLeft, 3);
            CineKit.SpotAt(s, new Vector3(0.4f, 3f, 0.4f), new Vector3(0f, 1.72f, 2f), new Color(1f, 0.95f, 0.85f), 1.2f, 55f, true);
            // Masthead, headline and photo all in frame.
            var pc = P(0f, 1.78f, 2f);
            Shot(12f, P(0.1f, 1.8f, -0.3f), pc, P(0.05f, 1.79f, 0.3f), pc, 46f, 44f);
            yield return FadeBlack(0f, 1f);
            yield return Line(rec, i++);   // breaking news
            yield return Line(rec, i++);   // a rogue cyborg
            yield return FadeBlack(1f, 0.6f);

            // Kalisky's orders, on a screen in the dark.
            s = NewSet("mem-orders");
            Stage(new Color(0.01f, 0.012f, 0.015f), new Color(0.01f, 0.01f, 0.01f), 0f,
                  new Color(0.05f, 0.06f, 0.07f), new Color(0.03f, 0.03f, 0.04f), new Color(0.01f, 0.01f, 0.01f));
            CineKit.Box(s, new Vector3(0f, -0.1f, 0f), new Vector3(8f, 0.2f, 8f), CineKit.Lit(new Color(0.03f, 0.03f, 0.035f), 0.2f, 0.7f), shadows: false);
            var mon = Monitor(s, new Vector3(0f, 0f, 1.6f), Vector3.back,
                "<b>HSC MEDICAL // SUBJECT HSC-MED-0002</b>\nSTATUS   <color=#ff5566>AT LARGE</color>\nORDERS   RECOVER\nEMOTIONAL SUPPRESSION   <color=#ffcc55>x2</color>\nMEMORY WIPE   WEEKLY\nSEE ALSO   HSC-MED-0001",
                new Color(0.3f, 0.9f, 0.95f), true);
            var m = mon.position + Vector3.up * 1.45f;
            MonitorShot(8f, mon, Vector3.back);
            yield return FadeBlack(0f, 0.8f);
            yield return Line(rec, i++);   // double the suppression
            yield return Wait(0.6f);
            yield return FadeBlack(1f, 1f);
        }

        IEnumerator Ramp(Light l, float from, float to, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                if (l == null) yield break;
                l.intensity = Mathf.Lerp(from, to, t / seconds) * (0.8f + 0.2f * Mathf.PerlinNoise(Time.unscaledTime * 9f, 0f));
                yield return null;
            }
        }

        // ================================================================== the personality backups (her / him)

        IEnumerator MemBackup(MemoryRecord rec, bool hers)
        {
            // The Slums flat above the laundromat, years ago: warm, small, rain on the window. You, before HSC: the suit
            // and the blue tie; her on the couch.
            var h = HomeSet("mem-home", false);
            var s = h.s;
            // Staged in profile so the camera sees both faces: "her", he sits on the coffee table facing her on the
            // couch; "him", she stands on the couch to reach his tie and he stands in front of it.
            var gSpot = hers ? new Vector3(-1.2f, 0f, 2.45f) : new Vector3(-0.4f, 0.5f, 2.4f);
            var dSpot = hers ? new Vector3(-1.2f, 0f, 1.6f) : new Vector3(-0.4f, 0f, 1.75f);
            var girl = Girl(s, new Vector3(gSpot.x, 0f, gSpot.z), 180f, true);
            var dad = HumanDad(s, new Vector3(dSpot.x, 0f, dSpot.z), 0f);
            if (hers)
            {
                Seat(girl, new Vector3(gSpot.x, 0.52f, gSpot.z));
                Seat(dad, new Vector3(dSpot.x, 0.47f, dSpot.z));
            }
            else if (girl != null)
            {
                girl.Root.localPosition = gSpot;   // standing on the seat
                girl.Sit = 0f;
            }
            var bear = hers
                ? CineKit.TeddyBear(s, new Vector3(-1.2f, 0.72f, 1.88f), Quaternion.Euler(-10f, 0f, 0f), 0.24f)   // in his hands, held out to her
                : CineKit.TeddyBear(s, new Vector3(-0.95f, 0.62f, 2.45f), Quaternion.Euler(0f, 160f, 0f), 0.24f);  // on the couch by her
            yield return Settle();
            Vector3 gh = HeadOf(girl, P(gSpot.x, hers ? 1.0f : 1.65f, gSpot.z));
            var dh = HeadOf(dad, P(dSpot.x, hers ? 1.2f : 1.75f, dSpot.z));
            LookAt(girl, dh);
            LookAt(dad, gh);
            // Keys on both faces (hers looks south into the room, his north toward the window), the lamp behind the camera.
            CineKit.SpotAt(s, new Vector3(dSpot.x + 0.7f, 2.4f, dSpot.z - 0.9f), s.InverseTransformPoint(gh), new Color(1f, 0.82f, 0.64f), 1.2f, 30f, true);
            CineKit.SpotAt(s, new Vector3(dSpot.x + 0.6f, 2.5f, 3.2f), s.InverseTransformPoint(dh), new Color(1f, 0.85f, 0.7f), 1.1f, 30f);
            var mid = (gh + dh) * 0.5f;
            var side = P(1.0f, 0f, 0f) - P(0f, 0f, 0f);   // the room's east, the camera side
            Shot(10f, mid + side * 2.1f + new Vector3(0f, 0.12f, 0.05f), mid, mid + side * 1.75f + new Vector3(0f, 0.1f, 0f), mid, 38f, 35f);
            Also(FadeBlack(0f, 1.4f));
            yield return Wait(0.8f);
            Stamp(hers ? "● HOME VIDEO  //  TEDDY" : "● HOME VIDEO  //  THE TIE", new Color(1f, 0.85f, 0.6f, 0.85f));
            int i = 0;
            if (hers)
            {
                yield return Line(rec, i++);   // what's his name
                if (bear != null) { bear.transform.localPosition = new Vector3(-1.2f, 0.66f, 2.2f); bear.transform.localRotation = Quaternion.Euler(-10f, 180f, 0f); }   // in her lap
                yield return Line(rec, i++);   // he's yours now
                Close(5f, gh, dh - gh, 0.55f, 0.35f, 34f);
                yield return Line(rec, i++);   // then he's Teddy
                Close(6f, dh, gh - dh, 0.65f, -0.35f, 37f);
                yield return Line(rec, i++);   // every night
            }
            else
            {
                yield return Line(rec, i++);   // tie's crooked again
                Close(5f, gh, dh - gh, 0.5f, 0.35f, 34f);
                yield return Line(rec, i++);   // that's why I need you
                if (bear != null) { bear.transform.localPosition = new Vector3(-0.38f, 1.02f, 2.25f); bear.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); }
                Close(6f, dh, gh - dh, 0.5f, -0.36f, 40f);
                yield return Line(rec, i++);   // hold on to Teddy
            }
            yield return FadeBlack(1f, 0.9f);
            Stamp("");

            // The backup: a hologram in the dark.
            s = NewSet("mem-backup");
            var col = hers ? new Color(1f, 0.45f, 0.8f) : new Color(0.4f, 0.65f, 1f);
            Stage(col * 0.02f, col * 0.05f, 0.05f, col * 0.25f, col * 0.12f, col * 0.04f);
            CineKit.Pillar(s, new Vector3(0f, 0f, 0f), 2.2f, 0.04f, CineKit.Glow(col, 2f), false);
            var ghost = hers ? Girl(s, new Vector3(0f, 0.05f, 0f), 180f, false, "Her") : Dad(s, new Vector3(0f, 0.05f, 0f), 180f, "Him");
            // Additive: the father's layered armour adds up to white at full strength.
            Holo(ghost, col, hers ? 1.4f : 0.3f);
            var gHead = P(0f, hers ? 1.6f : 1.7f, 0f);
            if (ghost != null) { gHead = HeadOf(ghost, gHead); ghost.HasLookTarget = true; ghost.LookTarget = gHead + Vector3.back * 3f; }
            var rng = new System.Random(hers ? 3 : 4);
            for (int k = 0; k < 40; k++)
            {
                var dot = CineKit.Ball(s, new Vector3(-3f + (float)rng.NextDouble() * 6f, (float)rng.NextDouble() * 4f, -2f + (float)rng.NextDouble() * 4f), 0.03f, CineKit.Glow(col, 3f));
                var mv = dot.AddComponent<Mover>();
                mv.velocity = new Vector3(0f, 0.15f + (float)rng.NextDouble() * 0.2f, 0f);
                mv.wrapAxis = 1;
                mv.wrapMin = 0f;
                mv.wrapSpan = 4f;
            }
            CineKit.PointAt(s, new Vector3(0f, 2.2f, -1.2f), col, 0.6f, 2f);
            Shot(11f, gHead + new Vector3(0.3f, -0.1f, -2.6f), gHead, gHead + new Vector3(0.1f, -0.05f, -1.4f), gHead, 34f, 30f);
            yield return FadeBlack(0f, 1.2f);
            yield return Line(rec, i++);
            yield return Line(rec, i++);
            CineKit.Text3D(s, new Vector3(0f, 2.6f, 0f), Vector3.forward, (hers ? "HSC-MED-0002" : "HSC-MED-0001") + "  //  BACKUP\nINTEGRITY " + (hers ? "41%" : "38%") + "  //  RESTORATION POSSIBLE",
                0.12f, col, DeviceFonts.Display, 4f, TextAnchor.MiddleCenter, 2);
            yield return Line(rec, i++);
            yield return Wait(0.8f);
            yield return FadeBlack(1f, 1.2f);
        }

        // ================================================================== the finale, on the roof

        static readonly Color CFather = new Color(0.45f, 0.7f, 1f);
        static readonly Color CHer = new Color(1f, 0.55f, 0.8f);

        static List<MemoryLine> FinaleLines(string which)
        {
            var l = new List<MemoryLine>();
            switch (which)
            {
                case "recognition":
                    l.Add(new MemoryLine(Speaker.Daughter, "Stay back! They told me you'd come to shut me down."));
                    l.Add(new MemoryLine(Speaker.FatherCyborg, "I'm not here to... Your face. I know your face."));
                    l.Add(new MemoryLine(Speaker.Daughter, "You had a tie. A blue tie. You let me fix it."));
                    l.Add(new MemoryLine(Speaker.FatherCyborg, "Every week I wake up next to a burnt teddy bear. It's yours. You're..."));
                    l.Add(new MemoryLine(Speaker.Daughter, "Dad?"));
                    l.Add(new MemoryLine(Speaker.Collector, "What are you waiting for? HSC-MED-0002 is a rogue unit. Terminate it.", "What are you waiting for? H.S.C. Med, zero zero zero two, is a rogue unit. Terminate it."));
                    l.Add(new MemoryLine(Speaker.FatherCyborg, "She's not an it. She's my daughter."));
                    l.Add(new MemoryLine(Speaker.Collector, "She is HSC property. So are you. End it, or we end you.", "She is H.S.C. property. So are you. End it, or we end you."));
                    l.Add(new MemoryLine(Speaker.Daughter, "Dad... it's okay. Do what they say. Live."));
                    break;
                case "spare":
                    l.Add(new MemoryLine(Speaker.FatherCyborg, "No. Not again. Never again."));
                    l.Add(new MemoryLine(Speaker.Collector, "Then we'll shut you down. Permanently."));
                    l.Add(new MemoryLine(Speaker.System, "Shutdown command received. Subject HSC-MED-0001. Goodbye.", "Shutdown command received. Subject, H.S.C. Med, zero zero zero one. Goodbye."));
                    l.Add(new MemoryLine(Speaker.Daughter, "No, no, no! Dad! Stay with me!"));
                    l.Add(new MemoryLine(Speaker.FatherCyborg, "Take my chip. It's all of me that's left. Bring me back, bug."));
                    l.Add(new MemoryLine(Speaker.Daughter, "I will. I promise. Every single night."));
                    l.Add(new MemoryLine(Speaker.Narrator, "HSC took her father twice. She will not let them do it a third time.", "H.S.C. took her father twice. She will not let them do it a third time."));
                    break;
                case "end":
                    l.Add(new MemoryLine(Speaker.FatherCyborg, "I'm sorry. I'm so sorry, bug."));
                    l.Add(new MemoryLine(Speaker.Daughter, "It's okay, Dad. You found me. That's enough."));
                    l.Add(new MemoryLine(Speaker.Collector, "Target terminated. Good work. Your balance has been adjusted."));
                    l.Add(new MemoryLine(Speaker.FatherCyborg, "Her chip. She kept a copy of herself. Of us."));
                    l.Add(new MemoryLine(Speaker.FatherCyborg, "I'm going to bring you back. Whatever it takes."));
                    l.Add(new MemoryLine(Speaker.Narrator, "HSC wanted a weapon. They made an enemy.", "H.S.C. wanted a weapon. They made an enemy."));
                    break;
            }
            return l;
        }

        /// <summary>The finale's lines, for baking.</summary>
        [VoiceScript]
        static IEnumerable<ScriptedLine> FinaleScript()
        {
            foreach (var w in new[] { "recognition", "spare", "end" })
                foreach (var l in FinaleLines(w))
                    yield return new ScriptedLine(l.who == Speaker.FatherCyborg ? VoiceCast.Player : MemoryLibrary.VoiceOf(l.who), l.text, l.spoken, "Finale: " + w);
        }

        IEnumerator FL(string which, int i, string name = null)
        {
            var lines = _filmLines ?? FinaleLines(which);
            if (i < 0 || i >= lines.Count) yield break;
            var l = lines[i];
            var who = name ?? (l.who == Speaker.FatherCyborg ? "You" : l.who == Speaker.Daughter ? "HSC-MED-0002" : l.Name);
            var color = l.who == Speaker.FatherCyborg ? HeroColor : l.Color;
            var voice = l.who == Speaker.FatherCyborg ? HeroVoice : l.Voice;
            yield return Say(voice, who, color, l.text, l.spoken);
        }

        /// <summary>A set on the real roof (the deck is still there): the city's own sky and rain.</summary>
        Transform RoofSet(string name, Transform roof)
        {
            ClearSet();
            _set = new GameObject("Set: " + name).transform;
            _set.SetParent(transform, false);
            if (roof != null) _set.SetPositionAndRotation(roof.position, roof.rotation);
            else _set.position = _stageBase;
            CityLook();
            return _set;
        }

        Vector3 R(float x, float y, float z) => _set != null ? _set.TransformPoint(new Vector3(x, y, z)) : new Vector3(x, y, z);

        /// <summary>Her, slumped on the deck, sparks flickering on her; you, a few steps away.</summary>
        void RoofActors(Transform s, out Bounties.BountyRig dad, out Bounties.BountyRig girl, out Vector3 dadHead, out Vector3 girlHead, out Light sparks)
        {
            // Slumped on a vent housing at the far end of the deck.
            CineKit.Box(s, new Vector3(0f, 0.22f, 7.15f), new Vector3(1f, 0.44f, 0.7f), CineKit.Lit(new Color(0.2f, 0.21f, 0.23f), 0.8f, 0.5f));
            girl = Girl(s, new Vector3(0f, 0f, 7f), 180f, false);
            girlHead = R(0f, 1.0f, 7f);
            if (girl != null)
            {
                girl.Sit = 1f;
                girl.Root.localPosition = new Vector3(0f, 0.46f - girl.HipHeight, 7f);
                girlHead = HeadOf(girl, girlHead);
            }
            dad = Dad(s, new Vector3(0f, 0f, 3.6f), 0f, "You");
            dadHead = R(0f, (FatherDef != null ? FatherDef.eyeHeight : 1.65f) + 0.05f, 3.6f);
            if (dad != null) dadHead = HeadOf(dad, dadHead);
            if (girl != null) { girl.HasLookTarget = true; girl.LookTarget = dadHead; }
            if (dad != null) { dad.HasLookTarget = true; dad.LookTarget = girlHead; }
            // Her damaged arm sparks: a low fill from below, not a lamp in her face.
            sparks = CineKit.PointAt(s, new Vector3(0.55f, 0.55f, 6.4f), CHer, 0.45f, 0.9f);
            sparks.gameObject.AddComponent<Spark>().light = sparks;
            CineKit.SpotAt(s, new Vector3(-2.5f, 4f, 3f), new Vector3(0f, 0.9f, 7f), new Color(0.85f, 0.9f, 1f), 1.6f, 40f, true);
            CineKit.SpotAt(s, new Vector3(2.5f, 4f, 8.5f), new Vector3(0f, 1.6f, 3.6f), new Color(0.8f, 0.85f, 1f), 1.2f, 40f);
        }

        IEnumerator Recognition(Transform roof)
        {
            var s = RoofSet("recognition", roof);
            RoofActors(s, out var dad, out var girl, out var dh, out var gh, out var sparks);
            var axis = (gh - dh);
            axis.y = 0f;
            axis.Normalize();
            var right = Vector3.Cross(Vector3.up, axis);
            Shot(8f, R(4.5f, 2.2f, 0.5f), (dh + gh) * 0.5f, R(3.4f, 1.8f, 1.6f), (dh + gh) * 0.5f, 44f, 38f);
            yield return FadeBlack(0f, 1f, true);
            yield return Wait(0.6f);
            Shot(5f, dh - axis * 0.8f + right * 0.45f + Vector3.up * 0.05f, gh, dh - axis * 0.6f + right * 0.4f, gh, 34f, 30f);
            yield return FL("recognition", 0);   // stay back
            Shot(6f, gh + axis * 0.2f + right * 0.6f + Vector3.up * 0.5f, dh, gh + right * 0.5f + Vector3.up * 0.45f, dh, 32f, 28f);
            yield return FL("recognition", 1);   // I know your face
            Shot(5f, gh - axis * 1.4f + right * 0.3f, gh, gh - axis * 1.0f + right * 0.2f, gh, 30f, 25f);
            yield return FL("recognition", 2);   // a blue tie
            Shot(6f, dh + axis * 1.2f - right * 0.3f, dh, dh + axis * 0.9f - right * 0.2f, dh, 30f, 25f);
            yield return FL("recognition", 3);   // a burnt teddy bear
            if (dad != null && dad.Root != null) dad.Root.localPosition = new Vector3(0f, 0f, 4.4f);
            Shot(4f, gh - axis * 0.9f + Vector3.up * 0.05f, gh, gh - axis * 0.7f, gh, 26f, 22f);
            yield return FL("recognition", 4, "Your daughter");   // Dad?
            Shot(8f, R(-5f, 3.2f, -1f), (dh + gh) * 0.5f, R(-4f, 2.6f, 0f), (dh + gh) * 0.5f, 46f, 40f);
            yield return FL("recognition", 5);   // terminate it
            Shot(5f, dh + axis * 1.2f - right * 0.3f, dh, dh + axis * 0.9f - right * 0.2f, dh, 30f, 25f);
            yield return FL("recognition", 6);   // she's my daughter
            yield return FL("recognition", 7);   // end it or we end you
            Shot(6f, gh - axis * 1.1f + right * 0.15f, gh, gh - axis * 0.8f + right * 0.1f, gh, 28f, 23f);
            yield return FL("recognition", 8, "Your daughter");   // live
            yield return Wait(0.8f);
            yield return FadeBlack(1f, 0.8f, true);
        }

        IEnumerator Spare(Transform roof)
        {
            var s = RoofSet("spare", roof);
            RoofActors(s, out var dad, out var girl, out var dh, out var gh, out var sparks);
            if (dad != null && dad.Root != null) dad.Root.localPosition = new Vector3(0f, 0f, 4.4f);
            var axis = (gh - dh);
            axis.y = 0f;
            axis.Normalize();
            var right = Vector3.Cross(Vector3.up, axis);
            Shot(6f, dh + axis * 1.2f - right * 0.3f, dh, dh + axis * 0.9f - right * 0.2f, dh, 30f, 25f);
            yield return FadeBlack(0f, 0.8f, true);
            yield return FL("spare", 0);   // not again
            Shot(7f, R(-5f, 3.2f, -1f), (dh + gh) * 0.5f, R(-4f, 2.6f, 0f), (dh + gh) * 0.5f, 46f, 40f);
            yield return FL("spare", 1);   // shut you down
            _flash = 0.5f;
            Sfx(CineKit.Beep, 0.8f);
            yield return FL("spare", 2);   // shutdown command
            Also(Collapse(dad, 1.4f));
            _shake = 0.5f;
            yield return Wait(0.6f);
            _shake = 0f;
            // She runs to you and holds you.
            if (girl != null) Also(MoveTo(girl, new Vector3(0.7f, 0.32f - girl.HipHeight, 4.6f), 1.2f));
            var down = R(0f, 0.3f, 4.4f);
            Shot(6f, R(2.4f, 1.3f, 3.2f), down, R(1.9f, 1.0f, 3.6f), down, 34f, 30f);
            yield return FL("spare", 3, "Your daughter");   // stay with me
            if (girl != null) { girl.HasLookTarget = true; girl.LookTarget = down; }
            // The chip glows at your wrist.
            var chip = CineKit.Ball(s, new Vector3(-0.3f, 0.2f, 4.2f), 0.06f, CineKit.Glow(CFather, 8f));
            CineKit.Point(chip.transform, Vector3.zero, CFather, 1f, 2f);
            yield return FL("spare", 4);   // take my chip
            if (chip != null) chip.transform.localPosition = new Vector3(0.45f, 0.7f, 4.5f);
            yield return FL("spare", 5, "Your daughter");   // I will
            Shot(10f, R(0f, 2.5f, 1f), down, R(0f, 9f, -6f), down, 40f, 50f);
            yield return FL("spare", 6);
            Also(TitleCard("HELIX CITY", "HER STORY", 0f, 4f, true));
            yield return Wait(4.4f);
            yield return FadeBlack(1f, 1.2f, true);
        }

        IEnumerator End(Transform roof)
        {
            var s = RoofSet("end", roof);
            RoofActors(s, out var dad, out var girl, out var dh, out var gh, out var sparks);
            if (dad != null && dad.Root != null) dad.Root.localPosition = new Vector3(0f, 0f, 4.4f);
            var axis = (gh - dh);
            axis.y = 0f;
            axis.Normalize();
            var right = Vector3.Cross(Vector3.up, axis);
            Shot(6f, dh + axis * 1.2f - right * 0.3f, dh, dh + axis * 0.9f - right * 0.2f, dh, 30f, 25f);
            yield return FadeBlack(0f, 0.8f, true);
            yield return FL("end", 0);   // I'm sorry
            Shot(6f, gh - axis * 1.1f + right * 0.15f, gh, gh - axis * 0.8f + right * 0.1f, gh, 28f, 23f);
            yield return FL("end", 1, "Your daughter");   // you found me
            _flash = 1.2f;
            Sfx(CineKit.Boom, 0.8f);
            if (sparks != null) sparks.enabled = false;
            Also(Collapse(girl, 1.6f));
            yield return Wait(1.6f);
            Shot(8f, R(-5f, 3.2f, -1f), (dh + gh) * 0.5f, R(-4f, 2.6f, 0f), (dh + gh) * 0.5f, 46f, 40f);
            yield return FL("end", 2);   // balance adjusted
            // The chip slides out of her wrist, glowing; you pick it up.
            var chip = CineKit.Ball(s, new Vector3(0.3f, 0.1f, 6.8f), 0.06f, CineKit.Glow(CHer, 8f));
            CineKit.Point(chip.transform, Vector3.zero, CHer, 1f, 2f);
            var cp = R(0.3f, 0.1f, 6.8f);
            Shot(5f, cp + new Vector3(0f, 0.6f, 0f) - axis * 1f, cp, cp + new Vector3(0f, 0.45f, 0f) - axis * 0.7f, cp, 34f, 28f);
            yield return FL("end", 3);   // her chip
            if (chip != null) chip.transform.localPosition = new Vector3(0.25f, 1.2f, 4.6f);
            Shot(6f, dh + axis * 1.2f - right * 0.3f, dh, dh + axis * 0.9f - right * 0.2f, dh, 30f, 25f);
            yield return FL("end", 4);   // I'm going to bring you back
            Shot(10f, R(0f, 2.5f, 1f), gh, R(0f, 9f, -6f), gh, 40f, 50f);
            yield return FL("end", 5);
            Also(TitleCard("HELIX CITY", "BRING DOWN HSC", 0f, 4f, true));
            yield return Wait(4.4f);
            yield return FadeBlack(1f, 1.2f, true);
        }

        IEnumerator Collapse(Bounties.BountyRig rig, float seconds)
        {
            if (rig == null) yield break;
            rig.HasLookTarget = false;
            float sit = rig.Sit;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                if (rig == null) yield break;
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                rig.Down = k;
                rig.Sit = Mathf.Lerp(sit, 0f, k);
                yield return null;
            }
            if (rig != null) { rig.Down = 1f; rig.Sit = 0f; }
        }

        IEnumerator MoveTo(Bounties.BountyRig rig, Vector3 localTo, float seconds)
        {
            if (rig == null || rig.Root == null) yield break;
            var from = rig.Root.localPosition;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                if (rig == null || rig.Root == null) yield break;
                rig.Root.localPosition = Vector3.Lerp(from, localTo, Mathf.SmoothStep(0f, 1f, t / seconds));
                rig.MoveSpeed = t < seconds * 0.85f ? 3f : 0f;
                yield return null;
            }
            if (rig != null) rig.MoveSpeed = 0f;
        }

        /// <summary>Sparks: a light that crackles.</summary>
        class Spark : MonoBehaviour
        {
            public Light light;
            float _next;

            void Update()
            {
                if (light == null || Time.unscaledTime < _next) return;
                light.intensity = UnityEngine.Random.value < 0.4f ? UnityEngine.Random.Range(3f, 7f) : 0.3f;
                _next = Time.unscaledTime + UnityEngine.Random.Range(0.03f, 0.15f);
            }
        }
    }
}
