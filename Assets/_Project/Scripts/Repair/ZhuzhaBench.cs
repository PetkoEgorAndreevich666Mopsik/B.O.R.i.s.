using System;
using System.Collections;
using UnityEngine;
using Cue = BORis.BobBenchAudio.Cue;

namespace BORis
{
    public sealed partial class ZhuzhaBench : MonoBehaviour
    {
        Workbench bench;
        ZhuzhaCustomer customer;
        ZhuzhaRig rig;
        WorkshopSession session;
        Camera view;
        Action onExit;
        float oldNear;
        bool oldOcclusion;
        GameObject voices;
        CleanerSound running;
        BobBenchAudio tools;
        readonly CleanerDrive left = new(), right = new();
        float roller, leftCover, rightCover, stroke, pressure, poweredFor;
        bool motor, testing, sweeping, journal, guiding, bound;
        string note;
        float until;
        internal RepairHUD GuideHud;
        internal Func<bool> HandleJournal;
        public ZhuzhaBenchState State { get; private set; }
        public bool Busy { get; private set; }
        public bool Powered => motor;
        static float Dt => Mathf.Min(.06f, Time.deltaTime);
        static float Ease(float t) => Mathf.SmoothStep(0, 1, t);

        public static ZhuzhaBench Open(WorkshopSession session, Workbench bench, Camera camera, Action onExit)
        {
            var repair = bench.gameObject.AddComponent<ZhuzhaBench>();
            try
            {
                repair.Bind(session, bench, camera, onExit);
                return repair;
            }
            catch
            {
                repair.enabled = false;
                Destroy(repair);
                throw;
            }
        }

        void Bind(WorkshopSession workshop, Workbench table, Camera camera, Action exit)
        {
            session = workshop;
            bench = table;
            State = session.ZhuzhaState;
            onExit = exit;
            customer = bench.Robot.GetComponent<ZhuzhaCustomer>();
            view = camera;
            oldNear = camera.nearClipPlane;
            oldOcclusion = camera.useOcclusionCulling;
            camera.nearClipPlane = .012f;
            camera.useOcclusionCulling = false;
            customer.Control(true);
            rig = customer.Rig;
            voices = new GameObject("Звук щёток");
            voices.transform.SetParent(transform, false);
            running = new CleanerSound(voices);
            tools = new BobBenchAudio(transform);

            var saved = State.Capture();
            left.Reset(CleanerDrive.Fault.Snag);
            left.Unwind(State.Removed);
            right.Reset(CleanerDrive.Fault.None);
            RestorePose();
            rig.SetLine(State.Removed);
            rig.Spin(0,0);
            SetupParts();
            SetupSand();
            SetupTools();
            driverTargets = bench.GetComponentInChildren<ScrewdriverTool>(true).GetComponentsInChildren<Collider>(true);
            bound = true;
            Pose();
            RestoreCamera(saved);
            if (!saved.started)
            {
                Say("«Я обычно за собой убираю. Честно»", 3);
                SaveView();
            }
        }

        void Say(string text, float duration = 2.8f)
        {
            note = text;
            until = Time.time + duration;
        }

        void Observe()
        {
            if (State.Fixed ? State.CheckedFree : State.SawFault) return;
            State.ObserveFault();
            session.CommitZhuzha();
        }

        void Commit()
        {
            session.CommitZhuzha();
            Pose();
        }

        void RestorePose()
        {
            var saved = State.Capture();
            leftCover = saved.leftOpen ? 1 : 0;
            rightCover = saved.rightOpen ? 1 : 0;
            customer.Pose(State.Left,State.Right,State.Inverted ? 1 : 0,leftCover,rightCover);
        }

        void Pose()
        {
            customer.Pose(State.Left,State.Right,State.Inverted ? 1 : 0,leftCover,rightCover);
            if (!bound) return;
            PoseSand();
            PoseParts();
            AlignTools();
        }

        void Drive()
        {
            bool powered = motor || testing && sweeping;
            if (motor && (poweredFor += Dt) > .65f) Observe();
            left.Advance(Dt, hand == 1 || ToolActive, powered, testing);
            right.Advance(Dt, hand == -1, powered, testing);
            roller = (roller + Dt * right.MotorSpeed) % 360;
            rig.Spin(left.Angle, -right.Angle);
            rig.Run(roller, roller * 4);
            PoseSand();
            PoseParts();
            AlignTools();
            if (pressure > 0 || stroke != 0)
            {
                if (hand == 0) pressure = Mathf.MoveTowards(pressure, 0, Dt * 7);
                stroke = Mathf.MoveTowards(stroke, 0, Dt * 5);
                rig.Bend(pressure, stroke);
            }
            rig.PressBelt(beltSide, Dt);
            float blink = Mathf.Clamp01(1 - Mathf.Abs(Mathf.Repeat(Time.time, 4.3f) - 1) * 10);
            rig.SetEyes(blink, powered || testing ? 1 : 0, State.Finished ? 1 : 0);
            running.Draw(left, right, testing, State.Removed, Dt);
        }

        void Run(IEnumerator action)
        {
            stationary = false;
            hover = null;
            Busy = true;
            until = 0;
            StartCoroutine(Perform(action));
        }

        IEnumerator Perform(IEnumerator action)
        {
            yield return action;
            Busy = false;
        }

        void Test()
        {
            if (!State.Complete || leftCover + rightCover > 0)
            {
                Say("Сначала соберите щётки и закройте крышки ремней.");
                return;
            }
            if (!State.Inverted) { StartPass(); return; }
            poweredFor = 0;
            motor = !motor;
            WorkshopAudio.Play(WorkshopSound.LatchSnap,.16f,bench.TestButton.transform.position);
        }

        IEnumerator Cover(bool lhs)
        {
            float from = lhs ? leftCover : rightCover;
            for (float t = 0; t < 1; t += Dt / .38f)
            {
                float value = from == 0 ? Ease(t) : 1 - Ease(t);
                if (lhs) leftCover = value;
                else rightCover = value;
                Pose();
                yield return null;
            }
            if (lhs) leftCover = 1 - from;
            else rightCover = 1 - from;
            State.SaveLid(lhs,from == 0);
            Commit();
            WorkshopAudio.Play(WorkshopSound.LatchSnap,.16f);
        }

        void Interrupt()
        {
            StopAllCoroutines();
            stationary = false;
            Busy = testing = sweeping = false;
            ReleaseGrip();
            ReleaseTool();
            CancelPartAction();
            CancelSand();
            RestorePose();
            Pose();
        }

        void OnDisable()
        {
            StopAllCoroutines();
            // When unloading the scene Unity can release the independently
            // instantiated chassis or sand props before disabling the bench.
            bool live = gameObject.scene.isLoaded && customer && rig != null && rig.Root &&
                session && bench && sweep != null && sweep.Tray && sweep.Tin;
            if (bound)
            {
                if (live)
                {
                    Interrupt();
                    SaveView();
                    if (GuideHud) GuideHud.HideZhuzhaGuide();
                }
                DisposeTools();
                if (live) DisposeSand();
                DisposeParts();
                bound = false;
            }
            if (live)
            {
                rig.Bend(0,0);
                rig.PressBelt(0,1);
                rig.Roll(0);
                if (customer) customer.Control(false);
            }
            if (view)
            {
                view.nearClipPlane = oldNear;
                view.useOcclusionCulling = oldOcclusion;
            }
            tools?.Dispose();
            running?.Dispose();
            if (voices) Destroy(voices);
            rig = null;
        }
    }
}
