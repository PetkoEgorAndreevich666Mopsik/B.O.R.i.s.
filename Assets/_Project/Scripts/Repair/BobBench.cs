using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Part = BORis.BobBenchState.Part;
using GearKind = BORis.BobBenchState.GearKind;
using Load = BORis.BobBenchState.Load;
using Cue = BORis.BobBenchAudio.Cue;

namespace BORis
{
    public sealed partial class BobBench : MonoBehaviour
    {
        BobServiceRig rig;
        WorkshopSession session;
        BobCustomer customer;
        GameObject pull;
        Action onExit;
        float previousNear;
        bool previousOcclusion;

        public static BobBench Open(WorkshopSession session, Workbench bench, Camera camera, Action onExit)
        {
            var customer = bench.Robot.GetComponent<BobCustomer>();
            var tool = bench.GetComponentInChildren<ScrewdriverTool>(true);
            var playing = bench.gameObject.AddComponent<BobBench>();
            playing.session = session;
            playing.onExit = onExit;
            playing.customer = customer;
            playing.previousNear = camera.nearClipPlane;
            playing.previousOcclusion = camera.useOcclusionCulling;
            camera.nearClipPlane = .025f;
            camera.useOcclusionCulling = false;
            // The switch hangs directly between the camera and the open lid.
            playing.pull = GameObject.Find("Task light pull");
            if (playing.pull) playing.pull.SetActive(false);
            customer.Control(true);
            playing.Bind(customer.Rig,camera,tool.transform,new[] {session.BobState}, state => session.SaveBob(state));
            return playing;
        }

        void Leave()
        {
            enabled = false;
            onExit();
            Destroy(this);
        }

        void SwapModule()
        {
            if (!session.SpareDriveOnBench)
            {
                Say((RepairHUD.ShowControlHints ? "Esc   ·   " : "") + (session.SpareDriveDelivered
                    ? "Возьмите ПР-2 из правого ящика А-02." : session.SpareDriveOrdered
                    ? "Заберите коробку у окна." : "Закажите привод на терминале или восстановите родной блок."));
                return;
            }
            Run(Exchange());
        }

        IEnumerator Exchange()
        {
            for (float t=0;t<1;t+=Dt/.76f)
            {
                rig.Exchange(Ease(t));
                yield return null;
            }
            turn = 0;
            State.ExchangeDrive();
            Commit();
            sound.Play(Cue.Module);
            Say(State.Replacement ? "Новый ПР-2 на стенде. Проверьте ход вала." : "Родной привод на стенде.");
        }
        BobBenchAudio sound;
        Transform driver;
        Pose toolHome;
        Camera view;
        Action<BobBenchState> save;
        BobBenchState[] cases;
        int index;
        Load load = Load.Cup;
        bool service, stand;
        float lift, turn, fade, reset, screw;
        readonly Dictionary<Part,float> pausedBolts = new();
        readonly Dictionary<Part,MeshFilter> ghostBolts = new();
        Material ghostMaterial;
        MaterialPropertyBlock ghostTint;

        void LateUpdate()
        {
            if (!ghostMaterial || rig == null || !service || stand) return;
            foreach (var pair in ghostBolts)
            {
                var part = pair.Key;
                if (!State.Off(part) || pausedBolts.ContainsKey(part) || State.Blocked(part) != null
                    || movingPart == part || movingPart == Part.Drive || movingPart == Part.Vest || movingPart == Part.Skirt) continue;
                if (!pair.Value) continue;
                var seat = new Pose(rig.Seat(part), pair.Value.transform.parent.rotation);
                ScrewFastener.DrawGhost(pair.Value, seat, ghostMaterial, ghostTint, view, hover == part);
            }
        }

        Part movingPart;
        string note;
        float noteUntil;
        public BobBenchState State => cases[index];
        public bool Busy { get; private set; }
        bool OnPad => State.Off(Part.Drive);
        bool OpenLid => State.Off(Part.DriveLid);
        bool Demo => cases.Length > 1;
        static float Dt => Mathf.Min(.06f, Time.deltaTime);
        static float Ease(float t) => Mathf.SmoothStep(0,1,t);

        public void Bind(BobServiceRig model, Camera camera, Transform screwdriver, BobBenchState[] repairs,
                         Action<BobBenchState> checkpoint, Material previewGhost = null)
        {
            view = camera;
            driver = screwdriver;
            toolHome = new Pose(driver.position,driver.rotation);
            rig = model;
            rig.Prepare(transform);
            ghostMaterial = customer ? customer.GetComponent<RobotRepair>().Cover.Screws[0].GhostMaterial : previewGhost;
            if (ghostMaterial)
            {
                ghostTint = new MaterialPropertyBlock();
                foreach (var part in Parts)
                    if (Bolt(part)) ghostBolts.Add(part,rig.Node(part.ToString()).GetComponent<MeshFilter>());
            }
            sound = new BobBenchAudio(transform);
            cases = repairs;
            save = checkpoint;
            StartCase();
        }

