using UnityEngine;

namespace BORis
{
    public sealed partial class MasterPresence
    {
        // Each arm can reverse its own trip. The idle hand never takes over
        // an item in flight. Keep the last working pose after RestorePose
        // has already sent the *logical* tool back to its slot.
        struct Transfer
        {
            public Pose start, work;
            public Quaternion workRotation, dockRotation;
            public Vector3 centre;
            public TrayArc arc;
            public float fingers, pinch, radius, approach, travel, firstGrip, firstPinch;
            public float settle;
        }

        int NearestHand(RepairTool tool)
        {
            var dock = tool.Dock;
            Vector3 handle = dock.position + dock.rotation * GripCentre(tool);
            // Compare the two ready poses, so the end of a previous stroke
            // and the order of two overlapping returns cannot bias the pick.
            float distance = Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * .5f) * RestDepth;
            var offset = view.transform.right * (distance * view.aspect * .73f);
            var centre = view.transform.TransformPoint(0,-distance-.075f,RestDepth);
            return (handle - (centre-offset)).sqrMagnitude < (handle - (centre+offset)).sqrMagnitude ? -1 : 1;
        }

        static Vector3 GripCentre(RepairTool tool) => tool switch
        {
            ScrewdriverTool => new Vector3(0,.222f,0),
            SolderingTool => new Vector3(0,.145f,0),
            WeldingTool => new Vector3(0,.220f,0),
            TweezersTool => new Vector3(.025f,0,0),
            _ => new Vector3(0,.104f,.061f)
        };

