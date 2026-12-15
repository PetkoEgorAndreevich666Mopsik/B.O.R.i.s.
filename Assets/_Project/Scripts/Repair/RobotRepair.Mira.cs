using System.Collections;
using UnityEngine;

namespace BORis
{
    public sealed partial class RobotRepair
    {
        MiraSticker sticker;
        public bool IsMira => sticker != null;
        public bool StickerLifted => IsMira && sticker.Lifted;
        public bool StickerKept => IsMira && !StickerLifted;
        public DirtPatch ShoulderDirt { get; private set; }
        public string MiraFarewell => MiraThanks(StickerKept);
        internal static string MiraThanks(bool kept) => kept
            ? "И кораблик на месте! Его мне девочка с парома подарила. Спасибо, что сберегли."
            : "Песок больше не хрустит. Ой, уголок отошёл… Дома подклею. Спасибо!";

        // The older practice bench shares the maintenance prefab, but not this commission.
        public void PrepareMira()
        {
            if (IsMira) return;
            var label = new GameObject("ShoulderSticker");
            label.SetActive(false);
            label.transform.SetParent(shoulder, false);
            label.transform.localPosition = new Vector3(.016f, 0, -.164f);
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

        IEnumerator InspectShoulder()
        {
            WorkshopAudio.Play(WorkshopSound.BorisServo, .14f, shoulder.position);
            for (float elapsed = 0; elapsed < testDuration; elapsed += Time.deltaTime)
            {
                float t = elapsed / testDuration;
                float turn = Mathf.SmoothStep(0, 1, (t - .09f) / .36f)
                    - Mathf.SmoothStep(0, 1, (t - .66f) / .29f);
                shoulder.localRotation = restingShoulder * Quaternion.AngleAxis(turn * -19f, Vector3.forward);
                if (serviceHead != null)
                {
                    float look = Mathf.SmoothStep(0, 1, t / .3f) - Mathf.SmoothStep(0, 1, (t - .76f) / .24f);
                    serviceHead.localRotation = Quaternion.Euler(-16 * look, -23 * look, -6 * look) * restingHead;
                }
                yield return null;
            }
            if (serviceHead != null) serviceHead.localRotation = restingHead;
            shoulder.localRotation = restingShoulder;
            TestResult = RobotTestResult.Passed;
            testRoutine = null;
        }
    }
}
