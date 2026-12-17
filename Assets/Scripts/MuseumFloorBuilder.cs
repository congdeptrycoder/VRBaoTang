using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

public class MuseumFloorBuilder : MonoBehaviour
{
    [Header("Main Curved Wall")]
    public float radius = 11.5f;
    public float arcStartDeg = -13.4f;
    public float arcEndDeg = 193.4f;
    public int wallSegments = 56;

    [Header("Entrance")]
    public float entranceCenterZ = -1.4f;
    public float entranceRadius = 3.3f;
    public float entranceRightStartDeg = 300.8f;
    public float entranceRightEndDeg = 356.2f;
    public float entranceLeftStartDeg = 183.8f;
    public float entranceLeftEndDeg = 239.2f;
    public int entranceSegments = 12;

    public Material floorMaterial;

    [ContextMenu("Build Museum Floor")]
    public void BuildFloor()
    {
        Transform old = transform.Find("Floor_Museum");
        if (old != null) DestroyImmediate(old.gameObject);

        GameObject floor = new GameObject("Floor_Museum");
        floor.transform.SetParent(transform, false);

        List<Vector3> perimeter = new List<Vector3>();

        // Cung phải lối vào (Entrance_Right_01 -> Entrance_Right_08)
        for (int i = 0; i <= entranceSegments; i++)
        {
            float rad = Mathf.Deg2Rad * Mathf.Lerp(entranceRightStartDeg, entranceRightEndDeg, (float)i / entranceSegments);
            perimeter.Add(new Vector3(entranceRadius * Mathf.Cos(rad), 0f, entranceCenterZ + entranceRadius * Mathf.Sin(rad)));
        }

        // Cung chính bảo tàng (Wall_Curved_01 -> Wall_Curved_56)
        for (int i = 0; i <= wallSegments; i++)
        {
            float rad = Mathf.Deg2Rad * Mathf.Lerp(arcStartDeg, arcEndDeg, (float)i / wallSegments);
            perimeter.Add(new Vector3(radius * Mathf.Cos(rad), 0f, radius * Mathf.Sin(rad)));
        }

        // Cung trái lối vào (Entrance_Left_01 -> Entrance_Left_08)
        for (int i = 0; i <= entranceSegments; i++)
        {
            float rad = Mathf.Deg2Rad * Mathf.Lerp(entranceLeftStartDeg, entranceLeftEndDeg, (float)i / entranceSegments);
            perimeter.Add(new Vector3(entranceRadius * Mathf.Cos(rad), 0f, entranceCenterZ + entranceRadius * Mathf.Sin(rad)));
        }

        // Khép kín đường biên về điểm đầu (ngưỡng cửa lối vào)
        perimeter.Add(perimeter[0]);

        Vector3[] vertices = new Vector3[perimeter.Count + 1];
        Vector2[] uvs = new Vector2[perimeter.Count + 1];
        vertices[0] = Vector3.zero;
        uvs[0] = new Vector2(0.5f, 0.5f);

        for (int i = 0; i < perimeter.Count; i++)
        {
            vertices[i + 1] = perimeter[i];
            uvs[i + 1] = new Vector2(
                0.5f + perimeter[i].x / (radius * 2f),
                0.5f + perimeter[i].z / (radius * 2f)
            );
        }

        int[] triangles = new int[(perimeter.Count - 1) * 3];
        for (int i = 0; i < perimeter.Count - 1; i++)
        {
            triangles[i * 3] = 0;
            triangles[i * 3 + 1] = i + 2;
            triangles[i * 3 + 2] = i + 1;
        }

        Mesh mesh = new Mesh { name = "Museum_Floor_Mesh" };
        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        floor.AddComponent<MeshFilter>().mesh = mesh;
        MeshRenderer mr = floor.AddComponent<MeshRenderer>();
        if (floorMaterial != null) mr.material = floorMaterial;
        MeshCollider mc = floor.AddComponent<MeshCollider>();
        mc.sharedMesh = mesh;

        TeleportationArea teleportArea = floor.AddComponent<TeleportationArea>();
        teleportArea.colliders.Add(mc);
        teleportArea.interactionLayers = InteractionLayerMask.GetMask("Teleport");
    }
}