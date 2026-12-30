using UnityEngine;

namespace BORis
{
    public sealed partial class MasterPresence
    {
        // The hand owns its approach and release, the part owns the point of contact.
        // Keep the last world pose on cancellation: a rejected part may already be
        // back in its tray by the time LateUpdate is called.
        struct AssistMotion
        {
            public float phase, amount;
            public Pose wrist;
            public Vector3 contact, normal;
            public bool edge, panel, trayArc;
            public Transform anchor;
        }

        struct HoldPoint
        {
            public Transform anchor;
            public Pose wrist;
            public Vector3 contact, normal;
            public bool edge, panel;
            public float duration;
        }

        internal const float PanelGripTime = .235f;
        HoldPoint leftHold, rightHold;
        float panelReleaseAt;
        RepairConnector plug;
        Vector3 plugStart, plugPosition;
        float plugTime;
        bool clickPending;

        internal bool Grips(Transform part) =>
            leftMotion.assist.anchor == part && leftMotion.assist.phase == 1 &&
            rightMotion.assist.anchor == part && rightMotion.assist.phase == 1;

        // Game state, saves and the pick collider change on the accepted click.
        // Only the mesh travels. A second click reverses from the visible position.
        internal bool BeginPlug(RepairConnector target)
        {
            if (!isActiveAndEnabled || !working || !working.gameObject.activeSelf ||
                !target.Plug || leftMotion.tool || rightMotion.tool) return false;
            bool reverse = plug == target;
            plugStart = reverse ? plugPosition : target.Plug.localPosition
                + target.Travel * (target.IsConnected ? 1 : -1);
            plugPosition = plugStart;
            plugTime = reverse ? Mathf.Min(plugTime,.21f) : 0;
            plug = target;
            clickPending = true;
            return true;
        }

        void ReleasePlug()
        {
            if (plug && clickPending) plug.Click();
            clickPending = false;
            plug = null;
        }

        void ClearAssistance()
        {
            leftHold = rightHold = default;
            panelReleaseAt = 0;
            ReleasePlug();
        }

        bool PlanAssistance(Vector3? contact, float dt)
        {
            leftHold = rightHold = default;
            var robot = interaction.Robot;
            var cover = robot ? robot.Cover : null;
            // Let the panel take its weight on the tray before peeling the
            // fingers away. The collider and input are already available.
            bool onTray = cover && robot.IsIntroduction && cover.IsSupported && !cover.IsInstalled;
            if (onTray && cover.IsStowing) panelReleaseAt = Time.time + .14f;
            else if (!onTray || held || plug || interaction.HeldPart) panelReleaseAt = 0;
            if (plug)
            {
                if (!robot || robot.Connector != plug || !robot.InstalledDrive || held || contact.HasValue ||
                    (cover && cover.IsInstalled) || interaction.ReadingJournal || !plug.isActiveAndEnabled)
                    ReleasePlug();
                else if (MovePlug(robot,dt)) return true;
            }
            if (held)
            {
                // Start the support while the working hand closes on the handle.
                // A hand that is returning another tool always has priority.
                var motion = side > 0 ? rightMotion : leftMotion;
                if (motion.tool != held || motion.transfer.approach < .46f) return false;
                ref var free = ref (side > 0 ? ref leftHold : ref rightHold);
                if (held is ScrewdriverTool driver && driver.Target)
                {
                    var part = driver.Target.GetComponentInParent<RepairPart>();
                    if (part && part == cover)
                        free = SteadyCover(part,driver.Target,robot.IsMira,-side);
                }
                else if (held is BrushTool brush && brush.IsActive && robot && cover)
                {
                    if (robot.IsMira)
                    {
                        // The enamel strip outside the panel is clear of both
                        // the screw heads and the sweeping bristles.
                        var rim = robot.InspectionPivot.InverseTransformPoint(cover.InstallationAnchor.position);
                        free = Palm(robot.InspectionPivot,rim+new Vector3(-side*.325f,-.032f,0),
                            new Vector3(side*.42f,1,0),-Vector3.forward,.29f);
                    }
                    else if (cover.IsInstalled)
                        free = Palm(cover.transform,new Vector3(-side*.332f,.015f,-.04f),
                            new Vector3(side*.08f,1,0),-Vector3.forward,.29f);
                }
                else if (held is SolderingTool iron && iron.Target && robot && cover)
                {
                    // Rest the heel along the cool lip, away from the exposed trace.
                    var socket = cover.InstallationAnchor;
                    free = Palm(socket,new Vector3(-side*.426f,-.183f,.0415f),
                        new Vector3(side*.11f,1,0),-Vector3.forward,.34f);
                }
                return false;
            }

            if (!robot) return false;
            // In two-click mode the pointer can pause between selection and drag.
            bool grasp = cover && interaction.HeldPart == cover &&
                (contact.HasValue || (onTray && SettingsMenu.ToggleHoldEnabled));
            if (cover && (grasp || cover.IsStowing || Time.time < panelReleaseAt))
            {
                float x = robot.IsMira ? .2235f : .400f;
                float y = robot.IsMira ? -.178f : -.204f;
                float thickness = robot.IsMira ? .025f : .040f;
                float duration = cover.IsStowing ? .16f : PanelGripTime;
                var lid = cover.transform;
                // Follow the actual edge, even with the inspection view tilted.
                // As the panel rolls over, the thumbs slide around the lips.
                // Exchange faces without twisting either forearm through 180°.
                var screenUp = Vector3.ProjectOnPlane(view.transform.up,lid.right);
                float angle = Vector3.SignedAngle(lid.up,screenUp,lid.right);
                float tilt = Mathf.Min(Mathf.Abs(angle),180-Mathf.Abs(angle));
                float roll = angle - Mathf.Sign(angle)*Mathf.Min(tilt,27)
                    * Mathf.Clamp((90-Mathf.Abs(angle))/38,-1,1);
                var along = Quaternion.AngleAxis(roll,lid.right)*lid.up;
                var frame = Quaternion.LookRotation(along,Vector3.Cross(along,lid.right));
                float face = Vector3.Dot(lid.up,along);
                // The thumb pad is not a point. Its leading and trailing
                // edges must both clear the rim before swapping sides.
                float slope = Vector3.Dot(lid.forward,along);
                float stop = workRight.PanelStop(face,slope,thickness);
                var line = lid.position + lid.up*((y+.108f)*face);
                var centre = line - along*.108f - lid.forward * ((thickness+stop)*face);
                // The render-only perspective correction must pivot on the
                // moving lip itself, not on a point inside the thumb.
                var edge = line - lid.forward*Mathf.Clamp((thickness+stop)*face,-thickness,thickness);
                leftHold = Panel(lid,centre-lid.right*(x+stop),frame,-1,duration,edge-lid.right*x);
                rightHold = Panel(lid,centre+lid.right*(x+stop),frame,1,duration*.88f,edge+lid.right*x);
                return true;
            }
            if (interaction.HeldLimb && interaction.HeldLimb.IsShoulder)
            {
                var link = interaction.HeldLimb.Part;
                // The distal cuff is on the left. Guide the other end from
                // below the bearing so the outline of the socket stays open.
                leftHold = GuideLink(link,-1,.18f);
                rightHold = GuideLink(link,1,.23f);
                return true;
            }
            return false;
        }

