using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BORis
{
    // Author in metres. One indexed mesh per finish per assembly. Edge bevels
    // remain in the silhouette at eye level, including handrails and end caps.
    internal sealed partial class CoastArchitecture : MonoBehaviour
    {
        sealed class Batch
        {
            public readonly List<Vector3> points=new(), normals=new();
            public readonly List<int> indices=new();
            public readonly List<Vector2> uv=new();
            public void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal,
                Vector3 na=default,Vector3 nb=default,Vector3 nc=default,Vector3 nd=default)
            {
                int i=points.Count;
                points.Add(a);points.Add(b);points.Add(c);points.Add(d);
                bool flat=na==default;
                normals.Add(flat?normal:na);normals.Add(flat?normal:nb);
                normals.Add(flat?normal:nc);normals.Add(flat?normal:nd);
                float u=(b-a).magnitude,v=(d-a).magnitude;
                uv.Add(Vector2.zero);uv.Add(new(u,0));uv.Add(new(u,v));uv.Add(new(0,v));
                if(Vector3.Dot(Vector3.Cross(b-a,c-a),normal)>0){
                    indices.Add(i);indices.Add(i+1);indices.Add(i+2);
                    if(c!=d){indices.Add(i);indices.Add(i+2);indices.Add(i+3);}
                }else{
                    indices.Add(i);indices.Add(i+2);indices.Add(i+1);
                    if(c!=d){indices.Add(i);indices.Add(i+3);indices.Add(i+2);}
                }
            }
        }
        readonly Dictionary<Material,Batch> batches=new();
        readonly List<Object> owned=new();
        Batch Get(Material m)
        {
            if(!batches.TryGetValue(m,out var b)) batches[m]=b=new Batch();
            return b;
        }

        Mesh BakeMesh(string label,Batch b)
        {
            var mesh=new Mesh { name=label };
            if(b.points.Count>65534) mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(b.points);mesh.SetNormals(b.normals);mesh.SetUVs(0,b.uv);
            mesh.SetTriangles(b.indices,0);
            mesh.RecalculateTangents();
            mesh.UploadMeshData(true);
            owned.Add(mesh);
            return mesh;
        }

        Transform Finish(string label,Transform parent,Vector3 pivot=default)
        {
            var root=new GameObject(label).transform;
            root.SetParent(parent,false);
            root.localPosition=pivot;
            foreach(var item in batches)
            {
                var m=item.Key;
                var b=item.Value;
                var mesh=BakeMesh(label+" / "+m.name,b);
                var node=new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer));
                node.transform.SetParent(root,false);
                node.transform.localPosition=-pivot;
                node.GetComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=node.GetComponent<MeshRenderer>();
                renderer.sharedMaterial=m;
                if(m==glow||m==pane)renderer.shadowCastingMode=ShadowCastingMode.Off;
            }
            batches.Clear();
            return root;
        }

        void Box(Material m,Vector3 center,Vector3 size,float bevel=0,Quaternion rot=default)
        {
            if(rot==default)rot=Quaternion.identity;
            Vector3 r=size*.5f;
            float cut=Mathf.Min(bevel,.87f*Mathf.Min(r.x,Mathf.Min(r.y,r.z)));
            var b=Get(m);
            Vector3 a=rot*Vector3.right,u=rot*Vector3.up,v=rot*Vector3.forward;
            for(int i=0;i<3;i++)
            {
                float w=r[i],h=r[(i+1)%3]-cut,l=r[(i+2)%3]-cut;
                for(int s=-1;s<=1;s+=2)
                {
                    Vector3 p=center+s*w*a, q=u*h, z=v*l;
                    b.Face(p-q-z,p+q-z,p+q+z,p-q+z,s*a);
                    if(cut>0)for(int t=-1;t<=1;t+=2)
                    {
                        Vector3 e=p+t*q, f=e+cut*(t*u-s*a);
                        b.Face(e-z,e+z,f+z,f-z,(s*a+t*u).normalized);
                        if(i==0)for(int k=-1;k<=1;k+=2)
                        {
                            Vector3 g=e+k*z,j=g+cut*(k*v-s*a);
                            b.Face(g,f+k*z,j,j,(s*a+t*u+k*v).normalized);
                        }
                    }
                }
                (a,u,v)=(u,v,a);
            }
        }

        void Tube(Material m,Vector3 a,Vector3 b,float radius,int segments=12,float end=-1,bool caps=true)
        {
            var batch=Get(m);
            Vector3 axis=(b-a).normalized;
            Vector3 x=Vector3.Cross(axis,Mathf.Abs(axis.y)>.95f?Vector3.right:Vector3.up).normalized;
            Vector3 y=Vector3.Cross(axis,x);
            if(end<0)end=radius;
            Vector3 p=x;
            for(int i=1;i<=segments;i++)
            {
                float angle=i*2*Mathf.PI/segments;
                Vector3 q=x*Mathf.Cos(angle)+y*Mathf.Sin(angle);
                Vector3 ap=a+p*radius,aq=a+q*radius,bp=b+p*end,bq=b+q*end;
                Vector3 lean=axis*((radius-end)/(b-a).magnitude);
                Vector3 np=(p+lean).normalized,nq=(q+lean).normalized;
                batch.Face(ap,aq,bq,bp,np,np,nq,nq,np);
                if(caps){
                    batch.Face(a,ap,aq,aq,-axis);
                    batch.Face(b,bq,bp,bp,axis);
                }
                p=q;
            }
        }

        void Bend(Material m,Vector3 center,Vector3 u,Vector3 v,float radius,float radians=1.57079633f,int steps=8)
        {
            // Sweep a continuous section along the ellipse. Adjacent arcs
            // share tangents, so catches of light travel around a pipe elbow
            // without the scallops left by overlapping straight cylinders.
            var faces=Get(m);
            var side=Vector3.Cross(u,v).normalized;
            const int segments=12;
            Vector3 p=center+u;
            Vector3 normal=Vector3.Cross(v,side).normalized;
            for(int i=1;i<=steps;i++)
            {
                float angle=radians*i/steps;
                float c=Mathf.Cos(angle),s=Mathf.Sin(angle);
                Vector3 q=center+c*u+s*v;
                Vector3 end=Vector3.Cross(c*v-s*u,side).normalized;
                Vector3 a=normal,b=end;
                for(int j=1;j<=segments;j++)
                {
                    float polar=j*(Mathf.PI*2/segments);
                    var tangent=side*Mathf.Sin(polar);
                    var nextA=normal*Mathf.Cos(polar)+tangent;
                    var nextB=end*Mathf.Cos(polar)+tangent;
                    faces.Face(p+a*radius,q+b*radius,q+nextB*radius,p+nextA*radius,
                        a,a,b,nextB,nextA);
                    a=nextA;
                    b=nextB;
                }
                p=q;
                normal=end;
            }
        }
        void Stud(Vector3 p,Vector3 n,float s=.014f)
        {
            Tube(iron,p,p+n*(s*.27f),1.56f*s,12);
            Tube(zinc,p+n*(s*.27f),p+n*(s*1.06f),s,6,-1,false);
            Tube(zinc,p+n*(s*1.06f),p+n*(s*1.24f),s,6,.8f*s);
        }
        void OnDestroy()
        {
            foreach(var o in owned) if(o)Destroy(o);
        }
    }
}
