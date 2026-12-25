using System.Collections.Generic;
using UnityEngine;
using static BORis.MiraMesh.Finish;

namespace BORis
{
    public partial class BobServiceRig
    {
        // All poses are in metres. Only the mesh builder below uses millimetres.
        // Keep the axle behind the screw-tray lip (Z -400 mm) while the shoes
        // straddle the 500 mm wide tray throughout the entire sweep.
        static readonly Vector3 Hinge = new(0,1.19f,-.375f);
        static readonly Vector3 LeverPivot = new(.49f,1.135f,-.38f);
        static readonly Vector3 RamFoot = new(0,1.158f,.729f);
        readonly List<Mesh> supportMeshes = new();
        Transform platform, cylinder, sleeve, piston, tea;
        float supportAngle;
        bool carryingTray, cupLoaded, mealLoaded;

        public Transform Lever { get; private set; }
        public Pose TraySeat { get; private set; }
        public Pose TrayHome => new(origin+table*new Vector3(.865f,1.163f,.08f),table);
        public Pose CupHome => new(origin+table*new Vector3(1.40f,1.17f,-.202f),table);
        public Pose MealHome => new(origin+table*new Vector3(1.40f,1.17f,.114f),table);
        public Pose CupSeat => new(nodes["Tray"].TransformPoint(.105f,.011f,.078f),nodes["Tray"].rotation);
        public Pose MealSeat => new(nodes["Tray"].TransformPoint(-.058f,.011f,-.031f),nodes["Tray"].rotation);

        internal void Support(float angle01, bool trayInHand, bool cupOnTray, bool mealOnTray)
        {
            supportAngle = Mathf.Clamp01(angle01);
            carryingTray = trayInHand;
            cupLoaded = cupOnTray;
            mealLoaded = mealOnTray;
        }

        void PoseSupport(float lift, int load, bool fault)
        {
            // Keep the hinge axis fixed. The discs and drive stand belong to the
            // bench, while the padded backrest and wheel shoes rotate with Bob.
            float rise = 48*supportAngle;
            var swing = Quaternion.Euler(-rise,0,0);
            Root.SetPositionAndRotation(origin+table*(Hinge+swing*(BenchLocal-Hinge)),table*Quaternion.Euler(60-rise,0,0));
            platform.SetPositionAndRotation(origin,table);
            var leverRotation = Quaternion.Euler(Mathf.Lerp(26,-26,Step(supportAngle,0,.57f)),0,0);
            Lever.SetLocalPositionAndRotation(LeverPivot+leverRotation*Vector3.up*.20f,leverRotation);

            var pin = Root.TransformPoint(0,.71f,.255f);
            var foot = platform.TransformPoint(RamFoot);
            var axis = Quaternion.FromToRotation(Vector3.up,pin-foot);
            cylinder.SetPositionAndRotation(foot,axis);
            sleeve.SetPositionAndRotation((foot+pin)*.5f,axis);
            piston.SetPositionAndRotation(pin,axis);

            if (supportAngle > 0)
            {
                float ready = Step(supportAngle,.05f,1);
                nodes["Neck"].localPosition += Vector3.up*(.123f*ready);
                Serve(lift,load,fault,ready,60-rise);
            }

            var tray = nodes["Tray"];
            TraySeat = new Pose(nodes["HandR"].position+table*Vector3.up*.031f,table);
            var placement = carryingTray ? TraySeat : TrayHome;
            tray.SetPositionAndRotation(placement.position,placement.rotation);
            void SetDish(Transform dish, bool loaded, Pose pose)
            {
                var parent = loaded ? tray : platform;
                if (dish.parent != parent) dish.SetParent(parent,false);
                dish.SetPositionAndRotation(pose.position,pose.rotation);
            }
            SetDish(nodes["Cup"],cupLoaded,cupLoaded ? CupSeat : CupHome);
            SetDish(nodes["Meal"],mealLoaded,mealLoaded ? MealSeat : MealHome);

            // A damped ripple after the sudden dip. The surface settles at both
            // ends of the motion and cannot tip the entire cup or the tray.
            float phase = Mathf.Clamp01((lift-.53f)/.47f);
            float shake = fault ? 4*Mathf.Sin(phase*23)*(1-phase)*(1-phase) :
                .92f*Mathf.Sin(3*Mathf.PI*lift)*Mathf.Sin(Mathf.PI*lift);
            if (tea) tea.localRotation = Quaternion.Euler(0,0,cupLoaded ? shake : 0);
        }

