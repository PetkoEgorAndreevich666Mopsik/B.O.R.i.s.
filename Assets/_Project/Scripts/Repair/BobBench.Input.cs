using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using Part = BORis.BobBenchState.Part;
using GearKind = BORis.BobBenchState.GearKind;
using Load = BORis.BobBenchState.Load;
using Cue = BORis.BobBenchAudio.Cue;

namespace BORis
{
    public sealed partial class BobBench
    {
        float yaw, pitch, zoom, focus;
        Vector2 pointer;
        Part hover;
        GearKind wheel;
        static readonly Part[] Parts = (Part[])System.Enum.GetValues(typeof(Part));

        void Home()
        {
            yaw = pitch = 0;
            zoom = 1;
            focus = stand ? 1 : 0;
        }

        IEnumerator Focus(bool near)
        {
            yaw = pitch = 0;
            zoom = 1;
            float from = focus;
            stand = near;
            for (float t=0;t<1;t+=Dt/.45f)
            {
                focus = Mathf.Lerp(from,near ? 1 : 0,Ease(t));
                PositionCamera();
                yield return null;
            }
            Home();
            PositionCamera();
        }

        void PositionCamera()
        {
            Vector3 at;
            float elevation, distance;
            if (!service)
            {
                at = rig.Root.TransformPoint(-.14f,.775f,-.08f);
                distance = 2.32f;
                elevation = 15;
            }
            else
            {
                at = transform.TransformPoint(Vector3.Lerp(new Vector3(0,1.32f,-.01f),
                                                           new Vector3(-.867f,1.2f,-.227f),focus));
                elevation = Mathf.Lerp(60,76,focus);
                distance = Mathf.Lerp(2.42f,1.02f,focus);
            }
            var rotation = transform.rotation * Quaternion.Euler(Mathf.Clamp(elevation+pitch,3,88),
                yaw + (service ? 0 : -15),0);
            view.transform.SetPositionAndRotation(at - rotation * Vector3.forward * distance,rotation);
            view.fieldOfView = 46 * zoom * Mathf.Clamp(1.49f/view.aspect,1,1.4f);
        }

        Vector2 Project(Vector3 p) => view.WorldToScreenPoint(p);
        Vector2 GearPoint(GearKind kind) => Project(rig.Wheel(kind).position);
        public Vector2 SparePoint => GearPoint(GearKind.New);
        public Vector2 ScreenPoint(Part part)
        {
            var n = rig.Node(part.ToString());
            return part switch
            {
                Part.Gear => GearPoint(State.Installed == GearKind.Empty ? GearKind.New : State.Installed),
                Part.Drive when OnPad => Project(n.TransformPoint(0,-.171f,0)),
                Part.Drive => Project(n.TransformPoint(-.06f,.028f,-.06f)),
                Part.Tension => Project(n.TransformPoint(-.0293f,.047f,-.063f)),
                Part.Belt => Project(n.TransformPoint(-.054f,-.086f,0)),
                Part.DriveLid => Project(n.TransformPoint(-.029f,.025f,0)),
                _ => Project(n.position)
            };
        }

        bool Accessible(Part p)
        {
            if (stand) return p == Part.DriveLid || p == Part.Drive && !OpenLid || p == Part.Gear && OpenLid;
            if (p is Part.DriveLid or Part.Gear or Part.None) return false;
            if (p is Part.StudTop or Part.StudLow or Part.Vest) return true;
            if (p is Part.StudR or Part.StudL or Part.Skirt) return State.Off(Part.Vest);
            return State.Off(Part.Skirt);
        }

