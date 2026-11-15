using UnityEngine;

[ExecuteAlways]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class S17_mymesh1 : MonoBehaviour
{
    void Start()
    {
        Vector3[] vertices = {
            new Vector3(-1, 0, -1),
            new Vector3( 1, 0, -1),
            new Vector3( 1, 0,  1),
            new Vector3(-1, 0,  1),
            new Vector3( 0, 2,  0)
        };

        int[] triangles = {
            0, 4, 1,
            1, 4, 2,
            2, 4, 3,
            3, 4, 0,
            0, 1, 2,
            0, 2, 3
        };

        Mesh mesh = new Mesh();
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();

        GetComponent<MeshFilter>().mesh = mesh;
    }
}
