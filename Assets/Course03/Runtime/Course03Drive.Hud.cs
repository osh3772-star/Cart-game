using UnityEngine;
using KartUnity.Game;
using Ui = KartUnity.Game.GameUi;

namespace KartUnity.Courses
{
    // Studio-Grade Pastel Watercolor Storybook Race HUD:
    //  - Bottom-Left: Hand-Painted Analog Tachometer Dial (speedo_dial.png) with live rotating coral needle & digital km/h.
    //  - Top-Left: Hand-Painted Stitched-Parchment Minimap with pinned Course Crest medallion & live race timer pill.
    //  - Top-Center: Watercolor Dual Item Slots (slot_frame.png) + rotating sunburst + 3-icon decelerating roulette + 3D diegetic lock-in pop above kart.
    //  - Bottom-Right (full) / Top-Right (split): Monumental 8-Pointed Starburst Placement Emblem (rank_emblem.png) with tilted 1st-place Crown + Waving Checkered Flag Lap Pill.
    //  - Center-Top: Ribbon-Suspended Cumulus Cloud 3-Bulb Countdown + Swallowtail Ribbon Lap Banners + Bouncing Coral Wrong-Way Cloud.
    //  - Screen-Edge Radial Speed Lines (ReduceFlash-aware) + Segmented 3-Tier Drift Gauge + Zero In-Race QR Clutter!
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
            bool open = manualHelp && showHelp;
            if (helpKeyOwner && Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.F1)
            {
                ToggleManualHelp();
                open = manualHelp && showHelp;
            }
            Rect view = chaseCamera ? chaseCamera.pixelRect : new Rect(0, 0, Screen.width, Screen.height);
            if (view.width < 1 || view.height < 1) return;
            float scale = compactHud ? Mathf.Min(view.width / 770f, view.height / 415f) : Mathf.Min(view.width / 1280f, view.height / 720f);
            scale = Mathf.Clamp(scale, Mathf.Min(view.width / 842f, .79f), 2.7f);
            float w = view.width / scale, h = view.height / scale;

            float udt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            displayedSpeed = Mathf.Lerp(displayedSpeed, Mathf.Abs(Speed), 1f - Mathf.Exp(-14f * udt));
            float targetLines = (Rocket ? 0.92f : Drafting ? 0.40f : 0f) * (GameSession.ReduceFlash ? 0.25f : 1f);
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
            bool grouped = compactHud;
            if (grouped)
            {
                if (scale >= 1f)
                {
                    GUI.matrix = Matrix4x4.TRS(new Vector3(view.x, Screen.height - view.yMax, 0f), Quaternion.identity, Vector3.one);
                    GUI.BeginGroup(new Rect(0f, 0f, view.width, view.height));
                }
                else
                {
                    GUI.matrix = Matrix4x4.TRS(new Vector3(view.x, Screen.height - view.yMax, 0f), Quaternion.identity, new Vector3(scale, scale, 1f));
                    GUI.BeginGroup(new Rect(0f, 0f, w, h));
                }
            }
            GUI.matrix = Matrix4x4.TRS(new Vector3(view.x, Screen.height - view.yMax, 0f), Quaternion.identity, new Vector3(scale, scale, 1f));
            try
            {
                GUI.color = Color.white;

                // 1. Screen-Edge Storybook Radial Speed Lines
                if (speedLineAlpha > 0.02f && !frozen)
                {
                    float pulse = 0.88f + 0.12f * Mathf.Sin(Time.unscaledTime * 28f);
                    float expand = 1f + 0.04f * Mathf.Sin(Time.unscaledTime * 34f);
                    var slRect = ScaledRect(new Rect(0, 0, w, h), expand);
                    Color tint = Rocket ? Ui.Berry : Ui.SkyTop;
                    GUI.color = Ui.WithAlpha(Color.Lerp(Ui.Cream, tint, 0.35f), speedLineAlpha * pulse);
                    GUI.DrawTexture(slRect, Ui.SpeedLines, ScaleMode.StretchToFill, true);
                    GUI.color = Color.white;
                }

                // 2. Soft hit tint
                if (Time.time < hitUntil)
                {
                    float a = (GameSession.ReduceFlash ? .10f : .26f) * (hitUntil - Time.time) / .35f;
                    Ui.Fill(new Rect(0, 0, w, h), new Color(hitColor.r, hitColor.g, hitColor.b, a));
                }

                // 3. Split-screen player tag
                if (!string.IsNullOrEmpty(slotLabel))
                {
                    var tag = KartRoster.SlotColors[(slot - 1 + 4) % 4];
                    Ui.Fill(new Rect(0, 0, w, 4), tag);
                    Ui.Chip(new Rect(w - 86, h - 38, 72, 26), slotLabel, tag, Ui.Ink, 13);
                }

                // 4. 3D Diegetic Floating Item Emblem above Kart Head
                DrawDiegeticItemPop(w, h);

                // 5. Studio Tactile HUD Instruments
                DrawTopLeftMapAndTimer(w, h);
                DrawAnalogSpeedometer(w, h, open);
                if (!timeTrial) DrawItemSlots(w, h);
                if (lesson < 0) DrawRankAndLap(w, h, open);
                DrawCountdownSignal(w, h);
                DrawFeedback(w, h);
                DrawAssistance(w, h, open);
            }
            finally
            {
                if (grouped) GUI.EndGroup();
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

            Vector3 vp = chaseCamera.WorldToViewportPoint(transform.position + Vector3.up * 2.15f);
            if (vp.z <= 0.1f) return;

            float sx = vp.x * w, sy = (1f - vp.y) * h;
            float enter = age < 0.24f ? UiEase.OutBack(age / 0.24f) : 1f;
            float fade = age > 0.85f ? Mathf.Clamp01((1.25f - age) / 0.40f) : 1f;
            float rise = age * 30f;
            float sz = (compactHud ? 48f : 66f) * enter;

            var popR = new Rect(sx - sz * 0.5f, sy - sz * 0.5f - rise, sz, sz);
            Color col = ItemColors[Mathf.Clamp((int)diegeticItem, 0, ItemColors.Length - 1)];

            GUI.color = Ui.WithAlpha(col, 0.58f * fade);
            GUI.DrawTexture(new Rect(popR.x - 16f, popR.y - 16f, popR.width + 32f, popR.height + 32f), Ui.RadialGlow);
            GUI.color = new Color(1f, 1f, 1f, fade);

            Ui.Fill(new Rect(popR.x + sz * 0.08f, popR.y + sz * 0.08f, sz * 0.84f, sz * 0.84f), Ui.WithAlpha(Ui.Cream, 0.94f * fade), sz * 0.35f);
            var tex = Course03ItemIcons.Get(diegeticItem,driverIndex);
            if (tex) GUI.DrawTexture(new Rect(popR.x + sz * 0.15f, popR.y + sz * 0.15f, sz * 0.70f, sz * 0.70f), tex, ScaleMode.ScaleToFit, true);
            if (Ui.SlotFrame) GUI.DrawTexture(popR, Ui.SlotFrame, ScaleMode.StretchToFill, true);

            Ui.OutlinedText(new Rect(sx - 56f, popR.yMax + 2f, 112f, 20f), ItemTitle(diegeticItem) + "!", compactHud ? 12 : 15, Ui.Sun, Ui.WithAlpha(Ui.Cocoa, fade), Middle, 1.8f);
            GUI.color = Color.white;
        }

