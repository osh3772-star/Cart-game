using UnityEngine;
using KartUnity.Courses;

namespace KartUnity.Audio
{
    // Attached to human-driven Course03Drive karts (P1 gets full mix; split-screen P2-P4 get clean attenuated mix).
    // Drives continuous engine, drift, off-road, rocket, sky-glide, slipstream, and item-roulette loops
    // plus state-transition one-shots (drift spark tiers, underwater dive splash, roulette finish, etc.).
    public class KartDriveAudio : MonoBehaviour
    {
        public Course03Drive kart;
        public int driverIndex;
        public int vehicleIndex;
        public bool isPrimaryListener = true; // P1 in single/online/split-screen; secondary split-screen karts mix quieter

        // Per-vehicle timbre base pitch:
        // 0 Basic Kart, 1 Citrus Comet, 2 Berry Mallow, 3 Volt Fin (bike), 4 Honey Bun (scooter), 5 Carrot Cab (pickup), 6 Moon Glider, 7 Pudding Wagon, 8 Star Candy UFO
        static readonly float[] VehicleBasePitch = { 1.00f, 1.05f, 1.08f, 1.18f, 1.28f, 0.80f, 1.03f, 0.90f, 1.0f };

        AudioSource engineSrc, driftSrc, offroadSrc, rocketSrc, glideSrc, slipSrc, rouletteSrc;
        AudioLowPassFilter engineLpf;

        int prevDriftTier;
        bool prevRolling, prevSubmerged;
        float smoothedSpeed;

        public static KartDriveAudio Attach(Course03Drive kart, int driver, int vehicle, bool primary)
        {
            if (!kart || !KartAudio.Enabled) return null;
            var a = kart.gameObject.GetComponent<KartDriveAudio>();
            if (!a) a = kart.gameObject.AddComponent<KartDriveAudio>();
            a.kart = kart;
            a.driverIndex = driver;
            a.vehicleIndex = vehicle;
            a.isPrimaryListener = primary;
            return a;
        }

        void Start()
        {
            if (!KartAudio.Enabled || !kart) { enabled = false; return; }
            var c = KartAudio.Clips;
            if (!c) { enabled = false; return; }

            var hover = kart.body ? kart.body.GetComponentInChildren<Garage.StarDrive>() : null;
            engineSrc = MakeLoop("Loop Engine", hover ? hover.hum : c.kartEngineLoop, out engineLpf);
            driftSrc = MakeLoop("Loop Drift", hover ? hover.chargeLoop : c.kartDriftLoop);
            if (!hover) offroadSrc = MakeLoop("Loop Offroad", c.kartOffroadLoop);
            rocketSrc = MakeLoop("Loop Rocket", c.kartRocketLoop);
            glideSrc = MakeLoop("Loop Glide", c.kartGlideLoop);
            slipSrc = MakeLoop("Loop Slipstream", c.kartSlipstreamLoop);
            rouletteSrc = MakeLoop("Loop Roulette", c.itemRouletteLoop);
        }

        AudioSource MakeLoop(string label, AudioClip clip)
        {
            return MakeLoop(label, clip, out _);
        }

        AudioSource MakeLoop(string label, AudioClip clip, out AudioLowPassFilter lpf)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.loop = true;
            s.playOnAwake = false;
            s.spatialBlend = 0f;
            s.volume = 0f;
            lpf = label == "Loop Engine" ? go.AddComponent<AudioLowPassFilter>() : null;
            if (lpf) lpf.cutoffFrequency = 5500f;
            if (clip) s.Play();
            return s;
        }

