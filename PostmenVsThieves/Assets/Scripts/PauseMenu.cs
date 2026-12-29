using UnityEngine;
// ESC pause menu in the poster style. Online matches keep running behind it.
public partial class Player {
    bool paused, pauseSettings; float quitArmed;
    static float Sensitivity {
        get => PlayerPrefs.GetFloat("Postopia.Sens", 2);
        set { PlayerPrefs.SetFloat("Postopia.Sens", Mathf.Clamp(value, .5f, 6)); PlayerPrefs.Save(); }
    }
    void SetPause(bool on) {
        if (paused == on) return;
        paused = on; pauseSettings = false; quitArmed = 0; Sound.Play(on ? "pause_open" : "pause_close");
        Cursor.lockState = on ? CursorLockMode.None : CursorLockMode.Locked;
    }
    // you stand still, but you still fall
    void PausedIdle() {
        if (onWall || intro) return;
        vy = cc.isGrounded ? -2 : vy - gravity * Time.deltaTime;
        cc.Move(Vector3.up * vy * Time.deltaTime + Arena.Correction(transform.position));
    }
    void PauseGui() {
        var g = Game.I;
        GUI.depth = -100;
        PostArt.Begin(new Color(.03f, .02f, .08f, .65f));
        Color team = IsPostman ? PostArt.Blue : PostArt.Pink;
        PostArt.Sheet(new Rect(500, 90, 672, 780), PostArt.Box, team);
        PostArt.Sheet(new Rect(546, 126, 580, 710), PostArt.Paper, new Color(0, 0, 0, .25f));
        PostArt.Sticker(new Vector2(556, 110), -30); PostArt.Sticker(new Vector2(1118, 110), 30);
        PostArt.Portrait(new Rect(190, 450, 344, 300), false);
        PostArt.Portrait(new Rect(1138, 450, 344, 300), true);
        PostArt.Title(new Rect(546, 150, 580, 120), pauseSettings ? "SETTINGS" : "PAUSED");

        Rect Row(int i) => new Rect(626, 320 + i * 108, 420, 84);
        if (pauseSettings) {
            PostArt.Text(Row(0), $"MOUSE SPEED   {Sensitivity:0.00}", 36, PostArt.Ink);
            if (PostArt.Button(new Rect(626, 428, 200, 84), "-", 52)) Sensitivity -= .25f;
            if (PostArt.Button(new Rect(846, 428, 200, 84), "+", 52)) Sensitivity += .25f;
            if (PostArt.Button(Row(2), "FULL SCREEN   " + (Screen.fullScreen ? "ON" : "OFF"), 32)) Screen.fullScreen = !Screen.fullScreen;
            if (PostArt.Button(new Rect(626, 644, 200, 84), $"MUSIC {Sound.MusicVolume * 100:0}", 26)) Sound.MusicVolume = Sound.MusicVolume > .99f ? 0 : Sound.MusicVolume + .2f;
            if (PostArt.Button(new Rect(846, 644, 200, 84), $"SOUND {Sound.SfxVolume * 100:0}", 26)) Sound.SfxVolume = Sound.SfxVolume > .99f ? 0 : Sound.SfxVolume + .2f;
            if (PostArt.Button(Row(4), "BACK")) pauseSettings = false;
        } else {
            if (PostArt.Button(Row(0), "RESUME")) SetPause(false);
            if (PostArt.Button(Row(1), "SETTINGS")) pauseSettings = true;
            if (PostArt.Button(Row(2), IsServer ? "BACK TO LOBBY" : "HOST PICKS LOBBY", 36, false, g.CanReturnToLobby)) g.ReturnToLobby();
            bool sure = Time.unscaledTime < quitArmed;
            if (PostArt.Button(Row(3), sure ? "SURE? CLICK AGAIN" : "QUIT TO MENU", 36, sure)) {
                if (sure) FindObjectOfType<Boot>().Leave(null);
                else quitArmed = Time.unscaledTime + 3;
            }
        }
        if (!pauseSettings) PostArt.Barcode(new Rect(716, 786, 240, 26));
    }
}
