using System.Collections.Generic;
using UnityEngine;

namespace BORis
{
    // The same striped tower as in the print, with its lantern now dark.
    // Use the sea's weather shader so the silhouette recedes into fog and night.
    static class HarbourLight
    {
        public static Mesh Create(Renderer water)
        {
            var tower = new GameObject("Old harbour light", typeof(MeshFilter), typeof(MeshRenderer));
            tower.transform.SetParent(water.transform, false);
            tower.transform.localPosition = new Vector3(20, -1, 80);
            var points = new List<Vector3>();
            var indices = new List<int>();
            var paint = new List<Color>();
            Color cream = new(.97f, .82f, .62f);
            Color ochre = new(.52f, .094f, .035f);
            Color iron = new(.04f, .05f, .059f);

            // Tumbled armour stones. The exposed upper faces tilt and break
            // at different heights, falling away towards the ends of the mole.
            var noise = new System.Random(17);
            float Next() => (float)noise.NextDouble();
            for (int i = 0; i < 44; i++)
            {
                float x = (Next() - .5f) * 22;
                float y = 1.32f - .094f * Mathf.Abs(x) + .67f * Next();
                float r = 1.29f + 1.6f * Next();
                var centre = new Vector3(x, 0, Next() * 7 - 3.5f);
                var rock = iron * (.3f + 1.1f * Next());
                var slope = new Vector3(Next() - .5f, 0, Next() - .5f) * .71f;
                float cap = r * (.3f + .43f * Next());
                Ring(centre, -1, y, r, cap, rock, 5, slope);
                Ring(centre, y, y + .1f, cap, 0f, rock * 1.3f, 5, slope);
            }
            Ring(Vector3.zero, -.8f, 1.86f, 4.85f, 4.2f, iron);
            Ring(Vector3.zero, 1.86f, 2.2f, 4.35f, 4.35f, cream);
            Ring(Vector3.zero, 2.2f, 2.2f, 4.35f, 0f, iron);
            for (int i = 0; i < 5; i++)
            {
                float y = 2.2f + 1.61f * i;
                float r = 1.92f - .115f * i;
                Ring(Vector3.zero, y, y + 1.61f, r, r - .115f, i % 2 == 0 ? cream : ochre);
            }
            Ring(Vector3.zero, 10.25f, 10.66f, 1.345f, 1.94f, iron);
            Ring(Vector3.zero, 10.66f, 10.92f, 1.94f, 1.94f, ochre);
            Ring(Vector3.zero, 10.92f, 10.92f, 1.94f, 0f, iron);
            Ring(Vector3.zero, 10.92f, 12.27f, .84f, .84f, iron);
            Ring(Vector3.zero, 12.27f, 12.46f, 1.34f, 1.34f, iron);
            Ring(Vector3.zero, 12.46f, 13.51f, 1.34f, .12f, ochre);
            Ring(Vector3.zero, 13.51f, 14.03f, .085f, .06f, iron);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * .25f;
                var offset = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Ring(offset * 1.12f, 10.92f, 12.27f, .075f, .075f, cream, 4);
                Ring(offset * 1.82f, 10.92f, 11.59f, .046f, .046f, iron, 4);
            }
            Ring(Vector3.zero, 11.53f, 11.61f, 1.85f, 1.85f, iron, 8);

            var mesh = new Mesh { name = "Unlit lantern and breakwater" };
            mesh.SetVertices(points);
            mesh.SetColors(paint);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            tower.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = tower.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = water.sharedMaterial;
            var properties = new MaterialPropertyBlock();
            properties.SetFloat("_Surface", 3);
            renderer.SetPropertyBlock(properties);
            return mesh;

            void Ring(Vector3 centre, float bottom, float top, float baseRadius, float capRadius, Color tint,
                int count = 20, Vector3 slope = default)
            {
                Vector3 Ray(int i)
                {
                    float angle = i * 2 * Mathf.PI / count;
                    var axis = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                    axis.y = Vector3.Dot(slope, axis);
                    return axis;
                }
                for (int i = 0; i < count; i++)
                {
                    int k = points.Count;
                    points.Add(centre + Ray(i) * baseRadius + Vector3.up * bottom);
                    points.Add(centre + Ray(i) * capRadius + Vector3.up * top);
                    points.Add(centre + Ray(i + 1) * capRadius + Vector3.up * top);
                    points.Add(centre + Ray(i + 1) * baseRadius + Vector3.up * bottom);
                    for (int j = 0; j < 4; j++) paint.Add(tint);
                    indices.Add(k); indices.Add(k + 1); indices.Add(k + 2);
                    indices.Add(k); indices.Add(k + 2); indices.Add(k + 3);
                }
            }
        }
    }
}
