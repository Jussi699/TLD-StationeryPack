using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Automated Unity Editor pipeline that imports StationeryPack 3D models, PBR textures, and UI icons from ../Models,
/// builds GearItem prefabs compatible with ModComponent 6+, compiles the StandaloneWindows64 AssetBundle,
/// normalizes the Unity 6 engine header for TLD 6000.0.60f1, and emits the Addressables ContentCatalog JSON
/// into ../Archive/bundle/.
/// </summary>
public static class StationeryPackBundleBuilder
{
    private readonly struct ItemAssetSpec
    {
        public readonly string GearSuffix;
        public readonly string FolderRel;
        public readonly string FbxFile;
        public readonly string TexPrefix;
        public readonly string IconFile;
        public readonly bool HasCraftIcon;

        public ItemAssetSpec(
            string gearSuffix,
            string folderRel,
            string fbxFile,
            string texPrefix,
            string iconFile,
            bool hasCraftIcon)
        {
            GearSuffix = gearSuffix;
            FolderRel = folderRel;
            FbxFile = fbxFile;
            TexPrefix = texPrefix;
            IconFile = iconFile;
            HasCraftIcon = hasCraftIcon;
        }
    }

    private static ItemAssetSpec[] GetItems() => new ItemAssetSpec[]
    {
        new("PenBlue",      "Pen",      "Pen_TLD.fbx",              "T_Pen",              "Pen_TLD_Icon.png",             false),
        new("PenRed",       "Pen",      "Pen_Red_TLD.fbx",          "T_Pen_Red",          "Pen_Red_TLD_Icon.png",         false),
        new("PenBlack",     "Pen",      "Pen_Black_TLD.fbx",        "T_Pen_Black",        "Pen_Black_TLD_Icon.png",       false),
        new("PenGreen",     "Pen",      "Pen_Green_TLD.fbx",        "T_Pen_Green",        "Pen_Green_TLD_Icon.png",       false),
        new("PenMulti",     "Pen",      "Pen_Multi_TLD.fbx",        "T_Pen_Multi",        "Pen_Multi_TLD_Icon.png",       false),
        new("PencilEraser", "Pencil",   "Pencil_TLD.fbx",           "T_Pencil",           "Pencil_TLD_Icon.png",          false),
        new("Pencil",       "Pencil",   "Pencil_NoEraser_TLD.fbx",  "T_Pencil_NoEraser",  "Pencil_NoEraser_TLD_Icon.png", false),
        new("EraserDual",   "Eraser",   "Eraser_Dual_TLD.fbx",      "T_Eraser_Dual",      "Eraser_Dual_TLD_Icon.png",     false),
        new("EraserSand",   "Eraser",   "Eraser_Sand_TLD.fbx",      "T_Eraser_Sand",      "Eraser_Sand_TLD_Icon.png",     false),
        new("Notebook",     "Notebook", "Notebook_TLD.fbx",         "T_Notebook",         "Notebook_TLD_Icon.png",        true),
        new("TornPage",     "TornPage", "TornPage_TLD.fbx",         "T_TornPage",         "TornPage_TLD_Icon.png",        false),
        new("Scissors",     "Scissors", "Scissors_TLD.fbx",         "T_Scissors",         "ico_Scissors_TLD.png",         false),
        new("ScissorBlade", "Scissors", "ScissorBlade_TLD.fbx",     "T_ScissorBlade",     "ScissorBlade_TLD_Icon.png",    false),
        new("ScissorKnife", "Scissors", "ScissorKnife_TLD.fbx",     "T_ScissorKnife",     "ScissorKnife_TLD_Icon.png",    true),
    };

