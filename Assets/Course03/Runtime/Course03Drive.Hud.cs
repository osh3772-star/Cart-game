using UnityEngine;
using KartUnity.Game;
using Ui = KartUnity.Game.GameUi;

namespace KartUnity.Courses
{
    // Upgraded Storybook Race HUD for Course03Drive:
    //  - Top-Left: Speedometer card with animated speed/boost bar, course emblem, timer, status, slipstream gauge, minimap.
    //  - Top-Center: Dual Item Slots (Primary + docked Reserve) with decelerating vertical roulette reel, illustrated icons,
    //                OutBack pickup & lock-in pop, starburst lock flash, TripleDash 3-pip indicator, and active Shield/Rocket bar.
    //  - Bottom-Right (full) / Top-Right (compact): Metallic-pastel Placement Badge (1위~4위) with rank-change pop + Lap pill.
    //  - Center-Top: Animated 3-lamp Storybook Countdown Signal Light + Start-Dash cue + Milestone Lap/Final-Lap celebration banner.
    //  - Bottom-Center: Segmented 3-Tier Drift Charge Gauge (Blue / Orange / Pink) with tier-up flash.
    public partial class Course03Drive
    {
        bool manualHelp;
        Texture2D courseBadge;
        float displayedSpeed;
        int prevDriftHudTier;
        float driftTierFlashTime = -99f;
        int lastSignalCount = 99;
        float signalPopTime = -99f;

        static readonly Color PanelLight = new Color(.82f, .92f, 1f);
        static readonly Color Foam = new Color(.48f, .92f, 1f);
        static readonly Color Silk = new Color(1f, .70f, .86f);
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

            // Smooth HUD tracking (unscaled so animations keep crisp feel)
            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            displayedSpeed = Mathf.Lerp(displayedSpeed, Mathf.Abs(Speed), 1f - Mathf.Exp(-14f * udt));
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
                if (Time.time < hitUntil)
                {
                    float a = (GameSession.ReduceFlash ? .14f : .30f) * (hitUntil - Time.time) / .35f;
                    Ui.Fill(new Rect(0, 0, w, h), new Color(hitColor.r, hitColor.g, hitColor.b, a));
                }
                if (!string.IsNullOrEmpty(slotLabel))
                {
                    var tag = KartRoster.SlotColors[(slot - 1 + 4) % 4];
                    Ui.Fill(new Rect(0, 0, w, 4), tag);
                    Ui.HudBox(new Rect(w - 102, h - 44, 86, 30), 14, tag);
                    Ui.Text(new Rect(w - 102, h - 44, 86, 30), slotLabel, 16, tag, true, Middle);
                }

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

