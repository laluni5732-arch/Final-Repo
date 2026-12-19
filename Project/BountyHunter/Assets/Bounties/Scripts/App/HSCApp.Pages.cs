using System;
using System.Collections.Generic;
using Devices;
using UnityEngine;
using UnityEngine.UI;

namespace Bounties
{
    public partial class HSCApp
    {
        // ================================================================== home

        void BuildHome(RectTransform c)
        {
            var acc = NetAccounts.Current;
            HSCTheme.PageHeader(c, "HSC HUNTER NETWORK // WELCOME BACK, " + acc.displayName, "HOME",
                "Your hunter dashboard. Take contracts from the wanted board, track subjects on your holo armband, and bring their bodies in at " +
                "any police station front desk to get paid straight into your " + Bank.BankName + " account. Clearance level: " +
                Districts.CityZones.LocalLevel + ".");

            var stats = DeviceUI.Rect(c, "Stats");
            stats.Layout(128f);
            var h = DeviceUI.HStack(stats, 18f);
            h.childForceExpandWidth = true;
            Tile(stats, "ACCOUNT BALANCE", Bank.Format(acc.balance), Bank.BankName + "  " + acc.accountNumber, HSCTheme.Green);
            Tile(stats, "ACTIVE CONTRACTS", BountyManager.ActiveContractCount.ToString(), "Open warrants you hold", HSCTheme.Cyan);
            Tile(stats, "BOUNTIES CLAIMED", acc.bountiesClaimed.ToString(), "Verified neutralizations", HSCTheme.Title);
            Tile(stats, "LIFETIME EARNINGS", Bank.Format(acc.totalEarned), "Paid out by HSC", HSCTheme.RedText);
            // The reconstruction debt: every bounty and mission pays it down (full tracker at the HQ front desk).
            var debt = HscDebt.Ledger(acc);
            Tile(stats, "HSC DEBT LEFT", debt.IsCleared ? "CLEARED" : Bank.Format(debt.owed), HscDebt.Percent(debt.Progress) + " paid off",
                debt.IsCleared ? HSCTheme.Green : HSCTheme.Amber);

            var row = DeviceUI.Rect(c, "Featured Row");
            row.Layout(340f);
            var hr = DeviceUI.HStack(row, 18f);
            hr.childForceExpandWidth = false;
            BuildFeatured(row);
            BuildBulletin(row);

            var how = HSCTheme.AutoPanel(c, new RectOffset(32, 32, 26, 28), 16f);
            HSCTheme.Label(how, "HOW PAYOUTS WORK");
            var steps = DeviceUI.Rect(how, "Steps");
            steps.Layout(118f);
            var hs = DeviceUI.HStack(steps, 26f);
            hs.childForceExpandWidth = true;
            Step(steps, "01", "ACCEPT", "Take a contract on the wanted board. The subject is located and marked for you.");
            Step(steps, "02", "TRACK", "Follow the HUD waypoint, or open the tracker on your holo armband.");
            Step(steps, "03", "NEUTRALIZE", "Bring the target down, then pick up the body: carry it, put it in a car's trunk, or ride a motorbike with it on your back.");
            Step(steps, "04", "TURN IN", "Carry the body to a police station front desk. The bounty is deposited to your bank account.");
        }

        void Tile(RectTransform parent, string label, string value, string sub, Color valueColor)
        {
            var p = DeviceUI.Panel(parent, HSCTheme.Panel, HSCTheme.Border, label);
            p.Layout(-1f, -1f, 1f);
            var l = DeviceUI.Text(p.transform, DeviceUI.Track(label), DeviceFonts.Display, 10, HSCTheme.Cyan, TextAnchor.UpperLeft);
            l.rectTransform.FillParent(24f, 22f, 10f, 0f);
            var v = DeviceUI.Text(p.transform, value, DeviceFonts.Heavy, 30, valueColor, TextAnchor.UpperLeft);
            v.rectTransform.FillParent(24f, 46f, 10f, 0f);
            DeviceUI.AddGlow(v, valueColor, 0.35f);
            var s = DeviceUI.Text(p.transform, sub, DeviceFonts.Body, 15, HSCTheme.Dim, TextAnchor.UpperLeft);
            s.rectTransform.FillParent(25f, 92f, 10f, 0f);
        }

        void Step(RectTransform parent, string num, string title, string text)
        {
            var col = DeviceUI.Rect(parent, title);
            col.Layout(-1f, -1f, 1f);
            var n = DeviceUI.Text(col, num.Replace('0', 'Ø'), DeviceFonts.Heavy, 30, HSCTheme.CyanDim, TextAnchor.UpperLeft);
            n.rectTransform.FillParent(0f, 0f, 0f, 0f);
            var t = DeviceUI.Text(col, DeviceUI.Track(title), DeviceFonts.Display, 13, HSCTheme.Ice, TextAnchor.UpperLeft);
            t.rectTransform.FillParent(68f, 10f, 0f, 0f);
            var b = DeviceUI.Text(col, text, DeviceFonts.Body, 17, HSCTheme.Text, TextAnchor.UpperLeft, true);
            b.rectTransform.FillParent(0f, 48f, 0f, 0f);
        }

