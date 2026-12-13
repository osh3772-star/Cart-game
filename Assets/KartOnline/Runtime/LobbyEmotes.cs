namespace KartUnity.Online
{
    // Waiting-room interaction keys (design: LOBBY_INTERACTIONS.md, summary in docs/lobby-interactions.md).
    // Each character has six keys: four shared slots (greet, joy, surprise, taunt) and two of its own. A slot a
    // character would never do is replaced by its closest real reaction, and the button says so (original1 "거부").
    // Lines in parentheses are actions, not spoken lines: no confirmed line exists for them.
    // The models have no skeleton, so every motion moves the whole pilot (hop, spin, tilt, squash, tremble, glide)
    // and an effect plus a speech bubble carries the rest. The phone page keeps its own ko/ja copy of the labels
    // (StreamingAssets/course03-controller/lobby.js): keep the key order of both tables the same.
    public enum LobbyMotion
    {
        Wave, JoyJump, Startle, Refuse, Cry, Puff,
        Greet, Cheer, Wonder, Nod, Shout, Photo,
        BigJump, Hyper, Tilt, Taunt, Banzai, Rap,
        SpinShow, Smug, Stomp, Command, Proud, Glide,
    }

    public enum LobbyFx { None, Sparkle, Exclaim, Question, ExclaimQuestion, Tears, Notes, Flash, Hearts, Steam, Burst, Wind }

    public sealed class LobbyEmote
    {
        public string label;        // button text
        public string line;         // speech bubble
        public LobbyMotion motion;
        public LobbyFx fx;
        public float seconds;       // length of the motion; a longer voice clip stretches it
        public string[] clips;      // StreamingAssets/lobby-voice/<name>.wav, one is picked per press; a missing file = silent
        public float clipStart;     // seconds skipped at the start of the clip

        public LobbyEmote(string label, string line, LobbyMotion motion, LobbyFx fx, float seconds, float clipStart, params string[] clips)
        { this.label = label; this.line = line; this.motion = motion; this.fx = fx; this.seconds = seconds; this.clipStart = clipStart; this.clips = clips; }
    }

    public static class LobbyEmotes
    {
        public const int Keys = 6;
        public const float Cooldown = 1.5f;     // per player, so nobody can spam the room

        // [driver, key]. Voice clips are the voice pack's cuts named by character: see voice-pack/INDEX_voice.md.
        static readonly LobbyEmote[,] Table =
        {
            {   // original1: small and timid; no taunt in character, so the strongest real reaction (refusal) takes the slot
                new LobbyEmote("인사", "왓", LobbyMotion.Wave, LobbyFx.None, 1.3f, 0f, "original1_idle_01"),
                new LobbyEmote("기쁨", "와아~", LobbyMotion.JoyJump, LobbyFx.Sparkle, 1.5f, 0f, "original1_win_01"),
                new LobbyEmote("놀람", "왓!", LobbyMotion.Startle, LobbyFx.Exclaim, 1.0f, 0f, "original1_hit_01"),
                new LobbyEmote("거부", "싫어! 싫어! 싫어!", LobbyMotion.Refuse, LobbyFx.Steam, 1.6f, 0f, "original1_refuse"),   // line not cut from the pack yet
                new LobbyEmote("울먹임", "와아……아……", LobbyMotion.Cry, LobbyFx.Tears, 2.2f, 0f, "original1_lose_01"),
                new LobbyEmote("먹방 흉내", "(볼 빵빵)", LobbyMotion.Puff, LobbyFx.None, 1.8f, 0f, "original1_item_01"),
            },
            {   // original2: the catchphrase answers both greet and surprise; a contented nod replaces the taunt
                new LobbyEmote("인사", "이거 그거잖아!", LobbyMotion.Greet, LobbyFx.None, 1.5f, 0f, "original2_idle_01"),
                new LobbyEmote("기쁨", "최고야!", LobbyMotion.Cheer, LobbyFx.Sparkle, 1.5f, 0f, "original2_win_01"),
                new LobbyEmote("놀람", "그거잖아!?", LobbyMotion.Wonder, LobbyFx.ExclaimQuestion, 1.2f, 0f, "original2_idle_01"),
                new LobbyEmote("흐뭇", "(흐뭇)", LobbyMotion.Nod, LobbyFx.Hearts, 1.9f, 0f, "original2_idle_02"),
                new LobbyEmote("어떻게든 돼라", "어떻게든 되어라!", LobbyMotion.Shout, LobbyFx.Burst, 1.6f, 0f, "original2_start_01"),
                new LobbyEmote("사진 찍기", "(찰칵)", LobbyMotion.Photo, LobbyFx.Flash, 1.8f, 0f, "original2_item_01"),
            },
            {   // original3: loud; surprise and taunt share "하아?"
                new LobbyEmote("인사", "야하!", LobbyMotion.BigJump, LobbyFx.Sparkle, 1.3f, 0f, "original3_idle_01"),
                new LobbyEmote("기쁨", "푸루루루루!", LobbyMotion.Hyper, LobbyFx.Burst, 1.6f, 0f, "original3_boost_01", "original3_boost_02"),
                new LobbyEmote("놀람", "하아?", LobbyMotion.Tilt, LobbyFx.Question, 1.1f, 0f, "original3_hit_01"),
                new LobbyEmote("도발", "하아?", LobbyMotion.Taunt, LobbyFx.None, 1.8f, 0f, "original3_hit_01"),
                new LobbyEmote("기합", "우라!", LobbyMotion.Banzai, LobbyFx.Burst, 1.3f, 0f, "original3_start_01"),
                new LobbyEmote("랩", "(랩 타임)", LobbyMotion.Rap, LobbyFx.Notes, 3.2f, 0f, "original3_rap"),   // cut from the movie soundtrack: still to do
            },
            {   // original4: bossy; whining takes the surprise slot, an order takes the taunt slot
                new LobbyEmote("인사", "날 봐~", LobbyMotion.SpinShow, LobbyFx.Sparkle, 1.6f, 0f, "original4_idle_01", "original4_idle_02"),
                new LobbyEmote("기쁨", "헤헷", LobbyMotion.Smug, LobbyFx.Sparkle, 1.5f, .95f, "original4_win_01"),   // second half of the clip
                new LobbyEmote("칭얼", "(칭얼칭얼)", LobbyMotion.Stomp, LobbyFx.Tears, 1.5f, 0f, "original4_lose_01"),
                new LobbyEmote("명령", "(명령!)", LobbyMotion.Command, LobbyFx.Exclaim, 1.5f, 0f, "original4_overtake_01"),
                new LobbyEmote("칭찬해", "날 보고 칭찬해라", LobbyMotion.Proud, LobbyFx.Hearts, 1.8f, 0f, "original4_item_01"),
                new LobbyEmote("활공 자랑", "(활공!)", LobbyMotion.Glide, LobbyFx.Wind, 2.6f, 0f, "original4_boost_01", "original4_boost_02"),
            },
        };

        public static LobbyEmote Get(int driver, int key) =>
            Table[UnityEngine.Mathf.Clamp(driver, 0, 3), UnityEngine.Mathf.Clamp(key, 0, Keys - 1)];
    }
}