    [MenuItem("Tools/StationeryPack/Build ModComponent Bundle")]
    public static void BuildAll()
    {
        string projectRoot = Directory.GetParent(Application.dataPath)!.FullName;
        string repoRoot = Directory.GetParent(projectRoot)!.FullName;
        string modelsRoot = Path.Combine(repoRoot, "Models");
        string archiveBundleDir = Path.Combine(repoRoot, "Archive", "bundle");

        Debug.Log($"[StationeryPack] Starting bundle build from Models: {modelsRoot}");

        string[] assetDirs =
        {
            "Assets/Models",
            "Assets/ModelTextures",
            "Assets/Materials",
            "Assets/InventoryGridIcons",
            "Assets/Prefabs"
        };
        foreach (string dir in assetDirs)
        {
            Directory.CreateDirectory(Path.Combine(projectRoot, dir));
        }

        var bundledAssetPaths = new List<(string AssetPath, string AddressKey, bool IsPrefab)>();

        ItemAssetSpec[] items = GetItems();

        // Step 1: Copy raw FBX, PBR maps, and UI icons into Assets/
        foreach (ItemAssetSpec spec in items)
        {
            string srcFolder = Path.Combine(modelsRoot, spec.FolderRel);
            string srcTexFolder = Path.Combine(srcFolder, "Textures");

            CopyRequired(Path.Combine(srcFolder, spec.FbxFile), Path.Combine(projectRoot, "Assets/Models", spec.FbxFile));
            CopyRequired(Path.Combine(srcTexFolder, $"{spec.TexPrefix}_Albedo.png"), Path.Combine(projectRoot, "Assets/ModelTextures", $"{spec.TexPrefix}_Albedo.png"));
            CopyRequired(Path.Combine(srcTexFolder, $"{spec.TexPrefix}_MetallicSmoothness.png"), Path.Combine(projectRoot, "Assets/ModelTextures", $"{spec.TexPrefix}_MetallicSmoothness.png"));
            CopyRequired(Path.Combine(srcTexFolder, $"{spec.TexPrefix}_Normal.png"), Path.Combine(projectRoot, "Assets/ModelTextures", $"{spec.TexPrefix}_Normal.png"));

            string gearIconRel = $"Assets/InventoryGridIcons/ico_GearItem__{spec.GearSuffix}.png";
            CopyRequired(Path.Combine(srcFolder, spec.IconFile), Path.Combine(projectRoot, gearIconRel));
            bundledAssetPaths.Add((gearIconRel, $"ico_GearItem__{spec.GearSuffix}", false));

            if (spec.HasCraftIcon)
            {
                string craftIconRel = $"Assets/InventoryGridIcons/ico_CraftItem__{spec.GearSuffix}.png";
                CopyRequired(Path.Combine(srcFolder, spec.IconFile), Path.Combine(projectRoot, craftIconRel));
                bundledAssetPaths.Add((craftIconRel, $"ico_CraftItem__{spec.GearSuffix}", false));
            }
        }

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        // Step 2: Configure TextureImporter and ModelImporter settings
        foreach (ItemAssetSpec spec in items)
        {
            ConfigureTexture($"Assets/ModelTextures/{spec.TexPrefix}_Albedo.png", isNormal: false, srgb: true, isIcon: false);
            ConfigureTexture($"Assets/ModelTextures/{spec.TexPrefix}_MetallicSmoothness.png", isNormal: false, srgb: false, isIcon: false);
            ConfigureTexture($"Assets/ModelTextures/{spec.TexPrefix}_Normal.png", isNormal: true, srgb: false, isIcon: false);
            ConfigureTexture($"Assets/InventoryGridIcons/ico_GearItem__{spec.GearSuffix}.png", isNormal: false, srgb: true, isIcon: true);
            if (spec.HasCraftIcon)
            {
                ConfigureTexture($"Assets/InventoryGridIcons/ico_CraftItem__{spec.GearSuffix}.png", isNormal: false, srgb: true, isIcon: true);
            }

            string fbxAssetPath = $"Assets/Models/{spec.FbxFile}";
            if (AssetImporter.GetAtPath(fbxAssetPath) is ModelImporter mi)
            {
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.importCameras = false;
                mi.importLights = false;
                mi.importAnimation = false;
                mi.animationType = ModelImporterAnimationType.None;
                mi.isReadable = true;
                mi.SaveAndReimport();
            }
        }

        Shader standardShader = Shader.Find("Standard")
            ?? throw new InvalidOperationException("Unity built-in Standard shader not found.");

        // Step 3: Build Standard PBR Materials and ModComponent GEAR_* Prefabs
        foreach (ItemAssetSpec spec in items)
        {
            var albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/ModelTextures/{spec.TexPrefix}_Albedo.png");
            var metSmooth = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/ModelTextures/{spec.TexPrefix}_MetallicSmoothness.png");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/ModelTextures/{spec.TexPrefix}_Normal.png");

            string matPath = $"Assets/Materials/M_{spec.GearSuffix}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(standardShader) { name = $"M_{spec.GearSuffix}" };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = standardShader;
            }

