using UnityEngine;
using KartUnity.Game;

namespace KartUnity.Audio
{
    // IMGUI 4-channel volume + accessibility controls (Master / BGM / SFX / Voice + Mute + Shake + Reduce Flash)
    // styled to match the GameUi storybook palette.
    public static class KartAudioUi
    {
        static readonly string[] Labels = { "전체", "배경음", "효과음", "보이스" };

        // Compact inline sliders for the Pause menu panel. Returns height used.
        public static float DrawSliders(float x, float y, float width, float rowHeight = 31f, bool includeAccessibility = true)
        {
            float labelW = 66f, pctW = 46f;
            float barX = x + labelW, barW = Mathf.Max(80f, width - labelW - pctW - 8f);

            float[] vals = { KartAudio.MasterVolume, KartAudio.BgmVolume, KartAudio.SfxVolume, KartAudio.VoiceVolume };
            for (int i = 0; i < 4; i++)
            {
                float ry = y + i * rowHeight;
                GameUi.Text(new Rect(x, ry, labelW, rowHeight), Labels[i], 14, GameUi.Ink, true);

                var track = new Rect(barX, ry + (rowHeight - 12f) * 0.5f, barW, 12f);
                GameUi.Fill(track, GameUi.Card, 6f);
                Color fillCol = KartAudio.Muted ? GameUi.Muted : (i == 0 ? GameUi.Sun : GameUi.Mint);
                GameUi.Fill(new Rect(track.x, track.y, Mathf.Max(12f, track.width * vals[i]), track.height), fillCol, 6f);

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

                float kx = track.x + Mathf.Clamp01(vals[i]) * (track.width - 14f);
                GameUi.Fill(new Rect(kx, ry + (rowHeight - 16f) * 0.5f, 14f, 16f), GameUi.Ink, 7f);
                GameUi.Fill(new Rect(kx + 3f, ry + (rowHeight - 10f) * 0.5f, 8f, 10f), GameUi.Cream, 4f);
                GameUi.Text(new Rect(barX + barW + 6f, ry, pctW, rowHeight), $"{Mathf.RoundToInt(vals[i] * 100)}%", 13, GameUi.Muted, true, TextAnchor.MiddleRight);
            }

            float curY = y + 4 * rowHeight + 4f;
            if (includeAccessibility)
            {
                // Screen shake intensity slider (0-100%, craft-game-floors: game-feel accessibility)
                GameUi.Text(new Rect(x, curY, labelW, rowHeight), "흔들림", 14, GameUi.Ink, true);
                var sTrack = new Rect(barX, curY + (rowHeight - 12f) * 0.5f, barW, 12f);
                GameUi.Fill(sTrack, GameUi.Card, 6f);
                GameUi.Fill(new Rect(sTrack.x, sTrack.y, Mathf.Max(12f, sTrack.width * GameSession.ShakeStrength), sTrack.height), GameUi.Lavender, 6f);
                float nextShake = GUI.HorizontalSlider(new Rect(sTrack.x - 4f, curY + 2f, sTrack.width + 8f, rowHeight - 4f), GameSession.ShakeStrength, 0f, 1f, GUIStyle.none, GUIStyle.none);
                if (!Mathf.Approximately(nextShake, GameSession.ShakeStrength)) { GameSession.ShakeStrength = Mathf.Clamp01(nextShake); GameSession.Save(); }
                float skx = sTrack.x + GameSession.ShakeStrength * (sTrack.width - 14f);
                GameUi.Fill(new Rect(skx, curY + (rowHeight - 16f) * 0.5f, 14f, 16f), GameUi.Ink, 7f);
                GameUi.Fill(new Rect(skx + 3f, curY + (rowHeight - 10f) * 0.5f, 8f, 10f), GameUi.Cream, 4f);
                GameUi.Text(new Rect(barX + barW + 6f, curY, pctW, rowHeight), $"{Mathf.RoundToInt(GameSession.ShakeStrength * 100)}%", 13, GameUi.Muted, true, TextAnchor.MiddleRight);
                curY += rowHeight + 6f;

                float halfW = (width - 8f) * 0.5f;
                string muteLabel = KartAudio.Muted ? "음소거 해제 (M)" : "전체 음소거 (M)";
                if (GameUi.Button(new Rect(x, curY, halfW, 32f), muteLabel,
                    KartAudio.Muted ? GameUi.Coral : GameUi.Card,
                    KartAudio.Muted ? Color.white : GameUi.Ink, 13))
                {
                    KartAudio.SetMuted(!KartAudio.Muted);
                    if (!KartAudio.Muted) KartAudio.PlayUiClick();
                }
                string flashLabel = GameSession.ReduceFlash ? "번쩍임 줄임: 켜짐" : "번쩍임 줄임: 꺼짐";
                if (GameUi.Button(new Rect(x + halfW + 8f, curY, halfW, 32f), flashLabel,
                    GameSession.ReduceFlash ? GameUi.Mint : GameUi.Card,
                    GameUi.Ink, 13))
                {
                    GameSession.ReduceFlash = !GameSession.ReduceFlash;
                    GameSession.Save();
                    KartAudio.PlayUiClick();
                }
                return (curY + 36f) - y;
            }

            string simpleMute = KartAudio.Muted ? "음소거 해제  (M)" : "전체 음소거  (M)";
            if (GameUi.Button(new Rect(x, curY, width, 32f), simpleMute,
                KartAudio.Muted ? GameUi.Coral : GameUi.Card,
                KartAudio.Muted ? Color.white : GameUi.Ink, 14))
            {
                KartAudio.SetMuted(!KartAudio.Muted);
                if (!KartAudio.Muted) KartAudio.PlayUiClick();
            }
            return (curY + 38f) - y;
        }

        // Modal dialog for Title / MainMenu ("사운드 · 설정" button). Returns false when closed.
        public static bool DrawModal(float uiW = 1280f, float uiH = 720f)
        {
            var r = new Rect((uiW - 520f) * 0.5f, (uiH - 420f) * 0.5f, 520f, 420f);
            GameUi.Fill(new Rect(-2000, -2000, 6000, 6000), GameUi.Scrim);
            GameUi.CardBox(r, GameUi.Cream, 24f);
            GameUi.Text(new Rect(r.x + 30, r.y + 22, 340, 38), "사운드 · 화면 설정", 25, GameUi.Ink, true);

            float used = DrawSliders(r.x + 32, r.y + 78, r.width - 64, 38f, true);
            float by = r.y + 78 + used + 14f;

            if (GameUi.Button(new Rect(r.x + 32, by, 180, 38), "효과음 테스트", GameUi.Mint, GameUi.Ink, 15))
            {
                KartAudio.PlaySfx(KartAudio.Clips?.raceLap, 0.85f, 1f, 0f, 0f);
                KartAudio.PlayDriverVoice(GameSession.Driver, "boost", 1, 0f);
            }
            if (GameUi.Button(new Rect(r.xMax - 142, r.y + 22, 110, 34), "닫기", GameUi.Ink, Color.white, 15))
            {
                KartAudio.PlayUiBack();
                return false;
            }
            return true;
        }
    }
}
