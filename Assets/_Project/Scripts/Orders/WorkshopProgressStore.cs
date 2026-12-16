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
        // Bits 0–2 are the second arm, left leg and right leg, in that order.
        public int seatedLimbs, weldedLimbs;
        internal const int AllLimbs = 7;
        internal const int DriveOffset = 4;
        const int CoverMask = 15, DriveMask = 48;

        internal bool Matches(IntroductionRepair other) =>
            drive == other.drive && disconnected == other.disconnected && powerObserved == other.powerObserved
            && soldered == other.soldered && tested == other.tested && spoken == other.spoken
            && probe == other.probe && armObservation == other.armObservation && jointInspected == other.jointInspected
            && originalInspected == other.originalInspected && replacementInspected == other.replacementInspected
            && originalTest == other.originalTest && replacementTest == other.replacementTest
            && removed == other.removed && inserted == other.inserted
            && seatedLimbs == other.seatedLimbs && weldedLimbs == other.weldedLimbs;

        internal bool IsValid(bool coverParked, bool customer = false)
        {
            int unsecured = removed | inserted;
            if ((removed & inserted) != 0 || (unsecured & ~(CoverMask | DriveMask)) != 0) return false;
            if (coverParked && (unsecured & CoverMask) != 0 || !coverParked && disconnected) return false;
            if (drive == IntroductionDrive.Empty)
            {
                if (!disconnected || (unsecured & DriveMask) != 0) return false;
            }
            else if (drive != IntroductionDrive.Original && drive != IntroductionDrive.Replacement) return false;
            if (!disconnected && (unsecured & DriveMask) != 0) return false;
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
        public IntroductionRepair assembly;
        public string bob;

        internal bool Matches(CustomerRepair other) =>
            location == other.location && coverParked == other.coverParked && stickerLifted == other.stickerLifted
            && cleanZones == other.cleanZones && assembly.Matches(other.assembly)
            && (bob ?? "") == (other.bob ?? "");

        internal bool IsValid(string order) => location == CustomerLocation.Reception ? Matches(default)
            : location is CustomerLocation.Workbench or CustomerLocation.Return
                && !string.IsNullOrEmpty(order) && order != "boris-introduction" && cleanZones >= 0
                && (!stickerLifted || order == "A-001") && assembly.IsValid(coverParked, true);
    }

    [Serializable]
    public sealed class WorkshopProgress
    {
        public int version;
        public int balance;
        public bool hasSolderingStation;
        public bool solderingStationOrdered;
        public bool equipmentOfferPending;
        public int completedOrders;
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
        public bool visitorCalled;
        public string[] completedOrderIds;
        // Missing fields in older v1/v2 files mean no shipment, no credit and a fresh robot on the belt.
        public CustomerRepair customer;
        public SpareDriveLocation spareDrive;
        // Only deferred shipping stock goes here. The fitted gear is tracked once in customer.bob.
        public int paymentDue;
        public bool parcelAtWindow, miraServiced, miraStickerKept;
        public long partsCost, equipmentCost;

        bool ValidBob()
        {
            if (string.IsNullOrEmpty(customer.bob)) return true; // Legacy repair or another customer.
            if (version != 2 || activeOrder != "B-001" || customer.coverParked || customer.cleanZones != 0
                || !customer.assembly.Matches(default) || !BobBenchState.TryRestore(customer.bob, false, out var bob))
                return false;
            return (!bob.Replacement || spareDrive == SpareDriveLocation.Bench)
                && (!bob.GearUsed || activeReward - paymentDue >= WorkshopSession.BobGearPrice);
        }

        public bool IsValid => (version == 1 || version == 2) && balance >= 0 && completedOrders >= 0 && activeReward >= 0
            && !(hasSolderingStation && solderingStationOrdered)
            && (!visitorCalled || version == 2 && string.IsNullOrEmpty(activeOrder))
            && customer.IsValid(activeOrder) && ValidBob()
            && spareDrive >= SpareDriveLocation.None && spareDrive <= SpareDriveLocation.Bench
            && (spareDrive == SpareDriveLocation.None || version == 2)
            && (spareDrive != SpareDriveLocation.Ordered || !solderingStationOrdered)
            && (spareDrive != SpareDriveLocation.Bench || activeOrder == "B-001")
            && (activeOrder != "B-001" || version == 1 || customer.assembly.drive != IntroductionDrive.Replacement
                || spareDrive == SpareDriveLocation.Bench)
            && (paymentDue == 0 || paymentDue > 0 && paymentDue <= activeReward && activeOrder == "B-001"
                && spareDrive != SpareDriveLocation.None)
            && (!parcelAtWindow || !visitorCalled && (solderingStationOrdered || spareDrive == SpareDriveLocation.Ordered)
                && (string.IsNullOrEmpty(activeOrder) || customer.location == CustomerLocation.Workbench))
            && (!miraStickerKept || miraServiced) && partsCost >= 0 && equipmentCost >= 0
            && (completedOrderIds == null || completedOrderIds.Length <= 8 && completedOrderIds.Length <= completedOrders)
            && !string.IsNullOrWhiteSpace(nextOrder)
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
        bool recoveredBackup;

        public WorkshopProgressStore(string filePath, int version = 1)
        {
            FilePath = filePath;
            this.version = version;
        }

        public static string DefaultPath => Environment.GetEnvironmentVariable("BORIS_SAVE_PATH")
            ?? Path.Combine(Application.persistentDataPath, "workshop.json");
        public static string IntroductionPath => Path.ChangeExtension(DefaultPath, "intro.json");
        public static string CoastalPath
        {
            get
            {
                string path = Path.ChangeExtension(DefaultPath, "coastal.json");
#if UNITY_EDITOR
                if (Application.isPlaying) return UnityEditor.SessionState.GetString(TrialPathKey, path);
#endif
                return path;
            }
        }
#if UNITY_EDITOR
        public const string TrialPathKey = "BORis.Workshop.TrialProfile";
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
            recoveredBackup = false;
            try
            {
                if (File.Exists(FilePath))
                {
                    try { data = Read(FilePath); return true; }
                    catch (NotSupportedException) { throw; }
                    catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is ArgumentException) { }
                }
                else if (!File.Exists(FilePath + ".bak")) return true;
                data = Read(FilePath + ".bak");
                recoveredBackup = true;
                message = "Восстановлена резервная копия. Последнее действие могло не сохраниться.";
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException
                || ex is ArgumentException || ex is NotSupportedException)
            {
                message = "Не удалось загрузить прогресс. У окна можно повторить загрузку. Файл не изменён.";
                Debug.LogWarning($"Workshop load failed: {ex.Message}");
                return false;
            }
        }

        public bool TrySave(WorkshopProgress data, out string message)
        {
            message = "";
            try
            {
                if (data == null || data.version != version || !data.IsValid)
                    throw new InvalidDataException("Invalid workshop progress");
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(FilePath)));
                // Reject locked or read-only saves before preparing a replacement.
                if (File.Exists(FilePath))
                    using (new FileStream(FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
                byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(data, true));
                using (var stream = new FileStream(FilePath + ".tmp", FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                // Keep the confirmed snapshot until the complete replacement is ready on the same filesystem.
                if (File.Exists(FilePath)) File.Replace(FilePath + ".tmp", FilePath, recoveredBackup ? null : FilePath + ".bak");
                else File.Move(FilePath + ".tmp", FilePath);
                recoveredBackup = false;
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

        public bool TryReset(string firstOrderId, out string message) =>
            TryReset(new WorkshopProgress { version = version, nextOrder = firstOrderId }, out message);

        public bool TryReset(WorkshopProgress fresh, out string message)
        {
            if (!TrySave(fresh, out message))
            {
                message = "Не удалось сбросить прогресс. Проверьте доступ к сохранению и повторите попытку.";
                return false;
            }
            // Replace the backup too so recovery cannot restore the previous playthrough.
            if (!TrySave(fresh, out message))
            {
                message = "Не удалось обновить резервную копию. Повторите запуск новой игры.";
                return false;
            }
            return true;
        }
    }
}