        void BuildSupport()
        {
            var paints = new Material[(int)Brass+1];
            paints[(int)Case] = Surface("Support",new Color(.14f,.23f,.212f));
            paints[(int)Felt] = Surface("Shelf pad",new Color(.19f,.31f,.28f));
            paints[(int)Rubber] = Surface("Bob_Rubber",new Color(.14f,.12f,.12f));
            paints[(int)Brass] = Surface("Bob_Brass",new Color(.82f,.59f,.28f));
            paints[(int)Copper] = Surface("Handle",new Color(1,.55f,.12f));
            paints[(int)Steel] = Surface("Bob_Steel",new Color(.74f,.73f,.65f));
            paints[(int)Ink] = Surface("Bob_Tea",new Color(.34f,.16f,.09f));

            Transform Build(MiraMesh geometry, Transform parent, string label)
            {
                supportMeshes.Add(geometry.Build(parent,label,paints));
                return parent.GetChild(parent.childCount-1);
            }

            // The fixed sockets, two hinge blocks, lever gate and service shelf.
            var bed = new MiraMesh();
            bed.Box(Case,-873,-235,460,401,1101,1149,7);
            foreach (int sign in new[] {-1,1})
            {
                bed.Box(Case,865+98*sign,80,50,130,1101,1165,6);
                bed.Box(Case,349*sign,-375,96,168,1101,1124,6);
                bed.Box(Brass,349*sign,-375,51,84,1122,1212,9);
                bed.Box(Case,sign*48,729,33,88,1101,1184,9);
                bed.Turn(Steel,349*sign,-433,10,(9,1124),(9,1127),(0,1128));
            }
            bed.Box(Case,490,-380,116,216,1101,1139,8);
            bed.Box(Brass,490,-380,85,183,1139,1146,4);
            bed.Box(Rubber,490,-380,38,127,1146,1147);
            bed.Box(Case,1400,-28,442,684,1101,1168,9);
            bed.Box(Felt,1400,-28,414,654,1168,1170);
            foreach (int sign in new[] {-1,1})
                bed.Box(Brass,1400+sign*212,-28,11,664,1165,1185,3);
            bed.Box(Brass,1400,-351,167,28,1140,1171,6);
            bed.Turn(Rubber,1400,114,40,(84,1170),(84,1172),(80,1172),(80,1170));
            bed.Turn(Rubber,1400,-202,32,(51,1170),(51,1172),(47,1172),(47,1170));
            platform = Build(bed,Root,"Опора · основание и полка");
            fixtures.Add(platform);

            var handle = new MiraMesh();
            handle.Turn(Steel,0,0,20,(12,-200),(12,-45));
            handle.Turn(Brass,0,0,24,(16,-60),(19,-56),(19,-37),(13,-32));
            handle.Turn(Copper,0,0,32,(0,-47),(19,-43),(34,-33),(44,-17),(47,0),
                (44,17),(34,33),(19,43),(0,47));
            Lever = Build(handle,platform,"Рычаг опоры");

            var axle = new MiraMesh();
            axle.Turn(Brass,0,0,24,(0,-386),(22,-386),(26,-381),(26,-325),(20,-322),
                (20,322),(26,325),(26,381),(22,386),(0,386));
            Build(axle,platform,"Латунный шарнир").SetLocalPositionAndRotation(Hinge,Quaternion.Euler(0,0,-90));

            // Board coordinates run from the wheel axle to the collar along +Z.
            var board = new MiraMesh();
            var braces = new MiraMesh();
            var pads = new MiraMesh();
            board.Box(Case,0,604,602,908,-240,-205,12);
            board.Box(Case,0,710,109,96,-272,-239);
            foreach (int side in new[] {-1,1})
            {
                pads.Box(Rubber,side*56,295,60,82,1395,1469.5f);
                board.Box(Rubber,side*101,239,122,161,-205,-197,3);
                braces.Box(Brass,side*282,0,53,43,0,210,6);
                board.Box(Case,side*285,-15,64,30,-127,88,6);
                board.Box(Rubber,side*285,-3,60,6,-87,80,2);
                board.Turn(Brass,side*258,1016,12,(14,-205),(14,-200),(11,-198),(0,-198));
            }
            var plate = Build(board,Root,"Ложемент · спинка и башмаки колёс");
            plate.localRotation = Quaternion.Euler(-90,0,0);
            fixtures.Add(plate);
            // Keep the original back contact points from the fitted cradle.
            var cushions = Build(pads,Root,"Ложемент · накладки");
            var resting = Quaternion.Euler(-60,0,0);
            cushions.SetLocalPositionAndRotation(-(resting*BenchLocal),resting);
            fixtures.Add(cushions);
            // Sloped stays clear both the tyres and the mat at full recline.
            var stays = Build(braces,Root,"Щёки шарнира");
            stays.SetLocalPositionAndRotation(new Vector3(0,-.017f,.098f),Quaternion.Euler(33.5f,0,0));
            fixtures.Add(stays);

            var ram = new MiraMesh();
            ram.Turn(Case,0,0,24,(0,0),(33,0),(38,12),(38,387),(36,392),(0,392));
            ram.Turn(Brass,0,0,24,(37,362),(41,366),(41,387),(37,391));
            cylinder = Build(ram,platform,"Цилиндр");
            ram = new MiraMesh();
            ram.Turn(Steel,0,0,24,(27,-189),(27,184),(0,184));
            ram.Turn(Brass,0,0,24,(26,155),(31,157),(31,184),(27,188));
            sleeve = Build(ram,platform,"Гильза");
            ram = new MiraMesh();
            ram.Turn(Steel,0,0,24,(18,-390),(18,0));
            piston = Build(ram,platform,"Шток");
            BuildDishes(paints);
        }

