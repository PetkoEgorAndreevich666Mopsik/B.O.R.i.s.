using UnityEngine;

namespace BORis
{
    public sealed partial class RobotRepair
    {
        internal bool TryCaptureIntroductionRepair(out IntroductionRepair state)
        {
            state = default;
            if (IsTesting || cover.IsStowing || cover.IsDragging) return false;
            foreach (var part in drives)
                if (part != null && (part.IsStowing || part.IsDragging)) return false;

            var drive = InstalledDrive;
            state.drive = drive == null ? IntroductionDrive.Empty
                : drive.WasInitiallyInstalled ? IntroductionDrive.Original : IntroductionDrive.Replacement;
            state.disconnected = !connector.IsConnected;
            state.powerObserved = PowerObserved;
            state.probe = LastProbe;
            state.jointInspected = JointFaultFound;
            foreach (var part in drives)
            {
                if (part == null || part.Screws == null) continue;
                if (part.WasInitiallyInstalled)
                {
                    state.originalTest = part.StandResult;
                    state.originalInspected = part == InspectedDrive;
                }
                else
                {
                    state.replacementTest = part.StandResult;
                    state.replacementInspected = part == InspectedDrive;
                }
            }
            state.soldered = solderJoint != null && solderJoint.IsRepaired;
            state.tested = TestResult == RobotTestResult.Passed;
            if (!IsIntroduction) state.armObservation = LastArmObservation;
            state.spoken = state.tested && HasSpoken;
            state.seatedLimbs = SeatedLimbs;
            state.weldedLimbs = WeldedLimbs;
            if (cover.IsInstalled)
            {
                CaptureScrews(cover, 0, ref state);
                if (IsIntroduction && state.AllCoverScrewsRemoved)
                {
                    state.coverGuideVersion = 1;
                    state.coverGuideDepth = cover.GuideDepth;
                    state.coverReleased = cover.IsReleased;
                }
            }
            if (drive != null) CaptureScrews(drive, IntroductionRepair.DriveOffset, ref state);
            return true;
        }

        static void CaptureScrews(RepairPart part, int offset, ref IntroductionRepair state)
        {
            for (int i = 0; i < part.Screws.Length; i++)
            {
                var screw = part.Screws[i];
                int bit = 1 << (offset + i);
                if (screw.IsRemoved) state.removed |= bit;
                else if (!screw.IsTight) state.inserted |= bit;
            }
        }

        // Called once on a fresh prefab. Each drive position contributes exactly one real screw,
        // shared between the two drives and the tray. Ghost screws on the spare are not inventory.
        internal void RestoreIntroductionRepair(IntroductionRepair state)
        {
            if (cover.IsInstalled)
            {
                RestoreScrews(cover, 0, state);
                cover.RefreshRelease(playSound: false);
                if (IsIntroduction && state.coverGuideVersion == 1)
                    cover.RestoreGuide(state.coverGuideDepth, state.coverReleased);
            }
            foreach (var part in drives)
            {
                // The maintenance prefab disables its unused faulty module before Awake.
                // A delivered spare hidden in storage, however, still has a stand history.
                if (part == null || part.Screws == null) continue;
                part.StandResult = part.WasInitiallyInstalled ? state.originalTest : state.replacementTest;
                if (part.WasInitiallyInstalled ? state.originalInspected : state.replacementInspected)
                    InspectedDrive = part;
                bool installed = state.drive == (part.WasInitiallyInstalled
                    ? IntroductionDrive.Original : IntroductionDrive.Replacement);
                if (part.IsInstalled != installed) part.Place(installed, false);
                if (installed) RestoreScrews(part, IntroductionRepair.DriveOffset, state);
                else
                {
                    foreach (var screw in part.Screws)
                    {
                        screw.Turn(-float.MaxValue);
                        if (part.WasInitiallyInstalled && state.drive == IntroductionDrive.Empty)
                            ScrewTray.Collect(screw, playSound: false);
                    }
                    part.ParkOnTray();
                }
            }
            connector.SetConnected(!state.disconnected);
            PowerObserved = IsIntroduction && (state.powerObserved || HasDrivePower);
            LastProbe = state.probe;
            JointFaultFound = state.jointInspected;
            if (state.soldered && solderJoint != null)
            {
                solderJoint.ApplyStroke(0f, 1f);
                JointFaultFound = true;
            }
            if (!IsIntroduction)
            {
                LastArmObservation = IsMira ? ArmObservation.NotTested : state.armObservation;
                if (!CanRunTest(out _)) return;
                if (state.tested && IsFunctional)
                {
                    TestResult = RobotTestResult.Passed;
                    if (!IsMira)
                    {
                        LastArmObservation = ArmObservation.FullMovement;
                        shoulder.localRotation = restingShoulder * Quaternion.AngleAxis(65f, Vector3.forward);
                    }
                }
                else if (!IsFunctional && LastArmObservation is ArmObservation.NoMovement or ArmObservation.Stuttering)
                    TestResult = RobotTestResult.Faulty;
                return;
            }
            if (state.tested && CanRunTest(out _)) RestoreAwakening(state.spoken);
            if (state.seatedLimbs != 0) RestoreLimbs(state.seatedLimbs, state.weldedLimbs);
        }

        void RestoreScrews(RepairPart part, int offset, IntroductionRepair state)
        {
            for (int i = 0; i < part.Screws.Length; i++)
            {
                var screw = part.Screws[i];
                int bit = 1 << (offset + i);
                if ((state.removed & bit) != 0)
                {
                    screw.Turn(-float.MaxValue);
                    ScrewTray.Collect(screw, playSound: false);
                }
                // Incomplete turns resume at the inserted, unsecured position.
                else if ((state.inserted & bit) != 0) screw.Insert();
                else if (!screw.IsTight)
                {
                    screw.Insert();
                    screw.Turn(float.MaxValue);
                }
            }
        }
    }
}
