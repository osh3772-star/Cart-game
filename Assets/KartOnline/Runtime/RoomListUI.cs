using System;
using System.Collections.Generic;
using UnityEngine;
using KartUnity.Audio;
using KartUnity.Game;

namespace KartUnity.Online
{
    // 방 목록 화면 스타일만 담당하는 정적 IMGUI 뷰. 상태(목록 데이터·선택·스크롤)는 호출 측 소유.
    public static class RoomListUI
    {
        // 코드팀이 채우는 방 1건. Id는 참가 식별용 불투명 값(로비 ID·세션 코드 등 무엇이든 가능).
        public struct RoomInfo
        {
            public string Id;
            public string Name;
            public string HostName;
            public string StageName;   // null/빈 문자열 = 스테이지 미정
            public int Players;
            public int MaxPlayers;
        }

        // 코드팀이 연결하는 버튼·항목 콜백. 이 파일은 이 콜백 외의 게임 로직을 호출하지 않는다.
        public struct Callbacks
        {
            public Action OnRefresh;          // 새로고침 버튼
            public Action OnCreate;           // 방 만들기 버튼
            public Action OnBack;             // 뒤로가기 버튼
            public Action<RoomInfo> OnJoin;   // 참가하기 버튼 또는 항목 더블클릭 (선택된 방과 함께 호출)
        }

        const float UiW = 1280f, UiH = 720f;

        const float PanelW = 780f, PanelH = 596f;
        const float RowH = 62f, RowGap = 8f, ListPad = 10f;
        const float ListH = 5 * RowH + 4 * RowGap + 2 * ListPad;

        public static void Reveal(int index, ref Vector2 scroll)
        {
            float top = index * (RowH + RowGap);
            scroll.y = Mathf.Clamp(scroll.y, top + RowH - (ListH - 2 * ListPad), top);
        }

        public static void Draw(IReadOnlyList<RoomInfo> rooms, ref string selectedId, ref Vector2 scrollPos,
            Callbacks callbacks, string status, bool isRefreshing, bool pad)
        {
            int count = rooms.Count;
            bool failed = !string.IsNullOrEmpty(status);
            bool list = !isRefreshing && !failed && count > 0;
            GameUi.DrawBackdrop(UiW, UiH);
            float height = list ? PanelH : 460f;
            var r = new Rect((UiW - PanelW) / 2, (UiH - height) / 2, PanelW, height);
            GameUi.CardBox(r, GameUi.Cream, 24f, GameUi.CardBorder, 7f);
            GameUi.DrawRibbon(new Rect(r.center.x - 220, r.y - 30, 440, 76),
                GameLoc.T("방 목록", "ルーム一覧"), 26);

            float x = r.x + 40, w = r.width - 80, y = r.y + 62, bottom = r.yMax - 84;
            if (GameUi.Button(new Rect(x, bottom, 152, 46), GameLoc.T("‹  뒤로", "‹  戻る"),
                GameUi.Cream, GameUi.Ink, 16, true, 23))
            {
                KartAudio.PlayUiBack();
                callbacks.OnBack();
                return;
            }

            if (!isRefreshing && !failed)
            {
                string hint = GameLoc.T("R 새로고침    N 방 만들기", "R 更新    N ルーム作成");
                if (pad)
                    hint = GameLoc.T("X 새로고침    Y 방 만들기", "X 更新    Y ルーム作成");
                GameUi.Text(new Rect(r.center.x - 180, list ? y : bottom, 360, 44),
                    hint, 13, GameUi.Muted, true, TextAnchor.MiddleCenter);
            }
            if (!list)
            {
                DrawStatus(r, callbacks, isRefreshing, status);
                return;
            }

            GameUi.Text(new Rect(x, y, 320, 42), GameLoc.T($"열린 방  {count}개", $"募集中のルーム  {count}件"),
                19, GameUi.Ink, true);
            if (RefreshButton(new Rect(x + w - 170, y, 170, 42), callbacks)) return;

            var area = new Rect(x, y + 62, w, ListH);
            GameUi.Fill(area, GameUi.Card, 16);
            GameUi.Outline(area, GameUi.CardBorder, 1.5f, 16);
            var view = new Rect(area.x + ListPad, area.y + ListPad, w - ListPad * 2, ListH - ListPad * 2);
            float contentW = view.width - 16;
            var content = new Rect(0, 0, contentW, Mathf.Max(view.height, count * (RowH + RowGap) - RowGap));
            int selected = -1;
            bool join = false;
            bool inside = view.Contains(Event.current.mousePosition);
            scrollPos = GUI.BeginScrollView(view, scrollPos, content);
            for (int i = 0; i < count; i++)
            {
                var row = new Rect(0, i * (RowH + RowGap), contentW, RowH);
                bool same = rooms[i].Id == selectedId;
                if (same) selected = i;
                DrawRoomRow(row, rooms[i], same, row.Contains(Event.current.mousePosition));
                // A second click must still point to the same room after a refresh.
                if (inside && same && Event.current.type == EventType.MouseDown && Event.current.button == 0
                    && Event.current.clickCount == 2 && row.Contains(Event.current.mousePosition))
                {
                    Event.current.Use();
                    join = true;
                }
                if (GUI.Button(row, GUIContent.none, GUIStyle.none) && !same)
                {
                    KartAudio.PlayUiSelect();
                    selectedId = rooms[i].Id;
                }
            }
            GUI.EndScrollView();

            if (CreateButton(new Rect(x + w - 430, bottom, 194, 46), callbacks, false)) return;
            bool canJoin = selected >= 0 && rooms[selected].Id == selectedId;
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && canJoin;
            join |= GameUi.Button(new Rect(x + w - 220, bottom, 220, 46),
                GameLoc.T("참가하기  ›", "参加する  ›"), canJoin ? GameUi.Sun : GameUi.Card, GameUi.Ink, 18, true, 23);
            GUI.enabled = enabled;
            if (join && canJoin) callbacks.OnJoin(rooms[selected]);
        }