        static HoldPoint SteadyCover(RepairPart cover, ScrewFastener screw, bool mira, int sign)
        {
            // Load the clear area above the fasteners. Stay on the cover as it
            // springs away from the chassis on the last turn.
            float y = cover.transform.InverseTransformPoint(screw.transform.position).y;
            float x = cover.transform.InverseTransformPoint(screw.transform.position).x;
            // On the near-side screws come in from the flank. Keep the
            // driver's wrist and the slot visible between the two sleeves.
            if (x*sign > 0)
            {
                var clear = mira ? new Vector3(sign*.268f,.158f,0)
                    : new Vector3(sign*.368f,y > 0 ? -.087f : .060f,-.04f);
                return Palm(cover.transform,clear,new Vector3(-sign*.66f,1,0),-Vector3.forward,.30f);
            }
            var p = mira ? new Vector3(sign*.10f,-.030f,-.025f)
                : new Vector3(sign*.19f,y > 0 ? -.064f : .065f,-.04f);
            return Palm(cover.transform,p,new Vector3(-sign*.42f,1,0),-Vector3.forward,.30f);
        }

        static HoldPoint Palm(Transform anchor, Vector3 at, Vector3 along, Vector3 normal, float duration)
        {
            // The Brace pose shares a plane between the palm heel and the pads.
            var point = anchor.TransformPoint(at);
            var frame = anchor.rotation * Quaternion.LookRotation(along,normal);
            float mirror = at.x < 0 ? 1 : -1;
            var rotation = frame * Quaternion.FromToRotation(new Vector3(.13f*mirror,1,-.063f),Vector3.up);
            return new HoldPoint { anchor = anchor, contact = point, duration = duration, normal = frame*Vector3.up,
                wrist = new Pose(point + frame*new Vector3(0,.0315f,-.10f),rotation) };
        }

        HoldPoint GuideLink(Transform link, int sign, float seconds)
        {
            var eye = view.transform;
            // The link faces the other way in the rack. Follow the two
            // outside edges as it rolls, so neither wrist crosses the other.
            float across = Vector3.Dot(link.up,eye.right);
            var rim = eye.right - link.up*across;
            var centre = link.TransformPoint(0,-.25f+sign*.102f*across,0);
            var finger = (eye.up - eye.right*(sign > 0 ? .68f : -.16f)).normalized;
            var rotation = Quaternion.LookRotation(finger,-eye.forward);
            var point = centre + rim*(sign*.068f) - eye.forward*(sign > 0 ? .074f : .079f);
            return new HoldPoint {anchor = link, contact = point, edge = true, duration = seconds,
                wrist = new Pose(point-rotation*new Vector3(-sign*.042f,-.033f,.098f),rotation)};
        }