        // ------------------------------------------------------------------ Top-Left: Speedometer & Minimap
        void DrawInstruments(float w, float h, bool open)
        {
            const float x = 16, y = 16;
            bool narrow = compactHud || w < 1040;
            float width = narrow ? 216 : 254;
            float height = narrow ? 82 : 108;
            var accent = Rocket ? RocketColor : Gliding ? Silk : Submerged ? Foam : Boosting ? Ui.Sun : Ui.Mint;

            Ui.HudBox(new Rect(x, y, width, height), 18, Ui.WithAlpha(accent, .45f));
            if (!courseBadge) courseBadge = Resources.Load<Texture2D>("Symbols/" + course.CourseId);
            if (courseBadge) GUI.DrawTexture(new Rect(x + 11, y + 11, 32, 32), courseBadge, ScaleMode.ScaleToFit);

            int kmh = Mathf.RoundToInt(displayedSpeed * 3.6f);
            Ui.Text(new Rect(x + (narrow ? 48 : 52), y + 6, 94, 34), kmh.ToString(), narrow ? 24 : 28, Boosting ? Ui.Sun : Color.white, true);
            Ui.Text(new Rect(x + (narrow ? 94 : 106), y + 14, 48, 22), "km/h", 12, PanelLight, true);
            Ui.Text(new Rect(x + width - 92, y + 10, 78, 26), Timer.ToString("0.00") + "초", narrow ? 12 : 14, accent, true, Right);

            // Animated speed & boost bar inside speedometer card
            float speedNorm = Mathf.Clamp01(displayedSpeed / Mathf.Max(22f, topSpeed + 8f));
            var speedBar = new Rect(x + 12, y + (narrow ? 44 : 47), width - 24, 7);
            Ui.Fill(speedBar, new Color(1f, 1f, 1f, .12f), 3.5f);
            if (speedNorm > 0.01f)
                Ui.Fill(new Rect(speedBar.x, speedBar.y, Mathf.Max(7f, speedBar.width * speedNorm), speedBar.height), accent, 3.5f);

            string status = StatusLine();
            if (!narrow)
            {
                string gate = LapStarted ? $"체크포인트  {NextCheckpoint - 1} / {CheckpointCount - 1}" : "출발선을 지나세요";
                Ui.Text(new Rect(x + 13, y + 58, width - 104, 18), gate, 12, PanelLight, true);
                if (CompletedLaps > 0) Ui.Text(new Rect(x + width - 108, y + 58, 95, 18), $"지난 {LastLap:0.00}초", 12, Ui.Sun, false, Right);
            }
            if (string.IsNullOrEmpty(status))
                status = narrow ? $"체크포인트  {NextCheckpoint - 1} / {CheckpointCount - 1}" : CourseCatalog.Find(course.CourseId)?.name;
            Ui.Text(new Rect(x + 13, y + height - 28, width - 26, 22), status ?? "", narrow ? 13 : 14, accent, true);

            // Slipstream bar under card
            if (slipCharge > .02f || Drafting)
            {
                var slipBg = new Rect(x, y + height + 5, width, 10);
                Ui.HudBox(slipBg, 5, Foam);
                Ui.Fill(new Rect(slipBg.x + 2, slipBg.y + 2, (slipBg.width - 4) * Mathf.Clamp01(slipCharge / SlipNeed), 6), Foam, 3);
            }

            float map = compactHud ? Mathf.Clamp(h * .26f, 92, 130) : Mathf.Clamp(h * .235f, 118, 184);
            if (!open || h > map + height + 295)
                Course03Minimap.Draw(new Rect(x, compactHud ? h - map - 48 : y + height + 20, map, map), course, this, items ? items.BalloonPositions : null);
        }

