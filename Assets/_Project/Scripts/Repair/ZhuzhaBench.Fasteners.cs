using UnityEngine;
using UnityEngine.InputSystem;

namespace BORis
{
    public sealed partial class ZhuzhaRig
    {
        readonly ScrewFastener[] bolts = new ScrewFastener[2];
        readonly float[] boltAngles = { float.NaN, float.NaN };
        Material boltGhost;

        internal ScrewFastener BindBolt(bool lhs, Material ghost)
        {
            int index = lhs ? 0 : 1;
            if (bolts[index]) return bolts[index];
            boltGhost = ghost;
            var part = parts[lhs ? "BoltL" : "BoltR"];
            var head = part.node;
            head.gameObject.SetActive(true);
            var screw = head.gameObject.AddComponent<ScrewFastener>();
            // The FBX head is split across local X, with the slot on the
            // underside. Convert through the importer's actual mesh basis.
            var slot = new GameObject("ScrewSlot").transform;
            slot.SetParent(head, false);
            slot.localRotation = Quaternion.Inverse(part.rotation) * Quaternion.Euler(180, 0, 0);
            bolts[index] = screw;
            return screw;
        }

        internal void PoseBolt(bool lhs, int stage, float travel)
        {
            int index = lhs ? 0 : 1;
            var part = parts[lhs ? "BoltL" : "BoltR"];
            var head = part.node;
            var screw = bolts[index];
            bool visible = stage < 2 || stage == 2 && screw;
            if (head.gameObject.activeSelf != visible) head.gameObject.SetActive(visible);
            if (!visible) return;
            float angle = ShaftAngle(lhs);
            if (stage == 0 || !screw)
            {
                // The screw spins under its cap, or is visible from the room
                // before the workbench has bound the screwdriver.
                head.localPosition = part.origin + Vector3.down * (.021f * Mathf.Abs(travel));
                part.Turn(angle + 720 * Mathf.Abs(travel));
                return;
            }
            if (boltAngles[index] != angle)
            {
                boltAngles[index] = angle;
                var seat = Quaternion.AngleAxis(angle, Vector3.up) * part.rotation;
                screw.Mount(part.origin, seat, Quaternion.Inverse(part.rotation) * Vector3.down, .021f, boltGhost);
            }
            screw.RestoreThread(stage == 2, 1 - Mathf.Abs(travel), travel < 0);
        }
    }

    public sealed partial class ZhuzhaBench
    {
        ScrewdriverTool benchDriver;
        ScrewTray fastenerTray;
        ScrewFastener leftBolt, rightBolt;

        internal bool TurningDriver => benchDriver && benchDriver.IsTurning;
        internal bool DriverSelected => benchDriver && (benchDriver.IsSelected || benchDriver.IsTurning);
        internal ScrewdriverTool ActiveDriver => benchDriver;

        void SetupFasteners()
        {
            benchDriver = bench.GetComponentInChildren<ScrewdriverTool>(true);
            fastenerTray = bench.Robot.ScrewTray;
            var ghost = bench.Robot.GetComponentInChildren<ScrewFastener>(true).GhostMaterial;
            leftBolt = rig.BindBolt(true, ghost);
            rightBolt = rig.BindBolt(false, ghost);
            State.Parts.Apply(transform, rig, State.Left, State.Right);
            // Preserve bodies already at rest when the player takes a break.
            // A loaded job needs its missing bodies restored without the clang.
            void Restore(ScrewFastener head, int stage)
            {
                if (stage >= 2 && !fastenerTray.Contains(head)) fastenerTray.Collect(head, false, .016f, 1.03f);
                else if (stage < 2 && fastenerTray.Contains(head)) fastenerTray.TryTake(head);
            }
            Restore(leftBolt, State.Left);
            Restore(rightBolt, State.Right);
        }

        void DropDriver()
        {
            if (!DriverSelected) return;
            bool turning = TurningDriver;
            benchDriver.Select(null);
            if (turning) Commit();
        }

        void DisposeFasteners()
        {
            if (benchDriver) benchDriver.Select(null);
            if (leftBolt) leftBolt.SetHovered(false);
            if (rightBolt) rightBolt.SetHovered(false);
        }

        string EmptySocket(Ray ray, float maxDistance)
        {
            // Match the real 45 mm washer. Never prefer a hole behind a
            // nearer face, particularly when looking across the bristles.
            bool Hits(ScrewFastener screw)
            {
                if (!screw || !screw.isActiveAndEnabled || !screw.IsRemoved) return false;
                var point = screw.transform.position;
                var normal = -rig.Root.up;
                return Vector3.Dot(normal, ray.direction) < 0 &&
                    new Plane(normal, point).Raycast(ray, out float d) && d <= maxDistance + .001f &&
                    (ray.GetPoint(d) - point).sqrMagnitude <= .023f * .023f;
            }
            return Hits(leftBolt) ? "BoltL" : Hits(rightBolt) ? "BoltR" : null;
        }

        float TurnFastener(ScrewFastener screw, float degrees)
        {
            float applied = screw.Turn(degrees);
            if (applied == 0) return 0;
            bool lhs = screw == leftBolt;
            State.Parts.SetThread(lhs, screw.IsRemoved ? 0 : (1 - screw.Tightness) * (screw.IsTightening ? -1 : 1));
            if (screw.IsRemoved)
            {
                State.TryRemove(lhs);
                fastenerTray.Collect(screw, true, .016f, 1.03f);
            }
            if (screw.IsRemoved || screw.IsTight)
                WorkshopAudio.Play(WorkshopSound.ScrewComplete, .18f, screw.transform.position);
            return applied;
        }

        bool HandleFasteners(Mouse mouse)
        {
            bool pressed = mouse.leftButton.wasPressedThisFrame;
            if (TurningDriver)
            {
                if (mouse.rightButton.isPressed || (SettingsMenu.ToggleHoldEnabled ? pressed : !mouse.leftButton.isPressed))
                    benchDriver.End();
                else benchDriver.Hold(Dt);
                if (!TurningDriver)
                {
                    Commit();
                    benchDriver.FollowPointer(pointer);
                }
                return true;
            }

            if (benchDriver.IsSelected) benchDriver.FollowPointer(pointer);
            if (!pressed) return false;
            if (hover == "Driver")
            {
                benchDriver.Select(view);
                benchDriver.FollowPointer(pointer);
                WorkshopAudio.Play(WorkshopSound.ToolPickUp, .2f);
                return true;
            }
            if (hover is not ("BoltL" or "BoltR"))
            {
                DropDriver();
                return false;
            }
            bool lhs = hover == "BoltL";
            var screw = lhs ? leftBolt : rightBolt;
            if (!screw.isActiveAndEnabled || (lhs ? State.Left : State.Right) == 0) return false;
            if (screw.IsRemoved)
            {
                if (!fastenerTray.TryTake(screw)) { Say("В лотке нет подходящего винта."); return true; }
                State.TryInstall(lhs);
                screw.Insert();
                State.Parts.SetThread(lhs, screw.Tightness - 1f);
                Commit();
            }
            benchDriver.Begin(screw, view, pointer, TurnFastener);
            return true;
        }
    }
}
