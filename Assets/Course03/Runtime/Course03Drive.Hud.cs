using UnityEngine;
using KartUnity.Game;
using Ui = KartUnity.Game.GameUi;

namespace KartUnity.Courses
{
    // Cozy Pastel Watercolor Storybook Race HUD for Course03Drive:
    //  - Screen-Edge Anime/Storybook Radial Speed Lines during Boost / Drift-Boost / Slipstream / Rocket (accessibility-aware).
    //  - Top-Left: Warm Cream-and-Cocoa Speedometer with course crest, bold Jua km/h readout, pastel nitro bar, and parchment minimap.
    //  - Top-Center: Hand-Painted Watercolor Dual Item Slots (Nano Banana slot_frame + 7 watercolor item icons),
    //                decelerating vertical 3-icon roulette reel, lock-in starburst + name ribbon, TripleDash 3-pip bar, Shield/Rocket timer.
    //  - 3D Diegetic Floating Item Emblem popping right above the kart's head when an item locks in!
    //  - Center-Top: Hand-Painted Cloud 3-Bulb Countdown Signal (countdown_cloud) + Start-Dash cue + Milestone Lap/Final-Lap banner.
    //  - Wrong-Way Warning Cloud ("← 반대 방향! 돌아가세요") when driving backward.
    //  - Bottom-Right (full) / Top-Right (split): Storybook Hero Placement Badge with 1st-place Golden Crown + Lap pill.
    //  - Bottom-Center: Segmented 3-Tier Pastel Drift Charge Gauge.
    public partial class Course03Drive
    {
        bool manualHelp;
        Texture2D courseBadge;
        float displayedSpeed, speedLineAlpha;
        int prevDriftHudTier;
        float driftTierFlashTime = -99f;
        int lastSignalCount = 99;
        float signalPopTime = -99f;

        static readonly Color Foam = new Color(.35f, .76f, .92f);
        static readonly Color Silk = new Color(.94f, .52f, .74f);
        static readonly Color BoostInk = new Color(.84f, .44f, .10f);
        const TextAnchor Middle = TextAnchor.MiddleCenter, Right = TextAnchor.MiddleRight;

        protected void OnGUI()
        {
            if (!showHud || !course) return;
            bool open = !compactHud && showHelp && (manualHelp || !LapStarted);
            if (!compactHud && Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.F1)
            {
                showHelp = open = !open;
                manualHelp = true;
            }
            Rect view = chaseCamera ? chaseCamera.pixelRect : new Rect(0, 0, Screen.width, Screen.height);
            if (view.width < 1 || view.height < 1) return;
            float scale = compactHud ? Mathf.Min(view.width / 770f, view.height / 415f) : Mathf.Min(view.width / 1280f, view.height / 720f);
            scale = Mathf.Clamp(scale, Mathf.Min(view.width / 842f, .79f), 2.7f);
            float w = view.width / scale, h = view.height / scale;

            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            displayedSpeed = Mathf.Lerp(displayedSpeed, Mathf.Abs(Speed), 1f - Mathf.Exp(-14f * udt));
            float targetLines = (Rocket ? 0.92f : Boosting ? 0.68f : Drafting ? 0.40f : 0f) * (GameSession.ReduceFlash ? 0.25f : 1f);
            speedLineAlpha = Mathf.Lerp(speedLineAlpha, targetLines, 1f - Mathf.Exp(-10f * udt));

            if (racePosition > 0 && racePosition != prevHudRank)
            {
                if (prevHudRank > 0) rankPopTime = Time.unscaledTime;
                prevHudRank = racePosition;
            }
            if (CompletedLaps > prevHudLap && CompletedLaps < raceLaps)
            {
                prevHudLap = CompletedLaps;
                bool finalLap = raceLaps > 1 && CompletedLaps == raceLaps - 1;
                TriggerLapBanner(finalLap ? "FINAL LAP!" : $"LAP {CompletedLaps + 1} / {raceLaps}", finalLap ? Ui.Coral : Ui.Sun);
            }
            int dtier = DriftTier;
            if (Drifting && dtier > prevDriftHudTier) driftTierFlashTime = Time.unscaledTime;
            prevDriftHudTier = Drifting ? dtier : 0;

            var matrix = GUI.matrix;
            var colour = GUI.color;
            int depth = GUI.depth;
            GUI.depth = 2;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            GUI.BeginGroup(new Rect(view.x / scale, (Screen.height - view.yMax) / scale, w, h));
            try
            {
                GUI.color = Color.white;

                // 1. Screen-Edge Storybook Radial Speed Lines (center stays 100% clear!)
                if (speedLineAlpha > 0.02f && !frozen)
                {
                    float pulse = 0.88f + 0.12f * Mathf.Sin(Time.unscaledTime * 28f);
                    float expand = 1f + 0.04f * Mathf.Sin(Time.unscaledTime * 34f);
                    var slRect = ScaledRect(new Rect(0, 0, w, h), expand);
                    Color tint = Rocket ? Ui.Berry : Drafting ? Ui.SkyTop : Ui.Sun;
                    GUI.color = Ui.WithAlpha(Color.Lerp(Ui.Cream, tint, 0.35f), speedLineAlpha * pulse);
                    GUI.DrawTexture(slRect, Ui.SpeedLines, ScaleMode.StretchToFill, true);
                    GUI.color = Color.white;
                }

                // 2. Hit flash tint (softened by ReduceFlash accessibility)
                if (Time.time < hitUntil)
                {
                    float a = (GameSession.ReduceFlash ? .10f : .26f) * (hitUntil - Time.time) / .35f;
                    Ui.Fill(new Rect(0, 0, w, h), new Color(hitColor.r, hitColor.g, hitColor.b, a));
                }

                // 3. Split-screen player indicator ribbon
                if (!string.IsNullOrEmpty(slotLabel))
                {
                    var tag = KartRoster.SlotColors[(slot - 1 + 4) % 4];
                    Ui.Fill(new Rect(0, 0, w, 4), tag);
                    Ui.HudBox(new Rect(w - 96, h - 42, 80, 30), 15, tag);
                    Ui.Text(new Rect(w - 96, h - 42, 80, 30), slotLabel, 15, Ui.Ink, true, Middle);
                }

                // 4. Diegetic 3D Floating Item Emblem above Kart Head on Lock-In
                DrawDiegeticItemPop(w, h);

                // 5. HUD Clusters
                DrawInstruments(w, h, open);
                DrawItemSlots(w, h);
                DrawRankAndLap(w, h, open);
                DrawCountdownSignal(w, h);
                DrawFeedback(w, h);
                DrawAssistance(w, h, open);
            }
            finally
            {
                GUI.EndGroup();
                GUI.matrix = matrix;
                GUI.color = colour;
                GUI.depth = depth;
            }
        }

