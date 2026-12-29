
using UnityEngine;

/// <summary>
/// Dung mot khoi voxel lap phuong 3D.
/// </summary>
public static class CubeLandVoxelPreview
{
    public static Mesh CreateCubeMesh()
    {
        Mesh mesh = new Mesh();
        mesh.name = "CubeLandVoxelMesh";

        Vector3[] vertices =
        {
            // Mat truoc
            new Vector3(-0.5f, -0.5f, -0.5f),
            new Vector3( 0.5f, -0.5f, -0.5f),
            new Vector3( 0.5f,  0.5f, -0.5f),
            new Vector3(-0.5f,  0.5f, -0.5f),

            // Mat sau
            new Vector3( 0.5f, -0.5f, 0.5f),
            new Vector3(-0.5f, -0.5f, 0.5f),
            new Vector3(-0.5f,  0.5f, 0.5f),
            new Vector3( 0.5f,  0.5f, 0.5f),

            // Mat trai
            new Vector3(-0.5f, -0.5f, 0.5f),
            new Vector3(-0.5f, -0.5f, -0.5f),
            new Vector3(-0.5f,  0.5f, -0.5f),
            new Vector3(-0.5f,  0.5f, 0.5f),

            // Mat phai
            new Vector3(0.5f, -0.5f, -0.5f),
            new Vector3(0.5f, -0.5f,  0.5f),
            new Vector3(0.5f,  0.5f,  0.5f),
            new Vector3(0.5f,  0.5f, -0.5f),

            // Mat tren
            new Vector3(-0.5f, 0.5f, -0.5f),
            new Vector3( 0.5f, 0.5f, -0.5f),
            new Vector3( 0.5f, 0.5f,  0.5f),
            new Vector3(-0.5f, 0.5f,  0.5f),

            // Mat duoi
            new Vector3(-0.5f, -0.5f,  0.5f),
            new Vector3( 0.5f, -0.5f,  0.5f),
            new Vector3( 0.5f, -0.5f, -0.5f),
            new Vector3(-0.5f, -0.5f, -0.5f)
        };

        int[] triangles = new int[36];

        for (int face = 0; face < 6; face++)
        {
            int v = face * 4;
            int t = face * 6;

            triangles[t] = v;
            triangles[t + 1] = v + 1;
            triangles[t + 2] = v + 2;
            triangles[t + 3] = v;
            triangles[t + 4] = v + 2;
            triangles[t + 5] = v + 3;
        }

        Vector3[] normals = new Vector3[vertices.Length];
        Vector3[] faceNormals =
        {
            Vector3.back,
            Vector3.forward,
            Vector3.left,
            Vector3.right,
            Vector3.up,
            Vector3.down
        };

        for (int face = 0; face < 6; face++)
        {
            for (int i = 0; i < 4; i++)
                normals[face * 4 + i] = faceNormals[face];
        }

        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.normals = normals;
        mesh.RecalculateBounds();

        return mesh;
    }
}
