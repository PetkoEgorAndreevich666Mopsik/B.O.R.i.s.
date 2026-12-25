// Run as a Unity Pipeline eval file to rebuild the supplied curtain mesh.
const string path = "Assets/_Project/Art/Models/WorkshopCurtain.asset";
const int columns = 66, rows = 8;
var vertices = new System.Collections.Generic.List<UnityEngine.Vector3>();
var indices = new System.Collections.Generic.List<int>();
for (int row = 0; row <= rows; row++)
for (int column = 0; column <= columns; column++)
{
    float u = (float)column / columns;
    float v = (float)row / rows;
    float pleat = UnityEngine.Mathf.Sin(u * UnityEngine.Mathf.PI * 22f);
    vertices.Add(new UnityEngine.Vector3(pleat * (.018f + .056f * UnityEngine.Mathf.Sin(v * 1.6f)),
        v * 2.57f + .022f * pleat * (1f - v), (u - .5f) * 3.01f));
    if (row == rows || column == columns) continue;
    int bottom = row * (columns + 1) + column;
    int top = bottom + columns + 1;
    indices.AddRange(new[] { bottom, top, bottom + 1, bottom + 1, top, top + 1 });
}
var curtain = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Mesh>(path);
bool create = curtain == null;
if (create) curtain = new UnityEngine.Mesh { name = "Workshop curtain panel" };
curtain.Clear();
curtain.SetVertices(vertices);
curtain.SetTriangles(indices, 0);
curtain.RecalculateNormals();
curtain.RecalculateBounds();
if (create) UnityEditor.AssetDatabase.CreateAsset(curtain, path);
else UnityEditor.EditorUtility.SetDirty(curtain);
UnityEditor.AssetDatabase.SaveAssetIfDirty(curtain);
return path;