        void Pick()
        {
            hover = Part.None;
            wheel = GearKind.Empty;
            if (!service || Busy || OverControls) return;
            float best = float.MaxValue;
            void Consider(Part p, Vector2 at, float radius, GearKind kind = GearKind.Empty)
            {
                float d = Vector2.Distance(pointer,at)/Scale;
                if (d > radius) return;
                // Prefer the screw head over the panel underneath it.
                float score = d + (radius > 32 ? 18 : 0);
                if (score >= best) return;
                best = score;
                hover = p;
                wheel = kind;
            }

            foreach (var p in Parts)
            {
                if (!Accessible(p)) continue;
                if (p == Part.Gear)
                {
                    if (!State.Slip) Consider(p,GearPoint(GearKind.Worn),77/zoom,GearKind.Worn);
                    Consider(p,SparePoint,77/zoom,GearKind.New);
                    continue;
                }
                float r = p switch
                {
                    Part.Vest or Part.Skirt => 60,
                    Part.DriveLid => 126,
                    Part.Drive => stand ? 42 : 52,
                    Part.Belt when State.Off(p) => 55,
                    _ => 23
                };
                Consider(p,ScreenPoint(p),Mathf.Max(19,r/zoom));
                if (State.Off(p) && (Bolt(p) || p == Part.Plug && !OnPad) && State.Blocked(p) == null)
                    Consider(p,Project(rig.Seat(p)),Mathf.Max(14,19/zoom));
            }
            if (!stand && State.Off(Part.Skirt) && !State.Off(Part.Belt))
            {
                var belt = rig.Node("Belt");
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 a = Project(belt.TransformPoint(side*.05f,-.28f,0));
                    Vector2 b = Project(belt.TransformPoint(side*.07f,.30f,0));
                    float t = Vector2.Dot(pointer-a,b-a)/Mathf.Max(1,(b-a).sqrMagnitude);
                    Consider(Part.Belt,Vector2.Lerp(a,b,t),13);
                }
            }
        }

        internal System.Func<bool> HandleJournal;
        bool journal;

        void Update()
        {
            if (rig == null || Time.timeScale == 0) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            journal = !Busy && HandleJournal?.Invoke() == true;
            if (journal) return;
            var mouse = Mouse.current;
            var keys = Keyboard.current;
            if (!Demo && keys?.f1Key.wasPressedThisFrame == true)
            {
                guiding = !guiding;
                WorkshopAudio.Play(WorkshopSound.Hint, .12f);
            }
            if (!Demo && keys?.escapeKey.wasPressedThisFrame == true) { Leave(); return; }
            if (mouse == null || keys == null || Busy) return;
            pointer = mouse.position.ReadValue();
            if (Demo && keys.rKey.isPressed)
            {
                if (reset < 1 && (reset += Dt) >= 1)
                {
                    cases[index] = new BobBenchState(index == 1);
                    save(State);
                    StartCase();
                }
                return;
            }
            reset = 0;
            if (mouse.rightButton.isPressed)
            {
                var delta = mouse.delta.ReadValue() * GameplaySettings.TurnMultiplier;
                yaw = Mathf.Clamp(yaw+delta.x*.22f,-65,65);
                pitch = Mathf.Clamp(pitch-delta.y*.17f,-33,27);
            }
            zoom = Mathf.Clamp(zoom - Mathf.Clamp(mouse.scroll.ReadValue().y,-1,1)*.09f,.49f,1.22f);
            if (keys.fKey.wasPressedThisFrame) Home();
            PositionCamera();
            Pick();
            if (!Demo && stand && !OpenLid && keys.xKey.wasPressedThisFrame) SwapModule();
            else if (Demo && keys.tabKey.wasPressedThisFrame) Run(ChangeView(() => { index = 1-index; StartCase(); }));
            else if (keys.bKey.wasPressedThisFrame) SwapView();
            else if (keys.spaceKey.wasPressedThisFrame) Test();
            else if (keys.eKey.wasPressedThisFrame && OnPad) Run(Focus(!stand));
            else if (keys.digit1Key.wasPressedThisFrame) Select(Load.Empty);
            else if (keys.digit2Key.wasPressedThisFrame) Select(Load.Cup);
            else if (keys.digit3Key.wasPressedThisFrame) Select(Load.Meal);
            else if (mouse.leftButton.wasPressedThisFrame)
            {
                if (!ClickControl()) Act(hover,wheel);
            }
            else if (stand && OpenLid && !State.Off(Part.Gear) &&
                     (keys.aKey.isPressed || keys.dKey.isPressed))
            {
                float last = turn;
                turn = Mathf.Repeat(turn + (keys.aKey.isPressed ? 1 : -1)*Dt*100,360);
                if ((int)(last*28/360) != (int)(turn*28/360))
                    sound.Play(State.Installed == GearKind.Worn && Mathf.Abs(turn-135)<9 ? Cue.Jam : Cue.Tick);
                Pose();
            }
        }
    }
}