        static float Ease(float from, float to, float t) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,to,t));

        internal bool Presents(RepairTool tool) => interaction && interaction.isActiveAndEnabled
            && interaction.IsAtWorkbench && interaction.HeldTool == tool;

        internal float Travel(RepairTool tool) => !tool || held != tool ? 0f
            : leftMotion.tool == tool ? leftMotion.transfer.travel
            : rightMotion.tool == tool ? rightMotion.transfer.travel : 0f;

        internal bool AtWork(RepairTool tool) => Travel(tool) >= 1f;

        internal bool DriverSeated(ScrewdriverTool driver) => fastener == driver.Target && AtWork(driver);

        Quaternion AtStand(RepairTool tool, int side, Quaternion workingGrip)
        {
            var dock = tool.Dock;
            if (tool is TweezersTool)
                // Straddle the enamel pads from above, with the opposing
                // fingertips on the same spring faces as in the working pose.
                return dock.rotation * Quaternion.LookRotation(new Vector3(-.883f,-side*.469f,0),Vector3.back);
            var axis = dock.rotation * Vector3.up;
            // Keep the thumb at the same end of the handle during the lift.
            if (Vector3.Dot(workingGrip * Vector3.right,tool.transform.up)<0) axis = -axis;
            var forward = view.transform.TransformDirection(-side*.46f,.38f,1);
            if (tool is BrushTool)
                forward = view.transform.TransformDirection(side*.42f,.45f,.82f);
            var grip = Wrap(axis,forward) * PalmAngle(tool,side);
            if (tool is SolderingTool)
            {
                // Roll the hand about the insulated grip. Enter the narrow
                // lane between the tester and the rim from the operator's side.
                var bench = tool.GetComponentInParent<Workbench>();
                if (bench)
                {
                    var cuff = Vector3.ProjectOnPlane(grip * Vector3.back,axis);
                    var aisle = Vector3.ProjectOnPlane(-bench.transform.forward,axis);
                    grip = Quaternion.AngleAxis(Vector3.SignedAngle(cuff,aisle,axis),axis) * grip;
                }
            }
            return grip;
        }

        bool TransferTool(MasterGlove glove, int side, ref WorkMotion arm, bool reaching,
            ref Pose wrist, ref float grip, ref float pinch, ref float radius)
        {
            ref Transfer move = ref arm.transfer;
            var wanted = reaching ? held : null;
            float dt = Time.deltaTime;
            if (!arm.tool && !wanted) return false;
            if (!arm.tool)
            {
                arm.tool = wanted;
                move = new Transfer
                {
                    start = new Pose(glove.Root.position,glove.Root.rotation),
                    firstGrip = arm.grip, firstPinch = arm.pinch,
                    dockRotation = AtStand(wanted,side,wrist.rotation),
                    arc = PlanTrayArc(wanted,side)
                };
            }

            var tool = arm.tool;
            bool take = tool == wanted;
            var dock = tool.Dock;
            if (take)
            {
                var t = tool.transform;
                move.work = new Pose(t.position,t.rotation);
                move.workRotation = wrist.rotation;
                move.fingers = grip;
                move.pinch = pinch;
                move.radius = radius;
                move.centre = Quaternion.Inverse(t.rotation) *
                    (wrist.position + wrist.rotation * glove.GripPoint(grip,pinch) - t.position);
                if (move.travel >= 1)
                {
                    arm.tip = tool.WorkPoint;
                    return true;
                }
            }
            else if (wanted)
            {
                // A second selection waits on its own support, even though the
                // input system is already aiming it at the new workpiece.
                CarryTool(wanted,wanted.Dock);
                arm.firstPart = displayed;
            }

            // Close before lifting. On a quick cancellation simply withdraw
            // empty fingers. Interrupting the return reverses from this pose.
            float tempo = player.IsReturning ? 2.25f : !take && wanted ? 1.4f : 1;
            // Ease the torch away from the groove before sweeping to the
            // right. Give the head time to draw back and reveal the socket.
            if (!take && !wanted && !player.IsReturning && tool is WeldingTool)
                tempo *= 1 - .63f*support*Ease(.68f,.97f,move.travel);
            if (take && tool.IsActive) tempo = tool switch
            {
                ScrewdriverTool => 1.62f,
                WeldingTool => 1.28f,
                SolderingTool => 1.1f,
                _ => 1.52f
            };
            if (take && move.approach < 1)
            {
                float previous = move.approach;
                move.approach = Mathf.MoveTowards(move.approach,1,dt*tempo/.34f);
                if (previous < .97f && move.approach >= .97f)
                    WorkshopAudio.Play(WorkshopSound.ToolPickUp,.17f,dock.position);
            }
            else if (take || move.travel > 0)
            {
                float seconds = tool is TweezersTool or SolderingTool ? .36f : tool is WeldingTool ? .55f : .39f;
                move.travel = Mathf.MoveTowards(move.travel,take ? 1 : 0,dt*tempo/seconds);
                if (!take && move.travel == 0)
                {
                    move.settle = .035f;
                    // The previous brace may have been on a connector. Once
                    // seated, withdraw to the free pose rather than reaching
                    // back towards that old contact. A mid-air reversal still
                    // retraces the original path.
                    if (!wanted) move.start = wrist;
                    WorkshopAudio.Play(WorkshopSound.ToolPickUp,.11f,dock.position);
                }
            }
            else if (move.settle > 0) move.settle -= dt*tempo;
            else
            {
                move.approach = Mathf.MoveTowards(move.approach,0,dt*tempo/.38f);
                if (move.approach <= MasterGlove.FirstCurl)
                {
                    arm.tool = null;
                    // Force a new blend from the actual fingers even when
                    // another reach has been queued on the same hand.
                    arm.reaching = !reaching;
                    if (wanted)
                    {
                        wrist = new Pose(glove.Root.position,glove.Root.rotation);
                        grip = arm.grip;
                        pinch = arm.pinch;
                        radius = 0;
                        return true;
                    }
                    return false;
                }
            }

            float close = Ease(.59f,.985f,move.approach);
            float open = Ease(0,.56f,move.approach);
            grip = Mathf.Lerp(Mathf.Lerp(move.firstGrip,.09f,open),move.fingers,close);
            pinch = Mathf.Lerp(move.firstPinch,move.pinch,close);
            radius = move.radius * close;
            float u = move.travel;
            var socket = move.centre;
            // The wrist stays at a fixed distance from the seated handle as
            // the fingers open. The heel of the precision grip clears the lip.
            var anchor = glove.GripPoint(move.fingers,move.pinch);
            if (tool is TweezersTool) anchor.x -= side*.006f*(1-Ease(.24f,.65f,u));
            var homePoint = dock.position + dock.rotation * socket;
            var shown = dock;
            if (move.travel == 0)
            {
                // The wrist turns before the fingertips arrive. Approach
                // from the operator's side and settle around the stationary shaft.
                var aim = homePoint - move.dockRotation * anchor;
                float path = Ease(0,tool is TweezersTool or BrushTool ? .81f : .72f,move.approach);
                var arc = view.transform.TransformDirection(.025f*side,.06f,-.09f);
                wrist.position = Vector3.Lerp(move.start.position,aim,path)
                    + (arc + move.arc.palm*(2*path*path)) * (4*path*(1-path));
                wrist.rotation = Quaternion.Slerp(move.start.rotation,move.dockRotation,Ease(.03f,.69f,move.approach));
            }
            else
            {
                // Clear the socket axially before swinging across the mat.
                // The return follows the same clearance and settles vertically.
                float along = Ease(.18f,1,u);
                float steer = tool is BrushTool ? Ease(.06f,.95f,u) : Ease(.21f,.94f,u);
                var destination = move.work.position + move.work.rotation * socket;
                var centre = Vector3.Lerp(homePoint,destination,along) + move.arc.Offset(u)
                    - view.transform.forward * (.105f*4*along*(1-along));
                wrist.rotation = Quaternion.Slerp(move.dockRotation,move.workRotation,steer);
                wrist.position = centre - wrist.rotation * anchor;
                // Interpolate roll in the grip frame so the rotation pivots
                // at the palm, not at the tip or the mesh origin.
                var local = Quaternion.Slerp(Quaternion.Inverse(move.dockRotation)*dock.rotation,
                    Quaternion.Inverse(move.workRotation)*move.work.rotation,steer);
                shown.rotation = wrist.rotation * local;
                shown.position = centre - shown.rotation * socket;
            }
            arm.tip = shown.position + shown.rotation * tool.transform.InverseTransformPoint(tool.WorkPoint);
            if (take || move.travel > 0) CarryTool(tool,shown);
            return true;
        }
    }
}
