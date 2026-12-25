using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using static BORis.MiraBenchState;

namespace BORis
{
    // An isolated repair exercise. Nothing here starts an order or writes a profile.
    public sealed partial class MiraBench : MonoBehaviour
    {
        // Switching cases preserves the work and observations for the current session.
        sealed class Case
        {
            public readonly MiraBenchState assembly;
            public bool high = true, closing;
            public readonly (string mode, string right, string left)[] history = new (string,string,string)[2];
            public int lastHighLeft = -1;
            public Case(bool shoulder) => assembly = new MiraBenchState(shoulder);
        }

        readonly Case[] cases = new Case[2];
        Case current;
        public MiraBenchState State => current?.assembly;
        public bool Busy { get; private set; }

        IMiraBenchRig rig;
        Camera view;
        Transform driver, button;
        Pose toolHome;
        AudioSource motor, turn;
        readonly Transform[] bolts = new Transform[4], plugs = new Transform[2], blocks = new Transform[3];
        readonly Pose[] seated = new Pose[4], slots = new Pose[5];
        bool secondCase;
        bool high { get => current.high; set => current.high = value; }
        Vector2 pointer, startPointer;
        int turning = -1, held = -1;
        float screwProgress, liftTime;
        bool drag, clickToPlace;
        Vector3 carryPoint;
        float yaw, pitch, zoom, testView;
        int testMask;
        readonly float[] peaks = new float[2];
        float messageUntil;
        string message;
        static readonly string[] Names = { "A", "B", "C" };
        static readonly string[] Sides = { "Левая", "Правая" };

        readonly MeshFilter[] boltMeshes = new MeshFilter[4];
        Material ghostMaterial;
        MaterialPropertyBlock ghostTint;

        void LateUpdate()
        {
            if (!ghostMaterial || State == null || State.Open || Busy) return;
            var (part, index) = Pick();
            for (int i = 0; i < bolts.Length; i++)
                if (!State.Bolted(i) && turning != i)
                    ScrewFastener.DrawGhost(boltMeshes[i], seated[i], ghostMaterial, ghostTint, view,
                        part == Part.Bolt && index == i);
        }

        public void Bind(IMiraBenchRig model, Camera camera, Transform screwdriver, Transform testButton, AudioClip screwSound,
            Material previewGhost = null)
        {
            ghostMaterial = previewGhost;
            ghostTint = new MaterialPropertyBlock();
            rig = model;
            view = camera;
            driver = screwdriver;
            button = testButton;
            toolHome = new Pose(driver.position, driver.rotation);
            turn = Loop(screwSound, .32f);
            motor = Loop(Resources.Load<AudioClip>("WorkshopSounds/BorisServo"), .22f);

            for (int i = 0; i < bolts.Length; ++i)
            {
                bolts[i] = rig.Node("Bolt" + i);
                boltMeshes[i] = bolts[i].GetComponent<MeshFilter>();
                seated[i] = new Pose(bolts[i].position, bolts[i].rotation);
            }
            for (int i = 0; i < 2; ++i)
            {
                string suffix = i == 0 ? "L" : "R";
                plugs[i] = rig.Node("Plug" + suffix);
                blocks[i] = rig.Node("Controller" + suffix);
                slots[i] = new Pose(blocks[i].position, blocks[i].rotation);
            }
            blocks[2] = Instantiate(blocks[0], rig.Root);
            blocks[2].name = "ControllerC";
            for (int i = 2; i < slots.Length; i++)
                slots[i] = new Pose(transform.TransformPoint(.85f + .178f * (i-2), 1.18f, .28f),
                    transform.rotation * Quaternion.Euler(90, 0, 0));
            BuildMat();
            station = new MiraControllerModel(transform);
            hiss = Loop(Resources.Load<AudioClip>("WorkshopSounds/SolderLoop"), 0);
            PrepareFlux();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            ResetCase(false);
        }

        AudioSource Loop(AudioClip clip, float volume)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            WorkshopMix.Set(source, volume);
            source.playOnAwake = false;
            source.loop = true;
            return source;
        }

