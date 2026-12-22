using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using Cue = BORis.BobBenchAudio.Cue;

namespace BORis
{
    public sealed partial class ZhuzhaBench
    {
        Vector2 pointer, press, last;
        Vector3 contact;
        int hand, beltSide;
        bool moved, orbiting, flipping, holdingTufts;
        string grabbed, hover;
        float flipAmount, turned, study;
        bool stationary;
        Vector2 previousPointer;
        Collider[] driverTargets;
        bool Hints => guiding || RepairHUD.ShowControlHints;
        Ray PointerRay => view.ScreenPointToRay(pointer);
        bool GripTarget => !State.Finished && (State.Inverted ? hover is "WheelL" or "WheelR" or "Handle" : hover == "Handle");

        void Update()
        {
            if (!bound || Time.timeScale == 0) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if (keys == null || mouse == null) return;
            pointer = mouse.position.ReadValue();
            bool wasJournal = journal;
            journal = !Busy && HandleJournal?.Invoke() == true;
            if (journal)
            {
                if (!wasJournal) Interrupt();
                return;
            }
            if (keys.f1Key.wasPressedThisFrame)
            {
                guiding = !guiding;
                WorkshopAudio.Play(WorkshopSound.Hint,.12f);
            }
            if (keys.escapeKey.wasPressedThisFrame)
            {
                if (Busy || flipping || hand != 0 || beltSide != 0 || CarryingPart || CarryingSand || TurningDriver || ToolActive)
                { Interrupt(); return; }
                if (DriverSelected || ToolSelected) { DropDriver(); StowTool(); return; }
                enabled = false;
                onExit();
                Destroy(this);
                return;
            }
            if (!Busy) ReadInput(keys,mouse);
            Drive();
        }

        void ReadInput(Keyboard keys,Mouse mouse)
        {
            bool click = mouse.leftButton.wasPressedThisFrame;
            bool end = SettingsMenu.ToggleHoldEnabled ? click : !mouse.leftButton.isPressed;
            if ((CarryingPart || CarryingSand) && keys.fKey.wasPressedThisFrame) Home();
            if (CarryingPart || TurningDriver) { HandleParts(mouse,keys); return; }
            if (CarryingSand) { HandleSand(mouse,keys); return; }
            if (flipping)
            {
                // The hand controls the entire roll. Only settle onto the nearest rest on release.
                flipAmount = Mathf.Clamp01(Mathf.Abs(pointer.x-press.x) / (.235f*Screen.height));
                RollOver(flipAmount);
                if (end) { flipping = false; Run(Settle(flipAmount,flipAmount >= .65f)); }
                return;
            }
            if (beltSide != 0) { if (end) beltSide = 0; return; }
            if (hand != 0)
            {
                // In two-click mode the tuft ring is a grip for turning, even
                // with the fastener out. A click on the rigid plate lifts it.
                bool liftable = (grabbed is "BrushL" or "BrushR") && (hand == 1 ? State.Left : State.Right)==2 &&
                    !(SettingsMenu.ToggleHoldEnabled && holdingTufts);
                if (!end && !(liftable && !moved && mouse.leftButton.wasReleasedThisFrame)) Drag();
                else
                {
                    var part = grabbed;
                    bool lift = !moved && liftable;
                    ReleaseGrip();
                    if (lift) TakePart(part);
                }
                return;
            }
            orbiting = mouse.rightButton.isPressed && !ToolActive;
            if (!ToolActive) MoveView(mouse,keys);
            // Mesh picking includes individual bristles. Reuse the result only
            // while the pointer, camera and work surface are completely still.
            bool blocked = OverPaper || orbiting;
            bool changing = click || ToolActive || ToolSelected || DriverSelected || motor || viewDirty ||
                mouse.scroll.ReadValue().y != 0 || keys.rKey.wasPressedThisFrame || keys.fKey.wasPressedThisFrame ||
                Mathf.Abs(left.Speed)+Mathf.Abs(right.Speed) > .3f;
            if (blocked) hover = null;
            else if (!stationary || changing || pointer != previousPointer) hover = Pick();
            stationary = !blocked && !changing;
            previousPointer = pointer;
            if (hover == "LineL" && !State.LineSeen && State.Left == 3)
            {
                study += Dt;
                if (click || study > .45f) { State.ObserveLine(); session.CommitZhuzha(); }
            }
            else study = 0;
            if (HandleTools(mouse,keys))
            {
                if (DriverSelected) DropDriver();
                return;
            }
            if (orbiting || OverPaper) return;
            if (click && hover == "Lamp") { session.Opening.Interact(session.Opening.BenchSwitch); return; }
            if ((click && hover == "Test") || keys.spaceKey.wasPressedThisFrame)
            {
                StowTool();
                DropDriver();
                Test();
                return;
            }
            if (motor)
            {
                if (click) Say("Сначала остановите привод.");
                return;
            }
            if (State.Inverted && HandleParts(mouse,keys)) return;
            if (HandleSand(mouse,keys)) return;
            if (!click) return;
            if (GripTarget)
            {
                if (!State.Complete) { Say("Сначала соберите обе щётки."); return; }
                if (leftCover + rightCover > 0) { Say("Закройте крышки ремней."); return; }
                if (!CanFlipSand) { Say(SandGoal); return; }
                flipping = true;
                press = pointer;
                flipAmount = 0;
                tools.Play(Cue.Panel);
                return;
            }
            if (State.Inverted && hover != null) Act(hover);
        }

