using UnityEngine;
using KartUnity.Game;

namespace KartUnity.Online
{
    // Room list lobby (code team): UGS Lobby service ownership + OnlineRace wiring.
    // The list screen itself is drawn by the design team's RoomListUI.cs; this file
    // only owns the service, the room name, the screen state and the callbacks that
    // answer RoomListUI.Callbacks (OnRefresh / OnCreate / OnBack / OnJoin).
    public partial class OnlineRace
    {
        RoomListService roomList;
        bool showRoomList;
        int roomSelectedIndex = -1;
        Vector2 roomScrollPos;

        RoomListService RoomList => roomList ??= new RoomListService(this);

        // Default room name ("<player>의 방"). RoomListService truncates it to the
        // 18 chars RoomListUI draws in one row.
        string RoomName() => GameLoc.T(playerName + "의 방", playerName + "のルーム");

        void OpenRoomList()
        {
            showRoomList = true;
            roomSelectedIndex = -1;
            _ = RoomList.RefreshAsync();
        }

        async void JoinRoomListEntry(RoomListUI.RoomInfo room)
        {
            showRoomList = false;
            roomSelectedIndex = -1;
            // Lobby join failed: reopen the list so RoomList.Error is visible there.
            if (!await RoomList.JoinRoomAsync(room)) showRoomList = true;
        }

        // Called from OnGUI after Fit(scale): RoomListUI draws in 1280x720 logic coords.
        void DrawRoomListScreen()
        {
            var callbacks = new RoomListUI.Callbacks
            {
                OnRefresh = () => { _ = RoomList.RefreshAsync(); },
                OnCreate = () => { showRoomList = false; HostOnline(); },
                OnBack = () => { showRoomList = false; },
                OnJoin = room => JoinRoomListEntry(room),
            };
            RoomListUI.Draw(RoomList.Rooms, ref roomSelectedIndex, ref roomScrollPos,
                callbacks, RoomList.Error, RoomList.Busy);
        }
    }
}