        void Update()
        {
            if (!kart || !KartAudio.Enabled) return;
            float dt = Time.deltaTime;
            float sfx = KartAudio.SfxGain * (isPrimaryListener ? 1f : 0.42f);
            float basePitch = VehicleBasePitch[Mathf.Clamp(vehicleIndex, 0, VehicleBasePitch.Length - 1)];

            // 1. Engine purr: smooth pitch and gentle non-fatiguing volume scaling
            float absSpeed = Mathf.Abs(kart.Speed);
            smoothedSpeed = Mathf.Lerp(smoothedSpeed, absSpeed, 1f - Mathf.Exp(-10f * dt));
            float normSpeed = Mathf.Clamp01(smoothedSpeed / Mathf.Max(15f, kart.topSpeed));

            if (engineSrc && engineSrc.clip)
            {
                float targetPitch = basePitch * Mathf.Lerp(0.72f, 1.52f, normSpeed);
                if (kart.Boosting) targetPitch *= 1.12f;
                if (kart.Stalled) targetPitch = basePitch * (0.62f + 0.14f * Mathf.Sin(Time.time * 28f));
                if (kart.Submerged) targetPitch *= 0.86f;
                engineSrc.pitch = Mathf.Lerp(engineSrc.pitch, Mathf.Clamp(targetPitch, 0.5f, 2.1f), 1f - Mathf.Exp(-12f * dt));

                float engineTargetVol = (kart.frozen && kart.raceClock < -3.2f)
                    ? 0.08f
                    : Mathf.Lerp(0.14f, 0.31f, normSpeed) + (kart.Boosting ? 0.06f : 0f);
                if (kart.Rocket) engineTargetVol *= 0.45f; // let rocket jet dominate during rocket candy
                engineSrc.volume = Mathf.MoveTowards(engineSrc.volume, engineTargetVol * sfx, 1.5f * dt);

                if (engineLpf)
                {
                    float targetLpf = kart.Submerged ? 900f : Mathf.Lerp(2600f, 6500f, normSpeed);
                    engineLpf.cutoffFrequency = Mathf.Lerp(engineLpf.cutoffFrequency, targetLpf, 1f - Mathf.Exp(-8f * dt));
                }
            }

            // 2. Drift tire loop + spark tier chimes (Tier 1 Blue, Tier 2 Orange, Tier 3 Pink)
            int tier = kart.DriftTier;
            if (kart.Drifting && tier > prevDriftTier)
            {
                var c = KartAudio.Clips;
                if (tier == 1) KartAudio.PlaySfx(c?.driftTier1, isPrimaryListener ? 0.72f : 0.4f, 1.0f, 0.02f);
                else if (tier == 2) KartAudio.PlaySfx(c?.driftTier2, isPrimaryListener ? 0.78f : 0.45f, 1.05f, 0.02f);
                else if (tier >= 3) KartAudio.PlaySfx(c?.driftTier3, isPrimaryListener ? 0.85f : 0.5f, 1.0f, 0.02f);
            }
            prevDriftTier = kart.Drifting ? tier : 0;

            bool driftAudible = kart.Drifting && !kart.Airborne && absSpeed > 5f && !kart.Spinning;
            if (driftSrc)
            {
                float targetVol = driftAudible ? (0.28f + tier * 0.05f) * sfx : 0f;
                driftSrc.volume = Mathf.MoveTowards(driftSrc.volume, targetVol, 2.2f * dt);
                driftSrc.pitch = 0.90f + tier * 0.10f + normSpeed * 0.12f;
            }

            // 3. Off-road grass/dirt rumble loop
            bool offroad = !kart.Airborne && !kart.Submerged && Mathf.Abs(kart.Lateral) > 5.45f && absSpeed > 3f;
            if (offroadSrc)
            {
                offroadSrc.volume = Mathf.MoveTowards(offroadSrc.volume, offroad ? 0.34f * normSpeed * sfx : 0f, 2.5f * dt);
                offroadSrc.pitch = Mathf.Lerp(0.85f, 1.25f, normSpeed);
            }

            // 4. Rocket Candy thruster loop
            if (rocketSrc)
            {
                rocketSrc.volume = Mathf.MoveTowards(rocketSrc.volume, kart.Rocket ? 0.48f * sfx : 0f, 3.5f * dt);
                rocketSrc.pitch = 1.08f + 0.06f * Mathf.Sin(Time.time * 18f);
            }

            // 5. Sky Gliding wind loop (course08)
            if (glideSrc)
            {
                glideSrc.volume = Mathf.MoveTowards(glideSrc.volume, kart.Gliding ? 0.42f * sfx : 0f, 2.2f * dt);
                glideSrc.pitch = Mathf.Lerp(0.95f, 1.25f, normSpeed);
            }

            // 6. Slipstream wind draft loop
            if (slipSrc)
            {
                float slipAmt = kart.Drafting ? Mathf.Clamp01(0.3f + kart.SlipCharge * 0.7f) : 0f;
                slipSrc.volume = Mathf.MoveTowards(slipSrc.volume, slipAmt * 0.36f * sfx, 3.0f * dt);
                slipSrc.pitch = 0.92f + kart.SlipCharge * 0.35f;
            }

            // 7. Item roulette spin loop + lock chime (supports both Slot 1 and Reserve Slot 2)
            bool rolling = kart.AnyRolling;
            if (rouletteSrc)
            {
                rouletteSrc.volume = rolling ? 0.48f * sfx : 0f;
                rouletteSrc.pitch = 1.05f;
            }
            if (prevRolling && !rolling && (kart.CurrentItem != Course03Item.None || kart.ReserveItem != Course03Item.None))
            {
                KartAudio.PlaySfx(KartAudio.Clips?.itemRouletteDone, isPrimaryListener ? 0.85f : 0.45f, 1f, 0.02f);
            }
            prevRolling = rolling;

            // 8. Underwater transition splash + BGM Low-Pass Filter (course04)
            bool sub = kart.Submerged;
            if (sub != prevSubmerged)
            {
                KartAudio.PlaySfx(KartAudio.Clips?.waterSplash, isPrimaryListener ? 0.85f : 0.45f, sub ? 0.92f : 1.12f, 0.05f);
                if (isPrimaryListener) KartAudio.SetUnderwater(sub);
            }
            prevSubmerged = sub;
        }

        void OnDisable()
        {
            if (isPrimaryListener) KartAudio.SetUnderwater(false);
        }
    }
}
