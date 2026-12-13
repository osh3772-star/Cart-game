using UnityEngine;
using KartUnity.Game;

namespace KartUnity.Audio
{
    // IMGUI 4-channel volume controls (Master / BGM / SFX / Voice + Mute toggle) styled to match GameUi.
    public static class KartAudioUi
    {
        static string GetLabel(int i) => i switch
        {
            0 => GameLoc.T("전체", "全体"),
            1 => GameLoc.T("배경음", "BGM"),
            2 => GameLoc.T("효과음", "効果音"),
            _ => GameLoc.T("보이스", "ボイス"),
        };

        // Compact inline sliders for the Pause menu panel. Returns height used.
        public static float DrawSliders(float x, float y, float width, float rowHeight = 32f)
        {
            float labelW = 64f, pctW = 46f;
            float barX = x + labelW, barW = Mathf.Max(80f, width - labelW - pctW - 8f);

            float[] vals = { KartAudio.MasterVolume, KartAudio.BgmVolume, KartAudio.SfxVolume, KartAudio.VoiceVolume };
            for (int i = 0; i < 4; i++)
            {
                float ry = y + i * rowHeight;
                GameUi.Text(new Rect(x, ry, labelW, rowHeight), GetLabel(i), 14, GameUi.Ink, true);

                var track = new Rect(barX, ry + (rowHeight - 12f) * 0.5f, barW, 12f);
                GameUi.Fill(track, GameUi.Card, 6f);
                Color fillCol = KartAudio.Muted ? GameUi.Muted : (i == 0 ? GameUi.Sun : GameUi.Mint);
                GameUi.Fill(new Rect(track.x, track.y, Mathf.Max(12f, track.width * vals[i]), track.height), fillCol, 6f);

                // Invisible horizontal slider over the styled track for crisp mouse drag
                var hit = new Rect(track.x - 4f, ry + 2f, track.width + 8f, rowHeight - 4f);
                float next = GUI.HorizontalSlider(hit, vals[i], 0f, 1f, GUIStyle.none, GUIStyle.none);
                if (!Mathf.Approximately(next, vals[i]))
                {
                    if (KartAudio.Muted) KartAudio.SetMuted(false);
                    switch (i)
                    {
                        case 0: KartAudio.SetMaster(next); break;
                        case 1: KartAudio.SetBgm(next); break;
                        case 2: KartAudio.SetSfx(next); break;
                        case 3: KartAudio.SetVoice(next); break;
                    }
                }

                // Knob indicator
                float kx = track.x + Mathf.Clamp01(vals[i]) * (track.width - 14f);
                GameUi.Fill(new Rect(kx, ry + (rowHeight - 16f) * 0.5f, 14f, 16f), GameUi.Ink, 7f);
                GameUi.Text(new Rect(barX + barW + 6f, ry, pctW, rowHeight), $"{Mathf.RoundToInt(vals[i] * 100)}%", 13, GameUi.Muted, true, TextAnchor.MiddleRight);
            }

            float my = y + 4 * rowHeight + 6f;
            string muteLabel = KartAudio.Muted ? GameLoc.T("음소거 해제  (M)", "ミュート解除  (M)") : GameLoc.T("전체 음소거  (M)", "全体ミュート  (M)");
            if (GameUi.Button(new Rect(x, my, width, 32f), muteLabel,
                KartAudio.Muted ? new Color(.94f, .55f, .47f) : GameUi.Card,
                KartAudio.Muted ? Color.white : GameUi.Ink, 14))
            {
                KartAudio.SetMuted(!KartAudio.Muted);
                if (!KartAudio.Muted) KartAudio.PlayUiClick();
            }

            float ly = my + 38f;
            DrawVoiceLangRow(x, ly, width, 32f, playPreview: true);
            return 4 * rowHeight + 82f;
        }

        // Reusable Korean / Japanese voice toggle row (used in Sound Settings modal, Pause menu, and Waiting Room).
        public static bool DrawVoiceLangRow(float x, float y, float width, float height = 32f, bool playPreview = true, int previewDriver = -1)
        {
            bool wide = width >= 330f;
            float labelW = wide ? 86f : 56f;
            GameUi.Text(new Rect(x, y, labelW, height), wide ? GameLoc.T("언어 설정", "言語設定") : GameLoc.T("언어", "言語"), 14, GameUi.Ink, true);

            float bx = x + labelW + 6f;
            float gap = 8f;
            float bw = (width - labelW - 6f - gap) * 0.5f;
            bool isKo = !KartAudio.IsJapanese;
            bool changed = false;

            if (GameUi.Button(new Rect(bx, y, bw, height), "한국어",
                isKo ? GameUi.Ink : GameUi.Card, isKo ? Color.white : GameUi.Ink, 14))
            {
                if (!isKo) { KartAudio.SetVoiceLang(KartAudio.LangKo); changed = true; }
                KartAudio.PlayUiClick();
                if (playPreview) KartAudio.PlayDriverVoice(previewDriver >= 0 ? previewDriver : GameSession.Driver, "idle", 2, 0f);
            }
            if (GameUi.Button(new Rect(bx + bw + gap, y, bw, height), "日本語",
                !isKo ? GameUi.Ink : GameUi.Card, !isKo ? Color.white : GameUi.Ink, 14))
            {
                if (isKo) { KartAudio.SetVoiceLang(KartAudio.LangJa); changed = true; }
                KartAudio.PlayUiClick();
                if (playPreview) KartAudio.PlayDriverVoice(previewDriver >= 0 ? previewDriver : GameSession.Driver, "idle", 2, 0f);
            }
            return changed;
        }

        // Modal dialog for MainMenu ("사운드" button). Returns false when closed.
        public static bool DrawModal(float uiW = 1280f, float uiH = 720f)
        {
            var r = new Rect((uiW - 500f) * 0.5f, (uiH - 404f) * 0.5f, 500f, 404f);
            GameUi.Fill(new Rect(-2000, -2000, 6000, 6000), new Color(0, 0, 0, .35f));
            GameUi.Fill(new Rect(r.x, r.y + 6, r.width, r.height), new Color(0, 0, 0, .18f), 22);
            GameUi.Fill(r, Color.white, 22);
            GameUi.Text(new Rect(r.x + 30, r.y + 22, 300, 38), GameLoc.T("사운드 / 언어 설정", "サウンド・言語設定"), 26, GameUi.Ink, true);

            float used = DrawSliders(r.x + 32, r.y + 80, r.width - 64, 38f);
            float by = r.y + 80 + used + 12f;

            if (GameUi.Button(new Rect(r.x + 32, by, 180, 38), GameLoc.T("효과음 테스트", "効果音テスト"), GameUi.Mint, GameUi.Ink, 15))
            {
                KartAudio.PlaySfx(KartAudio.Clips?.raceLap, 0.85f, 1f, 0f, 0f);
                KartAudio.PlayDriverVoice(GameSession.Driver, "boost", 2, 0f);
            }
            if (GameUi.Button(new Rect(r.xMax - 142, r.y + 22, 110, 34), GameLoc.T("닫기", "閉じる"), GameUi.Ink, Color.white, 15))
            {
                KartAudio.PlayUiBack();
                return false;
            }
            return true;
        }
    }
}