        // ------------------------------------------------------------------ Diegetic 3D Floating Item Lock-In Emblem Above Kart
        void DrawDiegeticItemPop(float w, float h)
        {
            if (diegeticItem == Course03Item.None || !chaseCamera) return;
            float age = Time.unscaledTime - diegeticLockTime;
            if (age < 0f || age > 1.25f) return;

            Vector3 headWorld = transform.position + Vector3.up * 2.15f;
            Vector3 vp = chaseCamera.WorldToViewportPoint(headWorld);
            if (vp.z <= 0.1f) return;

            float sx = vp.x * w;
            float sy = (1f - vp.y) * h;
            float enter = age < 0.24f ? UiEase.OutBack(age / 0.24f) : 1f;
            float fade = age > 0.85f ? Mathf.Clamp01((1.25f - age) / 0.40f) : 1f;
            float rise = age * 28f;
            float sz = (compactHud ? 46f : 62f) * enter;

            var popR = new Rect(sx - sz * 0.5f, sy - sz * 0.5f - rise, sz, sz);
            Color col = ItemColors[Mathf.Clamp((int)diegeticItem, 0, ItemColors.Length - 1)];

            GUI.color = new Color(1f, 1f, 1f, fade);
            // Soft warm halo behind floating item
            GUI.color = Ui.WithAlpha(col, 0.52f * fade);
            GUI.DrawTexture(new Rect(popR.x - 14f, popR.y - 14f, popR.width + 28f, popR.height + 28f), Ui.RadialGlow);
            GUI.color = new Color(1f, 1f, 1f, fade);

            Ui.Fill(popR, Ui.WithAlpha(Ui.Cream, 0.94f * fade), sz * 0.5f);
            Ui.Outline(popR, Ui.WithAlpha(Ui.Cocoa, fade), 2.2f, sz * 0.5f);
            var tex = Course03ItemIcons.Get(diegeticItem);
            if (tex) GUI.DrawTexture(new Rect(popR.x + sz * 0.12f, popR.y + sz * 0.12f, sz * 0.76f, sz * 0.76f), tex, ScaleMode.ScaleToFit, true);

            // Floating mini item name tag underneath the icon
            var tagR = new Rect(sx - 54f, popR.yMax + 2f, 108f, 20f);
            Ui.OutlinedText(tagR, ItemNames[(int)diegeticItem] + "!", compactHud ? 12 : 14, Ui.Sun, Ui.WithAlpha(Ui.Cocoa, fade), Middle, 1.8f);
            GUI.color = Color.white;
        }