            mat.color = Color.white;
            mat.SetTexture("_MainTex", albedo);
            mat.SetTexture("_MetallicGlossMap", metSmooth);
            mat.SetFloat("_GlossMapScale", 1.0f);
            mat.SetTexture("_BumpMap", normal);
            mat.SetFloat("_BumpScale", 1.0f);
            mat.EnableKeyword("_METALLICGLOSSMAP");
            mat.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(mat);

            Mesh mesh = AssetDatabase.LoadAllAssetsAtPath($"Assets/Models/{spec.FbxFile}")
                .OfType<Mesh>()
                .FirstOrDefault()
                ?? throw new InvalidOperationException($"No Mesh found inside Assets/Models/{spec.FbxFile}");

            string prefabName = $"GEAR_{spec.GearSuffix}";
            string prefabPath = $"Assets/Prefabs/{prefabName}.prefab";

            var root = new GameObject(prefabName);
            try
            {
                // Rotate child mesh if FBX imported standing on edge so smallest thickness lies along +Y (tabletop vertical)
                Quaternion flatRot = ComputeTabletopFlatRotation(mesh.bounds.size);

                var normalChild = new GameObject("ModelNormal");
                normalChild.transform.SetParent(root.transform, false);
                normalChild.transform.localRotation = flatRot;
                normalChild.AddComponent<MeshFilter>().sharedMesh = mesh;
                normalChild.AddComponent<MeshRenderer>().sharedMaterial = mat;

                var inspectChild = new GameObject("ModelInspect");
                inspectChild.transform.SetParent(root.transform, false);
                inspectChild.transform.localRotation = flatRot;
                inspectChild.AddComponent<MeshFilter>().sharedMesh = mesh;
                inspectChild.AddComponent<MeshRenderer>().sharedMaterial = mat;
                inspectChild.SetActive(false);

                // Fit an easy-pickup BoxCollider on root wrapping the world/local bounds of ModelNormal
                Bounds worldBounds = normalChild.GetComponent<MeshRenderer>().bounds;
                var box = root.AddComponent<BoxCollider>();
                box.center = worldBounds.center;
                box.size = new Vector3(
                    Mathf.Max(worldBounds.size.x, 0.028f),
                    Mathf.Max(worldBounds.size.y, 0.018f),
                    Mathf.Max(worldBounds.size.z, 0.028f));

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out bool savedOk);
                if (!savedOk)
                {
                    throw new InvalidOperationException($"Failed to save prefab: {prefabPath}");
                }
                bundledAssetPaths.Add((prefabPath, prefabName, true));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        // Step 4: Build Uncompressed AssetBundle for StandaloneWindows64
        string tempBuildDir = Path.Combine(projectRoot, "TempBundleOut");
        if (Directory.Exists(tempBuildDir))
        {
            Directory.Delete(tempBuildDir, recursive: true);
        }
        Directory.CreateDirectory(tempBuildDir);

