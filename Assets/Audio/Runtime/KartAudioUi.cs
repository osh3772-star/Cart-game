using UnityEngine;
using KartUnity.Game;

namespace KartUnity.Audio
{
    // Cozy storybook 4-channel volume + accessibility controls (Master / BGM / SFX / Voice + Mute + Shake + Reduce Flash).
    public static class KartAudioUi
    {
        static string GetLabel(int i) => i switch
        {
            0 => GameLoc.T("전체 음량", "全体音量"),
            1 => GameLoc.T("배경음", "BGM"),
            2 => GameLoc.T("효과음", "効果音"),
            _ => GameLoc.T("보이스", "ボイス"),
        };

        // Keyboard/gamepad focus for the modal rows: 0-3 volumes, 4 shake, 5 mute, 6 flash,
        // 7 language KO, 8 language JA, 9 test, 10 close (-1 = not yet navigated).
        static int kbFocus = -1;
        static int kbFrame = -1, modalFrame = -1, inlineFrame = -1;
        static bool ModalActive => modalFrame == Time.frameCount;
        static bool FocusActive => ModalActive || inlineFrame == Time.frameCount;

        // Inline (pause-screen) slider rows reuse the modal row ids: 0-3 volumes, 4 shake,
        // 5 mute, 6 flash, 7 language KO, 8 language JA.
        public static int InlineRowCount => 9;
        public static void SetInlineFocus(int row) { kbFocus = row; inlineFrame = Time.frameCount; }
        public static void InlineAdjust(int row, int step) => AdjustRow(row, step);
        public static void InlineConfirm(int row)
        {
            switch (row)
            {
                case 5: ToggleMute(); break;
                case 6: ToggleFlash(); break;
                case 7: SetLang(false); break;
                case 8: SetLang(true); break;
                default: KartAudio.PlayUiClick(); break;
            }
        }

        static void AdjustRow(int row, int step)
        {
            switch (row)
            {
                case 0: case 1: case 2: case 3:
                    SetChannel(row, Mathf.Clamp01(ChannelValue(row) + step * .05f));
                    break;
                case 4:
                    GameSession.ShakeStrength = Mathf.Clamp01(GameSession.ShakeStrength + step * .05f);
                    GameSession.Save();
                    break;
                case 5: ToggleMute(); break;
                case 6: ToggleFlash(); break;
                case 7: SetLang(false); break;
                case 8: SetLang(true); break;
            }
        }

        static void SetChannel(int i, float v)
        {
            if (KartAudio.Muted) KartAudio.SetMuted(false);
            switch (i)
            {
                case 0: KartAudio.SetMaster(v); break;
                case 1: KartAudio.SetBgm(v); break;
                case 2: KartAudio.SetSfx(v); break;
                case 3: KartAudio.SetVoice(v); break;
            }
        }

        static float ChannelValue(int i) => i switch { 0 => KartAudio.MasterVolume, 1 => KartAudio.BgmVolume, 2 => KartAudio.SfxVolume, _ => KartAudio.VoiceVolume };

        static void ToggleMute() { KartAudio.SetMuted(!KartAudio.Muted); if (!KartAudio.Muted) KartAudio.PlayUiClick(); }

        static void ToggleFlash() { GameSession.ReduceFlash = !GameSession.ReduceFlash; GameSession.Save(); KartAudio.PlayUiClick(); }

        static void SetLang(bool ja) { KartAudio.SetVoiceLang(ja ? KartAudio.LangJa : KartAudio.LangKo); KartAudio.PlayUiClick(); KartAudio.PlayDriverVoice(GameSession.Driver, "idle", 2, 0f); }

