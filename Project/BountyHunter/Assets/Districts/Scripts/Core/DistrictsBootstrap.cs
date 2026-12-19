using Bounties;
using CyberpunkCity;
using Devices;
using GameHUD;
using UnityEngine;
using UnityEngine.UI;

namespace Districts
{
    /// <summary>
    /// Hooks the districts into the rest of the game when it starts: going down instead of dying, private house
    /// garages, the "route to police" button in the bounty app, jail bookings for crew payouts, and the zone
    /// HUD / zone guard on the player.
    /// </summary>
    public static class DistrictsBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            PlayerHealth.DeathHandler = Downed.HandleDeath;
            Vehicles.PublicGarage.AccessCheck = g =>
                !g.IsPrivate || DistrictState.OwnsHouse(g.privateOwner) ? null : "Private garage (this house isn't yours)";
            BountyManager.NearestStation = from =>
            {
                var f = CityFacilities.Nearest(FacilityKind.Police, from);
                return f != null ? f.door + f.outward * 1.5f : (Vector3?)null;
            };
            BountyManager.Paid += (def, amount) => JailBlock.Book(def);

            var go = new GameObject("Districts");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<DistrictsRunner>();
            go.AddComponent<DownedController>();
            go.AddComponent<ZoneHUD>();
            go.AddComponent<PedestrianSystem>();
            go.AddComponent<TrafficDrivers>();
            go.AddComponent<VehicleImpacts>();   // cars knock fighters flat (ragdolls that get back up)
            go.AddComponent<PlayerRagdoll>();    // the hunter's own body when they go down or get run over
            go.AddComponent<SideQuestRunner>();
            go.AddComponent<TaxiService>();
            go.AddComponent<TaxiHUD>();
        }
    }

    /// <summary>Keeps a <see cref="ZoneGuard"/> on the local player.</summary>
    public class DistrictsRunner : MonoBehaviour
    {
        float _next;

        void Update()
        {
            // Menus / character select / loading: build the passers-by's bodies now, not mid-drive.
            if (CityPlayerSpawner.Player == null) HumanFactory.WarmStep();
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.5f;
            var p = CityPlayerSpawner.Player;
            if (p != null && p.GetComponent<ZoneGuard>() == null) p.AddComponent<ZoneGuard>();
        }
    }

    /// <summary>
    /// The zone you're in: a chip under the minimap (name, level needed / recommended) and a banner when you
    /// cross into another zone.
    /// </summary>
    public class ZoneHUD : MonoBehaviour
    {
        Canvas _canvas;
        CanvasGroup _chipGroup, _bannerGroup;
        Text _chipName, _chipLevel, _bannerName, _bannerLine, _bannerWarn;
        Image _chipBar, _bannerBar;
        ZoneId _current;
        bool _known;
        float _bannerT = -99f, _next;

        void Awake()
        {
            var go = new GameObject("Zone HUD", typeof(RectTransform)) { layer = 5 };
            DontDestroyOnLoad(go);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 8;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            GameHUD.UIAccess.MarkHud(scaler);   // HUD Size scales it
            var root = (RectTransform)go.transform;

            // Chip under the minimap (top right).
            var chip = DeviceUI.Rect(root, "Zone Chip").Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -338f), new Vector2(250f, 46f));
            _chipGroup = chip.gameObject.AddComponent<CanvasGroup>();
            _chipGroup.alpha = 0f;
            _chipGroup.blocksRaycasts = false;
            HUDTheme.Img("Bg", chip, HUDTheme.Panel, HUDTheme.PanelBg.WithAlpha(0.92f)).rectTransform.Fill();
            _chipBar = DeviceUI.Img(chip, HUDTheme.Accent, null, "Bar");
            _chipBar.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(4f, 46f));
            _chipName = DeviceUI.Text(chip, "", DeviceFonts.Heavy, 18, Color.white, TextAnchor.UpperLeft, false, "Name");
            _chipName.rectTransform.FillParent(14f, 4f, 8f, 0f);
            _chipName.rectTransform.anchorMin = new Vector2(0f, 0.45f);   // its own top half: big text can't run into the line below
            _chipLevel = DeviceUI.Text(chip, "", DeviceFonts.BodyBold, 15, HUDTheme.TextDim, TextAnchor.LowerLeft, false, "Level");
            _chipLevel.rectTransform.FillParent(14f, 0f, 8f, 4f);
            _chipLevel.rectTransform.anchorMax = new Vector2(1f, 0.45f);
            _chipLevel.supportRichText = true;

            // Entry banner (upper middle).
            var banner = DeviceUI.Rect(root, "Zone Banner").Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -205f), new Vector2(1000f, 150f));
            _bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
            _bannerGroup.alpha = 0f;
            _bannerGroup.blocksRaycasts = false;
            _bannerName = DeviceUI.Text(banner, "", DeviceFonts.Heavy, 56, Color.white, TextAnchor.UpperCenter, false, "Name");
            _bannerName.rectTransform.FillParent(0f, 0f, 0f, 70f);
            DeviceUI.Shadow(_bannerName, 3f, 0.8f);
            _bannerBar = DeviceUI.Img(banner, Color.white, null, "Bar");
            _bannerBar.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -76f), new Vector2(360f, 3f));
            _bannerLine = DeviceUI.Text(banner, "", DeviceFonts.BodyBold, 24, HUDTheme.TextMain, TextAnchor.UpperCenter, false, "Line");
            _bannerLine.rectTransform.FillParent(0f, 86f, 0f, 30f);
            DeviceUI.Shadow(_bannerLine, 2f, 0.8f);
            _bannerWarn = DeviceUI.Text(banner, "", DeviceFonts.BodyBold, 20, HUDTheme.Warn, TextAnchor.UpperCenter, false, "Warn");
            _bannerWarn.rectTransform.FillParent(0f, 118f, 0f, 0f);
            DeviceUI.Shadow(_bannerWarn, 2f, 0.8f);
        }

        void OnDestroy()
        {
            if (_canvas != null) Destroy(_canvas.gameObject);
        }

        void Update()
        {
            var player = CityPlayerSpawner.Player;
            bool show = player != null && CityZones.HasLayout && GameMenu.GameFlow.InGame;
            _chipGroup.alpha = Mathf.MoveTowards(_chipGroup.alpha, show && !OverlayWindow.IsOpen ? 1f : 0f, Time.unscaledDeltaTime * 3f);
            float since = Time.unscaledTime - _bannerT;
            _bannerGroup.alpha = show ? Mathf.Clamp01(Mathf.Min(since * 3f, (4.2f - since) * 1.5f)) : 0f;
            if (!show) { _known = false; return; }
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.25f;
            // In a mission arena (high above its door) the district you went in from stays on the chip, and walking
            // over a district line on the map below brings up no banner.
            if (_known && CityZones.OffStreets) return;

            var zone = CityZones.ZoneAt(player.transform.position);
            var def = CityZones.Get(zone);
            int lvl = CityZones.LocalLevel;
            _chipName.text = def.UpperName;
            _chipName.color = Color.Lerp(def.color, Color.white, 0.25f);
            _chipBar.color = def.color;
            if (def.neutral) _chipLevel.text = "Neutral ground  //  no warrants";
            else
            {
                string rec = lvl >= def.recommendedLevel ? $"rec. {def.recommendedLevel}" : $"<color=#{HUDTheme.Hex(HUDTheme.Warn)}>rec. {def.recommendedLevel}</color>";
                _chipLevel.text = $"Level {def.requiredLevel}+  //  {rec}  //  you: {lvl}";
            }

            if (!_known || zone != _current)
            {
                bool first = !_known;
                _known = true;
                _current = zone;
                if (first && Time.timeSinceLevelLoad < 3f) return;   // no banner the moment the game loads
                _bannerT = Time.unscaledTime;
                _bannerName.text = def.UpperName;
                _bannerName.color = Color.Lerp(def.color, Color.white, 0.3f);
                _bannerBar.color = def.color;
                _bannerLine.text = def.tagline;
                _bannerWarn.text = def.neutral ? "Neutral zone: no bounties here"
                    : lvl < def.recommendedLevel ? $"Recommended level {def.recommendedLevel}  //  you're level {lvl}: watch yourself"
                    : $"Bounty zone  //  level {def.requiredLevel}+";
                _bannerWarn.color = def.neutral ? HUDTheme.Accent : lvl < def.recommendedLevel ? HUDTheme.Warn : HUDTheme.TextDim;
            }
        }
    }
}