        // Sort deterministically: icons first, then prefabs (exact order used by Addressables catalogs)
        var orderedAssets = bundledAssetPaths
            .OrderBy(a => a.IsPrefab ? 1 : 0)
            .ThenBy(a => a.AssetPath, StringComparer.Ordinal)
            .ToArray();

        var buildDef = new AssetBundleBuild
        {
            assetBundleName = "stationerypack_assets_all_raw.bundle",
            assetNames = orderedAssets.Select(a => a.AssetPath).ToArray()
        };

        AssetBundleManifest manifest = BuildPipeline.BuildAssetBundles(
            tempBuildDir,
            new[] { buildDef },
            BuildAssetBundleOptions.UncompressedAssetBundle | BuildAssetBundleOptions.ForceRebuildAssetBundle,
            BuildTarget.StandaloneWindows64);

        if (manifest == null)
        {
            throw new InvalidOperationException("BuildPipeline.BuildAssetBundles returned null manifest.");
        }

        string rawBundlePath = Path.Combine(tempBuildDir, "stationerypack_assets_all_raw.bundle");
        byte[] bundleBytes = File.ReadAllBytes(rawBundlePath);

        // Normalize 10-byte Unity 6 minor tag "6000.7.0f1" -> "6000.0.0f1" so TLD (6000.0.60f1) accepts the bundle version
        int patchedCount = PatchFixedLengthAscii(bundleBytes, "6000.7.0f1", "6000.0.0f1");
        Debug.Log($"[StationeryPack] Normalized {patchedCount} Unity version header tags to 6000.0.0f1.");

        string md5Hex;
        using (MD5 md5 = MD5.Create())
        {
            md5Hex = BitConverter.ToString(md5.ComputeHash(bundleBytes)).Replace("-", "").ToLowerInvariant();
        }

        if (Directory.Exists(archiveBundleDir))
        {
            foreach (string oldFile in Directory.GetFiles(archiveBundleDir))
            {
                File.Delete(oldFile);
            }
        }
        else
        {
            Directory.CreateDirectory(archiveBundleDir);
        }

        string finalBundleFileName = $"stationerypack_assets_all_{md5Hex}.bundle";
        string finalBundlePath = Path.Combine(archiveBundleDir, finalBundleFileName);
        File.WriteAllBytes(finalBundlePath, bundleBytes);

        // Step 5: Emit verified Addressables ContentCatalogData JSON (catalog_stationerypack.json)
        string catalogJson = BuildAddressablesCatalogJson(
            finalBundleFileName,
            md5Hex,
            bundleBytes.Length,
            orderedAssets);

        string catalogPath = Path.Combine(archiveBundleDir, "catalog_stationerypack.json");
        File.WriteAllText(catalogPath, catalogJson, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        Debug.Log($"[StationeryPack] SUCCESS! Wrote {finalBundleFileName} ({bundleBytes.Length} bytes) and catalog_stationerypack.json ({orderedAssets.Length} addressable assets).");
    }

    private static Quaternion ComputeTabletopFlatRotation(Vector3 boundsSize)
    {
        // Ensure smallest bounding dimension aligns with +Y (vertical height on a tabletop)
        if (boundsSize.y <= boundsSize.x && boundsSize.y <= boundsSize.z)
        {
            return Quaternion.identity;
        }
        if (boundsSize.z <= boundsSize.x && boundsSize.z <= boundsSize.y)
        {
            return Quaternion.Euler(-90f, 0f, 0f);
        }
        return Quaternion.Euler(0f, 0f, 90f);
    }

    private static void CopyRequired(string src, string dst)
    {
        if (!File.Exists(src))
        {
            throw new FileNotFoundException($"Missing required asset file: {src}");
        }
        File.Copy(src, dst, overwrite: true);
    }

