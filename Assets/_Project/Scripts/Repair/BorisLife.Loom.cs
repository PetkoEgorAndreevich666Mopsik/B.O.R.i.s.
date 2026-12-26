#if UNITY_EDITOR
using UnityEngine;

namespace BORis
{
    public sealed partial class BorisLife
    {
        LoomRun isolatorRun, controllerRun, fanRun, pelvicRun, encoderRun;

        // A strand keeps its neighbours round a bend. Crimps capture both
        // ends of each jacket at the same contacts that carry the signal.
        const int Samples = 8;

        LoomRun Bundle(string name,float radius,Material[] jackets,int[] ties,
            Transform source,Transform receiver,params Vector3[] guides)
        {
            var root = Child(inspection,name,default);
            var route = new Vector3[guides.Length+2];
            guides.CopyTo(route,1);
            route[0] = root.InverseTransformPoint(source.position);
            route[route.Length-1] = root.InverseTransformPoint(receiver.position);
            int n = Samples*(route.Length-1)+1;
            var spine = new Vector3[n];
            var normal = new Vector3[n];
            var axis = new Vector3[n];
            for (int k=0;k<n-1;k++)
            {
                int i = k/Samples;
                float u = (k%Samples)/(float)Samples;
                Vector3 a = route[i], b = route[i+1];
                var start = (b-route[Mathf.Max(0,i-1)])*.46f;
                var end = (route[Mathf.Min(i+2,route.Length-1)]-a)*.46f;
                spine[k] = Vector3.Lerp(a,b,u*u*(3-2*u)) + u*(1-u)*((1-u)*start-u*end);
            }
            spine[n-1] = route[route.Length-1];
            for (int k=0;k<n;k++)
            {
                axis[k] = (spine[Mathf.Min(k+1,n-1)]-spine[Mathf.Max(0,k-1)]).normalized;
                normal[k] = k==0 ? Vector3.Cross(axis[k],Mathf.Abs(axis[k].z)>.98f ? Vector3.up : Vector3.forward).normalized :
                    Quaternion.FromToRotation(axis[k-1],axis[k])*normal[k-1];
            }
            var strand = new Vector3[n];
            for (int j=0;j<jackets.Length;j++)
            {
                for (int k=0;k<n;k++)
                {
                    float u = k/(n-1f);
                    float angle = 360f*j/jackets.Length + 148*u + 17*Mathf.Sin(u*9);
                    float spread = jackets.Length==1 ? 0 : 1.85f+.41f*Mathf.Sin(u*13+j);
                    spread = Mathf.Lerp(1.45f,spread,Mathf.Clamp01(Mathf.Min(k,n-1-k)/6f));
                    foreach (int tie in ties)
                        spread = Mathf.Lerp(1.4f,spread,Mathf.Clamp01(Mathf.Abs(k-tie*Samples)/6f));
                    strand[k] = spine[k]+(Quaternion.AngleAxis(angle,axis[k])*normal[k])*(radius*spread);
                }
                Piece(root,"Insulated core",default,Vector3.one,jackets[j],Tube(strand,normal[0],radius));
            }
            void Ring(int k,string label,float offset,float width,float diameter,Material finish)
            {
                Piece(root,label,spine[k]+axis[k]*offset,
                    new(diameter,width/drum.bounds.size.y,diameter),finish,drum)
                    .localRotation = Quaternion.FromToRotation(Vector3.up,axis[k]);
            }
            Ring(0,"Start ferrule",0,.024f,radius*5.8f,brass);
            Ring(n-1,"End ferrule",0,.024f,radius*5.8f,brass);
            foreach (int tie in ties)
            {
                Ring(tie*Samples,"Binding",0,.024f,radius*5.8f,rubber);
                Ring(tie*Samples,"Crimp",.003f,.007f,radius*6.1f,steel);
            }
            return new LoomRun(root,spine);
        }

        Mesh Tube(Vector3[] path,Vector3 across,float radius)
        {
            const int sides = 8;
            var vertices = new Vector3[path.Length*sides];
            var normals = new Vector3[vertices.Length];
            var indices = new int[6*sides*(path.Length-1)];
            int index = 0;
            for (int i=0;i<path.Length;i++)
            {
                var tangent = (path[Mathf.Min(i+1,path.Length-1)]-path[Mathf.Max(i-1,0)]).normalized;
                across = Vector3.ProjectOnPlane(across,tangent).normalized;
                var up = Vector3.Cross(tangent,across);
                for (int j=0;j<sides;j++)
                {
                    float angle = j*2*Mathf.PI/sides;
                    int a = i*sides+j, b = i*sides+(j+1)%sides;
                    normals[a] = across*Mathf.Cos(angle)+up*Mathf.Sin(angle);
                    vertices[a] = path[i]+normals[a]*radius;
                    if (i==path.Length-1) continue;
                    indices[index++] = a; indices[index++] = b; indices[index++] = a+sides;
                    indices[index++] = b; indices[index++] = b+sides; indices[index++] = a+sides;
                }
            }
            var mesh = new Mesh {name="Cable jacket",vertices=vertices,normals=normals,triangles=indices};
            mesh.RecalculateBounds();
            owned.Add(mesh);
            return mesh;
        }

