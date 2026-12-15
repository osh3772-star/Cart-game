using System;
using Unity.Services.Authentication;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Services.Lobbies;
using Unity.Services.Lobbies.Models;
using UnityEngine;
using KartUnity.Game;

namespace KartUnity.Online
{
    // UGS Lobby backing for the room list (code team). Owns no GameObjects: the
    // OnlineRace that creates it keeps it alive and calls Tick() from Update().
    //   Host:   public lobby + Relay session (the session itself stays private;
    //           only the lobby is listed, so a room is found by name, never by code).
    //   Client: QueryLobbies (free slots only) -> JoinLobby -> JoinOnline(code).
    // The list screen is drawn by the design team's RoomListUI.cs; this file only
    // produces its RoomInfo values and answers its Callbacks (OnlineRace.RoomList.cs).
    public sealed class RoomListService
    {
        const string DataCourse = "course";   // public: stage id, shown in the list
        const string DataHost = "host";       // public: host player name
        const string DataRelay = "relay";     // member-only: Relay join code
        const double HeartbeatEvery = 15.0;   // Lobby drops a silent host after ~30 s
        const int MaxRooms = 25;

        OnlineRace race;
        readonly List<RoomListUI.RoomInfo> rooms = new List<RoomListUI.RoomInfo>();
        int membershipVersion;
        double nextQueryAt;
        double lastHeartbeat = -1000;

        public IReadOnlyList<RoomListUI.RoomInfo> Rooms => rooms;
        public bool Busy { get; private set; }
        public string Error { get; private set; } = "";
        public string LobbyId { get; private set; }
        public bool IsHost { get; private set; }

        public RoomListService(OnlineRace race) { this.race = race; }

        // The service survives a scene change with the room (ResumeRoom): the new
        // OnlineRace takes over the live lobby instead of opening a second one.
        public void Rebind(OnlineRace next) { race = next; }

        public void Tick()
        {
            if (!IsHost || LobbyId == null) return;
            if (Time.realtimeSinceStartupAsDouble - lastHeartbeat < HeartbeatEvery) return;
            lastHeartbeat = Time.realtimeSinceStartupAsDouble;
            _ = HeartbeatAsync();
        }

        async Task HeartbeatAsync()
        {
            try { await LobbyService.Instance.SendHeartbeatPingAsync(LobbyId); }
            catch (Exception e) { Debug.LogWarning("[RoomList] heartbeat failed: " + e.Message); }
        }

        // Host: publish this Relay room as a public lobby. False when the Lobby
        // service is unavailable — the caller keeps the code-only room, so the
        // CLI test path (-kart-relay-host) never depends on Lobby.
        public async Task<bool> CreateRoomAsync(string roomName, string courseId, string relayCode, int maxPlayers, string hostName)
        {
            if (LobbyId != null) return true;
            try
            {
                if (race == null || race.State != OnlineRace.Phase.Lobby) return false;
                var options = new CreateLobbyOptions
                {
                    IsPrivate = false,
                    Data = new Dictionary<string, DataObject>
                    {
                        { DataCourse, new DataObject(DataObject.VisibilityOptions.Public, courseId ?? "course03") },
                        { DataHost, new DataObject(DataObject.VisibilityOptions.Public, hostName ?? "") },
                        { DataRelay, new DataObject(DataObject.VisibilityOptions.Member, relayCode ?? "") },
                    },
                };
                int version = membershipVersion;
                var lobby = await LobbyService.Instance.CreateLobbyAsync(roomName, maxPlayers, options);
                if (version != membershipVersion || race == null)
                {
                    _ = LeaveLobbyAsync(lobby.Id, true);
                    return false;
                }
                LobbyId = lobby.Id; IsHost = true;
                lastHeartbeat = Time.realtimeSinceStartupAsDouble;
                Debug.Log("[RoomList] lobby created id=" + LobbyId + " name=" + roomName);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RoomList] lobby create failed (code-only room continues): " + e.Message);
                return false;
            }
        }

        // Client: refresh the public list (rooms with a free slot, newest first).
        public async Task RefreshAsync()
        {
            if (Busy) return;
            Busy = true; Error = "";
            try
            {
                if (race == null || !await race.SignIn(OnlineRace.Phase.Menu)) { Error = GameLoc.T("온라인 서비스를 쓸 수 없습니다.", "オンラインサービスを利用できません。"); return; }
                var options = new QueryLobbiesOptions
                {
                    Count = MaxRooms,
                    Filters = new List<QueryFilter>
                    {
                        new QueryFilter(QueryFilter.FieldOptions.AvailableSlots, "0", QueryFilter.OpOptions.GT),
                    },
                    Order = new List<QueryOrder> { new QueryOrder(false, QueryOrder.FieldOptions.Created) },
                };
                // One refresh can wait for the previous query. Busy coalesces repeated input.
                double wait = nextQueryAt - Time.realtimeSinceStartupAsDouble;
                if (wait > 0) await Task.Delay((int)Math.Ceiling(wait * 1000));
                if (race == null || race.State != OnlineRace.Phase.Menu) return;
                nextQueryAt = Time.realtimeSinceStartupAsDouble + 1.25;
                var response = await LobbyService.Instance.QueryLobbiesAsync(options);
                rooms.Clear();
                foreach (var lobby in response.Results)
                    if (!string.IsNullOrEmpty(lobby.Id)) rooms.Add(ToInfo(lobby));
                Debug.Log("[RoomList] refresh: " + rooms.Count + " rooms");
            }
            catch (LobbyServiceException e) when (e.Reason == LobbyExceptionReason.RateLimited)
            {
                nextQueryAt = Time.realtimeSinceStartupAsDouble + 2;
                Error = GameLoc.T("요청이 너무 많아요. 잠시 후 다시 시도해 주세요.", "更新が続いています。少し待ってからお試しください。");
            }
            catch (Exception e)
            {
                Error = GameLoc.T("네트워크 연결을 확인하고 다시 시도해 주세요.", "通信環境を確認してもう一度お試しください。");
                Debug.LogWarning("[RoomList] refresh failed: " + e.Message);
            }
            finally { Busy = false; }
        }

