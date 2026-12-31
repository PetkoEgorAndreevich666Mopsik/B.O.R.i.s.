using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using Part = BORis.BobBenchState.Part;
using GearKind = BORis.BobBenchState.GearKind;
using Cue = BORis.BobBenchAudio.Cue;

namespace BORis
{
    public sealed partial class BobBench
    {
        enum Fixture { None, Lever, Test, Tool, Lamp, Stand, Tray, Cup, Meal, Spare }
        Fixture fixture;
        float yaw, pitch, zoom, focus;
        Vector2 pointer;
        Part hover;
        GearKind wheel;
        internal System.Func<bool> HandleJournal;
        bool journal, turningWheel;
        bool overTeeth;
        Vector2 first, previous;
        internal bool CanPoint => carry.Active || fixture != Fixture.None ||
            hover != Part.None && (State.Blocked(hover) == null ||
            State.Off(hover) && !rig.Fasteners.ContainsKey(hover) && hover is not (Part.Plug or Part.Tension));
        internal bool HidePointer => TurningDriver || Busy || turningWheel;
        internal WorkbenchPointerMode PointerMode => HidePointer ? WorkbenchPointerMode.Hidden :
            !CanPoint ? WorkbenchPointerMode.Dot : overTeeth && !carry.Active ?
            WorkbenchPointerMode.Turn : WorkbenchPointerMode.Hand;
        internal bool Reading => journal;

        internal void InterruptGesture()
        {
            if (rig == null || Busy) return;
            DropDriver();
            if (carry.Active) CancelCarry();
            if (turningWheel)
            {
                turningWheel = rotated = false;
                Commit();
            }
        }

        void Home()
        {
            yaw = pitch = 0;
            zoom = 1;
            focus = stand ? 1 : 0;
        }

        IEnumerator Focus(bool near)
        {
            float from = focus;
            yaw = pitch = 0;
            zoom = 1;
            Table.closeUp = near;
            for (float t=0;t<1;t+=Dt/.38f)
            {
                focus = Mathf.Lerp(from,near ? 1 : 0,Ease(t));
                PositionCamera();
                yield return null;
            }
            Home();
            PositionCamera();
            save(State);
        }

        void PositionCamera()
        {
            Vector3 target = Vector3.Lerp(new Vector3(0,1.43f,.08f),new Vector3(.04f,1.86f,-.24f),support);
            target = Vector3.Lerp(target,new Vector3(-.88f,1.21f,-.326f),focus);
            float elevation = Mathf.Lerp(Mathf.Lerp(62,22,support),76,focus);
            float distance = Mathf.Lerp(Mathf.Lerp(2.72f,2.66f,support),1.16f,focus);
            var rotation = transform.rotation * Quaternion.Euler(Mathf.Clamp(elevation+pitch,6,88),yaw-8*support,0);
            var position = transform.TransformPoint(target) - rotation * Vector3.forward * (distance*zoom);
            view.fieldOfView = 47 * Mathf.Clamp(1.49f/view.aspect,1,1.6f);
            if (Demo) view.transform.SetPositionAndRotation(position,rotation);
            else bench.FrameStation(position,rotation);
        }


        // Test each visible component in its own coordinate system. An empty
        // threaded hole stays selectable independently of the loose body.
        static bool Hit(Ray ray, Transform node, float margin = .006f)
        {
            if (!node || !node.gameObject.activeInHierarchy) return false;
            var bounds = node.GetComponent<MeshFilter>().sharedMesh.bounds;
            bounds.Expand(2*margin);
            return bounds.IntersectRay(new Ray(node.InverseTransformPoint(ray.origin),
                                              node.InverseTransformVector(ray.direction)));
        }