        static HoldPoint Panel(Transform lid, Vector3 point, Quaternion frame, int sign, float duration, Vector3 edge)
        {
            // Thumb flat on the face, four finger pads along the side wall.
            var rotation = frame * MasterGlove.PanelRotation;
            if (sign < 0) rotation *= Quaternion.AngleAxis(180,Vector3.forward);
            var offset = MasterGlove.PanelWrist;
            offset.x *= sign;
            var wrist = point + frame * offset;
            return new HoldPoint { anchor = lid, duration = duration, edge = true, panel = true,
                wrist = new Pose(wrist,rotation), contact = edge };
        }

        static HoldPoint Edge(Transform anchor, Vector3 point, Quaternion rotation, int sign, float duration)
        {
            var wrist = point + rotation * new Vector3(.048f*sign,.032f,0);
            return new HoldPoint { anchor = anchor, duration = duration, edge = true,
                wrist = new Pose(wrist,rotation), contact = wrist + rotation*new Vector3(-sign*.073f,-.032f,.102f) };
        }

        bool MovePlug(RobotRepair robot, float dt)
        {
            plugTime += dt;
            if (plugTime >= .52f)
            {
                ReleasePlug();
                return false;
            }
            var body = plug.Plug;
            float stroke = Ease(.215f,.414f,plugTime);
            plugPosition = Vector3.Lerp(plugStart,body.localPosition,stroke);
            // Clear the socket before moving across it. The ferrule stops
            // before the fingers start to open.
            plugPosition.z -= .018f*4*stroke*(1-stroke);
            if (clickPending && plugTime >= (plug.IsConnected ? .395f : .25f))
            {
                plug.Click();
                clickPending = false;
            }
            if (stroke < 1)
                CarryMeshes(body,new Pose(body.parent.TransformPoint(plugPosition),body.rotation));

            var rim = plugPosition + (robot.IsMira ? new Vector3(.0245f,-.102f,-.01f)
                : new Vector3(.0475f,-.102f,-.0375f));
            var frame = body.parent.rotation * Quaternion.LookRotation(Vector3.up,Vector3.back);
            rightHold = Edge(body.parent,body.parent.TransformPoint(rim),frame,1,.202f);
            // The motor core stands 22 mm proud of the cartridge. Bear on
            // its lower left face, between the upper screw and the shaft.
            leftHold = Palm(robot.InstalledDrive.transform,
                robot.IsMira ? new Vector3(-.013f,-.022f,-.045f) : new Vector3(-.060f,-.030f,-.083f),
                new Vector3(.32f,1,0),-Vector3.forward,.17f);
            return true;
        }

        void ApplyAssistance(ref WorkMotion arm, int sign, ref Pose rest, ref float flat, out float edge)
        {
            edge = 0;
            ref var motion = ref arm.assist;
            if (arm.tool || arm.reaching || support > 0 && sign < 0)
            {
                motion = default;
                return;
            }
            var target = sign < 0 ? leftHold : rightHold;
            bool approach = target.anchor && (motion.phase <= 0 || target.anchor == motion.anchor);
            if (approach)
            {
                motion.anchor = target.anchor;
                motion.wrist = target.wrist;
                motion.edge = target.edge;
                motion.panel = target.panel;
                motion.contact = target.contact;
                motion.normal = target.normal;
            }
            else if (motion.phase <= 0) return;

            float seconds = approach ? target.duration : .26f;
            motion.phase = Mathf.MoveTowards(motion.phase,approach ? 1 : 0, Time.deltaTime/seconds);
            float t = motion.amount = Ease(0,1,motion.phase);
            // Lift clear of the rim on the way back. Relax the thumb before
            // withdrawing the arm, including when a pull is cancelled.
            Vector3 arc = view.transform.TransformDirection(.032f*sign,.012f,-.092f);
            if (motion.panel && motion.anchor)
            {
                arc += motion.anchor.right*(.086f*sign);
                // Lift the inside hand clear of the drive before swinging
                // back from the tray. The outside hand peels off the far lip.
                // Retrace the same arc if the grip reverses mid-withdrawal,
                // even after the part has lost support and begun moving.
                if (!approach && interaction.Robot && interaction.Robot.IsIntroduction
                    && motion.anchor == interaction.Robot.Cover.transform
                    && interaction.Robot.Cover.IsSupported && !interaction.Robot.Cover.IsInstalled)
                    motion.trayArc = true;
                if (motion.trayArc)
                {
                    arc += sign > 0 ? view.transform.TransformDirection(-.32f,0,-.32f)
                        : -motion.anchor.right*.18f - view.transform.forward*.26f;
                }
            }
            if (motion.phase == 0 || motion.phase == 1) motion.trayArc = false;
            rest.position = Vector3.Lerp(rest.position,motion.wrist.position,t) + arc*(4*t*(1-t));
            rest.rotation = Quaternion.Slerp(rest.rotation,motion.wrist.rotation,Ease(.025f,.91f,motion.phase));
            arm.tip = Vector3.Lerp(rest.position,motion.contact,t);
            if (motion.edge) edge = Ease(approach ? .53f : .66f,1,motion.phase);
            else flat = Ease(.34f,1,motion.phase);
        }
    }
}