        // ------------------------------------------------------------------ Top-Left: Warm Cream Speedometer & Parchment Minimap
        void DrawInstruments(float w, float h, bool open)
        {
            const float x = 16, y = 16;
            bool narrow = compactHud || w < 1040;
            float width = narrow ? 222 : 262;
            float height = narrow ? 84 : 110;
            var accent = Rocket ? Ui.Berry : Gliding ? Silk : Submerged ? Foam : Boosting ? Ui.SunDeep : Ui.Mint;

            Ui.HudBox(new Rect(x, y, width, height), 20, accent);
            if (!courseBadge) courseBadge = Resources.Load<Texture2D>("Symbols/" + course.CourseId);
            if (courseBadge)
            {
                var crR = new Rect(x + 10, y + 10, 34, 34);
                Ui.Fill(crR, Ui.Card, 10f);
                GUI.DrawTexture(new Rect(crR.x + 2, crR.y + 2, 30, 30), courseBadge, ScaleMode.ScaleToFit);
                Ui.Outline(crR, Ui.WithAlpha(Ui.Cocoa, .55f), 1.4f, 10f);
            }

            int kmh = Mathf.RoundToInt(displayedSpeed * 3.6f);
            Ui.Text(new Rect(x + (narrow ? 48 : 52), y + 5, 90, 36), kmh.ToString(), narrow ? 25 : 30, Boosting ? BoostInk : Ui.Ink, true);
            Ui.Text(new Rect(x + (narrow ? 96 : 108), y + 14, 48, 22), "km/h", 12, Ui.Muted, true);
            Ui.Text(new Rect(x + width - 92, y + 10, 78, 26), Timer.ToString("0.00") + "초", narrow ? 12 : 14, Ui.Ink, true, Right);

            // Glossy pastel speed / boost bar
            float speedNorm = Mathf.Clamp01(displayedSpeed / Mathf.Max(22f, topSpeed + 8f));
            var speedBar = new Rect(x + 12, y + (narrow ? 47 : 50), width - 24, 9);
            Ui.Bar(speedBar, speedNorm, accent);

            string status = StatusLine();
            if (!narrow)
            {
                string gate = LapStarted ? $"체크포인트  {NextCheckpoint - 1} / {CheckpointCount - 1}" : "출발선을 지나세요";
                Ui.BodyText(new Rect(x + 13, y + 63, width - 104, 18), gate, 12, Ui.Muted, true);
                if (CompletedLaps > 0) Ui.Text(new Rect(x + width - 108, y + 63, 95, 18), $"지난 {LastLap:0.00}초", 12, BoostInk, true, Right);
            }
            if (string.IsNullOrEmpty(status))
                status = narrow ? $"체크포인트  {NextCheckpoint - 1} / {CheckpointCount - 1}" : CourseCatalog.Find(course.CourseId)?.name;
            Ui.Text(new Rect(x + 13, y + height - 28, width - 26, 22), status ?? "", narrow ? 13 : 14, Ui.Ink, true);

            // Slipstream bar under speedometer card
            if (slipCharge > .02f || Drafting)
            {
                var slipBg = new Rect(x, y + height + 6, width, 12);
                Ui.Bar(slipBg, Mathf.Clamp01(slipCharge / SlipNeed), Ui.SkyTop);
            }

            float map = compactHud ? Mathf.Clamp(h * .26f, 92, 130) : Mathf.Clamp(h * .235f, 118, 184);
            if (!open || h > map + height + 295)
                Course03Minimap.Draw(new Rect(x, compactHud ? h - map - 48 : y + height + 22, map, map), course, this, items ? items.BalloonPositions : null);
        }

