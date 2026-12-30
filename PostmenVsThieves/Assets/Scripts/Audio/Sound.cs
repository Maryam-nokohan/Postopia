using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.SceneManagement;

// Plays your files from Assets/Resources/Audio. Creates itself, so no scene setup is needed.
//   Sound.Play("jump")          only you hear it, no direction
//   Sound.At("lunge", where)    comes from a place in the world
//   Sound.Keep("tongue_reel")   a loop: call every frame, it fades out when you stop
public class Sound : MonoBehaviour {
    const float MaxDistance = 45, MusicFade = 1.5f;
    static Sound I;
    static Dictionary<string, List<AudioClip>> sfx, music;

    public static float MusicVolume {
        get => PlayerPrefs.GetFloat("Postopia.MusicVol", .6f);
        set { PlayerPrefs.SetFloat("Postopia.MusicVol", Mathf.Clamp01(value)); PlayerPrefs.Save(); }
    }
    public static float SfxVolume {
        get => PlayerPrefs.GetFloat("Postopia.SfxVol", 1);
        set { PlayerPrefs.SetFloat("Postopia.SfxVol", Mathf.Clamp01(value)); PlayerPrefs.Save(); }
    }

    class Loop { public AudioSource source; public float until; }
    readonly Dictionary<string, Loop> loops = new();
    readonly AudioSource[] pool = new AudioSource[24];
    readonly Dictionary<string, float> lastPlayed = new();
    AudioSource[] songs = new AudioSource[2];
    int next, song; string state = "", matchTrackState = ""; AudioClip matchTrack;
    Transform ears;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() {
        if (I) return;
        var go = new GameObject("Sound");
        DontDestroyOnLoad(go);
        I = go.AddComponent<Sound>();
        go.AddComponent<SoundWatch>();
    }

    void Awake() {
        sfx = Load("Audio/SFX"); music = Load("Audio/Music");
        for (int i = 0; i < pool.Length; i++) pool[i] = NewSource("Sfx");
        for (int i = 0; i < 2; i++) { songs[i] = NewSource("Music"); songs[i].priority = 0; songs[i].volume = 0; }
        ears = new GameObject("Ears").transform; ears.SetParent(transform, false);
        ears.gameObject.AddComponent<AudioListener>();
        // switch off a scene camera's listener as soon as it loads, before Unity complains about two
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => { nextSweep = 0; Ears(null); };
    }
    static Dictionary<string, List<AudioClip>> Load(string folder) {
        var map = new Dictionary<string, List<AudioClip>>();
        foreach (var clip in Resources.LoadAll<AudioClip>(folder)) {
            var id = Regex.Replace(clip.name.ToLowerInvariant(), @"_\d+$", "");
            if (!map.TryGetValue(id, out var list)) map[id] = list = new List<AudioClip>();
            list.Add(clip);
        }
        return map;
    }
    AudioSource NewSource(string n) {
        var go = new GameObject(n); go.transform.SetParent(transform, false);
        var s = go.AddComponent<AudioSource>(); s.playOnAwake = false; s.dopplerLevel = 0;
        return s;
    }
    static void Place(AudioSource s, Vector3? at) {
        s.spatialBlend = at.HasValue ? 1 : 0;
        s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 3; s.maxDistance = MaxDistance;
        if (at.HasValue) s.transform.position = at.Value;
    }
    static AudioClip Pick(Dictionary<string, List<AudioClip>> map, string id) =>
        map != null && map.TryGetValue(id, out var list) ? list[Random.Range(0, list.Count)] : null;

    public static bool Has(string id) => sfx != null && sfx.ContainsKey(id);
    public static void Play(string id) => I?.One(id, null);
    public static void At(string id, Vector3 where) => I?.One(id, where);

    void One(string id, Vector3? at) {
        var clip = Pick(sfx, id);
        if (!clip) return; // placeholder: no file yet
        if (!at.HasValue) { // the same event is often reported twice in one moment
            if (lastPlayed.TryGetValue(id, out var t) && Time.unscaledTime - t < .06f) return;
        }
        lastPlayed[id] = Time.unscaledTime;
        var s = pool[next]; next = (next + 1) % pool.Length;
        s.Stop(); Place(s, at); s.clip = clip; s.volume = SfxVolume;
        s.pitch = id == "footstep" ? Random.Range(.92f, 1.08f) : 1;
        s.Play();
    }

    public static bool Recently(string id) => I && I.lastPlayed.TryGetValue(id, out var t) && Time.unscaledTime - t < .5f;

    public static void Keep(string id, Vector3? where = null) {
        if (!I) return;
        if (!I.loops.TryGetValue(id, out var l)) {
            var clip = Pick(sfx, id);
            if (!clip) return;
            I.loops[id] = l = new Loop { source = I.NewSource("Loop " + id) };
            l.source.clip = clip; l.source.loop = true; l.source.volume = 0;
        }
        Place(l.source, where); l.until = Time.unscaledTime + .2f;
        if (!l.source.isPlaying) l.source.Play();
    }

    // a looping 3D source riding on a car; it leaves with the car
    public static AudioSource Engine(Transform car) {
        var clip = Pick(sfx, "car_engine");
        if (!clip) return null;
        var s = car.gameObject.AddComponent<AudioSource>();
        s.spatialBlend = 1; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 3; s.maxDistance = 25; s.dopplerLevel = 0; s.clip = clip; s.loop = true; s.Play();
        return s;
    }

    void LateUpdate() {
        float dt = Time.unscaledDeltaTime;
        foreach (var l in loops.Values) {
            bool on = Time.unscaledTime < l.until;
            l.source.volume = Mathf.MoveTowards(l.source.volume, on ? SfxVolume : 0, dt * 5);
            if (!on && l.source.volume <= 0 && l.source.isPlaying) l.source.Stop();
        }
        bool muted = SceneManager.GetActiveScene().name == "MainMenu" && PlayerPrefs.GetInt("Postopia.Mute") == 1;
        for (int i = 0; i < 2; i++) {
            var s = songs[i];
            s.volume = Mathf.MoveTowards(s.volume, i == song && !muted ? MusicVolume : 0, dt / MusicFade);
            if (i != song && s.volume <= 0 && s.isPlaying) s.Stop();
        }
    }

    // state: menu, lobby, match, rush, win, lose, draw
    public static void Music(string state) {
        if (!I || I.state == state) return;
        I.state = state;
        if (state == "match" && I.matchTrackState != "rush") I.matchTrack = Pick(music, "match");
        var clip = state == "match" ? I.matchTrack : Pick(music, state);
        if (!clip && state == "lobby") clip = Pick(music, "menu");
        if (!clip && state == "rush") return; // keep the match song
        I.matchTrackState = state;
        var now = I.songs[I.song];
        if (clip && now.clip == clip && now.isPlaying && now.loop) return;
        I.song = 1 - I.song;
        var s = I.songs[I.song];
        s.Stop(); s.clip = clip; s.volume = 0;
        s.loop = state != "win" && state != "lose" && state != "draw";
        if (clip) s.Play();
    }

    // the game switches cameras around, so the listener is ours and follows the view
    float nextSweep;
    public static void Ears(Transform view) {
        if (!I) return;
        if (view) I.ears.SetPositionAndRotation(view.position, view.rotation);
        if (Time.unscaledTime < I.nextSweep) return;
        I.nextSweep = Time.unscaledTime + .25f;
        foreach (var other in FindObjectsOfType<AudioListener>())
            if (other.transform != I.ears && other.enabled) other.enabled = false;
    }
}
