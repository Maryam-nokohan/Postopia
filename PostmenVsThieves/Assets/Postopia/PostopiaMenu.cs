using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Postopia
{
    public sealed class PostopiaMenu : MonoBehaviour
    {
        [Tooltip("Optional enabled build scene. Leave empty for Stamp Rush.")]
        public string gameScene;
        public static bool IsThief => PlayerPrefs.GetInt("Postopia.Thief") == 1;
        public static bool WideZone => PlayerPrefs.GetInt("Postopia.Wide") == 1;
        public static string PlayerName
        {
            get { string n=PlayerPrefs.GetString("Postopia.Name").Trim(); return n.Length>0 ? n : "PLAYER"; }
        }
        enum Page { Home, Crew, Loadout, Settings, Run, Score, Missing, Play, Solo, Multi, Join, Name, Help, Credits }
        Page page;
        const int W = 1672, H = 941;
        readonly Rect[] rows = {
            new Rect(639,456,365,137), new Rect(635,593,370,71),
            new Rect(633,664,375,82), new Rect(632,746,385,98)
        };
        readonly Texture2D[] strips = new Texture2D[5]; // the fifth is for EXIT
        Texture2D poster;
        AudioSource speaker;
        AudioClip click;
        GUIStyle style;
        bool quiet, still;
        int focus, homeFocus, attempts, score;
        float start, feedback;
        string result;
        Vector2 lastMouse = new Vector2(-100,-100);
        static readonly Color Ink = new Color32(17,16,24,255),
            Paper = new Color32(255,244,226,255), Tape = new Color32(249,248,10,255),
            Blue = new Color32(21,84,206,255), Pink = new Color32(243,36,99,255);
        static readonly Color32 Badge = new Color32(10,10,10,255);
        Color Team => Blue;
        static readonly Rect TutorialRect = new Rect(34,836,300,76);
        static readonly Rect ExitRect = new Rect(1448,836,190,76);
        int Count => page == Page.Home ? 6 : page == Page.Solo || page == Page.Multi || page == Page.Settings ? 4 :
                     page == Page.Run || page == Page.Score || page == Page.Join ? 2 :
                     page == Page.Missing || page == Page.Name || page == Page.Help || page == Page.Credits ? 1 : 3;
        float Scale => Mathf.Min(Screen.width/(float)W, Screen.height/(float)H);
        Vector2 Origin => new Vector2((Screen.width-W*Scale)/2,(Screen.height-H*Scale)/2);
        float Clock => Time.unscaledTime;
        float Marker => Mathf.PingPong((Clock-start)*(WideZone ? 0.88f : 0.58f)*(1+attempts*.07f),1);
        float Radius => WideZone ? .18f : .115f;
        float Target => .30f + ((attempts*37)%41)*.01f;
        string BestKey => "Postopia.Best." + IsThief + WideZone;

        void Awake()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            var cam = gameObject.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Ink;
            cam.cullingMask = 0;
            // the listener comes from Sound, which lives in every scene
            speaker = gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            click = AudioClip.Create("Stamp", 2400, 1, 48000, false);
            var samples = new float[2400];
            for(int i=0;i<samples.Length;i++)
                samples[i] = Mathf.Sin(i*.045f)*.38f*Mathf.Exp(-i/440f);
            click.SetData(samples,0);
            quiet = PlayerPrefs.GetInt("Postopia.Mute") == 1;
            still = PlayerPrefs.GetInt("Postopia.Still") == 1;
            poster = new Texture2D(2,2,TextureFormat.RGBA32,false);
            poster.LoadImage(Resources.Load<TextAsset>("PostopiaPoster").bytes);
            poster.wrapMode = TextureWrapMode.Clamp;
            MakeHighlights();
            if(!string.IsNullOrEmpty(GameMode.Notice)) Show(Page.Play); // tell the player why they are back
        }

        // Reuse the hand-painted ink and perforations. Recolour only the paper.
        void MakeHighlights()
        {
            const int x=625, y=H-846, w=393, h=398;
            Color32[] original = poster.GetPixels32();
            for(int n=0;n<5;n++)
            {
                var pixels = new Color32[w*h];
                for(int j=0;j<h;j++)
                for(int i=0;i<w;i++)
                {
                    int px=x+i, py=H-1-y-j;
                    Color32 c = original[(y+j)*W+px];
                    if(n!=0 && px>=640 && px<1004 && py>452 && py<=598 &&
                       c.g > c.b+38 && c.r > c.b+32 && c.g>80)
                    {
                        float light = Mathf.Clamp01(c.g/245f);
                        c = Color.Lerp(Ink, Paper,light);
                    }
                    if(n!=0 && n<4 && rows[n].Contains(new Vector2(px,py)) &&
                       px>646+4*Mathf.Sin(py*1.2f) && px<999+4*Mathf.Sin(py*.81f) &&
                       py>rows[n].y+3+2*Mathf.Sin(px*.3f) && py<rows[n].yMax-4+2*Mathf.Cos(px*.2f))
                        c = Color.Lerp(Ink,Tape,Mathf.Clamp01(c.g/243f));
                    pixels[j*w+i]=c;
                }
                var t = new Texture2D(w,h,TextureFormat.RGBA32,false);
                t.wrapMode=TextureWrapMode.Clamp;
                t.SetPixels32(pixels);
                t.Apply(false,true);
                strips[n]=t;
            }
            // Blank the name painted on the badge: the player's own name is drawn there.
            for(int px=1484;px<=1640;px++)
            for(int py=(int)(51-(px-1490)*.15f);py<=(int)(120-(px-1490)*.165f);py++)
                original[(H-1-py)*W+px]=Badge;
            poster.SetPixels32(original);
            poster.Apply(false,true);
        }

        void OnDestroy()
        {
            foreach(var t in strips) if(t) Destroy(t);
            if(poster) Destroy(poster);
            if(click) Destroy(click);
        }
        void Tick(float pitch)
        {
            if(quiet) return;
            speaker.pitch=pitch;
            speaker.PlayOneShot(click);
        }
        void Save(string key,bool value)
        {
            PlayerPrefs.SetInt("Postopia."+key,value?1:0);
            PlayerPrefs.Save();
        }
        void Show(Page next)
        {
            if(page==Page.Home) homeFocus=focus;
            page=next;
            focus=page==Page.Home ? homeFocus : 0;
        }
        void Back()
        {
            GameMode.Notice=null;
            Show(page==Page.Solo||page==Page.Multi ? Page.Play : page==Page.Join ? Page.Multi : page==Page.Name ? Page.Settings : Page.Home);
        }
        void Enter(Launch launch)
        {
            if(!Application.CanStreamedLevelBeLoaded(gameScene)) { Show(Page.Missing); return; }
            GameMode.Notice=null;
            GameMode.Next=launch;
            GameMode.Tutorial=false;
            SceneManager.LoadScene(gameScene);
        }
        void OpenTutorial()
        {
            if(Application.CanStreamedLevelBeLoaded("Tutorial")) SceneManager.LoadScene("Tutorial");
            else Show(Page.Missing);
        }
        void StampRush()
        {
            attempts=score=0;
            feedback=0;
            start=Clock;
            Show(Page.Run);
        }
        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
#else
            Application.Quit();
#endif
        }
        void Activate()
        {
            Tick(.84f);
            if(page==Page.Home)
            {
                if(focus==4) Quit();
                else if(focus==5) OpenTutorial();
                else if(focus==0 && string.IsNullOrWhiteSpace(gameScene)) StampRush();
                else Show(focus==0 ? Page.Play : focus==1 ? Page.Help : focus==2 ? Page.Credits : Page.Settings);
                return;
            }
            if(focus==Count-1) { Back(); return; }
            switch(page)
            {
                case Page.Crew: Save("Thief",focus==1); break;
                case Page.Loadout: Save("Wide",focus==1); break;
                case Page.Settings:
                    if(focus==0) Save("Mute",quiet=!quiet);
                    else if(focus==1) Save("Still",still=!still);
                    else Show(Page.Name);
                    break;
                case Page.Play: if(focus==0) Enter(Launch.Single); else Show(Page.Multi); break;
                case Page.Solo:
                    if(focus==0) Enter(Launch.Single);
                    else if(focus==1) GameMode.TeamSize=GameMode.TeamSize%4+1;
                    else GameMode.SmallMap=!GameMode.SmallMap;
                    break;
                case Page.Multi:
                    if(focus==0) Enter(Launch.Host);
                    else if(focus==1) Show(Page.Join);
                    else GameMode.SmallMap=!GameMode.SmallMap;
                    break;
                case Page.Join: if(GameMode.HostIp.Length>0) Enter(Launch.Join); break;
                case Page.Score: StampRush(); break;
                case Page.Run:
                    bool hit=Mathf.Abs(Marker-Target)<=Radius;
                    if(hit) score++;
                    result=hit ? (IsThief ? "SNATCHED!" : "DELIVERED!") : "MISSED!";
                    feedback=Clock+.42f;
                    start=Clock;
                    if(++attempts==10)
                    {
                        PlayerPrefs.SetInt(BestKey,Mathf.Max(score,PlayerPrefs.GetInt(BestKey)));
                        PlayerPrefs.Save();
                        Show(Page.Score);
                    }
                    break;
            }
        }
        Rect ButtonRect(int i) => page==Page.Home ? (i<4 ? rows[i] : i==4 ? ExitRect : TutorialRect) :
            page==Page.Help || page==Page.Credits ? new Rect(537,696,598,80) :
            Count==4 ? new Rect(537,392+98*i,598,80) : new Rect(537,472+104*i,598,83);

        static string Typed(string text,Event e)
        {
            if((e.command||e.control) && e.keyCode==KeyCode.V) return text+GUIUtility.systemCopyBuffer;
            if(e.keyCode==KeyCode.Backspace) return text.Length>0 ? text.Substring(0,text.Length-1) : text;
            return e.command||e.control ? text : text+e.character;
        }
        void TypeName(Event e)
        {
            var clean=new System.Text.StringBuilder();
            foreach(char c in Typed(PlayerPrefs.GetString("Postopia.Name"),e))
                if(clean.Length<12 && (char.IsLetterOrDigit(c) || c==' ' || c=='-' || c=='_')) clean.Append(char.ToUpperInvariant(c));
            PlayerPrefs.SetString("Postopia.Name",clean.ToString());
            PlayerPrefs.Save();
        }
        // the host address is typed straight into the Join page
        void TypeAddress(Event e)
        {
            string ip=Typed(GameMode.HostIp,e);
            var clean=new System.Text.StringBuilder();
            foreach(char c in ip)
                if(clean.Length<45 && (c<128 && char.IsLetterOrDigit(c) || c=='.' || c==':' || c=='-')) clean.Append(c);
            GameMode.HostIp=clean.ToString();
        }

        void Update()
        {
            Vector2 mouse=lastMouse;
            bool up=false,down=false,ok=false,back=false,press=false;
#if ENABLE_INPUT_SYSTEM
            var k=Keyboard.current;
            if(k!=null)
            {
                up=k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame;
                down=k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame;
                ok=k.enterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame;
                back=k.escapeKey.wasPressedThisFrame;
            }
            var m=Mouse.current;
            if(m!=null) { mouse=m.position.ReadValue(); press=m.leftButton.wasPressedThisFrame; }
#elif ENABLE_LEGACY_INPUT_MANAGER
            mouse=Input.mousePosition;
            press=Input.GetMouseButtonDown(0);
            up=Input.GetKeyDown(KeyCode.UpArrow)||Input.GetKeyDown(KeyCode.W);
            down=Input.GetKeyDown(KeyCode.DownArrow)||Input.GetKeyDown(KeyCode.S);
            ok=Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.Space)||Input.GetKeyDown(KeyCode.KeypadEnter);
            back=Input.GetKeyDown(KeyCode.Escape);
