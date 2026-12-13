using UnityEngine;
using static UnityEngine.Mathf;

namespace KartUnity.Courses
{
    internal enum KartCue
    {
        Hop, Trick, Lift, Land, CleanLanding, Dive, Surface, Brake, Gravel,
        Spark1, Spark2, Spark3, Boost, Launch, Stall, Pickup, Ready, Use, Marker,
        Bump, Rail, Honey, Balloon, Ram, Cloud, Block, Rock, Lantern
    }

    // A single envelope per local player. Most short cues use the small motor;
    // hit and touchdown cues add the heavy motor with a slightly longer tail.
    internal struct KartHaptics
    {
        internal readonly struct Pattern
        {
            public readonly float low, high;
            public readonly int ms, priority;
            public readonly bool echo;
            public Pattern(float low, float high, int ms, int priority = 1, bool echo = false)
            {
                this.low = low;
                this.high = high;
                this.ms = ms;
                this.priority = priority;
                this.echo = echo;
            }
        }

        static Pattern For(KartCue cue)
        {
            switch (cue)
            {
                case KartCue.Hop:          return new Pattern(.05f, .22f, 13);
                case KartCue.Trick:        return new Pattern(.14f, .50f, 34, 4);
                case KartCue.Lift:         return new Pattern(.18f, .30f, 24, 2);
                case KartCue.Land:         return new Pattern(.45f, .23f, 35, 3);
                case KartCue.CleanLanding: return new Pattern(.55f, .45f, 45, 5, true);
                case KartCue.Dive:         return new Pattern(.32f, .17f, 42, 2);
                case KartCue.Surface:      return new Pattern(.10f, .39f, 25, 2);
                case KartCue.Brake:        return new Pattern(.24f, .10f, 20);
                case KartCue.Gravel:       return new Pattern(.10f, .22f, 14);
                case KartCue.Spark1:       return new Pattern(.05f, .25f, 16, 2);
                case KartCue.Spark2:       return new Pattern(.12f, .39f, 23, 2);
                case KartCue.Spark3:       return new Pattern(.20f, .51f, 25, 2, true);
                case KartCue.Boost:        return new Pattern(.42f, .42f, 42, 3);
                case KartCue.Launch:       return new Pattern(.56f, .35f, 55, 4);
                case KartCue.Stall:        return new Pattern(.32f, .50f, 36, 4, true);
                case KartCue.Pickup:       return new Pattern(.05f, .21f, 13);
                case KartCue.Ready:        return new Pattern(.04f, .32f, 20, 2, true);
                case KartCue.Use:          return new Pattern(.17f, .35f, 27, 2);
                case KartCue.Marker:       return new Pattern(.05f, .30f, 18, 2);
                case KartCue.Bump:         return new Pattern(.56f, .41f, 38, 4);
                case KartCue.Rail:         return new Pattern(.31f, .48f, 28, 3);
                case KartCue.Honey:        return new Pattern(.57f, .28f, 55, 6);
                case KartCue.Balloon:      return new Pattern(.42f, .67f, 49, 6, true);
                case KartCue.Ram:          return new Pattern(.86f, .61f, 72, 7, true);
                case KartCue.Cloud:        return new Pattern(.22f, .32f, 29, 5, true);
                case KartCue.Block:        return new Pattern(.08f, .65f, 23, 6, true);
                case KartCue.Rock:         return new Pattern(.78f, .42f, 66, 6);
                case KartCue.Lantern:      return new Pattern(.45f, .66f, 43, 6, true);
                default: return default;
            }
        }

        Pattern current;
        float gain, age;
        public bool Playing => current.ms > 0;

        public bool Start(KartCue cue, float strength, out int ms, out bool echo)
        {
            var next = For(cue);
            ms = 0;
            echo = false;
            if (strength <= 0 || next.ms == 0 || (Playing && next.priority < current.priority)) return false;
            current = next;
            gain = Clamp01(strength);
            age = 0;
            ms = Max(1, RoundToInt(next.ms * gain));
            echo = current.echo;
            return true;
        }

        public int Priority => current.priority;

        public Vector2 Sample(float dt)
        {
            if (!Playing) return Vector2.zero;
            float time = current.ms * .001f;
            float t = age;
            float strength = gain;
            if (current.echo && age >= time + .032f)
            {
                t -= time + .032f;
                strength *= .62f;
            }
            float fade = Clamp01(1 - t / (time * 1.5f));
            var motors = new Vector2(current.low * fade, current.high * fade * fade) * strength;
            age += dt;
            if (age >= time * (current.echo ? 2.5f : 1.5f) + (current.echo ? .032f : 0)) current = default;
            return motors;
        }
    }
}
