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
        public string label;        // button text (Korean)
        public string labelJa;      // button text (Japanese)
        public string line;         // speech bubble (Korean dub)
        public string lineJa;       // speech bubble (Japanese dub)
        public LobbyMotion motion;
        public LobbyFx fx;
        public float seconds;       // length of the motion; a longer voice clip stretches it
        public string[] clips;      // StreamingAssets/lobby-voice/<lang>/<name>.wav, one is picked per press; missing = silent
        public float clipStart;     // seconds skipped at the start of the clip

        public string ActiveLabel => KartAudio.IsJapanese && !string.IsNullOrEmpty(labelJa) ? labelJa : label;
        public string ActiveLine => KartAudio.IsJapanese && !string.IsNullOrEmpty(lineJa) ? lineJa : line;

        public LobbyEmote(string label, string labelJa, string line, string lineJa, LobbyMotion motion, LobbyFx fx, float seconds, float clipStart, params string[] clips)
        { this.label = label; this.labelJa = labelJa; this.line = line; this.lineJa = lineJa; this.motion = motion; this.fx = fx; this.seconds = seconds; this.clipStart = clipStart; this.clips = clips; }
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
                new LobbyEmote("인사", "あいさつ", "응!", "フッ！", LobbyMotion.Wave, LobbyFx.None, 1.3f, 0f, "original1_lobby_greet"),
                new LobbyEmote("기쁨", "よろこび", "와아~!", "ふふっ！", LobbyMotion.JoyJump, LobbyFx.Sparkle, 1.5f, 0f, "original1_lobby_joy"),
                new LobbyEmote("놀람", "おどろき", "으아?!", "うわっ！", LobbyMotion.Startle, LobbyFx.Exclaim, 1.1f, 0f, "original1_lobby_surprise"),
                new LobbyEmote("거부", "イヤイヤ", "싫어! 싫어! 싫어!", "イヤ！イヤ！イヤ！", LobbyMotion.Refuse, LobbyFx.Steam, 2.2f, 0f, "original1_refuse"),
                new LobbyEmote("울먹임", "泣き顔", "으으응…", "わあ……あ……", LobbyMotion.Cry, LobbyFx.Tears, 2.0f, 0f, "original1_lobby_cry"),
                new LobbyEmote("먹방 흉내", "もぐもぐ", "(볼 빵빵)", "(ほっぺぷくぷく)", LobbyMotion.Puff, LobbyFx.None, 1.8f, 0f, "original1_lobby_puff_01"),
            },
            {   // original2: friendly greeting, catchphrase on surprise, contented chuckle instead of taunt, photo call before shutter
                new LobbyEmote("인사", "あいさつ", "좋은 아침!", "おはよう〜！", LobbyMotion.Greet, LobbyFx.None, 1.5f, 0f, "original2_lobby_greet"),
                new LobbyEmote("기쁨", "よろこび", "최고야!", "イェーイ！", LobbyMotion.Cheer, LobbyFx.Sparkle, 1.5f, 0f, "original2_lobby_joy_01", "original2_lobby_joy_02"),
                new LobbyEmote("놀람", "おどろき", "그거잖아!?", "あれじゃない！？", LobbyMotion.Wonder, LobbyFx.ExclaimQuestion, 1.2f, 0f, "original2_lobby_surprise"),
                new LobbyEmote("흐뭇", "ほっこり", "(흐뭇)", "(ほっこり)", LobbyMotion.Nod, LobbyFx.Hearts, 1.8f, 0f, "original2_lobby_nod"),
                new LobbyEmote("어떻게든 돼라", "なんとかなれ", "어떻게든 되어라!", "なんとかなれー！", LobbyMotion.Shout, LobbyFx.Burst, 1.8f, 0f, "original2_lobby_shout"),
                new LobbyEmote("사진 찍기", "写真", "찍을게요~!", "撮りま〜す！", LobbyMotion.Photo, LobbyFx.Flash, 1.8f, 0f, "original2_lobby_photo_01", "original2_lobby_photo_02", "original2_lobby_photo_03"),
            },
            {   // original3: loud and wild; hyper cheer / tongue-trill on joy, distinct "하아?" / snort on taunt, official rap cut
                new LobbyEmote("인사", "あいさつ", "야하!", "ヤハ！", LobbyMotion.BigJump, LobbyFx.Sparkle, 1.3f, 0f, "original3_lobby_greet_01", "original3_lobby_greet_02"),
                new LobbyEmote("기쁨", "よろこび", "야하아~!", "プルルルル！", LobbyMotion.Hyper, LobbyFx.Burst, 1.8f, 0f, "original3_lobby_joy_01", "original3_lobby_joy_02"),
                new LobbyEmote("놀람", "おどろき", "하아?", "ハァ？", LobbyMotion.Tilt, LobbyFx.Question, 1.1f, 0f, "original3_lobby_surprise"),
                new LobbyEmote("도발", "ちょうはつ", "하아?", "ハァ？", LobbyMotion.Taunt, LobbyFx.None, 1.8f, 0f, "original3_lobby_taunt_01", "original3_lobby_taunt_02"),
                new LobbyEmote("기합", "きあい", "이야하!", "ウラ！", LobbyMotion.Banzai, LobbyFx.Burst, 1.3f, 0f, "original3_lobby_banzai"),
                new LobbyEmote("랩", "ラップ", "(랩 타임)", "(ラップタイム)", LobbyMotion.Rap, LobbyFx.Notes, 4.25f, 0f, "original3_rap"),
            },
            {   // original4: bossy; sparkle-smug joy, solo whine, iconic commands, playful vocal glide
                new LobbyEmote("인사", "あいさつ", "날 봐~!", "ボクを見て〜！", LobbyMotion.SpinShow, LobbyFx.Sparkle, 2.2f, 0f, "original4_lobby_greet"),
                new LobbyEmote("기쁨", "よろこび", "츳, 츳♪", "キラッ♪", LobbyMotion.Smug, LobbyFx.Sparkle, 2.0f, 0f, "original4_lobby_joy_01", "original4_lobby_joy_02"),
                new LobbyEmote("칭얼", "あまえ", "나 위로해 줘!", "なぐさめて！", LobbyMotion.Stomp, LobbyFx.Tears, 1.5f, 0f, "original4_lobby_whine_01"),
                new LobbyEmote("명령", "めいれい", "감싸봐!", "(めいれい！)", LobbyMotion.Command, LobbyFx.Exclaim, 1.8f, 0f, "original4_lobby_command_01", "original4_lobby_command_02"),
                new LobbyEmote("칭찬해", "ほめて", "날 보고 칭찬해라", "ボクを見てほめろ", LobbyMotion.Proud, LobbyFx.Hearts, 1.8f, 0f, "original4_lobby_proud"),
                new LobbyEmote("활공 자랑", "かっくう", "(활공!)", "(かっくう！)", LobbyMotion.Glide, LobbyFx.Wind, 2.6f, 0f, "original4_lobby_glide"),
            },
            {   // shisa: earnest and polite ramen assistant; cheerful encouragement takes the taunt slot
                new LobbyEmote("부르기", "あいさつ", "저기요!", "お疲れ様でーす！", LobbyMotion.Greet, LobbyFx.None, 2.2f, 0f, "shisa_idle_01"),
                new LobbyEmote("기쁨", "よろこび", "열심히 했거든요!", "頑張りました！", LobbyMotion.Cheer, LobbyFx.Sparkle, 1.9f, 0f, "shisa_win_01"),
                new LobbyEmote("놀람", "おどろき", "뜨거워!", "聞いてないです！", LobbyMotion.Wonder, LobbyFx.ExclaimQuestion, 1.6f, 0f, "shisa_wonder_01"),
                new LobbyEmote("대답", "お返事", "네!", "はーい！", LobbyMotion.Shout, LobbyFx.Burst, 1.2f, 0f, "shisa_start_01"),
                new LobbyEmote("잘 먹었습니다", "お師匠", "맛있게 잘 먹었습니다!", "お師匠！", LobbyMotion.JoyJump, LobbyFx.Hearts, 1.6f, 0f, "shisa_master_01"),
                new LobbyEmote("라멘 사랑", "ラーメン", "로의 라멘 너무너무 좋아해요!", "郎のラーメンが好きなんです！", LobbyMotion.SpinShow, LobbyFx.Sparkle, 2.6f, 0f, "shisa_ramen_01"),
            },
        };

        public static LobbyEmote Get(int driver, int key) =>
            Table[UnityEngine.Mathf.Clamp(driver, 0, Table.GetLength(0) - 1), UnityEngine.Mathf.Clamp(key, 0, Keys - 1)];
    }
}