        // ------------------------------------------------------------------ Top-Center: Hand-Painted Watercolor Dual Item Slots
        void DrawItemSlots(float w, float h)
        {
            bool narrow = compactHud || w < 1040;
            float s1 = narrow ? 72f : 96f;
            float s2 = narrow ? 48f : 64f;
            float gap = narrow ? 10f : 14f;
            float totalW = s1 + gap + s2;
            float startX = w * 0.5f - totalW * 0.5f;
            float topY = 12f;

            float now = Time.unscaledTime;
            float pickAge1 = now - slot1PickupTime;
            float lockAge1 = now - slot1LockTime;
            float promAge = now - slotPromoteTime;

            float scale1 = 1f;
            if (pickAge1 >= 0f && pickAge1 < 0.24f) scale1 = Mathf.Lerp(0.82f, 1f, UiEase.OutBack(pickAge1 / 0.24f));
            if (lockAge1 >= 0f && lockAge1 < 0.36f) scale1 = Mathf.Lerp(1.26f, 1f, UiEase.OutBack(lockAge1 / 0.36f));
            if (promAge >= 0f && promAge < 0.26f) scale1 = Mathf.Lerp(0.76f, 1f, UiEase.OutBack(promAge / 0.26f));

            float slideOffsetX = (promAge >= 0f && promAge < 0.24f) ? (1f - UiEase.OutCubic(promAge / 0.24f)) * (s1 * 0.5f + gap + s2 * 0.5f) : 0f;
            var mainRect = ScaledRect(new Rect(startX + slideOffsetX, topY, s1, s1), scale1);

            bool hasActive = CurrentItem != Course03Item.None && !Rolling;
            Color mainAccent = Rolling ? Ui.Sun
                             : hasActive ? ItemColors[Mathf.Clamp((int)CurrentItem, 0, ItemColors.Length - 1)]
                             : ShieldTime > 0f ? Ui.SkyTop
                             : Rocket ? Ui.Berry
                             : Ui.Cocoa;

            // Joyful pastel aura behind active / spinning / newly locked Slot 1
            if (hasActive || Rolling || (lockAge1 >= 0f && lockAge1 < 0.60f))
            {
                float pulse = Rolling ? 0.55f + 0.35f * Mathf.Sin(now * 16f) : 0.42f + 0.16f * Mathf.Sin(now * 4.5f);
                if (lockAge1 >= 0f && lockAge1 < 0.60f) pulse = Mathf.Max(pulse, 0.95f * (1f - lockAge1 / 0.60f));
                float pad = s1 * 0.32f;
                GUI.color = Ui.WithAlpha(mainAccent, pulse);
                GUI.DrawTexture(new Rect(mainRect.x - pad, mainRect.y - pad, mainRect.width + pad * 2f, mainRect.height + pad * 2f), Ui.RadialGlow);
                GUI.color = Color.white;
            }

            // Soft cream-glass cushion interior behind the Nano Banana hollow watercolor frame
            var innerBg = new Rect(mainRect.x + s1 * 0.08f, mainRect.y + s1 * 0.08f, mainRect.width * 0.84f, mainRect.height * 0.84f);
            Ui.Fill(new Rect(mainRect.x + 2f, mainRect.y + 5f, mainRect.width - 4f, mainRect.height - 4f), new Color(Ui.Cocoa.r, Ui.Cocoa.g, Ui.Cocoa.b, .24f), 22f);
            Ui.Fill(innerBg, hasActive || Rolling ? new Color(1f, .988f, .945f, .96f) : new Color(1f, .976f, .925f, .86f), 18f);

            // Inner item roulette reel or watercolor item icon
            DrawSlotContents(mainRect, CurrentItem, Rolling, rollRemaining, 1);

            // Overlay the Hand-Painted Nano Banana Watercolor Butter-Gold Frame!
            if (Ui.SlotFrame)
                GUI.DrawTexture(mainRect, Ui.SlotFrame, ScaleMode.StretchToFill, true);
            else
                Ui.Outline(mainRect, Ui.Cocoa, 3f, 22f);

            // Lock-in flash & celebratory pastel star ring around Slot 1
            if (lockAge1 >= 0f && lockAge1 < 0.48f)
            {
                float u = lockAge1 / 0.48f;
                if (!GameSession.ReduceFlash)
                    Ui.Fill(innerBg, new Color(1f, 1f, 1f, 0.68f * (1f - u) * (1f - u)), 18f);
                DrawHudSparkRing(mainRect.center, s1 * (0.48f + 0.40f * UiEase.OutCubic(u)), slot1LockColor, 1f - u, 8);
            }

            // Puffy Key prompt badge ([E] / ★) at top-left of Slot 1 when ready
            if (hasActive && !narrow)
            {
                var keyR = new Rect(mainRect.x - 6f, mainRect.y - 4f, 26f, 24f);
                Ui.Fill(keyR, Ui.Sun, 9f);
                Ui.Outline(keyR, Ui.Cocoa, 1.8f, 9f);
                Ui.Text(keyR, PhoneDriving ? "★" : "E", 13, Ui.Ink, true, Middle);
            }

            // TripleDash 3-pip glowing star candies OR Active Shield/Rocket duration bar
            if (hasActive && CurrentItem == Course03Item.TripleDash)
            {
                float pipW = 14f, pipGap = 5f, rowW = 3 * pipW + 2 * pipGap;
                float px0 = mainRect.center.x - rowW * 0.5f, py = mainRect.yMax - 15f;
                for (int p = 0; p < 3; p++)
                {
                    bool lit = p < dashCharges;
                    Ui.Fill(new Rect(px0 + p * (pipW + pipGap), py, pipW, 10f), lit ? Ui.Sun : Ui.Card, 5f);
                    Ui.Outline(new Rect(px0 + p * (pipW + pipGap), py, pipW, 10f), Ui.Cocoa, 1.4f, 5f);
                }
            }
            else if (ShieldTime > 0f || Rocket)
            {
                float frac = Rocket ? Mathf.Clamp01(rocketRemaining / 4f) : Mathf.Clamp01(shieldRemaining / 8f);
                Color barCol = Rocket ? Ui.Berry : Ui.SkyTop;
                Ui.Bar(new Rect(mainRect.x + 12f, mainRect.yMax - 12f, mainRect.width - 24f, 8f), frac, barCol);
            }

            // Warm Cream-and-Cocoa Caption Pill underneath Slot 1
            string cap = Rolling ? "룰렛 중…"
                       : hasActive ? (CurrentItem == Course03Item.TripleDash ? $"트리플 대시 ×{dashCharges}" : ItemNames[(int)CurrentItem])
                       : ShieldTime > 0f ? $"버블 {ShieldTime:0.0}초"
                       : Rocket ? $"로켓 {rocketRemaining:0.0}초"
                       : "아이템";
            var capR = new Rect(mainRect.center.x - 60f, mainRect.yMax + 3f, 120f, 24f);
            Ui.Chip(capR, cap, hasActive || Rolling ? Ui.SunSoft : Ui.HudGlass, Ui.Ink, narrow ? 11 : 12);

            // --- Reserve Slot (Slot 2) docked neatly to the right ---
            float pickAge2 = now - slot2PickupTime;
            float lockAge2 = now - slot2LockTime;
            float scale2 = 1f;
            if (pickAge2 >= 0f && pickAge2 < 0.24f) scale2 = Mathf.Lerp(0.80f, 1f, UiEase.OutBack(pickAge2 / 0.24f));
            if (lockAge2 >= 0f && lockAge2 < 0.34f) scale2 = Mathf.Lerp(1.22f, 1f, UiEase.OutBack(lockAge2 / 0.34f));

            var resRect = ScaledRect(new Rect(startX + s1 + gap, topY + (s1 - s2) * 0.5f, s2, s2), scale2);
            bool hasRes = ReserveItem != Course03Item.None && !ReserveRolling;

            // Link chevron between Reserve Slot 2 -> Primary Slot 1
            Ui.OutlinedText(new Rect(startX + s1 - 2f, topY + s1 * 0.5f - 11f, gap + 4f, 22f), "‹", 18, hasRes || ReserveRolling ? Ui.Sun : Ui.Cream, Ui.Cocoa, Middle, 1.5f);

            var resInner = new Rect(resRect.x + s2 * 0.08f, resRect.y + s2 * 0.08f, resRect.width * 0.84f, resRect.height * 0.84f);
            Ui.Fill(new Rect(resRect.x + 2f, resRect.y + 4f, resRect.width - 4f, resRect.height - 4f), new Color(Ui.Cocoa.r, Ui.Cocoa.g, Ui.Cocoa.b, .20f), 16f);
            Ui.Fill(resInner, hasRes || ReserveRolling ? new Color(1f, .988f, .945f, .94f) : new Color(1f, .976f, .925f, .76f), 13f);
            DrawSlotContents(resRect, ReserveItem, ReserveRolling, reserveRollRemaining, 2);

            if (Ui.SlotFrame)
            {
                GUI.color = hasRes || ReserveRolling ? Color.white : new Color(1f, 1f, 1f, 0.84f);
                GUI.DrawTexture(resRect, Ui.SlotFrame, ScaleMode.StretchToFill, true);
                GUI.color = Color.white;
            }
            else Ui.Outline(resRect, Ui.Cocoa, 2.2f, 15f);

            if (lockAge2 >= 0f && lockAge2 < 0.42f)
            {
                float u = lockAge2 / 0.42f;
                if (!GameSession.ReduceFlash)
                    Ui.Fill(resInner, new Color(1f, 1f, 1f, 0.58f * (1f - u) * (1f - u)), 13f);
                DrawHudSparkRing(resRect.center, s2 * (0.50f + 0.36f * UiEase.OutCubic(u)), slot2LockColor, 1f - u, 6);
            }

            var resCap = new Rect(resRect.center.x - 36f, resRect.yMax + 3f, 72f, 20f);
            Ui.Chip(resCap, ReserveRolling ? "…" : hasRes ? ItemNames[(int)ReserveItem] : "예비", hasRes ? Ui.MintSoft : Ui.HudGlass, Ui.Ink, 10);
        }

