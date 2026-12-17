using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

public class MuseumRoomEnhancer : MonoBehaviour
{
    [Header("Roof Dimensions")]
    public float ceilingHeight = 3.50f;
    public float roofThickness = 0.28f;
    public float radius = 11.65f;
    public float arcStartDeg = -13.4f;
    public float arcEndDeg = 193.4f;
    public int wallSegments = 56;
    public float entranceCenterZ = -1.4f;
    public float entranceRadius = 3.45f;
    public float entranceRightStartDeg = 300.8f;
    public float entranceRightEndDeg = 356.2f;
    public float entranceLeftStartDeg = 183.8f;
    public float entranceLeftEndDeg = 239.2f;
    public int entranceSegments = 12;

    [Header("Lighting")]
    public float indoorLightIntensity = 8.0f;
    public float indoorLightRange = 13.0f;
    public Color indoorLightColor = new Color(1f, 0.93f, 0.82f);

    [Header("Courtyard & Group1 Sign")]
    public float courtyardGroundY = -0.08f;
    public Vector3 group1SignPosition = new Vector3(0f, -0.08f, -13.5f);
    public float group1SignYaw = 180f;
    public float woodPostRadius = 0.085f;

    [Header("Exhibit Info Boards (Exhibit_1 left empty)")]
    public Material exhibit2Material;
    public Material exhibit3Material;
    public Material exhibit4Material;

    private Material _ceilingMat;
    private Material _roofTopMat;
    private Material _woodDoorMat;
    private Material _brassMat;
    private Material _switchPlateMat;
    private Material _switchRockerMat;
    private Material _courtyardStoneMat;
    private Material _walkwayStoneMat;
    private Material _grassMat;
    private Material _woodPostMat;
    private Material _woodDarkMat;
    private Material _foliageMat;
    private Material _plinthStoneMat;

    private void Awake()
    {
        BuildAllRoomFeatures();
    }

    [ContextMenu("Build Museum Room Features")]
    public void BuildAllRoomFeatures()
    {
        InitMaterials();
        BuildRoof();
        BuildEntranceDoor();
        List<Light> lights;
        List<Renderer> bulbs;
        List<XRSimpleInteractable> lightInteractables;
        BuildIndoorLights(out lights, out bulbs, out lightInteractables);
        BuildLightSwitch(lights, bulbs, lightInteractables);
        BuildExhibitBoards();
        BuildCourtyard();
        BuildGroup1WoodenSign();
    }

    private void InitMaterials()
    {
        Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        _ceilingMat = new Material(lit) { name = "Mat_MuseumCeiling" };
        _ceilingMat.color = new Color(0.93f, 0.90f, 0.85f);
        _ceilingMat.SetFloat("_Smoothness", 0.12f);

        _roofTopMat = new Material(lit) { name = "Mat_MuseumRoofTop" };
        _roofTopMat.color = new Color(0.24f, 0.20f, 0.18f);
        _roofTopMat.SetFloat("_Smoothness", 0.25f);

        _woodDoorMat = new Material(lit) { name = "Mat_IndochineDoorWood" };
        _woodDoorMat.color = new Color(0.32f, 0.20f, 0.12f);
        _woodDoorMat.SetFloat("_Smoothness", 0.35f);

        _brassMat = new Material(lit) { name = "Mat_DoorBrass" };
        _brassMat.color = new Color(0.80f, 0.64f, 0.34f);
        _brassMat.SetFloat("_Metallic", 0.8f);
        _brassMat.SetFloat("_Smoothness", 0.65f);

        _switchPlateMat = new Material(lit) { name = "Mat_SwitchPlate" };
        _switchPlateMat.color = new Color(0.92f, 0.89f, 0.84f);
        _switchPlateMat.SetFloat("_Smoothness", 0.35f);

        _switchRockerMat = new Material(lit) { name = "Mat_SwitchRocker" };
        _switchRockerMat.color = new Color(0.78f, 0.72f, 0.64f);
        _switchRockerMat.SetFloat("_Smoothness", 0.3f);

        _courtyardStoneMat = new Material(lit) { name = "Mat_CourtyardStone" };
        _courtyardStoneMat.color = new Color(0.74f, 0.70f, 0.63f);
        _courtyardStoneMat.SetFloat("_Smoothness", 0.14f);

        _walkwayStoneMat = new Material(lit) { name = "Mat_WalkwayStone" };
        _walkwayStoneMat.color = new Color(0.83f, 0.79f, 0.71f);
        _walkwayStoneMat.SetFloat("_Smoothness", 0.18f);

        _grassMat = new Material(lit) { name = "Mat_CourtyardGrass" };
        _grassMat.color = new Color(0.26f, 0.44f, 0.22f);
        _grassMat.SetFloat("_Smoothness", 0.08f);

        _woodPostMat = new Material(lit) { name = "Mat_WoodenPost" };
        _woodPostMat.color = new Color(0.45f, 0.28f, 0.15f);
        _woodPostMat.SetFloat("_Smoothness", 0.24f);

        _woodDarkMat = new Material(lit) { name = "Mat_WoodenDark" };
        _woodDarkMat.color = new Color(0.28f, 0.18f, 0.10f);
        _woodDarkMat.SetFloat("_Smoothness", 0.20f);

        _foliageMat = new Material(lit) { name = "Mat_TreeFoliage" };
        _foliageMat.color = new Color(0.18f, 0.37f, 0.16f);
        _foliageMat.SetFloat("_Smoothness", 0.10f);

        _plinthStoneMat = new Material(lit) { name = "Mat_PlinthStone" };
        _plinthStoneMat.color = new Color(0.60f, 0.57f, 0.52f);
        _plinthStoneMat.SetFloat("_Smoothness", 0.18f);
    }