        // ------------------------------------------------------------------ Top-Center: Dual Item Slots + Roulette Reel
        void DrawItemSlots(float w, float h)
        {
            bool narrow = compactHud || w < 1040;
            float s1 = narrow ? 66f : 86f;
            float s2 = narrow ? 44f : 56f;
            float gap = narrow ? 8f : 12f;
            float totalW = s1 + gap + s2;
            float startX = w * 0.5f - totalW * 0.5f;
            float topY = 14f;

            // --- Primary Slot (Slot 1) ---
            float now = Time.unscaledTime;
            float pickAge1 = now - slot1PickupTime;
            float lockAge1 = now - slot1LockTime;
            float promAge = now - slotPromoteTime;

            float scale1 = 1f;
            if (pickAge1 >= 0f && pickAge1 < 0.24f) scale1 = Mathf.Lerp(0.84f, 1f, UiEase.OutBack(pickAge1 / 0.24f));
            if (lockAge1 >= 0f && lockAge1 < 0.34f) scale1 = Mathf.Lerp(1.24f, 1f, UiEase.OutBack(lockAge1 / 0.34f));
            if (promAge >= 0f && promAge < 0.26f) scale1 = Mathf.Lerp(0.76f, 1f, UiEase.OutBack(promAge / 0.26f));

            float slideOffsetX = (promAge >= 0f && promAge < 0.24f) ? (1f - UiEase.OutCubic(promAge / 0.24f)) * (s1 * 0.5f + gap + s2 * 0.5f) : 0f;
            var mainRect = ScaledRect(new Rect(startX + slideOffsetX, topY, s1, s1), scale1);

            bool hasActive = CurrentItem != Course03Item.None && !Rolling;
            Color mainAccent = Rolling ? Ui.Sun
                             : hasActive ? ItemColors[Mathf.Clamp((int)CurrentItem, 0, ItemColors.Length - 1)]
                             : ShieldTime > 0f ? ItemColors[(int)Course03Item.Bubble]
                             : Rocket ? RocketColor
                             : Ui.HudRim;

            // Radial glow behind active or newly locked slot
            if (hasActive || Rolling || (lockAge1 >= 0f && lockAge1 < 0.55f))
            {
                float pulse = Rolling ? 0.5f + 0.35f * Mathf.Sin(now * 16f) : 0.38f + 0.14f * Mathf.Sin(now * 4.5f);
                if (lockAge1 >= 0f && lockAge1 < 0.55f) pulse = Mathf.Max(pulse, 0.9f * (1f - lockAge1 / 0.55f));
                float pad = s1 * 0.30f;
                GUI.color = Ui.WithAlpha(mainAccent, pulse);
                GUI.DrawTexture(new Rect(mainRect.x - pad, mainRect.y - pad, mainRect.width + pad * 2f, mainRect.height + pad * 2f), Ui.RadialGlow);
                GUI.color = Color.white;
            }

            // Slot 1 frame
            Ui.Fill(new Rect(mainRect.x, mainRect.y + 4f, mainRect.width, mainRect.height), new Color(.03f, .06f, .12f, .35f), 20f);
            Ui.Fill(mainRect, hasActive ? new Color(.14f, .20f, .31f, .92f) : Ui.HudGlass, 20f);
            Ui.Outline(mainRect, hasActive || Rolling ? mainAccent : Ui.HudRim, hasActive || Rolling ? 3f : 1.5f, 20f);

            // Inner item reel / icon
            DrawSlotContents(mainRect, CurrentItem, Rolling, rollRemaining, 1);

            // Lock-in flash & celebratory star sparks around Slot 1
            if (lockAge1 >= 0f && lockAge1 < 0.45f)
            {
                float u = lockAge1 / 0.45f;
                if (!GameSession.ReduceFlash)
                    Ui.Fill(mainRect, new Color(1f, 1f, 1f, 0.65f * (1f - u) * (1f - u)), 20f);
                DrawHudSparkRing(mainRect.center, s1 * (0.48f + 0.38f * UiEase.OutCubic(u)), slot1LockColor, 1f - u, 8);
            }

            // Key prompt pill ([E]) in top-left of Slot 1 when ready
            if (hasActive && !narrow)
            {
                var keyR = new Rect(mainRect.x - 6f, mainRect.y - 5f, 24f, 22f);
                Ui.Fill(keyR, Ui.Cream, 7f);
                Ui.Outline(keyR, Ui.Cocoa, 1.5f, 7f);
                Ui.Text(keyR, PhoneDriving ? "★" : "E", 12, Ui.Ink, true, Middle);
            }

            // TripleDash 3-pip glowing star counter OR Active Shield/Rocket timer bar
            if (hasActive && CurrentItem == Course03Item.TripleDash)
            {
                float pipW = 12f, pipGap = 5f, rowW = 3 * pipW + 2 * pipGap;
                float px0 = mainRect.center.x - rowW * 0.5f, py = mainRect.yMax - 15f;
                for (int p = 0; p < 3; p++)
                {
                    bool lit = p < dashCharges;
                    Ui.Fill(new Rect(px0 + p * (pipW + pipGap), py, pipW, 9f), lit ? Ui.Sun : new Color(1f, 1f, 1f, .22f), 4.5f);
                    if (lit) Ui.Outline(new Rect(px0 + p * (pipW + pipGap), py, pipW, 9f), Ui.Cocoa, 1f, 4.5f);
                }
            }
            else if (ShieldTime > 0f || Rocket)
            {
                float frac = Rocket ? Mathf.Clamp01(rocketRemaining / 4f) : Mathf.Clamp01(shieldRemaining / 8f);
                Color barCol = Rocket ? RocketColor : ItemColors[(int)Course03Item.Bubble];
                var barR = new Rect(mainRect.x + 8f, mainRect.yMax - 11f, mainRect.width - 16f, 6f);
                Ui.Fill(barR, new Color(0f, 0f, 0f, .45f), 3f);
                Ui.Fill(new Rect(barR.x, barR.y, barR.width * frac, barR.height), barCol, 3f);
            }

            // Slot 1 caption pill underneath
            string cap = Rolling ? "뽑는 중…"
                       : hasActive ? (CurrentItem == Course03Item.TripleDash ? $"트리플 대시 ×{dashCharges}" : ItemNames[(int)CurrentItem])
                       : ShieldTime > 0f ? $"버블 {ShieldTime:0.0}초"
                       : Rocket ? $"로켓 {rocketRemaining:0.0}초"
                       : "아이템";
            var capR = new Rect(mainRect.center.x - 56f, mainRect.yMax + 4f, 112f, 22f);
            Ui.Fill(capR, Ui.HudGlass, 11f);
            Ui.Text(capR, cap, narrow ? 11 : 12, hasActive || Rolling ? mainAccent : PanelLight, true, Middle);

            // --- Reserve Slot (Slot 2) docked to the right ---
            float pickAge2 = now - slot2PickupTime;
            float lockAge2 = now - slot2LockTime;
            float scale2 = 1f;
            if (pickAge2 >= 0f && pickAge2 < 0.24f) scale2 = Mathf.Lerp(0.80f, 1f, UiEase.OutBack(pickAge2 / 0.24f));
            if (lockAge2 >= 0f && lockAge2 < 0.34f) scale2 = Mathf.Lerp(1.22f, 1f, UiEase.OutBack(lockAge2 / 0.34f));

            var resRect = ScaledRect(new Rect(startX + s1 + gap, topY + (s1 - s2) * 0.5f, s2, s2), scale2);
            bool hasRes = ReserveItem != Course03Item.None && !ReserveRolling;
            Color resAccent = ReserveRolling ? Ui.Sun
                            : hasRes ? ItemColors[Mathf.Clamp((int)ReserveItem, 0, ItemColors.Length - 1)]
                            : Ui.HudRim;

            // Subtle connector arrow between Slot 2 -> Slot 1
            Ui.Text(new Rect(startX + s1 - 2f, topY + s1 * 0.5f - 10f, gap + 4f, 20f), "‹", 15, hasRes || ReserveRolling ? Ui.Sun : Ui.HudRim, true, Middle);

            Ui.Fill(new Rect(resRect.x, resRect.y + 3f, resRect.width, resRect.height), new Color(.03f, .06f, .12f, .28f), 14f);
            Ui.Fill(resRect, hasRes ? new Color(.14f, .20f, .31f, .88f) : new Color(.10f, .15f, .24f, .64f), 14f);
            Ui.Outline(resRect, hasRes || ReserveRolling ? resAccent : Ui.HudRim, hasRes || ReserveRolling ? 2.5f : 1.2f, 14f);
            DrawSlotContents(resRect, ReserveItem, ReserveRolling, reserveRollRemaining, 2);

            if (lockAge2 >= 0f && lockAge2 < 0.40f)
            {
                float u = lockAge2 / 0.40f;
                if (!GameSession.ReduceFlash)
                    Ui.Fill(resRect, new Color(1f, 1f, 1f, 0.55f * (1f - u) * (1f - u)), 14f);
                DrawHudSparkRing(resRect.center, s2 * (0.50f + 0.35f * UiEase.OutCubic(u)), slot2LockColor, 1f - u, 6);
            }

            var resCap = new Rect(resRect.center.x - 32f, resRect.yMax + 4f, 64f, 18f);
            Ui.Fill(resCap, new Color(.10f, .15f, .24f, .70f), 9f);
            Ui.Text(resCap, ReserveRolling ? "…" : hasRes ? ItemNames[(int)ReserveItem] : "예비", 10, hasRes || ReserveRolling ? resAccent : PanelLight, true, Middle);
        }

