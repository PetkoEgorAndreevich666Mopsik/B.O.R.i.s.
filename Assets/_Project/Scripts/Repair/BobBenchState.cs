using System.Collections.Generic;
using UnityEngine;

namespace BORis
{
    public sealed class BobBenchState
    {
        public enum Part
        {
            None, StudTop, StudLow, Vest, StudR, StudL, Skirt, Plug, Tension,
            Belt, Low, DriveA, DriveB, Drive, DriveLid, Gear
        }

        public enum Load { Empty, Cup, Meal }
        public enum GearKind { Worn, New, Empty }

        // Positions are local to this bench, so profiles also work in a rotated workshop.
        [System.Serializable]
        public sealed class Table
        {
            public bool raised, tray, cup, meal, onStand, greeted, closeUp;
            public float angle;
            public List<Placement> loose = new();

            public bool Parked(Part part, GearKind wheel = GearKind.Empty) =>
                loose.Exists(x => x.part == part && x.wheel == wheel);
            public void Forget(Part part, GearKind wheel = GearKind.Empty) =>
                loose.RemoveAll(x => x.part == part && x.wheel == wheel);
            public void Place(Part part, Transform bench, Pose pose, GearKind wheel = GearKind.Empty)
            {
                Forget(part,wheel);
                loose.Add(new Placement {part = part, wheel = wheel, point = bench.InverseTransformPoint(pose.position),
                    rotation = Quaternion.Inverse(bench.rotation) * pose.rotation});
            }
        }

        [System.Serializable]
        public struct Placement
        {
            public Part part;
            public GearKind wheel;
            public Vector3 point;
            public Quaternion rotation;
        }

        public Table table = new();
        public readonly float[] threads = new float[32];

        public void SetThread(Part part, float travel)
        {
            threads[(int)part] = travel;
            Finished = false;
        }

        bool Loose(Part part) => Off(part) || threads[(int)part] != 0;

        readonly HashSet<Part> removed = new HashSet<Part>();
        GearKind original;
        bool originalTested, replacementTested;

        public BobBenchState(bool slip = false)
        {
            Slip = slip;
            Aligned = !slip;
            original = slip ? GearKind.New : GearKind.Worn;
        }

        public bool Slip { get; }
        public bool Complete => removed.Count == 0 && Installed != GearKind.Empty && System.Array.TrueForAll(threads, value => value == 0);
        public bool Fixed => Aligned && Installed == GearKind.New;
        public bool Finished { get; private set; }
        public bool Aligned { get; private set; }
        public bool SawFault { get; private set; }
        public bool Replacement { get; private set; }
        public bool GearUsed { get; private set; }
        public bool TestedDrive => Replacement ? replacementTested : originalTested;
        internal bool NewGearInOriginal => original == GearKind.New;
        public GearKind Installed => Replacement ? GearKind.New : original;

        public bool Off(Part part) => part == Part.Gear ? Installed == GearKind.Empty : removed.Contains(part);

        // Each part needs access from the outside and support from the inside.
        public string Blocked(Part part)
        {
            switch (part)
            {
                case Part.StudTop:
                case Part.StudLow:
                    return Off(Part.Vest) ? "Сначала верните жилет" : null;
                case Part.Vest:
                    if (!Off(Part.StudTop) || !Off(Part.StudLow)) return "Освободите обе пуговицы жилета";
                    return Loose(Part.StudR) || Loose(Part.StudL) ? "Закрепите нижнюю крышку" : null;
                case Part.StudR:
                case Part.StudL:
                    if (!Off(Part.Vest)) return "Сначала снимите жилет";
                    return Off(Part.Skirt) ? "Верните нижнюю крышку" : null;
                case Part.Skirt:
                    if (!Off(Part.StudR) || !Off(Part.StudL)) return "Освободите оба винта нижней крышки";
                    return Off(Part.Plug) ? "Подключите вилку привода" : null;
                case Part.Plug:
                    if (!Off(Part.Skirt)) return "Снимите нижнюю крышку";
                    return Off(Part.Tension) ? "Верните ролик к ремню" : null;
                case Part.Tension:
                    if (!Off(Part.Plug)) return "Отсоедините вилку привода";
                    return Off(Part.Belt) ? "Сначала наденьте ремень" : null;
                case Part.Belt:
                    if (!Off(Part.Tension)) return "Отведите ролик от ремня";
                    return Off(Part.Low) ? "Верните малый шкив на вал" : null;
                case Part.Low:
                    if (!Off(Part.Belt)) return "Сначала снимите ремень";
                    return Loose(Part.DriveA) || Loose(Part.DriveB) ? "Закрепите привод обоими винтами" : null;
                case Part.DriveA:
                case Part.DriveB:
                    if (!Off(Part.Low)) return "Снимите малый шкив";
                    return Off(Part.Drive) ? "Установите привод в гнездо" : null;
                case Part.Drive:
                    if (!Off(Part.DriveA) || !Off(Part.DriveB)) return "Освободите оба винта привода";
                    return Off(Part.DriveLid) ? "Закройте редуктор" : null;
                case Part.DriveLid:
                    if (!Off(Part.Drive) || !table.onStand) return "Перенесите привод на стенд";
                    if (Replacement) return "На новом ПР-2 заводская пломба";
                    return Off(Part.Gear) ? "Установите шестерню на ось" : null;
                case Part.Gear:
                    return Off(Part.DriveLid) ? null : "Снимите крышку редуктора";
                default:
                    return "Выберите деталь";
            }
        }