        static bool RefreshButton(Rect r, Callbacks callbacks)
        {
            if (!GameUi.Button(r, GameLoc.T("새로고침", "更新する"), GameUi.MintSoft, GameUi.Ink, 15, true, 21)) return false;
            KartAudio.PlayUiClick();
            callbacks.OnRefresh();
            return true;
        }

        static bool CreateButton(Rect r, Callbacks callbacks, bool primary)
        {
            if (!GameUi.Button(r, GameLoc.T("방 만들기", "ルームを作成"),
                primary ? GameUi.Sun : GameUi.MintSoft, GameUi.Ink, primary ? 18 : 15, true, r.height / 2)) return false;
            callbacks.OnCreate();
            return true;
        }

        static void DrawStatus(Rect r, Callbacks callbacks, bool loading, string error)
        {
            bool failed = !string.IsNullOrEmpty(error);
            float cx = r.center.x;
            var art = new Rect(cx - 49, r.y + 66, 98, 98);
            GameUi.DrawRotatingSunburst(art.center, 74, GameUi.WithAlpha(GameUi.Sun, .44f), 10);
            if (loading)
            {
                var matrix = GUI.matrix;
                GUIUtility.RotateAroundPivot(Time.unscaledTime * 75, art.center);
                if (GameUi.IconGlobe) GUI.DrawTexture(art, GameUi.IconGlobe, ScaleMode.ScaleToFit);
                GUI.matrix = matrix;
            }
            else if (failed)
            {
                GameUi.Fill(art, GameUi.Coral, 49);
                GameUi.Outline(art, GameUi.Cocoa, 3, 49);
                GameUi.Text(art, "!", 60, GameUi.Ink, true, TextAnchor.MiddleCenter);
            }
            else GameUi.DrawDriverPortrait(art, GameSession.Driver, GameUi.Cocoa, true);

            string headline = loading ? GameLoc.T("열린 방을 찾고 있어요", "ルームを探しています")
                : failed ? GameLoc.T("연결하지 못했어요", "接続できませんでした")
                : GameLoc.T("아직 열린 방이 없어요", "募集中のルームはありません");
            GameUi.Text(new Rect(r.x, r.y + 181, r.width, 40), headline, 24, GameUi.Ink, true, TextAnchor.MiddleCenter);
            if (loading)
            {
                int dot = (int)(Time.unscaledTime * 4) % 3;
                for (int i = 0; i < 3; i++)
                    GameUi.Fill(new Rect(cx - 27 + 22 * i, r.y + 251, 10, 10), i == dot ? GameUi.SunDeep : GameUi.CardBorder, 5);
                return;
            }

            string body = failed ? error : GameLoc.T("직접 방을 만들거나 목록을 새로고침해 보세요.", "ルームを作成するか、一覧を更新してください。");
            GameUi.WrappedText(new Rect(r.x + 50, r.y + 225, r.width - 100, 48), body, 16, GameUi.Muted, true, TextAnchor.UpperCenter);
            var action = new Rect(cx - 137, r.y + 280, 274, 56);
            if (failed)
            {
                if (GameUi.Button(action, GameLoc.T("다시 시도  ›", "再試行  ›"), GameUi.Sun, GameUi.Ink, 20, true, 28))
                {
                    KartAudio.PlayUiClick();
                    callbacks.OnRefresh();
                }
            }
            else
            {
                if (CreateButton(action, callbacks, true)) return;
                RefreshButton(new Rect(r.xMax - 210, r.yMax - 84, 170, 46), callbacks);
            }
        }

        // 방 목록 항목 1행. 선택 MintSoft + Cocoa 2.0px, 호버 SunSoft, 기본 Card + CardBorder 1.4px.
        static void DrawRoomRow(Rect row, RoomInfo room, bool selected, bool hovered)
        {
            Color fill = selected ? GameUi.MintSoft : hovered ? GameUi.SunSoft : GameUi.Card;
            GameUi.Fill(row, fill, 14f);
            GameUi.Outline(row, selected ? GameUi.Cocoa : GameUi.CardBorder, selected ? 2.0f : 1.4f, 14f);

            string name = string.IsNullOrEmpty(room.Name)
                ? GameLoc.T("이름 없는 방", "名前のないルーム") : room.Name;
            GameUi.Text(new Rect(row.x + 16f, row.y + 6f, 380f, 26f), name, 17, GameUi.Ink, true);
            GameUi.BodyText(new Rect(row.x + 16f, row.y + 34f, 380f, 20f),
                GameLoc.T($"방장 {room.HostName}", $"ホスト {room.HostName}"), 12, GameUi.Muted, true);

            string stage = string.IsNullOrEmpty(room.StageName)
                ? GameLoc.T("스테이지 미정", "コース未定") : room.StageName;
            GameUi.Chip(new Rect(row.xMax - 16f - 92f - 8f - 182f, row.center.y - 14f, 182f, 28f),
                stage, GameUi.MintSoft, GameUi.Ink, 12);
            GameUi.Text(new Rect(row.xMax - 16f - 92f, row.y, 92f, row.height),
                GameLoc.T($"{room.Players}/{room.MaxPlayers}명", $"{room.Players}/{room.MaxPlayers}人"),
                16, GameUi.Ink, true, TextAnchor.MiddleRight);
        }
    }
}