        // Renders either the decelerating vertical roulette reel or the crisp held item icon clipped cleanly inside the slot.
        static void DrawSlotContents(Rect r, Course03Item held, bool rolling, float remaining, int seed)
        {
            float pad = r.width * 0.11f;
            var inner = new Rect(r.x + pad, r.y + pad, r.width - pad * 2f, r.height - pad * 2f);
            if (rolling)
            {
                // Decelerating slot-machine reel: fast early, slows down cleanly right before locking
                float progress = 1f - Mathf.Clamp01(remaining / RollDuration);
                float spins = 13.5f * (1f - Mathf.Pow(1f - progress, 2.35f)) + seed * 2.3f;
                int baseIdx = Mathf.FloorToInt(spins);
                float frac = spins - baseIdx;
                int count = ItemNames.Length - 1; // 7 real items (1..7)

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
                if (held == Course03Item.None) GUI.color = new Color(1f, 1f, 1f, 0.45f);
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
                float sz = Mathf.Lerp(5f, 11f, alpha);
                Ui.Text(new Rect(p.x - sz, p.y - sz, sz * 2f, sz * 2f), "★", Mathf.RoundToInt(sz * 1.4f), Ui.WithAlpha(color, alpha), true, Middle);
            }
        }

        static Rect ScaledRect(Rect r, float s)
        {
            float nw = r.width * s, nh = r.height * s;
            return new Rect(r.center.x - nw * 0.5f, r.center.y - nh * 0.5f, nw, nh);
        }