    private static void ConfigureTexture(string assetPath, bool isNormal, bool srgb, bool isIcon)
    {
        if (AssetImporter.GetAtPath(assetPath) is not TextureImporter ti)
        {
            throw new InvalidOperationException($"TextureImporter not found at {assetPath}");
        }

        ti.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (!isNormal)
        {
            ti.sRGBTexture = srgb;
        }
        ti.mipmapEnabled = !isIcon;
        ti.alphaIsTransparency = isIcon;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.textureCompression = isIcon ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
        ti.maxTextureSize = isIcon ? 512 : 1024;
        ti.isReadable = false;
        ti.SaveAndReimport();
    }

    private static int PatchFixedLengthAscii(byte[] data, string from, string to)
    {
        byte[] pat = Encoding.ASCII.GetBytes(from);
        byte[] rep = Encoding.ASCII.GetBytes(to);
        if (pat.Length != rep.Length)
        {
            throw new ArgumentException("Replacement ASCII tag must have identical byte length.");
        }

        int count = 0;
        for (int i = 0; i <= data.Length - pat.Length; i++)
        {
            bool match = true;
            for (int j = 0; j < pat.Length; j++)
            {
                if (data[i + j] != pat[j])
                {
                    match = false;
                    break;
                }
            }
            if (match)
            {
                Buffer.BlockCopy(rep, 0, data, i, rep.Length);
                count++;
                i += pat.Length - 1;
            }
        }
        return count;
    }

