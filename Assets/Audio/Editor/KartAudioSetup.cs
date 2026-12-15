using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using KartUnity.Audio;

// Automatic audio import optimizer + KartAudioCatalog builder.
// Enforces Unity 6 best practices:
//  - BGM: Streaming + LoadInBackground + Vorbis (0.78) + Stereo
//  - Continuous SFX loops: CompressedInMemory + Vorbis (0.75) + Mono
//  - Stereo jingles/fanfares: CompressedInMemory + Vorbis (0.82) + Stereo
//  - Short one-shots: DecompressOnLoad + ADPCM + Mono (zero-latency playback)
public class KartAudioPostprocessor : AssetPostprocessor
{
    void OnPreprocessAudio()
    {
        if (!assetPath.StartsWith("Assets/Audio/")) return;
        ApplySettings((AudioImporter)assetImporter, assetPath);
    }

    public static void ApplySettings(AudioImporter importer, string path)
    {
        if (!importer) return;
        string file = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
        bool isBgm = path.StartsWith("Assets/Audio/BGM/");
        bool isLoop = !isBgm && file.EndsWith("_loop");
        bool isStereoJingle = !isBgm && (
            file.StartsWith("sfx_race_") ||
            file.StartsWith("sfx_countdown_") ||
            file == "sfx_star_gate" ||
            file == "sfx_ui_start");

        var s = importer.defaultSampleSettings;
        s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;

        if (isBgm)
        {
            importer.forceToMono = false;
            importer.loadInBackground = true;
            importer.ambisonic = false;
            s.loadType = AudioClipLoadType.Streaming;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.78f;
        }
        else if (isLoop)
        {
            // Mastered loop WAVs are already 1-channel mono; keep forceToMono=false so Unity never auto-normalizes headroom away.
            importer.forceToMono = false;
            importer.loadInBackground = false;
            s.loadType = AudioClipLoadType.CompressedInMemory;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.75f;
        }
        else if (isStereoJingle)
        {
            importer.forceToMono = false;
            importer.loadInBackground = false;
            s.loadType = AudioClipLoadType.CompressedInMemory;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.82f;
        }
        else
        {
            // Mastered one-shot WAVs are already 1-channel mono; disable Unity peak normalization to preserve studio mix balance.
            importer.forceToMono = false;
            importer.loadInBackground = false;
            s.loadType = AudioClipLoadType.DecompressOnLoad;
            s.compressionFormat = AudioCompressionFormat.ADPCM;
            s.quality = 0.75f;
        }

        importer.defaultSampleSettings = s;
    }
}

public static class KartAudioSetup
{
    public const string CatalogPath = "Assets/Audio/Resources/KartAudioCatalog.asset";

    [MenuItem("Kart/Audio/Rebuild audio catalog & import settings")]
    public static void Build()
    {
        // 1. Re-apply optimal AudioImporter settings on all clips in Assets/Audio
        string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio" });
        int reimported = 0;
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (!importer) continue;
            KartAudioPostprocessor.ApplySettings(importer, path);
            importer.SaveAndReimport();
            reimported++;
        }

        // 2. Ensure Resources folder & catalog ScriptableObject exist
        if (!AssetDatabase.IsValidFolder("Assets/Audio")) AssetDatabase.CreateFolder("Assets", "Audio");
        if (!AssetDatabase.IsValidFolder("Assets/Audio/Resources")) AssetDatabase.CreateFolder("Assets/Audio", "Resources");

        var catalog = AssetDatabase.LoadAssetAtPath<KartAudioCatalog>(CatalogPath);
        if (!catalog)
        {
            catalog = ScriptableObject.CreateInstance<KartAudioCatalog>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
        }

