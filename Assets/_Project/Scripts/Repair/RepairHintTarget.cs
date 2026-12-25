using UnityEngine;

namespace BORis
{
    public static class RepairHintTarget
    {
        public static Transform Resolve(RobotRepair robot, OrderDefinition order, RepairPart held,
            DriveTestStand stand, Transform testButton)
        {
            if (robot == null) return null;
            if (robot.IsTesting) return testButton;
            if (robot.IsIntroduction && robot.HasSpoken)
                return robot.NextMount == null ? testButton : robot.NextMount.Seated
                    ? robot.NextMount.Seam : robot.NextMount.Part;
            if (robot.IsOnDriveStand) return robot.ActiveDriveStand.transform;

            var cover = robot.Cover;
            var drive = robot.InstalledDrive;
            bool cleaning = order != null && order.RequiresCleaning && !robot.CheckCleaning(out _);
            bool diagnosis = order != null && order.IndependentDiagnosis;
            bool jointBroken = robot.SolderJoint != null && !robot.SolderJoint.IsRepaired;

            if (held != null)
            {
                if (robot.IsIntroduction)
                    return robot.CanPlace(held, true, out _) ? held.InstallationAnchor : held.TrayAnchor;
                if (cleaning)
                    foreach (var patch in held.GetComponentsInChildren<DirtPatch>())
                        if (!patch.IsClean && robot.CanClean(patch, out _)) return patch.transform;
                if (!robot.IsIntroduction && held.Kind == RepairPartKind.Drive && held.StandResult == DriveTestResult.NotTested
                    && (held.Faulty || diagnosis && held.WasInitiallyInstalled) && stand != null
                    && stand.CanLoad(robot, held, out _)) return stand.Socket;
                if (!held.Faulty && robot.CanPlace(held, true, out _)
                    && (held.Kind != RepairPartKind.Cover || robot.IsFunctional && !cleaning))
                    return held.InstallationAnchor;
                return held.TrayAnchor;
            }

            if (cleaning && robot.ShelfDirt)
            {
                if (robot.NextBodyDust is { } body) return body.transform;
                if (!robot.ShoulderDirt.IsClean) return robot.ShoulderDirt.transform;
                if (!cover.IsInstalled)
                    return (!robot.ShelfDirt.IsClean ? robot.ShelfDirt : robot.FilterDirt).transform;
            }
            else if (cleaning)
                foreach (var patch in robot.DirtPatches)
                    if (!patch.IsClean && robot.CanClean(patch, out _)) return patch.transform;
            if (robot.IsMira && (robot.StickerLifted || robot.TestResult != RobotTestResult.Passed && robot.CanRunTest(out _)))
                return robot.ShoulderDirt.transform;
            if (robot.TestResult == RobotTestResult.Passed && !cleaning) return robot.CanTalk ? robot.TalkAnchor : null;

            // Only point to a physical operation or a repeatable test, never a hidden fault.
            if (robot.IsIntroduction && !cover.IsInstalled)
            {
                if (drive == null)
                {
                    foreach (var part in robot.GetComponentsInChildren<RepairPart>())
                        if (part.Kind == RepairPartKind.Drive && !part.WasInitiallyInstalled
                            && robot.CanPlace(part, true, out _)) return part.transform;
                    return null;
                }
                if (drive.WasInitiallyInstalled && robot.Connector.IsConnected && robot.LastProbe == ArmProbe.NoPower)
                    return robot.Connector.transform;
                if (drive.WasInitiallyInstalled && !robot.Connector.IsConnected)
                    return ScrewTarget(robot, drive, false) ?? drive.transform;
                if (!RobotRepair.FullyTightened(drive)) return ScrewTarget(robot, drive, true);
                if (robot.LastProbe == ArmProbe.Response && robot.HasDrivePower) return cover.transform;
                if (robot.LastProbe == ArmProbe.Silent && !robot.SolderJoint.IsRepaired)
                    return robot.Connector.IsConnected ? robot.Connector.transform : robot.SolderJoint.transform;
                return robot.Connector.IsConnected ? testButton : robot.Connector.transform;
            }

            if (cover.IsInstalled)
            {
                bool assembling = (robot.IsIntroduction ? !robot.NeedsOpenInspection : robot.IsFunctional)
                    && !cleaning && robot.Connector.IsConnected;
                bool initialTest = diagnosis && robot.LastArmObservation == ArmObservation.NotTested
                    && robot.CanRunTest(out _);
                if (initialTest) return testButton;
                var screw = ScrewTarget(robot, cover, assembling);
                if (screw != null) return screw;
                return assembling ? testButton : cover.transform;
            }

            if (drive == null)
            {
                var parts = robot.GetComponentsInChildren<RepairPart>();
                foreach (var part in parts)
                    if (!robot.IsIntroduction && part.Kind == RepairPartKind.Drive && part.WasInitiallyInstalled
                        && part.StandResult == DriveTestResult.NotTested && stand != null
                        && (part.Faulty || diagnosis) && robot.CanMove(part, out _)) return part.transform;
                foreach (var part in parts)
                    if (part.Kind == RepairPartKind.Drive && !part.Faulty && !part.IsInstalled
                        && robot.CanPlace(part, true, out _)) return part.transform;
                return null;
            }

            if (jointBroken)
            {
                if (diagnosis && !robot.JointFaultFound) return robot.SolderJoint.transform;
                return robot.Connector.IsConnected ? robot.Connector.transform : robot.SolderJoint.transform;
            }
            if (drive.Faulty)
            {
                if (diagnosis && !robot.HasInspectedDrive) return drive.transform;
                if (robot.Connector.IsConnected) return robot.Connector.transform;
                return ScrewTarget(robot, drive, false) ?? drive.transform;
            }

            var fastening = ScrewTarget(robot, drive, true);
            if (fastening != null) return fastening;
            if (!robot.Connector.IsConnected) return robot.Connector.transform;
            return robot.CanPlace(cover, true, out _) ? cover.transform : cover.TrayAnchor;
        }