    private static string BuildAddressablesCatalogJson(
        string bundleFileName,
        string bundleHashHex,
        int bundleSizeBytes,
        (string AssetPath, string AddressKey, bool IsPrefab)[] assets)
    {
        // InternalIds: [0] = bundle runtime path, [1..N] = exact asset paths inside bundle
        var internalIds = new List<string>(assets.Length + 1)
        {
            "{UnityEngine.AddressableAssets.Addressables.RuntimePath}\\StandaloneWindows64\\" + bundleFileName
        };
        foreach (var a in assets)
        {
            internalIds.Add(a.AssetPath);
        }

        // KeyData & BucketData:
        // Key 0: bundleFileName -> Entry [0]
        // For each asset i (Entry index = i + 1):
        //   Key (exact AddressKey) -> [i + 1]
        //   Key (asset GUID)       -> [i + 1]
        //   Key (lowercase key)    -> [i + 1]
        // Final Key (Int32 depHash = 1094706531) -> [0] (bundle dependency list)
        const int depHashConst = 1094706531;
        var keyOffsets = new List<int>();
        var bucketEntries = new List<int[]>();
        var primaryKeyOffsets = new int[assets.Length + 1];

        using var keyMs = new MemoryStream();
        using var keyBw = new BinaryWriter(keyMs);
        int totalKeys = 1 + assets.Length * 3 + 1;
        keyBw.Write((uint)totalKeys);

        int WriteAsciiStringKey(string s)
        {
            int offset = (int)keyMs.Position;
            byte[] utf8 = Encoding.ASCII.GetBytes(s);
            keyBw.Write((byte)0); // SerialType.AsciiString = 0
            keyBw.Write((uint)utf8.Length);
            keyBw.Write(utf8);
            return offset;
        }

        // Key 0: bundle key
        int bundleKeyOff = WriteAsciiStringKey(bundleFileName);
        keyOffsets.Add(bundleKeyOff);
        bucketEntries.Add(new[] { 0 });
        primaryKeyOffsets[0] = bundleKeyOff;

        for (int i = 0; i < assets.Length; i++)
        {
            int entryIdx = i + 1;
            string exactKey = assets[i].AddressKey;
            string guid = AssetDatabase.AssetPathToGUID(assets[i].AssetPath);
            if (string.IsNullOrEmpty(guid))
            {
                guid = Guid.NewGuid().ToString("N");
            }
            string lowerKey = exactKey.ToLowerInvariant();

            int exactOff = WriteAsciiStringKey(exactKey);
            keyOffsets.Add(exactOff);
            bucketEntries.Add(new[] { entryIdx });
            primaryKeyOffsets[entryIdx] = exactOff;

            int guidOff = WriteAsciiStringKey(guid);
            keyOffsets.Add(guidOff);
            bucketEntries.Add(new[] { entryIdx });

            int lowerOff = WriteAsciiStringKey(lowerKey);
            keyOffsets.Add(lowerOff);
            bucketEntries.Add(new[] { entryIdx });
        }

        // Final dependency bucket key (SerialType.Int32 = 4)
        int depBucketIdx = keyOffsets.Count;
        int depKeyOff = (int)keyMs.Position;
        keyBw.Write((byte)4);
        keyBw.Write(depHashConst);
        keyOffsets.Add(depKeyOff);
        bucketEntries.Add(new[] { 0 });

        using var bucketMs = new MemoryStream();
        using var bucketBw = new BinaryWriter(bucketMs);
        bucketBw.Write((uint)bucketEntries.Count);
        for (int b = 0; b < bucketEntries.Count; b++)
        {
            bucketBw.Write(keyOffsets[b]);
            int[] ents = bucketEntries[b];
            bucketBw.Write((uint)ents.Length);
            foreach (int e in ents)
            {
                bucketBw.Write(e);
            }
        }

        // EntryData (7 x int32 = 28 bytes per entry)
        // [internalId, providerIndex, dependencyKeyIndex, depHash, dataIndex, primaryKeyOffset, resourceTypeIndex]
        using var entryMs = new MemoryStream();
        using var entryBw = new BinaryWriter(entryMs);
        int numEntries = assets.Length + 1;
        entryBw.Write((uint)numEntries);

        // Entry 0: AssetBundle itself
        entryBw.Write(0);                   // internalId = 0
        entryBw.Write(0);                   // providerIdx = 0 (AssetBundleProvider)
        entryBw.Write(-1);                  // depKeyIdx = -1
        entryBw.Write(0);                   // depHash = 0
        entryBw.Write(0);                   // dataIdx = 0 (offset in ExtraData)
        entryBw.Write(primaryKeyOffsets[0]);
        entryBw.Write(0);                   // resType = 0 (IAssetBundleResource)

        for (int i = 0; i < assets.Length; i++)
        {
            int entryIdx = i + 1;
            int resType = assets[i].IsPrefab ? 2 : 1; // 1 = Texture2D, 2 = GameObject
            entryBw.Write(entryIdx);
            entryBw.Write(1);               // providerIdx = 1 (BundledAssetProvider)
            entryBw.Write(depBucketIdx);    // points to dependency bucket -> [0]
            entryBw.Write(depHashConst);
            entryBw.Write(-1);              // no extra data
            entryBw.Write(primaryKeyOffsets[entryIdx]);
            entryBw.Write(resType);
        }

        // ExtraData: SerialType.JsonObject (7) for AssetBundleRequestOptions
        string bundleLogicalName = Path.GetFileNameWithoutExtension(bundleFileName);
        string optsJson =
            "{\"m_Hash\":\"" + bundleHashHex + "\"," +
            "\"m_Crc\":0," +
            "\"m_Timeout\":0," +
            "\"m_ChunkedTransfer\":false," +
            "\"m_RedirectLimit\":-1," +
            "\"m_RetryCount\":0," +
            "\"m_BundleName\":\"" + bundleLogicalName + "\"," +
            "\"m_AssetLoadMode\":0," +
            "\"m_BundleSize\":" + bundleSizeBytes + "," +
            "\"m_UseCrcForCachedBundles\":false," +
            "\"m_UseUWRForLocalBundles\":false," +
            "\"m_ClearOtherCachedVersionsWhenLoaded\":false}";

        using var extraMs = new MemoryStream();
        using var extraBw = new BinaryWriter(extraMs);
        byte[] asmBytes = Encoding.ASCII.GetBytes("Unity.ResourceManager, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null");
        byte[] clsBytes = Encoding.ASCII.GetBytes("UnityEngine.ResourceManagement.ResourceProviders.AssetBundleRequestOptions");
        byte[] jsonUtf16 = Encoding.Unicode.GetBytes(optsJson);
        extraBw.Write((byte)7); // SerialType.JsonObject
        extraBw.Write((byte)asmBytes.Length);
        extraBw.Write(asmBytes);
        extraBw.Write((byte)clsBytes.Length);
        extraBw.Write(clsBytes);
        extraBw.Write(jsonUtf16.Length);
        extraBw.Write(jsonUtf16);

        string keyB64 = Convert.ToBase64String(keyMs.ToArray());
        string bucketB64 = Convert.ToBase64String(bucketMs.ToArray());
        string entryB64 = Convert.ToBase64String(entryMs.ToArray());
        string extraB64 = Convert.ToBase64String(extraMs.ToArray());

        string internalIdsJson = string.Join(",", internalIds.Select(s => "\"" + s.Replace("\\", "\\\\") + "\""));

        return
            "{" +
            "\"m_LocatorId\":\"AddressablesMainContentCatalog\"," +
            "\"m_InstanceProviderData\":{\"m_Id\":\"UnityEngine.ResourceManagement.ResourceProviders.InstanceProvider\",\"m_ObjectType\":{\"m_AssemblyName\":\"Unity.ResourceManager, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null\",\"m_ClassName\":\"UnityEngine.ResourceManagement.ResourceProviders.InstanceProvider\"},\"m_Data\":\"\"}," +
            "\"m_SceneProviderData\":{\"m_Id\":\"UnityEngine.ResourceManagement.ResourceProviders.SceneProvider\",\"m_ObjectType\":{\"m_AssemblyName\":\"Unity.ResourceManager, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null\",\"m_ClassName\":\"UnityEngine.ResourceManagement.ResourceProviders.SceneProvider\"},\"m_Data\":\"\"}," +
            "\"m_ResourceProviderData\":[" +
              "{\"m_Id\":\"UnityEngine.ResourceManagement.ResourceProviders.AssetBundleProvider\",\"m_ObjectType\":{\"m_AssemblyName\":\"Unity.ResourceManager, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null\",\"m_ClassName\":\"UnityEngine.ResourceManagement.ResourceProviders.AssetBundleProvider\"},\"m_Data\":\"\"}," +
              "{\"m_Id\":\"UnityEngine.ResourceManagement.ResourceProviders.BundledAssetProvider\",\"m_ObjectType\":{\"m_AssemblyName\":\"Unity.ResourceManager, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null\",\"m_ClassName\":\"UnityEngine.ResourceManagement.ResourceProviders.BundledAssetProvider\"},\"m_Data\":\"\"}" +
            "]," +
            "\"m_ProviderIds\":[\"UnityEngine.ResourceManagement.ResourceProviders.AssetBundleProvider\",\"UnityEngine.ResourceManagement.ResourceProviders.BundledAssetProvider\"]," +
            "\"m_InternalIds\":[" + internalIdsJson + "]," +
            "\"m_KeyDataString\":\"" + keyB64 + "\"," +
            "\"m_BucketDataString\":\"" + bucketB64 + "\"," +
            "\"m_EntryDataString\":\"" + entryB64 + "\"," +
            "\"m_ExtraDataString\":\"" + extraB64 + "\"," +
            "\"m_resourceTypes\":[" +
              "{\"m_AssemblyName\":\"Unity.ResourceManager, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null\",\"m_ClassName\":\"UnityEngine.ResourceManagement.ResourceProviders.IAssetBundleResource\"}," +
              "{\"m_AssemblyName\":\"UnityEngine.CoreModule, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null\",\"m_ClassName\":\"UnityEngine.Texture2D\"}," +
              "{\"m_AssemblyName\":\"UnityEngine.CoreModule, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null\",\"m_ClassName\":\"UnityEngine.GameObject\"}" +
            "]," +
            "\"m_InternalIdPrefixes\":[]" +
            "}";
    }
}