        // Returns true when the Close row was confirmed (the modal should close).
        static bool HandleModalKeys()
        {
            if (kbFrame == Time.frameCount) return false;   // OnGUI runs several passes per frame
            kbFrame = Time.frameCount;
            bool up = Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.JoystickButton11);
            bool down = Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.JoystickButton12);
            bool left = Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.JoystickButton13);
            bool right = Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.JoystickButton14);
            bool confirm = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.JoystickButton0);
            if (up || down)
            {
                int step = down ? 1 : -1;
                kbFocus = kbFocus < 0 ? (down ? 0 : 10) : (kbFocus + step + 11) % 11;
                KartAudio.PlayUiClick();
                return false;
            }
            if (kbFocus < 0)
            {
                if (!left && !right && !confirm) return false;
                kbFocus = 0;   // a first left/right/confirm press lands on Master instead of being swallowed
            }
            if (left || right)
            {
                AdjustRow(kbFocus, right ? 1 : -1);
                return false;
            }
            if (confirm)
            {
                switch (kbFocus)
                {
                    case 5: ToggleMute(); break;
                    case 6: ToggleFlash(); break;
                    case 7: SetLang(false); break;
                    case 8: SetLang(true); break;
                    case 9:
                        KartAudio.PlaySfx(KartAudio.Clips?.raceLap, 0.85f, 1f, 0f, 0f);
                        KartAudio.PlayDriverVoice(GameSession.Driver, "boost", 2, 0f);
                        break;
                    case 10:
                        KartAudio.PlayUiBack();
                        return true;
                }
            }
            return false;
        }

        // Compact inline sliders for Pause & Settings modals. Returns height used.
        public static float DrawSliders(float x, float y, float width, float rowHeight = 31f, bool includeAccessibility = true)
        {
            float labelW = 74f, pctW = 46f;
            float barX = x + labelW, barW = Mathf.Max(80f, width - labelW - pctW - 8f);

            float[] vals = { KartAudio.MasterVolume, KartAudio.BgmVolume, KartAudio.SfxVolume, KartAudio.VoiceVolume };
            for (int i = 0; i < 4; i++)
            {
                float ry = y + i * rowHeight;
                GameUi.Text(new Rect(x, ry, labelW, rowHeight), GetLabel(i), 14, GameUi.Ink, true);

                var track = new Rect(barX, ry + (rowHeight - 13f) * 0.5f, barW, 13f);
                GameUi.Fill(track, GameUi.Card, 6.5f);
                Color fillCol = KartAudio.Muted ? GameUi.CardBorder : (i == 0 ? GameUi.Sun : GameUi.Mint);
                if (vals[i] > 0.005f)
                {
                    float fw = Mathf.Max(13f, track.width * vals[i]);
                    GameUi.Fill(new Rect(track.x, track.y, fw, track.height), fillCol, 6.5f);
                    GameUi.Fill(new Rect(track.x + 3f, track.y + 2f, Mathf.Max(0f, fw - 6f), 4f), new Color(1f, 1f, 1f, .45f), 2f);
                }
                GameUi.Outline(track, GameUi.WithAlpha(GameUi.Cocoa, .75f), 1.5f, 6.5f);

                var hit = new Rect(track.x - 4f, ry + 2f, track.width + 8f, rowHeight - 4f);
                float next = GUI.HorizontalSlider(hit, vals[i], 0f, 1f, GUIStyle.none, GUIStyle.none);
                if (!Mathf.Approximately(next, vals[i])) SetChannel(i, next);
                if (FocusActive && kbFocus == i) GameUi.Outline(hit, GameUi.Cocoa, 2.6f, 10f);

                // Puffy storybook jelly knob
                float kx = track.x + Mathf.Clamp01(vals[i]) * (track.width - 18f);
                var knob = new Rect(kx, ry + (rowHeight - 18f) * 0.5f, 18f, 18f);
                GameUi.Fill(knob, GameUi.Cream, 9f);
                GameUi.Outline(knob, GameUi.Cocoa, 2f, 9f);
                GameUi.Fill(new Rect(knob.x + 5f, knob.y + 5f, 8f, 8f), fillCol, 4f);
                GameUi.Text(new Rect(barX + barW + 6f, ry, pctW, rowHeight), $"{Mathf.RoundToInt(vals[i] * 100)}%", 13, GameUi.Muted, true, TextAnchor.MiddleRight);
            }

            float curY = y + 4 * rowHeight + 4f;
            if (includeAccessibility)
            {
                GameUi.Text(new Rect(x, curY, labelW, rowHeight), GameLoc.T("화면 흔들림", "画面揺れ"), 13, GameUi.Ink, true);
                var sTrack = new Rect(barX, curY + (rowHeight - 13f) * 0.5f, barW, 13f);
                GameUi.Fill(sTrack, GameUi.Card, 6.5f);
                if (GameSession.ShakeStrength > 0.005f)
                    GameUi.Fill(new Rect(sTrack.x, sTrack.y, Mathf.Max(13f, sTrack.width * GameSession.ShakeStrength), sTrack.height), GameUi.Lavender, 6.5f);
                GameUi.Outline(sTrack, GameUi.WithAlpha(GameUi.Cocoa, .75f), 1.5f, 6.5f);
                float nextShake = GUI.HorizontalSlider(new Rect(sTrack.x - 4f, curY + 2f, sTrack.width + 8f, rowHeight - 4f), GameSession.ShakeStrength, 0f, 1f, GUIStyle.none, GUIStyle.none);
                if (!Mathf.Approximately(nextShake, GameSession.ShakeStrength)) { GameSession.ShakeStrength = Mathf.Clamp01(nextShake); GameSession.Save(); }
                if (FocusActive && kbFocus == 4) GameUi.Outline(new Rect(sTrack.x - 4f, curY + 2f, sTrack.width + 8f, rowHeight - 4f), GameUi.Cocoa, 2.6f, 10f);
                float skx = sTrack.x + GameSession.ShakeStrength * (sTrack.width - 18f);
                var sknob = new Rect(skx, curY + (rowHeight - 18f) * 0.5f, 18f, 18f);
                GameUi.Fill(sknob, GameUi.Cream, 9f);
                GameUi.Outline(sknob, GameUi.Cocoa, 2f, 9f);
                GameUi.Fill(new Rect(sknob.x + 5f, sknob.y + 5f, 8f, 8f), GameUi.Lavender, 4f);
                GameUi.Text(new Rect(barX + barW + 6f, curY, pctW, rowHeight), $"{Mathf.RoundToInt(GameSession.ShakeStrength * 100)}%", 13, GameUi.Muted, true, TextAnchor.MiddleRight);
                curY += rowHeight + 6f;

                float halfW = (width - 8f) * 0.5f;
                string muteLabel = KartAudio.Muted ? GameLoc.T("음소거 해제 (M)", "ミュート解除 (M)") : GameLoc.T("전체 음소거 (M)", "全体ミュート (M)");
                if (GameUi.ButtonEx(new Rect(x, curY, halfW, 34f), muteLabel,
                    KartAudio.Muted ? GameUi.Coral : GameUi.Card,
                    KartAudio.Muted ? Color.white : GameUi.Ink, 13, true, 12f, focused: FocusActive && kbFocus == 5))
                {
                    ToggleMute();
                }
                string flashLabel = GameSession.ReduceFlash ? GameLoc.T("번쩍임 줄임: 켜짐", "点滅軽減: ON") : GameLoc.T("번쩍임 줄임: 꺼짐", "点滅軽減: OFF");
                if (GameUi.ButtonEx(new Rect(x + halfW + 8f, curY, halfW, 34f), flashLabel,
                    GameSession.ReduceFlash ? GameUi.Mint : GameUi.Card,
                    GameUi.Ink, 13, true, 12f, focused: FocusActive && kbFocus == 6))
                {
                    ToggleFlash();
                }
                curY += 38f;
                DrawVoiceLangRow(x, curY, width, 32f, playPreview: true, focusedLang: FocusActive ? (kbFocus == 7 ? 0 : kbFocus == 8 ? 1 : -1) : -1);
                return (curY + 36f) - y;
            }

            string simpleMute = KartAudio.Muted ? GameLoc.T("음소거 해제  (M)", "ミュート解除  (M)") : GameLoc.T("전체 음소거  (M)", "全体ミュート  (M)");
            if (GameUi.Button(new Rect(x, curY, width, 34f), simpleMute,
                KartAudio.Muted ? GameUi.Coral : GameUi.Card,
                KartAudio.Muted ? Color.white : GameUi.Ink, 14, true, 12f))
            {
                KartAudio.SetMuted(!KartAudio.Muted);
                if (!KartAudio.Muted) KartAudio.PlayUiClick();
            }
            curY += 38f;
            DrawVoiceLangRow(x, curY, width, 32f, playPreview: true);
            return (curY + 36f) - y;
        }

        // Reusable Korean / Japanese voice toggle row (used in Sound Settings modal, Pause menu, and Waiting Room).
        public static bool DrawVoiceLangRow(float x, float y, float width, float height = 32f, bool playPreview = true, int previewDriver = -1, int focusedLang = -1)
        {
            bool wide = width >= 330f;
            float labelW = wide ? 86f : 56f;
            GameUi.Text(new Rect(x, y, labelW, height), wide ? GameLoc.T("언어 설정", "言語設定") : GameLoc.T("언어", "言語"), 14, GameUi.Ink, true);

            float bx = x + labelW + 6f;
            float gap = 8f;
            float bw = (width - labelW - 6f - gap) * 0.5f;
            bool isKo = !KartAudio.IsJapanese;
            bool changed = false;

            if (GameUi.ButtonEx(new Rect(bx, y, bw, height), GameLoc.T("한국어", "韓国語"),
                isKo ? GameUi.Ink : GameUi.Card, isKo ? Color.white : GameUi.Ink, 14, focused: focusedLang == 0))
            {
                if (!isKo) { KartAudio.SetVoiceLang(KartAudio.LangKo); changed = true; }
                KartAudio.PlayUiClick();
                if (playPreview) KartAudio.PlayDriverVoice(previewDriver >= 0 ? previewDriver : GameSession.Driver, "idle", 2, 0f);
            }
            if (GameUi.ButtonEx(new Rect(bx + bw + gap, y, bw, height), GameLoc.T("일본어", "日本語"),
                !isKo ? GameUi.Ink : GameUi.Card, !isKo ? Color.white : GameUi.Ink, 14, focused: focusedLang == 1))
            {
                if (isKo) { KartAudio.SetVoiceLang(KartAudio.LangJa); changed = true; }
                KartAudio.PlayUiClick();
                if (playPreview) KartAudio.PlayDriverVoice(previewDriver >= 0 ? previewDriver : GameSession.Driver, "idle", 2, 0f);
            }
            return changed;
        }

        // Storybook Settings modal dialog for Title / Garage / Lobby. Returns false when closed.
        public static bool DrawModal(float uiW = 1280f, float uiH = 720f)
        {
            bool entering = modalFrame != Time.frameCount;
            modalFrame = Time.frameCount;
            if (entering) kbFocus = 0;   // every entry restarts at Master: a stale focus (e.g. the Close row) would otherwise fire on the opening confirm key in this same frame
            if (HandleModalKeys()) return false;
            var r = new Rect((uiW - 564f) * 0.5f, (uiH - 506f) * 0.5f, 564f, 506f);
            GameUi.Fill(new Rect(-2000, -2000, 6000, 6000), GameUi.Scrim);
            GameUi.CardBox(r, null, 28f, null, 8f);
            var cIn = GameUi.CardContentRect(r, 8f);
            GameUi.DrawRibbon(new Rect(r.center.x - 196f, r.y - 18f, 392f, 56f), GameLoc.T("♪  사운드 · 언어 · 화면 설정", "♪  サウンド・言語・画面設定"), 21);

            if (GameUi.IconSound) GUI.DrawTexture(new Rect(cIn.x, cIn.y + 14f, 32f, 32f), GameUi.IconSound, ScaleMode.ScaleToFit, true);
            GameUi.Text(new Rect(cIn.x + 38f, cIn.y + 18f, cIn.width - 42f, 24f), GameLoc.T("볼륨 · 언어 및 시각 피드백 설정", "音量・言語および視覚フィードバック設定"), 14, GameUi.Muted, true);

            DrawSliders(cIn.x, cIn.y + 54f, cIn.width, 40f, true);
            float by = cIn.yMax - 44f;

            if (GameUi.ButtonEx(new Rect(cIn.x, by, 206f, 44f), GameLoc.T("♪  효과음 테스트", "♪  効果音テスト"), GameUi.Mint, GameUi.Ink, 15, true, 22f, focused: kbFocus == 9))
            {
                KartAudio.PlaySfx(KartAudio.Clips?.raceLap, 0.85f, 1f, 0f, 0f);
                KartAudio.PlayDriverVoice(GameSession.Driver, "boost", 2, 0f);
            }
            if (GameUi.ButtonEx(new Rect(cIn.xMax - 128f, by, 128f, 44f), GameLoc.T("닫기", "閉じる"), GameUi.Sun, GameUi.Ink, 15, true, 22f, focused: kbFocus == 10))
            {
                KartAudio.PlayUiBack();
                return false;
            }
            return true;
        }
    }
}