        void Pick()
        {
            hover = Part.None;
            overTeeth = false;
            fixture = Fixture.None;
            wheel = GearKind.Empty;
            contextHint = null;
            var ray = view.ScreenPointToRay(pointer);
            bool Touch(Collider c) => c && c.enabled && c.Raycast(ray,out _,10f);
            void At(Fixture f, string text)
            {
                fixture = f;
                contextHint = text;
            }
            bool PartAt(Part p, float margin = .006f)
            {
                if (!Hit(ray,rig.Node(p.ToString()),margin)) return false;
                hover = p;
                return true;
            }

            if (session && session.Opening != null && Touch(session.Opening.BenchSwitch))
            { At(Fixture.Lamp,"Свет"); return; }
            if (Touch(bench.TestButton))
            { At(Fixture.Test, OnPad ? "Проверить привод" : "Проверить поднос"); return; }
            if (Hit(ray,rig.Lever,.012f))
            { At(Fixture.Lever,service ? "Поднять опору" : "Опустить опору"); return; }
            if (Hit(ray,rig.Node("Cup"))) { At(Fixture.Cup,"Чашка"); return; }
            if (Hit(ray,rig.Node("Meal")) || Hit(ray,rig.Node("Meal").Find("Клош"))) { At(Fixture.Meal,"Обед"); return; }
            if (Hit(ray,rig.Node("Tray"))) { At(Fixture.Tray,"Поднос"); return; }
            if (!service) return;

            if (!DriverSelected)
                foreach (var tool in driverTargets)
                    if (Touch(tool)) { At(Fixture.Tool,"Отвёртка"); return; }

            foreach (var (p,screw) in rig.Fasteners)
                if (screw.isActiveAndEnabled && PartAt(p,screw.IsRemoved ? .005f : .011f)) return;

            if (StockDriveReady && Hit(ray,rig.StockDrive))
            { At(Fixture.Spare, State.Replacement ? "Родной ПР-2" : "Новый ПР-2"); return; }
            foreach (var kind in Wheels)
            {
                bool seated = !State.Replacement && kind == State.Installed;
                if (seated && !OpenLid || kind == GearKind.New && !seated && !StockGearReady
                    || !Hit(ray,rig.Wheel(kind))) continue;
                wheel = kind;
                hover = Part.Gear;
                if (seated)
                {
                    var hub = rig.Wheel(kind).position;
                    var plane = new Plane(transform.up, hub);
                    overTeeth = plane.Raycast(ray, out float distance) &&
                        (ray.GetPoint(distance) - hub).sqrMagnitude > .029f * .029f;
                    contextHint = overTeeth ? "Повернуть шестерню" : "Снять шестерню с оси";
                }
                return;
            }
            if (OnPad)
            {
                if (PartAt(Part.DriveLid))
                {
                    // The large face of a checked drive doubles as the handle
                    // for taking it back to the robot in the overview.
                    if (!OpenLid && !stand)
                    {
                        if (State.Fixed || State.Replacement)
                        {
                            hover = Part.Drive;
                            contextHint = RepairHUD.ShowControlHints || guiding ? "Взять ПР-2   ·   E  Осмотреть" : "Взять ПР-2";
                        }
                        else contextHint = "Осмотреть редуктор";
                    }
                    return;
                }
            }
            if (State.Off(Part.Drive) && PartAt(Part.Drive))
            {
                if (stand) contextHint = "К общему виду";
                else if (!OpenLid) contextHint = "Взять ПР-2";
                return;
            }
            if (bench.DriveStand && Touch(bench.DriveStand.StartButton))
            { At(Fixture.Stand,"Запустить стенд"); return; }
            if (bench.DriveStand && Physics.Raycast(ray,out var hit,10f) &&
                hit.collider.GetComponentInParent<DriveTestStand>() == bench.DriveStand)
            { At(Fixture.Stand,OnPad ? "Проверить привод" : "Стенд приводов"); return; }
            if (stand) return;
            if (State.Off(Part.Belt) && PartAt(Part.Belt,.01f)) return;
            if (PartAt(Part.Vest) || PartAt(Part.Skirt) || !State.Off(Part.Skirt)) return;
            if (PartAt(Part.Plug,.012f) || PartAt(Part.Tension) || PartAt(Part.Low)) return;
            if (!State.Off(Part.Belt) && PartAt(Part.Belt,.01f)) return;
            if (!State.Off(Part.Drive)) PartAt(Part.Drive);
        }

        static readonly GearKind[] Wheels = { GearKind.Worn,GearKind.New };
        Collider[] driverTargets;

        void Click()
        {
            switch (fixture)
            {
                case Fixture.Lamp: session.Opening.PressControl(session.Opening.BenchSwitch); return;
                case Fixture.Lever: Tilt(); return;
                case Fixture.Test: Test(); return;
                case Fixture.Stand:
                    if (OnPad) Test(); else Say("Поставьте снятый привод на стенд");
                    return;
                case Fixture.Tray:
                case Fixture.Cup:
                case Fixture.Meal:
                    TakeDish(fixture);
                    return;
                case Fixture.Spare:
                    TakeSpare();
                    return;
            }
            if (hover == Part.None)
            {
                if (stand) Run(Focus(false));
                return;
            }
            if (hover == Part.Drive && OnPad && stand) { Run(Focus(false)); return; }
            if (hover == Part.DriveLid && !stand && !OpenLid) { Run(Focus(true)); return; }
            string reason = State.Blocked(hover);
            bool loose = State.Off(hover) && hover is not (Part.Plug or Part.Tension)
                && !(hover == Part.Drive && OpenLid);
            if (hover == Part.Gear && (State.Replacement || wheel != State.Installed)) loose = true;
            if (!loose && reason != null)
            { Say(reason); return; }
            if (hover is Part.Plug or Part.Tension) Run(Shift(hover));
            else if (overTeeth)
            {
                first = previous = pointer;
                turningWheel = true;
            }
            else TakePart(hover,wheel);
        }