    private void ClearChild(string childName)
    {
        Transform old = transform.Find(childName);
        if (old != null)
        {
            if (Application.isPlaying)
                Destroy(old.gameObject);
            else
                DestroyImmediate(old.gameObject);
        }
    }

    private void BuildRoof()
    {
        ClearChild("Roof_Museum");

        GameObject roof = new GameObject("Roof_Museum");
        roof.transform.SetParent(transform, false);

        List<Vector3> perim = new List<Vector3>();
        for (int i = 0; i <= entranceSegments; i++)
        {
            float rad = Mathf.Deg2Rad * Mathf.Lerp(entranceRightStartDeg, entranceRightEndDeg, (float)i / entranceSegments);
            perim.Add(new Vector3(entranceRadius * Mathf.Cos(rad), 0f, entranceCenterZ + entranceRadius * Mathf.Sin(rad)));
        }
        for (int i = 0; i <= wallSegments; i++)
        {
            float rad = Mathf.Deg2Rad * Mathf.Lerp(arcStartDeg, arcEndDeg, (float)i / wallSegments);
            perim.Add(new Vector3(radius * Mathf.Cos(rad), 0f, radius * Mathf.Sin(rad)));
        }
        for (int i = 0; i <= entranceSegments; i++)
        {
            float rad = Mathf.Deg2Rad * Mathf.Lerp(entranceLeftStartDeg, entranceLeftEndDeg, (float)i / entranceSegments);
            perim.Add(new Vector3(entranceRadius * Mathf.Cos(rad), 0f, entranceCenterZ + entranceRadius * Mathf.Sin(rad)));
        }
        perim.Add(perim[0]);

        int pCount = perim.Count;
        float yBot = ceilingHeight;
        float yTop = ceilingHeight + roofThickness;

        // Ceiling (facing downward)
        GameObject ceilingObj = new GameObject("Ceiling_Interior");
        ceilingObj.transform.SetParent(roof.transform, false);
        Mesh ceilingMesh = BuildCapMesh(perim, yBot, false, "Museum_Ceiling_Mesh");
        ceilingObj.AddComponent<MeshFilter>().sharedMesh = ceilingMesh;
        ceilingObj.AddComponent<MeshRenderer>().sharedMaterial = _ceilingMat;
        ceilingObj.AddComponent<MeshCollider>().sharedMesh = ceilingMesh;

        // Exterior Roof Top (facing upward) + rim
        GameObject roofTopObj = new GameObject("Roof_Exterior");
        roofTopObj.transform.SetParent(roof.transform, false);
        Mesh roofTopMesh = BuildCapMesh(perim, yTop, true, "Museum_RoofTop_Mesh");
        roofTopObj.AddComponent<MeshFilter>().sharedMesh = roofTopMesh;
        roofTopObj.AddComponent<MeshRenderer>().sharedMaterial = _roofTopMat;

        // Perimeter Fascia Rim (connects yBot to yTop so no light leaks)
        GameObject rimObj = new GameObject("Roof_Rim");
        rimObj.transform.SetParent(roof.transform, false);
        Vector3[] rimVerts = new Vector3[pCount * 2];
        int[] rimTris = new int[(pCount - 1) * 6];
        for (int i = 0; i < pCount; i++)
        {
            rimVerts[i * 2] = new Vector3(perim[i].x, yBot, perim[i].z);
            rimVerts[i * 2 + 1] = new Vector3(perim[i].x, yTop, perim[i].z);
        }
        for (int i = 0; i < pCount - 1; i++)
        {
            int b0 = i * 2;
            int t0 = b0 + 1;
            int b1 = b0 + 2;
            int t1 = b0 + 3;
            int tri = i * 6;
            rimTris[tri] = b0;
            rimTris[tri + 1] = b1;
            rimTris[tri + 2] = t1;
            rimTris[tri + 3] = b0;
            rimTris[tri + 4] = t1;
            rimTris[tri + 5] = t0;
        }
        Mesh rimMesh = new Mesh { name = "Museum_RoofRim_Mesh", vertices = rimVerts, triangles = rimTris };
        rimMesh.RecalculateNormals();
        rimMesh.RecalculateBounds();
        rimObj.AddComponent<MeshFilter>().sharedMesh = rimMesh;
        rimObj.AddComponent<MeshRenderer>().sharedMaterial = _roofTopMat;
    }