        void BuildDishes(Material[] paints)
        {
            // Fit both place settings inside the 398 mm clear diameter.
            var meal = nodes["Meal"];
            meal.localScale = Vector3.one*.74f;
            var lid = new MiraMesh();
            lid.Turn(Steel,0,0,48,(143,37),(148,42),(145,63),(135,88),(117,109),(92,126),
                (59,139),(22,144),(0,144));
            lid.Turn(Brass,0,0,48,(145,40),(149,42),(149,47),(145,49));
            lid.Turn(Brass,0,0,24,(16,141),(19,147),(10,153),(10,164),(22,170),(24,179),(20,187),(0,190));
            supportMeshes.Add(lid.Build(meal,"Клош",paints));

            // The FBX originally bakes a solid disc of tea into the porcelain.
            // Separate just that submesh on our private instance for the ripple.
            var cup = nodes["Cup"];
            cup.localScale = Vector3.one*.80f;
            var materials = cup.GetComponent<MeshRenderer>().sharedMaterials;
            int slot = System.Array.FindIndex(materials,m => m == paints[(int)Ink]);
            if (slot < 0) return;
            var filter = cup.GetComponent<MeshFilter>();
            var porcelain = Object.Instantiate(filter.sharedMesh);
            porcelain.SetTriangles(System.Array.Empty<int>(),slot);
            filter.sharedMesh = porcelain;
            supportMeshes.Add(porcelain);
            var liquid = new MiraMesh();
            liquid.Turn(Ink,0,0,48,(71,-4),(71,0),(0,0));
            supportMeshes.Add(liquid.Build(cup,"Чай",paints));
            tea = cup.Find("Чай");
            tea.localPosition = Vector3.up*.085f;
        }
    }
}
