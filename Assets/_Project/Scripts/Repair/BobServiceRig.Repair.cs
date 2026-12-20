using System.Collections.Generic;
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
        IReadOnlyDictionary<Part,float> pausedBolts;
        float progress;
        Mesh replacement, cleanHousing, originalHousing;
        MeshFilter housing;
        Transform fresh, stock, seal, spareSeal;

        Transform bench;

        public Transform Wheel(GearKind kind) => kind == GearKind.New ? fresh : nodes["Gear"];

        public void Prepare(Transform workbench)
        {
            if (bench == workbench) return;
            bench = workbench;
            housing = Node("Drive").GetComponent<MeshFilter>();
            originalHousing = housing.sharedMesh;
            cleanHousing = BobGearMesh.WithoutChip(originalHousing);
            // Detached stock is a sealed assembly. It never owns a second repair state.
            stock = Object.Instantiate(Node("Drive"),Root,false);
            stock.name = "ПР-2 · запас";
            stock.gameObject.SetActive(false);
            seal = Primitive("Пломба",PrimitiveType.Cube,Surface("Seal",new Color(.1f,.73f,.66f)));
            seal.localScale = new Vector3(.084f,.023f,.003f);
            seal.SetParent(Node("DriveLid"),false);
            seal.localPosition = new Vector3(.104f,.099f,-.012f);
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
        }

        internal static readonly Vector3 StockPlace = new(-1.388f,1.164f,-.625f);
        static readonly Vector3 PadPlace = new(-.873f,1.21f,-.235f);

        internal void Stock(bool available, bool replacement)
        {
            stock.gameObject.SetActive(available);
            seal.gameObject.SetActive(replacement);
            spareSeal.gameObject.SetActive(!replacement);
            if (available) stock.SetPositionAndRotation(bench.TransformPoint(StockPlace),bench.rotation*FaceUp);
        }

        internal void Exchange(float t)
        {
            var from = bench.TransformPoint(PadPlace);
            var to = bench.TransformPoint(StockPlace);
            float h = Mathf.Sin(Mathf.PI*t);
            Node("Drive").position = Vector3.Lerp(from,to,t) + (Vector3.up*.21f-bench.right*.29f)*h;
            stock.position = Vector3.Lerp(to,from,t) + (Vector3.up*.17f+bench.right*.29f)*h;
        }

        float Progress(Part part, float demo)
        {
            if (state == null) return demo;
            if (moving == part) return progress;
            if (pausedBolts != null && pausedBolts.TryGetValue(part, out float travel)) return travel;
            return state.Off(part) ? 1 : 0;
        }

        public void Pose(BobBenchState current, bool service, Load load, float lift, Part part,
                         float fractionOff, GearKind movingGear, float angle,
                         IReadOnlyDictionary<Part,float> paused = null)
        {
            pausedBolts = paused;
            state = current;
            moving = part;
            progress = fractionOff;
            var at = service ? BenchLocal : new Vector3(2.95f,0,1.25f);
            Apply(bench.TransformPoint(at),bench.rotation * Quaternion.Euler(service ? 60 : 0,0,0),
                  service,false,lift,(int)load,state.Fails(load),0,0,0);

            var worn = nodes["Gear"];
            var drive = nodes["Drive"];
            bool onPad = service && Progress(Part.Drive,0) == 1;
            bool broken = state.Installed == GearKind.Worn;
            housing.sharedMesh = broken ? originalHousing : cleanHousing;
            fresh.SetLocalPositionAndRotation(worn.localPosition,worn.localRotation);
            if (service)
            {
                nodes["Pinion"].localRotation = Quaternion.Euler(0,0,-2*angle);
                worn.localRotation = fresh.localRotation = Quaternion.Euler(0,0,angle);
            }

            void Place(Transform gear, GearKind kind, float z)
            {
                bool inTransit = part == Part.Gear && movingGear == kind;
                float t = inTransit ? fractionOff : (state.Installed == kind ? 0 : 1);
                gear.gameObject.SetActive(t < 1 || (onPad && !state.Replacement && (kind != GearKind.Worn || !state.Slip)));
                if (t <= 0 || !onPad) return;
                // The bearing and the shaft come out with the wheel as a single unit.
                var seat = drive.TransformPoint(rest["Gear"]);
                var pad = bench.TransformPoint(-.47f,1.124f,z);
                float u = Step(t,.24f,.90f);
                gear.position = Vector3.Lerp(seat,pad,u) + Vector3.up *
                    (.105f * Step(t,0,.24f) * (1-Step(t,.9f,1)) + .055f*Mathf.Sin(Mathf.PI*u));
                gear.rotation = Quaternion.Slerp(gear.rotation,bench.rotation*FaceUp,u);
            }
            Place(worn,GearKind.Worn,-.316f);
            Place(fresh,GearKind.New,-.118f);
        }
    }
}