        // ------------------------------------------------------------------ Placement Badge & Lap Counter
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
            Color medalCol = racePosition == 1 ? Ui.Gold : racePosition == 2 ? Ui.Silver : racePosition == 3 ? Ui.Bronze : PanelLight;

            float rankAge = Time.unscaledTime - rankPopTime;
            float rankScale = (rankAge >= 0f && rankAge < 0.32f) ? Mathf.Lerp(1.28f, 1f, UiEase.OutBack(rankAge / 0.32f)) : 1f;

            if (narrow)
            {
                // Compact split-screen pill in top-right of each viewport
                var pr = ScaledRect(new Rect(w - 172, 16, 156, 54), rankScale);
                Ui.HudBox(pr, 16, Ui.WithAlpha(medalCol, 0.55f));
                if (hasRank)
                {
                    Ui.Text(new Rect(pr.x + 12, pr.y + 4, 62, 46), $"{racePosition}위", 24, medalCol, true, Middle);
                    Ui.Text(new Rect(pr.x + 76, pr.y + 6, 70, 20), finalLap ? "FINAL!" : "LAP", 11, finalLap ? Ui.Coral : PanelLight, true, Middle);
                    Ui.Text(new Rect(pr.x + 76, pr.y + 24, 70, 24), $"{lapNow}/{raceLaps}", 17, Color.white, true, Middle);
                }
                else Ui.Text(pr, raceBanner, 14, Color.white, true, Middle);
                return;
            }

            // Full-screen hero Placement & Lap cluster at bottom-right (moves cleanly up if Help panel is open)
            float bottomY = open ? h - 322f : h - 108f;
            var card = ScaledRect(new Rect(w - 228f, bottomY, 212f, 92f), rankScale);
            Ui.HudBox(card, 22, Ui.WithAlpha(medalCol, 0.65f));

            if (hasRank)
            {
                // Metallic-pastel rank disc on left
                var badge = new Rect(card.x + 12f, card.y + 12f, 68f, 68f);
                Ui.Fill(badge, Ui.WithAlpha(medalCol, 0.18f), 34f);
                Ui.Outline(badge, medalCol, 2.5f, 34f);
                Ui.ShadowText(new Rect(badge.x, badge.y - 2f, badge.width, badge.height), racePosition.ToString(), 38, medalCol, true, Middle, 2f);
                Ui.Text(new Rect(card.x + 86f, card.y + 12f, 114f, 24f), CompletedLaps >= raceLaps ? "완주!" : $"{racePosition}위 / {raceTotal}대", 15, medalCol, true);
            }
            else
            {
                Ui.Text(new Rect(card.x + 14f, card.y + 12f, card.width - 28f, 26f), raceBanner, 15, Ui.Sun, true);
            }