        // Client: join the lobby, read its Relay code, then use the existing
        // JoinOnline(code) path. False = stay on the list (Error explains why).
        public async Task<bool> JoinRoomAsync(RoomListUI.RoomInfo room, int generation)
        {
            if (room.Id == null) return false;
            try
            {
                if (race == null || !await race.SignIn() || !race.IsJoiningRoom(generation))
                {
                    Error = GameLoc.T("온라인 서비스에 연결할 수 없습니다.", "オンラインサービスに接続できません。");
                    return false;
                }
                var lobby = await LobbyService.Instance.JoinLobbyByIdAsync(room.Id);
                if (race == null || !race.IsJoiningRoom(generation))
                {
                    _ = LeaveLobbyAsync(lobby.Id, false);
                    return false;
                }
                LobbyId = lobby.Id; IsHost = false;
                if (lobby.Data == null || !lobby.Data.TryGetValue(DataRelay, out var relay) || string.IsNullOrEmpty(relay.Value))
                {
                    Error = GameLoc.T("방 정보를 받지 못했습니다. 다시 시도해 주세요.", "ルーム情報を取得できませんでした。もう一度お試しください。");
                    string id = LobbyId; LobbyId = null; IsHost = false;
                    _ = LeaveLobbyAsync(id, false);
                    return false;
                }
                race.JoinOnline(relay.Value);
                return true;
            }
            catch (Exception e)
            {
                Error = GameLoc.T("방에 참가하지 못했어요. 목록을 다시 확인해 주세요.", "参加できませんでした。一覧を更新してください。");
                Debug.LogWarning("[RoomList] join failed: " + e.Message);
                return false;
            }
        }

        // Host: keep the listed stage in sync when the room course changes.
        public async void UpdateCourseAsync(string courseId)
        {
            if (!IsHost || LobbyId == null || string.IsNullOrEmpty(courseId)) return;
            try
            {
                await LobbyService.Instance.UpdateLobbyAsync(LobbyId, new UpdateLobbyOptions
                {
                    Data = new Dictionary<string, DataObject>
                    {
                        { DataCourse, new DataObject(DataObject.VisibilityOptions.Public, courseId) },
                    },
                });
            }
            catch (Exception e) { Debug.LogWarning("[RoomList] course update failed: " + e.Message); }
        }

        // Leave the lobby (host deletes it, client leaves it). Fire-and-forget:
        // the Relay session teardown in OnlineRace.Leave() never waits on this.
        public void LeaveRoom()
        {
            membershipVersion++;
            string id = LobbyId; bool host = IsHost;
            LobbyId = null; IsHost = false;
            if (id == null) return;
            _ = LeaveLobbyAsync(id, host);
        }

        async Task LeaveLobbyAsync(string id, bool host)
        {
            try
            {
                if (host) await LobbyService.Instance.DeleteLobbyAsync(id);
                else await LobbyService.Instance.RemovePlayerAsync(id, AuthenticationService.Instance.PlayerId);
            }
            catch (Exception e) { Debug.LogWarning("[RoomList] leave failed: " + e.Message); }
        }

        static RoomListUI.RoomInfo ToInfo(Unity.Services.Lobbies.Models.Lobby lobby)
        {
            string course = null, host = "";
            if (lobby.Data != null)
            {
                if (lobby.Data.TryGetValue(DataCourse, out var c)) course = c.Value;
                if (lobby.Data.TryGetValue(DataHost, out var h)) host = h.Value ?? "";
            }
            return new RoomListUI.RoomInfo
            {
                Id = lobby.Id,
                Name = ShortName(lobby.Name),
                HostName = host,
                StageName = CourseCatalog.Find(course ?? "")?.DisplayName,
                Players = lobby.Players != null ? lobby.Players.Count : 0,
                MaxPlayers = lobby.MaxPlayers,
            };
        }

        // RoomListUI draws the name in a 380px row: keep it to 18 chars.
        static string ShortName(string name) =>
            string.IsNullOrEmpty(name) || name.Length <= 18 ? name : name.Substring(0, 18);
    }
}