        void ResetCase(bool other, bool startOver = false)
        {
            secondCase = other;
            int index = other ? 1 : 0;
            if (startOver || cases[index] == null) cases[index] = new Case(other);
            current = cases[index];
            rig.SetLid(State.Open ? 1 : 0);
            rig.SetPlug(true, State.Plugged(0) ? 0 : 1);
            rig.SetPlug(false, State.Plugged(1) ? 0 : 1);
            rig.SetArms(0, 0);
            for (int i = 0; i < bolts.Length; ++i) Set(bolts[i], State.Bolted(i) ? seated[i] : InTray(i));
            for (int i = 0; i < blocks.Length; ++i) Set(blocks[i], slots[State.PlaceOf(i)]);
            yaw = pitch = zoom = testView = 0;
            CameraPose();
            Say(other ? "«Коробки ношу. А помахать с причала не получается…»"
                      : "«Вчера коробка чуть не упала. Можно проверить обе руки?»", 5);
        }

        void OnDestroy()
        {
            station?.Dispose();
            rig?.Dispose();
            if (mat) Destroy(mat);
        }

        void OnApplicationFocus(bool focus)
        {
            if (focus || State == null) return;
            ReleaseTool();
            if (turning >= 0) StopScrew();
            if (held >= 0) Drop(-1);
        }

        static void Set(Transform t, Pose p) => t.SetPositionAndRotation(p.position, p.rotation);
        static float Ease(float t) => Mathf.SmoothStep(0, 1, t);
        static float Delta => Mathf.Min(.075f, Time.unscaledDeltaTime);
        void Say(string text, float time = 1.9f)
        {
            message = text;
            messageUntil = Time.unscaledTime + time;
        }
        bool Blocked(string reason)
        {
            if (reason == null) return false;
            Say(reason);
            WorkshopAudio.Play(WorkshopSound.Hint, .11f);
            return true;
        }

