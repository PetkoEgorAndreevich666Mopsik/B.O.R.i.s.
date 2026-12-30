using System.Collections.Generic;
using UnityEngine;

namespace BORis
{
    public sealed partial class CoastLife
    {
        // Shapes are lofted in metres. Every rigid body is one draw, including
        // different finishes and small pieces like the cover's hex fasteners.
        readonly List<Vector3> positions = new();
        readonly List<Color> colours = new();
        readonly List<int> faces = new();
        readonly List<Mesh> meshes = new();
        Material coating;

        const int Chalk=0xeee9d9, Pearl=0xc3c8c5, Slate=0x5c6b70, Ink=0x222931, Graphite=0x343e42,
            Ochre=0xcd882a, Gold=0xefaa39, Seal=0x151b22, Red=0xb94424, Lamp=0xffcb80, Teal=0x70bdb4;

        static Transform Group(Transform root, string label)
        {
            var node=new GameObject(label).transform;
            node.SetParent(root,false);
            return node;
        }

        Transform Finish(Transform root, string label)
        {
            var node=Group(root,label);
            var mesh=new Mesh { name=label };
            meshes.Add(mesh);
            mesh.SetVertices(positions);
            mesh.SetColors(colours);
            mesh.SetTriangles(faces,0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            node.gameObject.AddComponent<MeshRenderer>().sharedMaterial=coating;
            positions.Clear();
            colours.Clear();
            faces.Clear();
            return node;
        }

        void Face(int a,int b,int c)
        {
            faces.Add(a); faces.Add(b); faces.Add(c);
        }

        static Color Tint(int rgb,float gloss)
        {
            Color col=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            col=col.linear; col.a=gloss;
            return col;
        }

        void Ring(Vector3 centre,Vector3 u,Vector3 v,int steps,Color colour,bool join,bool box=false)
        {
            int start=positions.Count;
            for(int j=0;j<steps;j++)
            {
                float t=j*2*Mathf.PI/steps;
                // Eight silhouette breaks form the rounded corners of an
                // equipment case. A circular section is used on shafts.
                if(box) t=Mathf.PI*.5f*(j/2)+(j%2==0 ? .082f : 1.489f);
                float a=Mathf.Cos(t), b=Mathf.Sin(t);
                if(box)
                {
                    a=Mathf.Sign(a)*(.88f+.12f*Mathf.Abs(a));
                    b=Mathf.Sign(b)*(.88f+.12f*Mathf.Abs(b));
                }
                positions.Add(centre+u*a+v*b);
                colours.Add(colour);
                if(!join) continue;
                int k=start+j, l=start+(j+1)%steps;
                Face(k-steps,l-steps,l);
                Face(k-steps,l,k);
            }
        }

        void Ends(int first,int n)
        {
            int last=positions.Count-n;
            for(int j=1;j<n-1;j++)
            {
                Face(first,first+j+1,first+j);
                Face(last,last+j,last+j+1);
            }
        }

        void Case(Vector3 centre,Vector3 size,int paint,float shine=.39f)
        {
            int i=positions.Count;
            Vector3 d=size*.5f;
            Color c=Tint(paint,shine);
            float r=Mathf.Min(.025f, Mathf.Min(d.x,Mathf.Min(d.y,d.z))*.2f);
            for(int k=0;k<4;k++)
            {
                float edge=k==0 || k==3 ? r : 0;
                var p=centre+Vector3.right*((k<2?-1:1)*(d.x-r+edge));
                Ring(p,Vector3.up*(d.y-edge),Vector3.forward*(d.z-edge),8,c,k>0,true);
            }
            Ends(i,8);
        }

        void Shaft(Vector3 a,Vector3 b,float radius,int paint,int n=9,float endRadius=-1,float shine=.38f)
        {
            int i=positions.Count;
            Vector3 x=(b-a).normalized;
            Vector3 u=Vector3.Cross(x,Mathf.Abs(x.y)>.96f?Vector3.forward:Vector3.up).normalized;
            Vector3 v=Vector3.Cross(x,u);
            float r=endRadius>0 ? endRadius : radius;
            Color c=Tint(paint,shine);
            Ring(a,u*radius,v*radius,n,c,false);
            Ring(b,u*r,v*r,n,c,true);
            Ends(i,n);
        }

        void Oval(Vector3 centre,Vector3 r,int paint,int n=14,float gloss=.19f)
        {
            int i=positions.Count;
            Color c=Tint(paint,gloss);
            for(int k=0;k<=8;k++)
            {
                float t=(k-4)*.391f;
                Ring(centre+Vector3.right*(Mathf.Sin(t)*r.x),Vector3.up*(Mathf.Cos(t)*r.y),
                    Vector3.forward*(Mathf.Cos(t)*r.z),n,c,k!=0);
            }
            Ends(i,n);
        }

        // Each station is (longitudinal position, height, radius, half-beam).
        void Loft(int paint,int n,params Vector4[] profile)
        {
            int start=positions.Count;
            for(int j=0;j<profile.Length;j++)
            {
                Vector4 p=profile[j];
                Ring(new(p.x,p.y,0),Vector3.up*p.z,Vector3.forward*p.w,n,Tint(paint,.2f),j!=0);
            }
            Ends(start,n);
        }

        void OnDestroy()
        {
            foreach(var mesh in meshes) Destroy(mesh);
            if(coating) Destroy(coating);
            if(scalePaint) Destroy(scalePaint);
            if(crabPaint) Destroy(crabPaint);
            if(inspectorPaint) Destroy(inspectorPaint);
            if(plumage) Destroy(plumage);
            if(contactInk) Destroy(contactInk);
            if(vesselPaint) Destroy(vesselPaint);
            if(launchPaint) Destroy(launchPaint);
            if(cargoPaint) Destroy(cargoPaint);
            if(launchSpray) Destroy(launchSpray);
            if(ferrySpray) Destroy(ferrySpray);
            if(packetSmoke) Destroy(packetSmoke);
            if(launchSmoke) Destroy(launchSmoke);
            if(habitat) Destroy(habitat.gameObject);
        }
    }
}
