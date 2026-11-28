#if UNITY_EDITOR
namespace TransformerXR.Editor;

using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TransformerXR;

public static class BuildTheaterSceneEditor
{
    private const string ScenePath = "Assets/_Project/Scenes/02_TransformerTheater.unity";

    [MenuItem("TransformerXR/Build/Assemble Theater Scene")]
    public static void AssembleTheaterScene()
    {
        Debug.Log("[BuildTheaterSceneEditor] Starting Transformer Theater scene assembly (Interactive 10-Module Explorer)...");

        string dir = Path.GetDirectoryName(ScenePath);
        if (!Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // 1. Stage, Lighting & Seamless Fog Environment (#111216 Neutral Dark Charcoal)
        Color darkCharcoal = new Color(17f / 255f, 18f / 255f, 22f / 255f); // #111216

        RenderSettings.fog = true;
        RenderSettings.fogColor = darkCharcoal;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.025f;

        // Key Light (Neutral White #F8FAFC)
        var keyLightObj = new GameObject("Key Directional Light");
        var keyLight = keyLightObj.AddComponent<Light>();
        keyLight.type = LightType.Directional;
        keyLight.color = new Color(248f / 255f, 250f / 255f, 252f / 255f);
        keyLight.intensity = 0.90f;
        keyLightObj.transform.rotation = Quaternion.Euler(45f, -25f, 0f);

        // Cool Neutral Rim Light (#94A3B8)
        var rimLightObj = new GameObject("Rim Directional Light");
        var rimLight = rimLightObj.AddComponent<Light>();
        rimLight.type = LightType.Directional;
        rimLight.color = new Color(148f / 255f, 163f / 255f, 184f / 255f);
        rimLight.intensity = 0.30f;
        rimLightObj.transform.rotation = Quaternion.Euler(30f, 150f, 0f);

        // User Platform (at origin y = 0)
        var platformObj = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        platformObj.name = "UserPlatform";
        platformObj.transform.position = new Vector3(0f, -0.02f, 0f);
        platformObj.transform.localScale = new Vector3(3.2f, 0.02f, 3.2f);
        var platMr = platformObj.GetComponent<MeshRenderer>();
        var platMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        platMat.SetColor("_BaseColor", new Color(22f / 255f, 24f / 255f, 31f / 255f));
        platMat.SetFloat("_Smoothness", 0.5f);
        platMr.sharedMaterial = platMat;

        // Procedural Dark Grid Floor (#111216 with #232630 lines, tiled 40x40 on plane)
        var floorObj = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floorObj.name = "TheaterFloor";
        floorObj.transform.position = new Vector3(0f, -0.01f, 4f);
        floorObj.transform.localScale = new Vector3(12f, 1f, 12f);
        var floorMr = floorObj.GetComponent<MeshRenderer>();

        Material floorMat = GetOrCreateGridFloorMaterial(darkCharcoal);
        floorMr.sharedMaterial = floorMat;

        // 2. Shared Instanced Materials
        var uLitShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var uUnlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? uLitShader;

        var tileMat = CreateInstancedMaterial(uLitShader, "Mat_TokenTile", new Color(0.12f, 0.14f, 0.18f));
        var segMat = CreateInstancedMaterial(uLitShader, "Mat_EmbedSeg", Color.cyan);
        var cellMat = CreateInstancedMaterial(uLitShader, "Mat_AttnCell", new Color(0.10f, 0.08f, 0.16f));
        var beamMat = CreateInstancedMaterial(uUnlitShader, "Mat_AttnBeam", Color.yellow);
        var qkvMat = CreateInstancedMaterial(uLitShader, "Mat_QKV", Color.white);
        var mlpMat = CreateInstancedMaterial(uLitShader, "Mat_MLP", new Color(0.12f, 0.08f, 0.16f));
        var conduitMat = CreateInstancedMaterial(uUnlitShader, "Mat_Conduit", new Color(0.97f, 0.98f, 0.99f));
        var ringMat = CreateInstancedMaterial(uLitShader, "Mat_LogitsRing", new Color(0.15f, 0.18f, 0.22f));

        // 3. Station Spotlights (7 active-stage spotlights aimed directly front-on)
        var spot1 = CreateStationSpotlight("Spotlight_Station_1", new Vector3(-10.8f, 6.2f, -2.5f), new Vector3(-10.8f, 2.4f, 0.0f));
        var spot2 = CreateStationSpotlight("Spotlight_Station_2", new Vector3(-6.8f, 6.2f, -2.5f), new Vector3(-6.8f, 2.4f, 0.0f));
        var spot3 = CreateStationSpotlight("Spotlight_Station_3", new Vector3(-2.6f, 6.2f, -2.5f), new Vector3(-2.6f, 2.4f, 0.0f));
        var spot4 = CreateStationSpotlight("Spotlight_Station_4", new Vector3(2.2f, 6.2f, -2.5f), new Vector3(2.2f, 2.4f, 0.0f));
        var spot5 = CreateStationSpotlight("Spotlight_Station_5", new Vector3(6.8f, 6.2f, -2.5f), new Vector3(6.8f, 2.4f, 0.0f));
        var spot6 = CreateStationSpotlight("Spotlight_Station_6", new Vector3(11.2f, 6.2f, -2.5f), new Vector3(11.2f, 2.4f, 0.0f));
        var spot7 = CreateStationSpotlight("Spotlight_Station_7", new Vector3(0.0f, 9.2f, -2.0f), new Vector3(0.0f, 6.4f, 0.0f));

        // Station Border Colors
        Color amberBorder = new Color(0.96f, 0.62f, 0.04f);     // Station 1: Warm Amber #F59E0B
        Color tealBorder = new Color(0.08f, 0.72f, 0.65f);      // Station 2: Teal #14B8A6
        Color violetBorder = new Color(0.55f, 0.36f, 0.96f);    // Station 3: Electric Violet #8B5CF6
        Color magentaBorder = new Color(0.93f, 0.28f, 0.60f);   // Station 4: Magenta #EC4899
        Color coralBorder = new Color(0.98f, 0.45f, 0.09f);     // Station 5: Sunset Coral #F97316
        Color emeraldBorder = new Color(0.06f, 0.73f, 0.51f);   // Station 6: Emerald #10B981
        Color silverBorder = new Color(0.89f, 0.91f, 0.94f);    // Station 7: Brushed Silver #E2E8F0

        // 4. Station 1: Tokenizer Rack (Warm Amber #F59E0B)
        // Center (-10.8, 2.4, 0.0), Backplate 3.2m x 3.6m
        var station1Obj = new GameObject("Station_1_TokenizerRack");
        station1Obj.transform.position = new Vector3(-10.8f, 2.4f, 0.0f);
        station1Obj.transform.rotation = Quaternion.identity;
        CreateHolographicBackplate(station1Obj.transform, new Vector2(3.2f, 3.6f), Vector3.zero, amberBorder);
        CreateStationPlaque(station1Obj.transform, "1. TOKENIZER RACK", new Vector3(0f, 2.05f, -0.05f), 3.2f, amberBorder);
        var station1 = AddScriptComponent<TokenizerEmbeddingStation>(station1Obj);
        station1.Mode = TokenizerEmbeddingStation.StationMode.TokenizerOnly;
        SetPrivateField(station1, "_tileMaterial", tileMat);
        SetPrivateField(station1, "_segmentMaterial", segMat);
        station1.BuildVisualPool();

        // 5. Station 2: Embedding Studio (Teal #14B8A6)
        // Center (-6.8, 2.4, 0.0), Backplate 3.4m x 3.6m
        var station2Obj = new GameObject("Station_2_EmbeddingStudio");
        station2Obj.transform.position = new Vector3(-6.8f, 2.4f, 0.0f);
        station2Obj.transform.rotation = Quaternion.identity;
        CreateHolographicBackplate(station2Obj.transform, new Vector2(3.4f, 3.6f), Vector3.zero, tealBorder);
        CreateStationPlaque(station2Obj.transform, "2. EMBEDDING STUDIO", new Vector3(0f, 2.05f, -0.05f), 3.4f, tealBorder);
        var station2 = AddScriptComponent<TokenizerEmbeddingStation>(station2Obj);
        station2.Mode = TokenizerEmbeddingStation.StationMode.EmbeddingOnly;
        SetPrivateField(station2, "_tileMaterial", tileMat);
        SetPrivateField(station2, "_segmentMaterial", segMat);
        station2.BuildVisualPool();

        // 6. Station 3: Layer 0 Attention & QKV (Electric Violet #8B5CF6)
        // Center (-2.6, 2.4, 0.0), Backplate 3.8m x 3.6m
        var station3Obj = new GameObject("Station_3_Layer0Attention");
        station3Obj.transform.position = new Vector3(-2.6f, 2.4f, 0.0f);
        station3Obj.transform.rotation = Quaternion.identity;
        CreateHolographicBackplate(station3Obj.transform, new Vector2(3.8f, 3.6f), Vector3.zero, violetBorder);
        CreateStationPlaque(station3Obj.transform, "3. LAYER 0 ATTENTION & QKV", new Vector3(0f, 2.05f, -0.05f), 3.8f, violetBorder);

        var attn0Obj = new GameObject("Attention_Deck");
        attn0Obj.transform.SetParent(station3Obj.transform, false);
        attn0Obj.transform.localPosition = new Vector3(0f, 0.65f, 0f);
        attn0Obj.transform.localRotation = Quaternion.identity;
        var attn0 = AddScriptComponent<AttentionStation>(attn0Obj);
        SetPrivateField(attn0, "_targetLayer", 0);
        SetPrivateField(attn0, "_cellMaterial", cellMat);
        SetPrivateField(attn0, "_beamMaterial", beamMat);
        attn0.BuildVisualPool();

        var qkv0 = AddScriptComponent<QkvMlpStation>(station3Obj);
        qkv0.Mode = QkvMlpStation.QkvMlpMode.QkvOnly;
        SetPrivateField(qkv0, "_targetLayer", 0);
        SetPrivateField(qkv0, "_qkvMaterial", qkvMat);
        SetPrivateField(qkv0, "_mlpMaterial", mlpMat);
        qkv0.BuildVisualPool();

        // 7. Station 4: Layer 0 MLP & GELU (Magenta #EC4899)
        // Center (+2.2, 2.4, 0.0), Backplate 3.8m x 3.6m
        var station4Obj = new GameObject("Station_4_Layer0Mlp");
        station4Obj.transform.position = new Vector3(2.2f, 2.4f, 0.0f);
        station4Obj.transform.rotation = Quaternion.identity;
        CreateHolographicBackplate(station4Obj.transform, new Vector2(3.8f, 3.6f), Vector3.zero, magentaBorder);
        CreateStationPlaque(station4Obj.transform, "4. LAYER 0 MLP & GELU", new Vector3(0f, 2.05f, -0.05f), 3.8f, magentaBorder);
        var mlp0 = AddScriptComponent<QkvMlpStation>(station4Obj);
        mlp0.Mode = QkvMlpStation.QkvMlpMode.MlpOnly;
        SetPrivateField(mlp0, "_targetLayer", 0);
        SetPrivateField(mlp0, "_qkvMaterial", qkvMat);
        SetPrivateField(mlp0, "_mlpMaterial", mlpMat);
        mlp0.BuildVisualPool();

        // 8. Station 5: Layer 1 Deep Block (Sunset Coral #F97316)
        // Center (+6.8, 2.4, 0.0), Backplate 3.8m x 3.6m
        var station5Obj = new GameObject("Station_5_Layer1Block");
        station5Obj.transform.position = new Vector3(6.8f, 2.4f, 0.0f);
        station5Obj.transform.rotation = Quaternion.identity;
        CreateHolographicBackplate(station5Obj.transform, new Vector2(3.8f, 3.6f), Vector3.zero, coralBorder);
        CreateStationPlaque(station5Obj.transform, "5. LAYER 1 DEEP BLOCK", new Vector3(0f, 2.05f, -0.05f), 3.8f, coralBorder);

        var attn1Obj = new GameObject("Attention_Deck");
        attn1Obj.transform.SetParent(station5Obj.transform, false);
        attn1Obj.transform.localPosition = new Vector3(0f, 0.65f, 0f);
        attn1Obj.transform.localRotation = Quaternion.identity;
        var attn1 = AddScriptComponent<AttentionStation>(attn1Obj);
        SetPrivateField(attn1, "_targetLayer", 1);
        SetPrivateField(attn1, "_cellMaterial", cellMat);
        SetPrivateField(attn1, "_beamMaterial", beamMat);
        attn1.BuildVisualPool();

        var qkv1 = AddScriptComponent<QkvMlpStation>(station5Obj);
        qkv1.Mode = QkvMlpStation.QkvMlpMode.Combined;
        SetPrivateField(qkv1, "_targetLayer", 1);
        SetPrivateField(qkv1, "_qkvMaterial", qkvMat);
        SetPrivateField(qkv1, "_mlpMaterial", mlpMat);
        qkv1.BuildVisualPool();

        // 9. Station 7: Elevated Top-Center Live Output & Autoregressive Board (Brushed Silver #E2E8F0)
        // Center (0.0, 6.4, 0.0), Backplate 8.4m x 2.2m
        var station7Obj = new GameObject("Station_7_OutputHighway");
        station7Obj.transform.position = new Vector3(0f, 6.4f, 0.0f);
        station7Obj.transform.rotation = Quaternion.identity;
        CreateHolographicBackplate(station7Obj.transform, new Vector2(8.4f, 2.2f), Vector3.zero, silverBorder);
        CreateStationPlaque(station7Obj.transform, "7. LIVE OUTPUT & AUTOREGRESSIVE BOARD", new Vector3(0f, 1.35f, -0.05f), 8.4f, silverBorder);
        var station7 = AddScriptComponent<SamplingOutputStation>(station7Obj);
        station7.BuildVisualPool();

        // 10. Station 6: Logits Ring & Softmax Sampler (Emerald #10B981)
        // Center (+11.2, 2.4, 0.0), Backplate 4.0m x 3.6m
        var station6Obj = new GameObject("Station_6_LogitsSampling");
        station6Obj.transform.position = new Vector3(11.2f, 2.4f, 0.0f);
        station6Obj.transform.rotation = Quaternion.identity;
        CreateHolographicBackplate(station6Obj.transform, new Vector2(4.0f, 3.6f), Vector3.zero, emeraldBorder);
        CreateStationPlaque(station6Obj.transform, "6. LOGITS RING & SAMPLER", new Vector3(0f, 2.05f, -0.05f), 4.0f, emeraldBorder);
        var station6 = AddScriptComponent<ResidualLogitsStation>(station6Obj);
        SetPrivateField(station6, "_conduitMaterial", conduitMat);
        SetPrivateField(station6, "_ringMaterial", ringMat);
        SetPrivateField(station6, "_outputStation", station7);
        station6.BuildVisualPool();

        // Residual Stream Highway connecting Station 2 -> 3 -> 4 -> 5 -> 6 along Y = 0.35, Z = -0.35
        var railColObj = new GameObject("ResidualHighwayCollider");
        railColObj.transform.SetParent(station7Obj.transform, false);
        railColObj.transform.position = new Vector3(2.1f, 0.35f, -0.35f);
        var railCol = railColObj.AddComponent<BoxCollider>();
        railCol.size = new Vector3(18.5f, 0.35f, 0.35f);

        // Procedural Rounded UI Sprite Generation
        string uiSpritePath = "Assets/_Project/Materials/UI_RoundedRect.png";
        GenerateProceduralRoundedRectSprite(uiSpritePath);

        // Screen-Space Scaled HUD Canvas (1920x1080 Reference, Match = 0.5)
        CreateHudCanvas();

        // 11. Client Runtime & Timeline Core
        var runtimeObj = new GameObject("[ClientRuntime]");
        var timeline = AddScriptComponent<TraceTimeline>(runtimeObj);
        var tcpClient = AddScriptComponent<TcpTraceClient>(runtimeObj);
        var loader = AddScriptComponent<GoldenFixtureLoader>(runtimeObj);
        loader.FixtureRelativePath = "../server/fixtures/golden_trace_long.jsonl";

        // Quest Performance Controller (72 Hz, OpenXR FFR 0.75f)
        var questPerf = AddScriptComponent<QuestPerformanceController>(runtimeObj);

        // Audio Narrator
        var narrator = AddScriptComponent<AudioNarrator>(runtimeObj);
        ConfigureAudioNarrator(narrator);

        // Station Spotlight Controller (7 Spotlights)
        var spotController = AddScriptComponent<StationSpotlightController>(runtimeObj);
        SetPrivateField(spotController, "_spotlightStation1", spot1);
        SetPrivateField(spotController, "_spotlightStation2", spot2);
        SetPrivateField(spotController, "_spotlightStation3", spot3);
        SetPrivateField(spotController, "_spotlightStation4", spot4);
        SetPrivateField(spotController, "_spotlightStation5", spot5);
        SetPrivateField(spotController, "_spotlightStation6", spot6);
        SetPrivateField(spotController, "_spotlightStation7", spot7);

        // Demo Camera Director
        var cameraDirector = AddScriptComponent<DemoCameraDirector>(runtimeObj);
        cameraDirector.AutoPlayDemoMode = false;

        // Interactive 10-Module Explorer Controller
        var explorerUI = AddScriptComponent<ExplorerUIController>(runtimeObj);
        explorerUI.AutoPlayDemoMode = false;

        // Non-VR Mobile / Flat-Screen Guard & Touch Overview Navigation
        AddScriptComponent<MobileModeGuard>(runtimeObj);

        // Automated Demo Driver (Waiting/Disabled by default)
        var driver = AddScriptComponent<AutomatedDemoDriver>(runtimeObj);
        driver.AutoRunOnStart = false;

        // 10. XR Origin / Main Camera Rig (Front overview pose)
        CreateXROriginRig(darkCharcoal);

        // Save Scene
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log($"[BuildTheaterSceneEditor] Theater scene saved: {saved} at {ScenePath}");

        RegisterSceneInBuildSettings(ScenePath);

        Debug.Log("[BuildTheaterSceneEditor] === Transformer Theater (Interactive 10-Module Explorer) 100% COMPLETE ===");
    }

    private static Material GetOrCreateGridFloorMaterial(Color darkCharcoal)
    {
        string matPath = "Assets/_Project/Materials/Mat_GridFloor.mat";
        string texPath = "Assets/_Project/Materials/GridFloor.png";

        var tex = GenerateProceduralGridTexture(texPath);

        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(shader) { name = "Mat_GridFloor" };
            mat.SetColor("_BaseColor", darkCharcoal);
            mat.SetTexture("_BaseMap", tex);
            mat.SetTextureScale("_BaseMap", new Vector2(40f, 40f));
            mat.SetFloat("_Smoothness", 0.65f);
            mat.SetFloat("_Metallic", 0.15f);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else
        {
            mat.SetColor("_BaseColor", darkCharcoal);
            mat.SetTexture("_BaseMap", tex);
            mat.SetTextureScale("_BaseMap", new Vector2(40f, 40f));
            mat.SetFloat("_Smoothness", 0.65f);
            mat.SetFloat("_Metallic", 0.15f);
            EditorUtility.SetDirty(mat);
        }

        return mat;
    }

    private static Texture2D GenerateProceduralGridTexture(string path)
    {
        const int size = 512;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color bg = new Color(17f / 255f, 18f / 255f, 22f / 255f, 1f); // #111216 Neutral dark charcoal
        Color line = new Color(35f / 255f, 38f / 255f, 48f / 255f, 1f); // #232630 Faint charcoal grid lines

        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool isGrid = (x % 32 == 0) || (y % 32 == 0);
                pixels[y * size + x] = isGrid ? line : bg;
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();

        byte[] png = tex.EncodeToPNG();
        File.WriteAllBytes(path, png);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static void GenerateProceduralRoundedRectSprite(string path)
    {
        const int size = 128;
        const int radius = 16;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float cx = (x < radius) ? radius : ((x >= size - radius) ? size - 1 - radius : x);
                float cy = (y < radius) ? radius : ((y >= size - radius) ? size - 1 - radius : y);
                float dist = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));

                float alpha = 1f;
                if (dist > radius + 0.5f) alpha = 0f;
                else if (dist > radius - 0.5f) alpha = Mathf.Clamp01(radius + 0.5f - dist);

                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();

        byte[] png = tex.EncodeToPNG();
        File.WriteAllBytes(path, png);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteBorder = new Vector4(18, 18, 18, 18);
            importer.SaveAndReimport();
        }
    }

    private static void CreateHudCanvas()
    {
        var existing = GameObject.Find("HUD_Canvas");
        if (existing != null) Object.DestroyImmediate(existing);

        var canvasObj = new GameObject("HUD_Canvas");
        var canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var scaler = canvasObj.AddComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<UnityEngine.UI.GraphicRaycaster>();
    }

    private static void CreateHolographicBackplate(Transform stationRoot, Vector2 size, Vector3 localPos, Color borderColor)
    {
        var bpRoot = new GameObject("HolographicBackplate");
        bpRoot.transform.SetParent(stationRoot, false);
        bpRoot.transform.localPosition = localPos;
        bpRoot.transform.localRotation = Quaternion.identity;
        bpRoot.transform.localScale = Vector3.one;

        // Central dark translucent glass panel (#16181F, alpha 0.92)
        var glass = GameObject.CreatePrimitive(PrimitiveType.Quad);
        glass.name = "GlassPanel";
        glass.transform.SetParent(bpRoot.transform, false);
        glass.transform.localPosition = Vector3.zero;
        glass.transform.localScale = new Vector3(size.x, size.y, 1f);
        var gMr = glass.GetComponent<MeshRenderer>();
        var gMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard"));
        gMat.SetColor("_BaseColor", new Color(22f / 255f, 24f / 255f, 31f / 255f, 0.92f));
        gMat.SetFloat("_Surface", 1); // Transparent
        gMat.SetFloat("_Blend", 0); // Alpha
        gMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        gMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        gMat.SetInt("_ZWrite", 0);
        gMat.renderQueue = 3000;
        gMr.sharedMaterial = gMat;

        // BoxCollider for 3D station raycast selection
        var col = bpRoot.AddComponent<BoxCollider>();
        col.size = new Vector3(size.x, size.y, 0.2f);

        // 4 color-coded emissive border bars (bar thickness 0.04m)
        var edgeMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard"));
        edgeMat.SetColor("_BaseColor", borderColor);

        float barThick = 0.04f;
        CreateBorderBar(bpRoot.transform, new Vector3(0f, size.y * 0.5f, -0.01f), new Vector3(size.x + barThick, barThick, barThick), edgeMat);
        CreateBorderBar(bpRoot.transform, new Vector3(0f, -size.y * 0.5f, -0.01f), new Vector3(size.x + barThick, barThick, barThick), edgeMat);
        CreateBorderBar(bpRoot.transform, new Vector3(-size.x * 0.5f, 0f, -0.01f), new Vector3(barThick, size.y, barThick), edgeMat);
        CreateBorderBar(bpRoot.transform, new Vector3(size.x * 0.5f, 0f, -0.01f), new Vector3(barThick, size.y, barThick), edgeMat);
    }

    private static void CreateBorderBar(Transform parent, Vector3 localPos, Vector3 scale, Material mat)
    {
        var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bar.name = "WireframeBar";
        bar.transform.SetParent(parent, false);
        bar.transform.localPosition = localPos;
        bar.transform.localScale = scale;
        var mr = bar.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
    }

    private static void CreateStationPlaque(Transform parent, string titleText, Vector3 localPos, float width, Color titleColor)
    {
        var holder = new GameObject("StationPlaque");
        holder.transform.SetParent(parent, false);
        holder.transform.localPosition = localPos;
        holder.transform.localRotation = Quaternion.identity;
        holder.transform.localScale = Vector3.one;

        var plaqueMesh = GameObject.CreatePrimitive(PrimitiveType.Cube);
        plaqueMesh.name = "PlaqueMesh";
        plaqueMesh.transform.SetParent(holder.transform, false);
        plaqueMesh.transform.localPosition = Vector3.zero;
        plaqueMesh.transform.localScale = new Vector3(width, 0.38f, 0.06f);

        var mr = plaqueMesh.GetComponent<MeshRenderer>();
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        mat.SetColor("_BaseColor", new Color(22f / 255f, 24f / 255f, 31f / 255f, 1f));
        mr.sharedMaterial = mat;

        // Thin color-coded frame line
        var border = GameObject.CreatePrimitive(PrimitiveType.Cube);
        border.name = "Border";
        border.transform.SetParent(holder.transform, false);
        border.transform.localPosition = new Vector3(0f, -0.19f, 0f);
        border.transform.localScale = new Vector3(width, 0.03f, 0.07f);
        var bMr = border.GetComponent<MeshRenderer>();
        var bMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard"));
        bMat.SetColor("_BaseColor", titleColor);
        bMr.sharedMaterial = bMat;

        // Zero-Squash Rule: label parented to unscaled holder, facing upright
        var lblObj = new GameObject("Title");
        lblObj.transform.SetParent(holder.transform, false);
        lblObj.transform.localPosition = new Vector3(0f, 0f, -0.05f);
        lblObj.transform.localRotation = Quaternion.identity;
        lblObj.transform.localScale = Vector3.one;
        var tm = lblObj.AddComponent<TextMesh>();
        tm.characterSize = 0.048f;
        tm.fontSize = 28;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = titleColor;
        tm.text = titleText;
    }

    private static Light CreateStationSpotlight(string name, Vector3 pos, Vector3 targetPos)
    {
        var spotObj = new GameObject(name);
        spotObj.transform.position = pos;
        spotObj.transform.LookAt(targetPos);

        var light = spotObj.AddComponent<Light>();
        light.type = LightType.Spot;
        light.color = new Color(0.95f, 0.95f, 1.0f);
        light.intensity = 0.55f;
        light.spotAngle = 48f;
        light.innerSpotAngle = 26f;
        light.range = 16f;
        return light;
    }

    private static void ConfigureAudioNarrator(AudioNarrator narrator)
    {
        string audioDir = "Assets/_Project/Audio/Narration";
        var steps = new List<AudioNarrator.NarrationStep>();

        for (int m = 1; m <= TransformerModuleCatalog.Count; m++)
        {
            var info = TransformerModuleCatalog.GetModule(m);
            steps.Add(new AudioNarrator.NarrationStep
            {
                StepId = $"module_{m:D2}",
                StageBadge = info.Title.ToUpper(),
                Clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{audioDir}/{info.AudioFileName}"),
                SubtitleText = info.Description,
                PlaybackSpeed = 2.0f,
                PreWaitSeconds = 0.4f,
                PostWaitSeconds = 0.8f
            });
        }

        narrator.RegisterSteps(steps);
    }

    private static T AddScriptComponent<T>(GameObject go) where T : Component
    {
        return go.AddComponent<T>();
    }

    private static Material CreateInstancedMaterial(Shader shader, string name, Color baseColor)
    {
        string matDir = "Assets/_Project/Materials";
        if (!Directory.Exists(matDir)) Directory.CreateDirectory(matDir);

        string path = $"{matDir}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader) { name = name };
            mat.SetColor("_BaseColor", baseColor);
            mat.enableInstancing = true;
            AssetDatabase.CreateAsset(mat, path);
        }
        else
        {
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
        }
        return mat;
    }

    private static void CreateXROriginRig(Color bgColor)
    {
        var xrOriginObj = new GameObject("XR Origin");
        xrOriginObj.transform.position = Vector3.zero;

        var cameraOffset = new GameObject("Camera Offset");
        cameraOffset.transform.SetParent(xrOriginObj.transform, false);
        cameraOffset.transform.localPosition = Vector3.zero;

        var mainCamera = new GameObject("Main Camera");
        mainCamera.transform.SetParent(cameraOffset.transform, false);
        mainCamera.tag = "MainCamera";

        var cam = mainCamera.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = bgColor; // Seamless #111216
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 120f;
        cam.fieldOfView = 65f;
        mainCamera.AddComponent<AudioListener>();

        // Starting Front-View Position (Wide overview)
        mainCamera.transform.position = TransformerModuleCatalog.OverviewCameraPos;
        mainCamera.transform.rotation = Quaternion.identity;

        mainCamera.AddComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();
    }

    private static void SetPrivateField(object target, string fieldName, object value)
    {
        var field = target.GetType().GetField(fieldName, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        field?.SetValue(target, value);
    }

    private static void RegisterSceneInBuildSettings(string scenePath)
    {
        var list = new List<EditorBuildSettingsScene>();
        list.Add(new EditorBuildSettingsScene(scenePath, true));
        foreach (var s in EditorBuildSettings.scenes)
        {
            if (s.path != scenePath)
            {
                list.Add(s);
            }
        }
        EditorBuildSettings.scenes = list.ToArray();
        Debug.Log($"[BuildTheaterSceneEditor] Registered {scenePath} at index 0 (enabled) in EditorBuildSettings.");
    }
}
#endif
