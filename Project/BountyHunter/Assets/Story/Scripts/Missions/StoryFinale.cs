using System;
using CyberpunkCity;
using Devices;
using Districts;
using GameHUD;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Story
{
    /// <summary>
    /// The end of the story doc's finale, on the hotel roof: the recognition film, then the final choice.
    /// <para>
    /// SPARE HER: she lives; HSC shuts the father down for refusing the order, and you go on as her. She starts
    /// again at level 1 (skills and abilities reset), but with her own stronger body (the Daughter character: more
    /// health, damage, regeneration, her Arc Burst). His gear waits in the apartment chest and gun locker; she has
    /// her own small kit, his burnt tie on the bed and his memory chip.
    /// </para>
    /// <para>END IT: she dies; you keep your character, your level and everything you own, and take her memory chip.</para>
    /// Either way the story goes on: bring the other one back, and bring down HSC.
    /// </summary>
    public static class StoryFinale
    {
        public static bool Choosing => FinaleChoice.Current != null;
        /// <summary>"spare" or "end" once chosen.</summary>
        public static string LastChoice { get; private set; } = "";
        /// <summary>Tests: pick this ("spare" / "end") as soon as the choice opens.</summary>
        public static string AutoChoice;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { LastChoice = ""; AutoChoice = null; }

        internal static void Run(Transform roof, StoryMissionRunner runner)
        {
            IntroCinematic.PlayFinale("recognition", roof, () =>
                FinaleChoice.Show(choice =>
                {
                    LastChoice = choice;
                    Debug.Log("[Story] Final choice: " + choice);
                    IntroCinematic.PlayFinale(choice, roof, () =>
                    {
                        try
                        {
                            if (choice == "spare") Spare(runner);
                            else End(runner);
                        }
                        catch (Exception e) { Debug.LogException(e); }
                    });
                }));
        }

        // ================================================================== END IT

        static void End(StoryMissionRunner runner)
        {
            StoryState.Ending = "ended";
            if (runner != null) runner.EndFinale(true);
            StoryMissions.SetStage(StoryMissions.Stage.Epilogue);
            StoryMissions.GiveChip(MemoryLibrary.Her);
            Progression.PlayerProgress.AddXp(4000, "Story: Rogue Unit");
            var acct = NetAccounts.Current;
            if (acct != null) Bank.Deposit(acct, 25000, "HSC // contract HSC-MED-0002 terminated");
            HUDFeed.Post("THE STORY GOES ON", "Bring her back. Bring down HSC.", new Color(1f, 0.55f, 0.8f));
            if (GameMenu.GameFlow.InGame) GameMenu.GameFlow.Save(false);
        }

        // ================================================================== SPARE HER

        static void Spare(StoryMissionRunner runner)
        {
            var pc = Characters.PlayerCharacter.Local;
            var her = Characters.CharacterRoster.Find("daughter");
            var inv = PlayerInventory.Local;
            if (runner != null) runner.EndFinale(false);
            StoryState.FormerCharacter = pc != null && pc.Definition != null ? pc.Definition.Id : "";
            StoryState.Ending = "spared";
            StoryMissions.SetStage(StoryMissions.Stage.Epilogue);

            // His things go home: guns in the locker, the rest in the chest.
            MoveToApartment(inv);
            if (her != null && pc != null) pc.SetCharacter(her);
            else Debug.LogError("[Story] The Daughter character is missing (Tools > Characters > Build Daughter Character); you keep playing as the father.");

            // Her own life: level 1 again (skills and abilities too); lifetime stats, feats and discoveries stay.
            var d = Progression.PlayerProgress.Capture();
            d.level = 1;
            d.xp = 0;
            d.skillPoints = 0;
            d.ranks.Clear();
            d.abilities.Clear();
            d.selectedAbility = null;
            Progression.PlayerProgress.Load(d);

            StoryMissions.ApplyIdentity();
            Give(inv, "Weapon_VoltPistol", 1);
            Give(inv, "Ammo_LightRounds", 60);
            Give(inv, "Consumable_MedStim", 2);
            StoryMissions.GiveChip(MemoryLibrary.Him);
            var hp = LocalPlayer.Health;
            if (hp != null) { if (!hp.IsAlive) hp.Revive(hp.Max); else hp.RestoreHealth(hp.Max); }

            // Wake up in the apartment, as her. His tie is on the bed.
            IntroCinematic.Play(her, IntroCinematic.Phase.WakeUp, () =>
            {
                HUDFeed.Post("HER STORY", "Bring him back. Bring down HSC.", new Color(1f, 0.55f, 0.8f));
                HUDMessages.Show("You're playing as her now: level 1, but stronger. His gear is in the apartment's chest and gun locker.", new Color(1f, 0.55f, 0.8f));
                if (GameMenu.GameFlow.InGame) GameMenu.GameFlow.Save(false);
            });
        }

        /// <summary>Everything the hunter carries and wears goes into the apartment (what doesn't fit stays on them).</summary>
        static void MoveToApartment(PlayerInventory inv)
        {
            if (inv == null || inv.Hotbar == null) return;
            var chest = StoryDirector.Chest;
            var locker = StoryDirector.Locker;
            void Stow(ItemContainer from)
            {
                if (from == null) return;
                for (int i = 0; i < from.Size; i++)
                {
                    var s = from[i];
                    if (s == null || s.Item == null) continue;
                    var first = s.Item is WeaponDefinition ? locker : chest;
                    var second = first == locker ? chest : locker;
                    from.Set(i, null);
                    if (!first.TryAdd(s) && s.Count > 0 && !second.TryAdd(s) && s.Count > 0) from.Set(i, s);
                }
                from.MarkChanged();
            }
            Stow(inv.Hotbar);
            Stow(inv.Main);
            Stow(inv.Trinkets);
            Stow(inv.Backpacks);
        }

        static void Give(PlayerInventory inv, string key, int count)
        {
            var item = GameMenu.SaveSystem.FindItem(key);
            if (item == null || inv == null) return;
            var s = new ItemStack(item, count);
            if (!inv.TryAdd(s) && s.Count > 0) StoryDirector.Chest.TryAdd(s);
        }
    }

    /// <summary>The final choice window: SPARE HER or END IT, each saying plainly what it costs. Click twice to confirm.</summary>
    public class FinaleChoice : MonoBehaviour
    {
        public static FinaleChoice Current { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Current = null;

        Action<string> _chosen;
        string _armed;
        float _armedAt, _opened;
        Text _spareLabel, _endLabel;
        CanvasGroup _group;
        bool _done;

        public static void Show(Action<string> chosen)
        {
            if (Current != null) return;
            var go = new GameObject("Final Choice");
            var c = go.AddComponent<FinaleChoice>();
            c._chosen = chosen;
            c.Build();
            Current = c;
        }

        static readonly Color Pink = new Color(1f, 0.5f, 0.78f);
        static readonly Color Red = new Color(1f, 0.3f, 0.32f);

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 95;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>();
            _group = gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            var root = (RectTransform)transform;
            DeviceUI.Img(root, new Color(0f, 0f, 0f, 0.9f), null, "Black", true).rectTransform.FillParent();

            var kicker = DeviceUI.Text(root, DeviceUI.Track("THE FINAL CHOICE"), DeviceFonts.Display, 18, Pink, TextAnchor.UpperCenter, false, "Kicker");
            kicker.rectTransform.anchorMin = kicker.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            kicker.rectTransform.pivot = new Vector2(0.5f, 1f);
            kicker.rectTransform.anchoredPosition = new Vector2(0f, -150f);
            kicker.rectTransform.sizeDelta = new Vector2(1400f, 30f);
            var title = DeviceUI.Text(root, "HSC-MED-0002 is your daughter.", DeviceFonts.Heavy, 54, Color.white, TextAnchor.UpperCenter, false, "Title");
            title.rectTransform.anchorMin = title.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            title.rectTransform.pivot = new Vector2(0.5f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(0f, -190f);
            title.rectTransform.sizeDelta = new Vector2(1600f, 70f);
            DeviceUI.Shadow(title, 3f);
            var sub = DeviceUI.Text(root, "HSC ordered you to terminate her. Whatever you choose can't be undone.", DeviceFonts.Body, 24, new Color(0.8f, 0.85f, 0.92f), TextAnchor.UpperCenter, false, "Sub");
            sub.rectTransform.anchorMin = sub.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            sub.rectTransform.pivot = new Vector2(0.5f, 1f);
            sub.rectTransform.anchoredPosition = new Vector2(0f, -272f);
            sub.rectTransform.sizeDelta = new Vector2(1600f, 34f);

            _spareLabel = Card(root, -380f, "SPARE HER", Pink,
                "She lives.\n\nHSC shuts you down for refusing the order. You go on as her: back to level 1, skills and abilities reset, " +
                "but in her stronger body (more health, damage and regeneration, and her Arc Burst).\n\nYour gear waits in the apartment's chest and gun locker. " +
                "You keep his memory chip, to bring him back.", "1", () => Pick("spare"));
            _endLabel = Card(root, 380f, "END IT", Red,
                "She dies.\n\nYou keep your life, your character, your level and everything you own.\n\n" +
                "You keep her memory chip, to bring her back one day.", "2", () => Pick("end"));

            CityPlayerController.UIWantsKeyboard = true;
            CityPlayerController.UIWantsCursor = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            _opened = Time.unscaledTime;
        }

        Text Card(RectTransform root, float x, string label, Color accent, string body, string key, Action click)
        {
            var card = HUDTheme.Rect(label, root);
            card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
            card.anchoredPosition = new Vector2(x, -110f);
            card.sizeDelta = new Vector2(660f, 520f);
            DeviceUI.Panel(card, new Color(accent.r * 0.08f, accent.g * 0.06f, accent.b * 0.08f, 0.95f), accent.WithAlpha(0.85f), "Frame").rectTransform.FillParent();
            var t = DeviceUI.Text(card, body, DeviceFonts.Body, 23, new Color(0.88f, 0.9f, 0.95f), TextAnchor.UpperLeft, true, "Body");
            t.rectTransform.FillParent(40f, 40f, 40f, 140f);
            var b = DeviceUI.Button(card, label + "   [" + key + "]", ButtonLook.Outline(accent, new Color(0.03f, 0.02f, 0.03f, 0.95f)), click, DeviceFonts.Display, 26, label);
            var rt = b.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.offsetMin = new Vector2(40f, 36f);
            rt.offsetMax = new Vector2(-40f, 116f);
            return b.GetComponentInChildren<Text>();
        }

        void Pick(string choice)
        {
            if (_done || Time.unscaledTime - _opened < 0.6f) return;
            if (_armed == choice && Time.unscaledTime - _armedAt < 4f)
            {
                Finish(choice);
                return;
            }
            _armed = choice;
            _armedAt = Time.unscaledTime;
            DeviceSounds.Click();
            _spareLabel.text = choice == "spare" ? "CLICK AGAIN TO SPARE HER" : "SPARE HER   [1]";
            _endLabel.text = choice == "end" ? "CLICK AGAIN TO END IT" : "END IT   [2]";
        }

        void Update()
        {
            if (_done) return;
            _group.alpha = Mathf.Clamp01((Time.unscaledTime - _opened) * 2f);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            CityPlayerController.UIWantsKeyboard = true;
            CityPlayerController.UIWantsCursor = true;
            if (!string.IsNullOrEmpty(StoryFinale.AutoChoice) && Time.unscaledTime - _opened > 1f) { Finish(StoryFinale.AutoChoice); return; }
            if (_armed != null && Time.unscaledTime - _armedAt >= 4f)
            {
                _armed = null;
                _spareLabel.text = "SPARE HER   [1]";
                _endLabel.text = "END IT   [2]";
            }
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) Pick("spare");
            else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) Pick("end");
        }

        void Finish(string choice)
        {
            if (_done) return;
            _done = true;
            Current = null;
            CityPlayerController.UIWantsKeyboard = false;
            CityPlayerController.UIWantsCursor = false;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            DeviceSounds.Success();
            var cb = _chosen;
            Destroy(gameObject);
            try { cb?.Invoke(choice); }
            catch (Exception e) { Debug.LogException(e); }
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
        }
    }
}
