using System.Collections.Generic;
using UnityEngine;

namespace BlockOut.Unity
{
    /// <summary>
    /// Builds lightweight procedural meshes for beveled Cells, fused multi-Cell Block silhouettes,
    /// foreground pickup outlines, crisp outward Gate arrows, and particle cubes.
    /// </summary>
    public static class ProceduralBoardMeshes
    {
        public static Mesh CreateBeveledCellMesh(float outerSize = 0.94f, float innerSize = 0.84f, float height = 0.024f)
        {
            float ho = outerSize * 0.5f;
            float hi = Mathf.Min(innerSize, outerSize - 0.01f) * 0.5f;

            var vertices = new List<Vector3>(20);
            var normals = new List<Vector3>(20);
            var triangles = new List<int>(30);

            // Top flat face
            AddQuad(
                vertices, normals, triangles,
                new Vector3(-hi, height, -hi),
                new Vector3(-hi, height, hi),
                new Vector3(hi, height, hi),
                new Vector3(hi, height, -hi));

            // North bevel (+Z)
            AddQuad(
                vertices, normals, triangles,
                new Vector3(-hi, height, hi),
                new Vector3(-ho, 0f, ho),
                new Vector3(ho, 0f, ho),
                new Vector3(hi, height, hi));

            // South bevel (-Z)
            AddQuad(
                vertices, normals, triangles,
                new Vector3(hi, height, -hi),
                new Vector3(ho, 0f, -ho),
                new Vector3(-ho, 0f, -ho),
                new Vector3(-hi, height, -hi));

            // East bevel (+X)
            AddQuad(
                vertices, normals, triangles,
                new Vector3(hi, height, hi),
                new Vector3(ho, 0f, ho),
                new Vector3(ho, 0f, -ho),
                new Vector3(hi, height, -hi));

            // West bevel (-X)
            AddQuad(
                vertices, normals, triangles,
                new Vector3(-hi, height, -hi),
                new Vector3(-ho, 0f, -ho),
                new Vector3(-ho, 0f, ho),
                new Vector3(-hi, height, hi));

            Mesh mesh = new Mesh { name = "BeveledCellMesh" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateGateArrowMesh(float width = 0.34f, float length = 0.22f, float thickness = 0.014f)
        {
            float hw = width * 0.5f;
            float zBack = -length * 0.45f;
            float zTip = length * 0.55f;

            Vector3 bL = new Vector3(-hw, 0f, zBack);
            Vector3 bR = new Vector3(hw, 0f, zBack);
            Vector3 bT = new Vector3(0f, 0f, zTip);

            Vector3 tL = new Vector3(-hw, thickness, zBack);
            Vector3 tR = new Vector3(hw, thickness, zBack);
            Vector3 tT = new Vector3(0f, thickness, zTip);

            var vertices = new List<Vector3>(15);
            var normals = new List<Vector3>(15);
            var triangles = new List<int>(21);

            // Top face (+Y)
            int baseIdx = vertices.Count;
            vertices.Add(tL);
            vertices.Add(tT);
            vertices.Add(tR);
            normals.Add(Vector3.up);
            normals.Add(Vector3.up);
            normals.Add(Vector3.up);
            triangles.Add(baseIdx);
            triangles.Add(baseIdx + 1);
            triangles.Add(baseIdx + 2);

            // Back edge (-Z)
            AddQuad(vertices, normals, triangles, bR, bL, tL, tR);
            // Left slanted edge
            AddQuad(vertices, normals, triangles, bL, bT, tT, tL);
            // Right slanted edge
            AddQuad(vertices, normals, triangles, bT, bR, tR, tT);

            Mesh mesh = new Mesh { name = "GateArrowMesh" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh CreateUnitCubeMesh()
        {
            const float h = 0.5f;
            var vertices = new List<Vector3>(24);
            var normals = new List<Vector3>(24);
            var triangles = new List<int>(36);

            // +Y
            AddQuad(vertices, normals, triangles,
                new Vector3(-h, h, -h), new Vector3(-h, h, h), new Vector3(h, h, h), new Vector3(h, h, -h));
            // -Y
            AddQuad(vertices, normals, triangles,
                new Vector3(-h, -h, h), new Vector3(-h, -h, -h), new Vector3(h, -h, -h), new Vector3(h, -h, h));
            // +Z
            AddQuad(vertices, normals, triangles,
                new Vector3(h, -h, h), new Vector3(h, h, h), new Vector3(-h, h, h), new Vector3(-h, -h, h));
            // -Z
            AddQuad(vertices, normals, triangles,
                new Vector3(-h, -h, -h), new Vector3(-h, h, -h), new Vector3(h, h, -h), new Vector3(h, -h, -h));
            // +X
            AddQuad(vertices, normals, triangles,
                new Vector3(h, -h, -h), new Vector3(h, h, -h), new Vector3(h, h, h), new Vector3(h, -h, h));
            // -X
            AddQuad(vertices, normals, triangles,
                new Vector3(-h, -h, h), new Vector3(-h, h, h), new Vector3(-h, h, -h), new Vector3(-h, -h, -h));

            Mesh mesh = new Mesh { name = "ParticleCubeMesh" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// Builds three co-aligned meshes for a Block from its Cell offsets:
        /// 1. bodyMesh: fused solid extruded Block with inset outer perimeter and zero internal seams.
        /// 2. topMaskMesh: exact top-face silhouette for foreground pickup stencil masking.
        /// 3. outlineRimMesh: slightly wider silhouette tucked directly behind the top face.
        /// </summary>
        public static void CreateFusedBlockMeshes(
            IReadOnlyList<Vector2Int> offsets,
            float outerInset,
            float height,
            float outlineExpansion,
            out Mesh bodyMesh,
            out Mesh topMaskMesh,
            out Mesh outlineRimMesh)
        {
            HashSet<Vector2Int> cellSet = NormalizeCellSet(offsets, out int minX, out int minY, out int maxX, out int maxY);
            int spanX = maxX - minX + 1;
            int spanY = maxY - minY + 1;

            float clampedInset = Mathf.Clamp(outerInset, 0.01f, 0.25f);
            float outlineInset = Mathf.Clamp(clampedInset - outlineExpansion, 0.005f, clampedInset - 0.005f);

            bool[,] cellSubdivisions = BuildFilledCellSubdivisions(cellSet, minX, minY, spanX, spanY);

            bodyMesh = BuildExtrudedBlockMesh(
                "FusedBlockBody",
                cellSubdivisions,
                minX,
                minY,
                spanX,
                spanY,
                clampedInset,
                bottomY: 0f,
                topY: height,
                includeSidesAndBottom: true);

            topMaskMesh = BuildExtrudedBlockMesh(
                "BlockTopStencilMask",
                cellSubdivisions,
                minX,
                minY,
                spanX,
                spanY,
                clampedInset,
                bottomY: height,
                topY: height,
                includeSidesAndBottom: false);

            outlineRimMesh = BuildExtrudedBlockMesh(
                "BlockPickupOutlineRim",
                cellSubdivisions,
                minX,
                minY,
                spanX,
                spanY,
                outlineInset,
                bottomY: height - 0.005f,
                topY: height - 0.005f,
                includeSidesAndBottom: false);
        }

        private static HashSet<Vector2Int> NormalizeCellSet(
            IReadOnlyList<Vector2Int> offsets,
            out int minX,
            out int minY,
            out int maxX,
            out int maxY)
        {
            var set = new HashSet<Vector2Int>();
            if (offsets != null && offsets.Count > 0)
            {
                for (int i = 0; i < offsets.Count; i++)
                {
                    set.Add(offsets[i]);
                }
            }
            else
            {
                set.Add(Vector2Int.zero);
            }

            minX = int.MaxValue;
            minY = int.MaxValue;
            maxX = int.MinValue;
            maxY = int.MinValue;

            foreach (Vector2Int cell in set)
            {
                if (cell.x < minX) minX = cell.x;
                if (cell.y < minY) minY = cell.y;
                if (cell.x > maxX) maxX = cell.x;
                if (cell.y > maxY) maxY = cell.y;
            }

            return set;
        }

        private static bool[,] BuildFilledCellSubdivisions(
            HashSet<Vector2Int> cellSet,
            int minX,
            int minY,
            int spanX,
            int spanY)
        {
            int subW = spanX * 3;
            int subH = spanY * 3;
            bool[,] filled = new bool[subW, subH];

            for (int gy = 0; gy < spanY; gy++)
            {
                int cy = minY + gy;
                for (int gx = 0; gx < spanX; gx++)
                {
                    int cx = minX + gx;
                    if (!cellSet.Contains(new Vector2Int(cx, cy)))
                    {
                        continue;
                    }

                    for (int ly = 0; ly < 3; ly++)
                    {
                        int dy = ly - 1;
                        for (int lx = 0; lx < 3; lx++)
                        {
                            int dx = lx - 1;
                            bool isSubFilled;

                            if (dx == 0 && dy == 0)
                            {
                                isSubFilled = true;
                            }
                            else if (dx != 0 && dy == 0)
                            {
                                isSubFilled = cellSet.Contains(new Vector2Int(cx + dx, cy));
                            }
                            else if (dx == 0 && dy != 0)
                            {
                                isSubFilled = cellSet.Contains(new Vector2Int(cx, cy + dy));
                            }
                            else
                            {
                                isSubFilled =
                                    cellSet.Contains(new Vector2Int(cx + dx, cy)) &&
                                    cellSet.Contains(new Vector2Int(cx, cy + dy)) &&
                                    cellSet.Contains(new Vector2Int(cx + dx, cy + dy));
                            }

                            filled[gx * 3 + lx, gy * 3 + ly] = isSubFilled;
                        }
                    }
                }
            }

            return filled;
        }

        private static Mesh BuildExtrudedBlockMesh(
            string meshName,
            bool[,] filled,
            int minX,
            int minY,
            int spanX,
            int spanY,
            float inset,
            float bottomY,
            float topY,
            bool includeSidesAndBottom)
        {
            int subW = spanX * 3;
            int subH = spanY * 3;

            var vertices = new List<Vector3>(subW * subH * 8);
            var normals = new List<Vector3>(subW * subH * 8);
            var triangles = new List<int>(subW * subH * 12);

            for (int sy = 0; sy < subH; sy++)
            {
                GetSubInterval(minY, sy, inset, out float z0, out float z1);
                for (int sx = 0; sx < subW; sx++)
                {
                    if (!filled[sx, sy])
                    {
                        continue;
                    }

                    GetSubInterval(minX, sx, inset, out float x0, out float x1);

                    // Top face (+Y)
                    AddQuad(
                        vertices, normals, triangles,
                        new Vector3(x0, topY, z0),
                        new Vector3(x0, topY, z1),
                        new Vector3(x1, topY, z1),
                        new Vector3(x1, topY, z0));

                    if (!includeSidesAndBottom)
                    {
                        continue;
                    }

                    // Bottom face (-Y)
                    AddQuad(
                        vertices, normals, triangles,
                        new Vector3(x0, bottomY, z1),
                        new Vector3(x0, bottomY, z0),
                        new Vector3(x1, bottomY, z0),
                        new Vector3(x1, bottomY, z1));

                    // Exposed North wall (+Z)
                    if (sy + 1 >= subH || !filled[sx, sy + 1])
                    {
                        AddQuad(
                            vertices, normals, triangles,
                            new Vector3(x1, bottomY, z1),
                            new Vector3(x1, topY, z1),
                            new Vector3(x0, topY, z1),
                            new Vector3(x0, bottomY, z1));
                    }

                    // Exposed South wall (-Z)
                    if (sy - 1 < 0 || !filled[sx, sy - 1])
                    {
                        AddQuad(
                            vertices, normals, triangles,
                            new Vector3(x0, bottomY, z0),
                            new Vector3(x0, topY, z0),
                            new Vector3(x1, topY, z0),
                            new Vector3(x1, bottomY, z0));
                    }

                    // Exposed East wall (+X)
                    if (sx + 1 >= subW || !filled[sx + 1, sy])
                    {
                        AddQuad(
                            vertices, normals, triangles,
                            new Vector3(x1, bottomY, z0),
                            new Vector3(x1, topY, z0),
                            new Vector3(x1, topY, z1),
                            new Vector3(x1, bottomY, z1));
                    }

                    // Exposed West wall (-X)
                    if (sx - 1 < 0 || !filled[sx - 1, sy])
                    {
                        AddQuad(
                            vertices, normals, triangles,
                            new Vector3(x0, bottomY, z1),
                            new Vector3(x0, topY, z1),
                            new Vector3(x0, topY, z0),
                            new Vector3(x0, bottomY, z0));
                    }
                }
            }

            Mesh mesh = new Mesh { name = meshName };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void GetSubInterval(int minCoord, int subIndex, float inset, out float start, out float end)
        {
            int cellIndex = minCoord + (subIndex / 3);
            int local = subIndex % 3;
            switch (local)
            {
                case 0:
                    start = cellIndex;
                    end = cellIndex + inset;
                    break;
                case 1:
                    start = cellIndex + inset;
                    end = cellIndex + 1f - inset;
                    break;
                default:
                    start = cellIndex + 1f - inset;
                    end = cellIndex + 1f;
                    break;
            }
        }

        private static void AddQuad(
            List<Vector3> vertices,
            List<Vector3> normals,
            List<int> triangles,
            Vector3 v0,
            Vector3 v1,
            Vector3 v2,
            Vector3 v3)
        {
            Vector3 normal = Vector3.Cross(v1 - v0, v2 - v0).normalized;
            int idx = vertices.Count;

            vertices.Add(v0);
            vertices.Add(v1);
            vertices.Add(v2);
            vertices.Add(v3);

            normals.Add(normal);
            normals.Add(normal);
            normals.Add(normal);
            normals.Add(normal);

            triangles.Add(idx);
            triangles.Add(idx + 1);
            triangles.Add(idx + 2);
            triangles.Add(idx);
            triangles.Add(idx + 2);
            triangles.Add(idx + 3);
        }
    }
}
