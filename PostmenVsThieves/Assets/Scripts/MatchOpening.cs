using UnityEngine;

// Local presentation only. The server's existing intro window controls both shots.
public class MatchOpening : MonoBehaviour {
    public Camera View { get; private set; }
    Cast[] birds, frogs;
    Vector3 office, garage;
    const float Spacing = 1.43f;
    static float Ramp(float t, float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));
    static Vector3 V(float x, float y, float z) => new(x,y,z);

    public void Begin(FrogVisual visual, int postCount, int thiefCount) {
        View = gameObject.AddComponent<Camera>();
        View.depth = 100;
        View.nearClipPlane = .045f;
        View.cullingMask &= ~(1 << 31);
        View.fieldOfView = 32;
        var fill = gameObject.AddComponent<Light>();
        fill.type = LightType.Point; fill.range = 13; fill.intensity = 2.45f;
        fill.color = new Color(1,.88f,.78f);
        office = Game.Mark("PostOffice"); garage = Game.Mark("Garage");
        office.y = garage.y = 0;
        Cast[] Spawn(int count, bool post, Vector3 origin) {
            var team = new Cast[count];
            var turn = Quaternion.Euler(0, post ? 90 : -90, 0);
            for (int i = 0; i < count; i++) {
                var pos = origin + turn * Vector3.right * ((i - (count-1)*.5f)*Spacing);
                var actor = visual.Prop(pos, post ? 90 : -90, post);

                team[i] = new Cast(actor, i, post);
            }
            return team;
        }
        birds = Spawn(postCount, true, office);
        frogs = Spawn(thiefCount, false, garage);
    }

    void OnDestroy() {
        if (birds != null) foreach (var a in birds) if (a.root) Destroy(a.root.gameObject);
        if (frogs != null) foreach (var a in frogs) if (a.root) Destroy(a.root.gameObject);
    }

    public void Sample(float elapsed) {
        float t = Mathf.Clamp01(elapsed / Game.Intro) * (birds.Length > 0 && frogs.Length > 0 ? 7 : 3.5f);
        bool post = birds.Length > 0 && (t < 3.5f || frogs.Length == 0);
        if (!post && birds.Length > 0) t -= 3.5f;
        var team = post ? birds : frogs;
        for (int i = 0; i < team.Length; i++) {
            if (post) team[i].Pack(t - i*.055f);
            else team[i].Mischief(t);
        }
        var focus = (post ? office : garage) + Vector3.up * (post ? 1.13f : .98f);
        float k = Ramp(t,0,3.5f), distance = Mathf.Max(4.15f,team.Length*Spacing/(2*View.aspect*Mathf.Tan(View.fieldOfView*Mathf.Deg2Rad*.5f))+.7f);
        transform.position = focus + Quaternion.Euler(0,post?90:-90,0)*V((k-.5f)*1.95f,post ? 1.65f-1.22f*k : .54f-.53f*k,distance+.68f*(1-k));
        transform.LookAt(focus);
    }

    class Cast {
        public readonly Transform root;
        readonly HandAnim hands;
        readonly StorkAnim bird;
        readonly FrogMouth mouth;
        readonly int slot;
        readonly Vector3 home;
        readonly Quaternion facing;
        Transform parcel, can, chips, extra, lid, flapL, flapR;
        Slingshot sling;
        LineRenderer tongue;
        bool fired;
        public Cast(GameObject actor, int index, bool post) {
            slot = index;
            root = actor.transform;
            home = root.position; facing = root.rotation;
            hands = actor.GetComponentInChildren<HandAnim>();
            if (post) {
                bird = actor.GetComponentInChildren<StorkAnim>();
                parcel = Pv.Make("Package",root,Vector3.zero,.49f,true).transform;
                lid = Fx.Block(PrimitiveType.Cube,root,Vector3.zero,V(.44f,.01f,.32f),new Color(.21f,.105f,.055f),null).transform;
                Transform Flap() => Fx.Block(PrimitiveType.Cube,root,Vector3.zero,V(.122f,.015f,.32f),new Color(.73f,.43f,.18f),null).transform;
                flapL = Flap(); flapR = Flap();
                can = Pv.Make("CanMare",root,Vector3.zero,.26f).transform;
                chips = Pv.Make("ChipsCheese",root,Vector3.zero,.32f).transform;
                return;
            }
            mouth = actor.GetComponent<FrogMouth>();
            if (slot == 0) {
                var fork = new GameObject("Sling");
                fork.transform.SetParent(root,false);
                fork.transform.localScale = Vector3.one * 1.75f;
                sling = Slingshot.Create(fork,root,root,false);
                fork.SetActive(false);
            } else if (slot == 1) {
                chips = Pv.Make("ChipsCheese",root,Vector3.zero,.4f).transform;
                extra = Fx.Block(PrimitiveType.Sphere,root,Vector3.zero,V(.12f,.037f,.097f),new Color(1,.65f,.04f),null).transform;
                lid = Fx.Block(PrimitiveType.Cube,root,Vector3.zero,V(.23f,.04f,.045f),new Color(.96f,.36f,.03f),null).transform;
            } else if (slot == 2) {
                extra = Fx.Block(PrimitiveType.Sphere,root,Vector3.zero,Vector3.zero,Player.GumPink,null).transform;
            } else {
                tongue = Fx.Circle(root,.1f,.075f,new Color(1,.19f,.4f));
                tongue.loop = false; tongue.numCapVertices = 6;
            }
        }
        Transform counter;
        public void Pack(float t) {
            float approach = Ramp(t,0,.76f+.04f*slot);
            float spring = Mathf.Sin(Mathf.PI*approach);
            float hop = slot == 2 ? .2f*spring : 0;
            root.position = home + facing * V((slot-1.5f)*.22f*spring,hop,-2.25f*(1-approach));
            bird.Set(approach < .99f ? 4+slot*.65f : 0,true);
            float raise = Ramp(t,2.75f,3.13f);
            float sway = Mathf.Sin((t-.88f)*Mathf.PI/.93f) * Ramp(t,.7f,1.1f)*(1-raise);
            root.rotation = facing * Quaternion.Euler(0,(slot%2==0?1:-1)*sway*(slot+1)*4,0);
            var centre = V((slot-1.5f)*.065f*raise,1.03f+(.1f+.05f*slot)*raise+.025f*Mathf.Sin(8*t+slot),.46f);
            parcel.localPosition = centre;
            lid.localPosition = centre + Vector3.up*.18f;
            lid.gameObject.SetActive(raise<.45f);
            for (int sign=-1; sign<=1; sign+=2) {
                var flap = sign < 0 ? flapL : flapR;
                flap.localRotation = Quaternion.Euler(0,0,sign*Mathf.Lerp(39,180,raise));
                flap.localPosition = lid.localPosition + Vector3.right*(sign*.216f) + flap.localRotation*Vector3.right*(sign*.061f);
                flap.gameObject.SetActive(raise<.98f);
            }
            if (!counter) {
                counter = Fx.Block(PrimitiveType.Cube,root,Vector3.zero,V(1.38f,.79f,.46f),new Color(.14f,.23f,.38f),null).transform;
                Fx.Block(PrimitiveType.Cube,counter,V(0,.5f,0),V(1,.05f,1),Color.cyan,null);
            }

            counter.SetPositionAndRotation(home+facing*V(0,.395f,.52f),facing);
            Vector3 Pick(Transform item,int side,int order) {
                float clock = t-.88f-order*.93f;
                var grip = centre + V(side*.25f,0,0);
                var shelf = root.InverseTransformPoint(home+facing*V(side*.49f,side>0?.95f:.98f,.51f));
                float arc = Ramp(clock,.16f,.8f);
                if (slot == 1) arc *= arc;
                if (slot == 3) arc = Mathf.Sqrt(arc);
                var pos = Vector3.Lerp(shelf,centre+V(side*.08f,.02f,0),arc)
                    + Vector3.up * (Mathf.Sin(arc*Mathf.PI)*(.45f+.045f*slot));
                item.localPosition = pos;
                item.localRotation = Quaternion.Euler(0,180,side*(slot==2 ? 320 : 22)*Mathf.Sin(arc*Mathf.PI));
                item.gameObject.SetActive(arc<.92f);
                return Vector3.Lerp(grip,pos+V(.07f*side,0,-.05f),Ramp(clock,-.08f,.16f)*(1-Ramp(clock,.7f,.92f)));
            }
            hands.Reach(Pick(can,1,slot%2),Pick(chips,-1,1-slot%2));
        }

        public void Mischief(float t) {
            var lip = root.InverseTransformPoint(mouth.Point);
            if (slot == 0) {
                float bend = Ramp(t,.2f,1.2f)*(1-Ramp(t,1.65f,2.12f));
                root.localScale = V(1,1-.13f*bend,1);
                root.rotation = facing * Quaternion.Euler(0,12+52*bend,0);
                if (!fired && t>.1f) {
                    fired = true;
                    sling.gameObject.SetActive(true);
                    sling.AimForIntro(1.55f);
                }
            } else if (slot == 1) {
                float bite = Ramp(t,.87f,1.48f)*(1-Ramp(t,1.7f,2.2f));
                float tear = Ramp(t,.3f,.62f)*(1-Ramp(t,.62f,.86f));
                chips.localPosition = V(-.14f,1.04f,.47f);
                lid.localPosition = V(-.14f+.29f*tear,1.24f+.09f*tear,.47f);
                lid.localRotation = Quaternion.Euler(0,0,-35*tear);
                lid.gameObject.SetActive(t<.62f);
                chips.localRotation = Quaternion.Euler(0,180,tear*21);
                chips.localScale = V(1+.22f*tear,1-.2f*tear,1);
                var snack = Vector3.Lerp(V(.035f+.22f*tear,1.23f,.44f),lip,bite);
                extra.localPosition = snack;
                extra.gameObject.SetActive(t>.84f && t<1.52f);
                hands.Reach(snack+V(.068f,0,0),chips.localPosition-Vector3.right*.12f);
                if (bite>.74f || (t>1.6f && Mathf.Sin(t*17)>0)) mouth.Open();
            } else if (slot == 2) {
                float size = Ramp(t,.7f,2.37f)*(1-Ramp(t,2.57f,2.68f))*.49f;
                if (t<.7f && Mathf.Sin(t*20)>0) mouth.Open();
                extra.localPosition = lip + Vector3.forward*(.03f+size*.43f);
                extra.localScale = Vector3.one*size;
                root.rotation = facing * Quaternion.Euler(0,-31*Ramp(t,.2f,1.7f),0);
            } else {
                float launch = Ramp(t,.19f,.55f)*(1-Ramp(t,.71f,1.16f));
                float coil = Ramp(t,.79f,1.55f)*(1-Ramp(t,2.19f,3.14f));
                tongue.enabled = launch+coil>.001f;
                if (tongue.enabled) mouth.Open();
                root.rotation = facing * Quaternion.Euler(0,coil*20*Mathf.Sin(t*17),0);
                float tug = Mathf.Sin(t*16)*coil;
                hands.Drive(V(.28f+.13f*tug,-.12f+.09f*tug,.31f),V(-.3f+.1f*tug,-.23f-.14f*tug,.31f));
                for (int j=0;j<tongue.positionCount;j++) {
                    float u = j/(tongue.positionCount-1f), angle = u*coil*11;
                    var ring = V(.43f*Mathf.Sin(angle),lip.y-u*coil*.69f,.39f*Mathf.Cos(angle));
                    tongue.SetPosition(j,Vector3.Lerp(lip,ring,Mathf.Clamp01(u*coil*20))+V(-1.03f,.14f,1.6f)*launch*u);
                }
            }
        }
    }
}