        string Pick()
        {
            var ray = PointerRay;
            string part = customer.Pick(ray,out contact);
            float depth = part == null ? 8f : Vector3.Distance(ray.origin,contact);
            bool Hits(Collider c) => c && c.enabled && c.gameObject.activeInHierarchy && c.Raycast(ray,out _,depth);
            if (session.Opening != null && Hits(session.Opening.BenchSwitch)) return "Lamp";
            if (Hits(bench.TestButton)) return "Test";
            if (State.Inverted && !DriverSelected)
                foreach (var c in driverTargets) if (Hits(c)) return "Driver";
            string item = PickTool(ray,depth) ?? PickSand(ray,depth);
            if (item != null) return item;
            if (!State.Inverted) return part;

            if (State.Left == 3 && !State.Fixed)
            {
                Vector3 tip = view.WorldToScreenPoint(rig.LineTip);
                if (tip.z > 0 && Vector3.Distance(ray.origin,rig.LineTip) <= depth+.015f &&
                    Vector2.Distance(pointer,tip) <= 10*GameplaySettings.BenchScale(1080,710)) return "LineL";
            }
            var socket = EmptySocket(ray,depth);
            if (socket != null) return socket;
            if (part is "CoverL" or "CoverR" or "CapL" or "CapR" or "BrushL" or "BrushR"
                or "BoltL" or "BoltR" or "MotorL" or "MotorR" or "BeltL" or "BeltR"
                or "TensionerL" or "TensionerR" or "LineL" or "SpindleL" or "SpindleR") return part;
            // Bridge only the narrow spaces between tufts, in front of any occluder.
            for (int i=0;i<2;i++)
            {
                if ((i==0 ? State.Left : State.Right)==3) continue;
                string disc = i==0 ? "BrushL" : "BrushR";
                var center = rig.Node(disc).position - rig.Root.up*.046f;
                if (!new Plane(rig.Root.up,center).Raycast(ray,out float d) || d>depth) continue;
                float radius = Vector3.Distance(ray.GetPoint(d),center);
                if (radius is < .093f or > .14f) continue;
                contact = ray.GetPoint(d);
                return disc;
            }
            return part;
        }

        void Act(string name)
        {
            bool lhs = name[^1]=='L';
            int stage = lhs ? State.Left : State.Right;
            int side = lhs ? 1 : -1;
            bool open = (lhs ? leftCover : rightCover)==1;
            switch (name)
            {
                case "CapL": case "CapR": TakePart(name); return;
                case "CoverL": case "CoverR": Run(Cover(lhs)); return;
                case "BeltL": case "BeltR": case "TensionerL": case "TensionerR":
                    if (open) { beltSide = side; tools.Play(Cue.Belt); }
                    return;
                case "MotorL": case "MotorR": if (!open) return; break;
                case "SpindleL": case "SpindleR": if (stage!=3) return; break;
                case "BrushL": case "BrushR":
                    if (stage==3) { TakePart(name); return; }
                    holdingTufts = Vector3.ProjectOnPlane(contact-rig.Node(name).position,rig.Root.up).magnitude > .086f;
                    rig.Touch(name,contact);
                    pressure = 1;
                    break;
                default: return;
            }
            hand = side;
            grabbed = name;
            last = press = pointer;
            moved = false;
            turned = 0;
        }

        void Drag()
        {
            if ((pointer-press).sqrMagnitude>16) moved = true;
            var hub = rig.Node(grabbed);
            var plane = new Plane(rig.Root.up,hub.position);
            Vector3 Radius(Vector2 p)
            {
                Ray ray = view.ScreenPointToRay(p);
                return plane.Raycast(ray,out float t) ? ray.GetPoint(t)-hub.position : Vector3.zero;
            }
            var a = Radius(last);
            var b = Radius(pointer);
            float turn = a.magnitude < .01f || b.magnitude < .01f
                ? (pointer.x-last.x)/GameplaySettings.BenchScale(1080,710) : Vector3.SignedAngle(a,b,rig.Root.up);
            turn = Mathf.Clamp(turn,-65,65);
            if (grabbed is "MotorL" or "MotorR") turn *= 9.3f/28;
            stroke = Mathf.Clamp(stroke+turn/14,-1,1);
            (hand==1 ? left : right).Turn(turn*hand,Dt);
            turned += Mathf.Abs(turn);
            if (hand==1 && moved && turned>9) Observe();
            last = pointer;
        }

        void RollOver(float t)
        {
            customer.Pose(0,0,State.Inverted ? 1-t : t);
            rig.Grip(Mathf.Sin(Mathf.PI*t));
        }

        IEnumerator Settle(float t,bool complete)
        {
            float to = complete ? 1 : 0;
            for (float u=0; u<1; u+=Dt/.21f)
            {
                RollOver(Mathf.Lerp(t,to,Ease(u)));
                yield return null;
            }
            rig.Grip(0);
            if (complete) State.TryFlip();
            Commit();
            WorkshopAudio.Play(WorkshopSound.ModuleOnMat,.22f);
        }

        void ReleaseGrip()
        {
            hand = beltSide = 0;
            flipping = false;
            rig.Grip(0);
        }

        void OnApplicationFocus(bool active)
        {
            if (!active && bound && !Busy) Interrupt();
        }
    }
}