        void BuildFeatured(RectTransform row)
        {
            BountyDefinition def = null;
            foreach (var d in BountyManager.AccessibleCatalog())
                if (BountyManager.StateOf(d) != ContractState.Paid || d.repeatable) { if (def == null || d.reward > def.reward) def = d; }
            var p = DeviceUI.Panel(row, HSCTheme.Panel, HSCTheme.Border, "Priority Warrant");
            p.Layout(-1f, ContentWidth * 0.58f);
            var pt = p.transform;
            var lab = HSCTheme.Label(pt, "PRIORITY WARRANT", HSCTheme.Red);
            lab.rectTransform.FillParent(30f, 24f, 30f, 0f);
            if (def == null)
            {
                var none = HSCTheme.Body(pt, "No active warrants right now. Check back later.", 19);
                none.rectTransform.FillParent(30f, 60f, 30f, 0f);
                return;
            }
            var portrait = DeviceUI.Rect(pt, "Portrait").Anchor(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -60f), new Vector2(200f, 250f));
            PortraitImage(portrait, def);
            DeviceUI.Clickable(portrait, () => OpenScan(def));
            float x = 254f;
            var name = DeviceUI.Text(pt, def.subjectName, DeviceFonts.Display, 30, HSCTheme.Ice, TextAnchor.UpperLeft);
            name.rectTransform.FillParent(x, 60f, 20f, 0f);
            var alias = DeviceUI.Text(pt, "ALIAS: " + def.DisplayAlias, DeviceFonts.Display, 12, HSCTheme.Cyan, TextAnchor.UpperLeft);
            alias.rectTransform.FillParent(x, 104f, 20f, 0f);
            var sum = HSCTheme.Body(pt, def.summary, 17);
            sum.rectTransform.FillParent(x, 130f, 30f, 0f);
            var reward = DeviceUI.Text(pt, Bank.Format(def.reward), DeviceFonts.Heavy, 30, Color.white, TextAnchor.UpperLeft);
            reward.rectTransform.FillParent(x, 218f, 20f, 0f);
            DeviceUI.AddGlow(reward, HSCTheme.Red, 0.9f);
            var badge = HSCTheme.Badge(pt, def.threat.ToString(), BountyDefinition.ThreatColor(def.threat));
            badge.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -22f), new Vector2(110f, 28f));
            var b1 = DeviceUI.Button(pt, DeviceUI.Track("OPEN CASE FILE"), HSCTheme.Danger, () => OpenCase(def), DeviceFonts.Display, 11);
            ((RectTransform)b1.transform).Anchor(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(x, 28f), new Vector2(230f, 42f));
            var b2 = DeviceUI.Button(pt, DeviceUI.Track("VIEW BOARD"), HSCTheme.Ghost, () => Show(Page.Wanted), DeviceFonts.Display, 11);
            ((RectTransform)b2.transform).Anchor(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(x + 246f, 28f), new Vector2(180f, 42f));
        }

        void BuildBulletin(RectTransform row)
        {
            var p = DeviceUI.Panel(row, HSCTheme.Panel, HSCTheme.Border, "Bulletin");
            p.Layout(-1f, ContentWidth * 0.42f - 18f, 1f);
            DeviceUI.VStack(p, 10f, new RectOffset(30, 30, 24, 20));
            HSCTheme.Label(p.transform, "NETWORK BULLETIN");
            var now = DateTime.Now;
            var items = new List<string>();
            var mgr = Mgr;
            foreach (var d in BountyManager.AccessibleCatalog())
            {
                var st = BountyManager.StateOf(d);
                var t = mgr != null ? mgr.LiveTarget(d) : null;
                if (st == ContractState.Active && t != null && t.IsAlive && CyberpunkCity.CityPlayerController.Active != null)
                    items.Add($"Telemetry lock on <color=#{HSCTheme.HexOf(HSCTheme.Ice)}>{d.subjectName}</color>: {Mathf.RoundToInt(Vector3.Distance(t.transform.position, CyberpunkCity.CityPlayerController.Active.transform.position))} m from your position.");
                else if (st == ContractState.TargetDown)
                    items.Add($"<color=#{HSCTheme.HexOf(HSCTheme.Amber)}>{d.subjectName}</color> is down. Bring the body to a police station to claim {Bank.Format(d.reward)}.");
                else
                    items.Add($"Sighting: <color=#{HSCTheme.HexOf(HSCTheme.Ice)}>{d.subjectName}</color> reported in {d.ZoneName.ToUpperInvariant()}, near {d.lastSeen}.");
            }
            items.Add("Reminder: HSC pays for the body, not the kill. No body, no payout.");
            items.Add("Payout desk: every police station books subjects and pays on the spot. No more uploads.");
            for (int i = 0; i < items.Count && i < 5; i++)
            {
                var stamp = now.AddMinutes(-(i * 17 + 3)).ToString("HH:mm");
                var t = HSCTheme.Body(p.transform, $"<color=#{HSCTheme.HexOf(HSCTheme.CyanDim)}>{stamp}</color>   {items[i]}", 16);
                t.Layout(-1f, -1f, -1f, -1f, 22f);
            }
        }

        // ================================================================== wanted board

        void BuildWanted(RectTransform c)
        {
            HSCTheme.PageHeader(c, "HSC GLOBAL THREAT DATABASE // ACTIVE WARRANTS", "WANTED BOUNTY BOARD",
                "Select a subject portrait to open the 3D scan. Select the red bounty button to open that subject's case story.");
            int i = 0, locked = 0, nextLevel = int.MaxValue;
            string nextZone = "";
            foreach (var def in BountyManager.Catalog)
            {
                if (BountyManager.Accessible(def)) { WantedRow(c, def, ++i); continue; }
                locked++;
                if (def.RequiredLevel < nextLevel) { nextLevel = def.RequiredLevel; nextZone = def.ZoneName; }
            }
            if (i == 0)
            {
                var p = HSCTheme.AutoPanel(c);
                HSCTheme.Body(p, BountyManager.Catalog.Count == 0
                    ? "No active warrants. Bounties are BountyDefinition assets in a Resources/Bounties folder."
                    : "No warrants match your clearance yet. Level up to unlock the first district.", 19);
            }
            if (locked > 0)
            {
                var p = HSCTheme.AutoPanel(c, new RectOffset(32, 32, 22, 22), 8f, HSCTheme.PanelDark, HSCTheme.Border, "Classified");
                HSCTheme.Label(p, "CLASSIFIED WARRANTS", HSCTheme.Amber);
                HSCTheme.Body(p, $"{locked} more warrant{(locked == 1 ? " is" : "s are")} above your clearance (level {Districts.CityZones.LocalLevel}). " +
                                 $"Reach level {nextLevel} to open {nextZone.ToUpperInvariant()} contracts.", 18, HSCTheme.Text);
            }
        }

        void WantedRow(RectTransform c, BountyDefinition def, int index)
        {
            const float H = 240f, IndexW = 58f, PortraitW = 190f, BountyW = 250f;
            var row = DeviceUI.Panel(c, HSCTheme.Panel, HSCTheme.Border, "Row " + def.subjectName);
            row.Layout(H);
            var rt = row.rectTransform;

            // Index column with the rotated number
            var idx = DeviceUI.Img(rt, HSCTheme.PanelDark, null, "Index");
            idx.rectTransform.anchorMin = new Vector2(0f, 0f);
            idx.rectTransform.anchorMax = new Vector2(0f, 1f);
            idx.rectTransform.pivot = new Vector2(0f, 0.5f);
            idx.rectTransform.offsetMin = new Vector2(1f, 1f);
            idx.rectTransform.offsetMax = new Vector2(IndexW, -1f);
            var num = DeviceUI.Text(idx.transform, index.ToString("00").Replace('0', 'Ø'), DeviceFonts.Display, 18, HSCTheme.CyanDim, TextAnchor.MiddleCenter);
            num.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(80f, 30f));
            num.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f);
            var sep = DeviceUI.Img(rt, HSCTheme.Border, null, "Sep");
            sep.rectTransform.anchorMin = new Vector2(0f, 0f);
            sep.rectTransform.anchorMax = new Vector2(0f, 1f);
            sep.rectTransform.sizeDelta = new Vector2(1f, 0f);
            sep.rectTransform.anchoredPosition = new Vector2(IndexW, 0f);

            // Portrait → 3D scan
            var portrait = DeviceUI.Rect(rt, "Portrait");
            portrait.anchorMin = new Vector2(0f, 0f);
            portrait.anchorMax = new Vector2(0f, 1f);
            portrait.pivot = new Vector2(0f, 0.5f);
            portrait.offsetMin = new Vector2(IndexW + 1f, 1f);
            portrait.offsetMax = new Vector2(IndexW + 1f + PortraitW, -1f);
            PortraitImage(portrait, def);
            var hover = DeviceUI.Img(portrait, new Color(0.3f, 0.75f, 1f, 0f), null, "Hover");
            hover.rectTransform.FillParent();
            var scanLbl = DeviceUI.Text(hover.transform, DeviceUI.Track("OPEN 3D SCAN"), DeviceFonts.Display, 10, new Color(1f, 1f, 1f, 0f), TextAnchor.LowerCenter);
            scanLbl.rectTransform.FillParent(0f, 0f, 0f, 14f);
            DeviceUI.Clickable(portrait, () => OpenScan(def), hover, new Color(0.3f, 0.75f, 1f, 0f), new Color(0.3f, 0.75f, 1f, 0.12f));
            var hl = portrait.gameObject.AddComponent<UIHover>();
            hl.target = scanLbl;
            hl.normal = new Color(1f, 1f, 1f, 0f);
            hl.hover = HSCTheme.Ice;

            // Details
            float x0 = IndexW + PortraitW + 26f;
            var d = DeviceUI.Rect(rt, "Details");
            d.FillParent(x0, 0f, BountyW + 24f, 0f);
            var caseT = DeviceUI.Text(d, DeviceUI.Track("WANTED // CASE " + def.caseNumber), DeviceFonts.Display, 12, HSCTheme.Red, TextAnchor.UpperLeft);
            caseT.rectTransform.FillParent(0f, 24f, 0f, 0f);
            var name = DeviceUI.Text(d, def.subjectName, DeviceFonts.Display, 30, HSCTheme.Ice, TextAnchor.UpperLeft);
            name.rectTransform.FillParent(0f, 44f, 140f, 0f);
            var alias = DeviceUI.Text(d, "ALIAS: " + def.DisplayAlias, DeviceFonts.Display, 11, HSCTheme.Cyan, TextAnchor.UpperLeft);
            alias.rectTransform.FillParent(0f, 86f, 0f, 0f);
            var sum = DeviceUI.Text(d, def.summary, DeviceFonts.Body, 18, HSCTheme.Text, TextAnchor.UpperLeft, true);
            sum.rectTransform.FillParent(0f, 110f, 0f, 0f);
            sum.lineSpacing = 1.12f;
            var div = DeviceUI.Img(d, DeviceUI.Hex("#15324a"), null, "Divider");
            div.rectTransform.TopStrip(170f, 1f);
            Column(d, 0f, "CLASSIFICATION", def.classification);
            Column(d, 0.38f, "STATUS", StatusText(def));
            Column(d, 0.62f, "ZONE // LEVEL", def.ZoneName.ToUpperInvariant() + "  //  LV " + def.RequiredLevel + "+  (rec " + def.RecommendedLevel + ")");
            var badge = HSCTheme.Badge(d, def.threat.ToString(), BountyDefinition.ThreatColor(def.threat));
            badge.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, -20f), new Vector2(104f, 30f));

            // Red bounty panel → case file
            var bp = DeviceUI.Img(rt, HSCTheme.RedBg, null, "Bounty");
            bp.rectTransform.anchorMin = new Vector2(1f, 0f);
            bp.rectTransform.anchorMax = new Vector2(1f, 1f);
            bp.rectTransform.pivot = new Vector2(1f, 0.5f);
            bp.rectTransform.offsetMin = new Vector2(-BountyW, 1f);
            bp.rectTransform.offsetMax = new Vector2(-1f, -1f);
            var grad = DeviceUI.Img(bp.transform, HSCTheme.RedBg2, DeviceUI.GradientV, "Gradient");
            grad.rectTransform.FillParent();
            grad.rectTransform.localScale = new Vector3(1f, -1f, 1f);
            var edge = DeviceUI.Img(bp.transform, HSCTheme.RedBorder, null, "Edge");
            edge.rectTransform.anchorMin = new Vector2(0f, 0f);
            edge.rectTransform.anchorMax = new Vector2(0f, 1f);
            edge.rectTransform.sizeDelta = new Vector2(1f, 0f);
            var l1 = DeviceUI.Text(bp.transform, DeviceUI.Track("WANTED BOUNTY"), DeviceFonts.Display, 10, HSCTheme.RedText, TextAnchor.MiddleCenter);
            l1.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 34f), new Vector2(BountyW, 20f));
            var amt = DeviceUI.Text(bp.transform, Bank.Format(def.reward), DeviceFonts.Heavy, def.reward >= 10000000 ? 24 : 29, Color.white, TextAnchor.MiddleCenter);
            amt.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(BountyW, 40f));
            DeviceUI.AddGlow(amt, HSCTheme.Red, 1.1f);
            var l2 = DeviceUI.Text(bp.transform, DeviceUI.Track("OPEN CASE FILE") + "  >", DeviceFonts.Display, 9, HSCTheme.RedText, TextAnchor.MiddleCenter);
            l2.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(BountyW, 20f));
            var st = BountyManager.StateOf(def);
            if (st != ContractState.None)
            {
                var rec = BountyManager.RecordOf(def);
                string chip = st == ContractState.Paid ? "CLAIMED" + (rec != null && rec.claims > 1 ? " x" + rec.claims : "") : HSCTheme.StateText(st).ToUpperInvariant();
                var cs = DeviceUI.Text(bp.transform, DeviceUI.Track(chip), DeviceFonts.Display, 9, HSCTheme.StateColor(st), TextAnchor.LowerCenter);
                cs.rectTransform.FillParent(6f, 0f, 6f, 16f);
            }
            var hoverRed = DeviceUI.Img(bp.transform, new Color(1f, 0.3f, 0.35f, 0f), null, "Hover");
            hoverRed.rectTransform.FillParent();
            DeviceUI.Clickable(bp.rectTransform, () => OpenCase(def), hoverRed, new Color(1f, 0.3f, 0.35f, 0f), new Color(1f, 0.3f, 0.35f, 0.08f));
        }

        static string StatusText(BountyDefinition def)
        {
            var s = BountyManager.StateOf(def);
            return s switch
            {
                ContractState.Active => "Hunted",
                ContractState.TargetDown => "Neutralized (unverified)",
                ContractState.Paid when BountyManager.LevelLocked(def) => "Locked // LV " + def.RecommendedLevel,
                ContractState.Paid => def.repeatable ? "Re-sighted" : "Closed",
                _ when BountyManager.LevelLocked(def) => "Locked // LV " + def.RecommendedLevel,
                _ => def.status,
            };
        }

        static void Column(RectTransform parent, float x, string label, string value)
        {
            var col = DeviceUI.Rect(parent, label);
            col.anchorMin = new Vector2(x, 0f);
            col.anchorMax = new Vector2(x + 0.36f, 0f);
            col.pivot = new Vector2(0f, 0f);
            col.offsetMin = new Vector2(0f, 18f);
            col.offsetMax = new Vector2(0f, 62f);
            var l = DeviceUI.Text(col, DeviceUI.Track(label), DeviceFonts.Display, 9, HSCTheme.Dim, TextAnchor.UpperLeft);
            l.rectTransform.FillParent();
            var v = DeviceUI.Text(col, value, DeviceFonts.BodyBold, 17, HSCTheme.Ice, TextAnchor.UpperLeft);
            v.rectTransform.FillParent(0f, 20f, 0f, 0f);
        }

        static void PortraitImage(RectTransform rt, BountyDefinition def)
        {
            DeviceUI.Img(rt, DeviceUI.Hex("#08121b"), null, "Bg").rectTransform.FillParent();
            var img = DeviceUI.Rect(rt, "Image").gameObject.AddComponent<RawImage>();
            img.texture = BountyStudio.Portrait(def);
            img.raycastTarget = false;
            img.rectTransform.FillParent();
            var fit = img.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = img.texture != null ? img.texture.width / (float)img.texture.height : 0.8f;
            rt.gameObject.AddComponent<RectMask2D>();
        }

        // ================================================================== case file

        void BuildCaseFile(RectTransform c, BountyDefinition def)
        {
            var back = DeviceUI.Button(c, DeviceUI.Track("<  BACK TO WANTED BOARD"), new ButtonLook
            {
                bg = HSCTheme.Bg, bgHover = DeviceUI.Hex("#0c1d2a"), bgPressed = DeviceUI.Hex("#102637"), border = Color.clear, text = HSCTheme.Cyan,
            }, () => Show(Page.Wanted), DeviceFonts.Display, 11);
            back.Layout(30f);
            back.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleLeft;

            // Header
            var head = DeviceUI.Panel(c, HSCTheme.Panel, HSCTheme.Border, "Case Header");
            head.Layout(170f);
            var ht = head.transform;
            var lab = HSCTheme.Label(ht, "HSC CASE FILE // CASE " + def.caseNumber, HSCTheme.Red);
            lab.rectTransform.FillParent(32f, 26f, 300f, 0f);
            var name = HSCTheme.Heading(ht, def.subjectName, 44, HSCTheme.Ice);
            name.rectTransform.FillParent(32f, 50f, 300f, 0f);
            var alias = DeviceUI.Text(ht, "ALIAS: " + def.DisplayAlias + "     " + DeviceUI.Track(def.classification.ToUpperInvariant()), DeviceFonts.Display, 12, HSCTheme.Cyan, TextAnchor.UpperLeft);
            alias.rectTransform.FillParent(34f, 116f, 300f, 0f);
            var rewardBox = DeviceUI.Img(ht, HSCTheme.RedBg, null, "Reward");
            rewardBox.rectTransform.anchorMin = new Vector2(1f, 0f);
            rewardBox.rectTransform.anchorMax = new Vector2(1f, 1f);
            rewardBox.rectTransform.pivot = new Vector2(1f, 0.5f);
            rewardBox.rectTransform.offsetMin = new Vector2(-280f, 1f);
            rewardBox.rectTransform.offsetMax = new Vector2(-1f, -1f);
            var rl = DeviceUI.Text(rewardBox.transform, DeviceUI.Track("WANTED BOUNTY"), DeviceFonts.Display, 10, HSCTheme.RedText, TextAnchor.MiddleCenter);
            rl.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 36f), new Vector2(280f, 20f));
            var ra = DeviceUI.Text(rewardBox.transform, Bank.Format(def.reward), DeviceFonts.Heavy, 30, Color.white, TextAnchor.MiddleCenter);
            ra.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 2f), new Vector2(280f, 44f));
            DeviceUI.AddGlow(ra, HSCTheme.Red, 1.1f);
            var badge = HSCTheme.Badge(rewardBox.transform, def.threat.ToString(), BountyDefinition.ThreatColor(def.threat));
            badge.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(110f, 26f));

            // Two columns
            var cols = DeviceUI.Rect(c, "Columns");
            var hc = DeviceUI.HStack(cols, 18f, null, TextAnchor.UpperLeft);
            hc.childForceExpandHeight = false;
            hc.childControlHeight = true;

            var left = DeviceUI.Rect(cols, "Left");
            left.Layout(-1f, 360f);
            DeviceUI.VStack(left, 18f);
            var portrait = DeviceUI.Rect(left, "Portrait");
            portrait.Layout(450f);
            PortraitImage(portrait, def);
            DeviceUI.Panel(portrait, Color.clear, HSCTheme.Border, "Frame").rectTransform.FillParent();
            var hint = DeviceUI.Text(portrait, DeviceUI.Track("CLICK FOR 3D SCAN"), DeviceFonts.Display, 9, HSCTheme.Cyan, TextAnchor.LowerCenter);
            hint.rectTransform.FillParent(0f, 0f, 0f, 12f);
            DeviceUI.Shadow(hint);
            DeviceUI.Clickable(portrait, () => OpenScan(def));
            var facts = HSCTheme.AutoPanel(left, new RectOffset(24, 24, 20, 20), 6f);
            Fact(facts, "STATUS", StatusText(def));
            Fact(facts, "DISTRICT", def.ZoneName.ToUpperInvariant(), Districts.CityZones.Get(def.zone).color);
            Fact(facts, "LAST SEEN", def.lastSeen);
            Fact(facts, "REQUIRED LEVEL", def.RequiredLevel.ToString(), Districts.CityZones.LocalLevel >= def.RequiredLevel ? HSCTheme.Ice : HSCTheme.RedText);
            Fact(facts, "RECOMMENDED", "LEVEL " + def.RecommendedLevel, Districts.CityZones.LocalLevel >= def.RecommendedLevel ? HSCTheme.Ice : HSCTheme.Amber);
            {
                var rating = BossLevel.Rate(def, BossLevel.LocalLevel);
                float yours = BossLevel.DamageTaken(def, BossLevel.LocalLevel), its = BossLevel.DamageDealt(def, BossLevel.LocalLevel);
                Fact(facts, "FIGHT ODDS", BossLevel.Label(rating) + (Mathf.Abs(yours - 1f) > 0.01f ? $"  //  YOU {yours:0.##}X / IT {its:0.##}X" : ""), BossLevel.ColorOf(rating));
            }
            Fact(facts, "HEIGHT", def.height.ToString("0.00") + " m");
            Fact(facts, "THREAT", def.threat.ToString().ToUpperInvariant(), BountyDefinition.ThreatColor(def.threat));
            Fact(facts, "PROOF REQUIRED", "The body (police front desk)");

            var right = DeviceUI.Rect(cols, "Right");
            right.Layout(-1f, ContentWidth - 378f, 1f);   // explicit width: wrapped text would otherwise claim its one-line width
            DeviceUI.VStack(right, 18f);

            var story = HSCTheme.AutoPanel(right);
            HSCTheme.Label(story, "CASE STORY");
            HSCTheme.Body(story, string.IsNullOrEmpty(def.caseStory) ? def.summary : def.caseStory, 19);

            var abil = HSCTheme.AutoPanel(right, null, 14f);
            HSCTheme.Label(abil, "KNOWN ABILITIES");
            if (def.abilities.Count == 0) HSCTheme.Body(abil, "None on record.", 18);
            foreach (var a in def.abilities)
            {
                if (a == null) continue;
                var item = DeviceUI.Rect(abil, a.abilityName);
                DeviceUI.VStack(item, 4f, new RectOffset(18, 0, 2, 2));
                var bar = DeviceUI.Img(item, a.color, null, "Bar");
                bar.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                bar.rectTransform.anchorMin = new Vector2(0f, 0f);
                bar.rectTransform.anchorMax = new Vector2(0f, 1f);
                bar.rectTransform.pivot = new Vector2(0f, 0.5f);
                bar.rectTransform.sizeDelta = new Vector2(3f, 0f);
                var n = DeviceUI.Text(item, a.abilityName.ToUpperInvariant() + (a.IsPassive ? "   <size=10><color=#" + HSCTheme.HexOf(HSCTheme.Dim) + ">PASSIVE</color></size>" : ""),
                                      DeviceFonts.Display, 15, Color.Lerp(a.color, Color.white, 0.45f), TextAnchor.UpperLeft, true);
                n.Layout(22f);
                HSCTheme.Body(item, a.description, 17);
            }

            BuildContractBox(right, def);
        }

        void BuildContractBox(RectTransform parent, BountyDefinition def)
        {
            var box = HSCTheme.AutoPanel(parent, null, 12f, null, HSCTheme.BorderBright, "Contract");
            HSCTheme.Label(box, "CONTRACT");
            var st = BountyManager.StateOf(def);
            var rec = BountyManager.RecordOf(def);
            // (Old saves: a proof tag in the inventory still pays like the body.)
            bool proofs = BountyManager.AwaitingTurnIn(def);
            bool secured = BountyManager.BodySecured(def) || BountyManager.ProofCount(def) > 0;
            string line = st switch
            {
                ContractState.Active => BountyManager.ProofCount(def) > 0
                    ? $"You are carrying the {def.proofName}. Turn it in at a police station front desk to claim {Bank.Format(def.reward)}."
                    : $"Contract active. {def.subjectName} has been located in {def.ZoneName.ToUpperInvariant()} - follow your waypoint or open the tracker.",
                ContractState.TargetDown => secured
                    ? $"Target down. You have the body - take it to any police station front desk to get paid."
                    : $"Target down. Pick up {def.subjectName}'s body and bring it to a police station front desk (carry it, use a car's trunk, or ride a motorbike).",
                ContractState.Paid => $"Paid {Bank.Format(rec != null && rec.reward > 0 ? rec.reward : def.reward)}" + (rec != null && rec.claims > 1 ? $" ({rec.claims} times)" : "") +
                                      (def.repeatable ? ". The warrant has been reissued - you can take it again." : ". Case closed."),
                ContractState.Abandoned => "You abandoned this contract. You can take it again.",
                _ when BountyManager.LevelLocked(def) => $"LOCKED: {def.subjectName} is a level {def.RecommendedLevel} contract and you're level {Districts.CityZones.LocalLevel}. " +
                                                         "HSC hands it out once you reach that level: hunt lower contracts, play missions or take HSC gigs to level up.",
                _ => $"Accept the contract and HSC will locate {def.subjectName} in {def.ZoneName.ToUpperInvariant()} for you. Paid at any police station when you bring the body in: {Bank.Format(def.reward)}.",
            };
            var t = HSCTheme.Body(box, line, 19, HSCTheme.StateColor(st) == HSCTheme.Text ? HSCTheme.Text : Color.Lerp(HSCTheme.StateColor(st), Color.white, 0.25f));
            t.Layout(-1f, -1f, -1f, -1f, 26f);
            var crewNote = BountyManager.CrewNote(def);
            if (crewNote != null) HSCTheme.Body(box, crewNote, 17, HSCTheme.Cyan).Layout(-1f, -1f, -1f, -1f, 24f);
            var msg = HSCTheme.Body(box, "", 17, HSCTheme.RedText);
            msg.Layout(-1f, -1f, -1f, -1f, 0f);

            var buttons = DeviceUI.Rect(box, "Buttons");
            buttons.Layout(48f);
            DeviceUI.HStack(buttons, 14f);
            void Btn(string label, ButtonLook look, float w, Action a)
            {
                var b = DeviceUI.Button(buttons, DeviceUI.Track(label), look, a, DeviceFonts.Display, 12);
                b.Layout(-1f, w);
            }
            if (BountyManager.CanAccept(def) && BountyManager.LevelLocked(def))
                Btn("LOCKED  //  LEVEL " + def.RecommendedLevel, HSCTheme.Ghost, 300f, () => { msg.text = BountyManager.LevelLockReason(def); DeviceSounds.Deny(); });
            else if (BountyManager.CanAccept(def))
                Btn(BountyManager.Role != BountyManager.CrewRole.Solo ? "ACCEPT FOR CREW" : "ACCEPT CONTRACT", HSCTheme.Danger, 280f, () =>
                {
                    if (Mgr.Accept(def, out var m)) Toast(m, HSCTheme.Cyan);
                    else { msg.text = m; DeviceSounds.Deny(); }
                });
            if (st == ContractState.Active || st == ContractState.TargetDown)
            {
                if (proofs)
                    Btn("ROUTE TO POLICE", HSCTheme.Solid(HSCTheme.Green), 260f, () => RouteToStation(msg));
                bool tracking = Mgr.Tracked == def;
                Btn(tracking ? "WAYPOINT ON" : "SET WAYPOINT", tracking ? HSCTheme.Primary : HSCTheme.Ghost, 220f, () =>
                {
                    Mgr.Tracked = tracking ? null : def;
                });
                Btn("TRACKER", HSCTheme.Ghost, 160f, () => Show(Page.Tracker));
                Btn("ABANDON", HSCTheme.Ghost, 150f, () => { Mgr.Abandon(def); Toast("Contract abandoned.", HSCTheme.Dim); });
            }
        }

        /// <summary>Bodies are paid for at a police station: puts a map waypoint on the nearest one.</summary>
        void RouteToStation(Text msg)
        {
            var pc = CyberpunkCity.CityPlayerController.Active;
            var at = BountyManager.NearestStation != null && pc != null ? BountyManager.NearestStation(pc.transform.position) : null;
            if (at == null)
            {
                const string none = "No police station on file. Bring the body to any police station front desk.";
                if (msg != null) msg.text = none;
                Toast(none, HSCTheme.RedText);
                DeviceSounds.Deny();
                return;
            }
            GameHUD.MapWaypoint.Set(at.Value, "POLICE STATION");
            Toast($"Waypoint set: nearest police station, {Mathf.RoundToInt(Vector3.Distance(at.Value, pc.transform.position))} m. Carry the body in to the front desk.", HSCTheme.Green);
        }

        // ================================================================== contracts

        void BuildContracts(RectTransform c)
        {
            var acc = NetAccounts.Current;
            HSCTheme.PageHeader(c, "HSC CONTRACT LEDGER // " + acc.displayName, "MY CONTRACTS",
                "Warrants you have taken, their status and payouts. Once a subject is down, bring the body to a police station front desk.");
            int shown = 0;
            foreach (var def in BountyManager.Catalog)
            {
                var st = BountyManager.StateOf(def);
                if (st == ContractState.None) continue;
                ContractRow(c, def, st);
                shown++;
            }
            if (shown == 0)
            {
                var p = HSCTheme.AutoPanel(c, null, 14f);
                HSCTheme.Body(p, "You don't hold any contracts yet. Pick a subject on the wanted board and accept the contract.", 19);
                var line = DeviceUI.Rect(p, "Buttons");
                line.Layout(46f);
                DeviceUI.HStack(line);
                var b = DeviceUI.Button(line, DeviceUI.Track("OPEN WANTED BOARD"), HSCTheme.Danger, () => Show(Page.Wanted), DeviceFonts.Display, 12);
                b.Layout(-1f, 280f);
            }
        }

        void ContractRow(RectTransform c, BountyDefinition def, ContractState st)
        {
            var row = DeviceUI.Panel(c, HSCTheme.Panel, st == ContractState.TargetDown ? HSCTheme.Amber : HSCTheme.Border, "Contract " + def.subjectName);
            row.Layout(156f);
            var rt = row.rectTransform;
            var portrait = DeviceUI.Rect(rt, "Portrait");
            portrait.anchorMin = new Vector2(0f, 0f);
            portrait.anchorMax = new Vector2(0f, 1f);
            portrait.pivot = new Vector2(0f, 0.5f);
            portrait.offsetMin = new Vector2(1f, 1f);
            portrait.offsetMax = new Vector2(124f, -1f);
            PortraitImage(portrait, def);
            DeviceUI.Clickable(portrait, () => OpenCase(def));

            var rec = BountyManager.RecordOf(def);
            var caseT = DeviceUI.Text(rt, DeviceUI.Track("CASE " + def.caseNumber), DeviceFonts.Display, 11, HSCTheme.Red, TextAnchor.UpperLeft);
            caseT.rectTransform.FillParent(150f, 22f, 0f, 0f);
            var name = DeviceUI.Text(rt, def.subjectName, DeviceFonts.Display, 24, HSCTheme.Ice, TextAnchor.UpperLeft);
            name.rectTransform.FillParent(150f, 42f, 0f, 0f);
            var state = DeviceUI.Text(rt, DeviceUI.Track(HSCTheme.StateText(st).ToUpperInvariant()), DeviceFonts.Display, 11, HSCTheme.StateColor(st), TextAnchor.UpperLeft);
            state.rectTransform.FillParent(150f, 80f, 0f, 0f);
            string detail = Bank.Format(def.reward);
            if (rec != null) detail += "   //   accepted " + new DateTime(rec.accepted).ToString("dd MMM HH:mm");
            var t = Mgr.LiveTarget(def);
            if (st == ContractState.Active && t != null && t.IsAlive && CyberpunkCity.CityPlayerController.Active != null)
                detail += "   //   " + Mathf.RoundToInt(Vector3.Distance(t.transform.position, CyberpunkCity.CityPlayerController.Active.transform.position)) + " m away";
            bool proofs = BountyManager.AwaitingTurnIn(def);
            if ((st == ContractState.Active || st == ContractState.TargetDown) && BountyManager.BodySecured(def)) detail += "   //   you have the body - turn in at a police station";
            else if ((st == ContractState.Active || st == ContractState.TargetDown) && BountyManager.ProofCount(def) > 0) detail += "   //   proof in inventory - turn in at a police station";
            else if (st == ContractState.TargetDown && proofs) detail += "   //   body waiting to be picked up";
            detail += "   //   " + def.ZoneName.ToUpperInvariant();
            var dt = DeviceUI.Text(rt, detail, DeviceFonts.BodyBold, 17, HSCTheme.Text, TextAnchor.UpperLeft);
            dt.rectTransform.FillParent(150f, 104f, 0f, 0f);

            var buttons = DeviceUI.Rect(rt, "Buttons").Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-26f, 0f), new Vector2(560f, 46f));
            var h = DeviceUI.HStack(buttons, 12f, null, TextAnchor.MiddleRight);
            h.childForceExpandWidth = false;
            void Btn(string label, ButtonLook look, float w, Action a)
            {
                var b = DeviceUI.Button(buttons, DeviceUI.Track(label), look, a, DeviceFonts.Display, 11);
                b.Layout(-1f, w);
            }
            if (st == ContractState.Active || st == ContractState.TargetDown)
            {
                bool tracking = Mgr.Tracked == def;
                Btn(tracking ? "TRACKING" : "TRACK", tracking ? HSCTheme.Primary : HSCTheme.Ghost, 140f, () => Mgr.Tracked = tracking ? null : def);
                if (proofs) Btn("ROUTE TO POLICE", HSCTheme.Solid(HSCTheme.Green), 220f, () => RouteToStation(null));
                Btn("ABANDON", HSCTheme.Ghost, 130f, () => { Mgr.Abandon(def); Toast("Contract abandoned.", HSCTheme.Dim); });
            }
            else
            {
                if (BountyManager.CanAccept(def) && BountyManager.LevelLocked(def))
                    Btn("LOCKED  //  LV " + def.RecommendedLevel, HSCTheme.Ghost, 200f, () => Toast(BountyManager.LevelLockReason(def), HSCTheme.RedText));
                else if (BountyManager.CanAccept(def))
                    Btn("TAKE AGAIN", HSCTheme.Danger, 170f, () =>
                    {
                        if (Mgr.Accept(def, out var m)) Toast(m, HSCTheme.Cyan);
                        else Toast(m, HSCTheme.RedText);
                    });
                Btn("CASE FILE", HSCTheme.Ghost, 150f, () => OpenCase(def));
            }
        }
    }
}