    private Mesh BuildCapMesh(List<Vector3> perim, float y, bool faceUp, string meshName)
    {
        int n = perim.Count;
        Vector3[] verts = new Vector3[n + 1];
        Vector2[] uvs = new Vector2[n + 1];
        verts[0] = new Vector3(0f, y, 2f);
        uvs[0] = new Vector2(0.5f, 0.5f);

        for (int i = 0; i < n; i++)
        {
            verts[i + 1] = new Vector3(perim[i].x, y, perim[i].z);
            uvs[i + 1] = new Vector2(0.5f + perim[i].x / (radius * 2f), 0.5f + perim[i].z / (radius * 2f));
        }

        int[] tris = new int[(n - 1) * 3];
        for (int i = 0; i < n - 1; i++)
        {
            if (faceUp)
            {
                tris[i * 3] = 0;
                tris[i * 3 + 1] = i + 2;
                tris[i * 3 + 2] = i + 1;
            }
            else
            {
                tris[i * 3] = 0;
                tris[i * 3 + 1] = i + 1;
                tris[i * 3 + 2] = i + 2;
            }
        }

        Mesh mesh = new Mesh { name = meshName, vertices = verts, uv = uvs, triangles = tris };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private void BuildEntranceDoor()
    {
        ClearChild("Museum_Entrance_Door");

        // Exact opening between Entrance_Pillar_Left (x=-1.306) and Entrance_Pillar_Right (x=+1.362), z=-4.293, height=2.80
        float leftEdgeX = -1.306f;
        float rightEdgeX = 1.362f;
        float doorZ = -4.293f;
        float totalWidth = rightEdgeX - leftEdgeX; // 2.668m
        float leafWidth = (totalWidth * 0.5f) - 0.015f;
        float doorHeight = 2.80f;
        float doorThickness = 0.08f;

        GameObject doorRoot = new GameObject("Museum_Entrance_Door");
        doorRoot.transform.SetParent(transform, false);
        doorRoot.transform.position = new Vector3((leftEdgeX + rightEdgeX) * 0.5f, doorHeight * 0.5f, doorZ);

        // Left Door Pivot
        GameObject leftPivot = new GameObject("LeftDoorPivot");
        leftPivot.transform.SetParent(doorRoot.transform, false);
        leftPivot.transform.position = new Vector3(leftEdgeX, 0f, doorZ);
        CreateDoorLeaf("LeftDoorLeaf", leftPivot.transform, leafWidth * 0.5f, leafWidth, doorHeight, doorThickness, true);

        // Right Door Pivot
        GameObject rightPivot = new GameObject("RightDoorPivot");
        rightPivot.transform.SetParent(doorRoot.transform, false);
        rightPivot.transform.position = new Vector3(rightEdgeX, 0f, doorZ);
        CreateDoorLeaf("RightDoorLeaf", rightPivot.transform, -leafWidth * 0.5f, leafWidth, doorHeight, doorThickness, false);

        MuseumDoorController controller = doorRoot.AddComponent<MuseumDoorController>();
        controller.leftDoorPivot = leftPivot.transform;
        controller.rightDoorPivot = rightPivot.transform;
        controller.isOpen = false;
    }

    private void CreateDoorLeaf(string name, Transform pivot, float offsetX, float width, float height, float thickness, bool isLeft)
    {
        GameObject leaf = GameObject.CreatePrimitive(PrimitiveType.Cube);
        leaf.name = name;
        leaf.transform.SetParent(pivot, false);
        leaf.transform.localPosition = new Vector3(offsetX, height * 0.5f, 0f);
        leaf.transform.localScale = new Vector3(width, height, thickness);
        leaf.GetComponent<Renderer>().sharedMaterial = _woodDoorMat;
        leaf.AddComponent<XRSimpleInteractable>();

        // Decorative brass handle on both front and back faces
        float handleLocalX = isLeft ? 0.38f : -0.38f;
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject handle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            handle.name = side > 0 ? "Handle_Inner" : "Handle_Outer";
            handle.transform.SetParent(leaf.transform, false);
            handle.transform.localPosition = new Vector3(handleLocalX, -0.05f, side * 0.85f);
            handle.transform.localScale = new Vector3(0.035f, 0.18f, 0.55f);
            handle.GetComponent<Renderer>().sharedMaterial = _brassMat;
            DestroyImmediate(handle.GetComponent<Collider>());
        }
    }

    private void BuildIndoorLights(out List<Light> lights, out List<Renderer> bulbs, out List<XRSimpleInteractable> lightInteractables)
    {
        ClearChild("Museum_Indoor_Lights");

        lights = new List<Light>();
        bulbs = new List<Renderer>();
        lightInteractables = new List<XRSimpleInteractable>();

        GameObject lightRoot = new GameObject("Museum_Indoor_Lights");
        lightRoot.transform.SetParent(transform, false);

        Vector3[] positions = new Vector3[]
        {
            new Vector3(-6.42f, ceilingHeight - 0.04f, 2.96f),  // Above Model_Top_1
            new Vector3( 0.02f, ceilingHeight - 0.04f, 2.96f),  // Above Model_Top_2
            new Vector3( 6.46f, ceilingHeight - 0.04f, 2.96f),  // Above Model_Top_3
            new Vector3(-3.20f, ceilingHeight - 0.04f, 7.80f),  // Resting Left
            new Vector3( 3.20f, ceilingHeight - 0.04f, 7.80f),  // Resting Right
            new Vector3(-7.40f, ceilingHeight - 0.04f, -0.60f), // Left Exhibit
            new Vector3( 7.40f, ceilingHeight - 0.04f, -0.60f), // Right Exhibit
            new Vector3( 0.00f, ceilingHeight - 0.04f, -2.20f)  // Entrance Lobby
        };

        for (int i = 0; i < positions.Length; i++)
        {
            GameObject fixture = new GameObject($"Ceiling_Light_{i + 1}");
            fixture.transform.SetParent(lightRoot.transform, false);
            fixture.transform.position = positions[i];

            // Outer housing ring
            GameObject housing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            housing.name = "Housing";
            housing.transform.SetParent(fixture.transform, false);
            housing.transform.localPosition = Vector3.zero;
            housing.transform.localScale = new Vector3(0.46f, 0.03f, 0.46f);
            housing.GetComponent<Renderer>().sharedMaterial = _roofTopMat;
            DestroyImmediate(housing.GetComponent<Collider>());

            // Glowing bulb diffuser
            GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bulb.name = "Bulb";
            bulb.transform.SetParent(fixture.transform, false);
            bulb.transform.localPosition = new Vector3(0f, -0.025f, 0f);
            bulb.transform.localScale = new Vector3(0.36f, 0.02f, 0.36f);
            DestroyImmediate(bulb.GetComponent<Collider>());
            bulbs.Add(bulb.GetComponent<Renderer>());

            // Real Point Light
            GameObject lightObj = new GameObject("PointLight");
            lightObj.transform.SetParent(fixture.transform, false);
            lightObj.transform.localPosition = new Vector3(0f, -0.22f, 0f);
            Light pt = lightObj.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = indoorLightColor;
            pt.intensity = indoorLightIntensity;
            pt.range = indoorLightRange;
            pt.shadows = LightShadows.None;
            lights.Add(pt);

            // Allow aiming XR ray directly at any ceiling light fixture from afar to toggle lights
            SphereCollider fixtureCol = fixture.AddComponent<SphereCollider>();
            fixtureCol.radius = 0.42f;
            XRSimpleInteractable fixtureInteractable = fixture.AddComponent<XRSimpleInteractable>();
            lightInteractables.Add(fixtureInteractable);
        }
    }