            // Lap indicator row
            float lapPulse = finalLap ? 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 8f) : 1f;
            Color lapCol = finalLap ? Color.Lerp(Ui.Coral, Ui.Sun, lapPulse) : Ui.Cream;
            var lapPill = new Rect(card.x + (hasRank ? 86f : 14f), card.y + 42f, hasRank ? 114f : card.width - 28f, 36f);
            Ui.Fill(lapPill, finalLap ? Ui.WithAlpha(Ui.Coral, 0.25f) : new Color(1f, 1f, 1f, 0.08f), 12f);
            Ui.Text(new Rect(lapPill.x + 8f, lapPill.y, 44f, lapPill.height), finalLap ? "FINAL" : "LAP", 12, finalLap ? Ui.Coral : PanelLight, true);
            Ui.Text(new Rect(lapPill.x + 48f, lapPill.y, lapPill.width - 54f, lapPill.height), $"{lapNow} / {raceLaps}", 19, lapCol, true, Right);
        }

        // ------------------------------------------------------------------ Animated 3-Lamp Countdown Signal Light
        void DrawCountdownSignal(float w, float h)
        {
            if (string.IsNullOrEmpty(raceBanner) || raceClock >= 1f) { lastSignalCount = 99; return; }
            float cx = w * 0.5f;
            float y = Mathf.Max(184f, h * 0.27f);

            int stage = raceClock < -3f ? 0 : raceClock < -2f ? 1 : raceClock < -1f ? 2 : raceClock < 0f ? 3 : 4;
            if (stage != lastSignalCount) { lastSignalCount = stage; signalPopTime = Time.unscaledTime; }

            float popAge = Time.unscaledTime - signalPopTime;
            float popScale = popAge < 0.28f ? Mathf.Lerp(1.32f, 1f, UiEase.OutBack(popAge / 0.28f)) : 1f;
            float fadeOut = raceClock > 0.65f ? Mathf.Clamp01((1f - raceClock) / 0.35f) : 1f;

            GUI.color = new Color(1f, 1f, 1f, fadeOut);
            // Signal housing with 3 lamps
            var bar = new Rect(cx - 102f, y - 46f, 204f, 40f);
            Ui.HudBox(bar, 20f, stage == 4 ? Ui.Mint : Ui.Sun);
            for (int l = 0; l < 3; l++)
            {
                bool lit = stage == 4 || (stage >= 1 && l < stage);
                Color lampCol = stage == 4 ? Ui.Mint : l == 2 ? Ui.Sun : Ui.Coral;
                var lr = new Rect(bar.x + 26f + l * 62f, bar.y + 7f, 26f, 26f);
                Ui.Fill(lr, lit ? lampCol : new Color(1f, 1f, 1f, 0.14f), 13f);
                if (lit)
                {
                    GUI.color = Ui.WithAlpha(lampCol, 0.55f * fadeOut);
                    GUI.DrawTexture(new Rect(lr.x - 10f, lr.y - 10f, lr.width + 20f, lr.height + 20f), Ui.RadialGlow);
                    GUI.color = new Color(1f, 1f, 1f, fadeOut);
                    Ui.Fill(new Rect(lr.x + 6f, lr.y + 4f, 9f, 6f), new Color(1f, 1f, 1f, 0.55f), 3f);
                }
            }

            // Big countdown numeral / GO!
            var numR = ScaledRect(new Rect(cx - 90f, y + 2f, 180f, 74f), popScale);
            Color numCol = stage == 4 ? Ui.Mint : stage == 3 ? Ui.Sun : Ui.Cream;
            Ui.HudBox(numR, 26f, numCol);
            Ui.ShadowText(numR, raceBanner, stage == 4 ? 46 : 42, numCol, true, Middle, 3f);

            // Helpful subtle Start-Dash timing tip on first countdown
            if (stage >= 1 && stage <= 3 && !compactHud)
            {
                var tipR = new Rect(cx - 150f, y + 84f, 300f, 26f);
                Ui.Fill(tipR, Ui.HudGlass, 13f);
                bool window = raceClock >= -StartWindow;
                Ui.Text(tipR, window ? "지금 가속!  스타트 대시!" : "1 직후에 가속하면 스타트 대시!", 13, window ? Ui.Sun : PanelLight, true, Middle);
            }
            GUI.color = Color.white;
        }

        // ------------------------------------------------------------------ Mid-Screen Feedback, Milestone Lap Banner & Drift Bar
        void DrawFeedback(float w, float h)
        {
            float cx = w * 0.5f;
            bool narrow = w < 1040 || compactHud;

            // Milestone Lap / Final Lap Banner (craft-game-floors: game-feel milestone moment)
            float lapAge = Time.unscaledTime - lapBannerTime;
            if (!string.IsNullOrEmpty(lapBannerText) && lapAge >= 0f && lapAge < 1.85f)
            {
                float enter = lapAge < 0.34f ? UiEase.OutBack(lapAge / 0.34f) : 1f;
                float exit = lapAge > 1.50f ? 1f - UiEase.OutCubic((lapAge - 1.50f) / 0.35f) : 1f;
                if (!GameSession.ReduceFlash && lapAge < 0.14f)
                    Ui.Fill(new Rect(0, 0, w, h), Ui.WithAlpha(lapBannerColor, 0.24f * (1f - lapAge / 0.14f)));

                float bw = narrow ? 250f : 340f, bh = narrow ? 54f : 68f;
                var br = ScaledRect(new Rect(cx - bw * 0.5f, h * 0.28f, bw, bh), enter * Mathf.Lerp(0.85f, 1f, exit));
                GUI.color = new Color(1f, 1f, 1f, exit);
                Ui.HudBox(br, 24f, lapBannerColor);
                Ui.ShadowText(br, lapBannerText, narrow ? 26 : 36, lapBannerColor, true, Middle, 2.5f);
                if (lapAge < 0.7f) DrawHudSparkRing(br.center, bw * (0.35f + 0.25f * (lapAge / 0.7f)), lapBannerColor, 1f - lapAge / 0.7f, 8);
                GUI.color = Color.white;
            }

            string tip = Spinning || Stalled || Slowed ? null : CourseHint();
            if (tip != null)
            {
                var tint = Submerged ? Foam : Gliding ? Silk : Ui.Sun;
                float width = narrow ? 268 : 332;
                float y = narrow ? 108 : 132;
                var bounds = new Rect(cx - width * .5f, y, width, 36);
                Ui.HudBox(bounds, 18, Ui.WithAlpha(tint, 0.5f));
                Ui.Text(bounds, tip, narrow ? 14 : 16, tint, true, Middle);
                if (course.Tour.number == 2)
                {
                    float t = Mathf.Clamp01(currentMetres / CourseChallenges.CurrentGoal);
                    Ui.Fill(new Rect(bounds.x + 15, bounds.yMax - 4, (width - 30) * t, 4), Foam, 2);
                }
            }

            if (flashText != null && Time.time < flashUntil && (raceClock >= 1 || LapStarted || !frozen))
            {
                float left = (flashUntil - Time.time) / Mathf.Max(.01f, flashLength);
                float pop = 1f + .14f * Mathf.Clamp01((left - .84f) / .16f);
                int font = Mathf.RoundToInt((narrow ? 18 : 23) * pop);
                float width = Mathf.Min(w - 28, Mathf.Max(168, flashText.Length * font * .95f + 54));
                float fy = (tip == null ? (narrow ? 108 : 132) : (narrow ? 150 : 176)) - 6f * Mathf.Clamp01((left - .84f) / .16f);
                if (raceClock < 1) fy = Mathf.Max(184f, h * .27f) + 114f;
                var area = new Rect(cx - width * .5f, fy, width, narrow ? 38 : 44);
                GUI.color = new Color(1, 1, 1, Mathf.Clamp01(left * 3f));
                Ui.HudBox(area, 20, flashColor);
                Ui.ShadowText(area, flashText, font, Color.Lerp(flashColor, Color.white, .25f), true, Middle, 1.5f);
                GUI.color = Color.white;
            }

            // Segmented 3-tier Drift Charge Gauge at bottom-center
            if (Drifting)
            {
                int tier = DriftTier;
                float bw = narrow ? 200f : 244f;
                var bg = new Rect(cx - bw * 0.5f, h - 50f, bw, 20f);
                float tierFlash = Mathf.Clamp01(1f - (Time.unscaledTime - driftTierFlashTime) / 0.28f);
                Color barCol = TierColor[Mathf.Max(1, tier)];
                Ui.HudBox(bg, 10f, tier > 0 ? barCol : Ui.HudRim);
                float charge = Mathf.Clamp01(driftCharge / 2.6f);
                Ui.Fill(new Rect(bg.x + 4f, bg.y + 4f, (bg.width - 8f) * charge, 12f), Color.Lerp(barCol, Color.white, tierFlash * 0.45f), 6f);
                // Tier threshold ticks (0.8s, 1.6s)
                Ui.Fill(new Rect(bg.x + 4f + (bg.width - 8f) * (0.8f / 2.6f), bg.y + 2f, 2f, 16f), Ui.Cream, 1f);
                Ui.Fill(new Rect(bg.x + 4f + (bg.width - 8f) * (1.6f / 2.6f), bg.y + 2f, 2f, 16f), Ui.Cream, 1f);
                string tierLabel = tier >= 3 ? "★★★ ULTRA" : tier == 2 ? "★★ SUPER" : tier == 1 ? "★ MINI" : "DRIFT";
                Ui.ShadowText(new Rect(cx - 80f, bg.y - 22f, 160f, 20f), tierLabel, 13, tier > 0 ? barCol : PanelLight, true, Middle, 1.5f);
            }
        }

        // ------------------------------------------------------------------ Bottom Controls Help & Phone QR
        void DrawAssistance(float w, float h, bool open)
        {
            const string help = "W / S   가속 / 브레이크\nA / D   조향\nSpace, Shift   드리프트 · 공중 액션\nE, Ctrl   아이템 (최대 2슬롯)\nC, Q   뒤 보기\nEsc   일시정지       F1   조작법 접기\n패드  A 가속 · B 브레이크 · RB 드리프트\n        LB 아이템 · Y 뒤 보기";
            if (compactHud)
            {
                string text = PhoneDriving ? $"휴대폰  P{slot}" : keys == KeyScheme.ArrowKeys ? "방향키 · 오른쪽 Shift" : keys == KeyScheme.LeftKeys ? "WASD · Space" : $"P{slot} 휴대폰 연결 대기";
                Ui.HudBox(new Rect(16, h - 38, 174, 26), 13);
                Ui.Text(new Rect(16, h - 38, 174, 26), text, 13, Color.white, true, Middle);
                return;
            }
            if (open)
            {
                Ui.HudBox(new Rect(w - 318, h - 224, 302, 208), 16);
                Ui.Text(new Rect(w - 302, h - 214, 278, 196), help, 14, Ui.Cream);
                if (phone && phone.Running && !PhoneDriving && phone.Qr)
                {
                    Ui.HudBox(new Rect(16, h - 284, 248, 224), 18);
                    Ui.Fill(new Rect(64, h - 274, 152, 152), Ui.Cream, 12f);
                    GUI.DrawTexture(new Rect(68, h - 270, 144, 144), phone.Qr);
                    Ui.Text(new Rect(24, h - 120, 232, 56), "같은 Wi-Fi 휴대폰으로 QR 연결\n" + phone.Address, 12, PanelLight, false, Middle);
                }
            }
            string status = phone && phone.Error != null ? "휴대폰 연결 불가" : PhoneDriving ? $"휴대폰 P{slot} 연결됨" : "휴대폰 연결";
            string hint = open ? "F1   접기" : "F1   조작법 · " + status;
            if (Ui.Button(new Rect(16, h - 48, open ? 110 : 228, 32), hint, Ui.HudGlass, Ui.Cream, 13, true, 16))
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
            Boosting ? "부스트" :
            Drifting ? "드리프트  " + new string('★', DriftTier + 1) :
            LookingBack ? "뒤 보는 중" :
            Drafting ? "슬립스트림" : "";
    }
}
