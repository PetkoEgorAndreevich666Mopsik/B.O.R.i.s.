using UnityEngine;

namespace BORis
{
    internal sealed partial class C07Workshop
    {
        // The serialized scene names are still used by saves, the weather pass and
        // the introductory sequence. Fit the new leaves to the same rough opening.
        void InstallGlazing(CoastalWeather coast)
        {
            var frame = coast.transform.Find("Workshop/Panorama");
            var door = frame.Find("Sliding balcony door");
            foreach (Transform item in frame)
            {
                float x = item.localPosition.x;
                switch (item.name)
                {
                    case "Mullion":
                        if (Mathf.Abs(x - 1.39f) < .01f) item.gameObject.SetActive(false);
                        else
                        {
                            item.GetComponent<MeshRenderer>().enabled = false;
                            WindowPost(x);
                        }
                        break;
                    case "Pane":
                    case "Sill":
                        if (Mathf.Abs(x - 2.12f) < .01f) item.gameObject.SetActive(false);
                        else
                        {
                            bool centre = Mathf.Abs(x - .12f) < .01f;
                            float width = centre ? 4f : (x < 0 ? 2.51f : .61f);
                            FixedLight(item, centre ? .85f : x, width);
                        }
                        break;
                    case "Weather seal":
                    case "Curtain valance":
                    case "Sliding track":
                        item.gameObject.SetActive(false);
                        break;
                    case "Reveal": case "Curtain pocket": case "Lintel":
                        item.GetComponent<MeshRenderer>().sharedMaterial = graphite;
                        break;
                }
            }
            Fillet(graphite, new(1.1f,3.776f,3), new(9.54f,.051f,.143f),.005f);
            Box(shadow, new(1.1f,3.745f,3), new(9.5f,.014f,.046f));
            // The sill is flush through the walkable opening. The exterior
            // tread and drip edge remain part of CoastArchitecture.
            Box(iron,new(4.05f,.003f,2.94f),new(2.33f,.006f,.12f));
            for (int i = 0; i < 3; i++)
                Box(steel,new(4.05f,.006f,2.903f+.022f*i),new(2.31f,.002f,.005f));
            Flush(Node("Панорама • неподвижная рама",Vector3.zero));
            BalconyLeaf(door);
            CurtainRail();
            CurtainSwitch();
        }

        void WindowPost(float x)
        {
            Fillet(graphite,new(x,1.875f,3),new(.065f,3.75f,.09f),.005f);
            for (int side = -1; side <= 1; side += 2)
            {
                Fillet(iron,new(x,1.88f,3+.046f*side),new(.044f,3.74f,.009f),.002f);
                foreach (float y in new[]{.154f,1.875f,3.578f})
                {
                    Vector3 screw = new(x,y,3+.05f*side);
                    Tube(steel,screw,screw+Vector3.forward*(side*.003f),.006f,12);
                    Box(shadow,screw+Vector3.forward*(side*.003f),new(.006f,.0014f,.001f),Quaternion.Euler(0,0,y*63));
                }
            }
        }

        void FixedLight(Transform piece, float x, float width)
        {
            if (piece.name == "Pane")
            {
                piece.localPosition = new(x,1.914f,3);
                piece.localScale = new(width-.053f,3.684f,.016f);
                return;
            }
            piece.localPosition = new(x,.041f,3);
            piece.localScale = new(width-.065f,.082f,.17f);
            piece.GetComponent<MeshRenderer>().enabled = false;
            Fillet(graphite,piece.localPosition,piece.localScale,.004f);
            for (int sign = -1; sign <= 1; sign += 2)
            {
                float edge = x+sign*(width*.5f-.038f);
                Fillet(shadow,new(edge,1.91f,3),new(.013f,3.66f,.044f),.003f);
                Box(iron,new(edge,1.91f,2.978f),new(.012f,3.66f,.007f));
                Fillet(iron,new(x,.084f,3+.049f*sign),new(width-.066f,.01f,.062f),.003f);
            }
            Fillet(shadow,new(x,.088f,3),new(width-.068f,.018f,.043f),.004f);
            int count = Mathf.CeilToInt(width/.48f);
            for (int i = 0; i < count; i++)
            {
                var p = new Vector3(x+width*((i+.5f)/count-.5f),.043f,2.915f);
                Tube(iron,p,p+Vector3.back*.003f,.009f,12);
                Tube(steel,p+Vector3.back*.003f,p+Vector3.back*.006f,.005f,6);
            }
        }

