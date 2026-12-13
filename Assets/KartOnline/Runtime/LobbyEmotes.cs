using KartUnity.Audio;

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
        public string line;         // speech bubble (Korean dub)
        public string lineJa;       // speech bubble when Japanese voice is active (Korean text matching JP line)
        public LobbyMotion motion;
        public LobbyFx fx;
        public float seconds;       // length of the motion; a longer voice clip stretches it
        public string[] clips;      // StreamingAssets/lobby-voice/<lang>/<name>.wav, one is picked per press; missing = silent
        public float clipStart;     // seconds skipped at the start of the clip

        public string ActiveLine => KartAudio.IsJapanese && !string.IsNullOrEmpty(lineJa) ? lineJa : line;

        public LobbyEmote(string label, string line, LobbyMotion motion, LobbyFx fx, float seconds, float clipStart, params string[] clips)
            : this(label, line, null, motion, fx, seconds, clipStart, clips) { }

        public LobbyEmote(string label, string line, string lineJa, LobbyMotion motion, LobbyFx fx, float seconds, float clipStart, params string[] clips)
        { this.label = label; this.line = line; this.lineJa = lineJa; this.motion = motion; this.fx = fx; this.seconds = seconds; this.clipStart = clipStart; this.clips = clips; }
    }

    public static class LobbyEmotes
    {
        public const int Keys = 6;
        public const float Cooldown = 1.5f;     // per player, so nobody can spam the room

        // [driver, key]. Mastered, audibly verified dual-language voice cuts live in StreamingAssets/lobby-voice/{ko,ja}/
        // (exported by voice-pack/export_lobby_voice.ps1 from voice-pack/lobby-mastered/).
        static readonly LobbyEmote[,] Table =
        {
            {   // original1: small and timid; no taunt in character, so the strongest real reaction (refusal) takes the slot
                new LobbyEmote("인사", "응!", "왓!", LobbyMotion.Wave, LobbyFx.None, 1.3f, 0f, "original1_lobby_greet"),
                new LobbyEmote("기쁨", "와아~!", "와아~", LobbyMotion.JoyJump, LobbyFx.Sparkle, 1.5f, 0f, "original1_lobby_joy"),
                new LobbyEmote("놀람", "으아?!", "우왓!", LobbyMotion.Startle, LobbyFx.Exclaim, 1.1f, 0f, "original1_lobby_surprise"),
                new LobbyEmote("거부", "싫어! 싫어! 싫어!", null, LobbyMotion.Refuse, LobbyFx.Steam, 2.2f, 0f, "original1_refuse"),
                new LobbyEmote("울먹임", "으으… 으아앙…", "와아……아……", LobbyMotion.Cry, LobbyFx.Tears, 2.0f, 0f, "original1_lobby_cry"),
                new LobbyEmote("먹방 흉내", "(볼 빵빵)", null, LobbyMotion.Puff, LobbyFx.None, 1.8f, 0f, "original1_lobby_puff_01", "original1_lobby_puff_02"),
            },
            {   // original2: friendly greeting, catchphrase on surprise, contented chuckle instead of taunt, photo call before shutter
                new LobbyEmote("인사", "좋은 아침!", "안녕~!", LobbyMotion.Greet, LobbyFx.None, 1.5f, 0f, "original2_lobby_greet"),
                new LobbyEmote("기쁨", "최고야!", "예이~!", LobbyMotion.Cheer, LobbyFx.Sparkle, 1.5f, 0f, "original2_lobby_joy_01", "original2_lobby_joy_02"),
                new LobbyEmote("놀람", "그거잖아!?", null, LobbyMotion.Wonder, LobbyFx.ExclaimQuestion, 1.2f, 0f, "original2_lobby_surprise"),
                new LobbyEmote("흐뭇", "(흐뭇)", null, LobbyMotion.Nod, LobbyFx.Hearts, 1.8f, 0f, "original2_lobby_nod"),
                new LobbyEmote("어떻게든 돼라", "어떻게든 되어라!", null, LobbyMotion.Shout, LobbyFx.Burst, 1.8f, 0f, "original2_lobby_shout"),
                new LobbyEmote("사진 찍기", "찍을게요~!", null, LobbyMotion.Photo, LobbyFx.Flash, 1.8f, 0f, "original2_lobby_photo_01", "original2_lobby_photo_02", "original2_lobby_photo_03"),
            },
            {   // original3: loud and wild; hyper cheer / tongue-trill on joy, distinct "하아?" / snort on taunt, official rap cut
                new LobbyEmote("인사", "야하!", null, LobbyMotion.BigJump, LobbyFx.Sparkle, 1.3f, 0f, "original3_lobby_greet_01", "original3_lobby_greet_02"),
                new LobbyEmote("기쁨", "야하아~!", "푸루루루루!", LobbyMotion.Hyper, LobbyFx.Burst, 1.8f, 0f, "original3_lobby_joy_01", "original3_lobby_joy_02"),
                new LobbyEmote("놀람", "하아?", null, LobbyMotion.Tilt, LobbyFx.Question, 1.1f, 0f, "original3_lobby_surprise"),
                new LobbyEmote("도발", "하아?", null, LobbyMotion.Taunt, LobbyFx.None, 1.8f, 0f, "original3_lobby_taunt_01", "original3_lobby_taunt_02"),
                new LobbyEmote("기합", "이야하!", "우라!", LobbyMotion.Banzai, LobbyFx.Burst, 1.3f, 0f, "original3_lobby_banzai"),
                new LobbyEmote("랩", "(랩 타임)", null, LobbyMotion.Rap, LobbyFx.Notes, 4.25f, 0f, "original3_rap"),
            },
            {   // original4: bossy; sparkle-smug joy, solo whine, iconic commands, playful vocal glide
                new LobbyEmote("인사", "날 봐~!", null, LobbyMotion.SpinShow, LobbyFx.Sparkle, 2.2f, 0f, "original4_lobby_greet"),
                new LobbyEmote("기쁨", "츳, 츳♪", "반짝~♪", LobbyMotion.Smug, LobbyFx.Sparkle, 2.0f, 0f, "original4_lobby_joy_01", "original4_lobby_joy_02"),
                new LobbyEmote("칭얼", "나 위로해 줘!", "위로해!", LobbyMotion.Stomp, LobbyFx.Tears, 1.5f, 0f, "original4_lobby_whine_01"),
                new LobbyEmote("명령", "감싸봐!", "(명령!)", LobbyMotion.Command, LobbyFx.Exclaim, 1.8f, 0f, "original4_lobby_command_01", "original4_lobby_command_02"),
                new LobbyEmote("칭찬해", "날 보고 칭찬해라", null, LobbyMotion.Proud, LobbyFx.Hearts, 1.8f, 0f, "original4_lobby_proud"),
                new LobbyEmote("활공 자랑", "(활공!)", null, LobbyMotion.Glide, LobbyFx.Wind, 2.6f, 0f, "original4_lobby_glide"),
            },
            {   // shisa: earnest and polite ramen assistant; cheerful encouragement takes the taunt slot
                new LobbyEmote("인사", "안녕하세요!", LobbyMotion.Greet, LobbyFx.None, 1.4f, 0f, "shisa_idle_01"),
                new LobbyEmote("기쁨", "최고예요~!", LobbyMotion.Cheer, LobbyFx.Sparkle, 1.5f, 0f, "shisa_win_01"),
                new LobbyEmote("놀람", "어라?!", LobbyMotion.Wonder, LobbyFx.ExclaimQuestion, 1.2f, 0f, "shisa_hit_01"),
                new LobbyEmote("응원", "파이팅!", LobbyMotion.Shout, LobbyFx.Burst, 1.5f, 0f, "shisa_start_01"),
                new LobbyEmote("스승님!", "스승님!", LobbyMotion.JoyJump, LobbyFx.Hearts, 1.6f, 0f, "shisa_item_01"),
                new LobbyEmote("라멘 서빙", "(라멘 뚝딱!)", LobbyMotion.SpinShow, LobbyFx.Sparkle, 1.8f, 0f, "shisa_boost_01"),
            },
        };

        public static LobbyEmote Get(int driver, int key) =>
            Table[UnityEngine.Mathf.Clamp(driver, 0, Table.GetLength(0) - 1), UnityEngine.Mathf.Clamp(key, 0, Keys - 1)];
    }
}
