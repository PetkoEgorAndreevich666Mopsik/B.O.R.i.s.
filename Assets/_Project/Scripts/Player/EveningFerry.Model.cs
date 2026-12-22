using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BORis
{
    internal sealed partial class EveningFerry
    {
        // 63-m coastal packet. Keep the funnel, pennant, ivory decks and
        // deep blue hull from the faded harbour print in the lift.
        void Build(Transform root)
        {
            const int Navy = 0x11263B, Ink = 0x15212C, Cream = 0xEEDFC5, Red = 0xCD4527;
            const int Brass = 0xDA852B, Blue = 0x336070, Pane = 0x1A3748, White = 0xFFF6DC;
            const int Gold = 0xFFB24E, Lamp = 0xFFE8A0;
            paint = new Material(Resources.Load<Shader>("EveningFerry")) { name = "Ferry at dusk" };
            var vertices = new List<Vector3>();
            var shades = new List<Color>();
            var indices = new List<int>();

            // Hull stations. The bow narrows at the waterline, flares and
            // rises towards the stem. The stern has a squared loading ramp.
            float[] x = { -31, -29, -22, -15, 6, 14, 19, 24, 28, 32 };
            float[] half = { 5, 6.5f, 7, 7, 7, 7, 6.6f, 5.1f, 3, .07f };
            float[] sheer = { 0, 0, 0, 0, 0, .3f, .74f, 1.44f, 2.2f, 3 };
            Vector3 Station(int i, float h, int side)
            {
                float u = h / 6;
                float flare = Mathf.Clamp01(1 - u);
                return new Vector3(x[i] - flare * (sheer[i] * 1.36f - (i == 0 ? 1 : 0)),
                    h + u * u * sheer[i], side * half[i] * (1 - flare * (.11f + .1f * sheer[i])));
            }
            void Plating(int i, float y, float top, int shade)
            {
                Quad(Station(i,y,-1), Station(i,top,-1), Station(i+1,top,-1), Station(i+1,y,-1), shade);
                Quad(Station(i+1,y,1), Station(i+1,top,1), Station(i,top,1), Station(i,y,1), shade);
            }
            for (int i = 0; i < x.Length - 1; i++)
            {
                Plating(i, -1.4f, 1.05f, Red);
                Plating(i, 1.05f, 4.95f, Navy);
                Plating(i, 4.95f, 5.43f, Brass);
                Plating(i, 5.43f, 6, Blue);
                Quad(Station(i,6,-1), Station(i,6,1), Station(i+1,6,1), Station(i+1,6,-1), Ink);
            }
            Quad(Station(0,0,1), Station(0,6,1), Station(0,6,-1), Station(0,0,-1), Navy);

            // Glass saloons, open promenades and a forward-raked bridge.
            Block(-25, 20, 6, 9.65f, 6.23f, Cream);
            Block(-26, 21, 9.64f, 10.13f, 6.86f, Blue);
            Block(-22, 18, 10.1f, 13.49f, 5.94f, Cream);
            Block(-23, 18.8f, 13.45f, 13.99f, 6.45f, Navy);
            Block(-7, 15.5f, 14, 17, 4.75f, Cream);
            Block(7, 17, 14, 15.16f, 6.33f, White);
            Block(8, 17, 15.15f, 17.35f, 6.16f, Pane, .67f);
            Block(7.5f, 18.12f, 17.32f, 17.93f, 6.56f, White);
            for (int i = 0; i < 4; i++) Side(9.86f + 2.14f*i, 16.28f, 1.8f, 1.4f, 6.23f, i == 2 ? Lamp : Blue, .44f);
            for (int i = 0; i < 6; i++) Side(-5.65f + i*2.14f, 15.45f, 1.53f, 1.2f, 4.82f, i == 1 ? Blue : Gold);
            for (int row = 0; row < 2; row++)
            {
                float z = 6.26f - row * .29f, y = 7.86f + 3.87f * row;
                Side(-2.3f, y, 44 - row*6, 2.34f, z, Pane);
                for (int i = 0; i < 20 - row*2; i++)
                {
                    float at = -22.77f + 2.16f * (i + row);
                    int tint = (i + 4*row) % 9 == 2 ? Blue : (i+row) % 3 == 1 ? Gold : Lamp;
                    Side(at, y, i%5 == 0 ? 1.13f : 1.61f, 1.67f, z+.07f, tint);
                    if (i%5 == 0) Side(at-.93f, y, .36f, 3.48f, z+.11f, Cream);
                }
            }
            for (int i = 0; i < 15; i++)
                Side(-21.2f + i*2.45f, 3.6f, .75f, .67f, 6.9f, i%3 == 0 ? Blue : Gold);
            // Raised rails, anchor opening and the orange rescue boats in davits.
            Rail(-29, -24, 6, 6.6f);
            Rail(-22, 7, 14, 6.22f);
            Rail(-25, 19, 6, 6.81f);
            Side(25.65f, 5.51f, 1.14f, 1.08f, 4.56f, Ink);
            for (int i = 0; i < 2; i++)
            {
                float mid = -18.1f + i*8.23f;
                Side(mid, 12.77f, 7.17f, 1.45f, 6.84f, Red);
                Side(mid, 13.52f, 5.95f, .74f, 6.86f, White);
                for (int s = -1; s <= 1; s += 2) Side(mid+s*2, 13.23f, .33f, 2.44f, 6.92f, Ink);
            }
            // Raked funnel with an ivory band, exhausts, radar and pennant.
            Block(-15, -6, 14, 15, 3.7f, Ink);
            Block(-14, -7.1f, 15, 18.12f, 2.56f, Red, -.93f);
            Block(-14.93f, -8.03f, 18.12f, 18.96f, 2.56f, White, -.25f);
            Block(-15.18f, -8.28f, 18.96f, 20.2f, 2.56f, Ink, -.36f);
            for (int i = 0; i < 3; i++) Block(-14.73f+i*1.97f, -13.7f+i*1.97f, 20.18f, 20.85f, 1, Ink);
            Block(5.77f, 6.32f, 17, 24, .36f, Cream, -.61f);
            Block(3.55f, 7.87f, 21.48f, 21.83f, .21f, Ink);
            Block(10, 10.42f, 17.9f, 19.62f, .35f, Ink);
            Block(8.92f, 11.56f, 19.54f, 20.1f, .57f, Cream);
            Side(5.41f, 24.16f, .9f, .83f, .45f, Lamp);
            Side(3.71f, 22.84f, 3.27f, 1.11f, .48f, Red, .44f);
            Side(17.27f, 14.64f, .8f, .74f, 6.48f, Gold);
            Side(-25.49f, 9.87f, .88f, .7f, 6.91f, Lamp);

            // Draw the foreground details first so the fog never doubles
            // the silhouette where a window overlaps the side of the saloon.
            for (int k = vertices.Count - 4; k >= 0; k -= 4)
            {
                indices.Add(k); indices.Add(k+1); indices.Add(k+2);
                indices.Add(k); indices.Add(k+2); indices.Add(k+3);
            }
            hull = new Mesh { name = "Last ferry" };
            hull.SetVertices(vertices);
            hull.SetColors(shades);
            hull.SetTriangles(indices, 0);
            hull.RecalculateNormals();
            hull.UploadMeshData(true);
            boat = Render(hull, root);

            // One stationary patch on the level part of the water. Reflections
            // and foam are projected analytically, with no per-frame mesh upload.
            glints = new Mesh { name = "Running lights and wake" };
            glints.vertices = new Vector3[] { new(-385,-.95f,43), new(-385,-.95f,357), new(310,-.95f,357), new(310,-.95f,43) };
            glints.colors = new[] { Color.clear, Color.clear, Color.clear, Color.clear };
            glints.triangles = new[] { 0,1,2,0,2,3 };
            glints.RecalculateNormals();
            glints.UploadMeshData(true);
            water = Render(glints, root);

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int rgb)
            {
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                Color shade = new Color32((byte)(rgb>>16), (byte)(rgb>>8), (byte)rgb, 255);
                shade = shade.linear;
                shade.a = rgb == Lamp || rgb == Gold ? .5f : 1;
                for (int i = 0; i < 4; i++) shades.Add(shade);
            }

            void Rail(float from, float to, float y, float z)
            {
                Side((from+to)*.5f, y+1.15f, to-from, .21f, z, Ink);
                for (float p = from; p <= to; p += 2.38f) Side(p, y+.58f, .16f, 1.17f, z, Ink);
            }

            void Side(float x0, float y, float w, float h, float depth, int tint, float rake = 0)
            {
                var a = new Vector3(x0-w/2, y-h/2, -depth);
                var b = a + new Vector3(rake,h,0);
                Quad(a, b, b + Vector3.right*w, a + Vector3.right*w, tint);
            }

            void Block(float aft, float fore, float y, float top, float d, int tint, float rake = 0)
            {
                var a = new Vector3(aft, y, -d);
                var b = new Vector3(fore, y, -d);
                var c = new Vector3(fore + rake, top, -d);
                var e = new Vector3(aft + rake, top, -d);
                var across = Vector3.forward * (2*d);
                Quad(a, e, c, b, tint);
                Quad(b, c, c+across, b+across, tint);
                Quad(b+across, c+across, e+across, a+across, tint);
                Quad(a+across, e+across, e, a, tint);
                Quad(e, e+across, c+across, c, tint);
                Quad(a, b, b+across, a+across, Ink);
            }
        }

        MeshRenderer Render(Mesh mesh, Transform root)
        {
            var part = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(root, true);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var surface = part.GetComponent<MeshRenderer>();
            surface.sharedMaterial = paint;
            surface.shadowCastingMode = ShadowCastingMode.Off;
            return surface;
        }
    }
}