#endif
            if(back) { Back(); return; }
            if(page==Page.Join || page==Page.Name) // letters and space are text here
            {
#if ENABLE_INPUT_SYSTEM
                up=k!=null && k.upArrowKey.wasPressedThisFrame;
                down=k!=null && k.downArrowKey.wasPressedThisFrame;
                ok=k!=null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame);
#elif ENABLE_LEGACY_INPUT_MANAGER
                up=Input.GetKeyDown(KeyCode.UpArrow);
                down=Input.GetKeyDown(KeyCode.DownArrow);
                ok=Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter);
#endif
            }
            int old=focus;
            if(mouse!=lastMouse || press)
            {
                lastMouse=mouse;
                var point=(new Vector2(mouse.x,Screen.height-mouse.y)-Origin)/Scale;
                for(int i=0;i<Count;i++)
                    if(ButtonRect(i).Contains(point)) { focus=i; ok|=press; break; }
            }
            if(up||down) focus=(focus+Count+(up?-1:1))%Count;
            if(ok) Activate();
            else if(old!=focus) Tick(1.5f);
        }

        void Box(Rect r,Color color)
        {
            GUI.color=color;
            GUI.DrawTexture(r,Texture2D.whiteTexture);
            GUI.color=Color.white;
        }
        void Label(Rect r,string text,int size,Color color)
        {
            style.fontSize=size;
            style.normal.textColor=color;
            GUI.Label(r,text,style);
        }
        void Panel()
        {
            Box(new Rect(0,0,W,H),new Color(.03f,.02f,.08f,.64f));
            Box(new Rect(478,134,744,724),Team);
            Box(new Rect(464,120,744,724),Ink);
            Box(new Rect(472,128,728,708),Paper);
            Box(new Rect(472,128,728,61),Team);
            Label(new Rect(472,128,728,61),"POSTOPIA",27,Color.white);
            for(int i=0;i<30;i++) Box(new Rect(495+23*i,794,12,4),Ink);
            string title="",note="",a="",b="",c="";
            string map="MAP    "+(GameMode.SmallMap?"SMALL (NO DOWNTOWN)":"FULL CITY");
            int selected=-1;
            switch(page)
            {
                case Page.Crew:
                    title="CREW"; note="Choose your side for the next run.";
                    a="STORK   /   POSTMEN"; b="FROG   /   THIEVES";
                    selected=IsThief?1:0; break;
                case Page.Loadout:
                    title="LOADOUT"; note="A wider target means a faster parcel.";
                    a="PRECISION   /   SLOW"; b="WIDE GRIP   /   FAST";
                    selected=WideZone?1:0; break;
                case Page.Settings:
                    title="SETTINGS"; note="Menu preferences save automatically.";
                    a="MENU SOUND    "+(quiet?"OFF":"ON");
                    b="MENU MOTION    "+(still?"OFF":"ON");
                    c="NAME    "+PlayerName; break;
                case Page.Help:
                    title="HELP"; note="Postmen deliver parcels. Thieves steal them.";
                    string[] help={
                        "STORKS: E peck or snip tongue, R neck snatch.",
                        "FROGS: click to stone, E tongue, run to Garage.",
                        "WASD move     SPACE jump     M map     G throw (frogs)",
                        "TAB inventory     hold Q laptop     ESC pause",
                        "MARA VISION: thieves see postmen through walls.",
                        "COWBOYS: A, D or SPACE as it lights up.",
                        "Right click: wing flap.  Golden Parcel: 6 pts." };
                    for(int i=0;i<help.Length;i++) Label(new Rect(478,384+44*i,716,44),help[i],24,i<2?(i==0?Blue:Pink):Ink);
                    break;
                case Page.Credits:
                    title="CREDITS"; note="Made by";
                    Label(new Rect(478,420,716,80),"MARYAM NOKOHAN",54,Blue);
                    Label(new Rect(478,540,716,80),"REZA NAMVARAN",54,Pink);
                    Label(new Rect(478,620,716,60),"MORVETH STUDIO",40,Ink);
                    break;
                case Page.Play:
                    title="START GAME";
                    note=string.IsNullOrEmpty(GameMode.Notice) ? "F10 during a match brings you back here." : GameMode.Notice;
                    a="SINGLE PLAYER"; b="MULTIPLAYER"; break;
                case Page.Solo:
                    title="SINGLE PLAYER"; note="You play for the "+(IsThief?"THIEVES":"POSTMEN")+". Switch in CREW.";
                    a="START"; b="PLAYERS PER TEAM    "+GameMode.TeamSize; c=map; break;
                case Page.Multi:
                    title="MULTIPLAYER"; note="Pick your side in the crew lobby.";
                    a="HOST"; b="JOIN"; c=map; break;
                case Page.Name:
                    title="YOUR NAME"; note="Type a name, up to 12 characters.";
                    Box(new Rect(537,380,598,66),Ink);
                    Box(new Rect(541,384,590,58),Color.white);
                    Label(new Rect(541,384,590,58),PlayerPrefs.GetString("Postopia.Name")+(Clock%1<.5f?"|":" "),32,Ink); break;
                case Page.Join:
                    title="JOIN"; note="Type or paste the host's IP address.";
                    a="CONNECT";
                    Box(new Rect(537,380,598,66),Ink);
                    Box(new Rect(541,384,590,58),Color.white);
                    Label(new Rect(541,384,590,58),GameMode.HostIp+(Clock%1<.5f?"|":" "),32,Ink); break;
                case Page.Missing:
                    title="SCENE MISSING"; note="Add the game scene to your Build Profile."; break;
                case Page.Run:
                    title="STAMP RUSH";
                    note="Stop the black marker inside the coloured zone.";
                    a=IsThief?"STEAL":"DELIVER";
                    Box(new Rect(537,386,598,37),Ink);
                    Box(new Rect(541,390,590,29),Color.white);
                    Box(new Rect(541+(Target-Radius)*590,390,Radius*1180,29),Team);
                    Box(new Rect(535+Marker*590,376,12,56),Ink);
                    Label(new Rect(490,687,692,67),"PARCEL  "+(attempts+1)+" / 10       SCORE  "+score,32,Ink);
                    if(Clock<feedback) Label(new Rect(490,742,692,43),result,26,Team);
                    break;
                case Page.Score:
                    title=score+" / 10";
                    note=(IsThief?"Stolen":"Delivered")+" parcels     /     Personal best   "+PlayerPrefs.GetInt(BestKey);
                    a="PLAY AGAIN"; break;
            }
            Label(new Rect(480,212,712,95),title,62,Ink);
            Label(new Rect(478,310,716,56),note,26,Ink);
            if(selected>=0) Label(new Rect(480,380,712,62),"EQUIPPED    /    "+(selected==0?a:b),25,Team);
            for(int i=0;i<Count;i++)
            {
                Rect r=ButtonRect(i);
                Box(r,Ink);
                Box(new Rect(r.x+4,r.y+4,r.width-8,r.height-8),focus==i?Tape:Paper);
                Label(r,i==Count-1?"BACK":i==0?a:i==1?b:c,34,Ink);
                if(i==selected) Box(new Rect(r.x+15,r.y+16,10,51),Team);
            }
        }
        // the player's name on the badge, tilted like the painted strip
        void DrawName(float sway)
        {
            const float width=146;
            style.fontStyle=FontStyle.BoldAndItalic;
            style.fontSize=50;
            float wide=style.CalcSize(new GUIContent(PlayerName)).x;
            int size=wide>width ? Mathf.FloorToInt(50*width/wide) : 50;
            Matrix4x4 flat=GUI.matrix;
            GUI.matrix=flat*Matrix4x4.TRS(new Vector3(1563+sway,75,0),Quaternion.Euler(0,0,-9),Vector3.one);
            Label(new Rect(-100,-40,200,80),PlayerName,size,page==Page.Home ? Paper : Color.Lerp(Paper,Ink,.64f));
            GUI.matrix=flat;
            style.fontStyle=FontStyle.Bold;
        }
        void OnGUI()
        {
            if(page==Page.Join && Event.current.type==EventType.KeyDown) { TypeAddress(Event.current); return; }
            if(page==Page.Name && Event.current.type==EventType.KeyDown) { TypeName(Event.current); return; }
            if(Event.current.type!=EventType.Repaint || Scale<=0) return;
            if(style==null) style=new GUIStyle(GUI.skin.label) {
                alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,wordWrap=false };
            Matrix4x4 previous=GUI.matrix;
            GUI.matrix=Matrix4x4.TRS(Origin,Quaternion.identity,new Vector3(Scale,Scale,1));
            GUI.BeginGroup(new Rect(0,0,W,H));
            float pull=still||page!=Page.Home ? 0 : Mathf.Sin(Clock*2.4f);
            GUI.DrawTexture(new Rect(-5+pull*5,0,W+10,H),poster);
            if(page==Page.Home && focus!=0)
                GUI.DrawTexture(new Rect(-5+pull*5+625*(W+10f)/W,448,393*(W+10f)/W,398),strips[Mathf.Min(focus,4)]);
            if(page!=Page.Home) Panel();
            else
            {
                Box(new Rect(ExitRect.x+8,ExitRect.y+8,ExitRect.width,ExitRect.height),Ink);
                Box(ExitRect,Ink);
                Box(new Rect(ExitRect.x+5,ExitRect.y+5,ExitRect.width-10,ExitRect.height-10),focus==4?Tape:Paper);
                Label(ExitRect,"EXIT",44,Ink);
                Box(TutorialRect,Ink);
                Box(new Rect(TutorialRect.x+5,TutorialRect.y+5,TutorialRect.width-10,TutorialRect.height-10),focus==5?Tape:Paper);
                Label(TutorialRect,"TUTORIAL",44,Ink);
            }
            GUI.EndGroup();
            DrawName(pull*5);
            GUI.matrix=previous;
        }
    }
}