        void DressLooms()
        {
            var oxide = Paint("B94729",.08f,.4f);
            var linen = Paint("D7BB87",.04f,.3f);
            var blue = Paint("32678A",.1f,.4f);
            var slate = Paint("435864",.18f,.24f);
            var plum = Paint("78354B",.09f,.45f);
            var drives = new[] {oxide,rubber,linen,plum};

            Transform TapAt(Transform node,string name,Vector3 offset) =>
                Piece(inspection,name,inspection.InverseTransformPoint(node.position)+offset,
                    new(.024f,.023f,.021f),steel);
            var processor = body.Find("Processor");
            Transform Port(string label,int side,int row) =>
                TapAt(processor,label,new(.04f*side,.03f*row,-.014f));

            // The heavy cell cables stop at the isolator. Its auxiliary pair
            // reports the parked pack, independently of the live bench supply.
            var sense = TapAt(inspection.Find("Pack isolator"),"Isolator tap",new(-.012f,.022f,-.018f));
            isolatorRun = Bundle("Isolator sense",.0052f,new[]{blue,linen},new[]{2,5},
                sense,Port("Sense input",-1,-1),
                new(-.158f,.222f,-.361f),new(-.211f,.239f,-.39f),new(-.28f,.224f,-.403f),
                new(-.32f,.154f,-.385f),new(-.3f,.088f,-.365f),new(-.25f,.016f,-.366f),
                new(-.172f,.008f,-.361f),new(-.114f,.03f,-.349f));
            var hub = TapAt(body.Find("Hub"),"Hub tap",new(-.051f,.043f,-.022f));
            controllerRun = Bundle("Controller trunk",.0053f,new[]{oxide,rubber,linen},new[]{2},
                hub,Port("Controller input",1,-1),
                new(-.055f,.005f,-.353f),new(-.048f,.033f,-.36f),new(-.024f,.045f,-.352f));

            // Pick up speed at the fixed rim, clear of the rotor. Route the
            // cable via the blower relay before it passes under the neck plug.
            var pickup = TapAt(body.Find("Fan duct"),"Fan pickup",new(.026f,.048f,-.004f));
            fanRun = Bundle("Fan tachometer",.0055f,new[]{linen,oxide,rubber},new[]{2,5},
                pickup,Port("Tach input",1,1),
                new(.263f,.207f,-.372f),new(.221f,.24f,-.375f),new(.154f,.218f,-.367f),
                inspection.Find("Blower relay").localPosition,new(.073f,.167f,-.34f),new(.021f,.141f,-.326f));
            var neck = TapAt(encoder.transform,"Encoder tap",new(-.018f,.005f,.003f));
            encoderRun = Bundle("Encoder and pickup",.0045f,new[]{blue,slate,linen},new[]{2},
                neck,Port("Encoder input",-1,1),
                new(-.085f,.174f,-.359f),new(-.122f,.176f,-.376f),new(-.139f,.14f,-.369f));

            // Both output banks carry the same set of conductors. Leave the
            // articulated arm plugs and their withdrawal paths clear.
            limbs[0].driverRun = Bundle("Left driver loom",.0052f,drives,new[]{2,5},
                Port("Left output",-1,0),combs[0],
                new(-.125f,.092f,-.351f),new(-.149f,.061f,-.353f),new(-.16f,.006f,-.331f),
                new(-.17f,-.038f,-.284f),new(-.182f,-.078f,-.285f));
            limbs[1].driverRun = Bundle("Right driver loom",.0052f,drives,new[]{2,5,8},
                Port("Right output",1,0),combs[1],
                new(.04f,.089f,-.319f),new(.08f,.06f,-.354f),new(.13f,.019f,-.37f),
                new(.205f,-.002f,-.39f),new(.281f,.014f,-.383f),new(.306f,.051f,-.378f),
                new(.328f,.005f,-.338f),new(.306f,-.056f,-.287f),new(.251f,-.095f,-.316f));
            pelvicRun = Bundle("Pelvic bus",.0053f,new[]{oxide,blue,linen},new[]{1,4,6},
                pelvicLinks[0],pelvicLinks[1],
                new(-.275f,-.237f,-.349f),new(-.238f,-.26f,-.375f),new(-.148f,-.257f,-.313f),
                new(-.033f,-.271f,-.37f),new(.061f,-.263f,-.361f),new(.15f,-.25f,-.313f),
                new(.231f,-.249f,-.363f));
        }
    }
}
#endif
