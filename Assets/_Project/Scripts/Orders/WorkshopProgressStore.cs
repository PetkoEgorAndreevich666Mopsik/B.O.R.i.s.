using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace BORis
{
    public enum IntroductionDrive { Original, Empty, Replacement }

    // The all-zero value is the original v2 assembly, including saves made before drive repair.
    [Serializable]
    public struct IntroductionRepair
    {
        public IntroductionDrive drive;
        public bool disconnected, powerObserved, soldered, tested, spoken;
        public ArmProbe probe;
        public ArmObservation armObservation;
        public bool jointInspected;
        public bool originalInspected, replacementInspected;
        public DriveTestResult originalTest, replacementTest;
        // Bits 0–3 are the cover, 4–5 the installed drive. Detached parts have no screws.
        public int removed, inserted;
        // Version 0 infers release from the screws. Version 1 distinguishes a seated,
        // unfastened lid from one just released or partway along Boris's guides.
        public int coverGuideVersion;
        public float coverGuideDepth;
        public bool coverReleased;
        // Bits 0–2 are the second arm, left leg and right leg, in that order.
        public int seatedLimbs, weldedLimbs;
        internal const int AllLimbs = 7;
        internal const int DriveOffset = 4;
        const int CoverMask = 15, DriveMask = 48;
        internal bool AllCoverScrewsRemoved => (removed & CoverMask) == CoverMask;

        internal bool Matches(IntroductionRepair other) =>
            drive == other.drive && disconnected == other.disconnected && powerObserved == other.powerObserved
            && soldered == other.soldered && tested == other.tested && spoken == other.spoken
            && probe == other.probe && armObservation == other.armObservation && jointInspected == other.jointInspected
            && originalInspected == other.originalInspected && replacementInspected == other.replacementInspected
            && originalTest == other.originalTest && replacementTest == other.replacementTest
            && removed == other.removed && inserted == other.inserted
            && coverGuideVersion == other.coverGuideVersion && coverGuideDepth == other.coverGuideDepth
            && coverReleased == other.coverReleased
            && seatedLimbs == other.seatedLimbs && weldedLimbs == other.weldedLimbs;

        bool ValidGuide(bool customer) => coverGuideVersion switch
        {
            0 => coverGuideDepth == 0f && !coverReleased,
            1 => !customer && AllCoverScrewsRemoved && coverGuideDepth is >= 0f and < 1f
                && (coverReleased || coverGuideDepth == 0f),
            _ => false
        };

        internal bool IsValid(bool coverParked, bool customer = false)
        {
            int unsecured = removed | inserted;
            if ((removed & inserted) != 0 || (unsecured & ~(CoverMask | DriveMask)) != 0) return false;
            if (coverParked && (unsecured & CoverMask) != 0 || !coverParked && disconnected) return false;
            if (!ValidGuide(customer)) return false;
            if (drive == IntroductionDrive.Empty)
            {
                if (!disconnected || (unsecured & DriveMask) != 0) return false;
            }
            else if (drive != IntroductionDrive.Original && drive != IntroductionDrive.Replacement) return false;
            // Only Boris requires unplugging before turning a drive screw.
            if ((unsecured & DriveMask) != 0 && !disconnected && !(customer && coverParked)) return false;
            if (customer)
            {
                if (spoken || seatedLimbs != 0 || weldedLimbs != 0
                    || armObservation < ArmObservation.NotTested || armObservation > ArmObservation.FullMovement
                    || originalTest < DriveTestResult.NotTested || originalTest > DriveTestResult.Interrupted
                    || replacementTest < DriveTestResult.NotTested || replacementTest > DriveTestResult.Interrupted)
                    return false;
                return !tested || !coverParked && !disconnected && unsecured == 0;
            }
            if (powerObserved && drive != IntroductionDrive.Replacement || spoken && !tested) return false;
            // A previous measurement survives disconnection and swapping the drive back.
            if (probe < ArmProbe.None || probe > ArmProbe.Response || probe == ArmProbe.Response && !soldered) return false;
            if (originalTest != DriveTestResult.NotTested && originalTest != DriveTestResult.Interrupted
                || replacementTest != DriveTestResult.NotTested && replacementTest != DriveTestResult.Smooth) return false;
            if (originalInspected && replacementInspected) return false;
            if ((seatedLimbs & ~AllLimbs) != 0 || (weldedLimbs & ~seatedLimbs) != 0
                || seatedLimbs != 0 && !spoken) return false;
            return !tested || drive == IntroductionDrive.Replacement && !coverParked && soldered && unsecured == 0;
        }
    }

    public enum SpareDriveLocation { None, Ordered, Drawer, Bench }
    public enum CustomerLocation { Reception, Workbench, Return }

    [Serializable]
    public struct CustomerRepair
    {
        public CustomerLocation location;
        public bool coverParked, stickerLifted;
        public int cleanZones;
        // Absent in v2 saves made before the shelf and the numbered panel.
        public bool warehouseDust;
        internal const int ExtraMiraZones = (1 << 4) | (1 << 5);
        public IntroductionRepair assembly;
        public string bob;
        public ZhuzhaProgress zhuzha;

        internal bool Matches(CustomerRepair other) =>
            location == other.location && coverParked == other.coverParked && stickerLifted == other.stickerLifted
            && cleanZones == other.cleanZones && warehouseDust == other.warehouseDust && assembly.Matches(other.assembly)
            && (bob ?? "") == (other.bob ?? "") && zhuzha.Matches(other.zhuzha);

        internal bool IsValid(string order) => location == CustomerLocation.Reception ? Matches(default)
            : location is CustomerLocation.Workbench or CustomerLocation.Return
                && !string.IsNullOrEmpty(order) && order != "boris-introduction" && cleanZones >= 0
                && (!warehouseDust || order == "A-001" && cleanZones <= (15 | ExtraMiraZones)
                    && (!assembly.tested || cleanZones == (15 | ExtraMiraZones)))
                && (!stickerLifted || order == "A-001") && assembly.IsValid(coverParked, true);
    }

    [Serializable]
    public sealed class WorkshopProgress
    {
        public int version;
        public int day;
        public double playSeconds;
        public long savedUtcTicks;
        public WorkshopOpening.SavedState room;
        public int balance;
        public bool hasSolderingStation;
        public bool solderingStationOrdered;
        public bool equipmentOfferPending;
        public int completedOrders;
        public bool firstShiftDemo;
        public ShiftEnding ending;
        public string nextOrder;
        public string activeOrder;
        public string activeInstance;
        public int activeReward;
        public string lastDeliveredInstance;
        public bool introductionAtWorkbench;
        public bool introductionCoverParked;
        public int introductionCleanZones;
        public IntroductionRepair introductionRepair;
        // The three dirt surfaces of the v2 introduction must be clean to pass the arm test.
        const int RequiredCleanZones = 7;
        // Absent in older saves and in the original workshop.
        public CoastalWeather.State coast;
        public FirstArrival.State arrival;
        public EquipmentShop.ConsoleState console;
        public bool visitorCalled;
        public string[] completedOrderIds;
        // Missing fields in older v1/v2 files mean no shipment, no credit and a fresh robot on the belt.
        public CustomerRepair customer;
        public SpareDriveLocation spareDrive;
        public SpareDriveLocation spareGear;
        // Older v2 profiles offered a wheel directly at the stand. Only a
        // wheel that was actually handled should survive the change to supply.
        public int gearSupplyVersion;
        public int tweezersSupplyVersion, tweezersPaymentDue;
        public bool hasTweezers, tweezersOrdered;

        // A previous version supplied the tool for free. Preserve an interrupted
        // pull (and an already completed repair) without retroactively charging.
        internal bool LegacyTweezers => tweezersSupplyVersion == 0 && version == 2 &&
            (customer.zhuzha.removed > 0 || completedOrderIds != null &&
                Array.IndexOf(completedOrderIds, OrderDefinition.ZhuzhaId) >= 0);

        bool ValidTweezers()
        {
            if (tweezersSupplyVersion is < 0 or > 1) return false;
            if (version != 2) return !hasTweezers && !tweezersOrdered && tweezersPaymentDue == 0;
            if (tweezersOrdered && (hasTweezers || LegacyTweezers || solderingStationOrdered ||
                spareDrive == SpareDriveLocation.Ordered || spareGear == SpareDriveLocation.Ordered ||
                nextOrder != OrderDefinition.ZhuzhaId || ending != ShiftEnding.None)) return false;
            if (customer.zhuzha.removed > 0 && !hasTweezers && !LegacyTweezers) return false;
            return tweezersPaymentDue == 0 || tweezersPaymentDue == WorkshopSession.TweezersPrice &&
                activeOrder == OrderDefinition.ZhuzhaId && activeReward >= tweezersPaymentDue &&
                (tweezersOrdered || hasTweezers);
        }
        // Only deferred shipping stock goes here. The fitted gear is tracked once in customer.bob.
        public int paymentDue;
        public bool parcelAtWindow, miraServiced, miraStickerKept;
        public long partsCost, equipmentCost;

        internal static bool HasGearInRepair(BobBenchState bob) => bob != null &&
            (bob.GearUsed || bob.table.Parked(BobBenchState.Part.Gear, BobBenchState.GearKind.New));

        internal SpareDriveLocation GearLocation(BobBenchState bob) =>
            gearSupplyVersion == 0 && spareGear == SpareDriveLocation.None && HasGearInRepair(bob)
                ? SpareDriveLocation.Bench : spareGear;

        bool ValidBob()
        {
            if (gearSupplyVersion is < 0 or > 1 || spareGear < SpareDriveLocation.None || spareGear > SpareDriveLocation.Bench)
                return false;
            if (spareGear != SpareDriveLocation.None && (version != 2 || activeOrder != "B-001"
                || activeReward - paymentDue < WorkshopSession.BobGearPrice)) return false;
            if (spareGear == SpareDriveLocation.Ordered && (solderingStationOrdered || spareDrive == SpareDriveLocation.Ordered))
                return false;
            if (string.IsNullOrEmpty(customer.bob)) return true; // Legacy repair or another customer.
            if (version != 2 || activeOrder != "B-001" || customer.coverParked || customer.cleanZones != 0
                || !customer.assembly.Matches(default) || !BobBenchState.TryRestore(customer.bob, false, out var bob))
                return false;
            return (!bob.Replacement || spareDrive == SpareDriveLocation.Bench)
                && (!HasGearInRepair(bob) || GearLocation(bob) == SpareDriveLocation.Bench)
                && (!bob.GearUsed || activeReward - paymentDue >= WorkshopSession.BobGearPrice);
        }

        // Pre-Z-001 profiles can be between Bob's payment and calling Mira.
        // A visitor already on the belt, or a signed contract, keeps its original id.
        internal string QueuedOrder => version == 2 && nextOrder == "C" && !visitorCalled
            && string.IsNullOrEmpty(activeOrder) && completedOrders == 2 && completedOrderIds?.Length == 2
            && completedOrderIds[0] == "A-001" && completedOrderIds[1] == "B-001"
            ? OrderDefinition.ZhuzhaId : nextOrder;

        bool ValidZhuzha()
        {
            if (activeOrder != OrderDefinition.ZhuzhaId)
                return customer.zhuzha.Matches(default) && (nextOrder != OrderDefinition.ZhuzhaId || version == 2);
            if (version != 2 || nextOrder != activeOrder || introductionAtWorkbench
                || customer.coverParked || customer.cleanZones != 0 || !customer.assembly.Matches(default)
                || !ZhuzhaBenchState.TryRestore(customer.zhuzha, out var repair)) return false;
            return customer.location != CustomerLocation.Return || repair.Ready;
        }

        public bool IsValid => (version == 1 || version == 2) && balance >= 0 && completedOrders >= 0 && activeReward >= 0
            && day >= 0 && playSeconds >= 0 && playSeconds < int.MaxValue
            && savedUtcTicks >= 0 && savedUtcTicks <= DateTime.MaxValue.Ticks
            && !(hasSolderingStation && solderingStationOrdered)
            && (!visitorCalled || version == 2 && string.IsNullOrEmpty(activeOrder))
            && customer.IsValid(activeOrder) && ValidBob() && ValidZhuzha() && ValidTweezers()
            && spareDrive >= SpareDriveLocation.None && spareDrive <= SpareDriveLocation.Bench
            && (spareDrive == SpareDriveLocation.None || version == 2)
            && (spareDrive != SpareDriveLocation.Ordered || !solderingStationOrdered)
            && (spareDrive != SpareDriveLocation.Bench || activeOrder == "B-001")
            && (activeOrder != "B-001" || version == 1 || customer.assembly.drive != IntroductionDrive.Replacement
                || spareDrive == SpareDriveLocation.Bench)
            && (paymentDue == 0 || paymentDue > 0 && paymentDue <= activeReward && activeOrder == "B-001"
                && spareDrive != SpareDriveLocation.None)
            && (!parcelAtWindow || !visitorCalled && (solderingStationOrdered || spareDrive == SpareDriveLocation.Ordered
                    || spareGear == SpareDriveLocation.Ordered || tweezersOrdered)
                && (string.IsNullOrEmpty(activeOrder) || customer.location == CustomerLocation.Workbench))
            && (!miraStickerKept || miraServiced) && partsCost >= 0 && equipmentCost >= 0
            && (completedOrderIds == null || completedOrderIds.Length <= 8 && completedOrderIds.Length <= completedOrders)
            && !string.IsNullOrWhiteSpace(nextOrder)
            && (ending == ShiftEnding.None || firstShiftDemo && version == 2
                && ending is ShiftEnding.Close or ShiftEnding.Supper or ShiftEnding.Note or ShiftEnding.Terrace or ShiftEnding.Finished
                && !visitorCalled && string.IsNullOrEmpty(activeOrder) && completedOrderIds?.Length > 0
                && completedOrderIds[^1] == OrderDefinition.ZhuzhaId)
            && (version == 2 || !introductionAtWorkbench && !introductionCoverParked && introductionCleanZones == 0)
            && introductionCleanZones >= 0
            && (!introductionRepair.tested || (introductionCleanZones & RequiredCleanZones) == RequiredCleanZones)
            && (introductionAtWorkbench
                ? !string.IsNullOrEmpty(activeOrder) && activeOrder == nextOrder && introductionRepair.IsValid(introductionCoverParked)
                : !introductionCoverParked && introductionCleanZones == 0 && introductionRepair.Matches(default))
            && (string.IsNullOrEmpty(activeOrder) ? string.IsNullOrEmpty(activeInstance) && activeReward == 0
                : Guid.TryParseExact(activeInstance, "N", out _) && activeInstance != lastDeliveredInstance)
            && (string.IsNullOrEmpty(lastDeliveredInstance) || Guid.TryParseExact(lastDeliveredInstance, "N", out _));
    }

    public sealed class WorkshopProgressStore
    {
        public string FilePath { get; }
        readonly int version;
        internal string LoadedPath { get; private set; }

        public WorkshopProgressStore(string filePath, int version = 1)
        {
            FilePath = filePath;
            this.version = version;
        }

        public static string DefaultPath
        {
            get
            {
#if UNITY_EDITOR
                string trial = UnityEditor.SessionState.GetString(MenuTrialKey, "");
                if (!string.IsNullOrEmpty(trial)) return trial;
#endif
                string root = Application.persistentDataPath;
#if BORIS_DEMO
                root = Path.Combine(root, "FirstShiftDemo");
#endif
                return Environment.GetEnvironmentVariable("BORIS_SAVE_PATH")
                    ?? Path.Combine(root, "workshop.json");
            }
        }
        public static string IntroductionPath => Path.ChangeExtension(DefaultPath, "intro.json");
        public static string CoastalPath
        {
            get
            {
#if UNITY_EDITOR
                if (Application.isPlaying)
                {
                    string trial = UnityEditor.SessionState.GetString(TrialPathKey, "");
                    if (!string.IsNullOrEmpty(trial)) return trial;
                }
#endif
                return WorkshopProfiles.CurrentPath;
            }
        }
#if UNITY_EDITOR
        public const string TrialPathKey = "BORis.Workshop.TrialProfile";
        public const string MenuTrialKey = "BORis.Workshop.MenuTrial";
#endif

        WorkshopProgress Read(string path)
        {
            if (new FileInfo(path).Length > 65536) throw new InvalidDataException("Save file is too large");
            var data = JsonUtility.FromJson<WorkshopProgress>(File.ReadAllText(path));
            if (data != null && data.version > version) throw new NotSupportedException("Newer save version");
            if (data == null || data.version != version || !data.IsValid)
                throw new InvalidDataException("Invalid workshop progress");
            return data;
        }

        public bool TryLoad(out WorkshopProgress data, out string message)
        {
            data = null;
            message = "";
            LoadedPath = null;
            try
            {
                bool found = false;
                foreach (string path in new[] { FilePath, FilePath + ".bak", FilePath + ".bak2" })
                {
                    if (!File.Exists(path)) continue;
                    found = true;
                    // A temporarily locked file or a newer format is not corruption.
                    try { data = Read(path); }
                    catch (Exception ex) when (ex is InvalidDataException || ex is ArgumentException) { continue; }
                    LoadedPath = path;
                    if (path != FilePath)
                        message = "Восстановлена резервная копия. Последнее действие могло не сохраниться.";
                    return true;
                }
                if (found) throw new InvalidDataException("No valid workshop snapshot");
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException
                || ex is ArgumentException || ex is NotSupportedException)
            {
                message = "Не удалось загрузить прогресс. Файл не изменён. Повторите попытку.";
                Debug.LogWarning($"Workshop load failed: {ex.Message}");
                return false;
            }
        }

        public bool TrySave(WorkshopProgress data, out string message) => Write(data, false, out message);

        bool Write(WorkshopProgress data, bool reset, out string message)
        {
            message = "";
            try
            {
                if (data == null || data.version != version || !data.IsValid)
                    throw new InvalidDataException("Invalid workshop progress");
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(FilePath)));
                // Reject locked or read-only saves before preparing a replacement.
                CheckWritable(FilePath);
                if (reset)
                {
                    CheckWritable(FilePath + ".bak");
                    CheckWritable(FilePath + ".bak2");
                }
                if (version == 2) data.savedUtcTicks = DateTime.UtcNow.Ticks;
                byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(data, true));
                if (bytes.Length > 65536) throw new InvalidDataException("Save file is too large");
                using (var stream = new FileStream(FilePath + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                string backup = FilePath + ".bak";
                bool recovered = LoadedPath != null && LoadedPath != FilePath;
                if (reset)
                {
                    // The primary is the commit point. No previous playthrough may reappear on recovery.
                    ResetFiles(backup);
                    LoadedPath = FilePath;
                    return true;
                }
                else if (LoadedPath == backup + "2")
                    File.Copy(LoadedPath, backup, true);
                else if (!recovered && File.Exists(FilePath) && File.Exists(backup))
                    File.Copy(backup, backup + "2", true);
                if (File.Exists(FilePath)) File.Replace(FilePath + ".tmp", FilePath, recovered ? null : backup);
                else File.Move(FilePath + ".tmp", FilePath);
                LoadedPath = FilePath;
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException
                || ex is ArgumentException || ex is NotSupportedException)
            {
                message = "Не удалось сохранить. Деньги и робот не изменены. Повторите действие.";
                Debug.LogWarning($"Workshop save failed: {ex.Message}");
                return false;
            }
        }

        void ResetFiles(string backup)
        {
            // Stage both complete backups before touching the previous playthrough.
            // Roll back a failed replacement, including a save readable only via .bak2.
            string[] paths = { backup, backup + "2" };
            bool[] existed = { File.Exists(backup), File.Exists(backup + "2") };
            int changed = 0;
            try
            {
                foreach (string path in paths) File.Copy(FilePath + ".tmp", path + ".new", true);
                for (; changed < paths.Length; changed++)
                {
                    string path = paths[changed];
                    if (existed[changed]) File.Replace(path + ".new", path, path + ".old");
                    else File.Move(path + ".new", path);
                }
                if (File.Exists(FilePath)) File.Replace(FilePath + ".tmp", FilePath, null);
                else File.Move(FilePath + ".tmp", FilePath);
            }
            catch
            {
                while (changed > 0)
                {
                    string path = paths[--changed];
                    if (existed[changed]) File.Replace(path + ".old", path, null);
                    else File.Delete(path);
                }
                throw;
            }
            foreach (string path in paths)
            {
                try { File.Delete(path + ".old"); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                { Debug.LogWarning(e.Message); }
            }
        }

        static void CheckWritable(string path)
        {
            if (Directory.Exists(path)) throw new IOException("Save path is a directory.");
            if (File.Exists(path))
                using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
        }

        public bool TryReset(string firstOrderId, out string message) =>
            TryReset(new WorkshopProgress { version = version, nextOrder = firstOrderId }, out message);

        public bool TryReset(WorkshopProgress fresh, out string message)
        {
            if (!Write(fresh, true, out message))
            {
                message = "Не удалось сбросить прогресс. Проверьте доступ к сохранению и повторите попытку.";
                return false;
            }
            return true;
        }
    }
}
