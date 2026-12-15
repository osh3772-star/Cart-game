using KartUnity.Game;

namespace KartUnity.Online
{
    // Room list lobby (code team): UGS Lobby service ownership + OnlineRace wiring.
    // The list screen itself is drawn by the design team's RoomListUI.cs; this file
    // only owns the service, the room name and the screen state (batch 2 adds the
    // screen plumbing + online-menu entry that call RoomListUI.Draw).
    public partial class OnlineRace
    {
        RoomListService roomList;

        RoomListService RoomList => roomList ??= new RoomListService(this);

        // Default room name ("<player>의 방"). RoomListService truncates it to the
        // 18 chars RoomListUI draws in one row.
        string RoomName() => GameLoc.T(playerName + "의 방", playerName + "のルーム");
    }
}