        // ------------------------------------------------------------------ Top-Left: Unified-Column Timer Pill + Character-Pin Parchment Minimap
        void DrawTopLeftMapAndTimer(float w, float h)
        {
            const float x = 16, y = 14;
            bool narrow = compactHud || w < 1040;
            if (!courseBadge) courseBadge = Resources.Load<Texture2D>("Symbols/" + course.CourseId);

            // Unified vertical column: Timer Pill & Minimap share exact clean left/right visual alignment!
            float map = compactHud ? Mathf.Clamp(h * .33f, 104, 128) : Mathf.Clamp(h * .24f, 156, 180);
            float pillW = narrow ? Mathf.Max(map, 174f) : map;
            float pillH = narrow ? 36f : 42f;
            var timerPill = new Rect(x, y, pillW, pillH);
            Ui.HudBox(timerPill, pillH * 0.5f);
            if (courseBadge)
            {
                // Rounded-square cream sticker medallion cleanly tucked inside the rounded left pill endcap (zero poking square corners!)
                float bSz = narrow ? 24f : 28f;
                var bR = new Rect(timerPill.x + 11f, timerPill.center.y - bSz * 0.5f, bSz, bSz);
                Ui.Fill(bR, Ui.Cream, 7f);
                GUI.DrawTexture(new Rect(bR.x + 2f, bR.y + 2f, bSz - 4f, bSz - 4f), courseBadge, ScaleMode.ScaleToFit, true);
                Ui.Outline(bR, Ui.Cocoa, 1.4f, 7f);
            }
            string time = timeTrial && lesson < 0 ? Ui.Time(raceClock) : Timer.ToString("0.00") + GameLoc.T("초", "秒");
            Ui.Text(new Rect(timerPill.x + (narrow ? 40f : 45f), timerPill.y, 70f, pillH), time, narrow ? 13 : 15, Ui.Ink, true);
            string gateTxt = LapStarted ? $"CP {NextCheckpoint - 1}/{CheckpointCount - 1}" : "READY";
            Ui.BodyText(new Rect(timerPill.xMax - 68f, timerPill.y, 56f, pillH), gateTxt, 12, Ui.Muted, true, Right);

            // Stitched Parchment Minimap directly aligned underneath
            Course03Minimap.Draw(new Rect(x, y + pillH + 8, map, map), course, this, items ? items.BalloonPositions : null);
        }

