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
        bool posing, onTable, dirty, stocked;
        public BobServiceRig Rig { get; private set; }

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
            if (destination) feet = transform.InverseTransformPoint(destination.position);
            dirty = true;
        }

        public void Control(bool active)
        {
            posing = active;
            dirty = true;
            if (!active) LateUpdate();
        }

        void LateUpdate()
        {
            if (posing || !bench || !session || Rig == null || !Rig.Root) return;
            bool table = bench.RobotOnTable && bench.Robot && bench.Robot.gameObject == gameObject;
            bool onMat = session.SpareDriveOnBench && !(bench.SpareDrawer && bench.SpareDrawer.InTransit);
            if (dirty || table != onTable || stocked != onMat)
            {
                dirty = false;
                onTable = table;
                stocked = onMat;
                Rig.Stock(table && stocked,session.BobState?.Replacement == true);
                if (table)
                    Rig.Pose(session.BobState ?? new BobBenchState(),true,Load.Empty,0,Part.None,0,GearKind.Empty,0);
                else
                {
                    Rig.Apply(transform.TransformPoint(feet),transform.rotation,false,true,0,0,false,0,0,0);
                    Rig.Wheel(GearKind.New).gameObject.SetActive(false);
                }
            }
            if (!table) Rig.Root.SetPositionAndRotation(transform.TransformPoint(feet),transform.rotation);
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