        void Update()
        {
            if (State == null) return;
            var mouse = Mouse.current;
            var key = Keyboard.current;
            if (mouse != null) pointer = mouse.position.ReadValue();
            if (servicing)
            {
                if (!Busy) UpdateController(mouse, key);
                return;
            }
            if (mouse != null && !Busy && turning < 0)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (wheel != 0) zoom = Mathf.Clamp01(zoom + .16f * Mathf.Sign(wheel));
                if (key?.fKey.wasPressedThisFrame == true) yaw = pitch = zoom = 0;
            }
            CameraPose();
            if (Busy) return;
            bool cancel = key?.escapeKey.wasPressedThisFrame == true || mouse == null || mouse.rightButton.wasPressedThisFrame;
            if (turning >= 0)
            {
                if (cancel) StopScrew();
                else Drive(mouse);
                return;
            }
            if (held >= 0)
            {
                if (cancel) Drop(-1);
                else Carry(mouse);
                return;
            }
            if (key != null)
            {
                if (key.eKey.wasPressedThisFrame)
                {
                    var (type, slot) = Pick();
                    StartService(type == Part.Block ? slot : ServiceButton());
                    return;
                }
                if (key.tabKey.wasPressedThisFrame) { ResetCase(!secondCase); return; }
                if (key.rKey.wasPressedThisFrame) { ResetCase(secondCase, true); return; }
                if (key.zKey.wasPressedThisFrame) high = false;
                if (key.xKey.wasPressedThisFrame) high = true;
                if (key.digit1Key.wasPressedThisFrame) { TryTest(2); return; }
                if (key.digit2Key.wasPressedThisFrame) { TryTest(1); return; }
                if (key.spaceKey.wasPressedThisFrame) { TryTest(3); return; }
            }
            if (mouse == null) return;
            if (mouse.rightButton.isPressed)
            {
                var delta = mouse.delta.ReadValue() * GameplaySettings.TurnMultiplier;
                yaw = Mathf.Clamp(yaw + delta.x * .18f, -32, 32);
                pitch = Mathf.Clamp(pitch - delta.y * .16f, -22, 17);
                return;
            }
            if (!mouse.leftButton.wasPressedThisFrame) return;
            messageUntil = 0;
            if (PanelClick()) return;
            int inspect = ServiceButton();
            if (inspect >= 0) { StartService(inspect); return; }
            var (part, index) = Pick();
            switch (part)
            {
                case Part.Bolt:
                    turning = index;
                    screwProgress = 0;
                    Drive(mouse);
                    break;
                case Part.Cover:
                    if (!Blocked(State.ToggleCover())) Run(Lid());
                    break;
                case Part.Plug:
                    if (!Blocked(State.TogglePlug(index))) Run(Plug(index));
                    break;
                case Part.Block:
                    if (!Blocked(State.CanLift(index))) Lift(index, mouse);
                    break;
                case Part.Test: TryTest(3); break;
                case Part.Socket: Say("Возьмите блок и укажите это гнездо"); break;
                case Part.Pad: Say("Сюда можно положить снятый блок"); break;
            }
        }

        void Run(IEnumerator action)
        {
            Busy = true;
            StartCoroutine(Perform(action));
        }

        IEnumerator Perform(IEnumerator action)
        {
            yield return action;
            Busy = false;
        }

        Pose InTray(int i) => new(transform.TransformPoint((i - 1.5f)*.09f, 1.136f, -.6f),
            transform.rotation * Quaternion.Euler(90, 0, 0));

        void StopScrew()
        {
            turn.Stop();
            Set(driver, toolHome);
            Set(bolts[turning], State.Bolted(turning) ? seated[turning] : InTray(turning));
            turning = -1;
        }

        void Drive(Mouse mouse)
        {
            if (!mouse.leftButton.isPressed && !SettingsMenu.ToggleHoldEnabled)
            {
                StopScrew();
                return;
            }
            int i = turning;
            bool removing = State.Bolted(i);
            screwProgress = Mathf.Min(1, screwProgress + Delta / (removing ? .68f : .78f));
            var pose = seated[i];
            const float pickup = .24f;
            if (!removing && screwProgress < pickup)
            {
                pose.position -= rig.Root.forward * .04f;
                TransferBolt(i, pose, 1 - Ease(screwProgress / pickup));
                return;
            }
            if (!turn.isPlaying) turn.Play();
            float loose = removing ? screwProgress : 1 - Mathf.InverseLerp(pickup, 1, screwProgress);
            pose.position -= rig.Root.forward * (.04f * loose);
            pose.rotation *= Quaternion.AngleAxis(720 * loose, Vector3.forward);
            Set(bolts[i], pose);
            driver.SetPositionAndRotation(pose.position - rig.Root.forward * .012f,
                pose.rotation * Quaternion.Euler(0, 0, 42) * Quaternion.AngleAxis(-90, Vector3.right));
            if (screwProgress < 1) return;
            turn.Stop();
            Set(driver, toolHome);
            turning = -1;
            State.ToggleBolt(i);
            current.closing = !removing;
            WorkshopAudio.Play(WorkshopSound.ScrewComplete, .27f);
            if (removing) Run(Collect(i, pose));
            else if (State.Complete) Say("Крышка закреплена. Проверьте руки ещё раз");
        }

        void TransferBolt(int i, Pose pose, float t)
        {
            Pose target = InTray(i);
            bolts[i].SetPositionAndRotation(Vector3.Lerp(pose.position, target.position, t)
                + Vector3.up * (.38f * Mathf.Sin(t * Mathf.PI)), Quaternion.Slerp(pose.rotation, target.rotation, t));
        }

        IEnumerator Collect(int i, Pose pose)
        {
            for (float t = 0; t < 1; t += Delta / .28f)
            {
                TransferBolt(i, pose, t);
                yield return null;
            }
            Set(bolts[i], InTray(i));
            WorkshopAudio.Play(WorkshopSound.ScrewInTray, .095f, bolts[i].position);
            if (State.BoltCount == 0) Say("Крышка свободна. Возьмитесь за выемку");
        }

        IEnumerator Lid()
        {
            WorkshopAudio.Play(WorkshopSound.PartPickUp);
            for (float t = 0; t < 1; t += Delta / .74f)
            {
                rig.SetLid(State.Open ? t : 1-t);
                yield return null;
            }
            rig.SetLid(State.Open ? 1 : 0);
            current.closing = !State.Open;
            WorkshopAudio.Play(State.Open ? WorkshopSound.LidInTray : WorkshopSound.PartInstall,
                State.Open ? .25f : .3f, rig.Node("Cover").position);
            Say(State.Open ? "Белые вилки снимаются по одной" : "Верните четыре винта в отмеченные отверстия");
        }

        IEnumerator Plug(int side)
        {
            bool connected = State.Plugged(side);
            if (!connected) WorkshopAudio.Play(WorkshopSound.ConnectorOff);
            for (float t = 0; t < 1; t += Delta / .27f)
            {
                rig.SetPlug(side == 0, connected ? 1-t : t);
                yield return null;
            }
            rig.SetPlug(side == 0, connected ? 0 : 1);
            WorkshopAudio.Play(connected ? WorkshopSound.ConnectorOn : WorkshopSound.FrameCatch, .21f);
        }

        Vector3 Clear(int slot) => slots[slot].position - (slot < 2 ? rig.Root.forward * .31f : Vector3.down * .35f);

        void Lift(int from, Mouse mouse)
        {
            held = from;
            startPointer = pointer;
            drag = false;
            clickToPlace = !mouse.leftButton.isPressed;
            liftTime = 0;
            carryPoint = Clear(from);
            WorkshopAudio.Play(WorkshopSound.PartPickUp);
        }

        void Carry(Mouse mouse)
        {
            var block = blocks[State.At(held)];
            // First clear the rails. Only then can a fast sideways mouse stroke move the housing.
            liftTime = Mathf.Min(1, liftTime + Delta / .18f);
            Vector3 clear = Clear(held);
            if (liftTime < 1)
                block.position = Vector3.Lerp(slots[held].position, clear, Ease(liftTime));
            else
            {
                var ray = view.ScreenPointToRay(pointer);
                var plane = new Plane(Vector3.up, transform.position + Vector3.up * 2.15f);
                // Keep the whole casing visible even in a close-up at a shallow angle.
                float depth = plane.Raycast(ray, out float distance) ? distance : 1;
                Vector3 target = ray.GetPoint(Mathf.Clamp(depth, .64f, 2.25f)) + view.transform.right * .087f;
                carryPoint = Vector3.Lerp(carryPoint, target, 1-Mathf.Exp(-24 * Delta));
                block.SetPositionAndRotation(carryPoint,
                    Quaternion.Slerp(block.rotation, view.transform.rotation, 1-Mathf.Exp(-16 * Delta)));
            }

            if ((startPointer - pointer).magnitude > 9 * PointerScale) drag = true;
            if (clickToPlace)
            {
                if (mouse.leftButton.wasPressedThisFrame) PutDown();
            }
            else if (!mouse.leftButton.isPressed)
            {
                if (drag) PutDown();
                else clickToPlace = true;
            }
        }

        void Drop(int to)
        {
            int from = held;
            held = -1;
            int id = State.At(from);
            if (to == from || to < 0 || Blocked(State.Move(from, to)))
            {
                if (to < 0 || to == from) Say("Блок возвращён на место", .95f);
                to = from;
            }
            Run(Seat(blocks[id], from, to));
        }

        IEnumerator Seat(Transform block, int from, int to)
        {
            if (liftTime < 1)
            {
                for (float t = liftTime; t < 1; t += Delta / .18f)
                {
                    block.position = Vector3.Lerp(slots[from].position, Clear(from), Ease(t));
                    yield return null;
                }
                block.position = Clear(from);
            }
            var initial = new Pose(block.position, block.rotation);
            Vector3 approach = Clear(to);
            for (float t = 0; t < 1; t += Delta / .21f)
            {
                block.SetPositionAndRotation(Vector3.Lerp(initial.position, approach, Ease(t))
                    + Vector3.up * (.16f * Mathf.Sin(Mathf.PI * t)), Quaternion.Slerp(initial.rotation, slots[to].rotation, Ease(t)));
                yield return null;
            }
            block.rotation = slots[to].rotation;
            for (float t = 0; t < 1; t += Delta / .17f)
            {
                block.position = Vector3.Lerp(approach, slots[to].position, Ease(t));
                yield return null;
            }
            Set(block, slots[to]);
            WorkshopAudio.Play(to < 2 ? WorkshopSound.PartInstall : WorkshopSound.ModuleOnMat, .24f, block.position);
            if (to >= 2 && from != to) Say("Наведите на блок и нажмите E для осмотра", 2.4f);
        }

        void TryTest(int mask)
        {
            if (Blocked(State.CanTest(mask))) return;
            Run(TestArms(mask));
        }

        IEnumerator TestArms(int mask)
        {
            const float cutout = 99f / 125f;
            messageUntil = 0;
            testMask = mask;
            peaks[0] = peaks[1] = 0;
            var leftHub = rig.Node("ShoulderL");
            var rightHub = rig.Node("ShoulderR");
            var left = State.Test(0, high);
            var right = State.Test(1, high);
            bool testingLeft = (mask & 1) != 0, testingRight = (mask & 2) != 0;
            bool moves = testingLeft && left != Response.Silent || testingRight && right != Response.Silent;
            bool interrupted = testingLeft && left == Response.Cutout;
            bool both = mask == 3 && left == Response.Ok && right == Response.Ok;
            WorkshopAudio.Play(WorkshopSound.TestStart, .18f);
            var rest = button.position;
            bool stopped = false;
            float Height(Response response, float amount) => response switch
            {
                Response.Silent => 0,
                Response.Cutout => Mathf.Min(cutout, amount),
                _ => amount
            };
            for (float time = 0; time < 2.85f; time += Delta)
            {
                testView = Ease(time/.35f) * Ease((2.85f-time)/.35f);
                button.position = rest - Vector3.up * (.009f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(time/.24f)));
                float rise = Ease((time-.36f)/.88f);
                float lower = Ease((time-1.7f)/.8f);
                float height = rise * (high ? 1 : .37f);
                if (high && time > 1.24f && time < 1.7f)
                    height -= .045f * Mathf.Sin((time-1.24f)*Mathf.PI/.46f);
                if (interrupted && !stopped && height >= cutout)
                {
                    stopped = true;
                    WorkshopAudio.Play(WorkshopSound.ConnectorOff, .21f);
                }
                float l = testingLeft ? Height(left, height) * (1-lower) : 0;
                float r = testingRight ? Height(right, height) * (1-lower) : 0;
                rig.SetArms(l, r);
                peaks[0] = Mathf.Max(peaks[0], Quaternion.Angle(Quaternion.identity, leftHub.localRotation));
                peaks[1] = Mathf.Max(peaks[1], Quaternion.Angle(Quaternion.identity, rightHub.localRotation));
                bool running = moves && (rise > 0 && rise < 1 && (!stopped || testingRight) || lower > 0 && lower < 1);
                motor.pitch = .83f + .23f * Mathf.Sin(Mathf.PI * (lower > 0 ? lower : rise));
                if (running && !motor.isPlaying) motor.Play();
                if (!running && motor.isPlaying) motor.Stop();
                yield return null;
            }
            motor.Stop();
            rig.SetArms(0, 0);
            button.position = rest;
            testView = 0;
            testMask = 0;
            CameraPose();
            bool compared = current.lastHighLeft >= 0 && current.lastHighLeft != State.At(0);
            if (testingLeft && high) current.lastHighLeft = State.At(0);
            current.history[1] = current.history[0];
            current.history[0] = (high ? "Взмах" : "Подъём",
                Observation(1, testingRight, right), Observation(0, testingLeft, left));
            bool ok = (!testingLeft || left == Response.Ok) && (!testingRight || right == Response.Ok);
            WorkshopAudio.Play(ok ? WorkshopSound.StandPassed : WorkshopSound.StandFailed, .16f);
            if (both && high && State.Complete) Say("«Теперь могу помахать обеими! Спасибо!»", 4);
            else if (both && high) Say("Обе руки прошли проверку. Можно вернуть крышку");
            else if (interrupted && compared) Say("Проба завершена. Разборка плеча в этот стенд не входит", 4);
            else if (!ok && mask != 3) Say("Сравните ход рук на той же высоте");
        }

        string Observation(int side, bool tested, Response response)
        {
            if (!tested) return "—";
            return Names[State.At(side)] + "  ·  " +
                (response == Response.Silent ? "стоит" : Mathf.RoundToInt(peaks[side]) + "°");
        }
    }
}
