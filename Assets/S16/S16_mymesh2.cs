using UnityEngine;

[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class S16_mymesh2 : MonoBehaviour
{
    void Start()
    {
        Vector3[] vertices = {
            new Vector3( 0,  1.5f,  0),
            new Vector3(-1,  0,    0),
            new Vector3( 0,  0,    1),
            new Vector3( 1,  0,    0),
            new Vector3( 0,  0,   -1),
            new Vector3( 0, -1.5f,  0)
        };

        int[] triangles = {
            0, 2, 1,
            0, 3, 2,
            0, 4, 3,
            0, 1, 4,
            5, 1, 2,
            5, 2, 3,
            5, 3, 4,
            5, 4, 1
        };

        Mesh mesh = new Mesh();
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();

        GetComponent<MeshFilter>().mesh = mesh;
    }
}
