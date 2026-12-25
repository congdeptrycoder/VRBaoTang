using System.IO;
using GaussianSplatting.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Nhom1.EditorTools
{
    public static class SetupRongThapOnTable2
    {
        private const string SourceFolderRelative = "Assets/Models/3dgs/rong_thap";
        private const string StreamingSubFolder = "3DGS/rong_thap";
        private const string PrefabPath = "Assets/Prefabs/3DGS/rong_thap.prefab";
        private const string PhysicsMatPath = "Assets/Materials/Physics/Mat_Physics_MaiRoof.physicMaterial";
        private const string ThanPhysicsMatPath = "Assets/Materials/Physics/Mat_Physics_ThanBody.physicMaterial";
        private const string RoofColliderMeshPath = "Assets/Prefabs/3DGS/MaiRoofCollider.asset";
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string TableName = "Model_Top_2";
        private const string InstanceName = "RongThap_3DGS_Table2";

        // Tỉ lệ hiển thị vừa gọn trên mặt bàn 1.8m x 1.8m (cao ~1.36m, trần cao 3.50m)
        private const float ModelScale = 0.45f;

        // Gốc Splat chung trong không gian lắp ráp (đã lật Euler(180,0,0) để trục Y hướng lên,
        // chân cột nằm sát mặt bàn Y=0, tâm ngang nằm ở X=0, Z=0):
        //   centerXZ_upright = (-0.1331, -0.4046), baseY_upright = -1.6529
        private static readonly Vector3 SplatRootLocalPos = new Vector3(0.0599f, 0.7438f, 0.1821f);
        private static readonly Vector3 UprightFlipEuler = new Vector3(180f, 0f, 0f);

        // Phép quay chính xác tuyệt đối (sai số ICP = 0.000000) đưa rong_thap.ply về trùng khớp mai.ply + than.ply
        // trong không gian tọa độ PLY gốc (thuần xoay, t = 0, scale = 1):
        private static readonly Quaternion RongThapToMaiThanRot = new Quaternion(0.0031342f, -0.2893788f, 0.0008595f, 0.9572092f);

        // Tâm & kích thước từng bộ phận trong không gian lắp ráp (ModelScale = 0.45f)
        private static readonly Vector3 MaiPivotLocalPos = new Vector3(0.0120f, 0.8849f, 0.0015f);
        private static readonly Vector3 MaiSize = new Vector3(0.748f, 0.958f, 1.228f);

        private static readonly Vector3 ThanPivotLocalPos = new Vector3(-0.0398f, 0.2469f, 0.0120f);
        private static readonly Vector3 ThanSize = new Vector3(0.771f, 0.494f, 1.120f);

        [MenuItem("Tools/3DGS/4. Setup & Place rong_thap on Model_Top_2", false, 4)]
        public static void RunMenu()
        {
            ExecuteInternal(interactive: true);
        }

        public static void RunBatch()
        {
            ExecuteInternal(interactive: false);
        }

        private static void ExecuteInternal(bool interactive)
        {
            EnsureStreamingCopies();
            PhysicsMaterial bounceMat = CreateOrUpdateBounceMaterial();
            PhysicsMaterial thanBounceMat = CreateOrUpdateThanBounceMaterial();
            Mesh roofMesh = CreateOrUpdateGableColliderMesh();
            GameObject prefab = BuildOrUpdatePrefab(bounceMat, thanBounceMat, roofMesh);
            PlaceInSampleScene(prefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[RongThap Setup] Hoàn tất! Prefab='{PrefabPath}', Scene='{ScenePath}', Table='{TableName}', Instance='{InstanceName}'.");

            if (interactive)
            {
                EditorUtility.DisplayDialog(
                    "Hoàn tất thêm Nhà Rông thấp 3DGS",
                    $"Đã căn chỉnh chính xác rong_thap với mai & than, tạo prefab '{PrefabPath}' " +
                    $"và đặt lên trên bàn '{TableName}' trong '{ScenePath}'.\n\n" +
                    $"• Nhấc/kéo mái: ẩn rong_thap ngay lập tức\n" +
                    $"• Thả mái: vật cứng rơi xuống bàn → bật ra → rơi xuống sàn\n" +
                    $"• Phím R: đặt lại vị trí • Phím T: ẩn/hiện rong_thap • Click: xem thông tin",
                    "OK"
                );
            }
        }

        private static void EnsureStreamingCopies()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string srcDir = Path.Combine(projectRoot, SourceFolderRelative);
            string dstDir = Path.Combine(Application.streamingAssetsPath, StreamingSubFolder);
            Directory.CreateDirectory(dstDir);

            string[] files = { "mai.ply", "than.ply", "rong_thap.ply" };
            foreach (string fn in files)
            {
                string src = Path.Combine(srcDir, fn);
                string dst = Path.Combine(dstDir, fn);
                if (!File.Exists(src))
                    throw new FileNotFoundException($"Không tìm thấy file nguồn: {src}");

                if (!File.Exists(dst) || new FileInfo(src).Length != new FileInfo(dst).Length)
                {
                    File.Copy(src, dst, overwrite: true);
                    Debug.Log($"[RongThap Setup] Đã copy {fn} -> {dst}");
                }
            }
        }

        private static PhysicsMaterial CreateOrUpdateBounceMaterial()
        {
            EnsureAssetFolderExists("Assets/Materials");
            EnsureAssetFolderExists("Assets/Materials/Physics");

            PhysicsMaterial mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(PhysicsMatPath);
            if (mat == null)
            {
                mat = new PhysicsMaterial("Mat_Physics_MaiRoof");
                AssetDatabase.CreateAsset(mat, PhysicsMatPath);
            }

            mat.bounciness = 0.72f;
            mat.dynamicFriction = 0.25f;
            mat.staticFriction = 0.30f;
            mat.bounceCombine = PhysicsMaterialCombine.Maximum;
            mat.frictionCombine = PhysicsMaterialCombine.Average;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static PhysicsMaterial CreateOrUpdateThanBounceMaterial()
        {
            EnsureAssetFolderExists("Assets/Materials");
            EnsureAssetFolderExists("Assets/Materials/Physics");

            PhysicsMaterial mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(ThanPhysicsMatPath);
            if (mat == null)
            {
                mat = new PhysicsMaterial("Mat_Physics_ThanBody");
                AssetDatabase.CreateAsset(mat, ThanPhysicsMatPath);
            }

            mat.bounciness = 0.48f;
            mat.dynamicFriction = 0.35f;
            mat.staticFriction = 0.40f;
            mat.bounceCombine = PhysicsMaterialCombine.Maximum;
            mat.frictionCombine = PhysicsMaterialCombine.Average;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Mesh CreateOrUpdateGableColliderMesh()
        {
            EnsureAssetFolderExists("Assets/Prefabs");
            EnsureAssetFolderExists("Assets/Prefabs/3DGS");

            // Tạo hình lăng trụ mái nhà Rông (đáy rộng, nóc hẹp) để va chạm vật cứng có độ nghiêng và bật tự nhiên
            float hx = MaiSize.x * 0.5f;
            float hy = MaiSize.y * 0.5f;
            float hz = MaiSize.z * 0.5f;
            float ridgeHalfX = hx * 0.14f;
            float shoulderY = hy * 0.12f;

            Vector3[] verts =
            {
                // Mặt trước (-Z)
                new Vector3(-hx, -hy, -hz),
                new Vector3( hx, -hy, -hz),
                new Vector3( hx * 0.72f, shoulderY, -hz),
                new Vector3( ridgeHalfX, hy, -hz * 0.86f),
                new Vector3(-ridgeHalfX, hy, -hz * 0.86f),
                new Vector3(-hx * 0.72f, shoulderY, -hz),
                // Mặt sau (+Z)
                new Vector3(-hx, -hy,  hz),
                new Vector3( hx, -hy,  hz),
                new Vector3( hx * 0.72f, shoulderY,  hz),
                new Vector3( ridgeHalfX, hy,  hz * 0.86f),
                new Vector3(-ridgeHalfX, hy,  hz * 0.86f),
                new Vector3(-hx * 0.72f, shoulderY,  hz),
            };

            int[] tris =
            {
                // Front cap (-Z)
                0, 5, 1,  1, 5, 2,  5, 4, 2,  2, 4, 3,
                // Back cap (+Z)
                6, 7, 11, 7, 8, 11, 11, 8, 10, 8, 9, 10,
                // Bottom
                0, 1, 7,  0, 7, 6,
                // Right lower slope
                1, 2, 8,  1, 8, 7,
                // Right upper slope
                2, 3, 9,  2, 9, 8,
                // Ridge top
                3, 4, 10, 3, 10, 9,
                // Left upper slope
                4, 5, 11, 4, 11, 10,
                // Left lower slope
                5, 0, 6,  5, 6, 11
            };

            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(RoofColliderMeshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "MaiRoofCollider" };
                mesh.vertices = verts;
                mesh.triangles = tris;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, RoofColliderMeshPath);
            }
            else
            {
                mesh.Clear();
                mesh.vertices = verts;
                mesh.triangles = tris;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                EditorUtility.SetDirty(mesh);
            }

            return mesh;
        }

        private static GameObject BuildOrUpdatePrefab(PhysicsMaterial bounceMat, PhysicsMaterial thanBounceMat, Mesh roofMesh)
        {
            EnsureAssetFolderExists("Assets/Prefabs");
            EnsureAssetFolderExists("Assets/Prefabs/3DGS");

            Font montserratFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Montserrat-Regular.ttf");

            GameObject root = new GameObject("rong_thap");
            try
            {
                RongThapAssemblyController assembly = root.AddComponent<RongThapAssemblyController>();
                if (montserratFont != null)
                    assembly.uiFont = montserratFont;

                // 1) RongThap_Full (tổng thể — đã căn chỉnh chính xác góc chiếu về trùng mai + than)
                GameObject fullFrame = new GameObject("RongThap_Full");
                fullFrame.transform.SetParent(root.transform, false);
                fullFrame.transform.localPosition = SplatRootLocalPos;
                fullFrame.transform.localRotation = Quaternion.Euler(UprightFlipEuler);
                fullFrame.transform.localScale = Vector3.one * ModelScale;

                GameObject fullSplat = new GameObject("RongThap_SplatModel");
                fullSplat.transform.SetParent(fullFrame.transform, false);
                fullSplat.transform.localPosition = Vector3.zero;
                fullSplat.transform.localRotation = RongThapToMaiThanRot;
                fullSplat.transform.localScale = Vector3.one;

                GaussianSplatRenderer rongRenderer = fullSplat.AddComponent<GaussianSplatRenderer>();
                rongRenderer.m_SourcePath = $"{StreamingSubFolder}/rong_thap.ply";
                rongRenderer.m_SplatScale = 1f;
                rongRenderer.m_OpacityScale = 1f;
                rongRenderer.m_SHOrder = 3;

                // 2) Mai_Roof (tách rời, có vật lý vật cứng rơi xuống bàn -> bật ra -> rơi xuống sàn)
                GameObject maiObj = new GameObject("Mai_Roof");
                maiObj.transform.SetParent(root.transform, false);
                maiObj.transform.localPosition = MaiPivotLocalPos;
                maiObj.transform.localRotation = Quaternion.identity;
                maiObj.transform.localScale = Vector3.one;

                MeshCollider maiCol = maiObj.AddComponent<MeshCollider>();
                maiCol.sharedMesh = roofMesh;
                maiCol.convex = true;
                maiCol.sharedMaterial = bounceMat;

                Rigidbody maiRb = maiObj.AddComponent<Rigidbody>();
                maiRb.mass = 1.6f;
                maiRb.linearDamping = 0.08f;
                maiRb.angularDamping = 0.25f;
                maiRb.useGravity = false;
                maiRb.isKinematic = true;
                maiRb.interpolation = RigidbodyInterpolation.Interpolate;
                maiRb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

                XRGrabInteractable maiGrab = maiObj.AddComponent<XRGrabInteractable>();
                maiGrab.colliders.Add(maiCol);
                maiGrab.useDynamicAttach = true;
                maiGrab.matchAttachPosition = true;
                maiGrab.matchAttachRotation = true;
                maiGrab.trackPosition = true;
                maiGrab.trackRotation = true;
                maiGrab.trackScale = true;
                maiGrab.smoothPosition = true;
                maiGrab.smoothPositionAmount = 14f;
                maiGrab.smoothRotation = true;
                maiGrab.smoothRotationAmount = 14f;
                maiGrab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
                maiGrab.velocityDamping = 1f;
                maiGrab.velocityScale = 1f;
                maiGrab.angularVelocityDamping = 1f;
                maiGrab.angularVelocityScale = 1f;
                maiGrab.selectMode = InteractableSelectMode.Multiple;
                maiGrab.throwOnDetach = true;
                maiGrab.forceGravityOnDetach = true;

                GameObject maiSplat = new GameObject("Mai_SplatModel");
                maiSplat.transform.SetParent(maiObj.transform, false);
                maiSplat.transform.localPosition = SplatRootLocalPos - MaiPivotLocalPos;
                maiSplat.transform.localRotation = Quaternion.Euler(UprightFlipEuler);
                maiSplat.transform.localScale = Vector3.one * ModelScale;

                GaussianSplatRenderer maiRenderer = maiSplat.AddComponent<GaussianSplatRenderer>();
                maiRenderer.m_SourcePath = $"{StreamingSubFolder}/mai.ply";
                maiRenderer.m_SplatScale = 1f;
                maiRenderer.m_OpacityScale = 0f; // Ẩn sẵn khi ở trạng thái lắp ráp (rong_thap đang hiển thị)
                maiRenderer.m_SHOrder = 3;

                RongThapPartInteractable maiPart = maiObj.AddComponent<RongThapPartInteractable>();
                maiPart.partDisplayName = "Mái nhà Rông (mai.ply)";
                maiPart.isRoofWithBouncePhysics = true;
                maiPart.enableTableBounce = true;
                maiPart.partMass = 1.6f;
                maiPart.tableBounceHeightBoost = 1.65f;
                maiPart.tableBounceOutwardSpeed = 1.85f;
                maiPart.tableBounceSpinSpeed = 3.2f;
                maiPart.enableMagnetSnap = true;
                maiPart.magnetPullRadius = 0.56f;
                maiPart.magnetReleaseRadius = 0.48f;
                maiPart.magnetPullStrength = 0.55f;
                maiPart.controller = assembly;
                maiPart.splatRenderer = maiRenderer;
                maiPart.PartCollider = maiCol;
                if (montserratFont != null)
                    maiPart.uiFont = montserratFont;

                // 3) Than_Body (phần thân & cột sàn — có thể chạm, nhấc/thả rơi, hút nhẹ về bàn Model_Top_2)
                GameObject thanObj = new GameObject("Than_Body");
                thanObj.transform.SetParent(root.transform, false);
                thanObj.transform.localPosition = ThanPivotLocalPos;
                thanObj.transform.localRotation = Quaternion.identity;
                thanObj.transform.localScale = Vector3.one;

                BoxCollider thanCol = thanObj.AddComponent<BoxCollider>();
                thanCol.center = Vector3.zero;
                thanCol.size = ThanSize;
                thanCol.sharedMaterial = thanBounceMat;

                Rigidbody thanRb = thanObj.AddComponent<Rigidbody>();
                thanRb.mass = 2.6f;
                thanRb.linearDamping = 0.14f;
                thanRb.angularDamping = 0.35f;
                thanRb.useGravity = false;
                thanRb.isKinematic = true;
                thanRb.interpolation = RigidbodyInterpolation.Interpolate;
                thanRb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

                XRGrabInteractable thanGrab = thanObj.AddComponent<XRGrabInteractable>();
                thanGrab.colliders.Add(thanCol);
                thanGrab.useDynamicAttach = true;
                thanGrab.matchAttachPosition = true;
                thanGrab.matchAttachRotation = true;
                thanGrab.trackPosition = true;
                thanGrab.trackRotation = true;
                thanGrab.trackScale = true;
                thanGrab.smoothPosition = true;
                thanGrab.smoothPositionAmount = 12f;
                thanGrab.smoothRotation = true;
                thanGrab.smoothRotationAmount = 12f;
                thanGrab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
                thanGrab.velocityDamping = 1f;
                thanGrab.velocityScale = 1f;
                thanGrab.angularVelocityDamping = 1f;
                thanGrab.angularVelocityScale = 1f;
                thanGrab.selectMode = InteractableSelectMode.Multiple;
                thanGrab.throwOnDetach = true;
                thanGrab.forceGravityOnDetach = true;

                GameObject thanSplat = new GameObject("Than_SplatModel");
                thanSplat.transform.SetParent(thanObj.transform, false);
                thanSplat.transform.localPosition = SplatRootLocalPos - ThanPivotLocalPos;
                thanSplat.transform.localRotation = Quaternion.Euler(UprightFlipEuler);
                thanSplat.transform.localScale = Vector3.one * ModelScale;

                GaussianSplatRenderer thanRenderer = thanSplat.AddComponent<GaussianSplatRenderer>();
                thanRenderer.m_SourcePath = $"{StreamingSubFolder}/than.ply";
                thanRenderer.m_SplatScale = 1f;
                thanRenderer.m_OpacityScale = 0f; // Ẩn sẵn khi ở trạng thái lắp ráp (rong_thap đang hiển thị)
                thanRenderer.m_SHOrder = 3;

                RongThapPartInteractable thanPart = thanObj.AddComponent<RongThapPartInteractable>();
                thanPart.partDisplayName = "Thân & sàn nhà Rông (than.ply)";
                thanPart.isRoofWithBouncePhysics = false;
                thanPart.enableTableBounce = true;
                thanPart.partMass = 2.6f;
                thanPart.tableBounceHeightBoost = 1.1f;
                thanPart.tableBounceOutwardSpeed = 1.35f;
                thanPart.tableBounceSpinSpeed = 2.1f;
                thanPart.enableMagnetSnap = true;
                thanPart.magnetPullRadius = 0.56f;
                thanPart.magnetReleaseRadius = 0.48f;
                thanPart.magnetPullStrength = 0.55f;
                thanPart.controller = assembly;
                thanPart.splatRenderer = thanRenderer;
                thanPart.PartCollider = thanCol;
                if (montserratFont != null)
                    thanPart.uiFont = montserratFont;

                // Gán tham chiếu cho controller
                assembly.rongThapRenderer = rongRenderer;
                assembly.maiPart = maiPart;
                assembly.thanPart = thanPart;

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                if (saved == null)
                    throw new System.Exception($"Không thể lưu prefab tại {PrefabPath}");

                Debug.Log($"[RongThap Setup] Đã lưu prefab tại {PrefabPath}");
                return saved;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void PlaceInSampleScene(GameObject prefab)
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid())
                throw new System.Exception($"Không thể mở scene: {ScenePath}");

            GameObject table = GameObject.Find(TableName);
            if (table == null)
                throw new System.Exception($"Không tìm thấy bàn '{TableName}' trong {ScenePath}");

            float tableTopY;
            Vector3 tableCenter;
            Collider tableCollider = table.GetComponent<Collider>();
            Renderer tableRenderer = table.GetComponent<Renderer>();
            if (tableCollider != null)
            {
                tableTopY = tableCollider.bounds.max.y;
                tableCenter = tableCollider.bounds.center;
            }
            else if (tableRenderer != null)
            {
                tableTopY = tableRenderer.bounds.max.y;
                tableCenter = tableRenderer.bounds.center;
            }
            else
            {
                tableTopY = table.transform.position.y + table.transform.lossyScale.y * 0.5f;
                tableCenter = table.transform.position;
            }

            GameObject existing = GameObject.Find(InstanceName);
            if (existing != null)
                Undo.DestroyObjectImmediate(existing);

            // Đặt làm sibling dưới Museum_Layout/Models để giữ scale (1,1,1) đồng nhất,
            // tránh méo do Model_Top_2 có scale (1.8, 0.8, 1.8)
            Transform parent = table.transform.parent;
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            instance.name = InstanceName;
            if (parent != null)
                instance.transform.SetParent(parent, worldPositionStays: true);

            // Xoay +93° quanh Y để mặt dài (bề ngang nhà Rông) quay đẹp về phía khách đi vào từ cửa (-Z)
            Vector3 spawnPos = new Vector3(tableCenter.x, tableTopY + 0.002f, tableCenter.z);
            instance.transform.SetPositionAndRotation(spawnPos, Quaternion.Euler(0f, 93f, 0f));
            instance.transform.localScale = Vector3.one;

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new System.Exception($"Không thể lưu scene: {ScenePath}");

            Debug.Log($"[RongThap Setup] Đã đặt '{InstanceName}' tại {spawnPos} (mặt bàn Y={tableTopY:F3}).");
        }

        private static void EnsureAssetFolderExists(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
                return;

            string parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
            string folderName = Path.GetFileName(folderPath);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureAssetFolderExists(parent);

            AssetDatabase.CreateFolder(parent, folderName);
        }
    }
}
