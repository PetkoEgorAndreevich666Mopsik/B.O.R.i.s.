using System.Collections;
using UnityEngine;

namespace BORis
{
    public sealed partial class RobotRepair
    {
        [SerializeField] Transform stickerMount;
        MiraSticker sticker;
        Transform miraElbow, miraWrist;
        Quaternion elbowRest, wristRest;
        public bool IsMira => sticker != null;
        public bool StickerLifted => IsMira && sticker.Lifted;
        public bool StickerKept => IsMira && !StickerLifted;
        public DirtPatch ShoulderDirt { get; private set; }
        public string MiraFarewell => MiraThanks(StickerKept);
        internal static string MiraThanks(bool kept) => kept
            ? "И кораблик на месте! Его мне девочка с парома подарила. Спасибо, что сберегли."
            : "Песок больше не хрустит. Ой, уголок отошёл… Дома подклею. Спасибо!";

        // The optional joints follow the bearing, with a little delay at the wrist.
        public void PrepareMira()
        {
            if (IsMira) return;
            var label = new GameObject("ShoulderSticker");
            label.SetActive(false);
            label.transform.SetParent(stickerMount ? stickerMount : shoulder, false);
            label.transform.localPosition = stickerMount ? Vector3.zero : new Vector3(.016f, 0, -.164f);
            miraElbow = shoulder.Find("UpperL/LowerL");
            if (miraElbow)
            {
                miraWrist = miraElbow.Find("HandL");
                elbowRest = miraElbow.localRotation;
                wristRest = miraWrist.localRotation;
            }
            sticker = label.AddComponent<MiraSticker>();
            sticker.Build();
            ShoulderDirt = label.AddComponent<DirtPatch>();
            ShoulderDirt.Configure("Плечо Миры", 721, new Vector2(.8f, .8f), 128);
            ShoulderDirt.Brushed += sticker.Brush;
            label.SetActive(true);
            var patches = DirtPatches;
            System.Array.Resize(ref patches, patches.Length + 1);
            patches[^1] = ShoulderDirt;
            DirtPatches = patches;
        }

        public void RestoreSticker(bool lifted)
        {
            if (IsMira) sticker.SetLifted(lifted, true);
        }

        public bool PressSticker()
        {
            if (!StickerLifted || IsTesting || IsOnDriveStand) return false;
            sticker.SetLifted(false);
            return true;
        }

        internal string ShoulderHint(bool brush)
        {
            if (StickerLifted) return brush ? "Уголок отошёл · 1 — убрать щётку" : "ЛКМ · Прижать уголок";
            if (!ShoulderDirt.IsClean) return brush ? "Ведите от центра к краям" : "Пыль на наклейке · 1 — щётка";
            if (TestResult == RobotTestResult.Passed) return "Кораблик на месте";
            if (CanRunTest(out _)) return brush ? "Плечо чистое · 1 — убрать щётку" : "ЛКМ · Осмотреть плечо";
            return "Плечо чистое · наклейка держится";
        }

        static float Lift(float t, float start, float raised, float lower, float end) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, raised, t))
            - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(lower, end, t));

        void PoseMiraArm(float t, bool atWindow)
        {
            float turn = Lift(t, .09f, .45f, .63f, .90f);
            shoulder.localRotation = restingShoulder * Quaternion.AngleAxis(turn * (atWindow ? 32 : 19), Vector3.right);
            if (!miraElbow) return;
            float bend = Lift(t, .16f, .51f, .68f, .95f);
            float curl = Lift(t, .21f, .57f, .72f, 1);
            miraElbow.localRotation = elbowRest * Quaternion.Euler(bend * (atWindow ? 22 : 11), 0, -bend * 4);
            miraWrist.localRotation = wristRest * Quaternion.Euler(-curl * 12, curl * -9, 0);
        }

        IEnumerator InspectShoulder()
        {
            WorkshopAudio.Play(WorkshopSound.BorisServo, .14f, shoulder.position);
            for (float elapsed = 0; elapsed < testDuration; elapsed += Time.deltaTime)
            {
                float t = elapsed / testDuration;
                PoseMiraArm(t, false);
                if (serviceHead != null)
                {
                    float look = Lift(t, 0, .3f, .67f, .96f);
                    float nod = Lift(t, .65f, .77f, .8f, 1);
                    serviceHead.localRotation = Quaternion.Euler(-18 * look - 5 * nod, -23 * look, -6 * look) * restingHead;
                }
                yield return null;
            }
            if (serviceHead != null) serviceHead.localRotation = restingHead;
            PoseMiraArm(0, false);
            TestResult = RobotTestResult.Passed;
            testRoutine = null;
        }
    }
}
