using UnityEngine;
using UnityEngine.InputSystem;
using Part = BORis.BobBenchState.Part;

namespace BORis
{
    public sealed partial class BobBench
    {
        ScrewdriverTool benchDriver;
        ScrewTray fastenerTray;
        Part turningPart;

        internal bool TurningDriver => benchDriver && benchDriver.IsTurning;
        internal bool DriverSelected => benchDriver && (benchDriver.IsSelected || benchDriver.IsTurning);
        internal ScrewdriverTool ActiveDriver => benchDriver;

        void SetupFasteners()
        {
            benchDriver = GetComponentInChildren<ScrewdriverTool>(true);
            fastenerTray = bench && bench.Robot ? bench.Robot.ScrewTray : GetComponentInChildren<ScrewTray>(true);
            // The standalone preview disables the original scripts, but still
            // uses the workshop's real driver and the physical tray.
            benchDriver.enabled = true;
            fastenerTray.enabled = true;
            var reference = fastenerTray.GetComponentInParent<RobotRepair>().GetComponentInChildren<ScrewFastener>(true);
            rig.MountFasteners(reference.GhostMaterial);
        }

        void DisposeFasteners()
        {
            if (benchDriver) benchDriver.Select(null);
            foreach (var screw in rig.Fasteners.Values)
                if (screw) screw.SetHovered(false);
        }

        void DropDriver()
        {
            if (!DriverSelected) return;
            bool interrupted = TurningDriver;
            benchDriver.Select(null);
            if (interrupted) Commit();
        }

        void PoseFasteners()
        {
            if (!fastenerTray) return;
            // Re-entering the same job must leave the loose bodies where they
            // landed. Only restore missing ones, in silence, on a fresh load.
            foreach (var (part, screw) in rig.Fasteners)
            {
                bool inTray = fastenerTray.Contains(screw);
                if (State.Off(part) && !inTray) CollectFastener(part, screw, false);
                else if (!State.Off(part) && inTray) fastenerTray.TryTake(screw);
            }
        }

        void CollectFastener(Part part, ScrewFastener screw, bool audible)
        {
            var (mass, pitch) = part switch
            {
                Part.StudTop or Part.StudLow => (.024f, .91f),
                Part.DriveA or Part.DriveB => (.009f, 1.22f),
                _ => (.015f, 1.04f)
            };
            fastenerTray.Collect(screw, audible, mass, pitch);
        }

        float TurnFastener(ScrewFastener screw, float degrees)
        {
            float applied = screw.Turn(degrees);
            if (applied == 0) return applied;
            State.SetThread(turningPart, screw.IsRemoved ? 0 :
                (1f - screw.Tightness) * (screw.IsTightening ? -1 : 1));
            if (screw.IsRemoved)
            {
                State.Toggle(turningPart);
                CollectFastener(turningPart, screw, true);
            }
            if (screw.IsRemoved || screw.IsTight)
                WorkshopAudio.Play(WorkshopSound.ScrewComplete, .18f, screw.transform.position);
            return applied;
        }

        bool HandleFasteners(Part hover, bool pressed, bool held, bool pointingAtTool)
        {
            var mouse = Mouse.current;
            if (!benchDriver || mouse == null) return false;
            Vector2 pointer = mouse.position.ReadValue();
            if (TurningDriver)
            {
                if (mouse.rightButton.isPressed || (SettingsMenu.ToggleHoldEnabled ? pressed : !held))
                    benchDriver.End();
                else benchDriver.Hold(Dt);
                if (!TurningDriver)
                {
                    Commit();
                    benchDriver.FollowPointer(pointer);
                }
                return true;
            }

            foreach (var (part, head) in rig.Fasteners)
                head.SetHovered(part == hover && head.IsRemoved && State.Blocked(part) == null);
            if (benchDriver.IsSelected) benchDriver.FollowPointer(pointer);
            if (!pressed) return false;
            if (pointingAtTool)
            {
                benchDriver.Select(view);
                benchDriver.FollowPointer(pointer);
                WorkshopAudio.Play(WorkshopSound.ToolPickUp, .2f);
                return true;
            }
            if (!rig.Fasteners.TryGetValue(hover, out var screw) || !screw.isActiveAndEnabled)
            {
                DropDriver();
                return false;
            }
            string reason = State.Blocked(hover);
            if (reason != null) { Say(reason); return true; }
            if (screw.IsRemoved)
            {
                if (!fastenerTray.TryTake(screw)) { Say("В лотке нет подходящего винта"); return true; }
                State.Toggle(hover);
                screw.Insert();
                State.SetThread(hover, screw.Tightness - 1f);
                Commit();
            }
            turningPart = hover;
            benchDriver.Begin(screw, view, pointer, TurnFastener);
            return true;
        }
    }
}
