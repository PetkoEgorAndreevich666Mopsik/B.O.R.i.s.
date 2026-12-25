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
        public DirtPatch ShelfDirt { get; private set; }
        public DirtPatch PlinthDirt { get; private set; }
        public DirtPatch FilterDirt { get; private set; }
        internal DirtPatch NextBodyDust => !DirtPatches[0].IsClean ? DirtPatches[0]
            : !DirtPatches[2].IsClean ? DirtPatches[2] : PlinthDirt && !PlinthDirt.IsClean ? PlinthDirt : null;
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
            ShoulderDirt.Brushed += LookAtSticker;
            ShoulderDirt.ConfigureWarehouseDust();
            label.SetActive(true);
            var panel = System.Array.Find(DirtPatches, p => p.name == "OuterDirt");
            var frame = System.Array.Find(DirtPatches, p => p.name == "FrameDirt");
            FilterDirt = System.Array.Find(DirtPatches, p => p.name == "InnerDirt");
            if (!stickerMount)
            {
                DirtPatches = new[] { panel, FilterDirt, frame, ShoulderDirt };
                return;
            }
            var hull = stickerMount.parent.GetComponent<MeshRenderer>();
            foreach (var screw in Cover.Screws) screw.ShareCoverDust(panel);
            ShelfDirt = ServiceShelf(hull);
            PlinthDirt = HullDust(hull, "PlinthDirt", "Панель 07",
                new Vector3(0, .18f, -.282f), new Vector2(.466f, .113f), false);
            // Explicit save order. The first four bits belong to existing v2 saves.
            DirtPatches = new[] { panel, FilterDirt, frame, ShoulderDirt, ShelfDirt, PlinthDirt };
        }

        // Shallow folded channel under the two controllers. Its sloping face
        // keeps both the pile and the brush visible from the normal bench view.
        static DirtPatch ServiceShelf(MeshRenderer hull)
        {
            Material[] finishes = hull.sharedMaterials;
            Transform Strip(string name, Vector3 center, Vector3 size, string paint)
            {
                var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
                strip.name = name;
                strip.transform.SetParent(hull.transform, false);
                strip.transform.localPosition = center;
                strip.transform.localScale = size;
                strip.GetComponent<MeshRenderer>().sharedMaterial =
                    System.Array.Find(finishes, m => m.name == paint) ?? hull.sharedMaterial;
                return strip.transform;
            }
            var channel = Strip("Dust channel", new Vector3(0, .354f, -.074f),
                new Vector3(.368f, .063f, .012f), "Mira_Deep");
            channel.localRotation = Quaternion.Euler(41f, 0, 0);
            Strip("Channel lip", new Vector3(0, .332f, -.100f), new Vector3(.374f, .012f, .018f), "Mira_Axle");
            return HullDust(channel.GetComponent<MeshRenderer>(), "ShelfDirt", "Полка под блоками",
                new Vector3(0, 0, -.6f), new Vector2(1, 1), true);
        }

        static DirtPatch HullDust(MeshRenderer hull, string name, string label, Vector3 center, Vector2 size, bool inside)
        {
            var area = new GameObject(name);
            area.SetActive(false);
            area.transform.SetParent(hull.transform, false);
            area.transform.localPosition = center;
            area.transform.localScale = new Vector3(size.x, size.y, 1 / hull.transform.localScale.z);
            area.AddComponent<BoxCollider>().size = new Vector3(1, 1, .004f);
            var patch = area.AddComponent<DirtPatch>();
            patch.Configure(label, 0, Vector2.one, 256, hull, inside);
            patch.ConfigureWarehouseDust();
            area.SetActive(true);
            return patch;
        }

        public void RestoreSticker(bool lifted)
        {
            if (IsMira) sticker.SetLifted(lifted, true);
        }

        public bool PressSticker()
        {
            if (!StickerLifted || IsTesting || IsOnDriveStand) return false;
            sticker.SetLifted(false);
            LookAtSticker(default, default);
            return true;
        }

        float nextGlance;
        void LookAtSticker(Vector3 from, Vector3 to)
        {
            if (!serviceHead || IsTesting || Time.time < nextGlance || !isActiveAndEnabled) return;
            nextGlance = Time.time + 2.5f;
            StartCoroutine(StickerGlance());
        }

        IEnumerator StickerGlance()
        {
            for (float t = 0; t < 1; t += Time.deltaTime * 1.4f)
            {
                if (IsTesting) yield break;
                float look = Lift(t,0,.32f,.54f,1);
                serviceHead.localRotation = Quaternion.Euler(-9*look,-13*look,-4*look) * restingHead;
                yield return null;
            }
            if (!IsTesting) serviceHead.localRotation = restingHead;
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