        // ------------------------------------------------------------------ Bottom-Left: Watchmaker Analog Storybook Speedometer Dial!
        void DrawAnalogSpeedometer(float w, float h, bool open)
        {
            bool narrow = compactHud || w < 1040;
            float dialSz = narrow ? 96f : 148f;
            float dx = 16f;
            float dy = h - dialSz - (compactHud ? 34f : 14f);
            var dialR = new Rect(dx, dy, dialSz, dialSz);

            // Soft aura behind the speedometer while rocketing or drafting.
            if (Rocket || Drafting)
            {
                float p = 0.55f + 0.35f * Mathf.Sin(Time.unscaledTime * 14f);
                Color glow = Rocket ? Ui.Berry : Ui.SkyTop;
                GUI.color = Ui.WithAlpha(glow, p);
                GUI.DrawTexture(new Rect(dialR.x - 18f, dialR.y - 18f, dialR.width + 36f, dialR.height + 36f), Ui.RadialGlow);
                GUI.color = Color.white;
            }

            // Grounded pillow shadow + Nano Banana Hand-Painted Analog Gauge (`speedo_dial.png`)
            Ui.Fill(new Rect(dialR.x + 3f, dialR.y + 6f, dialR.width - 4f, dialR.height - 4f), new Color(Ui.Cocoa.r, Ui.Cocoa.g, Ui.Cocoa.b, .26f), dialSz * 0.5f);
            if (Ui.SpeedoDial) GUI.DrawTexture(dialR, Ui.SpeedoDial, ScaleMode.ScaleToFit, true);
            else { Ui.Fill(dialR, Ui.Cream, dialSz * 0.5f); Ui.Outline(dialR, Ui.Cocoa, 3f, dialSz * 0.5f); }

            // Physics-smoothed Watchmaker Needle (-122 deg at 0 km/h -> +122 deg at top/boost speed!)
            float norm = Mathf.Clamp01(displayedSpeed / Mathf.Max(24f, topSpeed + 9f));
            float jitter = Boosting ? Mathf.Sin(Time.unscaledTime * 45f) * 3.0f : 0f;
            float angle = Mathf.Lerp(-122f, 122f, norm) + jitter;
            Vector2 pivot = new Vector2(dialR.center.x, dialR.center.y + dialSz * 0.02f);
            Ui.DrawSpeedoNeedle(pivot, dialSz * 0.33f, angle);

            // Crisp Cream Odometer Readout Capsule tucked cleanly in the lower arc (perfect for 1..3 digits!)
            int kmh = Mathf.RoundToInt(displayedSpeed * 3.6f);
            var odoR = new Rect(dialR.center.x - dialSz * 0.25f, dialR.y + dialSz * 0.56f, dialSz * 0.50f, dialSz * 0.21f);
            Ui.Fill(odoR, Ui.Cream, odoR.height * 0.5f);
            Ui.Outline(odoR, Ui.Cocoa, narrow ? 1.4f : 1.7f, odoR.height * 0.5f);
            Ui.Text(new Rect(odoR.x, odoR.y - 1f, odoR.width, odoR.height), kmh.ToString(), narrow ? 16 : 23, Ui.Ink, true, Middle);
            Ui.Text(new Rect(dialR.x, odoR.yMax + 1f, dialSz, 14f), "km/h", narrow ? 9 : 11, Ui.Muted, true, Middle);

            // Status / Active Shield-Rocket / Slipstream badges docked cleanly beside the dial
            float sideX = dialR.xMax + 10f;
            string status = StatusLine();
            if (!string.IsNullOrEmpty(status))
            {
                var accent = Rocket ? Ui.Berry : Gliding ? Silk : Submerged ? Foam : Ui.MintSoft;
                var pill = new Rect(sideX, dialR.yMax - (narrow ? 34f : 78f), narrow ? 116f : 148f, narrow ? 26f : 32f);
                Ui.Chip(pill, status, accent, Ui.Ink, narrow ? 11 : 13);
            }
            if (ShieldTime > 0f || Rocket)
            {
                var activeIcon = Course03ItemIcons.Get(Rocket ? Course03Item.Rocket : Course03Item.Bubble);
                float remain = Rocket ? rocketRemaining : ShieldTime;
                float frac = Rocket ? Mathf.Clamp01(rocketRemaining / 4f) : Mathf.Clamp01(shieldRemaining / 8f);
                var ar = new Rect(sideX, dialR.yMax - (narrow ? 64f : 116f), narrow ? 116f : 148f, 30f);
                Ui.HudBox(ar, 15f, Rocket ? Ui.Berry : Ui.SkyTop);
                if (activeIcon) GUI.DrawTexture(new Rect(ar.x + 6f, ar.y + 3f, 24f, 24f), activeIcon, ScaleMode.ScaleToFit, true);
                Ui.Bar(new Rect(ar.x + 34f, ar.center.y - 5f, ar.width - 46f, 10f), frac, Rocket ? Ui.Berry : Ui.SkyTop);
            }
            if (slipCharge > .02f || Drafting)
            {
                Ui.Bar(new Rect(sideX, dialR.yMax - 38f, narrow ? 116f : 148f, 11f), Mathf.Clamp01(slipCharge / SlipNeed), Ui.SkyTop);
            }
        }

