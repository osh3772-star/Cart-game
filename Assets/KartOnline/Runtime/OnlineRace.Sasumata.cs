using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using KartUnity.Courses;
using KartUnity.Game;

namespace KartUnity.Online
{
    public partial class OnlineRace
    {
        // Optional capability: the existing join, state, and grant packet formats
        // stay intact. An older host never grants this item. A mixed room uses the
        // old distribution until every connected peer supports the throw events.
        readonly HashSet<ulong> throwPeers = new HashSet<ulong>();
        readonly HashSet<int> receivedThrows = new HashSet<int>();
        int throwsStarted, throwsConnected, throwsReturned;
        bool AllowThrows
        {
            get
            {
                if (mode != GameMode.Online) return true;
                foreach (ulong id in Net.ConnectedClientsIds)
                    if (id != Net.LocalClientId && !throwPeers.Contains(id)) return false;
                return true;
            }
        }

        void RegisterThrows(CustomMessagingManager m)
        {
            m.RegisterNamedMessageHandler("stick-v1", (sender,r) =>
            {
                if (!AcceptClientMessage("stick-v1",sender) || !r.TryBeginRead(1)) return;
                r.ReadValue(out byte version);
                if (version == 1) throwPeers.Add(sender);
            });
            m.RegisterNamedMessageHandler("stick-use", (sender,r) =>
            {
                if (!AcceptClientMessage("stick-use",sender) || !r.TryBeginRead(2)) return;
                r.ReadValue(out byte slot); r.ReadValue(out byte reverse);
                if (reverse <= 1 && Owns(sender,slot)) HostThrow(slot,reverse == 1);
            });
            m.RegisterNamedMessageHandler("stick-start", (sender,r) =>
            {
                if (!AcceptHostMessage("stick-start",sender) || State != Phase.Racing && State != Phase.Countdown || !r.TryBeginRead(22)) return;
                r.ReadValue(out int id); r.ReadValue(out byte owner); r.ReadValue(out byte driver);
                r.ReadValue(out float station); r.ReadValue(out float lane); r.ReadValue(out float yaw); r.ReadValue(out float time);
                if (owner >= maxSlots || driver >= KartRoster.DriverNames.Length || !ItemClaimInRange(station,lane) ||
                    Mathf.Abs(lane) > 15 || !IsFinite(yaw) || !IsFinite(time) || !receivedThrows.Add(id)) return;
                items.SpawnSasumata(id,owner,driver,station,lane,yaw,time);
            });
            m.RegisterNamedMessageHandler("stick-pop", (sender,r) =>
            {
                if (!AcceptHostMessage("stick-pop",sender) || !r.TryBeginRead(5)) return;
                r.ReadValue(out int id); r.ReadValue(out byte slot);
                if (slot >= maxSlots || !receivedThrows.Remove(id)) return;
                items.RemoveSasumata(id);
                if (State == Phase.Racing && slots[slot].kart) slots[slot].kart.TakeHit(Course03Hit.Sasumata);
            });
        }

        public void RequestSasumata(Course03Drive kart, bool backwards)
        {
            int slot = SlotOf(kart);
            if (slot < 0) return;
            if (IsHost) HostThrow(slot,backwards);
            else ToHost("stick-use", (ref FastBufferWriter w) =>
            {
                w.WriteValueSafe((byte)slot);
                w.WriteValueSafe((byte)(backwards ? 1 : 0));
            });
        }

        // The client may only choose front or rear. The host obtains the position,
        // angle, model and launch time from the kart it already accepted.
        void HostThrow(int slot, bool backwards)
        {
            if (State != Phase.Racing || !HoldsItem(slot,Course03Item.Sasumata)) return;
            ConsumeGrant(slot,Course03Item.Sasumata);
            var s = slots[slot];
            if (s.finished || !TrySlotPose(slot,out float station,out float lane,out _)) return;
            float heading = s.kart ? s.kart.Heading : s.last.heading;
            float yaw = heading + (backwards ? 180f : 0);
            float time = items.now;
            int id = items.ThrowSasumata(slot,s.driver,station,lane,heading,backwards);
            throwsStarted++;
            ToClients("stick-start", (ref FastBufferWriter w) =>
            {
                w.WriteValueSafe(id); w.WriteValueSafe((byte)slot); w.WriteValueSafe((byte)s.driver);
                w.WriteValueSafe(station); w.WriteValueSafe(lane); w.WriteValueSafe(yaw); w.WriteValueSafe(time);
            });
        }

        // One decision per shot. A client renders the same path, but never reports
        // its own choice of victim or applies a second hit from local proximity.
        public bool CheckSasumata(SasumataFlight flight, Vector3 from)
        {
            if (!IsHost || State != Phase.Racing) return false;
            int victim = -1;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < maxSlots; i++)
            {
                var s = slots[i];
                if (!s.Active || s.finished || (s.kart ? s.kart.Protected : s.last.Rescuing)) continue;
                if (!TrySlotPose(i,out _,out _,out var position)) continue;
                float t = flight.Contact(i,position,from);
                if (t < nearest) { nearest = t; victim = i; }
            }
            if (victim < 0) return false;
            throwsConnected++;
            if (flight.Owner == victim) throwsReturned++;
            var kart = slots[victim].kart;
            if (kart) kart.TakeHit(Course03Hit.Sasumata);
            ToClients("stick-pop", (ref FastBufferWriter w) =>
            {
                w.WriteValueSafe(flight.Id); w.WriteValueSafe((byte)victim);
            });
            return true;
        }
    }
}
