using KartUnity.Audio;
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
        bool showRoomList, roomPad;
        string selectedRoomId;
        Vector2 roomScrollPos;

        RoomListService RoomList => roomList ??= new RoomListService(this);

        // Default room name ("<player>의 방"). RoomListService truncates it to the
        // 18 chars RoomListUI draws in one row.
        string RoomName() => GameLoc.T(playerName + "의 방", playerName + "のルーム");

        void OpenRoomList()
        {
            Status = "";
            roomPad = Input.GetKeyDown(KeyCode.JoystickButton0);
            roomScrollPos = Vector2.zero;
            showRoomList = true;
            selectedRoomId = null;
            RefreshRooms();
        }

        int SelectedRoomIndex()
        {
            if (string.IsNullOrEmpty(selectedRoomId)) return -1;
            for (int i = 0; i < RoomList.Rooms.Count; i++)
                if (RoomList.Rooms[i].Id == selectedRoomId) return i;
            return -1;
        }

        void RestoreRoomSelection()
        {
            int index = SelectedRoomIndex();
            if (index < 0)
            {
                selectedRoomId = null;
                roomScrollPos = Vector2.zero;
            }
            else RoomListUI.Reveal(index, ref roomScrollPos);
        }

        async void RefreshRooms()
        {
            if (!showRoomList || RoomList.Busy) return;
            await RoomList.RefreshAsync();
            if (this && showRoomList && string.IsNullOrEmpty(RoomList.Error))
                RestoreRoomSelection();
        }

        void CreateFromList()
        {
            if (!showRoomList || RoomList.Busy || !string.IsNullOrEmpty(RoomList.Error)) return;
            showRoomList = false;
            KartAudio.PlayUiStart();
            HostOnline();
        }

        void HandleRoomListKeys(bool cancel, bool confirm, bool prev, bool next)
        {
            if (cancel) { showRoomList = false; KartAudio.PlayUiBack(); return; }
            if (RoomList.Busy) return;
            if (Input.GetKeyDown(KeyCode.R)) roomPad = false;
            if (Input.GetKeyDown(KeyCode.JoystickButton2)) roomPad = true;
            bool failed = !string.IsNullOrEmpty(RoomList.Error);
            if (Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.JoystickButton2) || (failed && confirm))
            {
                KartAudio.PlayUiClick();
                RefreshRooms();
                return;
            }
            if (failed) return;
            if (Input.GetKeyDown(KeyCode.N) || Input.GetKeyDown(KeyCode.JoystickButton3))
            {
                CreateFromList();
                return;
            }
            int count = RoomList.Rooms.Count;
            if (count == 0) return;
            int index = SelectedRoomIndex();
            if (prev || next)
            {
                index = index < 0 ? (prev ? count - 1 : 0) : (index + (prev ? -1 : 1) + count) % count;
                selectedRoomId = RoomList.Rooms[index].Id;
                RoomListUI.Reveal(index, ref roomScrollPos);
                KartAudio.PlayUiSelect();
            }
            else if (confirm && index >= 0) JoinRoomListEntry(RoomList.Rooms[index]);
        }

        async void JoinRoomListEntry(RoomListUI.RoomInfo room)
        {
            if (!showRoomList || RoomList.Busy || State != Phase.Menu || !string.IsNullOrEmpty(RoomList.Error)
                || room.Id != selectedRoomId || SelectedRoomIndex() < 0) return;
            showRoomList = false;
            KartAudio.PlayUiStart();
            int generation = ++connectGeneration;
            State = Phase.Connecting;
            Status = GameLoc.T("방에 참가하는 중…", "ルームに参加中…");
            if (!await RoomList.JoinRoomAsync(room, generation) && this && generation == connectGeneration)
            {
                State = Phase.Menu;
                Status = "";
                showRoomList = true;
            }
        }

        internal bool IsJoiningRoom(int generation) =>
            this && State == Phase.Connecting && connectGeneration == generation;

        // Called from OnGUI after Fit(scale): RoomListUI draws in 1280x720 logic coords.
        void DrawRoomListScreen()
        {
            var callbacks = new RoomListUI.Callbacks
            {
                OnRefresh = RefreshRooms,
                OnCreate = CreateFromList,
                OnBack = () => { showRoomList = false; },
                OnJoin = JoinRoomListEntry,
            };
            RoomListUI.Draw(RoomList.Rooms, ref selectedRoomId, ref roomScrollPos,
                callbacks, RoomList.Error, RoomList.Busy, roomPad);
        }
    }
}