        // Renders decelerating vertical roulette reel or crisp watercolor item icon cleanly clipped inside the frame opening.
        static void DrawSlotContents(Rect r, Course03Item held, bool rolling, float remaining, int seed)
        {
            float pad = r.width * 0.16f;
            var inner = new Rect(r.x + pad, r.y + pad, r.width - pad * 2f, r.height - pad * 2f);
            if (rolling)
            {
                float progress = 1f - Mathf.Clamp01(remaining / RollDuration);
                float spins = 13.5f * (1f - Mathf.Pow(1f - progress, 2.35f)) + seed * 2.3f;
                int baseIdx = Mathf.FloorToInt(spins);
                float frac = spins - baseIdx;
                int count = ItemNames.Length - 1;

                GUI.BeginGroup(inner);
                float cellH = inner.height;
                for (int offset = -1; offset <= 1; offset++)
                {
                    int itemId = 1 + ((baseIdx + offset) % count + count) % count;
                    float y = (offset - frac) * cellH;
                    var tex = Course03ItemIcons.Get((Course03Item)itemId);
                    if (tex) GUI.DrawTexture(new Rect(0, y, inner.width, cellH), tex, ScaleMode.ScaleToFit);
                }
                GUI.EndGroup();
                return;
            }

            var icon = Course03ItemIcons.Get(held);
            if (icon)
            {
                if (held == Course03Item.None) GUI.color = new Color(1f, 1f, 1f, 0.55f);
                GUI.DrawTexture(inner, icon, ScaleMode.ScaleToFit);
                GUI.color = Color.white;
            }
        }

        static void DrawHudSparkRing(Vector2 center, float radius, Color color, float alpha, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float a = i * (Mathf.PI * 2f / count) + alpha * 1.4f;
                Vector2 p = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                float sz = Mathf.Lerp(7f, 15f, alpha);
                Ui.OutlinedText(new Rect(p.x - sz, p.y - sz, sz * 2f, sz * 2f), "★", Mathf.RoundToInt(sz * 1.3f),
                    Ui.WithAlpha(color, alpha), Ui.WithAlpha(Ui.Cocoa, alpha * 0.85f), Middle, 1.3f);
            }
        }

        static Rect ScaledRect(Rect r, float s)
        {
            float nw = r.width * s, nh = r.height * s;
            return new Rect(r.center.x - nw * 0.5f, r.center.y - nh * 0.5f, nw, nh);
        }

