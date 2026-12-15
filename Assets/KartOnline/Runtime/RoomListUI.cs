// RoomListUI.cs — 디자인팀 담당 파일 (방 목록 로비 화면 스타일 전용).
//
// == 코드팀 공개 진입점 ==
//   RoomListUI.Draw(rooms, ref selectedIndex, ref scrollPos, callbacks, status, isRefreshing)
//
//   - rooms:          코드팀이 채우는 방 목록. RoomInfo 한 항목 = 방 이름 / 인원(현재·최대) / 호스트 / 스테이지.
//   - selectedIndex:  선택된 항목 인덱스. -1 = 선택 없음. Draw 안에서 클릭 시 갱신된다.
//                     목록이 바뀌어 인덱스가 범위를 벗어나면 Draw가 -1로 되돌린다.
//   - scrollPos:      스크롤 위치. 호출 측(OnlineRace)이 필드로 들고 ref로 넘긴다.
//   - callbacks:      RoomListUI.Callbacks { OnRefresh, OnCreate, OnBack, OnJoin }.
//                     OnJoin은 [참가하기 버튼] 또는 [항목 더블클릭] 때 선택된 RoomInfo와 함께 호출된다.
//                     이 파일은 화면만 그리고, 방 생성·조회·참가는 절대 직접 호출하지 않는다.
//   - status:         null/빈 문자열이면 숨김. 오류·안내 문구(예: 조회 실패)를 온라인 메뉴와 같은
//                     붉은 안내 줄로 그린다.
//   - isRefreshing:   true면 새로고침 버튼을 "새로고침 중…"으로 바꾸고 비활성화한다.
//
// == 호출 전제 ==
//   - 호출 측이 OnlineRace.OnGUI의 Fit(scale)처럼 GUI.matrix를 1280x720 논리 좌표로 맞춘 뒤 호출할 것.
//     이 파일 안의 모든 좌표는 1280x720 논리 좌표이다 (DrawOnlineMenu와 동일).
//   - 이 파일은 IMGUI + GameUi 헬퍼만 쓴다. OnlineRace*.cs나 다른 파일은 건드리지 않는다.
//
// == 스타일 결정 (기존 화면과 일치) ==
//   - 배경: GameUi.DrawBackdrop + 상단 양쪽 CatenaryBunting (DrawOnlineMenu와 동일).
//   - 패널: 중앙 CardBox(Cream, radius 24, CardBorder, shadowY 7) 780x596 + CardContentRect(r, 8).
//   - 타이틀: DrawRibbon(392x58, font 22, 패널 위로 20px 겹침) "★ 방 목록 ★".
//   - 목록 영역: Card fill + CardBorder 1.5px + radius 16, 안쪽 여백 10, 행 높이 62, 행 간격 8.
//   - 행: 기본 Card fill / CardBorder 1.4px / radius 14. 선택 시 MintSoft fill + Cocoa 2.0px,
//     호버 시 SunSoft fill. 방 이름 Text 17 Ink bold, 호스트 BodyText 12 Muted,
//     스테이지 Chip(MintSoft, Ink, 12), 인원 Text 16 Ink bold 우측 정렬.
//   - 버튼: 참가하기 = Sun CTA 18 bold radius 22 h44 (온라인 메뉴 "새 방 만들기"와 동일),
//     방 만들기 = MintSoft 15 radius 22 h44, 뒤로가기 = Cream 15 radius 22 h44,
//     새로고침 = MintSoft 15 radius 18 h40.
//   - 문구: GameLoc.T(ko, ja). 기본 언어는 ja(7aa7926 이후 기본값)라 일본어도 함께 둔다.
//   - 효과음: 선택 PlayUiSelect, 참가/만들기 PlayUiStart, 새로고침 PlayUiClick, 뒤로가기 PlayUiBack.
//   - 방 이름은 18자 이내로 줄여서 넘길 것 (행 너비 380px 기준, 넘치면 잘리지 않고 삐져나간다).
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
        const float ListH = 380f;

        static readonly GUIStyle EmptyButtonStyle = new GUIStyle(GUIStyle.none);

        // 방 목록 화면 전체를 그린다. 호출 전 GUI.matrix를 1280x720 논리 좌표로 맞출 것.
        public static void Draw(IReadOnlyList<RoomInfo> rooms, ref int selectedIndex, ref Vector2 scrollPos,
            Callbacks callbacks, string status = null, bool isRefreshing = false)
        {
            int count = rooms == null ? 0 : rooms.Count;
            if (selectedIndex < -1 || selectedIndex >= count) selectedIndex = -1;

            GameUi.DrawBackdrop(UiW, UiH);
            GameUi.DrawCatenaryBunting(new Vector2(24f, -4f), new Vector2(460f, -6f), 26f, 10, 18f, Time.unscaledTime, 0.90f);
            GameUi.DrawCatenaryBunting(new Vector2(UiW - 460f, -6f), new Vector2(UiW - 24f, -4f), 26f, 10, 18f, Time.unscaledTime + 1.1f, 0.90f);

            var r = new Rect((UiW - PanelW) / 2f, (UiH - PanelH) / 2f, PanelW, PanelH);
            GameUi.CardBox(r, GameUi.Cream, 24f, GameUi.CardBorder, 7f);
            GameUi.DrawRibbon(new Rect(r.center.x - 196f, r.y - 20f, 392f, 58f),
                GameLoc.T("★  방 목록  ★", "★  ルーム一覧  ★"), 22);

            var cIn = GameUi.CardContentRect(r, 8f);
            float x = cIn.x, w = cIn.width;
            float y = cIn.y + 14f;

            // 상단 행: 방 개수(좌) + 새로고침(우)
            GameUi.Text(new Rect(x + 4f, y, 220f, 40f),
                GameLoc.T($"방 {count}개", $"ルーム{count}件"), 15, GameUi.Ink, true);
            GUI.enabled = !isRefreshing;
            if (GameUi.Button(new Rect(x + w - 154f, y, 154f, 40f),
                    isRefreshing
                        ? GameLoc.T("새로고침 중…", "更新中…")
                        : GameLoc.T("새로고침", "更新する"),
                    GameUi.MintSoft, GameUi.Ink, 15, true, 18f))
            {
                KartAudio.PlayUiClick();
                callbacks.OnRefresh?.Invoke();
            }
            GUI.enabled = true;

            // 방 목록 스크롤 영역
            var listR = new Rect(x, y + 50f, w, ListH);
            GameUi.Fill(listR, GameUi.Card, 16f);
            GameUi.Outline(listR, GameUi.CardBorder, 1.5f, 16f);
            var viewR = new Rect(listR.x + ListPad, listR.y + ListPad, listR.width - ListPad * 2f, listR.height - ListPad * 2f);
            float contentW = viewR.width - 12f;   // 세로 스크롤바 자리
            float contentH = count > 0 ? count * RowH + (count - 1) * RowGap : 0f;
            var contentR = new Rect(0f, 0f, contentW, Mathf.Max(contentH, viewR.height));

            scrollPos = GUI.BeginScrollView(viewR, scrollPos, contentR);
            if (count == 0)
            {
                GameUi.Text(new Rect(0f, viewR.height * 0.5f - 34f, contentW, 28f),
                    GameLoc.T("아직 열린 방이 없어요", "開いているルームがありません"),
                    15, GameUi.Muted, true, TextAnchor.MiddleCenter);
                GameUi.BodyText(new Rect(0f, viewR.height * 0.5f - 2f, contentW, 22f),
                    GameLoc.T("방 만들기로 첫 방을 열어 보세요", "ルーム作成で最初のルームを開きましょう"),
                    12, GameUi.Muted, true, TextAnchor.MiddleCenter);
            }
            else
            {
                for (int i = 0; i < count; i++)
                {
                    var row = new Rect(0f, i * (RowH + RowGap), contentW, RowH);
                    bool selected = i == selectedIndex;
                    bool hovered = row.Contains(Event.current.mousePosition);
                    DrawRoomRow(row, rooms[i], selected, hovered);

                    // 투명 버튼으로 클릭을 받는다. 클릭 = 선택, 더블클릭 = 참가.
                    if (GUI.Button(row, GUIContent.none, EmptyButtonStyle))
                    {
                        if (selectedIndex != i) KartAudio.PlayUiSelect();
                        selectedIndex = i;
                        if (Event.current.clickCount == 2)
                        {
                            KartAudio.PlayUiStart();
                            callbacks.OnJoin?.Invoke(rooms[i]);
                        }
                    }
                }
            }
            GUI.EndScrollView();

            // 상태 안내 줄 (온라인 메뉴 오류 줄과 동일 스타일)
            float bottomY = cIn.yMax - 44f;
            if (!string.IsNullOrEmpty(status))
            {
                var stR = new Rect(x, listR.yMax + 10f, w, 34f);
                GameUi.Fill(stR, new Color(1f, .92f, .90f), 12f);
                GameUi.Outline(stR, GameUi.Coral, 1.4f, 12f);
                GameUi.Text(new Rect(stR.x + 14f, stR.y, stR.width - 28f, stR.height),
                    status, 13, new Color(.75f, .24f, .20f), true);
                bottomY = cIn.yMax - 44f;
            }

            // 하단 버튼 행: 뒤로가기(좌) / 참가하기 + 방 만들기(우)
            if (GameUi.Button(new Rect(x, bottomY, 180f, 44f),
                    GameLoc.T("‹  뒤로가기", "‹  戻る"), GameUi.Cream, GameUi.Ink, 15, true, 22f))
            {
                KartAudio.PlayUiBack();
                callbacks.OnBack?.Invoke();
            }
            bool canJoin = selectedIndex >= 0 && selectedIndex < count;
            if (GameUi.Button(new Rect(x + w - 436f, bottomY, 200f, 44f),
                    GameLoc.T("방 참가하기  ›", "ルームに参加  ›"),
                    canJoin ? GameUi.Sun : GameUi.Card, canJoin ? GameUi.Ink : GameUi.Muted, 18, true, 22f))
            {
                if (canJoin)
                {
                    KartAudio.PlayUiStart();
                    callbacks.OnJoin?.Invoke(rooms[selectedIndex]);
                }
            }
            if (GameUi.Button(new Rect(x + w - 224f, bottomY, 224f, 44f),
                    GameLoc.T("+  방 만들기", "+  ルーム作成"), GameUi.MintSoft, GameUi.Ink, 15, true, 22f))
            {
                KartAudio.PlayUiStart();
                callbacks.OnCreate?.Invoke();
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
            GameUi.Chip(new Rect(row.xMax - 16f - 92f - 8f - 150f, row.center.y - 14f, 150f, 28f),
                stage, GameUi.MintSoft, GameUi.Ink, 12);
            GameUi.Text(new Rect(row.xMax - 16f - 92f, row.y, 92f, row.height),
                GameLoc.T($"{room.Players}/{room.MaxPlayers}명", $"{room.Players}/{room.MaxPlayers}人"),
                16, GameUi.Ink, true, TextAnchor.MiddleRight);
        }
    }
}