        public string Toggle(Part part)
        {
            string reason = Blocked(part);
            if (reason != null) return reason;
            if (part == Part.Gear) return "Выберите шестерню";

            if (!removed.Remove(part)) removed.Add(part);
            else if (part == Part.Tension) Aligned = true;
            table.Forget(part);
            if (part == Part.Drive)
            {
                table.onStand = Off(part);
                table.closeUp = false;
            }
            Finished = false;
            return null;
        }

        public string SwapGear(GearKind kind)
        {
            string reason = Blocked(Part.Gear);
            if (reason != null) return reason;
            if (kind == GearKind.Empty)
            {
                if (Off(Part.Gear)) return "Ось уже свободна";
            }
            else
            {
                if (!Off(Part.Gear)) return "Сначала снимите шестерню с оси";
                if (kind != GearKind.New && (kind != GearKind.Worn || Slip)) return "Выберите шестерню из лотка";
            }

            table.Forget(Part.Gear,kind);
            original = kind;
            if (!Slip && kind == GearKind.New) GearUsed = true;
            originalTested = false;
            Finished = false;
            return null;
        }

        public string ExchangeDrive()
        {
            if (Slip) return "На стенде нет запасного ПР-2";
            if (!Off(Part.Drive) || !table.onStand) return "Перенесите привод на стенд";
            if (Off(Part.DriveLid)) return "Сначала закройте редуктор";
            Replacement = !Replacement;
            Finished = false;
            return null;
        }

        public string Spin()
        {
            if (!Off(Part.Drive) || !table.onStand) return "Перенесите привод на стенд";
            if (Off(Part.DriveLid)) return "Закройте редуктор перед пуском";
            if (Replacement) replacementTested = true;
            else originalTested = true;
            return null;
        }

        public bool Fails(Load load) => load == Load.Meal && !Fixed;

        public string Test(Load load)
        {
            if (load != Load.Empty && load != Load.Cup && load != Load.Meal) return "Выберите нагрузку";
            if (!Complete) return "Соберите корпус и закрепите обе пуговицы";
            if (Fails(load)) SawFault = true;
            else if (load == Load.Meal) Finished = true;
            return null;
        }

        public static BobBenchState FromLegacy(CustomerRepair repair)
        {
            var old = repair.assembly;
            var bench = new BobBenchState
            {
                Replacement = old.drive == IntroductionDrive.Replacement,
                originalTested = old.originalTest != DriveTestResult.NotTested,
                replacementTested = old.replacementTest != DriveTestResult.NotTested,
                SawFault = old.armObservation == ArmObservation.Stuttering ||
                           old.armObservation == ArmObservation.NoMovement
                // The old arm test did not verify a loaded tray.
            };

            // The prototype used one cover with four screws. Access to the lower pair
            // on Bob requires removing the vest, even if its buttons were still tight.
            int loose = old.removed | old.inserted;
            bool vestOff = repair.coverParked || (loose & 12) != 0;
            if (vestOff || (loose & 1) != 0) bench.Toggle(Part.StudTop);
            if (vestOff || (loose & 2) != 0) bench.Toggle(Part.StudLow);
            if (vestOff) bench.Toggle(Part.Vest);
            if (repair.coverParked || (loose & 4) != 0) bench.Toggle(Part.StudR);
            if (repair.coverParked || (loose & 8) != 0) bench.Toggle(Part.StudL);
            if (repair.coverParked) bench.Toggle(Part.Skirt);
            if (old.disconnected) bench.Toggle(Part.Plug);

            const int a = 1 << IntroductionRepair.DriveOffset, b = a << 1;
            bool detached = old.drive == IntroductionDrive.Empty;
            if (detached || (loose & (a | b)) != 0)
            {
                bench.Toggle(Part.Tension);
                bench.Toggle(Part.Belt);
                bench.Toggle(Part.Low);
                if (detached || (loose & a) != 0) bench.Toggle(Part.DriveA);
                if (detached || (loose & b) != 0) bench.Toggle(Part.DriveB);
                if (detached) bench.Toggle(Part.Drive);
            }
            return bench;
        }

        [System.Serializable]
        sealed class Progress
        {
            public int version;
            public bool slip, aligned, sawFault, finished, gearUsed;
            public bool replacement, originalTested, replacementTested;
            public GearKind original;
            public Part[] removed;
            public int layoutVersion;
            public Table table;
            public float[] threads;
        }

