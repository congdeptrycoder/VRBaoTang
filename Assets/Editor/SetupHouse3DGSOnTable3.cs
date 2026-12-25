using System.IO;
using GaussianSplatting.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Nhom1.EditorTools
{
    public static class SetupHouse3DGSOnTable3
    {
        private const string SourcePlyRelative = "Assets/Models/3dgs/house_cleaned.ply";
        private const string StreamingRelative = "3DGS/house_cleaned/house_cleaned.ply";
        private const string PrefabPath = "Assets/Prefabs/3DGS/house_cleaned.prefab";
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string TableName = "Model_Top_3";
        private const string InstanceName = "House_3DGS_Table3";

        // Kích thước thực của house_cleaned.ply (từ các splat hiển thị, opacity logit > -1):
        // X: [-1.400, 1.763] (width 3.163, center 0.182)
        // Y: [ 0.498, 2.745] (height 2.247, center 1.622, trục Y hướng xuống kiểu COLMAP)
        // Z: [-0.803, 0.980] (depth 1.783, center 0.089)
        // Sau khi xoay Euler(180, 0, 0) để dựng thẳng đứng (không dùng scale âm) và thu nhỏ 0.45 lần:
        // Kích thước hiển thị: 1.42m x 1.01m x 0.80m (vừa gọn trên mặt bàn 1.8m x 1.8m)
        private const float ModelScale = 0.45f;
        private static readonly Vector3 SplatLocalEuler = new Vector3(180f, 0f, 0f);
        private static readonly Vector3 SplatLocalOffset = new Vector3(-0.082f, 0.730f, 0.040f);
        private static readonly Vector3 ExhibitColliderSize = new Vector3(1.42f, 1.01f, 0.80f);

        [MenuItem("Tools/3DGS/3. Setup & Place house_cleaned on Model_Top_3", false, 3)]
        public static void RunMenu()
        {
            ExecuteInternal(interactive: true);
        }

        // Entry point for Unity batchmode (-executeMethod)
        public static void RunBatch()
        {
            ExecuteInternal(interactive: false);
        }

        private static void ExecuteInternal(bool interactive)
        {
            EnsureStreamingCopy();
            GameObject prefab = BuildOrUpdatePrefab();
            PlaceInSampleScene(prefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[House3DGS Setup] Hoàn tất! Prefab='{PrefabPath}', Scene='{ScenePath}', Table='{TableName}', Instance='{InstanceName}'.");

            if (interactive)
            {
                EditorUtility.DisplayDialog(
                    "Hoàn tất thêm mô hình 3DGS",
                    $"Đã tạo prefab '{PrefabPath}' và đặt lên trên bàn '{TableName}' trong '{ScenePath}' với đầy đủ tương tác (nhấc, chạm, di chuyển, xoay, xem thông tin).",
                    "OK"
                );
            }
        }

        private static void EnsureStreamingCopy()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string src = Path.Combine(projectRoot, SourcePlyRelative);
            string dst = Path.Combine(Application.streamingAssetsPath, StreamingRelative);

            if (!File.Exists(src))
                throw new FileNotFoundException($"Không tìm thấy file nguồn: {src}");

            string dstDir = Path.GetDirectoryName(dst);
            if (!string.IsNullOrEmpty(dstDir))
                Directory.CreateDirectory(dstDir);

            bool needCopy = !File.Exists(dst) || new FileInfo(src).Length != new FileInfo(dst).Length;
            if (needCopy)
            {
                File.Copy(src, dst, overwrite: true);
                Debug.Log($"[House3DGS Setup] Đã copy {src} -> {dst}");
            }
        }

        private static GameObject BuildOrUpdatePrefab()
        {
            EnsureAssetFolderExists("Assets/Prefabs");
            EnsureAssetFolderExists("Assets/Prefabs/3DGS");

            Font montserratFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Montserrat-Regular.ttf");

            GameObject root = new GameObject("house_cleaned");
            try
            {
                BoxCollider box = root.AddComponent<BoxCollider>();
                box.center = Vector3.zero;
                box.size = ExhibitColliderSize;

                Rigidbody rb = root.AddComponent<Rigidbody>();
                rb.mass = 1.5f;
                rb.linearDamping = 1.5f;
                rb.angularDamping = 2.5f;
                rb.useGravity = true;
                rb.isKinematic = false;
                rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                rb.interpolation = RigidbodyInterpolation.Interpolate;

                XRGrabInteractable grab = root.AddComponent<XRGrabInteractable>();
                grab.colliders.Add(box);
                grab.useDynamicAttach = true;
                grab.matchAttachPosition = true;
                grab.matchAttachRotation = true;
                grab.trackPosition = true;
                grab.trackRotation = true;
                grab.trackScale = true;
                grab.smoothPosition = true;
                grab.smoothPositionAmount = 12f;
                grab.smoothRotation = true;
                grab.smoothRotationAmount = 12f;
                grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
                grab.velocityDamping = 1f;
                grab.velocityScale = 1f;
                grab.angularVelocityDamping = 1f;
                grab.angularVelocityScale = 1f;
                grab.selectMode = InteractableSelectMode.Multiple;
                grab.throwOnDetach = false;
                grab.forceGravityOnDetach = true;

                // Model 3DGS đặt làm con để xoay dựng đứng (Euler 180,0,0) mà không ảnh hưởng collider/physics gốc
                GameObject splatObj = new GameObject("SplatModel");
                splatObj.transform.SetParent(root.transform, false);
                splatObj.transform.localPosition = SplatLocalOffset;
                splatObj.transform.localRotation = Quaternion.Euler(SplatLocalEuler);
                splatObj.transform.localScale = Vector3.one * ModelScale;

                GaussianSplatRenderer gsRenderer = splatObj.AddComponent<GaussianSplatRenderer>();
                gsRenderer.m_SourcePath = StreamingRelative;
                gsRenderer.m_SplatScale = 1f;
                gsRenderer.m_OpacityScale = 1f;
                gsRenderer.m_SHOrder = 3;

                GaussianSplatGrabbableExhibit exhibit = root.AddComponent<GaussianSplatGrabbableExhibit>();
                exhibit.splatRenderer = gsRenderer;
                if (montserratFont != null)
                    exhibit.uiFont = montserratFont;

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                if (saved == null)
                    throw new System.Exception($"Không thể lưu prefab tại {PrefabPath}");

                Debug.Log($"[House3DGS Setup] Đã lưu prefab tại {PrefabPath}");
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

            // Tính chính xác mặt trên của bàn Model_Top_3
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

            // Xóa instance cũ nếu đã từng đặt để tránh trùng
            GameObject existing = GameObject.Find(InstanceName);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing);
            }

            // Đặt làm sibling của Model_Top_3 (dưới Museum_Layout/Models) để giữ scale (1,1,1) đồng nhất,
            // tránh bị méo/lệch do Model_Top_3 có scale không đều (1.8, 0.8, 1.8).
            Transform parent = table.transform.parent;
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            instance.name = InstanceName;
            if (parent != null)
                instance.transform.SetParent(parent, worldPositionStays: true);

            float halfHeight = ExhibitColliderSize.y * 0.5f;
            Vector3 spawnPos = new Vector3(tableCenter.x, tableTopY + halfHeight + 0.002f, tableCenter.z);
            instance.transform.SetPositionAndRotation(spawnPos, Quaternion.identity);
            instance.transform.localScale = Vector3.one;

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new System.Exception($"Không thể lưu scene: {ScenePath}");

            Debug.Log($"[House3DGS Setup] Đã đặt '{InstanceName}' tại {spawnPos} (mặt bàn Y={tableTopY:F3}).");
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
