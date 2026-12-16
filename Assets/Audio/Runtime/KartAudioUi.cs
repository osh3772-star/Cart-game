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
        // 7 language KO, 8 language JA. Modal-only actions follow the visual column order.
        const int Test = 9, Display = 10, Close = 11, Assist = 12;
        static readonly int[] ModalOrder = { 0, 1, 2, 3, 5, Test, 7, 8, Display, 4, 6, Assist, Assist + 1, Assist + 2, Assist + 3, Close };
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

        public static void BeginModal()
        {
            kbFocus = 0;
            kbFrame = Time.frameCount;
        }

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
                int index = System.Array.IndexOf(ModalOrder, kbFocus);
                kbFocus = ModalOrder[(index + step + ModalOrder.Length) % ModalOrder.Length];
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
                if (kbFocus == Display) ChangeDisplay(right);
                else if (kbFocus >= Assist)
                {
                    kbFocus = Assist + (kbFocus - Assist + (right ? 1 : 3)) % 4;
                    KartAudio.PlayUiClick();
                }
                else if (kbFocus == 7 || kbFocus == 8)
                {
                    kbFocus = right ? 8 : 7;
                    SetLang(right);
                }
                else AdjustRow(kbFocus, right ? 1 : -1);
                return false;
            }
            if (confirm)
            {
                if (kbFocus >= Assist) ToggleAssist(kbFocus - Assist);
                switch (kbFocus)
                {
                    case 5: ToggleMute(); break;
                    case 6: ToggleFlash(); break;
                    case 7: SetLang(false); break;
                    case 8: SetLang(true); break;
                    case Test: TestAudio(); break;
                    case Display: ChangeDisplay(!Screen.fullScreen); break;
                    case Close:
                        KartAudio.PlayUiBack();
                        return true;
                }
            }
            return false;
        }

        // Compact inline sliders for Pause & Settings modals. Returns height used.
        public static float DrawSliders(float x, float y, float width, float rowHeight = 31f, bool includeAccessibility = true)
        {
            DrawVolumes(x, y, width, rowHeight);
            float curY = y + 4 * rowHeight + 4f;
            if (includeAccessibility)
            {
                DrawShake(x, curY, width, rowHeight);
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

            if (GameUi.ButtonEx(new Rect(bx, y, bw, height), "한국어",
                isKo ? GameUi.Ink : GameUi.Card, isKo ? Color.white : GameUi.Ink, 14, focused: focusedLang == 0))
            {
                if (!isKo) { KartAudio.SetVoiceLang(KartAudio.LangKo); changed = true; }
                KartAudio.PlayUiClick();
                if (playPreview) KartAudio.PlayDriverVoice(previewDriver >= 0 ? previewDriver : GameSession.Driver, "idle", 2, 0f);
            }
            if (GameUi.ButtonEx(new Rect(bx + bw + gap, y, bw, height), "日本語",
                !isKo ? GameUi.Ink : GameUi.Card, !isKo ? Color.white : GameUi.Ink, 14, focused: focusedLang == 1))
            {
                if (isKo) { KartAudio.SetVoiceLang(KartAudio.LangJa); changed = true; }
                KartAudio.PlayUiClick();
                if (playPreview) KartAudio.PlayDriverVoice(previewDriver >= 0 ? previewDriver : GameSession.Driver, "idle", 2, 0f);
            }
            return changed;
        }

        static void DrawVolumes(float x, float y, float width, float rowHeight)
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

        }

        static void DrawShake(float x, float curY, float width, float rowHeight)
        {
            float labelW = 74f, pctW = 46f;
            float barX = x + labelW, barW = Mathf.Max(80f, width - labelW - pctW - 8f);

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
        }

        static void TestAudio()
        {
            KartAudio.PlaySfx(KartAudio.Clips?.raceLap, 0.85f, 1f, 0f, 0f);
            KartAudio.PlayDriverVoice(GameSession.Driver, "boost", 2, 0f);
        }

        const string FullscreenKey = "kart.display.fullscreen.v2";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RestoreDisplay()
        {
            if (Application.isEditor || Application.isBatchMode) return;
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-screen-fullscreen") >= 0) return;
            bool full = PlayerPrefs.GetInt(FullscreenKey, 1) != 0;
            if (Screen.fullScreen != full) SetDisplay(full);
        }

        static void SetDisplay(bool full)
        {
            Screen.fullScreenMode = full ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        }

        static void ChangeDisplay(bool full)
        {
            SetDisplay(full);
            PlayerPrefs.SetInt(FullscreenKey, full ? 1 : 0);
            PlayerPrefs.Save();
            KartAudio.PlayUiClick();
        }

        static void ToggleAssist(int seat)
        {
            kbFocus = Assist + seat;
            GameSession.SetAssist(seat, !GameSession.AssistFor(seat));
            KartAudio.PlayUiSelect();
        }

        public static bool DrawModal(float uiW = 1280f, float uiH = 720f)
        {
            bool entering = modalFrame < 0 || modalFrame < Time.frameCount - 1;
            modalFrame = Time.frameCount;
            if (entering) kbFocus = 0;   // every entry restarts at Master: a stale focus (e.g. the Close row) would otherwise fire on the opening confirm key in this same frame
            if (HandleModalKeys()) return false;
            var r = new Rect((uiW - 904) / 2, (uiH - 628) / 2, 904, 628);
            GameUi.Fill(new Rect(-2000, -2000, 6000, 6000), GameUi.Scrim);
            GameUi.CardBox(r, null, 28f, null, 8f);
            GameUi.DrawRibbon(new Rect(r.center.x - 156, r.y - 16, 312, 56), GameLoc.T("설정", "設定"), 23);
            var area = GameUi.CardContentRect(r, 8f);
            float w = (area.width - 20) / 2;
            var left = new Rect(area.x, area.y + 34, w, 386);
            var right = new Rect(left.xMax + 20, left.y, w, left.height);
            void Group(Rect box, string title, Color tint)
            {
                GameUi.Fill(box, GameUi.Card, 18);
                GameUi.Outline(box, GameUi.CardBorder, 1.5f, 18);
                GameUi.Chip(new Rect(box.x + 16, box.y + 14, box.width - 32, 34), title, tint, GameUi.Ink, 17);
            }
            Group(left, GameLoc.T("사운드", "サウンド"), GameUi.SunSoft);
            float x = left.x + 18, y = left.y + 58, width = w - 36;
            DrawVolumes(x, y, width, 49);
            if (GameUi.ButtonEx(new Rect(x, y + 208, width, 42), KartAudio.Muted ? GameLoc.T("음소거 해제  (M)", "ミュート解除  (M)") : GameLoc.T("전체 음소거  (M)", "全体ミュート  (M)"),
                KartAudio.Muted ? GameUi.Coral : GameUi.Cream, GameUi.Ink, 15, true, 18, focused: kbFocus == 5)) ToggleMute();
            if (GameUi.ButtonEx(new Rect(x, y + 262, width, 42), GameLoc.T("♪  효과음 · 목소리 듣기", "♪  効果音・ボイス試聴"), GameUi.MintSoft, GameUi.Ink, 15, true, 18, focused: kbFocus == Test)) TestAudio();

            x = right.x + 18;
            Group(new Rect(right.x, right.y, w, 126), GameLoc.T("언어 · 목소리", "言語・ボイス"), GameUi.MintSoft);
            DrawVoiceLangRow(x, y + 4, width, 44, focusedLang: kbFocus == 7 || kbFocus == 8 ? kbFocus - 7 : -1);
            Group(new Rect(right.x, right.y + 140, w, 246), GameLoc.T("화면", "画面"), GameUi.Lavender);
            string mode = Screen.fullScreen ? GameLoc.T("전체 화면", "フルスクリーン") : GameLoc.T("창 모드", "ウィンドウ");
            if (GameUi.ButtonEx(new Rect(x, y + 146, width, 42), "◀     " + mode + "     ▶", GameUi.Cream, GameUi.Ink, 15, true, 18, focused: kbFocus == Display)) ChangeDisplay(!Screen.fullScreen);
            DrawShake(x, y + 196, width, 54);
            string flash = GameSession.ReduceFlash ? GameLoc.T("번쩍임 줄이기   켜짐", "点滅軽減   ON") : GameLoc.T("번쩍임 줄이기   꺼짐", "点滅軽減   OFF");
            if (GameUi.ButtonEx(new Rect(x, y + 262, width, 42), flash, GameSession.ReduceFlash ? GameUi.Mint : GameUi.Cream, GameUi.Ink, 15, true, 18, focused: kbFocus == 6)) ToggleFlash();
            var row = new Rect(area.x, left.yMax + 10, area.width, 70);
            GameUi.Fill(row, GameUi.MintSoft, 18);
            GameUi.Text(new Rect(row.x + 18, row.y + 7, 332, 26), GameLoc.T("보조 조향  ·  오프라인", "ハンドルアシスト  ·  オフライン"), 17, GameUi.Ink, true);
            GameUi.BodyText(new Rect(row.x + 18, row.y + 34, 340, 24), GameLoc.T("길 가장자리에서 보정 · 미니터보 최대 2단", "コース端で補正 · ミニターボは2段階まで"), 13, GameUi.Ink, true);
            float bw = (row.width - 374) / 4;
            for (int seat = 0; seat < 4; seat++)
            {
                bool on = GameSession.AssistFor(seat);
                string label = $"P{seat + 1}   " + (on ? "ON" : "OFF");
                if (GameUi.ButtonEx(new Rect(row.x + 360 + seat * bw, row.y + 13, bw - 6, 44), label, on ? GameUi.Mint : GameUi.Cream,
                    GameUi.Ink, 15, true, 18, focused: kbFocus == Assist + seat)) ToggleAssist(seat);
            }
            float by = area.yMax - 46;
            GameUi.BodyText(new Rect(area.x + 8, by, area.width - 200, 46), GameLoc.T("↑ ↓  항목 이동     ◀ ▶  조절     Enter / A  선택     자동 저장", "↑ ↓  項目移動     ◀ ▶  調整     Enter / A  決定     自動保存"), 14, GameUi.Muted, true);
            if (!GameUi.ButtonEx(new Rect(area.xMax - 170, by, 170, 46), GameLoc.T("닫기", "閉じる"), GameUi.Sun, GameUi.Ink, 17, true, 22, focused: kbFocus == Close)) return true;
            KartAudio.PlayUiBack();
            return false;
        }
    }
}