        // ------------------------------------------------------------------ Hero Placement Badge (with 1st-Place Crown!) & Lap Counter
        void DrawRankAndLap(float w, float h, bool open)
        {
            bool count = !string.IsNullOrEmpty(raceBanner) && raceClock < 1f;
            if (count) return;
            bool hasRank = racePosition > 0 && raceTotal > 0;
            bool hasBanner = !string.IsNullOrEmpty(raceBanner);
            if (!hasRank && !hasBanner) return;

            bool narrow = compactHud || w < 1040;
            int lapNow = Mathf.Min(raceLaps, CompletedLaps + 1);
            bool finalLap = raceLaps > 1 && lapNow == raceLaps && CompletedLaps < raceLaps;
            Color medalCol = racePosition == 1 ? Ui.Gold : racePosition == 2 ? Ui.Silver : racePosition == 3 ? Ui.Bronze : Ui.Lavender;

            float rankAge = Time.unscaledTime - rankPopTime;
            float rankScale = (rankAge >= 0f && rankAge < 0.34f) ? Mathf.Lerp(1.30f, 1f, UiEase.OutBack(rankAge / 0.34f)) : 1f;

            if (narrow)
            {
                var pr = ScaledRect(new Rect(w - 178, 16, 162, 56), rankScale);
                Ui.HudBox(pr, 18, medalCol);
                if (hasRank)
                {
                    var dR = new Rect(pr.x + 8, pr.y + 8, 46, 40);
                    Ui.Fill(dR, medalCol, 14f);
                    Ui.Outline(dR, Ui.Cocoa, 1.8f, 14f);
                    Ui.Text(dR, $"{racePosition}위", 19, Ui.Ink, true, Middle);
                    if (racePosition == 1 && Ui.CrownGold)
                        GUI.DrawTexture(new Rect(dR.center.x - 14, pr.y - 14, 28, 24), Ui.CrownGold, ScaleMode.ScaleToFit, true);
                    Ui.Text(new Rect(pr.x + 60, pr.y + 6, 94, 20), finalLap ? "FINAL!" : "LAP", 11, finalLap ? Ui.Coral : Ui.Muted, true, Middle);
                    Ui.Text(new Rect(pr.x + 60, pr.y + 24, 94, 26), $"{lapNow} / {raceLaps}", 18, Ui.Ink, true, Middle);
                }
                else Ui.Text(pr, raceBanner, 14, Ui.Ink, true, Middle);
                return;
            }

            // Full-screen Hero Storybook Placement & Lap cluster at bottom-right
            float bottomY = open ? h - 324f : h - 112f;
            var card = ScaledRect(new Rect(w - 236f, bottomY, 220f, 96f), rankScale);
            Ui.HudBox(card, 24, medalCol);

            if (hasRank)
            {
                var badge = new Rect(card.x + 12f, card.y + 13f, 70f, 70f);
                Ui.Fill(badge, medalCol, 35f);
                Ui.Fill(new Rect(badge.x + 10f, badge.y + 6f, badge.width - 20f, 14f), new Color(1f, 1f, 1f, .42f), 7f);
                Ui.Outline(badge, Ui.Cocoa, 2.5f, 35f);
                Ui.OutlinedText(new Rect(badge.x, badge.y - 1f, badge.width, badge.height), racePosition.ToString(), 40, Ui.Cream, Ui.Cocoa, Middle, 2.4f);

                // Nano Banana Golden Crown perched cheerfully above the 1st-place disc!
                if (racePosition == 1 && Ui.CrownGold)
                {
                    float bob = Mathf.Sin(Time.unscaledTime * 4.5f) * 2.5f;
                    GUI.DrawTexture(new Rect(badge.center.x - 22f, badge.y - 26f + bob, 44f, 36f), Ui.CrownGold, ScaleMode.ScaleToFit, true);
                }

                Ui.Text(new Rect(card.x + 90f, card.y + 12f, 118f, 26), CompletedLaps >= raceLaps ? "★ 완주!" : $"{racePosition}위 / {raceTotal}대", 16, Ui.Ink, true);
            }
            else
            {
                Ui.Text(new Rect(card.x + 14f, card.y + 12f, card.width - 28f, 26), raceBanner, 15, Ui.Ink, true);
            }

            float lapPulse = finalLap ? 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 8f) : 0f;
            var lapPill = new Rect(card.x + (hasRank ? 88f : 14f), card.y + 44f, hasRank ? 118f : card.width - 28f, 38f);
            Ui.Fill(lapPill, finalLap ? Color.Lerp(Ui.Coral, Ui.Sun, lapPulse) : Ui.Card, 13f);
            Ui.Outline(lapPill, Ui.Cocoa, 1.6f, 13f);
            Ui.Text(new Rect(lapPill.x + 8f, lapPill.y, 46f, lapPill.height), finalLap ? "FINAL" : "LAP", 12, finalLap ? Ui.Ink : Ui.Muted, true);
            Ui.Text(new Rect(lapPill.x + 48f, lapPill.y, lapPill.width - 56f, lapPill.height), $"{lapNow} / {raceLaps}", 20, Ui.Ink, true, Right);
        }

        // ------------------------------------------------------------------ Hand-Painted Cloud 3-Light Countdown Signal
        void DrawCountdownSignal(float w, float h)
        {
            if (string.IsNullOrEmpty(raceBanner) || raceClock >= 1f) { lastSignalCount = 99; return; }
            float cx = w * 0.5f;
            float y = Mathf.Max(246f, h * 0.345f);

            int stage = raceClock < -3f ? 0 : raceClock < -2f ? 1 : raceClock < -1f ? 2 : raceClock < 0f ? 3 : 4;
            if (stage != lastSignalCount) { lastSignalCount = stage; signalPopTime = Time.unscaledTime; }

            float popAge = Time.unscaledTime - signalPopTime;
            float popScale = popAge < 0.28f ? Mathf.Lerp(1.32f, 1f, UiEase.OutBack(popAge / 0.28f)) : 1f;
            float fadeOut = raceClock > 0.65f ? Mathf.Clamp01((1f - raceClock) / 0.35f) : 1f;
            float bob = Mathf.Sin(Time.unscaledTime * 3.2f) * 3.5f;

            GUI.color = new Color(1f, 1f, 1f, fadeOut);

            // Nano Banana Fluffy Storybook Cumulus Cloud cradling 3 glossy rounded traffic bulbs — cleanly below Dual Item Slots!
            var cloudR = new Rect(cx - 138f, y - 92f + bob, 276f, 144f);
            if (Ui.CountdownCloud)
                GUI.DrawTexture(cloudR, Ui.CountdownCloud, ScaleMode.ScaleToFit, true);
            else
                Ui.HudBox(new Rect(cx - 110f, y - 54f + bob, 220f, 52f), 26f, stage == 4 ? Ui.Mint : Ui.Sun);

            float bulbY = cloudR.y + cloudR.height * 0.44f;
            for (int l = 0; l < 3; l++)
            {
                bool lit = stage == 4 || (stage >= 1 && l < stage);
                Color lampCol = stage == 4 ? Ui.Mint : l == 2 ? Ui.Sun : Ui.Coral;
                var lr = new Rect(cx - 86f + l * 70f, bulbY, 32f, 32f);
                Ui.Fill(lr, lit ? lampCol : Ui.Card, 16f);
                if (lit)
                {
                    GUI.color = Ui.WithAlpha(lampCol, 0.55f * fadeOut);
                    GUI.DrawTexture(new Rect(lr.x - 12f, lr.y - 12f, lr.width + 24f, lr.height + 24f), Ui.RadialGlow);
                    GUI.color = new Color(1f, 1f, 1f, fadeOut);
                    Ui.Fill(new Rect(lr.x + 7f, lr.y + 5f, 10f, 6f), new Color(1f, 1f, 1f, 0.68f), 3f);
                }
                Ui.Outline(lr, Ui.Cocoa, 2.2f, 16f);
            }

            // Bouncing Storybook Outlined Countdown Numeral / GO!!
            var numR = ScaledRect(new Rect(cx - 104f, y + 46f, 208f, 72f), popScale);
            Color numFill = stage == 4 ? Ui.Mint : stage == 3 ? Ui.Sun : Ui.Cream;
            Ui.OutlinedText(numR, stage == 4 ? "GO!!" : raceBanner, stage == 4 ? 58 : 52, numFill, Ui.Cocoa, Middle, 3.8f);

            if (stage == 4 && popAge < 0.7f)
                DrawHudSparkRing(numR.center, 58f + 56f * UiEase.OutCubic(popAge / 0.7f), Ui.Sun, 1f - popAge / 0.7f, 10);

            if (stage >= 1 && stage <= 3 && !compactHud)
            {
                bool window = raceClock >= -StartWindow;
                var tipR = new Rect(cx - 166f, y + 122f, 332f, 30f);
                Ui.Chip(tipR, window ? "★ 지금 가속!  스타트 대시!" : "1 직후에 가속하면 스타트 대시!", window ? Ui.Sun : Ui.HudGlass, Ui.Ink, 13);
            }
            GUI.color = Color.white;
        }

        // ------------------------------------------------------------------ Mid-Screen Feedback, Wrong-Way Warning, Lap Banner & Drift Bar
        void DrawFeedback(float w, float h)
        {
            float cx = w * 0.5f;
            bool narrow = w < 1040 || compactHud;

            // Wrong-Way Warning Cloud!
            if (WrongWay)
            {
                float bounce = Mathf.Sin(Time.unscaledTime * 11f) * 5f;
                var wr = new Rect(cx - 156f, (narrow ? 120f : 148f) + bounce, 312f, 48f);
                Ui.HudBox(wr, 24f, Ui.Coral);
                Ui.Fill(new Rect(wr.x + 3, wr.y + 3, wr.width - 6, wr.height - 6), Ui.WithAlpha(Ui.Coral, 0.25f), 21f);
                Ui.OutlinedText(wr, "←  반대 방향! 돌아가세요", narrow ? 17 : 20, Ui.Cream, Ui.Cocoa, Middle, 2.2f);
            }

            // Milestone Lap / Final Lap Banner
            float lapAge = Time.unscaledTime - lapBannerTime;
            if (!string.IsNullOrEmpty(lapBannerText) && lapAge >= 0f && lapAge < 1.85f)
            {
                float enter = lapAge < 0.34f ? UiEase.OutBack(lapAge / 0.34f) : 1f;
                float exit = lapAge > 1.50f ? 1f - UiEase.OutCubic((lapAge - 1.50f) / 0.35f) : 1f;
                if (!GameSession.ReduceFlash && lapAge < 0.14f)
                    Ui.Fill(new Rect(0, 0, w, h), Ui.WithAlpha(lapBannerColor, 0.18f * (1f - lapAge / 0.14f)));

                float bw = narrow ? 268f : 360f, bh = narrow ? 56f : 72f;
                var br = ScaledRect(new Rect(cx - bw * 0.5f, h * 0.28f, bw, bh), enter * Mathf.Lerp(0.85f, 1f, exit));
                GUI.color = new Color(1f, 1f, 1f, exit);
                Ui.HudBox(br, 28f, lapBannerColor);
                Ui.OutlinedText(br, lapBannerText, narrow ? 28 : 40, lapBannerColor, Ui.Cocoa, Middle, 2.8f);
                if (lapAge < 0.7f) DrawHudSparkRing(br.center, bw * (0.35f + 0.25f * (lapAge / 0.7f)), lapBannerColor, 1f - lapAge / 0.7f, 8);
                GUI.color = Color.white;
            }

            string tip = Spinning || Stalled || Slowed ? null : CourseHint();
            if (tip != null)
            {
                var tint = Submerged ? Foam : Gliding ? Silk : Ui.Sun;
                float width = narrow ? 274 : 344;
                float y = narrow ? 116 : 142;
                var bounds = new Rect(cx - width * .5f, y, width, 36);
                Ui.HudBox(bounds, 18, tint);
                Ui.Text(bounds, tip, narrow ? 14 : 15, Ui.Ink, true, Middle);
                if (course.Tour.number == 2)
                {
                    float t = Mathf.Clamp01(currentMetres / CourseChallenges.CurrentGoal);
                    Ui.Fill(new Rect(bounds.x + 16, bounds.yMax - 6, (width - 32) * t, 4), Foam, 2);
                }
            }

            if (flashText != null && Time.time < flashUntil && (raceClock >= 1 || LapStarted || !frozen))
            {
                float left = (flashUntil - Time.time) / Mathf.Max(.01f, flashLength);
                float pop = 1f + .14f * Mathf.Clamp01((left - .84f) / .16f);
                int font = Mathf.RoundToInt((narrow ? 19 : 24) * pop);
                float width = Mathf.Min(w - 28, Mathf.Max(176, flashText.Length * font * .95f + 56));
                float fy = (tip == null ? (narrow ? 116 : 142) : (narrow ? 158 : 186)) - 6f * Mathf.Clamp01((left - .84f) / .16f);
                if (raceClock < 1) fy = Mathf.Max(184f, h * .25f) + 160f;
                var area = new Rect(cx - width * .5f, fy, width, narrow ? 40 : 46);
                GUI.color = new Color(1, 1, 1, Mathf.Clamp01(left * 3f));
                Ui.HudBox(area, 22, flashColor);
                Ui.OutlinedText(area, flashText, font, Color.Lerp(flashColor, Ui.Cream, .22f), Ui.Cocoa, Middle, 2.0f);
                GUI.color = Color.white;
            }

            // Segmented 3-Tier Pastel Drift Charge Gauge at bottom-center
            if (Drifting)
            {
                int tier = DriftTier;
                float bw = narrow ? 208f : 254f;
                var bg = new Rect(cx - bw * 0.5f, h - 52f, bw, 22f);
                float tierFlash = Mathf.Clamp01(1f - (Time.unscaledTime - driftTierFlashTime) / 0.28f);
                Color barCol = TierColor[Mathf.Max(1, tier)];
                Ui.HudBox(bg, 11f, tier > 0 ? barCol : Ui.Cocoa);
                float charge = Mathf.Clamp01(driftCharge / 2.6f);
                Ui.Fill(new Rect(bg.x + 4f, bg.y + 4f, (bg.width - 8f) * charge, 14f), Color.Lerp(barCol, Color.white, tierFlash * 0.45f), 7f);
                Ui.Fill(new Rect(bg.x + 4f + (bg.width - 8f) * (0.8f / 2.6f), bg.y + 3f, 2f, 16f), Ui.Cocoa, 1f);
                Ui.Fill(new Rect(bg.x + 4f + (bg.width - 8f) * (1.6f / 2.6f), bg.y + 3f, 2f, 16f), Ui.Cocoa, 1f);
                string tierLabel = tier >= 3 ? "★★★ ULTRA" : tier == 2 ? "★★ SUPER" : tier == 1 ? "★ MINI" : "DRIFT";
                Ui.OutlinedText(new Rect(cx - 90f, bg.y - 24f, 180f, 22f), tierLabel, 14, tier > 0 ? barCol : Ui.Cream, Ui.Cocoa, Middle, 1.8f);
            }
        }

        // ------------------------------------------------------------------ Bottom Controls Help & Phone QR (Warm Cream Cards!)
        void DrawAssistance(float w, float h, bool open)
        {
            const string help = "W / S   가속 / 브레이크\nA / D   조향\nSpace, Shift   드리프트 · 공중 액션\nE, Ctrl   아이템 (최대 2슬롯)\nC, Q   뒤 보기\nEsc   일시정지       F1   조작법 접기\n패드  A 가속 · B 브레이크 · RB 드리프트\n        LB 아이템 · Y 뒤 보기";
            if (compactHud)
            {
                string text = PhoneDriving ? $"휴대폰  P{slot}" : keys == KeyScheme.ArrowKeys ? "방향키 · 오른쪽 Shift" : keys == KeyScheme.LeftKeys ? "WASD · Space" : $"P{slot} 휴대폰 연결 대기";
                Ui.HudBox(new Rect(16, h - 40, 178, 28), 14);
                Ui.Text(new Rect(16, h - 40, 178, 28), text, 12, Ui.Ink, true, Middle);
                return;
            }
            if (open)
            {
                Ui.HudBox(new Rect(w - 322, h - 224, 306, 208), 20);
                Ui.BodyText(new Rect(w - 306, h - 214, 282, 196), help, 13, Ui.Ink, true, TextAnchor.UpperLeft);
                if (phone && phone.Running && !PhoneDriving && phone.Qr)
                {
                    Ui.HudBox(new Rect(16, h - 284, 248, 224), 20);
                    Ui.Fill(new Rect(64, h - 274, 152, 152), Color.white, 14f);
                    Ui.Outline(new Rect(64, h - 274, 152, 152), Ui.Cocoa, 1.8f, 14f);
                    GUI.DrawTexture(new Rect(68, h - 270, 144, 144), phone.Qr);
                    Ui.BodyText(new Rect(24, h - 120, 232, 56), "같은 Wi-Fi 휴대폰으로 QR 연결\n" + phone.Address, 12, Ui.Ink, true, Middle);
                }
            }
            string status = phone && phone.Error != null ? "휴대폰 연결 불가" : PhoneDriving ? $"휴대폰 P{slot} 연결됨" : "휴대폰 연결";
            string hint = open ? "F1   접기" : "F1   조작법 · " + status;
            if (Ui.Button(new Rect(16, h - 48, open ? 114 : 234, 34), hint, Ui.HudGlass, Ui.Ink, 13, true, 17))
            {
                showHelp = !open;
                manualHelp = true;
            }
        }

        string StatusLine() =>
            Stalled ? "헛바퀴!" :
            Spinning ? "빙글빙글!" :
            Rocket ? $"로켓 질주  {rocketRemaining:0.0}초" :
            Clouded ? "먹구름 · 감속" :
            Slowed ? "바위 감속" :
            Gliding ? (trick ? "활공 · 착지 가속 준비!" : "활공 중") :
            Submerged ? "잠수 추진기 작동 중" :
            Airborne ? (trick ? "점프 액션!" : "드리프트 키 · 점프 액션") :
            Boosting ? "부스트!" :
            Drifting ? "드리프트  " + new string('★', DriftTier + 1) :
            LookingBack ? "뒤 보는 중" :
            Drafting ? "슬립스트림" : "";
    }
}