        AudioClip Bgm(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/BGM/{name}.wav");
        AudioClip Sfx(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/SFX/{name}.wav");

        // BGM (13)
        catalog.bgmMenu = Bgm("bgm_menu");
        catalog.bgmTitleXmas = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/bgm_title_xmas.ogg");
        catalog.bgmLobby = Bgm("bgm_lobby");
        catalog.bgmResults = Bgm("bgm_results");
        catalog.bgmCourses = new AudioClip[11];
        for (int i = 0; i < 11; i++)
            catalog.bgmCourses[i] = Bgm($"bgm_course{i + 1:00}");

        // UI (4)
        catalog.uiClick = Sfx("sfx_ui_click");
        catalog.uiSelect = Sfx("sfx_ui_select");
        catalog.uiStart = Sfx("sfx_ui_start");
        catalog.uiBack = Sfx("sfx_ui_back");

        // Race Flow & Fanfares (7)
        catalog.countdownTick = Sfx("sfx_countdown_tick");
        catalog.countdownGo = Sfx("sfx_countdown_go");
        catalog.raceLap = Sfx("sfx_race_lap");
        catalog.raceFinalLap = Sfx("sfx_race_final_lap");
        catalog.raceFinishWin = Sfx("sfx_race_finish_win");
        catalog.raceFinishLose = Sfx("sfx_race_finish_lose");
        catalog.raceNewRecord = Sfx("sfx_race_new_record");

        // Loops (7)
        catalog.kartEngineLoop = Sfx("sfx_kart_engine_loop");
        catalog.kartDriftLoop = Sfx("sfx_kart_drift_loop");
        catalog.kartOffroadLoop = Sfx("sfx_kart_offroad_loop");
        catalog.kartRocketLoop = Sfx("sfx_kart_rocket_loop");
        catalog.kartGlideLoop = Sfx("sfx_kart_glide_loop");
        catalog.kartSlipstreamLoop = Sfx("sfx_kart_slipstream_loop");
        catalog.itemRouletteLoop = Sfx("sfx_item_roulette_loop");

        // Driving One-Shots (12)
        catalog.kartHop = Sfx("sfx_kart_hop");
        catalog.driftTier1 = Sfx("sfx_drift_tier1");
        catalog.driftTier2 = Sfx("sfx_drift_tier2");
        catalog.driftTier3 = Sfx("sfx_drift_tier3");
        catalog.boostMini = Sfx("sfx_boost_mini");
        catalog.boostPad = Sfx("sfx_boost_pad");
        catalog.startStall = Sfx("sfx_start_stall");
        catalog.kartBump = Sfx("sfx_kart_bump");
        catalog.kartTrick = Sfx("sfx_kart_trick");
        catalog.starGate = Sfx("sfx_star_gate");
        catalog.waterSplash = Sfx("sfx_water_splash");
        catalog.propHit = Sfx("sfx_prop_hit");

        // Items & Combat (11)
        catalog.itemPickup = Sfx("sfx_item_pickup");
        catalog.itemRouletteDone = Sfx("sfx_item_roulette_done");
        catalog.itemBubbleOn = Sfx("sfx_item_bubble_on");
        catalog.itemBubbleBlock = Sfx("sfx_item_bubble_block");
        catalog.itemHoneyDrop = Sfx("sfx_item_honey_drop");
        catalog.itemHoneyHit = Sfx("sfx_item_honey_hit");
        catalog.itemBalloonThrow = Sfx("sfx_item_balloon_throw");
        catalog.itemBalloonHit = Sfx("sfx_item_balloon_hit");
        catalog.itemRocketStart = Sfx("sfx_item_rocket_start");
        catalog.itemCloudCast = Sfx("sfx_item_cloud_cast");
        catalog.itemSpinOut = Sfx("sfx_item_spin_out");

        // Lobby (2)
        catalog.lobbyJoin = Sfx("sfx_lobby_join");
        catalog.lobbyShutter = Sfx("sfx_lobby_shutter");

        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();

        // Audit missing slots
        var missing = new List<string>();
        void Check(string label, AudioClip c) { if (!c) missing.Add(label); }
        Check("bgmMenu", catalog.bgmMenu);
        Check("bgmTitleXmas", catalog.bgmTitleXmas);
        Check("bgmLobby", catalog.bgmLobby);
        Check("bgmResults", catalog.bgmResults);
        for (int i = 0; i < 11; i++) Check($"bgm_course{i + 1:00}", catalog.bgmCourses[i]);
        Check("uiClick", catalog.uiClick); Check("uiSelect", catalog.uiSelect);
        Check("uiStart", catalog.uiStart); Check("uiBack", catalog.uiBack);
        Check("countdownTick", catalog.countdownTick); Check("countdownGo", catalog.countdownGo);
        Check("raceLap", catalog.raceLap); Check("raceFinalLap", catalog.raceFinalLap);
        Check("raceFinishWin", catalog.raceFinishWin); Check("raceFinishLose", catalog.raceFinishLose);
        Check("raceNewRecord", catalog.raceNewRecord);
        Check("kartEngineLoop", catalog.kartEngineLoop); Check("kartDriftLoop", catalog.kartDriftLoop);
        Check("kartOffroadLoop", catalog.kartOffroadLoop); Check("kartRocketLoop", catalog.kartRocketLoop);
        Check("kartGlideLoop", catalog.kartGlideLoop); Check("kartSlipstreamLoop", catalog.kartSlipstreamLoop);
        Check("itemRouletteLoop", catalog.itemRouletteLoop);
        Check("kartHop", catalog.kartHop); Check("driftTier1", catalog.driftTier1);
        Check("driftTier2", catalog.driftTier2); Check("driftTier3", catalog.driftTier3);
        Check("boostMini", catalog.boostMini); Check("boostPad", catalog.boostPad);
        Check("startStall", catalog.startStall); Check("kartBump", catalog.kartBump);
        Check("kartTrick", catalog.kartTrick); Check("starGate", catalog.starGate);
        Check("waterSplash", catalog.waterSplash); Check("propHit", catalog.propHit);
        Check("itemPickup", catalog.itemPickup); Check("itemRouletteDone", catalog.itemRouletteDone);
        Check("itemBubbleOn", catalog.itemBubbleOn); Check("itemBubbleBlock", catalog.itemBubbleBlock);
        Check("itemHoneyDrop", catalog.itemHoneyDrop); Check("itemHoneyHit", catalog.itemHoneyHit);
        Check("itemBalloonThrow", catalog.itemBalloonThrow); Check("itemBalloonHit", catalog.itemBalloonHit);
        Check("itemRocketStart", catalog.itemRocketStart); Check("itemCloudCast", catalog.itemCloudCast);
        Check("itemSpinOut", catalog.itemSpinOut);
        Check("lobbyJoin", catalog.lobbyJoin); Check("lobbyShutter", catalog.lobbyShutter);

        Debug.Log($"KART_AUDIO_READY reimported={reimported} missing={missing.Count}" + (missing.Count > 0 ? " [" + string.Join(", ", missing) + "]" : ""));
        if (Application.isBatchMode) EditorApplication.Exit(missing.Count > 0 ? 1 : 0);
    }
}