        // ------------------------------------------------------------------ Top-Center: Hand-Painted Watercolor Dual Item Slots
        void DrawItemSlots(float w, float h)
        {
            bool narrow = compactHud || w < 1040;
            float s1 = narrow ? 68f : 90f;
            float s2 = narrow ? 46f : 60f;
            float gap = narrow ? 9f : 12f;
            float totalW = s1 + gap + s2;
            float startX = w * 0.5f - totalW * 0.5f;
            float topY = 12f;

            float now = Time.unscaledTime;
            float pickAge1 = now - slot1PickupTime, lockAge1 = now - slot1LockTime, promAge = now - slotPromoteTime;

            float scale1 = 1f;
            if (pickAge1 >= 0f && pickAge1 < 0.24f) scale1 = Mathf.Lerp(0.82f, 1f, UiEase.OutBack(pickAge1 / 0.24f));
            if (lockAge1 >= 0f && lockAge1 < 0.36f) scale1 = Mathf.Lerp(1.26f, 1f, UiEase.OutBack(lockAge1 / 0.36f));
            if (promAge >= 0f && promAge < 0.26f) scale1 = Mathf.Lerp(0.76f, 1f, UiEase.OutBack(promAge / 0.26f));

            float slideOffsetX = (promAge >= 0f && promAge < 0.24f) ? (1f - UiEase.OutCubic(promAge / 0.24f)) * (s1 * 0.5f + gap + s2 * 0.5f) : 0f;
            var mainRect = ScaledRect(new Rect(startX + slideOffsetX, topY, s1, s1), scale1);

            bool hasActive = CurrentItem != Course03Item.None && !Rolling;
            bool slot1Live = hasActive || Rolling || ShieldTime > 0f || Rocket;
            Color mainAccent = Rolling ? Ui.Sun
                             : hasActive ? ItemColors[Mathf.Clamp((int)CurrentItem, 0, ItemColors.Length - 1)]
                             : ShieldTime > 0f ? Ui.SkyTop : Rocket ? Ui.Berry : Ui.Cocoa;

            // Arcade sightline rule: idle empty slot recedes gently (0.78 alpha) so horizon stays wide open; pops 100% opaque with sunburst when holding/rolling!
            float mainAlpha = slot1Live ? 1f : 0.78f;

            if (hasActive || Rolling || (lockAge1 >= 0f && lockAge1 < 0.65f))
            {
                float alpha = Rolling ? 0.85f : 0.65f;
                Ui.DrawRotatingSunburst(mainRect.center, s1 * 0.86f, Ui.WithAlpha(mainAccent, alpha), Rolling ? 55f : 16f);
            }

            var innerBg = new Rect(mainRect.x + s1 * 0.08f, mainRect.y + s1 * 0.08f, mainRect.width * 0.84f, mainRect.height * 0.84f);
            Ui.Fill(new Rect(mainRect.x + 2f, mainRect.y + 5f, mainRect.width - 4f, mainRect.height - 4f), new Color(Ui.Cocoa.r, Ui.Cocoa.g, Ui.Cocoa.b, .24f * mainAlpha), 20f);
            Ui.Fill(innerBg, slot1Live ? new Color(1f, .988f, .945f, .96f) : new Color(1f, .976f, .925f, .70f), 16f);

            DrawSlotContents(mainRect, CurrentItem, Rolling, rollRemaining, 1);

            if (Ui.SlotFrame)
            {
                GUI.color = new Color(1f, 1f, 1f, mainAlpha);
                GUI.DrawTexture(mainRect, Ui.SlotFrame, ScaleMode.StretchToFill, true);
                GUI.color = Color.white;
            }
            else Ui.Outline(mainRect, Ui.WithAlpha(Ui.Cocoa, mainAlpha), 3f, 20f);

            if (lockAge1 >= 0f && lockAge1 < 0.48f)
            {
                float u = lockAge1 / 0.48f;
                if (!GameSession.ReduceFlash) Ui.Fill(innerBg, new Color(1f, 1f, 1f, 0.68f * (1f - u) * (1f - u)), 16f);
                DrawHudSparkRing(mainRect.center, s1 * (0.48f + 0.42f * UiEase.OutCubic(u)), slot1LockColor, 1f - u, 8);
            }

            if (hasActive && !narrow)
            {
                var keyR = new Rect(mainRect.x - 6f, mainRect.y - 4f, 26f, 24f);
                Ui.Fill(keyR, Ui.Sun, 9f);
                Ui.Outline(keyR, Ui.Cocoa, 1.8f, 9f);
                Ui.Text(keyR, PhoneDriving ? "★" : "E", 13, Ui.Ink, true, Middle);
            }

            if (hasActive && CurrentItem == Course03Item.TripleDash)
            {
                float pipW = 13f, pipGap = 4f, rowW = 3 * pipW + 2 * pipGap;
                float px0 = mainRect.center.x - rowW * 0.5f, py = mainRect.yMax - 14f;
                for (int p = 0; p < 3; p++)
                {
                    bool lit = p < dashCharges;
                    Ui.Fill(new Rect(px0 + p * (pipW + pipGap), py, pipW, 9f), lit ? Ui.Sun : Ui.Card, 4.5f);
                    Ui.Outline(new Rect(px0 + p * (pipW + pipGap), py, pipW, 9f), Ui.Cocoa, 1.4f, 4.5f);
                }
            }
            else if (ShieldTime > 0f || Rocket)
            {
                float frac = Rocket ? Mathf.Clamp01(rocketRemaining / 4f) : Mathf.Clamp01(shieldRemaining / 8f);
                Ui.Bar(new Rect(mainRect.x + 12f, mainRect.yMax - 12f, mainRect.width - 24f, 8f), frac, Rocket ? Ui.Berry : Ui.SkyTop);
            }

            // Show crisp item caption ONLY when active / rolling (eliminates empty white pill clutter over the track horizon!)
            if (slot1Live)
            {
                string cap = Rolling ? GameLoc.T("룰렛 중…", "ルーレット中…")
                           : hasActive ? (CurrentItem == Course03Item.TripleDash ? GameLoc.T($"트리플 대시 ×{dashCharges}", $"トリプルダッシュ ×{dashCharges}") : ItemTitle(CurrentItem))
                           : ShieldTime > 0f ? GameLoc.T($"버블 {ShieldTime:0.0}초", $"バブル {ShieldTime:0.0}秒")
                           : GameLoc.T($"로켓 {rocketRemaining:0.0}초", $"ロケット {rocketRemaining:0.0}秒");
                if (hasActive && CurrentItem == Course03Item.Sasumata) cap += LookingBack ? "  ▼" : "  ▲";
                Ui.Chip(new Rect(mainRect.center.x - 56f, mainRect.yMax + 3f, 112f, 24f), cap, Ui.SunSoft, Ui.Ink, narrow ? 11 : 12);
            }

            // Reserve Slot (Slot 2)
            float pickAge2 = now - slot2PickupTime, lockAge2 = now - slot2LockTime;
            float scale2 = 1f;
            if (pickAge2 >= 0f && pickAge2 < 0.24f) scale2 = Mathf.Lerp(0.80f, 1f, UiEase.OutBack(pickAge2 / 0.24f));
            if (lockAge2 >= 0f && lockAge2 < 0.34f) scale2 = Mathf.Lerp(1.22f, 1f, UiEase.OutBack(lockAge2 / 0.34f));

            var resRect = ScaledRect(new Rect(startX + s1 + gap, topY + (s1 - s2) * 0.5f, s2, s2), scale2);
            bool hasRes = ReserveItem != Course03Item.None && !ReserveRolling;
            bool slot2Live = hasRes || ReserveRolling;
            float resAlpha = slot2Live ? 1f : 0.72f;

            Ui.OutlinedText(new Rect(startX + s1 - 2f, topY + s1 * 0.5f - 11f, gap + 4f, 22f), "‹", 18,
                slot2Live ? Ui.Sun : Ui.WithAlpha(Ui.Cream, 0.75f), Ui.WithAlpha(Ui.Cocoa, resAlpha), Middle, 1.5f);

            var resInner = new Rect(resRect.x + s2 * 0.08f, resRect.y + s2 * 0.08f, resRect.width * 0.84f, resRect.height * 0.84f);
            Ui.Fill(new Rect(resRect.x + 2f, resRect.y + 4f, resRect.width - 4f, resRect.height - 4f), new Color(Ui.Cocoa.r, Ui.Cocoa.g, Ui.Cocoa.b, .18f * resAlpha), 14f);
            Ui.Fill(resInner, slot2Live ? new Color(1f, .988f, .945f, .94f) : new Color(1f, .976f, .925f, .64f), 12f);
            DrawSlotContents(resRect, ReserveItem, ReserveRolling, reserveRollRemaining, 2);

            if (Ui.SlotFrame)
            {
                GUI.color = new Color(1f, 1f, 1f, resAlpha);
                GUI.DrawTexture(resRect, Ui.SlotFrame, ScaleMode.StretchToFill, true);
                GUI.color = Color.white;
            }
            if (lockAge2 >= 0f && lockAge2 < 0.42f)
            {
                float u = lockAge2 / 0.42f;
                if (!GameSession.ReduceFlash) Ui.Fill(resInner, new Color(1f, 1f, 1f, 0.58f * (1f - u) * (1f - u)), 12f);
                DrawHudSparkRing(resRect.center, s2 * (0.50f + 0.36f * UiEase.OutCubic(u)), slot2LockColor, 1f - u, 6);
            }
            if (slot2Live)
                Ui.Chip(new Rect(resRect.center.x - 36f, mainRect.yMax + 4f, 72f, 22f), ReserveRolling ? "…" : ItemTitle(ReserveItem), Ui.MintSoft, Ui.Ink, 11);
        }

