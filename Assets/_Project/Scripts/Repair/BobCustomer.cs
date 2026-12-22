using System.Collections.Generic;
using UnityEngine;
using Part = BORis.BobBenchState.Part;
using GearKind = BORis.BobBenchState.GearKind;
using Load = BORis.BobBenchState.Load;

namespace BORis
{
    // The order keeps its existing transport handle, colliders and drawer sockets.
    // Use one independent, metre-scale rig from the first arrival to the farewell.
    public sealed class BobCustomer : MonoBehaviour
    {
        WorkshopSession session;
        Workbench bench;
        Vector3 feet;
        bool posing, onTable, dirty, stocked, gearStocked;
        readonly List<Collider> suspended = new();
        public BobServiceRig Rig { get; private set; }
        internal CarryVolume SupportShape { get; private set; }
        MeshRenderer[] swinging;
        float tilt;

        internal void BeginCarry(bool fromTable)
        {
            // Prepare the silhouette in the actual cradle pose, including the separate
            // tray, without adding fixed fixtures to the robot's collision volume.
            Rig.Support(0,false,false,false);
            Rig.Pose(session.BobState,true,Load.Empty,0,Part.None,0,GearKind.Empty,0);
            Rig.HideSupports();
            SupportShape = new CarryVolume(transform,bench.Robot,model:Rig.Root,bind:bench.RobotTablePose);
            swinging ??= new[] {
                Rig.Node("Tray").GetComponent<MeshRenderer>(), Rig.Node("Head").GetComponent<MeshRenderer>(),
                Rig.Node("HandR").GetComponent<MeshRenderer>(), Rig.Node("HandL").GetComponent<MeshRenderer>()
            };
            Rig.Apply(transform.TransformPoint(feet),transform.rotation,false,true,0,0,false,0,0,0);
            Rig.HideSupports();
            tilt = fromTable ? 1 : 0;
        }

        internal bool Tip(bool down, out bool blocked)
        {
            blocked = false;
            float target = down ? 1 : 0;
            float next = Mathf.MoveTowards(tilt,target,Mathf.Min(.05f, Time.deltaTime) / .39f);
            while (tilt != next)
            {
                float sample = Mathf.MoveTowards(tilt,next,.009f);
                PoseAt(sample);
                foreach (var moving in swinging)
                {
                    if (SupportShape.ClearMovingMesh(moving)) continue;
                    PoseAt(tilt);
                    blocked = true;
                    return false;
                }
                tilt = sample;
            }
            return tilt == target;
        }

        void PoseAt(float fraction)
        {
            float t = Mathf.SmoothStep(0,1,fraction);
            Vector3 local = Vector3.Lerp(feet,BobServiceRig.BenchLocal,t);
            float lift = Mathf.Sin(Mathf.PI*t)*.045f;
            Rig.Tilt(transform.TransformPoint(local)+Vector3.up*lift,transform.rotation,t,
                transform.position.y-bench.RobotTablePose.position.y);
        }

        public static void Prepare(RobotRepair robot, WorkshopSession session, Workbench bench, GameObject model)
        {
            if (robot.TryGetComponent<BobCustomer>(out _)) return;
            var bob = robot.gameObject.AddComponent<BobCustomer>();
            bob.session = session;
            bob.bench = bench;
            bob.Rig = new BobServiceRig(robot.gameObject.scene,model);
            bob.Rig.Prepare(bench.transform);
            // These two receptacles are part of the legacy prefab, but belong
            // to the workbench. Keep them under the parked panels and fasteners.
            var tray = robot.transform.Find("CoverTray");
            var screws = robot.transform.Find("ScrewTray");
            foreach (var r in robot.GetComponentsInChildren<Renderer>(true))
            {
                bool fixedTray = r.transform.parent == screws &&
                    r.name is "Bottom" or "FrontRim" or "BackRim" or "LeftRim" or "RightRim";
                r.forceRenderingOff = !fixedTray && !(tray && r.transform.IsChildOf(tray));
            }
            if (tray && tray.Find("BlenderTray/CoverTrayModel/BlenderMesh") is Transform coverMesh)
                coverMesh.GetComponent<MeshRenderer>().enabled = true;
            bob.dirty = true;
        }

        internal void RestoreOn(RobotRepair robot) => Prepare(robot,session,bench,session.ActiveOrder.ServiceModel);

        internal void Position(Transform destination)
        {
            SupportShape = null;
            if (destination) feet = transform.InverseTransformPoint(destination.position);
            dirty = true;
        }

        public void Control(bool active)
        {
            // Walking and transport still use the hidden RobotRepair shell.
            // Its solid cover intersects both of Bob's panels at their seats.
            // The trays are real workshop furniture and must stay solid.
            if (active && !posing)
            {
                var panels = transform.Find("CoverTray");
                var screws = transform.Find("ScrewTray");
                foreach (var shape in GetComponentsInChildren<Collider>())
                {
                    if (!shape.enabled || shape.isTrigger || shape.transform.IsChildOf(panels)
                        || shape.transform.IsChildOf(screws)) continue;
                    suspended.Add(shape);
                    shape.enabled = false;
                }
            }
            else if (!active)
            {
                foreach (var shape in suspended)
                    if (shape) shape.enabled = true;
                suspended.Clear();
            }
            posing = active;
            dirty = true;
            if (!active) LateUpdate();
        }

        void LateUpdate()
        {
            if (posing || !bench || !session || Rig == null || !Rig.Root) return;
            bool table = bench.RobotOnTable && bench.Robot && bench.Robot.gameObject == gameObject;
            bool onMat = session.SpareDriveOnBench && !(bench.SpareDrawer && bench.SpareDrawer.InTransit);
            bool gear = session.SpareGearOnBench && !(bench.SpareDrawer && bench.SpareDrawer.GearInTransit);
            if (dirty || table != onTable || stocked != onMat || gearStocked != gear)
            {
                dirty = false;
                onTable = table;
                stocked = onMat;
                gearStocked = gear;
                Rig.Stock(table && stocked,session.BobState?.Replacement == true,table && gear);
                if (table)
                {
                    var state = session.BobState ?? new BobBenchState();
                    var layout = state.table;
                    Rig.Support(layout.raised ? 1 : 0,layout.tray,layout.cup,layout.meal);
                    Rig.Pose(state,true,layout.meal ? Load.Meal : layout.cup ? Load.Cup : Load.Empty,
                        0,Part.None,0,GearKind.Empty,layout.angle);
                }
                else
                {
                    Rig.Apply(transform.TransformPoint(feet),transform.rotation,false,true,0,0,false,0,0,0);
                    Rig.Wheel(GearKind.New).gameObject.SetActive(false);
                }
            }
            if (SupportShape != null && tilt > 0) PoseAt(tilt);
            else if (!table) Rig.Root.SetPositionAndRotation(transform.TransformPoint(feet),transform.rotation);
        }

        void OnEnable()
        {
            if (Rig != null && Rig.Root) Rig.Root.gameObject.SetActive(true);
        }

        void OnDisable()
        {
            if (Rig != null && Rig.Root) Rig.Root.gameObject.SetActive(false);
        }

        void OnDestroy() => Rig?.Dispose();
    }
}