        void BalconyLeaf(Transform leaf)
        {
            Vector3 centre = new(-1.164f,1.871f,-.046f);
            leaf.GetComponent<WorkshopDoor>().FitBalconyLeaf(new(5.214f,0,3.046f),centre,new(2.316f,3.706f,.08f));
            foreach (Transform piece in leaf)
            {
                switch (piece.name)
                {
                    case "Sliding pane":
                        piece.localPosition = centre;
                        piece.localScale = new(2.137f,3.548f,.012f);
                        break;
                    case "Grab":
                        piece.name = "Retired pull";
                        piece.gameObject.SetActive(false);
                        break;
                    case "Stile": case "Rail": case "Handle foot":
                        piece.gameObject.SetActive(false);
                        break;
                }
            }

            for (int sign = -1; sign <= 1; sign += 2)
            {
                Vector3 upright = centre+Vector3.right*(sign*1.11f);
                Fillet(graphite,upright,new(.096f,3.706f,.08f),.006f);
                Fillet(shadow,centre+Vector3.right*(sign*1.055f),new(.018f,3.546f,.044f),.003f);
                Fillet(graphite,centre+Vector3.up*(sign*1.81f),new(2.124f,.086f,.08f),.005f);
                Fillet(shadow,centre+Vector3.up*(sign*1.76f),new(2.105f,.018f,.044f),.003f);
                Box(shadow,centre+Vector3.up*(sign*1.858f),new(2.303f,.014f,.025f));
                Box(shadow,centre+Vector3.right*(sign*1.161f),new(.008f,3.704f,.031f));
                for (int face = -1; face <= 1; face += 2)
                {
                    var inset = upright+new Vector3(.032f*sign,0,.04f*face);
                    Box(iron,inset,new(.006f,3.675f,.003f));
                    Box(iron,centre+new Vector3(0,sign*1.79f,.04f*face),new(2.122f,.01f,.003f));
                }
            }
            foreach (float y in new[]{.33f,1.87f,3.41f})
            {
                Vector3 h = Vector3.up*y;
                Fillet(iron,h+new Vector3(-.042f,0,-.004f),new(.084f,.091f,.017f),.004f);
                Tube(iron,h-Vector3.up*.045f,h+Vector3.up*.045f,.021f,20);
                for (int s = -1; s <= 1; s+=2)
                {
                    Vector3 axis = Vector3.up*s;
                    Tube(steel,h+axis*.045f,h+axis*.051f,.022f,20);
                    Tube(graphite,h+axis*.051f,h+axis*.102f,.022f,20);
                    Tube(iron,h+axis*.102f,h+axis*.107f,.022f,20,.018f);
                }
            }
            Flush(leaf);
            foreach (float y in new[]{.33f,1.87f,3.41f})
                for(int sign = -1; sign <= 1; sign += 2)
                    Fillet(iron,new(5.244f,y+sign*.076f,3.052f),new(.065f,.049f,.016f),.003f);
            Flush(Node("Петли • ответные пластины",Vector3.zero));

            var grip = Paint("Grab",0xe6a132,.33f,.49f);
            grip.SetTexture("_BaseMap",Resources.Load<Texture2D>("C07Console/Enamel"));
            BalconyPull(leaf,grip,-1);
            BalconyPull(leaf,grip,1);
        }

