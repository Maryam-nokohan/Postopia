using UnityEngine;
// Small sounds made in code, so no audio files are needed.
public static class Sfx {
    static AudioClip flap, snip, stretch, chime, bonk, ding;
    const int Rate = 22050;
    static AudioClip Make(float seconds, System.Func<float, float, float> wave) { // wave(time, 0..1)
        var data = new float[(int)(Rate * seconds)];
        for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(wave(i / (float)Rate, i / (float)data.Length), -1, 1);
        var c = AudioClip.Create("sfx", data.Length, 1, Rate, false); c.SetData(data, 0);
        return c;
    }
    static float Tone(float t, float hz) => Mathf.Sin(t * hz * Mathf.PI * 2);
    static float Noise(float t) => Mathf.PerlinNoise(t * 900, .3f) * 2 - 1;
    static void Play(AudioClip c, Vector3 at, float volume = .8f) => AudioSource.PlayClipAtPoint(c, at, volume);

    public static void Flap(Vector3 at) => Play(flap ? flap : flap = Make(.45f, (t, k) => Noise(t) * Mathf.Abs(Mathf.Sin(k * Mathf.PI * 3)) * (1 - k)), at);
    public static void Snip(Vector3 at) => Play(snip ? snip : snip = Make(.18f, (t, k) => (Noise(t * 3) + Tone(t, 2400)) * .5f * (k < .25f || (k > .5f && k < .75f) ? 1 : 0)), at);
    public static void Stretch(Vector3 at) => Play(stretch ? stretch : stretch = Make(.5f, (t, k) => Tone(t, 180 + 420 * k) * (1 - k) * .7f), at);
    public static void Chime(Vector3 at) => Play(chime ? chime : chime = Make(1.1f, (t, k) => Tone(t, k < .2f ? 660 : k < .4f ? 880 : 1320) * (1 - k) * .6f), at, 1);
    public static void Bonk(Vector3 at) => Play(bonk ? bonk : bonk = Make(.25f, (t, k) => Tone(t, 220 - 120 * k) * (1 - k)), at);
    public static void Ding(Vector3 at) => Play(ding ? ding : ding = Make(.35f, (t, k) => Tone(t, 1570) * (1 - k) * (1 - k) * .6f), at);
}
