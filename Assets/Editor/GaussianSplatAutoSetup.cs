using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using GaussianSplatting.Runtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Nhom1.EditorTools
{
    public static class GaussianSplatAutoSetup
    {
        private const string SourceRootRelative = "Assets/3DGS Model";
        private const string StreamingSubFolder = "3DGS";
        private const string PrefabOutputFolder = "Assets/Prefabs/3DGS";

        private static readonly string[] RendererAssetPaths =
        {
            "Assets/Settings/PC_Renderer.asset",
            "Assets/Settings/Mobile_Renderer.asset"
        };

        [MenuItem("Tools/3DGS/1. Setup URP & Build All 3DGS Prefabs", false, 1)]
        public static void SetupAll()
        {
            int addedFeatures = EnsureURPFeatures();
            int syncedFiles = SyncCleanPlyFilesToStreamingAssets();
            int createdPrefabs = BuildPrefabsFromStreamingAssets();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log(
                $"[3DGS AutoSetup] Hoan tat! URP Feature them moi: {addedFeatures}, " +
                $"file .ply dong bo: {syncedFiles}, Prefab tao/cap nhat: {createdPrefabs}."
            );

            EditorUtility.DisplayDialog(
                "3DGS Auto Setup Hoàn Tất",
                $"Đã cấu hình xong:\n" +
                $"- URP Renderer Feature thêm mới: {addedFeatures}\n" +
                $"- File .ply sạch đồng bộ vào StreamingAssets: {syncedFiles}\n" +
                $"- Prefab tạo/cập nhật trong {PrefabOutputFolder}: {createdPrefabs}\n\n" +
                $"Bạn có thể kéo Prefab từ '{PrefabOutputFolder}' vào Scene hoặc dùng menu:\n" +
                $"Tools -> 3DGS -> 2. Spawn All 3DGS Prefabs Into Scene",
                "OK"
            );
        }

        [MenuItem("Tools/3DGS/2. Spawn All 3DGS Prefabs Into Scene", false, 2)]
        public static void SpawnAllPrefabsIntoScene()
        {
            if (!AssetDatabase.IsValidFolder(PrefabOutputFolder))
            {
                EditorUtility.DisplayDialog(
                    "Chưa có Prefab 3DGS",
                    "Vui lòng chạy 'Tools -> 3DGS -> 1. Setup URP & Build All 3DGS Prefabs' trước.",
                    "OK"
                );
                return;
            }

            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { PrefabOutputFolder });
            if (guids.Length == 0)
            {
                EditorUtility.DisplayDialog(
                    "Không tìm thấy Prefab",
                    $"Không có Prefab nào trong {PrefabOutputFolder}.",
                    "OK"
                );
                return;
            }

            GameObject lastSpawned = null;
            int spawnedCount = 0;

            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;

                // Tranh spawn trung neu da ton tai trong Scene
                if (GameObject.Find(prefab.name) != null)
                {
                    Debug.Log($"[3DGS AutoSetup] Bo qua '{prefab.name}' vi da ton tai trong Scene.");
                    continue;
                }

                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                instance.transform.position = Vector3.zero;
                Undo.RegisterCreatedObjectUndo(instance, "Spawn 3DGS Prefab");
                lastSpawned = instance;
                spawnedCount++;
            }

            if (lastSpawned != null)
            {
                Selection.activeGameObject = lastSpawned;
                if (SceneView.lastActiveSceneView != null)
                    SceneView.lastActiveSceneView.FrameSelected();
            }

            Debug.Log($"[3DGS AutoSetup] Da dat {spawnedCount} model 3DGS vao Scene hien tai.");
        }

        private static int EnsureURPFeatures()
        {
            Type featureType = typeof(GaussianSplatRenderer).Assembly.GetType("GaussianSplatting.Runtime.GaussianSplatURPFeature");
            if (featureType == null)
            {
                Debug.LogError("[3DGS AutoSetup] Khong tim thay GaussianSplatURPFeature. Kiem tra lai package UnityGaussianSplatting va URP.");
                return 0;
            }

            int addedCount = 0;

            foreach (string assetPath in RendererAssetPaths)
            {
                ScriptableRendererData rendererData = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(assetPath);
                if (rendererData == null)
                {
                    Debug.LogWarning($"[3DGS AutoSetup] Khong tim thay Renderer Asset tai: {assetPath}");
                    continue;
                }

                bool alreadyExists = rendererData.rendererFeatures.Any(f => f != null && f.GetType() == featureType);
                if (alreadyExists)
                {
                    Debug.Log($"[3DGS AutoSetup] {rendererData.name} da co GaussianSplatURPFeature.");
                    continue;
                }

                var feature = ScriptableObject.CreateInstance(featureType) as ScriptableRendererFeature;
                if (feature == null) continue;

                feature.name = featureType.Name;
                AssetDatabase.AddObjectToAsset(feature, rendererData);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);

                SerializedObject so = new SerializedObject(rendererData);
                SerializedProperty featuresProp = so.FindProperty("m_RendererFeatures");
                SerializedProperty mapProp = so.FindProperty("m_RendererFeatureMap");

                int index = featuresProp.arraySize;
                featuresProp.InsertArrayElementAtIndex(index);
                featuresProp.GetArrayElementAtIndex(index).objectReferenceValue = feature;

                if (mapProp != null && mapProp.isArray)
                {
                    int mapIndex = mapProp.arraySize;
                    mapProp.InsertArrayElementAtIndex(mapIndex);
                    mapProp.GetArrayElementAtIndex(mapIndex).longValue = localId;
                }

                so.ApplyModifiedPropertiesWithoutUndo();

                // Goi ValidateRendererFeatures neu ton tai trong URP
                MethodInfo validateMethod = typeof(ScriptableRendererData).GetMethod(
                    "ValidateRendererFeatures",
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public
                );
                validateMethod?.Invoke(rendererData, null);

                EditorUtility.SetDirty(rendererData);
                addedCount++;
                Debug.Log($"[3DGS AutoSetup] Da them GaussianSplatURPFeature vao {assetPath}.");
            }

            return addedCount;
        }

        private static int SyncCleanPlyFilesToStreamingAssets()
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string sourceRoot = Path.Combine(projectRoot, SourceRootRelative);
            if (!Directory.Exists(sourceRoot))
            {
                Debug.LogWarning($"[3DGS AutoSetup] Khong tim thay thu muc nguon: {sourceRoot}");
                return 0;
            }

            string streamingRoot = Path.Combine(Application.streamingAssetsPath, StreamingSubFolder);
            Directory.CreateDirectory(streamingRoot);

            int copied = 0;
            foreach (string modelDir in Directory.GetDirectories(sourceRoot))
            {
                string modelName = Path.GetFileName(modelDir);
                string targetModelDir = Path.Combine(streamingRoot, modelName);
                Directory.CreateDirectory(targetModelDir);

                foreach (string plyPath in Directory.GetFiles(modelDir, "*.ply", SearchOption.TopDirectoryOnly))
                {
                    string fileNameWithoutExt = Path.GetFileNameWithoutExtension(plyPath);
                    if (fileNameWithoutExt.EndsWith("_gg", StringComparison.OrdinalIgnoreCase))
                        continue;

                    string fileName = Path.GetFileName(plyPath);
                    string destPath = Path.Combine(targetModelDir, fileName);

                    bool shouldCopy = !File.Exists(destPath) ||
                                      File.GetLastWriteTimeUtc(plyPath) > File.GetLastWriteTimeUtc(destPath) ||
                                      new FileInfo(plyPath).Length != new FileInfo(destPath).Length;

                    if (shouldCopy)
                    {
                        File.Copy(plyPath, destPath, true);
                        copied++;
                    }
                }
            }

            return copied;
        }

        private static int BuildPrefabsFromStreamingAssets()
        {
            string streamingRoot = Path.Combine(Application.streamingAssetsPath, StreamingSubFolder);
            if (!Directory.Exists(streamingRoot))
                return 0;

            EnsureAssetFolderExists("Assets/Prefabs");
            EnsureAssetFolderExists(PrefabOutputFolder);

            Font montserratFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Montserrat-Regular.ttf");

            int prefabCount = 0;
            foreach (string modelDir in Directory.GetDirectories(streamingRoot))
            {
                string modelName = Path.GetFileName(modelDir);
                string[] plyFiles = Directory.GetFiles(modelDir, "*.ply", SearchOption.TopDirectoryOnly)
                    .Where(p => !Path.GetFileNameWithoutExtension(p).EndsWith("_gg", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                    .ToArray();

                if (plyFiles.Length == 0)
                    continue;

                string prefabPath = $"{PrefabOutputFolder}/{modelName}.prefab";

                // Giữ lại tiêu đề/mô tả đã chỉnh sửa nếu Prefab đã tồn tại trước đó
                var existingInfo = ReadExistingPartInfo(prefabPath);

                GameObject root = new GameObject(modelName);
                try
                {
                    GaussianSplatExhibitController controller = root.AddComponent<GaussianSplatExhibitController>();
                    if (montserratFont != null)
                        controller.uiFont = montserratFont;

                    foreach (string plyPath in plyFiles)
                    {
                        string partName = Path.GetFileNameWithoutExtension(plyPath);
                        string fileName = Path.GetFileName(plyPath);

                        GameObject partObj = new GameObject(partName);
                        partObj.transform.SetParent(root.transform, false);
                        partObj.transform.localPosition = Vector3.zero;
                        partObj.transform.localRotation = Quaternion.identity;
                        partObj.transform.localScale = Vector3.one;

                        GaussianSplatRenderer renderer = partObj.AddComponent<GaussianSplatRenderer>();
                        renderer.m_SourcePath = $"{StreamingSubFolder}/{modelName}/{fileName}";

                        BoxCollider box = partObj.AddComponent<BoxCollider>();
                        XRSimpleInteractable xrInteractable = partObj.AddComponent<XRSimpleInteractable>();
                        xrInteractable.colliders.Add(box);

                        GaussianSplatPartInteractable partInteractable = partObj.AddComponent<GaussianSplatPartInteractable>();
                        if (existingInfo.TryGetValue(partName, out var saved))
                        {
                            partInteractable.partTitle = saved.title;
                            partInteractable.partDescription = saved.description;
                        }
                        else
                        {
                            var defaults = GetDefaultPartInfo(partName);
                            partInteractable.partTitle = defaults.title;
                            partInteractable.partDescription = defaults.description;
                        }
                    }

                    PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                    prefabCount++;
                    Debug.Log($"[3DGS AutoSetup] Da tao Prefab tuong tac: {prefabPath} ({plyFiles.Length} bo phan).");
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
            }

            return prefabCount;
        }

        private static Dictionary<string, (string title, string description)> ReadExistingPartInfo(string prefabPath)
        {
            var result = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase);
            GameObject existingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (existingPrefab == null)
                return result;

            foreach (GaussianSplatPartInteractable part in existingPrefab.GetComponentsInChildren<GaussianSplatPartInteractable>(true))
            {
                if (part != null && !result.ContainsKey(part.gameObject.name))
                    result[part.gameObject.name] = (part.partTitle, part.partDescription);
            }

            return result;
        }

        private static (string title, string description) GetDefaultPartInfo(string partName)
        {
            switch (partName.ToLowerInvariant())
            {
                case "mai_nha":
                    return (
                        "Mái nhà",
                        "Phần mái cao, dốc đặc trưng giúp thoát nước mưa nhanh và tạo sự thông thoáng cho không gian bên trong ngôi nhà."
                    );
                case "than_va_cot_nha":
                    return (
                        "Thân và cột nhà",
                        "Hệ khung cột chịu lực nâng đỡ toàn bộ kết cấu mái và sàn nhà, thể hiện kỹ thuật dựng nhà truyền thống."
                    );
                case "tuong_nha":
                    return (
                        "Tường nhà",
                        "Phần vách bao che xung quanh giúp chắn gió, mưa và tạo không gian sinh hoạt kín đáo cho gia đình."
                    );
                default:
                    string readable = partName.Replace('_', ' ');
                    return (readable, $"Thông tin chi tiết về bộ phận {readable}. Bạn có thể chỉnh sửa nội dung này trong Inspector.");
            }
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