    private void BuildLightSwitch(List<Light> lights, List<Renderer> bulbs, List<XRSimpleInteractable> lightInteractables)
    {
        ClearChild("Museum_Light_Switch");

        // Mounted inside the house on the interior face of Entrance_Left_01
        GameObject switchRoot = new GameObject("Museum_Light_Switch");
        switchRoot.transform.SetParent(transform, false);

        Vector3 switchPos = new Vector3(-3.183f, 1.32f, -1.734f);
        Vector3 inwardNormal = new Vector3(0.9973f, 0f, 0.0731f).normalized;

        Transform wall = FindDeepChild(transform, "Entrance_Left_01");
        if (wall == null)
        {
            GameObject wallObj = GameObject.Find("Entrance_Left_01");
            if (wallObj != null)
                wall = wallObj.transform;
        }

        if (wall != null)
        {
            Vector3 wallPos = wall.position;
            Vector3 toInterior = new Vector3(0f, wallPos.y, entranceCenterZ) - wallPos;
            Vector3 candidateNormal = wall.right;
            candidateNormal.y = 0f;
            if (candidateNormal.sqrMagnitude > 0.0001f)
            {
                candidateNormal.Normalize();
                if (Vector3.Dot(candidateNormal, toInterior) < 0f)
                    candidateNormal = -candidateNormal;
                inwardNormal = candidateNormal;
            }

            float halfWallThickness = wall.lossyScale.x * 0.5f;
            float plateHalfThickness = 0.015f;
            switchPos = new Vector3(wallPos.x, 1.32f, wallPos.z) + inwardNormal * (halfWallThickness + plateHalfThickness + 0.002f);
        }

        switchRoot.transform.position = switchPos;
        // Local -Z is the front face (rocker & LED), so +forward points into the wall
        switchRoot.transform.rotation = Quaternion.LookRotation(-inwardNormal, Vector3.up);

        // Backing wall plate
        GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
        plate.name = "Switch_Plate";
        plate.transform.SetParent(switchRoot.transform, false);
        plate.transform.localPosition = Vector3.zero;
        plate.transform.localScale = new Vector3(0.16f, 0.22f, 0.03f);
        plate.GetComponent<Renderer>().sharedMaterial = _switchPlateMat;

        // Collider sized for direct XR hand poke interaction
        BoxCollider col = plate.GetComponent<BoxCollider>();
        col.size = new Vector3(1.5f, 1.4f, 2.2f);
        XRSimpleInteractable interactable = plate.AddComponent<XRSimpleInteractable>();
        XRPokeFilter pokeFilter = plate.AddComponent<XRPokeFilter>();
        pokeFilter.pokeInteractable = interactable;
        pokeFilter.pokeCollider = col;
        pokeFilter.pokeConfiguration = new PokeThresholdDatumProperty(new PokeThresholdData
        {
            pokeDirection = PokeAxis.Z,
            interactionDepthOffset = 0.01f,
            enablePokeAngleThreshold = true,
            pokeAngleThreshold = 65f
        });

        // Rocker switch paddle
        GameObject rockerPivot = new GameObject("RockerPivot");
        rockerPivot.transform.SetParent(switchRoot.transform, false);
        rockerPivot.transform.localPosition = new Vector3(0f, -0.015f, -0.015f);

        GameObject rocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
        rocker.name = "Rocker_Button";
        rocker.transform.SetParent(rockerPivot.transform, false);
        rocker.transform.localPosition = new Vector3(0f, 0f, -0.01f);
        rocker.transform.localScale = new Vector3(0.08f, 0.11f, 0.025f);
        rocker.GetComponent<Renderer>().sharedMaterial = _switchRockerMat;
        DestroyImmediate(rocker.GetComponent<Collider>());

        // Small status LED indicator above rocker
        GameObject led = GameObject.CreatePrimitive(PrimitiveType.Cube);
        led.name = "Status_LED";
        led.transform.SetParent(switchRoot.transform, false);
        led.transform.localPosition = new Vector3(0f, 0.072f, -0.018f);
        led.transform.localScale = new Vector3(0.032f, 0.016f, 0.012f);
        DestroyImmediate(led.GetComponent<Collider>());

        MuseumLightSwitch lightSwitch = switchRoot.AddComponent<MuseumLightSwitch>();
        lightSwitch.indoorLights = lights;
        lightSwitch.bulbRenderers = bulbs;
        lightSwitch.extraInteractables = lightInteractables;
        lightSwitch.rockerPivot = rockerPivot.transform;
        lightSwitch.indicatorRenderer = led.GetComponent<Renderer>();
        lightSwitch.lightsOn = true;

        // Find scene Directional Light so turning switch OFF dims sunlight into cozy dim interior
        Light[] allLights = FindObjectsByType<Light>(FindObjectsSortMode.None);
        foreach (Light l in allLights)
        {
            if (l.type == LightType.Directional)
            {
                lightSwitch.directionalLight = l;
                break;
            }
        }
    }

