using System.Collections.Generic;
using UnityEngine;

namespace BORis
{
    // Dimensions in millimetres. Each rigid part shares a single mesh, batched by finish.
    internal sealed class MiraMesh
    {
        public enum Finish { Mask, Trace, Copper, Steel, Ink, Case, Ceramic, Rubber, Olive, Edge, Felt, Brass }

        public static Vector3 Radial(int i, int n)
        {
            float a = (i % n) * (Mathf.PI*2/n);
            return new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
        }

        readonly List<Vector3> vertices = new();
        readonly Dictionary<Finish,List<int>> indices = new();

        public void Quad(Finish finish, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            if (!indices.TryGetValue(finish, out var list)) indices[finish] = list = new List<int>();
            int i = vertices.Count;
            vertices.Add(a*.001f);
            vertices.Add(b*.001f);
            vertices.Add(c*.001f);
            vertices.Add(d*.001f);
            if (b != c) { list.Add(i); list.Add(i+1); list.Add(i+2); }
            list.Add(i); list.Add(i+2); list.Add(i+3);
        }

        public void Print(Finish f, float x, float z, float w, float d, float y = .08f)
        {
            Quad(f, new(x-w/2,y,z-d/2), new(x-w/2,y,z+d/2), new(x+w/2,y,z+d/2), new(x+w/2,y,z-d/2));
        }

        public void Box(Finish f, float x, float z, float w, float d, float bottom, float top, float bevel = 0)
        {
            Vector3 Corner(int n, float h, float inset = 0) =>
                new(x + ((n+1)%4 < 2 ? 1 : -1)*(w/2-inset), h, z + (n%4 < 2 ? 1 : -1)*(d/2-inset));
            for (int j = 0; j < 4; j++)
            {
                Vector3 a = Corner(j,top-bevel), b = Corner(j+1,top-bevel);
                Quad(f,Corner(j,bottom),a,b,Corner(j+1,bottom));
                if (bevel > 0) Quad(f,a,Corner(j,top,bevel),Corner(j+1,top,bevel),b);
            }
            Print(f,x,z,w-2*bevel,d-2*bevel,top);
            Quad(f,Corner(0,bottom),Corner(1,bottom),Corner(2,bottom),Corner(3,bottom));
        }

        public void Turn(Finish f, float x, float z, int steps, params (float radius, float y)[] profile)
        {
            Vector3 Point(int i, int j) => new Vector3(x,profile[j].y,z) + Radial(i,steps)*profile[j].radius;
            for (int j = 1; j < profile.Length; j++)
                for (int i = 0; i < steps; i++)
                    Quad(f, Point(i,j-1),Point(i,j),Point(i+1,j),Point(i+1,j-1));
        }

        public Mesh Build(Transform root, string label, Material[] paints)
        {
            var go = new GameObject(label);
            go.transform.SetParent(root,false);
            var mesh = new Mesh { name = label, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(vertices);
            mesh.subMeshCount = indices.Count;
            var palette = new Material[indices.Count];
            int n = 0;
            foreach (var group in indices)
            {
                palette[n] = paints[(int)group.Key];
                mesh.SetTriangles(group.Value,n++);
            }
            mesh.RecalculateNormals();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = palette;
            return mesh;
        }
    }
}
