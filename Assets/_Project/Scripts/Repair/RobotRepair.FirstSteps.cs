using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BORis
{
    public sealed partial class RobotRepair
    {
        BorisMount[] mounts;
        readonly List<Collider> disabledForWalk = new();
        readonly List<GameObject> leftOnBench = new();
        public BorisWalk Walk { get; private set; }
        public bool Leaving => Walk != null && (Walk.IsWalking || Walk.AtCounter);
        public int SeatedLimbs => Mask(false);
        public int WeldedLimbs => Mask(true);
        public BorisMount NextMount => mounts == null ? null : System.Array.Find(mounts, m => !m.Welded);
        public string AssemblyPrompt => NextMount == null ? "Три шва готовы · треугольник — проверка хода"
            : NextMount.Seated ? NextMount.Label + " · проведите по шву" : NextMount.Label + " · возьмите деталь из лотка слева";

        int Mask(bool weld)
        {
            int mask = 0;
            if (mounts != null)
                for (int i = 0; i < mounts.Length; i++)
                    if (weld ? mounts[i].Welded : mounts[i].Seated) mask |= 1 << i;
            return mask;
        }

        internal void PrepareKit(Transform kit)
        {
            if (mounts != null) return;
            var rack = kit.Find("Angled limb rack");
            foreach (Transform child in rack)
                if (child.name == "Foot block" || child.name == "Wrist block") child.gameObject.SetActive(false);

            mounts = new BorisMount[3];
            var parts = new Transform[3];
            Mount(0, "Left shoulder mount", "Second arm", "Вторая рука");
            Mount(1, "Left hip mount", "Left leg", "Левая нога");
            Mount(2, "Right hip mount", "Right leg", "Правая нога");
            // Open-ended ways are fixed to the case. Only the two brass shoes travel with the lid.
            mounts[0].BuildCoverGuides(cover);
            Walk = gameObject.AddComponent<BorisWalk>();
            Walk.Initialize(this, kit, parts);

            void Mount(int index, string anchor, string source, string label)
            {
                var socket = inspectionPivot.Find(anchor).gameObject.AddComponent<BorisMount>();
                socket.Build(rack.Find(source), index, label);
                mounts[index] = socket;
                parts[index] = socket.Part;
            }
        }

        void ShowMounts(bool visible)
        {
            if (mounts != null)
                foreach (var socket in mounts) socket.ShowSocket(visible);
        }

        internal BorisMount MountAt(Collider hit)
        {
            if (mounts != null)
                foreach (var socket in mounts)
                    if (socket.IsSocket(hit) || socket.IsPickup(hit)) return socket;
            return null;
        }

        internal void RestoreLimbs(int seated, int welded)
        {
            for (int i = 0; i < mounts.Length; i++)
            {
                if ((seated & (1 << i)) == 0) continue;
                mounts[i].Seat();
                if ((welded & (1 << i)) != 0) mounts[i].Stroke(0f, 1f, true);
            }
        }

        internal void RestoreCompanion(Transform kit)
        {
            PrepareKit(kit);
            RestoreIntroductionCleaning(7, false);
            RestoreIntroductionRepair(new IntroductionRepair
            {
                drive = IntroductionDrive.Replacement, soldered = true, tested = true, spoken = true,
                seatedLimbs = IntroductionRepair.AllLimbs, weldedLimbs = IntroductionRepair.AllLimbs
            });
            LeaveTools();
            Walk.PlaceAtCounter();
        }

        public bool CanWalk(out string reason)
        {
            reason = "";
            if (!IsIntroduction || Walk == null || !HasSpoken) reason = "Сначала поговорите с Борисом";
            else if (Leaving) reason = "Проверка хода уже началась";
            else if (!CheckAssembly(true, out reason)) return false;
            else if (NextMount != null) reason = NextMount.Label + (NextMount.Seated ? " · завершите шов" : " · опора пуста");
            return reason.Length == 0;
        }

        bool TryWalk(out string reason)
        {
            if (!CanWalk(out reason) || !Walk.TryStart(out reason)) return false;
            EndBorisSpeech();
            LeaveTools();
            return true;
        }

        void LeaveTools()
        {
            foreach (Transform child in transform)
            {
                if (!child.gameObject.activeSelf || child == inspectionPivot) continue;
                if (child.TryGetComponent<RepairPart>(out var part) && part.IsInstalled) continue;
                leftOnBench.Add(child.gameObject);
                child.gameObject.SetActive(false);
            }
            foreach (var c in GetComponentsInChildren<Collider>())
            {
                if (!c.enabled) continue;
                disabledForWalk.Add(c);
                c.enabled = false;
            }
        }

        internal void RetryWalk()
        {
            Walk.ReturnToBench();
            foreach (var child in leftOnBench) child.SetActive(true);
            foreach (var c in disabledForWalk) c.enabled = true;
            leftOnBench.Clear();
            disabledForWalk.Clear();
        }

        internal void AnnounceOpening()
        {
            WorkshopAudio.Play(WorkshopSound.OpenSign, .36f);
            speaking = StartCoroutine(GreetAtCounter());
        }

        IEnumerator GreetAtCounter()
        {
            BorisSubtitle = "C-07 · Первый заказ завершён. Приём открыт.";
            yield return new WaitForSeconds(2.4f);
            if (Walk.UsedCurtains) yield return InviteMira();
            else yield return StayAtCounter();
            speaking = null;
            EndBorisSpeech();
        }

        IEnumerator InviteMira()
        {
            var view = Camera.main;
            var rest = serviceHead.localRotation;
            WorkshopAudio.Play(WorkshopSound.BorisServo, .15f, serviceHead.position);
            BorisSubtitle = "Борис · Мира? Она всё ещё работает на складе?";
            for (float t = 0; t < 3f; t += Time.deltaTime)
            {
                if (t < .85f)
                    serviceHead.localRotation = Quaternion.Slerp(rest, Quaternion.Euler(9, 24, 0), Ease(t, 0, .54f));
                else if (view != null) FaceServiceVisitor(view.transform.position);
                yield return null;
            }
            BorisSubtitle = "Борис · Ну что, напарник… позовём первого клиента?";
            for (float t = 0; t < 4.4f; t += Time.deltaTime)
            {
                if (t < 3.9f && view != null) FaceServiceVisitor(view.transform.position);
                else serviceHead.localRotation = Quaternion.Slerp(serviceHead.localRotation, rest, Ease(t, 3.9f, 4.4f));
                yield return null;
            }
            serviceHead.localRotation = rest;
        }

        IEnumerator StayAtCounter()
        {
            if (speech == null) speech = serviceHead.gameObject.AddComponent<AudioSource>();
            speech.playOnAwake = false;
            WorkshopMix.Set(speech, .64f, WorkshopMix.Channel.Voices);
            ambience = FindAnyObjectByType<WorkshopAmbience>();
            if (ambience != null) ambience.BorisSpeaking = true;
            BorisSubtitle = "Борис · До окна дошёл. Можно останусь?";
            speech.clip = Resources.Load<AudioClip>("WorkshopSounds/BorisAtCounter");
            recordedLine = speech.clip != null; // One recording spans both of Boris's lines.
            if (speech.clip != null) speech.Play();
            yield return new WaitForSeconds(2.85f);
            BorisSubtitle = "Борис · Один у верстака, другой на приёме.";
            yield return new WaitForSeconds(3f);
            recordedLine = false;
            BorisSubtitle = "Мастер · Оставайся.";
            yield return new WaitForSeconds(1.6f);
            BorisSubtitle = "Борис · Договорились. Позови, если нужно второе мнение.";
            speech.clip = Resources.Load<AudioClip>("WorkshopSounds/BorisStay");
            recordedLine = speech.clip != null;
            if (speech.clip != null) speech.Play();
            yield return new WaitForSeconds(4.4f);
        }
    }
}
