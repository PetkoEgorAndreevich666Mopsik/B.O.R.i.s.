using UnityEngine;
using Part = BORis.BobBenchState.Part;
using GearKind = BORis.BobBenchState.GearKind;
using Load = BORis.BobBenchState.Load;

namespace BORis
{
    public partial class BobServiceRig
    {
        BobBenchState state;
        Part moving;
        float progress;
        Mesh replacement, cleanHousing, originalHousing;
        MeshFilter housing, stockHousing;
        Transform fresh, stock, seal, spareSeal, sealedWheel;
        bool suppliedGear;

        Transform bench;
        public Transform StockDrive => stock;

        public Transform Wheel(GearKind kind) => kind == GearKind.New ? fresh : nodes["Gear"];

        internal static readonly Color SealColor = new(.1f,.73f,.66f);

        internal static Transform AttachSeal(Transform lid, Material material)
        {
            var stamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            stamp.name = "Пломба";
            var shape = stamp.GetComponent<Collider>();
            shape.enabled = false;
            Release(shape);
            stamp.GetComponent<MeshRenderer>().sharedMaterial = material;
            stamp.transform.SetParent(lid,false);
            stamp.transform.localScale = new Vector3(.084f,.023f,.003f);
            stamp.transform.localPosition = new Vector3(.104f,.099f,-.012f);
            return stamp.transform;
        }

        public void Prepare(Transform workbench)
        {
            if (bench == workbench) return;
            bench = workbench;
            housing = Node("Drive").GetComponent<MeshFilter>();
            originalHousing = housing.sharedMesh;
            cleanHousing = BobGearMesh.WithoutChip(originalHousing);
            // Detached stock is a sealed assembly. It never owns a second repair state.
            stock = Object.Instantiate(Node("Drive"),platform,false);
            stock.name = "ПР-2 · запас";
            stockHousing = stock.GetComponent<MeshFilter>();
            stockHousing.sharedMesh = cleanHousing;
            stock.gameObject.SetActive(false);
            seal = AttachSeal(Node("DriveLid"),Surface("Seal",SealColor));
            seal.gameObject.SetActive(false);
            spareSeal = Object.Instantiate(seal,stock.Find("DriveLid"),false);
            var gear = Node("Gear");
            // A radial lacquer mark makes a stalling shaft legible through the closed lid.
            var mark = Primitive("Метка вала",PrimitiveType.Cube,Surface("Index",new Color(.28f,.066f,.04f)));
            mark.SetParent(gear,false);
            mark.localScale = new Vector3(.012f,.0045f,.001f);
            mark.localPosition = new Vector3(.006f,0,-.1232f);
            fresh = Object.Instantiate(gear,gear.parent,false);
            fresh.name = "Spare";
            replacement = BobGearMesh.Replacement(gear.GetComponent<MeshFilter>().sharedMesh);
            fresh.GetComponent<MeshFilter>().sharedMesh = replacement;
            fresh.gameObject.SetActive(false);
            // A sealed replacement has its own wheel. Never borrow the one
            // the player ordered separately or left on the mat.
            sealedWheel = Object.Instantiate(fresh,gear.parent,false);
            sealedWheel.name = "Заводской вал ПР-2";
        }

        // Leave the centre of the spare clear of the hanging light switch
        // in the service view. The drawer also uses this pose for delivery.
        internal static readonly Vector3 StockPlace = new(-1.388f,1.164f,-.325f);

        internal static readonly Vector3 SpareGearPlace = new(-.47f,1.124f,-.118f);

        internal void Stock(bool available, bool replacement, bool gearOnBench)
        {
            suppliedGear = gearOnBench;
            stock.gameObject.SetActive(available);
            if (available) stockHousing.sharedMesh =
                replacement && state != null && !state.NewGearInOriginal ? originalHousing : cleanHousing;
            seal.gameObject.SetActive(replacement);
            spareSeal.gameObject.SetActive(!replacement);
            if (available) stock.SetLocalPositionAndRotation(StockPlace,FaceUp);
        }

        float Progress(Part part, float demo)
        {
            if (state == null) return demo;
            if (moving == part) return progress;
            return state.Off(part) ? 1 : 0;
        }

        public void Pose(BobBenchState current, bool service, Load load, float lift, Part part,
                         float fractionOff, GearKind movingGear, float angle)
        {
            state = current;
            moving = part;
            progress = fractionOff;
            var worn = nodes["Gear"];
            var drive = nodes["Drive"];
            // A loose wheel must stay on the work surface when the housing is
            // picked up. Only seated or moving wheels use the shaft as parent.
            float Travel(GearKind kind) => state.Replacement ? 1 : part == Part.Gear && movingGear == kind
                ? fractionOff : state.Installed == kind ? 0 : 1;
            void Mount(Transform wheel, GearKind kind)
            {
                var parent = Travel(kind) < 1 ? drive : platform;
                if (wheel.parent != parent) wheel.SetParent(parent,false);
            }
            Mount(worn,GearKind.Worn);
            Mount(fresh,GearKind.New);
            var at = service ? BenchLocal : new Vector3(2.95f,0,1.25f);
            Apply(bench.TransformPoint(at),bench.rotation * Quaternion.Euler(service ? 60 : 0,0,0),
                  service,false,lift,(int)load,state.Fails(load),0,0,0);

            bool onPad = service && current.table.onStand;
            bool broken = state.Installed == GearKind.Worn;
            housing.sharedMesh = broken ? originalHousing : cleanHousing;
            fresh.SetLocalPositionAndRotation(worn.localPosition,worn.localRotation);
            if (service && supportAngle == 0)
            {
                nodes["Pinion"].localRotation = Quaternion.Euler(0,0,-2*angle);
                worn.localRotation = fresh.localRotation = Quaternion.Euler(0,0,angle);
            }

            sealedWheel.gameObject.SetActive(state.Replacement);
            if (state.Replacement)
                sealedWheel.SetLocalPositionAndRotation(rest["Gear"], Quaternion.Euler(0,0,angle));

            void Place(Transform gear, GearKind kind, Vector3 place)
            {
                float t = Travel(kind);
                bool loose = kind == GearKind.New
                    ? suppliedGear && (!state.NewGearInOriginal || part == Part.Gear && movingGear == kind)
                    : !state.Slip && (state.NewGearInOriginal || onPad && !state.Replacement);
                gear.gameObject.SetActive(t < 1 || loose);
                if (t <= 0 || !gear.gameObject.activeSelf) return;
                // The bearing and the shaft come out with the wheel as a single unit.
                var seat = drive.TransformPoint(rest["Gear"]);
                var pad = bench.TransformPoint(place);
                float u = Step(t,.24f,.90f);
                gear.position = Vector3.Lerp(seat,pad,u) + Vector3.up *
                    (.105f * Step(t,0,.24f) * (1-Step(t,.9f,1)) + .055f*Mathf.Sin(Mathf.PI*u));
                gear.rotation = Quaternion.Slerp(gear.rotation,bench.rotation*FaceUp,u);
            }
            Place(worn,GearKind.Worn,new Vector3(-.47f,1.124f,-.316f));
            Place(fresh,GearKind.New,SpareGearPlace);
            foreach (var spot in current.table.loose)
            {
                if (spot.part == part && (part != Part.Gear || movingGear == spot.wheel)) continue;
                var loose = spot.part == Part.Gear ? Wheel(spot.wheel) : Node(spot.part.ToString());
                loose.SetPositionAndRotation(bench.TransformPoint(spot.point),
                    bench.rotation * spot.rotation);
            }
            PoseScrewHeads();
        }
    }
}
