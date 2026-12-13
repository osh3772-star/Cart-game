using UnityEngine;
using KartUnity.Game;

namespace KartUnity.Audio
{
    // Cozy storybook 4-channel volume + accessibility controls (Master / BGM / SFX / Voice + Mute + Shake + Reduce Flash).
    public static class KartAudioUi
    {
        static readonly string[] Labels = { "전체 음량", "배경음", "효과음", "보이스" };

        // Compact inline sliders for Pause & Settings modals. Returns height used.
        public static float DrawSliders(float x, float y, float width, float rowHeight = 31f, bool includeAccessibility = true)
        {
            float labelW = 74f, pctW = 46f;
            float barX = x + labelW, barW = Mathf.Max(80f, width - labelW - pctW - 8f);

            float[] vals = { KartAudio.MasterVolume, KartAudio.BgmVolume, KartAudio.SfxVolume, KartAudio.VoiceVolume };
            for (int i = 0; i < 4; i++)
            {
                float ry = y + i * rowHeight;
                GameUi.Text(new Rect(x, ry, labelW, rowHeight), Labels[i], 14, GameUi.Ink, true);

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
                GameUi.Text(new Rect(x, curY, labelW, rowHeight), "화면 흔들림", 13, GameUi.Ink, true);
                var sTrack = new Rect(barX, curY + (rowHeight - 13f) * 0.5f, barW, 13f);
                GameUi.Fill(sTrack, GameUi.Card, 6.5f);
                if (GameSession.ShakeStrength > 0.005f)
                    GameUi.Fill(new Rect(sTrack.x, sTrack.y, Mathf.Max(13f, sTrack.width * GameSession.ShakeStrength), sTrack.height), GameUi.Lavender, 6.5f);
                GameUi.Outline(sTrack, GameUi.WithAlpha(GameUi.Cocoa, .75f), 1.5f, 6.5f);
                float nextShake = GUI.HorizontalSlider(new Rect(sTrack.x - 4f, curY + 2f, sTrack.width + 8f, rowHeight - 4f), GameSession.ShakeStrength, 0f, 1f, GUIStyle.none, GUIStyle.none);
                if (!Mathf.Approximately(nextShake, GameSession.ShakeStrength)) { GameSession.ShakeStrength = Mathf.Clamp01(nextShake); GameSession.Save(); }
                float skx = sTrack.x + GameSession.ShakeStrength * (sTrack.width - 18f);
                var sknob = new Rect(skx, curY + (rowHeight - 18f) * 0.5f, 18f, 18f);
                GameUi.Fill(sknob, GameUi.Cream, 9f);
                GameUi.Outline(sknob, GameUi.Cocoa, 2f, 9f);
                GameUi.Fill(new Rect(sknob.x + 5f, sknob.y + 5f, 8f, 8f), GameUi.Lavender, 4f);
                GameUi.Text(new Rect(barX + barW + 6f, curY, pctW, rowHeight), $"{Mathf.RoundToInt(GameSession.ShakeStrength * 100)}%", 13, GameUi.Muted, true, TextAnchor.MiddleRight);
                curY += rowHeight + 6f;

                float halfW = (width - 8f) * 0.5f;
                string muteLabel = KartAudio.Muted ? "음소거 해제 (M)" : "전체 음소거 (M)";
                if (GameUi.Button(new Rect(x, curY, halfW, 34f), muteLabel,
                    KartAudio.Muted ? GameUi.Coral : GameUi.Card,
                    KartAudio.Muted ? Color.white : GameUi.Ink, 13, true, 12f))
                {
                    KartAudio.SetMuted(!KartAudio.Muted);
                    if (!KartAudio.Muted) KartAudio.PlayUiClick();
                }
                string flashLabel = GameSession.ReduceFlash ? "번쩍임 줄임: 켜짐" : "번쩍임 줄임: 꺼짐";
                if (GameUi.Button(new Rect(x + halfW + 8f, curY, halfW, 34f), flashLabel,
                    GameSession.ReduceFlash ? GameUi.Mint : GameUi.Card,
                    GameUi.Ink, 13, true, 12f))
                {
                    GameSession.ReduceFlash = !GameSession.ReduceFlash;
                    GameSession.Save();
                    KartAudio.PlayUiClick();
                }
                return (curY + 38f) - y;
            }

            string simpleMute = KartAudio.Muted ? "음소거 해제  (M)" : "전체 음소거  (M)";
            if (GameUi.Button(new Rect(x, curY, width, 34f), simpleMute,
                KartAudio.Muted ? GameUi.Coral : GameUi.Card,
                KartAudio.Muted ? Color.white : GameUi.Ink, 14, true, 12f))
            {
                KartAudio.SetMuted(!KartAudio.Muted);
                if (!KartAudio.Muted) KartAudio.PlayUiClick();
            }
            return (curY + 38f) - y;
        }

        // Storybook Settings modal dialog for Title / Garage / Lobby ("사운드 · 설정"). Returns false when closed.
        public static bool DrawModal(float uiW = 1280f, float uiH = 720f)
        {
            var r = new Rect((uiW - 540f) * 0.5f, (uiH - 436f) * 0.5f, 540f, 436f);
            GameUi.Fill(new Rect(-2000, -2000, 6000, 6000), GameUi.Scrim);
            GameUi.CardBox(r, GameUi.Cream, 26f, GameUi.Cocoa, 8f);
            GameUi.DrawBunting(new Rect(r.x + 24f, r.y + 4f, r.width - 48f, 11f), 11, Time.unscaledTime, 0.85f);
            GameUi.Text(new Rect(r.x + 30, r.y + 24, 340, 38), "♪  사운드 · 화면 설정", 24, GameUi.Ink, true);

            float used = DrawSliders(r.x + 32, r.y + 82, r.width - 64, 38f, true);
            float by = r.y + 82 + used + 14f;

            if (GameUi.Button(new Rect(r.x + 32, by, 192, 40), "♪  효과음 테스트", GameUi.Mint, GameUi.Ink, 15, true, 14f))
            {
                KartAudio.PlaySfx(KartAudio.Clips?.raceLap, 0.85f, 1f, 0f, 0f);
                KartAudio.PlayDriverVoice(GameSession.Driver, "boost", 1, 0f);
            }
            if (GameUi.Button(new Rect(r.xMax - 142, r.y + 24, 110, 36), "닫기", GameUi.Sun, GameUi.Ink, 15, true, 14f))
            {
                KartAudio.PlayUiBack();
                return false;
            }
            return true;
        }
    }
}