    private void BuildExhibitBoards()
    {
        // Exhibit_1 is intentionally left empty for future photo addition
        ApplyExhibitPhoto("Exhibit_2", exhibit2Material, "Assets/Materials/Mat_Exhibit_2.mat");
        ApplyExhibitPhoto("Exhibit_3", exhibit3Material, "Assets/Materials/Mat_Exhibit_3.mat");
        ApplyExhibitPhoto("Exhibit_4", exhibit4Material, "Assets/Materials/Mat_Exhibit_4.mat");
    }

    private void ApplyExhibitPhoto(string exhibitName, Material assignedMat, string editorFallbackPath)
    {
        Transform exhibit = FindDeepChild(transform, exhibitName);
        if (exhibit == null)
        {
            GameObject found = GameObject.Find(exhibitName);
            if (found != null)
                exhibit = found.transform;
        }
        if (exhibit == null)
            return;

        Transform oldPanel = exhibit.Find("Photo_Panel");
        if (oldPanel != null)
        {
            if (Application.isPlaying)
                Destroy(oldPanel.gameObject);
            else
                DestroyImmediate(oldPanel.gameObject);
        }

        Material mat = assignedMat;
#if UNITY_EDITOR
        if (mat == null && !string.IsNullOrEmpty(editorFallbackPath))
            mat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(editorFallbackPath);
#endif
        if (mat == null)
            return;

        // Determine which local Z face of the Exhibit cube faces inward toward the museum interior
        Vector3 toCenter = new Vector3(0f, exhibit.position.y, 3.0f) - exhibit.position;
        float localForwardSign = Vector3.Dot(exhibit.forward, toCenter) >= 0f ? 1f : -1f;

        GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Quad);
        panel.name = "Photo_Panel";
        panel.transform.SetParent(exhibit, false);
        panel.transform.localPosition = new Vector3(0f, 0f, localForwardSign * 0.54f);
        // Quad visible front face is -Z; rotate 180 deg around Y when facing +localZ
        panel.transform.localRotation = localForwardSign > 0f ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
        // Inset slightly to leave a clean border frame and preserve 3:4 photo aspect ratio (1920x2560)
        panel.transform.localScale = new Vector3(0.94f, 0.93f, 1f);
        panel.GetComponent<Renderer>().sharedMaterial = mat;
        DestroyImmediate(panel.GetComponent<Collider>());
    }

    private Transform FindDeepChild(Transform parent, string targetName)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            if (child.name == targetName)
                return child;

            Transform found = FindDeepChild(child, targetName);
            if (found != null)
                return found;
        }
        return null;
    }

    private void AddTeleportationArea(GameObject target, Collider col)
    {
        TeleportationArea area = target.AddComponent<TeleportationArea>();
        area.colliders.Add(col);
        area.interactionLayers = InteractionLayerMask.GetMask("Teleport");
    }

    private void BuildCourtyard()
    {
        ClearChild("Museum_Courtyard");

        GameObject courtyard = new GameObject("Museum_Courtyard");
        courtyard.transform.SetParent(transform, false);

        // 1. Outer grass lawn surrounding the entire museum
        GameObject lawn = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lawn.name = "Courtyard_Lawn";
        lawn.transform.SetParent(courtyard.transform, false);
        lawn.transform.position = new Vector3(0f, courtyardGroundY - 0.12f, 2f);
        lawn.transform.localScale = new Vector3(56f, 0.20f, 56f);
        lawn.GetComponent<Renderer>().sharedMaterial = _grassMat;
        AddTeleportationArea(lawn, lawn.GetComponent<Collider>());

        // 2. Paved stone courtyard plaza around the house
        GameObject plaza = GameObject.CreatePrimitive(PrimitiveType.Cube);
        plaza.name = "Courtyard_Plaza";
        plaza.transform.SetParent(courtyard.transform, false);
        plaza.transform.position = new Vector3(0f, courtyardGroundY - 0.08f, 2f);
        plaza.transform.localScale = new Vector3(34f, 0.16f, 34f);
        plaza.GetComponent<Renderer>().sharedMaterial = _courtyardStoneMat;
        AddTeleportationArea(plaza, plaza.GetComponent<Collider>());

        // 3. Stone walkway leading from entrance step into front yard
        GameObject walkway = GameObject.CreatePrimitive(PrimitiveType.Cube);
        walkway.name = "Courtyard_Walkway";
        walkway.transform.SetParent(courtyard.transform, false);
        walkway.transform.position = new Vector3(0f, courtyardGroundY + 0.006f, -8.8f);
        walkway.transform.localScale = new Vector3(3.4f, 0.016f, 7.6f);
        walkway.GetComponent<Renderer>().sharedMaterial = _walkwayStoneMat;
        AddTeleportationArea(walkway, walkway.GetComponent<Collider>());

        // 4. Low stone curb bordering the paved plaza
        GameObject curbs = new GameObject("Courtyard_Curbs");
        curbs.transform.SetParent(courtyard.transform, false);
        CreateBox(curbs.transform, "Curb_North", new Vector3(0f, courtyardGroundY + 0.04f, 19.0f), new Vector3(34.3f, 0.10f, 0.30f), _plinthStoneMat, true);
        CreateBox(curbs.transform, "Curb_South", new Vector3(0f, courtyardGroundY + 0.04f, -15.0f), new Vector3(34.3f, 0.10f, 0.30f), _plinthStoneMat, true);
        CreateBox(curbs.transform, "Curb_East", new Vector3(17.0f, courtyardGroundY + 0.04f, 2.0f), new Vector3(0.30f, 0.10f, 34.0f), _plinthStoneMat, true);
        CreateBox(curbs.transform, "Curb_West", new Vector3(-17.0f, courtyardGroundY + 0.04f, 2.0f), new Vector3(0.30f, 0.10f, 34.0f), _plinthStoneMat, true);

        // 5. Wooden perimeter fence enclosing the outer yard
        BuildWoodenFence(courtyard.transform, -25f, 25f, -23f, 27f);

        // 6. Decorative garden trees around the outer lawn
        GameObject treesRoot = new GameObject("Courtyard_Trees");
        treesRoot.transform.SetParent(courtyard.transform, false);
        Vector3[] treePositions = new Vector3[]
        {
            new Vector3(-20.5f, courtyardGroundY - 0.02f, -18.0f),
            new Vector3( 20.5f, courtyardGroundY - 0.02f, -18.0f),
            new Vector3(-21.0f, courtyardGroundY - 0.02f,  -4.0f),
            new Vector3( 21.0f, courtyardGroundY - 0.02f,  -4.0f),
            new Vector3(-21.0f, courtyardGroundY - 0.02f,  10.0f),
            new Vector3( 21.0f, courtyardGroundY - 0.02f,  10.0f),
            new Vector3(-18.5f, courtyardGroundY - 0.02f,  22.0f),
            new Vector3( 18.5f, courtyardGroundY - 0.02f,  22.0f),
            new Vector3(  0.0f, courtyardGroundY - 0.02f,  23.0f)
        };
        for (int i = 0; i < treePositions.Length; i++)
        {
            CreateStylizedTree(treesRoot.transform, $"Garden_Tree_{i + 1}", treePositions[i], 0.9f + (i % 3) * 0.18f);
        }
    }

    private void BuildWoodenFence(Transform parent, float minX, float maxX, float minZ, float maxZ)
    {
        GameObject fenceRoot = new GameObject("Courtyard_Fence");
        fenceRoot.transform.SetParent(parent, false);

        float baseY = courtyardGroundY - 0.02f;
        float postHeight = 1.15f;
        float spacing = 3.125f;

        // Horizontal rails (2 levels) along all 4 sides
        float[] railHeights = { 0.38f, 0.88f };
        float widthX = maxX - minX;
        float depthZ = maxZ - minZ;
        float centerX = (minX + maxX) * 0.5f;
        float centerZ = (minZ + maxZ) * 0.5f;

        foreach (float rh in railHeights)
        {
            CreateBox(fenceRoot.transform, $"Rail_South_{rh:F2}", new Vector3(centerX, baseY + rh, minZ), new Vector3(widthX, 0.08f, 0.06f), _woodPostMat, false);
            CreateBox(fenceRoot.transform, $"Rail_North_{rh:F2}", new Vector3(centerX, baseY + rh, maxZ), new Vector3(widthX, 0.08f, 0.06f), _woodPostMat, false);
            CreateBox(fenceRoot.transform, $"Rail_West_{rh:F2}", new Vector3(minX, baseY + rh, centerZ), new Vector3(0.06f, 0.08f, depthZ), _woodPostMat, false);
            CreateBox(fenceRoot.transform, $"Rail_East_{rh:F2}", new Vector3(maxX, baseY + rh, centerZ), new Vector3(0.06f, 0.08f, depthZ), _woodPostMat, false);
        }

        // Invisible boundary colliders along the 4 fence sides
        CreateInvisibleBarrier(fenceRoot.transform, "FenceCollider_South", new Vector3(centerX, baseY + postHeight * 0.5f, minZ), new Vector3(widthX, postHeight, 0.25f));
        CreateInvisibleBarrier(fenceRoot.transform, "FenceCollider_North", new Vector3(centerX, baseY + postHeight * 0.5f, maxZ), new Vector3(widthX, postHeight, 0.25f));
        CreateInvisibleBarrier(fenceRoot.transform, "FenceCollider_West", new Vector3(minX, baseY + postHeight * 0.5f, centerZ), new Vector3(0.25f, postHeight, depthZ));
        CreateInvisibleBarrier(fenceRoot.transform, "FenceCollider_East", new Vector3(maxX, baseY + postHeight * 0.5f, centerZ), new Vector3(0.25f, postHeight, depthZ));

        // Vertical wooden fence posts
        int countX = Mathf.RoundToInt(widthX / spacing);
        for (int i = 0; i <= countX; i++)
        {
            float x = Mathf.Lerp(minX, maxX, (float)i / countX);
            CreateBox(fenceRoot.transform, $"FencePost_S_{i}", new Vector3(x, baseY + postHeight * 0.5f, minZ), new Vector3(0.12f, postHeight, 0.12f), _woodDarkMat, false);
            CreateBox(fenceRoot.transform, $"FencePost_N_{i}", new Vector3(x, baseY + postHeight * 0.5f, maxZ), new Vector3(0.12f, postHeight, 0.12f), _woodDarkMat, false);
        }

        int countZ = Mathf.RoundToInt(depthZ / spacing);
        for (int i = 1; i < countZ; i++)
        {
            float z = Mathf.Lerp(minZ, maxZ, (float)i / countZ);
            CreateBox(fenceRoot.transform, $"FencePost_W_{i}", new Vector3(minX, baseY + postHeight * 0.5f, z), new Vector3(0.12f, postHeight, 0.12f), _woodDarkMat, false);
            CreateBox(fenceRoot.transform, $"FencePost_E_{i}", new Vector3(maxX, baseY + postHeight * 0.5f, z), new Vector3(0.12f, postHeight, 0.12f), _woodDarkMat, false);
        }
    }

    private void CreateStylizedTree(Transform parent, string treeName, Vector3 basePos, float scale)
    {
        GameObject tree = new GameObject(treeName);
        tree.transform.SetParent(parent, false);
        tree.transform.position = basePos;

        float trunkHeight = 2.2f * scale;
        GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        trunk.name = "Trunk";
        trunk.transform.SetParent(tree.transform, false);
        trunk.transform.localPosition = new Vector3(0f, trunkHeight * 0.5f, 0f);
        trunk.transform.localScale = new Vector3(0.32f * scale, trunkHeight * 0.5f, 0.32f * scale);
        trunk.GetComponent<Renderer>().sharedMaterial = _woodDarkMat;

        // Layered rounded canopy
        Vector3[] canopyOffsets =
        {
            new Vector3(0f, trunkHeight + 0.65f * scale, 0f),
            new Vector3(0.55f * scale, trunkHeight + 0.35f * scale, 0.25f * scale),
            new Vector3(-0.50f * scale, trunkHeight + 0.40f * scale, -0.20f * scale),
            new Vector3(0.05f * scale, trunkHeight + 1.30f * scale, -0.05f * scale)
        };
        float[] canopyRadii = { 1.65f, 1.20f, 1.25f, 1.15f };

        for (int i = 0; i < canopyOffsets.Length; i++)
        {
            GameObject leaves = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            leaves.name = $"Canopy_{i + 1}";
            leaves.transform.SetParent(tree.transform, false);
            leaves.transform.localPosition = canopyOffsets[i];
            float d = canopyRadii[i] * scale;
            leaves.transform.localScale = new Vector3(d, d * 0.85f, d);
            leaves.GetComponent<Renderer>().sharedMaterial = _foliageMat;
            DestroyImmediate(leaves.GetComponent<Collider>());
        }
    }

    private void BuildGroup1WoodenSign()
    {
        ClearChild("Courtyard_Group1_Sign");

        GameObject signRoot = new GameObject("Courtyard_Group1_Sign");
        signRoot.transform.SetParent(transform, false);
        signRoot.transform.position = group1SignPosition;
        signRoot.transform.rotation = Quaternion.Euler(0f, group1SignYaw, 0f);

        // Stone base plinth for the wooden-post letters
        float plinthHeight = 0.24f;
        GameObject plinth = GameObject.CreatePrimitive(PrimitiveType.Cube);
        plinth.name = "Sign_Plinth";
        plinth.transform.SetParent(signRoot.transform, false);
        plinth.transform.localPosition = new Vector3(0f, plinthHeight * 0.5f, 0f);
        plinth.transform.localScale = new Vector3(9.0f, plinthHeight, 1.05f);
        plinth.GetComponent<Renderer>().sharedMaterial = _plinthStoneMat;

        // Wooden base beam running along the top of the plinth
        GameObject baseBeam = GameObject.CreatePrimitive(PrimitiveType.Cube);
        baseBeam.name = "Sign_WoodBaseBeam";
        baseBeam.transform.SetParent(signRoot.transform, false);
        baseBeam.transform.localPosition = new Vector3(0f, plinthHeight + 0.045f, 0f);
        baseBeam.transform.localScale = new Vector3(8.5f, 0.09f, 0.30f);
        baseBeam.GetComponent<Renderer>().sharedMaterial = _woodDarkMat;
        DestroyImmediate(baseBeam.GetComponent<Collider>());

        float yBase = plinthHeight + 0.09f;
        float r = Mathf.Max(0.04f, woodPostRadius);

        // Total width of "Group1":
        // G(1.10) + 0.45 + r(0.80) + 0.40 + o(0.95) + 0.40 + u(0.95) + 0.40 + p(0.95) + 0.50 + 1(0.80) = 7.70m
        float cursorX = -3.85f;

        // Letter 'G' (1.10 x 2.00)
        GameObject letterG = CreateLetterGroup(signRoot.transform, "Letter_G", cursorX, yBase);
        AddWoodPost(letterG.transform, new Vector3(0f, 0f, 0f), new Vector3(0f, 2.0f, 0f), r);
        AddWoodPost(letterG.transform, new Vector3(0f, 2.0f, 0f), new Vector3(1.10f, 2.0f, 0f), r);
        AddWoodPost(letterG.transform, new Vector3(0f, 0f, 0f), new Vector3(1.10f, 0f, 0f), r);
        AddWoodPost(letterG.transform, new Vector3(1.10f, 0f, 0f), new Vector3(1.10f, 1.0f, 0f), r);
        AddWoodPost(letterG.transform, new Vector3(0.55f, 1.0f, 0f), new Vector3(1.10f, 1.0f, 0f), r);
        cursorX += 1.10f + 0.45f;

        // Letter 'r' (0.80 x 1.35)
        GameObject letterR = CreateLetterGroup(signRoot.transform, "Letter_r", cursorX, yBase);
        AddWoodPost(letterR.transform, new Vector3(0f, 0f, 0f), new Vector3(0f, 1.35f, 0f), r);
        AddWoodPost(letterR.transform, new Vector3(0f, 1.05f, 0f), new Vector3(0.35f, 1.35f, 0f), r);
        AddWoodPost(letterR.transform, new Vector3(0.35f, 1.35f, 0f), new Vector3(0.80f, 1.35f, 0f), r);
        AddWoodPost(letterR.transform, new Vector3(0.80f, 1.35f, 0f), new Vector3(0.80f, 1.12f, 0f), r);
        cursorX += 0.80f + 0.40f;

        // Letter 'o' (0.95 x 1.35)
        GameObject letterO = CreateLetterGroup(signRoot.transform, "Letter_o", cursorX, yBase);
        AddWoodPost(letterO.transform, new Vector3(0f, 0f, 0f), new Vector3(0f, 1.35f, 0f), r);
        AddWoodPost(letterO.transform, new Vector3(0.95f, 0f, 0f), new Vector3(0.95f, 1.35f, 0f), r);
        AddWoodPost(letterO.transform, new Vector3(0f, 1.35f, 0f), new Vector3(0.95f, 1.35f, 0f), r);
        AddWoodPost(letterO.transform, new Vector3(0f, 0f, 0f), new Vector3(0.95f, 0f, 0f), r);
        cursorX += 0.95f + 0.40f;

        // Letter 'u' (0.95 x 1.35)
        GameObject letterU = CreateLetterGroup(signRoot.transform, "Letter_u", cursorX, yBase);
        AddWoodPost(letterU.transform, new Vector3(0f, 0f, 0f), new Vector3(0f, 1.35f, 0f), r);
        AddWoodPost(letterU.transform, new Vector3(0.95f, 0f, 0f), new Vector3(0.95f, 1.35f, 0f), r);
        AddWoodPost(letterU.transform, new Vector3(0f, 0f, 0f), new Vector3(0.95f, 0f, 0f), r);
        cursorX += 0.95f + 0.40f;

        // Letter 'p' (0.95 x 1.55, grounded on base beam)
        GameObject letterP = CreateLetterGroup(signRoot.transform, "Letter_p", cursorX, yBase);
        AddWoodPost(letterP.transform, new Vector3(0f, 0f, 0f), new Vector3(0f, 1.55f, 0f), r);
        AddWoodPost(letterP.transform, new Vector3(0f, 1.55f, 0f), new Vector3(0.95f, 1.55f, 0f), r);
        AddWoodPost(letterP.transform, new Vector3(0.95f, 0.68f, 0f), new Vector3(0.95f, 1.55f, 0f), r);
        AddWoodPost(letterP.transform, new Vector3(0f, 0.68f, 0f), new Vector3(0.95f, 0.68f, 0f), r);
        cursorX += 0.95f + 0.50f;

        // Digit '1' (0.80 x 2.00)
        GameObject digit1 = CreateLetterGroup(signRoot.transform, "Digit_1", cursorX, yBase);
        AddWoodPost(digit1.transform, new Vector3(0.40f, 0f, 0f), new Vector3(0.40f, 2.0f, 0f), r);
        AddWoodPost(digit1.transform, new Vector3(0.0f, 1.58f, 0f), new Vector3(0.40f, 2.0f, 0f), r);
        AddWoodPost(digit1.transform, new Vector3(0.0f, 0f, 0f), new Vector3(0.80f, 0f, 0f), r);
    }

    private GameObject CreateLetterGroup(Transform parent, string name, float startX, float baseY)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(startX, baseY, 0f);
        return go;
    }

    private void AddWoodPost(Transform parent, Vector3 start, Vector3 end, float postRadius)
    {
        Vector3 delta = end - start;
        float length = delta.magnitude;
        if (length < 0.001f)
            return;

        GameObject post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        post.name = "WoodPost";
        post.transform.SetParent(parent, false);
        post.transform.localPosition = (start + end) * 0.5f;
        post.transform.localRotation = Quaternion.FromToRotation(Vector3.up, delta.normalized);
        post.transform.localScale = new Vector3(postRadius * 2f, length * 0.5f, postRadius * 2f);
        post.GetComponent<Renderer>().sharedMaterial = _woodPostMat;

        // Rounded wooden joint caps at both ends so corners connect seamlessly
        CreateWoodJointCap(parent, start, postRadius);
        CreateWoodJointCap(parent, end, postRadius);
    }

    private void CreateWoodJointCap(Transform parent, Vector3 localPos, float postRadius)
    {
        GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        cap.name = "WoodJoint";
        cap.transform.SetParent(parent, false);
        cap.transform.localPosition = localPos;
        float d = postRadius * 2.04f;
        cap.transform.localScale = new Vector3(d, d, d);
        cap.GetComponent<Renderer>().sharedMaterial = _woodDarkMat;
        DestroyImmediate(cap.GetComponent<Collider>());
    }

    private void CreateBox(Transform parent, string name, Vector3 worldPos, Vector3 scale, Material mat, bool keepCollider)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, false);
        box.transform.position = worldPos;
        box.transform.localScale = scale;
        box.GetComponent<Renderer>().sharedMaterial = mat;
        if (!keepCollider)
            DestroyImmediate(box.GetComponent<Collider>());
    }

    private void CreateInvisibleBarrier(Transform parent, string name, Vector3 worldPos, Vector3 size)
    {
        GameObject barrier = new GameObject(name);
        barrier.transform.SetParent(parent, false);
        barrier.transform.position = worldPos;
        BoxCollider col = barrier.AddComponent<BoxCollider>();
        col.size = size;
    }
}