        string ItemTitle(Course03Item item) => item == Course03Item.Sasumata && driverIndex == 2
            ? GameLoc.T("토벌봉", "討伐棒") : ItemNames[(int)item];

        void DrawSlotContents(Rect r, Course03Item held, bool rolling, float remaining, int seed)
        {
            float pad = r.width * 0.18f;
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
                    var tex = Course03ItemIcons.Get((Course03Item)itemId,driverIndex);
                    if (tex) GUI.DrawTexture(new Rect(0, (offset - frac) * cellH, inner.width, cellH), tex, ScaleMode.ScaleToFit);
                }
                GUI.EndGroup();
                return;
            }
            var icon = Course03ItemIcons.Get(held,driverIndex);
            if (icon)
            {
                if (held == Course03Item.None) GUI.color = new Color(1f, 1f, 1f, 0.52f);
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

        // ------------------------------------------------------------------ Monumental Sculpted Placement Crest + Waving Checkered Flag Lap!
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
            Color medalTint = racePosition == 1 ? Color.white : racePosition == 2 ? new Color(.84f, .93f, 1f) : racePosition == 3 ? new Color(1f, .82f, .70f) : new Color(.92f, .86f, 1f);
            Color numCol = racePosition == 1 ? Ui.Gold : racePosition == 2 ? Ui.Silver : racePosition == 3 ? Ui.Bronze : Ui.RankFourth;

            float rankAge = Time.unscaledTime - rankPopTime;
            float rankScale = (rankAge >= 0f && rankAge < 0.36f) ? Mathf.Lerp(1.34f, 1f, UiEase.OutBack(rankAge / 0.36f)) : 1f;

            if (narrow)
            {
                // Split-screen compact sculpted emblem + lap pill at top-right
                var lapR = new Rect(w - 178, 18, 108, 38);
                Ui.HudBox(lapR, 19f, finalLap ? Ui.Coral : Ui.Sun);
                if (Ui.FlagCheckered) GUI.DrawTexture(new Rect(lapR.x + 8, lapR.y + 4, 28, 28), Ui.FlagCheckered, ScaleMode.ScaleToFit, true);
                Ui.Text(new Rect(lapR.x + 36, lapR.y, 64, lapR.height), $"{lapNow}/{raceLaps}", 17, Ui.Ink, true, Middle);

                var emR = ScaledRect(new Rect(w - 76, 6, 66, 66), rankScale);
                if (Ui.RankEmblem) Ui.DrawRotated(Ui.RankEmblem, emR, Mathf.Sin(Time.unscaledTime * 2f) * 3f, medalTint);
                if (hasRank)
                {
                    Ui.OutlinedText(emR, $"{racePosition}{GameLoc.T("위", "位")}", 21, numCol, Ui.Cocoa, Middle, 2.6f);
                    if (racePosition == 1 && Ui.CrownGold)
                        Ui.DrawRotated(Ui.CrownGold, new Rect(emR.center.x - 16, emR.y - 12, 32, 26), -8f);
                }
                return;
            }

            // Full-screen AAA Sculpted Cluster at Bottom-Right (shifts cleanly up if F1 Help sheet is manually opened)
            float baseY = open ? h - 344f : h - 134f;

            // Waving Checkered Flag + Tight Sculpted Lap Pill cleanly tucked beside the Starburst Rank Crest!
            float lapPulse = finalLap ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f) : 0f;
            var lapPill = new Rect(w - 282f, baseY + 62f, 160f, 44f);
            Ui.HudBox(lapPill, 22f, finalLap ? Color.Lerp(Ui.Coral, Ui.Sun, lapPulse) : Ui.Sun);
            if (Ui.FlagCheckered)
                Ui.DrawRotated(Ui.FlagCheckered, new Rect(lapPill.x - 10f, lapPill.y - 10f, 52f, 52f), Mathf.Sin(Time.unscaledTime * 3.5f) * 5f);
            Ui.Text(new Rect(lapPill.x + 48f, lapPill.y + 2f, 44f, lapPill.height - 4f), finalLap ? "FINAL" : "LAP", 13, finalLap ? Ui.Coral : Ui.Muted, true);
            Ui.Text(new Rect(lapPill.x + 88f, lapPill.y, 58f, lapPill.height), $"{lapNow} / {raceLaps}", 21, Ui.Ink, true, Right);

            // Monumental 8-Pointed Hand-Painted Starburst Placement Emblem!
            var crestR = ScaledRect(new Rect(w - 132f, baseY + 2f, 118f, 118f), rankScale);
            if (racePosition == 1)
                Ui.DrawRotatingSunburst(crestR.center, 82f, Ui.WithAlpha(Ui.Sun, 0.55f), 14f);

            Ui.Fill(new Rect(crestR.x + 12f, crestR.y + 18f, crestR.width - 20f, crestR.height - 16f), new Color(Ui.Cocoa.r, Ui.Cocoa.g, Ui.Cocoa.b, .24f), crestR.width * 0.5f);
            if (Ui.RankEmblem)
                Ui.DrawRotated(Ui.RankEmblem, crestR, Mathf.Sin(Time.unscaledTime * 2.2f) * 4f, medalTint);
            else { Ui.Fill(crestR, numCol, 58f); Ui.Outline(crestR, Ui.Cocoa, 3f, 58f); }

            if (hasRank)
            {
                // Optically balanced Monumental Jua Rank Number + "위" subscript (tighter kerning for narrow '1'!)
                float numOff = racePosition == 1 ? 20f : 14f;
                float sufOff = racePosition == 1 ? 65f : 69f;
                Ui.OutlinedText(new Rect(crestR.x + numOff, crestR.y + 2f, 56f, crestR.height - 4f), racePosition.ToString(), 50, numCol, Ui.Cocoa, Middle, 3.4f);
                Ui.OutlinedText(new Rect(crestR.x + sufOff, crestR.y + 52f, 34f, 28f), GameLoc.T("위", "位"), 18, Ui.Cream, Ui.Cocoa, Middle, 2.2f);

                // Jaunty Tilted Golden Crown perched snugly on the top scallop of 1st place!
                if (racePosition == 1 && Ui.CrownGold)
                {
                    float bob = Mathf.Sin(Time.unscaledTime * 4.5f) * 2.5f;
                    Ui.DrawRotated(Ui.CrownGold, new Rect(crestR.center.x - 26f, crestR.y - 16f + bob, 52f, 40f), -10f + Mathf.Sin(Time.unscaledTime * 3f) * 3.5f);
                }
            }
            if (rankAge >= 0f && rankAge < 0.45f)
                DrawHudSparkRing(crestR.center, 52f + 42f * UiEase.OutCubic(rankAge / 0.45f), numCol, 1f - rankAge / 0.45f, 8);
        }

        // ------------------------------------------------------------------ Ribbon-Suspended Cloud 3-Light Countdown Signal
        void DrawCountdownSignal(float w, float h)
        {
            if (string.IsNullOrEmpty(raceBanner) || raceClock >= 1f) { lastSignalCount = 99; return; }
            float cx = w * 0.5f;
            float y = Mathf.Max(246f, h * 0.345f);

            int stage = raceClock < -3f ? 0 : raceClock < -2f ? 1 : raceClock < -1f ? 2 : raceClock < 0f ? 3 : 4;
            if (stage != lastSignalCount) { lastSignalCount = stage; signalPopTime = Time.unscaledTime; }

            float popAge = Time.unscaledTime - signalPopTime;
            float popScale = popAge < 0.28f ? Mathf.Lerp(1.34f, 1f, UiEase.OutBack(popAge / 0.28f)) : 1f;
            float fadeOut = raceClock > 0.65f ? Mathf.Clamp01((1f - raceClock) / 0.35f) : 1f;
            float bob = Mathf.Sin(Time.unscaledTime * 3.2f) * 4f;

            GUI.color = new Color(1f, 1f, 1f, fadeOut);
            var cloudR = new Rect(cx - 138f, y - 92f + bob, 276f, 144f);

            // Cute warm cocoa hanging strings starting cleanly below the Dual Item Slot frames!
            float strTop = compactHud ? 94f : 114f;
            float strLen = Mathf.Max(0f, cloudR.y + 28f - strTop);
            if (strLen > 2f)
            {
                Ui.Fill(new Rect(cx - 56f, strTop, 2.5f, strLen), Ui.WithAlpha(Ui.Cocoa, 0.55f * fadeOut), 1.25f);
                Ui.Fill(new Rect(cx + 53.5f, strTop, 2.5f, strLen), Ui.WithAlpha(Ui.Cocoa, 0.55f * fadeOut), 1.25f);
            }

            if (Ui.CountdownCloud) GUI.DrawTexture(cloudR, Ui.CountdownCloud, ScaleMode.ScaleToFit, true);
            else Ui.HudBox(new Rect(cx - 110f, y - 54f + bob, 220f, 52f), 26f, stage == 4 ? Ui.Mint : Ui.Sun);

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

            if (stage == 4) Ui.DrawRotatingSunburst(new Vector2(cx, y + 82f), 110f, Ui.WithAlpha(Ui.Sun, 0.65f * fadeOut), 38f);
            var numR = ScaledRect(new Rect(cx - 104f, y + 46f, 208f, 72f), popScale);
            Color numFill = stage == 4 ? Ui.Mint : stage == 3 ? Ui.Sun : Ui.Cream;
            Ui.OutlinedText(numR, stage == 4 ? "GO!!" : raceBanner, stage == 4 ? 62 : 54, numFill, Ui.Cocoa, Middle, 4.0f);

            if (stage == 4 && popAge < 0.7f)
                DrawHudSparkRing(numR.center, 58f + 56f * UiEase.OutCubic(popAge / 0.7f), Ui.Sun, 1f - popAge / 0.7f, 10);

            if (stage >= 1 && stage <= 3 && !compactHud && lesson <= 0)
            {
                bool window = raceClock >= -StartWindow;
                Ui.Chip(new Rect(cx - 166f, y + 122f, 332f, 30f), window ? GameLoc.T("★ 지금 가속!  스타트 대시!", "★ 今だ！スタートダッシュ！") : GameLoc.T("1 직후에 가속하면 스타트 대시!", "1の直後にアクセルでスタートダッシュ！"), window ? Ui.Sun : Ui.HudGlass, Ui.Ink, 13);
            }
            GUI.color = Color.white;
        }

        // ------------------------------------------------------------------ Mid-Screen Feedback, Wrong-Way Warning, Swallowtail Lap Banner & Drift Bar
        void DrawFeedback(float w, float h)
        {
            float cx = w * 0.5f;
            bool narrow = w < 1040 || compactHud;

            if (WrongWay)
            {
                float bounce = Mathf.Sin(Time.unscaledTime * 11f) * 5f;
                var wr = new Rect(cx - 160f, (narrow ? 120f : 148f) + bounce, 320f, 52f);
                Ui.HudBox(wr, 26f, Ui.Coral);
                Ui.OutlinedText(wr, GameLoc.T("←  반대 방향! 돌아가세요", "←  逆走！戻ってください"), narrow ? 17 : 20, Ui.Coral, Ui.Cocoa, Middle, 2.0f);
            }

            // Milestone Lap / Final Lap Swallowtail Celebration Ribbon!
            float lapAge = Time.unscaledTime - lapBannerTime;
            if (!string.IsNullOrEmpty(lapBannerText) && lapAge >= 0f && lapAge < 1.85f)
            {
                float enter = lapAge < 0.34f ? UiEase.OutBack(lapAge / 0.34f) : 1f;
                float exit = lapAge > 1.50f ? 1f - UiEase.OutCubic((lapAge - 1.50f) / 0.35f) : 1f;
                if (!GameSession.ReduceFlash && lapAge < 0.14f)
                    Ui.Fill(new Rect(0, 0, w, h), Ui.WithAlpha(lapBannerColor, 0.16f * (1f - lapAge / 0.14f)));

                float bw = narrow ? 300f : 420f, bh = narrow ? 76f : 104f;
                var br = ScaledRect(new Rect(cx - bw * 0.5f, h * 0.26f, bw, bh), enter * Mathf.Lerp(0.85f, 1f, exit));
                GUI.color = new Color(1f, 1f, 1f, exit);
                Ui.DrawRotatingSunburst(br.center, bw * 0.45f, Ui.WithAlpha(lapBannerColor, 0.48f * exit), 24f);
                Ui.DrawRibbon(br, lapBannerText, narrow ? 24 : 34, Color.Lerp(Color.white, lapBannerColor, 0.22f), Ui.Ink);
                if (lapAge < 0.7f) DrawHudSparkRing(br.center, bw * (0.35f + 0.25f * (lapAge / 0.7f)), lapBannerColor, 1f - lapAge / 0.7f, 8);
                GUI.color = Color.white;
            }

            string tip = lesson >= 0 || Spinning || Stalled || Slowed ? null : CourseHint();
            if (tip != null)
            {
                var tint = Submerged ? Foam : Gliding ? Silk : Ui.Sun;
                float width = narrow ? 274 : 348;
                float y = narrow ? 116 : 142;
                var bounds = new Rect(cx - width * .5f, y, width, 38);
                Ui.HudBox(bounds, 19, tint);
                Ui.Text(bounds, tip, narrow ? 14 : 15, Ui.Ink, true, Middle);
                if (course.Tour.number == 2)
                    Ui.Fill(new Rect(bounds.x + 20, bounds.yMax - 6, (width - 40) * Mathf.Clamp01(currentMetres / CourseChallenges.CurrentGoal), 4), Foam, 2);
            }

            if (flashText != null && Time.time < flashUntil && (raceClock >= 1 || LapStarted || !frozen))
            {
                float left = (flashUntil - Time.time) / Mathf.Max(.01f, flashLength);
                float pop = 1f + .14f * Mathf.Clamp01((left - .84f) / .16f);
                int font = Mathf.RoundToInt((narrow ? 19 : 24) * pop);
                float width = Mathf.Min(w - 28, Mathf.Max(220, flashText.Length * font * .95f + 92));
                float fy = (tip == null ? (narrow ? 116 : 142) : (narrow ? 158 : 186)) - 6f * Mathf.Clamp01((left - .84f) / .16f);
                if (raceClock < 1) fy = compactHud ? h - 74f : Mathf.Max(246f, h * .345f) + 156f;
                var area = new Rect(cx - width * .5f, fy, width, narrow ? 48 : 58);
                GUI.color = new Color(1, 1, 1, Mathf.Clamp01(left * 3f));
                Ui.DrawRibbon(area, flashText, font, Color.Lerp(Color.white, flashColor, 0.25f), Ui.Ink);
                GUI.color = Color.white;
            }

            // A straight throw warns only when the current line crosses this kart.
            float bDist = float.PositiveInfinity;
            bool stick = items && items.SasumataApproaching(raceSlot, Position, out bDist);
            if (items && raceSlot >= 0 && (stick || items.HasBalloonTargeting(raceSlot, Position, out bDist) && bDist < 48f) && CompletedLaps < raceLaps)
            {
                float urgency = Mathf.Clamp01(1f - bDist / (stick ? 24f : 48f));
                float blink = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * (10f + urgency * 12f));
                var warnR = ScaledRect(new Rect(cx - 104f, h - (Drifting ? 116f : 78f), 208f, 44f), 1f + 0.05f * blink);
                Ui.HudBox(warnR, 22f, Ui.Coral);
                var bTex = Course03ItemIcons.Get(stick ? Course03Item.Sasumata : Course03Item.Balloon);
                if (bTex) GUI.DrawTexture(new Rect(warnR.x + 10f, warnR.y + 6f, 32f, 32f), bTex, ScaleMode.ScaleToFit, true);
                Ui.OutlinedText(new Rect(warnR.x + 44f, warnR.y, warnR.width - 54f, warnR.height), stick ? GameLoc.T($"! 사스마타 {bDist:0}m", $"! さすまた {bDist:0}m") : GameLoc.T($"! 물풍선 {bDist:0}m", $"! 水風船 {bDist:0}m"), narrow ? 14 : 16, Ui.Coral, Ui.Cocoa, Middle, 1.8f);
            }

            // Glorious Swallowtail "FINISH!" Banner during victory cross before 3D Podium opens!
            if (raceLaps > 0 && CompletedLaps >= raceLaps)
            {
                float bw = narrow ? 340f : 480f, bh = narrow ? 82f : 110f;
                var finR = new Rect(cx - bw * 0.5f, h * 0.25f, bw, bh);
                Ui.DrawRotatingSunburst(finR.center, bw * 0.48f, Ui.WithAlpha(Ui.Sun, 0.58f), 22f);
                if (Ui.FlagCheckered)
                {
                    float sway = Mathf.Sin(Time.unscaledTime * 5f) * 8f;
                    Ui.DrawRotated(Ui.FlagCheckered, new Rect(finR.x - 18f, finR.y + 8f, 68f, 68f), -16f + sway);
                    Ui.DrawRotated(Ui.FlagCheckered, new Rect(finR.xMax - 50f, finR.y + 8f, 68f, 68f), 16f - sway);
                }
                Ui.DrawRibbon(finR, "★  FINISH!  ★", narrow ? 28 : 40);
            }

            if (AssistEnabled)
                Ui.OutlinedText(new Rect(cx - 100, h - 28f, 200, 20f), GameLoc.T("보조 조향 · 최대 2단", "アシスト · 最大2段"),
                    narrow ? 11 : 13, Ui.MintSoft, Ui.Cocoa, Middle, 1.6f);
            // Segmented 3-Tier Pastel Drift Charge Gauge
            if (Drifting)
            {
                int tier = DriftTier;
                float bw = narrow ? 208f : 254f;
                var bg = new Rect(cx - bw * 0.5f, h - 52f, bw, 22f);
                float tierFlash = Mathf.Clamp01(1f - (Time.unscaledTime - driftTierFlashTime) / 0.28f);
                Color barCol = TierColor[Mathf.Max(1, tier)];
                Ui.HudBox(bg, 11f, tier > 0 ? barCol : Ui.Cocoa);
                float full = AssistEnabled ? 1.6f : 2.6f;
                float charge = Mathf.Clamp01(DriftCharge / full);
                Ui.Fill(new Rect(bg.x + 5f, bg.y + 4f, (bg.width - 10f) * charge, 14f), Color.Lerp(barCol, Color.white, tierFlash * 0.45f), 7f);
                Ui.Fill(new Rect(bg.x + 5f + (bg.width - 10f) * (0.8f / full), bg.y + 3f, 2f, 16f), Ui.Cocoa, 1f);
                if (!AssistEnabled) Ui.Fill(new Rect(bg.x + 5f + (bg.width - 10f) * (1.6f / full), bg.y + 3f, 2f, 16f), Ui.Cocoa, 1f);
                string tierLabel = tier >= 3 ? "★★★ ULTRA" : tier == 2 ? "★★ SUPER" : tier == 1 ? "★ MINI" : "DRIFT";
                Ui.OutlinedText(new Rect(cx - 90f, bg.y - 24f, 180f, 22f), tierLabel, 14, tier > 0 ? barCol : Ui.Cream, Ui.Cocoa, Middle, 1.8f);
            }
        }

        // The help sheet toggles from F1 (keyboard), pad L3 (JB10), a phone tap on
        // the controller's help button, or the on-screen hint button — each kart's own view, split-screen included.
        void ToggleManualHelp()
        {
            if (!manualHelp) { manualHelp = true; showHelp = true; }
            else showHelp = !showHelp;
        }

        // ------------------------------------------------------------------ Compact Manual F1 Controls Help (Zero In-Race QR!)
        void DrawAssistance(float w, float h, bool open)
        {
            string help = GameLoc.T(
                "W / S   가속 / 브레이크\nA / D   조향\nSpace, Shift   드리프트 · 공중 액션\nE, Ctrl   아이템 (최대 2슬롯)\nC, Q   뒤 보기\nR   복귀 (리스폰)\nEsc   일시정지       F1·L3   조작법\n패드  A 가속 · B 브레이크 · RB 드리프트\n        LB 아이템 · Y 뒤 보기 · Back 복귀",
                "W / S   アクセル / ブレーキ\nA / D   ステアリング\nSpace, Shift   ドリフト · 空中アクション\nE, Ctrl   アイテム (最大2スロット)\nC, Q   後方確認\nR   復帰（リスポーン）\nEsc   ポーズ       F1·L3   操作方法\nパッド  A アクセル · B ブレーキ · RB ドリフト\n        LB アイテム · Y 後方確認 · Back 復帰");
            if (compactHud)
            {
                string text = PhoneDriving ? GameLoc.T($"휴대폰 P{slot}", $"スマホ P{slot}") : keys == KeyScheme.ArrowKeys ? GameLoc.T("방향키 · Shift", "矢印キー · Shift") : keys == KeyScheme.LeftKeys ? "WASD · Space" : GameLoc.T($"P{slot} 휴대폰 대기", $"P{slot} スマホ待機");
                Ui.Chip(new Rect(16, h - 30, 144, 24), text, Ui.HudGlass, Ui.Ink, 11);
                // fall through: split-screen opens the same sheet via F1/pad/phone/button below
            }
            if (open)
            {
                var box = new Rect(Mathf.Max(8f, w - 344), Mathf.Max(8f, h - 246), Mathf.Min(328f, w - 16), Mathf.Min(230f, h - 16));
                Ui.CardBox(box, null, 22f, null, 6f);
                var bIn = Ui.CardContentRect(box, 4f);
                if (Ui.IconKeyboard) GUI.DrawTexture(new Rect(bIn.x, bIn.y, 26f, 26f), Ui.IconKeyboard, ScaleMode.ScaleToFit, true);
                Ui.Text(new Rect(bIn.x + 32f, bIn.y, bIn.width - 32f, 26f), GameLoc.T("조작법 요약  (F1·L3 접기)", "操作方法まとめ  (F1·L3で閉じる)"), 14, Ui.Ink, true);
                Ui.BodyText(new Rect(bIn.x, bIn.y + 30f, bIn.width, bIn.height - 30f), help, 12, Ui.Ink, true, TextAnchor.UpperLeft);
            }
            string hint = open ? GameLoc.T("F1·L3 접기", "F1·L3 閉じる") : PhoneDriving ? GameLoc.T($"F1·L3 조작법 · P{slot}", $"F1·L3 操作方法 · P{slot}") : GameLoc.T("F1·L3 조작법", "F1·L3 操作方法");
            float btnW = open ? 128f : PhoneDriving ? 196f : 148f;
            if (Ui.Button(new Rect(172, h - 46, btnW, 32), hint, Ui.Cream, Ui.Ink, 12, true, 16)) ToggleManualHelp();
        }

        string StatusLine() =>
            Stalled ? GameLoc.T("헛바퀴!", "空転！") :
            Spinning ? GameLoc.T("빙글빙글!", "スピン！") :
            Rocket ? GameLoc.T($"로켓 질주 {rocketRemaining:0.0}초", $"ロケット疾走 {rocketRemaining:0.0}秒") :
            Clouded ? GameLoc.T("먹구름 감속", "雨雲減速") :
            Slowed ? GameLoc.T("바위 감속", "岩減速") :
            Gliding ? (trick ? GameLoc.T("착지 가속 준비!", "着地加速準備！") : GameLoc.T("활공 중", "滑空中")) :
            Submerged ? GameLoc.T("잠수 추진!", "水中推進！") :
            Airborne ? GameLoc.T("점프 액션!", "ジャンプアクション！") :
            Boosting ? GameLoc.T("부스트!", "ブースト！") :
            Drifting ? GameLoc.T("드리프트 ", "ドリフト ") + new string('★', DriftTier) :
            LookingBack ? GameLoc.T("뒤 보는 중", "後方確認中") :
            Drafting ? GameLoc.T("슬립스트림!", "スリップストリーム！") : "";
    }
}
