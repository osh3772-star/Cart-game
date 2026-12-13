using KartUnity.Audio;

namespace KartUnity.Game
{
    // Central Korean / Japanese localization helper backed by KartAudio.VoiceLang.
    public static class GameLoc
    {
        public static bool IsJa => KartAudio.IsJapanese;
        public static string Lang => KartAudio.VoiceLang;
        public static string T(string ko, string ja) => IsJa ? ja : ko;
    }
}