        public static string Describe(RobotRepair robot, Transform target, bool brushSelected)
        {
            if (robot == null || target == null) return "";
            if (robot.IsMira && target == robot.ShoulderDirt.transform)
                return robot.ShoulderHint(brushSelected);
            if (robot.ShelfDirt && brushSelected)
            {
                if (target == robot.ShelfDirt.transform) return "Сметите песок вдоль полки";
                if (target == robot.FilterDirt.transform) return "Ведите щёткой вдоль складок";
                if (target == robot.PlinthDirt.transform) return "Очистите панель с номером 07";
            }
            if (target.TryGetComponent<DirtPatch>(out var patch))
                return brushSelected ? "Ведите щёткой по пыли" : "1 · Щётка";
            if (target.TryGetComponent<ScrewFastener>(out var screw))
                return brushSelected ? "1 · Убрать щётку и перейти к винтам"
                    : SettingsMenu.ToggleHoldEnabled ? "ЛКМ · Вращать винт"
                    : screw.IsRemoved ? "Удерживайте ЛКМ · вкрутить" : "Удерживайте ЛКМ · вращать винт";
            if (target == robot.Cover.transform && robot.Cover.IsInstalled)
                return brushSelected ? "1 · Убрать щётку" : "ЛКМ · Снять крышку";
            if (target.TryGetComponent<RepairPart>(out var part))
                return part.IsInstalled ? robot.CanMove(part, out _) ? "ЛКМ · Снять деталь" : "ЛКМ · Осмотреть деталь"
                    : SettingsMenu.ToggleHoldEnabled ? "Выберите гнездо для детали" : "Перетащите деталь в гнездо";
            if (target.TryGetComponent<RepairConnector>(out var connector))
                return connector.IsConnected ? "ЛКМ · Отключить питание" : "ЛКМ · Подключить питание";
            if (target.TryGetComponent<SolderJoint>(out _) && robot.IsIntroduction && !robot.JointFaultFound)
                return "ЛКМ · Осмотреть дорожку";
            if (target.TryGetComponent<SolderJoint>(out _)) return SettingsMenu.ToggleHoldEnabled
                ? "ЛКМ · ведите по шву, ещё раз — стоп" : "Удерживайте ЛКМ · ведите по шву";
            return "";
        }

        static Transform ScrewTarget(RobotRepair robot, RepairPart part, bool tightening)
        {
            foreach (var screw in part.Screws)
            {
                if (tightening ? screw.IsTight : screw.IsRemoved) continue;
                if (screw.IsRemoved ? robot.CanInsertScrew(screw, out _) : robot.CanTurn(screw, out _))
                    return screw.transform;
            }
            return null;
        }
    }
}
