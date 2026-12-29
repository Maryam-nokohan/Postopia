using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

// Menu: PvT > Sound Checklist. Shows every sound slot and adds your files with the right names.
public class SoundChecklist : EditorWindow {
    const string Root = "Assets/Resources/Audio/";
    // what to type into Pixabay for each slot
    static readonly System.Collections.Generic.Dictionary<string, string> Terms = new() {
        { "menu", "funky upbeat loop" },
        { "lobby", "chill waiting loop" },
        { "match", "chase game music" },
        { "rush", "fast tension countdown music" },
        { "win", "victory jingle" },
        { "lose", "game over jingle" },
        { "draw", "short neutral jingle" },
        { "ui_click", "button click" },
        { "pause_open", "menu open" },
        { "pause_close", "menu close" },
        { "inventory_open", "zipper open" },
        { "inventory_close", "zipper close" },
        { "map_open", "paper unfold" },
        { "map_close", "paper fold" },
        { "flag_set", "map pin" },
        { "flag_reached", "checkpoint" },
        { "lobby_change", "pop notification" },
        { "match_start", "game start" },
        { "rush_start", "alarm siren short" },
        { "countdown_tick", "clock tick" },
        { "footstep", "footstep concrete" },
        { "jump", "cartoon jump" },
        { "land", "landing thud" },
        { "teleport", "teleport" },
        { "speed_boost", "speed boost whoosh" },
        { "car_honk", "car horn" },
        { "car_engine", "car engine loop" },
        { "package_pickup", "item pickup" },
        { "package_throw", "throw whoosh" },
        { "package_catch", "catch" },
        { "package_lost", "box drop" },
        { "delivery_done", "success chime" },
        { "delivery_enemy", "fail notification" },
        { "stash_done", "coins reward" },
        { "credits", "coin" },
        { "slingshot_fire", "slingshot" },
        { "dizzy", "cartoon dizzy" },
        { "lunge", "swoosh" },
        { "peck_hit", "cartoon hit" },
        { "tongue_attach", "slurp" },
        { "tongue_miss", "whip miss" },
        { "tongue_reel", "fishing reel" },
        { "reel_tap", "soft click" },
        { "tongue_punch", "punch whoosh" },
        { "punch_hit", "punch impact" },
        { "tongue_steal", "cartoon gulp" },
        { "tongue_break", "rubber snap" },
        { "cowboy_ambush", "western whistle" },
        { "struggle_start", "fight start" },
        { "struggle_loop", "rope stretching" },
        { "struggle_cue", "alert beep" },
        { "struggle_good", "correct answer" },
        { "struggle_bad", "wrong buzzer" },
        { "struggle_win", "success fanfare short" },
        { "struggle_lose", "fail trombone" },
        { "smoke_bomb", "smoke bomb" },
        { "cowboy_stunned", "cartoon bonk" },
        { "claw_play", "claw machine" },
        { "vending_buy", "vending machine" },
        { "prize_take", "item collect" },
        { "use_chips", "chips bag open" },
        { "use_stickygum", "chewing gum" },
        { "use_fakemare", "drinking soda" },
        { "use_phone", "phone dialing" },
        { "use_bubblegum", "bubble gum blow" },
        { "use_energydrink", "can open" },
        { "chips_smoke", "puff of smoke" },
        { "gum_drop", "splat" },
        { "gum_stuck", "sticky squish" },
        { "bubble_shield", "force field on" },
        { "bubble_pop", "bubble pop" },
        { "shoes_on", "magnet clank" },
        { "laptop_open", "laptop open" },
        { "laptop_typing", "keyboard typing" },
        { "hacked", "glitch" },
        { "hacked_loop", "static noise loop" },
        { "signal_restored", "system reboot" },
        { "trace_complete", "radar ping" },
        { "portal_warning", "warning beep" },
        { "portal_open", "portal open" },
        { "portal_loop", "portal hum" },
        { "portal_ambush", "magic vortex" },
        { "ambient_city", "city ambience" },
        { "ambient_underground", "cave ambience" }
    };
    Vector2 scroll; bool missingOnly; string search = "";

    [MenuItem("PvT/Sound Checklist")]
    static void Open() => GetWindow<SoundChecklist>("Sounds").minSize = new Vector2(620, 400);

    static string[] Files(string folder, string id) {
        if (!Directory.Exists(Root + folder)) return new string[0];
        return Directory.GetFiles(Root + folder).Where(f => !f.EndsWith(".meta")
            && Regex.Replace(Path.GetFileNameWithoutExtension(f).ToLowerInvariant(), @"_\d+$", "") == id).ToArray();
    }

    void OnGUI() {
        search = EditorGUILayout.TextField("Search", search);
        missingOnly = EditorGUILayout.Toggle("Only empty slots", missingOnly);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        Section("Music", SoundList.Music);
        Section("SFX", SoundList.Sfx);
        EditorGUILayout.EndScrollView();
    }

    void Section(string folder, (string id, string what)[] list) {
        GUILayout.Label($"{folder}   ({list.Count(e => Files(folder, e.id).Length > 0)} of {list.Length} filled)", EditorStyles.boldLabel);
        foreach (var (id, what) in list) {
            var files = Files(folder, id);
            if (missingOnly && files.Length > 0) continue;
            if (search != "" && (id + what).IndexOf(search, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(files.Length > 0 ? $"✔ {files.Length}" : "—", GUILayout.Width(36));
            GUILayout.Label(id, GUILayout.Width(150));
            GUILayout.Label(what, EditorStyles.miniLabel);
            GUILayout.FlexibleSpace();
            if (files.Length > 0 && GUILayout.Button("Show", GUILayout.Width(50)))
                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<AudioClip>(files[0].Replace('\\', '/')));
            if (Terms.TryGetValue(id, out var term) && GUILayout.Button("Find", GUILayout.Width(45)))
                Application.OpenURL($"https://pixabay.com/{(folder == "Music" ? "music" : "sound-effects")}/search/{System.Uri.EscapeDataString(term)}/");
            if (GUILayout.Button("Add file", GUILayout.Width(70))) Add(folder, id);
            EditorGUILayout.EndHorizontal();
        }
    }

    static void Add(string folder, string id) {
        var from = EditorUtility.OpenFilePanel("Choose audio for " + id, "", "wav,mp3,ogg,aif,aiff");
        if (string.IsNullOrEmpty(from)) return;
        Directory.CreateDirectory(Root + folder);
        var ext = Path.GetExtension(from).ToLowerInvariant();
        var used = Files(folder, id).Select(f => Path.GetFileNameWithoutExtension(f).ToLowerInvariant()).ToList();
        var name = id;
        for (int i = 2; used.Contains(name); i++) name = id + "_" + i;
        File.Copy(from, Root + folder + "/" + name + ext);
        AssetDatabase.Refresh();
        GUIUtility.ExitGUI();
    }
}

// songs stream from disk instead of loading whole into memory
public class SoundImport : AssetPostprocessor {
    void OnPreprocessAudio() {
        if (!assetPath.StartsWith("Assets/Resources/Audio/Music/")) return;
        var importer = (AudioImporter)assetImporter;
        var settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.Streaming;
        importer.defaultSampleSettings = settings;
    }
}