        void TurnWheel(bool held)
        {
            var centre = (Vector2)view.WorldToScreenPoint(rig.Wheel(State.Installed).position);
            if (!held)
            {
                turningWheel = false;
                if (rotated) Commit();
                rotated = false;
                return;
            }
            if ((pointer-first).sqrMagnitude <= 36 && !rotated) return;
            rotated = true;
            float delta = Mathf.Clamp(Vector2.SignedAngle(previous-centre,pointer-centre),-32,32);
            previous = pointer;
            float gap = Mathf.DeltaAngle(turn,135);
            bool chipped = State.Installed == GearKind.Worn;
            if (chipped && Mathf.Abs(gap) < 10) delta *= .45f;
            if (chipped && gap*delta > 0 && Mathf.Abs(delta) >= Mathf.Abs(gap))
            {
                delta += Mathf.Sign(delta)*3;
                sound.Play(Cue.Jam);
            }
            else if (Mathf.Floor((turn+delta)*28/360) != Mathf.Floor(turn*28/360)) sound.Play(Cue.Tick);
            turn = Mathf.Repeat(turn+delta,360);
            Pose();
        }
        bool rotated;

        void Update()
        {
            if (rig == null || Time.timeScale == 0) return;
            if (session && session.Opening && session.Opening.MoveLampCord()) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            var mouse = Mouse.current;
            var keys = Keyboard.current;
            if (mouse == null || keys == null || Busy) return;
            bool pressed = mouse.leftButton.wasPressedThisFrame, held = mouse.leftButton.isPressed;
            pointer = mouse.position.ReadValue();
            if (turningWheel && keys.escapeKey.wasPressedThisFrame) { InterruptGesture(); return; }
            if (TurningDriver && keys.escapeKey.wasPressedThisFrame) { DropDriver(); return; }
            if (TurningDriver) { HandleFasteners(hover,pressed,held,false); return; }
            if (keys.escapeKey.wasPressedThisFrame && carry.Active) { CancelCarry(); return; }
            journal = HandleJournal?.Invoke() == true;
            if (journal)
            {
                InterruptGesture();
                return;
            }
            if (turningWheel) { TurnWheel(SettingsMenu.ToggleHoldEnabled ? !pressed : held); return; }
            if (keys.f1Key.wasPressedThisFrame)
            {
                guiding = !guiding;
                WorkshopAudio.Play(WorkshopSound.Hint,.12f);
            }
            if (keys.escapeKey.wasPressedThisFrame)
            {
                if (stand) Run(Focus(false));
                else if (!Demo) Leave();
                return;
            }
            if (Demo && keys.rKey.isPressed)
            {
                if (reset < 1 && (reset += Dt) >= 1)
                {
                    CancelCarry();
                    DropDriver();
                    cases[index] = new BobBenchState(index == 1);
                    StartCase();
                }
                return;
            }
            reset = 0;
            bool orbit = mouse.rightButton.isPressed;
            float scroll = mouse.scroll.ReadValue().y;
            var delta = mouse.delta.ReadValue();
            if (carry.Active)
            {
                if (keys.fKey.wasPressedThisFrame) carry.Align();
                MovePart(pointer,orbit,delta,scroll,pressed,mouse.leftButton.wasReleasedThisFrame);
                return;
            }
            if (Demo && keys.tabKey.wasPressedThisFrame)
            {
                DropDriver();
                index = 1-index;
                StartCase();
                return;
            }
            if (orbit)
            {
                var motion = bench.InspectionDelta(delta);
                yaw = Mathf.Clamp(yaw+motion.x*.22f,-55,55);
                pitch = Mathf.Clamp(pitch-motion.y*.17f,-25,25);
            }
            if (scroll != 0) zoom = bench.InspectionZoom(zoom,scroll,.54f,1.2f);
            if (keys.fKey.wasPressedThisFrame)
            {
                if (stand) { Run(Focus(false)); return; }
                Home();
            }
            PositionCamera();
            Pick();
            if (service && HandleFasteners(hover,pressed,held,fixture == Fixture.Tool)) return;
            if (keys.spaceKey.wasPressedThisFrame) Test();
            else if (keys.eKey.wasPressedThisFrame && OnPad) Run(Focus(!stand));
            else if (pressed && !orbit) Click();
        }
    }
}