        public string Save()
        {
            // Enum order follows disassembly, including both orders within a pair.
            Part[] parts = new Part[removed.Count];
            removed.CopyTo(parts);
            System.Array.Sort(parts);
            return JsonUtility.ToJson(new Progress
            {
                version = 1, slip = Slip, aligned = Aligned, sawFault = SawFault,
                finished = Finished, gearUsed = GearUsed, replacement = Replacement,
                originalTested = originalTested, replacementTested = replacementTested,
                original = original, removed = parts, layoutVersion = 1, table = table, threads = threads
            });
        }

        public static BobBenchState Restore(string saved, bool slip)
        {
            TryRestore(saved, slip, out var state);
            return state;
        }

        public static bool TryRestore(string saved, bool slip, out BobBenchState state)
        {
            state = new BobBenchState(slip);
            if (string.IsNullOrEmpty(saved)) return false;
            Progress data;
            try { data = JsonUtility.FromJson<Progress>(saved); }
            catch (System.ArgumentException) { return false; }
            if (data == null || data.version != 1 || data.slip != slip || data.removed == null)
                return false;
            if (!System.Enum.IsDefined(typeof(GearKind), data.original)) return false;
            if (slip && (data.original == GearKind.Worn || data.replacement || data.replacementTested || data.gearUsed))
                return false;
            if (!slip && (!data.aligned || data.original == GearKind.New && !data.gearUsed))
                return false;

            // Replay access checks so a corrupt entry can't strand a part behind a cover.
            var bench = new BobBenchState(slip);
            foreach (Part part in data.removed)
                if (bench.Off(part) || bench.Toggle(part) != null) return false;
            if (data.replacement && bench.Off(Part.DriveLid)) return false;
            if (data.original == GearKind.Empty && (!bench.Off(Part.DriveLid) || data.originalTested)) return false;
            if (data.originalTested && !data.aligned && !bench.Off(Part.Tension)) return false;

            bench.original = data.original;
            bench.Replacement = data.replacement;
            bench.GearUsed = data.gearUsed;
            bench.Aligned = data.aligned;
            bench.SawFault = data.sawFault;
            bench.originalTested = data.originalTested;
            bench.replacementTested = data.replacementTested;
            if (data.layoutVersion is < 0 or > 1) return false;
            if (data.layoutVersion == 1)
            {
                if (data.threads == null || data.threads.Length != bench.threads.Length) return false;
                for (int i = 0; i < data.threads.Length; i++)
                {
                    float depth = data.threads[i];
                    if (depth == 0) continue;
                    Part part = (Part)i;
                    if (!float.IsFinite(depth) || Mathf.Abs(depth) > 1 || bench.Off(part)
                        || part is not (Part.StudTop or Part.StudLow or Part.StudL or Part.StudR or Part.DriveA or Part.DriveB)
                        || bench.Blocked(part) != null) return false;
                    bench.SetThread(part, depth);
                }
            }
            // JsonUtility materializes empty nested objects even for a missing
            // field. Old profiles always parked a detached drive on the stand.
            var table = data.table;
            if (data.layoutVersion == 1)
            {
                if (table == null || table.raised && !bench.Complete || table.tray && !table.raised || (table.cup || table.meal) && !table.tray
                    || table.onStand && !bench.Off(Part.Drive) || !table.onStand && (bench.Off(Part.DriveLid) || table.closeUp)
                    || !float.IsFinite(table.angle)) return false;
                table.loose ??= new();
                var used = new HashSet<(Part,GearKind)>();
                foreach (var spot in table.loose)
                {
                    bool valid = spot.part == Part.Gear
                        ? spot.wheel is GearKind.Worn or GearKind.New && spot.wheel != bench.original &&
                            (!bench.Slip || spot.wheel == GearKind.New)
                        : spot.wheel == GearKind.Empty && bench.Off(spot.part) &&
                            spot.part is Part.Vest or Part.Skirt or Part.Low or Part.Belt or Part.Drive or Part.DriveLid;
                    if (!valid || !used.Add((spot.part,spot.wheel)) || spot.part == Part.Drive && table.onStand ||
                        !(Mathf.Abs(spot.point.x) < 1.8f)
                        || !(Mathf.Abs(spot.point.z) < 1.2f) || !(spot.point.y is > .95f and < 1.8f)
                        || !(Mathf.Abs(Quaternion.Dot(spot.rotation,spot.rotation)-1) < .01f)) return false;
                }
                if (bench.Off(Part.Drive) && !table.onStand && !table.Parked(Part.Drive)) return false;
                bench.table = table;
            }
            if (data.finished && (!bench.Complete || !bench.Fixed)) return false;
            bench.Finished = data.finished;
            state = bench;
            return true;
        }
    }
}
