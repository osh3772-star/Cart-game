using UnityEngine;

namespace KartUnity.Audio
{
    [CreateAssetMenu(fileName = "KartAudioCatalog", menuName = "Kart/Audio Catalog")]
    public class KartAudioCatalog : ScriptableObject
    {
        [Header("BGM (13 Bespoke Tracks)")]
        public AudioClip bgmMenu;
        public AudioClip bgmTitleXmas; // Christmas title variant only (full-illustration title background)
        public AudioClip bgmLobby;
        public AudioClip bgmResults;
        public AudioClip[] bgmCourses = new AudioClip[11]; // index 0 = course01 .. index 10 = course11

        [Header("UI SFX")]
        public AudioClip uiClick;
        public AudioClip uiSelect;
        public AudioClip uiStart;
        public AudioClip uiBack;

        [Header("Race Flow & Fanfares")]
        public AudioClip countdownTick;
        public AudioClip countdownGo;
        public AudioClip raceLap;
        public AudioClip raceFinalLap;
        public AudioClip raceFinishWin;
        public AudioClip raceFinishLose;
        public AudioClip raceNewRecord;

        [Header("Continuous Driving & Item Loops")]
        public AudioClip kartEngineLoop;
        public AudioClip kartDriftLoop;
        public AudioClip kartOffroadLoop;
        public AudioClip kartRocketLoop;
        public AudioClip kartGlideLoop;
        public AudioClip kartSlipstreamLoop;
        public AudioClip itemRouletteLoop;

        [Header("Driving One-Shots")]
        public AudioClip kartHop;
        public AudioClip driftTier1;
        public AudioClip driftTier2;
        public AudioClip driftTier3;
        public AudioClip boostMini;
        public AudioClip boostPad;
        public AudioClip startStall;
        public AudioClip kartBump;
        public AudioClip kartTrick;
        public AudioClip starGate;
        public AudioClip waterSplash;
        public AudioClip propHit;

        [Header("Items & Combat")]
        public AudioClip itemPickup;
        public AudioClip itemRouletteDone;
        public AudioClip itemBubbleOn;
        public AudioClip itemBubbleBlock;
        public AudioClip itemHoneyDrop;
        public AudioClip itemHoneyHit;
        public AudioClip itemBalloonThrow;
        public AudioClip itemBalloonHit;
        public AudioClip itemRocketStart;
        public AudioClip itemCloudCast;
        public AudioClip itemSpinOut;

        [Header("Lobby Polish")]
        public AudioClip lobbyJoin;
        public AudioClip lobbyShutter;

        public AudioClip GetCourseBgm(string courseId)
        {
            if (bgmCourses == null || bgmCourses.Length == 0) return null;
            if (!string.IsNullOrEmpty(courseId) && courseId.StartsWith("course") &&
                int.TryParse(courseId.Substring(6), out int num))
            {
                // Valid course number: out-of-range or missing (null) slot returns null, not course01.
                return num >= 1 && num <= bgmCourses.Length ? bgmCourses[num - 1] : null;
            }
            // Unparseable/empty courseId: keep legacy fallback to course01.
            return bgmCourses[0];
        }
    }
}