        void BalconyPull(Transform leaf, Material paint, int face)
        {
            // Sweep a continuous return bend so a sleeve cannot catch on an end.
            var axis = Vector3.forward * face;
            const float radius = .021f;
            Tube(paint,Vector3.down*.247f,Vector3.up*.247f,radius,24,radius,false);
            for (int s = -1; s <= 1; s+=2)
            {
                Vector3 up = Vector3.up*s;
                Vector3 Bend(int k,int j)
                {
                    float a = k*Mathf.PI/20, b = j*Mathf.PI/12;
                    var radial = up*Mathf.Sin(a)+axis*Mathf.Cos(a);
                    return up*.247f-axis*.05f+radial*(.05f+radius*Mathf.Cos(b))
                        + Vector3.right*(s*face*radius*Mathf.Sin(b));
                }
                var surface = Part(paint);
                for (int k = 0; k < 10; k++)
                for (int j = 0; j < 24; j++)
                    surface.Quad(Bend(k,j),Bend(k,j+1),Bend(k+1,j+1),Bend(k+1,j));
                var p = up*.297f;
                Tube(paint,p-axis*.049f,p-axis*.087f,radius,24);
                Tube(paint,p-axis*.079f,p-axis*.095f,.025f,24,.032f);
                Fillet(paint,p-axis*.096f,new(.069f,.116f,.013f),.005f);
            }
            Flush(leaf);
            var grab = leaf.GetChild(leaf.childCount-1);
            grab.localPosition = new(-2.21f,1.29f,-.046f+.141f*face);
            var collider = grab.gameObject.AddComponent<BoxCollider>();
            collider.center = -axis*.04f;
            collider.size = new(.073f,.665f,.13f);
            foreach (int sign in new[]{-1,1})
            {
                Vector3 p = grab.localPosition + Vector3.up*(sign*.297f);
                Tube(steel,p-axis*.083f,p-axis*.075f,.027f,24);
                for(int end = -1; end <= 1; end += 2)
                {
                    var head = p+Vector3.up*(end*.045f)-axis*.09f;
                    Tube(iron,head,head+axis*.004f,.005f,6);
                }
            }
            Flush(leaf);
        }

        void CurtainRail()
        {
            var track = session.Opening.transform.Find("Curtain track");
            track.Find("Anodized track").GetComponent<Renderer>().enabled = false;
            // The inner and outer lips screen the carriers from both sides.
            var trim = ceiling.transform.Find("Crown_stone");
            var soffit = trim ? trim.GetComponent<Renderer>().sharedMaterial : room.Find("East wall").GetComponent<Renderer>().sharedMaterial;
            Fillet(graphite,new(1.35f,3.944f,2.496f),new(10.68f,.106f,.363f),.006f);
            Fillet(soffit,new(.7f,3.834f,2.348f),new(11.998f,.324f,.078f),.01f);
            Fillet(graphite,new(1.35f,3.82f,2.635f),new(10.68f,.161f,.071f),.007f);
            Fillet(shadow,new(1.35f,3.879f,2.49f),new(10.67f,.051f,.16f),.004f);
            Box(iron,new(1.35f,3.673f,2.377f),new(10.65f,.006f,.012f));
            Flush(Node("Шторы • утопленный карниз",Vector3.zero));

            var fabric = Paint("Шторы • графитовая саржа",0xffffff,0,.19f);
            fabric.SetFloat("_Cull",0);
            fabric.SetTexture("_BaseMap",CurtainWeave());
            // Heating owns these per-instance meshes and animates the free hems.
            foreach (string name in new[]{"North pleated curtain","South pleated curtain"})
            {
                var sheet = track.Find(name);
                var mesh = sheet.GetComponent<MeshFilter>().mesh;
                mesh.Clear();
                bool east = name.StartsWith("North");
                Pleats(mesh,19,3.01f,east);
                sheet.GetComponent<MeshRenderer>().sharedMaterial = fabric;
            }
            // The last, fixed folds wrap the east reveal up to the wall switch.
            var tail = Node("Шторы • возврат к кнопке", new(6.26f,.126f,2.49f));
            tail.rotation = Quaternion.Euler(0,90,0);
            tail.localScale = new(1,1.45f,1);
            var returnMesh = new Mesh {name="Шторы • восточный откос"};
            Pleats(returnMesh,4,.81f,false);
            owned.Add(returnMesh);
            tail.gameObject.AddComponent<MeshFilter>().sharedMesh = returnMesh;
            tail.gameObject.AddComponent<MeshRenderer>().sharedMaterial = fabric;
        }

