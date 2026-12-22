using System;
using System.Collections;
using UnityEngine;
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
        Workbench bench;
        WorkbenchCarry carry;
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

        BobBenchAudio sound;
        Camera view;
        Action<BobBenchState> save;
        BobBenchState[] cases;
        BobBenchState.Table Table => State.table;
        int index;
        Load load => Table.meal ? Load.Meal : Table.cup ? Load.Cup : Load.Empty;
        bool service => !Table.raised;
        bool stand => Table.closeUp;
        float lift, turn, support, reset;
        string note, contextHint;
        bool buyingGear, spinning;
        float noteUntil;
        public BobBenchState State => cases[index];
        public bool Busy { get; private set; }
        bool OnPad => Table.onStand;
        // Entering the bench completes the drawer animation immediately.
        // The transfer was already saved before its display mesh started moving.
        bool StockDriveReady => session && session.SpareDriveOnBench;
        // Only the standalone training bench has no terminal and comes pre-stocked.
        bool StockGearReady => session ? session.SpareGearOnBench : Demo;
        bool OpenLid => State.Off(Part.DriveLid);
        bool Demo => cases.Length > 1;
        static float Dt => Mathf.Min(.06f, Time.deltaTime);
        static float Ease(float t) => Mathf.SmoothStep(0,1,t);

        public void Bind(BobServiceRig model, Camera camera, Transform screwdriver, BobBenchState[] repairs,
                         Action<BobBenchState> checkpoint)
        {
            view = camera;
            bench = GetComponent<Workbench>();
            driverTargets = screwdriver.GetComponentsInChildren<Collider>(true);
            carry = new WorkbenchCarry(transform,view);
            rig = model;
            rig.Prepare(transform);
            sound = new BobBenchAudio(transform);
            cases = repairs;
            save = checkpoint;
            StartCase();
        }

        void StartCase()
        {
            lift = 0;
            turn = Table.angle;
            support = Table.raised ? 1 : 0;
            SetupFasteners();
            Home();
            Pose();
            PositionCamera();
            if (!Table.greeted)
            {
                Table.greeted = true;
                if (State.Complete && !State.Finished && !State.SawFault)
                    Say("«Я принёс посуду с работы. С чашкой всё в порядке, а вот с обедом…»", 5);
                save(State);
            }
        }

        void Pose(Part part = Part.None, float t = 0, GearKind gear = GearKind.Empty)
        {
            rig.Stock(StockDriveReady,State.Replacement,StockGearReady);
            rig.Support(support,Table.tray,Table.cup,Table.meal);
            rig.Pose(State,true,load,lift,part,t,gear,turn);
            PoseFasteners();
            if (bench.DriveStand) bench.DriveStand.ShowDrive(OnPad,spinning,
                State.TestedDrive ? State.Installed != GearKind.Worn : null,OpenLid);
            carry.Apply();
        }

        void Say(string message, float duration = 3)
        {
            note = message;
            noteUntil = Time.time + duration;
        }

        void Commit()
        {
            Table.angle = turn;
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

        void Tilt()
        {
            if (!State.Complete) { Say("Сначала соберите Боба и закрепите все винты"); return; }
            if (Table.tray) { Say("Верните посуду на полку, а поднос на стол"); return; }
            DropDriver();
            Run(RaiseSupport());
        }

        IEnumerator RaiseSupport()
        {
            WorkshopAudio.Play(WorkshopSound.LeverPress,.25f,rig.Lever.position);
            float from = support;
            yaw = pitch = 0;
            zoom = 1;
            yield return new WaitForSeconds(.1f);
            WorkshopAudio.Play(WorkshopSound.HingeMotion,.22f,rig.Lever.position);
            for (float t=0; t<1; t+=Dt/1.18f)
            {
                support = Mathf.Lerp(from,1-from,Ease(t));
                Pose();
                PositionCamera();
                yield return null;
            }
            Table.raised = !Table.raised;
            support = Table.raised ? 1 : 0;
            Commit();
            PositionCamera();
            WorkshopAudio.Play(WorkshopSound.FrameCatch,.23f,rig.Lever.position);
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
            DropDriver();
            if (!service)
            {
                if (Table.tray) Run(Raise());
                else Say("Поставьте поднос на ладонь Боба");
            }
            else if (OnPad && OpenLid) Say("Для пуска закройте редуктор. Открытую передачу можно повернуть вручную.");
            else if (OnPad) Run(Spin());
            else Say(State.Complete ? "Поднимите опору рычагом справа" : "Для проверки установите привод на стенд");
        }

        IEnumerator Raise()
        {
            WorkshopAudio.Play(WorkshopSound.TestStart,.18f);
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
            yield return new WaitForSeconds(.68f);
            yield return Lower();
        }

        IEnumerator Spin()
        {
            spinning = true;
            WorkshopAudio.Play(WorkshopSound.StandStart,.18f);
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
            spinning = false;
            State.Spin();
            WorkshopAudio.Play(bad ? WorkshopSound.StandFailed : WorkshopSound.StandPassed,.17f);
            Commit();
            Say(bad ? "Вал заедает даже без ремня." : "Вал крутится ровно, без рывков.");
        }

        IEnumerator Shift(Part part)
        {
            bool back = State.Off(part);
            for (float t=0;t<1;t+=Dt/.4f)
            {
                Pose(part,back ? 1-Ease(t) : Ease(t));
                yield return null;
            }
            State.Toggle(part);
            Commit();
            WorkshopAudio.Play(back ? WorkshopSound.ConnectorOn : WorkshopSound.ConnectorOff,.22f);
        }

        void OnDisable()
        {
            if (rig == null) return;
            StopAllCoroutines();
            carry.Cancel();
            DropDriver();
            DisposeFasteners();
            if (bench && bench.DriveStand) bench.DriveStand.ClearDrive();
            sound.Dispose();
            if (Demo) rig.Dispose();
            else
            {
                if (view)
                {
                    view.nearClipPlane = previousNear;
                    view.useOcclusionCulling = previousOcclusion;
                }
                if (customer && customer.Rig.Root) customer.Control(false);
            }
            rig = null;
        }
    }
}
