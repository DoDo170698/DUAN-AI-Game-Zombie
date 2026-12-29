using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace GameZombie.Editor
{
    /// <summary>
    /// What one sees behind the panes of the rescue coach: rows of seats, curtains, luggage and the driver, on flat sheets one
    /// centimetre before the glass, behind the wipers and the posts. tools/blender/coach_inside.py renders the picture and has the same
    /// numbers. Metres from the middle of the coach, nose at +z; the panes are those of the piece Bus_Coach.
    /// </summary>
    internal static class CoachWindows
    {
        private const string Shape = BuildPaths.Meshes + "/MS_CoachWindows.asset", Picture = "CoachWindow";
        private const float Width = 2048f, Height = 1024f, Out = 0.01f, Shine = 1.25f;
        /// <summary>From the nose to the tail: the edges of the panes of a side, under the posts between them.</summary>
        private static readonly float[] s_Posts = { 4.4325f, 4.2f, 3.05f, 1.9f, 0.75f, -0.4f, -1.55f, -2.7f, -3.85f, -4.531f };

        internal static void Add(Transform body)
        {
            var points = new List<Vector3>();
            var uvs = new List<Vector2>();
            // As the picture runs from left to right: the two lower corners, then the two upper ones.
            void Pane(Vector3 left, Vector3 right, Vector3 leftTop, Vector3 rightTop, Rect cell, bool mirrored = false)
            {
                Vector3 before = Vector3.Cross(leftTop - left, right - left).normalized * Out;
                points.AddRange(new[] { left + before, leftTop + before, rightTop + before, right + before });
                // By the place on the pane and not by its corners: the upper edge is shorter than the lower one.
                Vector3 along = (right - left).normalized;
                foreach (Vector3 corner in new[] { left, leftTop, rightTop, right })
                {
                    float u = Vector3.Dot(corner - left, along) / Vector3.Distance(left, right);
                    uvs.Add(new Vector2(Mathf.Lerp(cell.xMin, cell.xMax, mirrored ? 1f - u : u), corner == left || corner == right ? cell.yMin : cell.yMax));
                }
            }

            Pane(new Vector3(1.1176f, 1.18f, 4.856f), new Vector3(-1.1176f, 1.18f, 4.856f), new Vector3(1.0211f, 2.5f, 4.856f), new Vector3(-1.0211f, 2.5f, 4.856f), Cell(4, 4, 1200, 708));
            Pane(new Vector3(-1.1416f, 1.18f, -4.905f), new Vector3(1.1416f, 1.18f, -4.905f), new Vector3(-1.0431f, 2.5f, -4.905f), new Vector3(1.0431f, 2.5f, -4.905f), Cell(1220, 4, 640, 370));
            // The door stands out from the side. Its sheet lies closer, because the bar in the middle of it is only as thick as that.
            const float door = Out - 0.004f - 1.242f;
            Pane(new Vector3(door, 0.65f, 4.58f), new Vector3(door, 0.65f, 3.92f), new Vector3(door, 2.25f, 4.58f), new Vector3(door, 2.25f, 3.92f), Cell(1872, 4, 168, 408));
            for (int i = 0; i + 1 < s_Posts.Length; i++)
            {
                Rect cell = i == 0 ? Cell(1220, 424, 59, 282) : i == 8 ? Cell(1296, 424, 173, 282) : Cell(4 + 292 * (i - 1), 728, 284, 274);
                float nose = s_Posts[i], tail = s_Posts[i + 1];
                // The seats of both sides look to the nose, so the left side shows the picture of the right one mirrored.
                Pane(new Vector3(1.2f, 1.34f, tail), new Vector3(1.2f, 1.34f, nose), new Vector3(1.13f, 2.45f, tail), new Vector3(1.13f, 2.45f, nose), cell);
                Pane(new Vector3(-1.2f, 1.34f, nose), new Vector3(-1.2f, 1.34f, tail), new Vector3(-1.13f, 2.45f, nose), new Vector3(-1.13f, 2.45f, tail), cell, true);
            }

            var sheet = new GameObject("Windows");
            sheet.transform.SetParent(body, false);
            sheet.AddComponent<MeshFilter>().sharedMesh = Store(points, uvs);
            var renderer = sheet.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = LitPicture.Material(Picture, Shine);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>A cell of the picture, in pixels from its upper left corner.</summary>
        private static Rect Cell(float x, float y, float width, float height) => new(x / Width, 1f - (y + height) / Height, width / Width, height / Height);

        private static Mesh Store(List<Vector3> points, List<Vector2> uvs)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(Shape);
            bool made = mesh == null;
            if (made) mesh = new Mesh();
            mesh.Clear();
            mesh.name = "MS_CoachWindows";
            mesh.SetVertices(points);
            mesh.SetUVs(0, uvs);
            var triangles = new List<int>();
            for (int i = 0; i < points.Count; i += 4) triangles.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            BuildPaths.EnsureFolder(BuildPaths.Meshes);
            if (made) AssetDatabase.CreateAsset(mesh, Shape);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