        Texture2D CurtainWeave()
        {
            const int w = 1024, h = 192;
            var map = new Texture2D(w,h,TextureFormat.RGBA32,true) {name="Шторы • нить и кромка",anisoLevel=4};
            var pixels = new Color32[w*h];
            uint seed = 637;
            for (int y=0; y<h; y++)
            for (int x=0; x<w; x++)
            {
                seed = unchecked(seed*1664525+1013904223);
                int thread = ((x+y*2)%5 < 2 ? 6 : -4) + (int)(seed>>28)-8;
                int shade = 62+thread+(x < 14 || x>w-15 ? -9 : 0);
                bool stitch = (x is 4 or 5) || (x is 10 or 11) && y%6<4;
                pixels[y*w+x] = stitch ? new Color32((byte)(193+thread),142,75,255)
                    : new Color32((byte)shade,(byte)(shade+3),(byte)(shade+6),255);
            }
            map.SetPixels32(pixels);
            map.Apply(true,true);
            owned.Add(map);
            return map;
        }

        static void Pleats(Mesh mesh, int folds, float width, bool east)
        {
            const int rows = 14;
            int columns = folds*12;
            var vertices = new Vector3[(columns+1)*(rows+1)];
            var uv = new Vector2[vertices.Length];
            var indices = new int[columns*rows*6];
            int k=0;
            for (int row=0; row<=rows; row++)
            for (int col=0; col<=columns; col++)
            {
                int index=row*(columns+1)+col;
                float u=(float)col/columns, v=(float)row/rows, drop=1-v;
                float phase=u*folds*2*Mathf.PI;
                float angle=phase+.29f*Mathf.Sin(phase*.31f+v*2.2f)+.13f*drop*Mathf.Sin(phase*.55f);
                float fold=.051f*Mathf.Cos(angle)+.009f*Mathf.Sin(2*angle);
                float height=2.59f*v-.019f+.008f*drop*drop*Mathf.Cos(phase*.53f);
                vertices[index]=new(fold + (east ? .009f : -.009f),height,(u-.5f)*width);
                uv[index]=new(east ? u : 1-u,v*6);
                if (row==rows || col==columns) continue;
                int upper=index+columns+1;
                indices[k++]=index; indices[k++]=upper; indices[k++]=upper+1;
                indices[k++]=index; indices[k++]=upper+1; indices[k++]=index+1;
            }
            mesh.vertices=vertices;
            mesh.uv=uv;
            mesh.triangles=indices;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
        }

        void CurtainSwitch()
        {
            var housing = session.Opening.transform.Find("Opening controls/Curtain pull housing");
            housing.position = new(6.67f,1.24f,2.21f);
            room.Find("Switch legend curtain").gameObject.SetActive(false);
            foreach (var old in housing.GetComponentsInChildren<Renderer>(true)) old.enabled = false;
            var rocker = housing.Find("Rocker");
            rocker.localScale = Vector3.one;
            rocker.localPosition = Vector3.forward*.05f;
            Fillet(shadow,new(0,0,-.022f),new(.155f,.209f,.017f),.007f);
            Fillet(graphite,new(0,0,.003f),new(.146f,.199f,.052f),.014f);
            Fillet(iron,new(0,0,.029f),new(.113f,.14f,.013f),.006f);
            Fillet(shadow,new(0,0,.035f),new(.099f,.126f,.01f),.004f);
            foreach (int x in new[]{-1,1})
            foreach (int y in new[]{-1,1})
            {
                Vector3 p = new(.052f*x,.078f*y,.029f);
                Tube(steel,p,p+Vector3.forward*.003f,.006f,16,.005f);
                Box(shadow,p+Vector3.forward*.003f,new(.006f,.0013f,.0007f),Quaternion.Euler(0,0,32*x+17*y));
            }
            Flush(housing);
            Fillet(enamel,Vector3.zero,new(.084f,.111f,.031f),.009f);
            for(int sign=-1;sign<=1;sign+=2)
            for(int tip=-1;tip<=1;tip+=2)
                Box(shadow,new(.018f*sign,.005f*tip,.0156f),new(.003f,.017f,.0005f),
                    Quaternion.Euler(0,0,sign*tip*42));
            Flush(rocker);
        }
    }
}