        void StartCase()
        {
            pausedBolts.Clear();
            service = !State.Complete;
            stand = OnPad;
            lift = turn = 0;
            load = State.SawFault || State.Fixed ? Load.Meal : Load.Cup;
            Home();
            Pose();
            PositionCamera();
            Say(State.Complete ? "«Сегодня уронил чужой обед. Очень хочу завтра обойтись без этого»" :
                                 "Детали на прежних местах. Можно продолжать ремонт.", 6);
        }

        void Pose(Part part = Part.None, float t = 0, GearKind gear = GearKind.Empty)
        {
            movingPart = part;
            if (session) rig.Stock(service && session.SpareDriveOnBench,State.Replacement);
            rig.Pose(State,service,load,lift,part,t,gear,turn,pausedBolts);
        }

        void Say(string message, float duration = 3)
        {
            note = message;
            noteUntil = Time.time + duration;
        }

        void Commit()
        {
            save(State);
            Pose();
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

        IEnumerator ChangeView(Action switchView)
        {
            for (float t=0;t<1;t+=Dt/.17f) { fade = Ease(t); yield return null; }
            fade = 1;
            switchView();
            Home();
            Pose();
            PositionCamera();
            for (float t=0;t<1;t+=Dt/.22f) { fade = 1-Ease(t); yield return null; }
            fade = 0;
        }

        void SwapView()
        {
            if (!State.Complete) { Say("Сначала соберите Боба и закрепите обе пуговицы"); return; }
            Run(ChangeView(() =>
            {
                service = !service;
                lift = 0;
                if (!service && State.Fixed) load = Load.Meal;
                if (!service) Say("Выберите нагрузку и поднимите поднос");
                else if (RepairHUD.ShowControlHints) Say(SettingsMenu.ToggleHoldEnabled
                    ? "ЛКМ по детали или крепежу" : "ЛКМ по детали  ·  удерживайте на крепеже");
            }));
        }

        void Select(Load choice)
        {
            if (service || choice == load) return;
            Run(SetLoad(choice));
        }

        IEnumerator SetLoad(Load choice)
        {
            yield return Lower();
            load = choice;
            Pose();
            sound.Play(load == Load.Cup ? Cue.Cup : load == Load.Meal ? Cue.Meal : Cue.Tick);
        }

        IEnumerator Lower()
        {
            if (lift == 0) yield break;
            for (float t=0;t<1;t+=Dt/.77f)
            {
                lift = 1-Ease(t);
                sound.Motor(.45f*Mathf.Sin(Mathf.PI*t));
                Pose();
                yield return null;
            }
            lift = 0;
            sound.Motor(0);
            Pose();
        }

        void Test()
        {
            if (!service) Run(Raise());
            else if (stand && State.Off(Part.Gear)) Say("Перед пуском установите шестерню на ось.");
            else if (stand) Run(InstallAndTest());
            else SwapView();
        }

        IEnumerator Raise()
        {
            yield return Lower();
            noteUntil = 0;
            bool fail = State.Fails(load), caught = false, jammed = false;
            for (float t=0;t<1;t+=Dt/2.05f)
            {
                lift = Ease(t);
                if (fail && !jammed && lift >= .53f)
                {
                    jammed = true;
                    sound.Play(State.Slip ? Cue.Belt : Cue.Jam);
                }
                if (fail && !caught && lift >= .69f) { caught = true; sound.Play(Cue.Rattle); }
                sound.Motor(jammed ? (State.Slip && !caught ? .85f : 0) : .77f*Mathf.Sin(Mathf.PI*t));
                Pose();
                yield return null;
            }
            lift = 1;
            sound.Motor(0);
            State.Test(load);
            Commit();
            if (!fail) sound.Play(load == Load.Meal ? Cue.Success : Cue.Tick);
            Say(fail ? State.Slip ? "Мотор гудел дальше, а поднос остановился." :
                                     "Сухой щелчок. Обед едва не соскользнул." :
                load == Load.Meal ? "«Вот теперь я смогу подать обед. Спасибо!»" :
                load == Load.Cup ? "Чашка поднялась ровно." : "Пустой поднос поднялся ровно.", 5);
        }

        IEnumerator InstallAndTest()
        {
            if (OpenLid) yield return Transfer(Part.DriveLid,GearKind.Empty);
            yield return Transfer(Part.Drive,GearKind.Empty);
            bool bad = State.Installed == GearKind.Worn;
            bool click = false;
            float start = turn;
            float arc = Mathf.Repeat(start-135,360);
            if (arc < 45) arc += 360;
            for (float t=0;t<1;t+=Dt/1.15f)
            {
                float u = Ease(t);
                bool stop = bad && u*576 >= arc;
                if (stop && !click) { click = true; sound.Play(Cue.Jam); }
                turn = start - (stop ? arc + 5*Mathf.Sin(45*t)*(1-u) : 576*u);
                sound.Motor(stop ? 0 : .9f*Mathf.Sin(Mathf.PI*t));
                Pose();
                yield return null;
            }
            sound.Motor(0);
            turn = Mathf.Repeat(start-(bad ? arc : 576),360);
            State.TestInstalledDrive();
            Commit();
            Say(bad ? "Вал заедает даже без ремня." : "Вал крутится ровно, без рывков.");
        }

        static bool Bolt(Part p) => p is Part.StudTop or Part.StudLow or Part.StudL or Part.StudR
                                        or Part.DriveA or Part.DriveB;

        void Act(Part p, GearKind wheel)
        {
            if (p == Part.None) return;
            string reason = State.Blocked(p);
            if (reason != null) { Say(reason); return; }
            if (p == Part.Gear && State.Installed != GearKind.Empty && State.Installed != wheel)
            { Say("Сначала снимите шестерню из редуктора"); return; }
            noteUntil = 0;
            Run(Transfer(p,wheel));
        }

        static float BoltTravel(bool installing, float t)
        {
            if (installing)
                return t < .24f ? Mathf.Lerp(1,.34f,t/.24f) : .34f*(1-Mathf.InverseLerp(.24f,1,t));
            return t < .68f ? .34f*t/.68f : Mathf.Lerp(.34f,1,Mathf.InverseLerp(.68f,1,t));
        }

        IEnumerator Transfer(Part p, GearKind gear)
        {
            bool loose = State.Off(p), bolt = Bolt(p);
            bool requiresHold = bolt && !SettingsMenu.ToggleHoldEnabled;
            var node = rig.Node(p.ToString());
            float duration = bolt ? .87f : p is Part.Tension or Part.Plug ? .41f : p == Part.Drive ? .85f : .61f;
            if (p == Part.Drive && loose && stand) yield return Focus(false);
            turn = 0;
            float start = 0;
            if (bolt && pausedBolts.TryGetValue(p, out float travel))
                start = loose ? Mathf.Lerp(1,.24f,travel/.34f) : .68f*travel/.34f;
            for (float t=start;t<1;t+=Dt/duration)
            {
                float u = loose ? 1-t : t;
                if (bolt)
                {
                    bool working = loose || t < .68f;
                    var mouse = Mouse.current;
                    if (Time.timeScale != 0 && working && (mouse == null || mouse.rightButton.wasPressedThisFrame
                        || requiresHold && !mouse.leftButton.isPressed
                        || !requiresHold && t > start && mouse.leftButton.wasPressedThisFrame))
                    {
                        if (!loose || t >= .24f) pausedBolts[p] = BoltTravel(loose,t);
                        ResetTool();
                        Pose();
                        Say("Вращение приостановлено");
                        yield break;
                    }
                    screw = Mathf.Clamp01(t/(loose ? 1 : .68f));
                    u = BoltTravel(loose,t);
                }
                Pose(p,u,gear);
                if (bolt && u < .34f)
                {
                    driver.SetPositionAndRotation(node.position - node.forward*.013f,
                        node.rotation*Quaternion.Euler(-90,0,0));
                    sound.Driver(.8f);
                }
                else if (bolt) ResetTool(false);
                yield return null;
            }
            if (bolt)
            {
                pausedBolts.Remove(p);
                ResetTool();
            }
            if (p == Part.Gear)
            {
                State.SwapGear(loose ? gear : GearKind.Empty);
                if (!loose) turn = 0;
            }
            else State.Toggle(p);
            if (!loose && p is Part.Vest or Part.Skirt or Part.Drive)
            {
                foreach (var fastener in Parts)
                    if (Bolt(fastener) && State.Blocked(fastener) != null) pausedBolts.Remove(fastener);
            }
            Commit();
            sound.Play(p switch {
                Part.Gear => Cue.Gear, Part.Drive => Cue.Module, Part.Belt => Cue.Belt, Part.Plug => Cue.Plug,
                Part.DriveLid or Part.Vest or Part.Skirt => Cue.Panel, Part.Low => Cue.Gear,
                _ => bolt && !loose ? Cue.Bolt : Cue.Tick });
            if (p == Part.Drive && !loose) yield return Focus(true);
            if (State.Complete) Say("Корпус закрыт. Верните Боба к подносу.");
            else if (p == Part.Tension && loose) Say("Ролик прижат к ремню.");
        }

        void ResetTool(bool clear = true)
        {
            if (clear) screw = 0;
            sound.Driver(0);
            if (driver) driver.SetPositionAndRotation(toolHome.position,toolHome.rotation);
        }

        void OnDisable()
        {
            if (rig == null) return;
            StopAllCoroutines();
            ResetTool();
            sound.Dispose();
            if (Demo) rig.Dispose();
            else
            {
                if (view)
                {
                    view.nearClipPlane = previousNear;
                    view.useOcclusionCulling = previousOcclusion;
                }
                if (pull) pull.SetActive(true);
                if (customer && customer.Rig.Root) customer.Control(false);
            }
            rig = null;
        }
    }
}
