#if UNITY_EDITOR
namespace TransformerXR.Editor;

using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class BuildClassroomLabEditor
{
    private const string ScenePath = "Assets/_Project/Scenes/02_TransformerTheater.unity";
    private const string TexDir = "Assets/_Project/Materials/Classroom";
    private const string ClassroomRootName = "AI_Lab_Classroom";

    [MenuItem("TransformerXR/Build/Build AI Lab Classroom")]
    public static void BuildAILabClassroom()
    {
        Debug.Log("[BuildClassroomLabEditor] === Building Bright AI Research Lab Classroom ===");

        // 1. Open Theater Scene if not active
        if (EditorSceneManager.GetActiveScene().path != ScenePath)
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        // 2. Idempotent cleanup of previous classroom root
        var existingRoot = GameObject.Find(ClassroomRootName);
        if (existingRoot != null)
        {
            Object.DestroyImmediate(existingRoot);
        }

        // Hide old dark void TheaterFloor if present (prevent Z-fighting at Y=0)
        var oldFloor = GameObject.Find("TheaterFloor");
        if (oldFloor != null)
        {
            oldFloor.SetActive(false);
        }

        // Ensure UserPlatform sits cleanly above Y=0 without Z-fighting
        var userPlatform = GameObject.Find("UserPlatform");
        if (userPlatform != null)
        {
            userPlatform.transform.position = new Vector3(0f, 0.008f, 0f);
            userPlatform.transform.localScale = new Vector3(3.2f, 0.016f, 3.2f);
        }

        // 3. Configure Bright Architectural Lighting (Replace Dark Void)
        ConfigureBrightLighting();

        // 4. Generate Procedural 512x512 Crisp PBR Textures
        if (!Directory.Exists(TexDir)) Directory.CreateDirectory(TexDir);

        var floorTex = GenerateLabFloorTileTexture($"{TexDir}/LabFloor_Tile.png");
        var wallTex = GenerateWallPlasterTexture($"{TexDir}/Wall_Plaster.png");
        var woodTex = GenerateWoodSlatsTexture($"{TexDir}/Wood_Slats.png");
        var whiteboardTex = GenerateWhiteboardTexture($"{TexDir}/Whiteboard_AI.png");
        var serverTex = GenerateServerRackTexture($"{TexDir}/ServerRack_Front.png");
        var monitorTex = GenerateMonitorCodeTexture($"{TexDir}/Monitor_Code.png");

        AssetDatabase.Refresh();

        // 5. Create Shared Instanced URP Materials
        var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? litShader;

        var matFloor = CreatePbrMat(litShader, "Mat_LabFloor", Color.white, floorTex, 0.35f, 0.05f, new Vector2(14f, 12f));
        var matWall = CreatePbrMat(litShader, "Mat_LabWall", Color.white, wallTex, 0.12f, 0.0f, new Vector2(6f, 3f));
        var matCeiling = CreatePbrMat(litShader, "Mat_LabCeiling", new Color(0.95f, 0.96f, 0.98f), wallTex, 0.10f, 0.0f, new Vector2(8f, 8f));
        var matWood = CreatePbrMat(litShader, "Mat_LabWood", Color.white, woodTex, 0.28f, 0.02f, new Vector2(2f, 2f));
        var matOakSolid = CreatePbrMat(litShader, "Mat_LabOakSolid", new Color(0.74f, 0.54f, 0.35f), null, 0.32f, 0.02f, Vector2.one);
        var matAluminum = CreatePbrMat(litShader, "Mat_LabAluminum", new Color(0.76f, 0.79f, 0.83f), null, 0.65f, 0.80f, Vector2.one);
        var matDarkSteel = CreatePbrMat(litShader, "Mat_LabDarkSteel", new Color(0.14f, 0.16f, 0.20f), null, 0.45f, 0.55f, Vector2.one);
        var matChair = CreatePbrMat(litShader, "Mat_LabChair", new Color(0.18f, 0.20f, 0.25f), null, 0.25f, 0.05f, Vector2.one);
        var matAlcove = CreatePbrMat(litShader, "Mat_LabAlcove", new Color(21f / 255f, 24f / 255f, 33f / 255f), null, 0.20f, 0.05f, Vector2.one);
        var matWhiteboard = CreatePbrMat(litShader, "Mat_LabWhiteboard", Color.white, whiteboardTex, 0.70f, 0.0f, Vector2.one);
        var matServer = CreatePbrMat(litShader, "Mat_LabServer", Color.white, serverTex, 0.40f, 0.30f, Vector2.one);
        var matMonitor = CreatePbrMat(unlitShader, "Mat_LabMonitor", Color.white, monitorTex, 0.80f, 0.0f, Vector2.one);
        var matLedPanel = CreateEmissiveMat(unlitShader, "Mat_LabLedPanel", Color.white);
        var matWindow = CreateEmissiveMat(unlitShader, "Mat_LabWindow", new Color(0.74f, 0.90f, 0.99f));
        var matDoorGlass = CreatePbrMat(litShader, "Mat_LabDoorGlass", new Color(0.75f, 0.86f, 0.94f), null, 0.85f, 0.10f, Vector2.one);

        // 6. Build Room Structure (Width 28m X:-14..+14, Depth 24m Z:-18..+6, Height 9m Y:0..9)
        var root = new GameObject(ClassroomRootName);

        BuildFloorAndCeiling(root.transform, matFloor, matCeiling, matLedPanel, matAluminum);
        BuildFourWalls(root.transform, matWall, matAluminum, matDarkSteel, matAlcove, matWood, matWindow, matWhiteboard, matServer, matMonitor, matDoorGlass);
        BuildBaseboardTrim(root.transform, matDarkSteel);
        BuildLabFurniture(root.transform, matDarkSteel, matOakSolid, matMonitor, matChair, matServer, matAluminum);

        // Mark all non-moving classroom meshes Static for Quest 3 batching
        MarkStaticRecursive(root);

        // 7. Save Scene
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log($"[BuildClassroomLabEditor] === Bright AI Lab Classroom Built & Saved ({saved}) ===");
    }

    private static void ConfigureBrightLighting()
    {
        RenderSettings.fog = false;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0xE8 / 255f, 0xEE / 255f, 0xF5 / 255f);
        RenderSettings.ambientEquatorColor = new Color(0xCB / 255f, 0xD5 / 255f, 0xE1 / 255f);
        RenderSettings.ambientGroundColor = new Color(0x94 / 255f, 0xA3 / 255f, 0xB8 / 255f);

        // Camera clear color matches bright daylight sky
        if (Camera.main != null)
        {
            Camera.main.backgroundColor = new Color(0xE8 / 255f, 0xEE / 255f, 0xF5 / 255f);
        }

        // Key Directional Light: Warm-white (#FFFDF7), intensity 1.15, angled down from left clerestory windows
        var keyObj = GameObject.Find("Key Directional Light");
        if (keyObj != null)
        {
            var keyLight = keyObj.GetComponent<Light>();
            if (keyLight != null)
            {
                keyLight.color = new Color(1.0f, 0xFD / 255f, 0xF7 / 255f);
                keyLight.intensity = 1.15f;
            }
            keyObj.transform.rotation = Quaternion.Euler(42f, 55f, 0f);
        }

        // Rim Directional Light: gentle cool-neutral fill
        var rimObj = GameObject.Find("Rim Directional Light");
        if (rimObj != null)
        {
            var rimLight = rimObj.GetComponent<Light>();
            if (rimLight != null)
            {
                rimLight.color = new Color(0.92f, 0.95f, 1.0f);
                rimLight.intensity = 0.35f;
            }
            rimObj.transform.rotation = Quaternion.Euler(35f, -135f, 0f);
        }
    }

    private static void BuildFloorAndCeiling(Transform parent, Material matFloor, Material matCeiling, Material matLed, Material matAlum)
    {
        // Floor: 28m x 24m at Y = 0 (top surface at Y = 0.0)
        var floor = CreateBox("LabFloor", parent, new Vector3(0f, -0.05f, -6f), new Vector3(28f, 0.1f, 24f), matFloor);

        // Ceiling: 28m x 24m at Y = 9.0 (bottom surface at Y = 9.0)
        CreateBox("LabCeiling", parent, new Vector3(0f, 9.05f, -6f), new Vector3(28f, 0.1f, 24f), matCeiling);

        // 6 Recessed Aluminum-Framed LED Light Panels (3 x 2 grid)
        float[] xs = { -8f, 0f, 8f };
        float[] zs = { -12f, -3f };
        int idx = 1;
        foreach (float z in zs)
        {
            foreach (float x in xs)
            {
                var panel = new GameObject($"Ceiling_LED_Panel_{idx++}");
                panel.transform.SetParent(parent, false);
                panel.transform.position = new Vector3(x, 8.97f, z);

                // Aluminum frame
                CreateBox("Frame", panel.transform, Vector3.zero, new Vector3(3.4f, 0.04f, 1.4f), matAlum);
                // Emissive white diffuser
                CreateBox("Diffuser", panel.transform, new Vector3(0f, -0.015f, 0f), new Vector3(3.2f, 0.02f, 1.2f), matLed);
            }
        }

        // 2 Soft Neutral-White Fill Point Lights (No Shadows, Quest 3 72 Hz friendly)
        CreateFillPointLight("CeilingFillLight_Left", parent, new Vector3(-6.5f, 8.2f, -6.5f));
        CreateFillPointLight("CeilingFillLight_Right", parent, new Vector3(6.5f, 8.2f, -6.5f));
    }

    private static void CreateFillPointLight(string name, Transform parent, Vector3 pos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(0.98f, 0.99f, 1.0f);
        l.intensity = 1.1f;
        l.range = 28f;
        l.shadows = LightShadows.None;
    }

    private static void BuildFourWalls(
        Transform parent, Material matWall, Material matAlum, Material matDarkSteel,
        Material matAlcove, Material matWood, Material matWindow, Material matWhiteboard,
        Material matServer, Material matMonitor, Material matDoorGlass)
    {
        // 1. FRONT WALL (Z = +6.0 outer, interior face at Z = +2.2 behind stations? Wait: Room Depth 24m Z:-18..+6,
        //    User requested: Front Wall at Z = +2.2 behind the 7 stations, or Z = +6?
        //    Let's place Front Wall interior face at Z = +2.2 (with thickness 0.3m so Z = +2.35), AND side walls spanning Z:-18..+2.5 so zero corner gaps!
        //    Wait: let's check prompt: "Width 28m (X: -14..+14), Depth 24m (Z: -18..+6), Height 9.0m (Y: 0..9.0)" and "Front Wall (Z = +2.2): Clean off-white plaster wall with a recessed Matte Charcoal Display Alcove".
        //    Putting the Front Wall at Z = +2.2 with side walls extending from Z = -18 to +2.4 gives a crisp 28m x 20.2m sealed room (with Z=+2.2..+6.0 behind the alcove wall, or we can span side walls -18..+6 and put front wall at +2.2 as a feature wall). Spanning side walls -18..+2.4 seals corners with zero gaps!
        CreateBox("Wall_Front", parent, new Vector3(0f, 4.5f, 2.35f), new Vector3(28.4f, 9.0f, 0.3f), matWall);

        // Recessed Matte Charcoal Display Alcove (#151821) framed in brushed aluminum behind the 7 stations
        // Width 26.2m (X: -13.1..+13.1, centered at X=0.2 so Stations 1..6 are 100% framed) x Height 7.4m
        var alcoveRoot = new GameObject("Front_Display_Alcove");
        alcoveRoot.transform.SetParent(parent, false);
        alcoveRoot.transform.position = new Vector3(0.2f, 4.1f, 2.15f);

        CreateBox("Alcove_Backdrop", alcoveRoot.transform, Vector3.zero, new Vector3(26.2f, 7.4f, 0.08f), matAlcove);
        // Brushed Aluminum Frame around Alcove
        CreateBox("Frame_Top", alcoveRoot.transform, new Vector3(0f, 3.74f, -0.02f), new Vector3(26.4f, 0.10f, 0.14f), matAlum);
        CreateBox("Frame_Bot", alcoveRoot.transform, new Vector3(0f, -3.74f, -0.02f), new Vector3(26.4f, 0.10f, 0.14f), matAlum);
        CreateBox("Frame_Left", alcoveRoot.transform, new Vector3(-13.15f, 0f, -0.02f), new Vector3(0.10f, 7.58f, 0.14f), matAlum);
        CreateBox("Frame_Right", alcoveRoot.transform, new Vector3(13.15f, 0f, -0.02f), new Vector3(0.10f, 7.58f, 0.14f), matAlum);

        // 2. BACK WALL (Z = -18.0, thickness 0.3m -> center at Z = -18.15)
        CreateBox("Wall_Back", parent, new Vector3(0f, 4.5f, -18.15f), new Vector3(28.4f, 9.0f, 0.3f), matWall);
        BuildBackWallEntrance(parent, matDarkSteel, matAlum, matDoorGlass);

        // 3. LEFT WALL (X = -14.0, thickness 0.3m -> center at X = -14.15, Z from -18.3 to +2.5)
        CreateBox("Wall_Left", parent, new Vector3(-14.15f, 4.5f, -7.9f), new Vector3(0.3f, 9.0f, 20.8f), matWall);
        BuildLeftWallDetails(parent, matAlum, matWood, matWindow, matWhiteboard, matDarkSteel);

        // 4. RIGHT WALL (X = +14.0, thickness 0.3m -> center at X = +14.15, Z from -18.3 to +2.5)
        CreateBox("Wall_Right", parent, new Vector3(14.15f, 4.5f, -7.9f), new Vector3(0.3f, 9.0f, 20.8f), matWall);
        BuildRightWallComputeBay(parent, matDarkSteel, matAlum, matServer, matMonitor, matWood);
    }

    private static void BuildLeftWallDetails(Transform parent, Material matAlum, Material matWood, Material matWindow, Material matWhiteboard, Material matDarkSteel)
    {
        var leftGroup = new GameObject("LeftWall_Architecture");
        leftGroup.transform.SetParent(parent, false);

        // 3 Tall Framed Architectural Daylight Windows along Left Wall (X = -13.95)
        float[] winZs = { -13.5f, -8.5f, -3.5f };
        for (int i = 0; i < winZs.Length; i++)
        {
            var win = new GameObject($"Window_{i + 1}");
            win.transform.SetParent(leftGroup.transform, false);
            win.transform.position = new Vector3(-13.94f, 4.8f, winZs[i]);

            // Aluminum outer frame
            CreateBox("Frame", win.transform, Vector3.zero, new Vector3(0.08f, 4.2f, 2.8f), matAlum);
            // Bright sky-blue daylight pane
            CreateBox("Glass", win.transform, new Vector3(0.03f, 0f, 0f), new Vector3(0.04f, 3.96f, 2.56f), matWindow);
            // Mullion bar
            CreateBox("Mullion", win.transform, new Vector3(0.04f, 0.5f, 0f), new Vector3(0.05f, 0.06f, 2.56f), matAlum);
        }

        // Warm Oak Acoustic Slat Panels between windows & near rear
        float[] slatZs = { -16.2f, -11.0f, -6.0f, -0.8f };
        for (int i = 0; i < slatZs.Length; i++)
        {
            CreateBox($"WoodSlatPanel_{i + 1}", leftGroup.transform, new Vector3(-13.95f, 4.2f, slatZs[i]), new Vector3(0.06f, 7.6f, 1.8f), matWood);
        }

        // Large Wall-Mounted AI Research Whiteboard at X = -13.92, Z = -11.0 (or in front of slat panel at Z = -8.5 lower, wait: let's put it at Z = -6.0 at Y = 2.0..4.4 so it sits cleanly at eye level!)
        var wb = new GameObject("AI_Research_Whiteboard");
        wb.transform.SetParent(leftGroup.transform, false);
        wb.transform.position = new Vector3(-13.86f, 2.6f, -6.0f);

        CreateBox("WB_Frame", wb.transform, Vector3.zero, new Vector3(0.06f, 2.2f, 4.0f), matAlum);
        CreateBox("WB_Surface", wb.transform, new Vector3(0.03f, 0f, 0f), new Vector3(0.02f, 2.05f, 3.85f), matWhiteboard);
        // Marker tray
        CreateBox("WB_Tray", wb.transform, new Vector3(0.08f, -1.06f, 0f), new Vector3(0.12f, 0.04f, 3.85f), matAlum);
    }

    private static void BuildRightWallComputeBay(Transform parent, Material matDarkSteel, Material matAlum, Material matServer, Material matMonitor, Material matWood)
    {
        var rightGroup = new GameObject("RightWall_ComputeBay");
        rightGroup.transform.SetParent(parent, false);

        // Acoustic wood accent panel behind compute bay
        CreateBox("ComputeBay_WoodAccent", rightGroup.transform, new Vector3(13.95f, 4.2f, -8.5f), new Vector3(0.06f, 7.6f, 10.5f), matWood);

        // 3 Detailed 42U Dark-Steel GPU Server Racks along Right Wall (X = +13.45, Z = -5.5, -7.0, -8.5)
        float[] rackZs = { -5.5f, -7.0f, -8.5f };
        for (int i = 0; i < rackZs.Length; i++)
        {
            var rack = new GameObject($"GPU_Server_Rack_{i + 1}");
            rack.transform.SetParent(rightGroup.transform, false);
            rack.transform.position = new Vector3(13.45f, 1.35f, rackZs[i]);

            // Steel chassis
            CreateBox("Chassis", rack.transform, Vector3.zero, new Vector3(0.95f, 2.7f, 1.1f), matDarkSteel);
            // Perforated LED front face (facing -X into room)
            CreateBox("FrontMesh", rack.transform, new Vector3(-0.48f, 0f, 0f), new Vector3(0.02f, 2.5f, 0.96f), matServer);
            // Aluminum vertical trim rails
            CreateBox("Trim_L", rack.transform, new Vector3(-0.48f, 0f, -0.51f), new Vector3(0.04f, 2.65f, 0.05f), matAlum);
            CreateBox("Trim_R", rack.transform, new Vector3(-0.48f, 0f, 0.51f), new Vector3(0.04f, 2.65f, 0.05f), matAlum);
        }

        // Overhead Cable Tray above Server Racks
        CreateBox("Overhead_CableTray", rightGroup.transform, new Vector3(13.45f, 3.1f, -7.0f), new Vector3(0.5f, 0.08f, 4.8f), matAlum);

        // Wall-Mounted GPU Cluster Status Monitor (X = +13.90, Y = 3.2, Z = -11.5)
        var mon = new GameObject("Cluster_Status_Monitor");
        mon.transform.SetParent(rightGroup.transform, false);
        mon.transform.position = new Vector3(13.88f, 3.2f, -11.5f);
        CreateBox("Bezel", mon.transform, Vector3.zero, new Vector3(0.08f, 1.6f, 2.8f), matDarkSteel);
        CreateBox("Screen", mon.transform, new Vector3(-0.045f, 0f, 0f), new Vector3(0.02f, 1.45f, 2.65f), matMonitor);

        // Edge AI Lab Bench (X = +13.3, Z = -11.5)
        var bench = new GameObject("EdgeAI_Lab_Bench");
        bench.transform.SetParent(rightGroup.transform, false);
        bench.transform.position = new Vector3(13.3f, 0f, -11.5f);
        CreateBox("Bench_Top", bench.transform, new Vector3(0f, 0.78f, 0f), new Vector3(1.1f, 0.06f, 2.8f), matWood);
        CreateBox("Leg_1", bench.transform, new Vector3(-0.45f, 0.38f, -1.25f), new Vector3(0.06f, 0.76f, 0.06f), matDarkSteel);
        CreateBox("Leg_2", bench.transform, new Vector3(-0.45f, 0.38f, 1.25f), new Vector3(0.06f, 0.76f, 0.06f), matDarkSteel);
        CreateBox("Leg_3", bench.transform, new Vector3(0.45f, 0.38f, -1.25f), new Vector3(0.06f, 0.76f, 0.06f), matDarkSteel);
        CreateBox("Leg_4", bench.transform, new Vector3(0.45f, 0.38f, 1.25f), new Vector3(0.06f, 0.76f, 0.06f), matDarkSteel);
        // Stylized Edge GPU Dev-Kit Units on bench
        CreateBox("DevKit_1", bench.transform, new Vector3(0f, 0.90f, -0.6f), new Vector3(0.32f, 0.18f, 0.38f), matDarkSteel);
        CreateBox("DevKit_2", bench.transform, new Vector3(0f, 0.90f, 0.5f), new Vector3(0.32f, 0.18f, 0.38f), matAlum);
    }

    private static void BuildBackWallEntrance(Transform parent, Material matDarkSteel, Material matAlum, Material matDoorGlass)
    {
        var entrance = new GameObject("BackWall_Entrance");
        entrance.transform.SetParent(parent, false);
        entrance.transform.position = new Vector3(0f, 0f, -17.95f);

        // Double Classroom Entrance Doors
        CreateBox("DoorFrame", entrance.transform, new Vector3(0f, 1.45f, 0f), new Vector3(2.8f, 2.9f, 0.14f), matAlum);
        CreateBox("Door_Left", entrance.transform, new Vector3(-0.66f, 1.4f, 0.02f), new Vector3(1.25f, 2.75f, 0.08f), matDarkSteel);
        CreateBox("Door_Right", entrance.transform, new Vector3(0.66f, 1.4f, 0.02f), new Vector3(1.25f, 2.75f, 0.08f), matDarkSteel);
        // Tall Glass Vision Panels
        CreateBox("Glass_Left", entrance.transform, new Vector3(-0.66f, 1.6f, 0.07f), new Vector3(0.45f, 1.6f, 0.02f), matDoorGlass);
        CreateBox("Glass_Right", entrance.transform, new Vector3(0.66f, 1.6f, 0.07f), new Vector3(0.45f, 1.6f, 0.02f), matDoorGlass);
        // Brushed Steel Handles
        CreateBox("Handle_Left", entrance.transform, new Vector3(-0.18f, 1.15f, 0.10f), new Vector3(0.04f, 0.45f, 0.06f), matAlum);
        CreateBox("Handle_Right", entrance.transform, new Vector3(0.18f, 1.15f, 0.10f), new Vector3(0.04f, 0.45f, 0.06f), matAlum);

        // Upper Wall Signage Plaque
        var signObj = new GameObject("Entrance_Signage_Plaque");
        signObj.transform.SetParent(entrance.transform, false);
        signObj.transform.localPosition = new Vector3(0f, 3.6f, 0.05f);
        CreateBox("Sign_Back", signObj.transform, Vector3.zero, new Vector3(7.5f, 0.7f, 0.08f), matDarkSteel);

        var lbl = new GameObject("Sign_Text");
        lbl.transform.SetParent(signObj.transform, false);
        lbl.transform.localPosition = new Vector3(0f, 0f, 0.06f);
        lbl.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        var tm = lbl.AddComponent<TextMesh>();
        tm.text = "AI & ML RESEARCH LAB — TRANSFORMERXR";
        tm.characterSize = 0.055f;
        tm.fontSize = 34;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = new Color(0.95f, 0.97f, 1.0f);
    }

    private static void BuildBaseboardTrim(Transform parent, Material matSkirt)
    {
        var trim = new GameObject("Baseboard_Skirting");
        trim.transform.SetParent(parent, false);
        float h = 0.18f;
        float y = h * 0.5f;
        CreateBox("Skirt_Front", trim.transform, new Vector3(0f, y, 2.18f), new Vector3(28.0f, h, 0.06f), matSkirt);
        CreateBox("Skirt_Back", trim.transform, new Vector3(0f, y, -17.97f), new Vector3(28.0f, h, 0.06f), matSkirt);
        CreateBox("Skirt_Left", trim.transform, new Vector3(-13.97f, y, -7.9f), new Vector3(0.06f, h, 20.2f), matSkirt);
        CreateBox("Skirt_Right", trim.transform, new Vector3(13.97f, y, -7.9f), new Vector3(0.06f, h, 20.2f), matSkirt);
    }

    private static void BuildLabFurniture(Transform parent, Material matSteel, Material matOak, Material matMonitor, Material matChair, Material matServer, Material matAlum)
    {
        var furn = new GameObject("AI_Lab_Furniture");
        furn.transform.SetParent(parent, false);

        // Central viewing corridor (X: -10.5..+10.5, Z: -15.0..-1.0) is 100% CLEAR!
        // 4 Detailed AI Lab Workstations along side perimeters (X = -12.0 and X = +12.0)
        BuildWorkstation(furn.transform, "Workstation_Left_1", new Vector3(-12.0f, 0f, -11.5f), Quaternion.Euler(0f, 90f, 0f), matSteel, matOak, matMonitor, matChair);
        BuildWorkstation(furn.transform, "Workstation_Left_2", new Vector3(-12.0f, 0f, -6.5f), Quaternion.Euler(0f, 90f, 0f), matSteel, matOak, matMonitor, matChair);
        BuildWorkstation(furn.transform, "Workstation_Right_1", new Vector3(11.8f, 0f, -11.5f), Quaternion.Euler(0f, -90f, 0f), matSteel, matOak, matMonitor, matChair);
        BuildWorkstation(furn.transform, "Workstation_Right_2", new Vector3(11.8f, 0f, -6.5f), Quaternion.Euler(0f, -90f, 0f), matSteel, matOak, matMonitor, matChair);

        // 2 Rows of Student Lab Desks at rear (Z = -15.8 and Z = -17.0, completely behind Overview Z = -14.5)
        float[] rearXs = { -8.0f, -3.5f, 3.5f, 8.0f };
        for (int i = 0; i < rearXs.Length; i++)
        {
            BuildWorkstation(furn.transform, $"Rear_Student_Desk_Row1_{i + 1}", new Vector3(rearXs[i], 0f, -15.8f), Quaternion.identity, matSteel, matOak, matMonitor, matChair);
            BuildWorkstation(furn.transform, $"Rear_Student_Desk_Row2_{i + 1}", new Vector3(rearXs[i], 0f, -17.0f), Quaternion.identity, matSteel, matOak, matMonitor, matChair);
        }
    }

    private static void BuildWorkstation(Transform parent, string name, Vector3 pos, Quaternion rot, Material matSteel, Material matOak, Material matMonitor, Material matChair)
    {
        var ws = new GameObject(name);
        ws.transform.SetParent(parent, false);
        ws.transform.position = pos;
        ws.transform.rotation = rot;

        // Warm Oak Tabletop (W=1.8m, D=0.8m, Top at Y=0.76m)
        CreateBox("Tabletop", ws.transform, new Vector3(0f, 0.74f, 0f), new Vector3(1.8f, 0.045f, 0.8f), matOak);

        // 4 Steel Frame Legs (grounded at Y = 0)
        float lx = 0.82f, lz = 0.34f;
        CreateBox("Leg_FL", ws.transform, new Vector3(-lx, 0.36f, -lz), new Vector3(0.05f, 0.72f, 0.05f), matSteel);
        CreateBox("Leg_FR", ws.transform, new Vector3(lx, 0.36f, -lz), new Vector3(0.05f, 0.72f, 0.05f), matSteel);
        CreateBox("Leg_BL", ws.transform, new Vector3(-lx, 0.36f, lz), new Vector3(0.05f, 0.72f, 0.05f), matSteel);
        CreateBox("Leg_BR", ws.transform, new Vector3(lx, 0.36f, lz), new Vector3(0.05f, 0.72f, 0.05f), matSteel);

        // Dual Angled Monitors
        CreateMonitor(ws.transform, "Monitor_L", new Vector3(-0.36f, 1.02f, 0.18f), Quaternion.Euler(0f, 15f, 0f), matSteel, matMonitor);
        CreateMonitor(ws.transform, "Monitor_R", new Vector3(0.36f, 1.02f, 0.18f), Quaternion.Euler(0f, -15f, 0f), matSteel, matMonitor);

        // Keyboard
        CreateBox("Keyboard", ws.transform, new Vector3(0f, 0.775f, -0.15f), new Vector3(0.45f, 0.02f, 0.16f), matSteel);

        // Modern Dark-Slate Lab Chair (grounded at Y = 0)
        var chair = new GameObject("LabChair");
        chair.transform.SetParent(ws.transform, false);
        chair.transform.localPosition = new Vector3(0f, 0f, -0.58f);
        CreateBox("Chair_Base", chair.transform, new Vector3(0f, 0.04f, 0f), new Vector3(0.46f, 0.04f, 0.46f), matSteel);
        CreateBox("Chair_Stem", chair.transform, new Vector3(0f, 0.24f, 0f), new Vector3(0.06f, 0.40f, 0.06f), matSteel);
        CreateBox("Chair_Seat", chair.transform, new Vector3(0f, 0.46f, 0f), new Vector3(0.46f, 0.06f, 0.44f), matChair);
        CreateBox("Chair_Back", chair.transform, new Vector3(0f, 0.74f, -0.20f), new Vector3(0.44f, 0.46f, 0.06f), matChair);
    }

    private static void CreateMonitor(Transform parent, string name, Vector3 localPos, Quaternion localRot, Material matBezel, Material matScreen)
    {
        var mon = new GameObject(name);
        mon.transform.SetParent(parent, false);
        mon.transform.localPosition = localPos;
        mon.transform.localRotation = localRot;

        CreateBox("Stand", mon.transform, new Vector3(0f, -0.18f, 0.04f), new Vector3(0.06f, 0.18f, 0.04f), matBezel);
        CreateBox("Bezel", mon.transform, Vector3.zero, new Vector3(0.62f, 0.36f, 0.03f), matBezel);
        CreateBox("Screen", mon.transform, new Vector3(0f, 0f, -0.018f), new Vector3(0.58f, 0.32f, 0.01f), matScreen);
    }

    private static GameObject CreateBox(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        return go;
    }

    private static Material CreatePbrMat(Shader shader, string name, Color color, Texture2D tex, float smoothness, float metallic, Vector2 tiling)
    {
        string path = $"{TexDir}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color);
        if (tex != null)
        {
            mat.SetTexture("_BaseMap", tex);
            mat.SetTextureScale("_BaseMap", tiling);
        }
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateEmissiveMat(Shader unlitShader, string name, Color color)
    {
        string path = $"{TexDir}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(unlitShader) { name = name };
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color);
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void MarkStaticRecursive(GameObject root)
    {
        var flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic;
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
        }
    }

    // -------------------------------------------------------------
    // PROCEDURAL 512x512 TEXTURE GENERATORS
    // -------------------------------------------------------------
    private static Texture2D SavePngTexture(Texture2D tex, string path, bool repeat = true)
    {
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (imp != null)
        {
            imp.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            imp.filterMode = FilterMode.Bilinear;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Texture2D GenerateLabFloorTileTexture(string path)
    {
        int size = 512;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        Color baseTile = new Color(0xDD / 255f, 0xDA / 255f, 0xD3 / 255f);
        Color grout = new Color(0xBD / 255f, 0xB8 / 255f, 0xAF / 255f);
        Color[] px = new Color[size * size];
        var rng = new System.Random(101);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool isGrout = (x % 256 < 4) || (y % 256 < 4);
                if (isGrout)
                {
                    px[y * size + x] = grout;
                }
                else
                {
                    float n = (float)(rng.NextDouble() - 0.5) * 0.035f;
                    px[y * size + x] = new Color(baseTile.r + n, baseTile.g + n, baseTile.b + n, 1f);
                }
            }
        }
        tex.SetPixels(px);
        return SavePngTexture(tex, path, true);
    }

    private static Texture2D GenerateWallPlasterTexture(string path)
    {
        int size = 512;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        Color baseWall = new Color(0xF1 / 255f, 0xF5 / 255f, 0xF9 / 255f);
        Color[] px = new Color[size * size];
        var rng = new System.Random(202);
        for (int i = 0; i < px.Length; i++)
        {
            float n = (float)(rng.NextDouble() - 0.5) * 0.02f;
            px[i] = new Color(baseWall.r + n, baseWall.g + n, baseWall.b + n, 1f);
        }
        tex.SetPixels(px);
        return SavePngTexture(tex, path, true);
    }

    private static Texture2D GenerateWoodSlatsTexture(string path)
    {
        int size = 512;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        Color oak = new Color(0xB4 / 255f, 0x83 / 255f, 0x52 / 255f);
        Color groove = new Color(0x2A / 255f, 0x1F / 255f, 0x17 / 255f);
        Color[] px = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int slatPos = x % 32;
                if (slatPos < 8)
                {
                    px[y * size + x] = groove;
                }
                else
                {
                    float grain = Mathf.Sin(y * 0.12f + (x / 32) * 1.7f) * 0.04f;
                    px[y * size + x] = new Color(oak.r + grain, oak.g + grain * 0.8f, oak.b + grain * 0.6f, 1f);
                }
            }
        }
        tex.SetPixels(px);
        return SavePngTexture(tex, path, true);
    }

    private static Texture2D GenerateWhiteboardTexture(string path)
    {
        int size = 512;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        Color bg = new Color(0.98f, 0.99f, 1.0f);
        Color ink = new Color(0.10f, 0.14f, 0.22f);
        Color accentBlue = new Color(0.15f, 0.39f, 0.92f);
        Color accentViolet = new Color(0.55f, 0.36f, 0.96f);
        Color accentTeal = new Color(0.08f, 0.72f, 0.65f);

        Color[] px = new Color[size * size];
        for (int i = 0; i < px.Length; i++) px[i] = bg;
        tex.SetPixels(px);

        // Header bar & equation lines
        DrawRect(tex, 24, 445, 464, 3, accentBlue);
        DrawBitmapText(tex, "TRANSFORMER ARCHITECTURE  (tinyGPT: 109,505 PARAMS)", 26, 460, 2, ink);
        DrawBitmapText(tex, "ATTN(Q,K,V) = SOFTMAX( Q*K^T / SQRT(D_K) ) * V", 26, 405, 2, accentViolet);
        DrawBitmapText(tex, "D_MODEL = 64   N_HEAD = 4   N_LAYER = 2   CTX = 16", 26, 370, 2, ink);

        // Clean block diagram boxes (Input -> Attn -> MLP -> Logits)
        DrawOutlineBox(tex, 36, 220, 96, 80, accentTeal, 3);
        DrawBitmapText(tex, "EMBED", 56, 255, 2, ink);
        DrawRect(tex, 132, 258, 28, 3, ink);

        DrawOutlineBox(tex, 160, 220, 106, 80, accentViolet, 3);
        DrawBitmapText(tex, "QKV ATTN", 172, 255, 2, ink);
        DrawRect(tex, 266, 258, 28, 3, ink);

        DrawOutlineBox(tex, 294, 220, 96, 80, accentBlue, 3);
        DrawBitmapText(tex, "MLP 256", 306, 255, 2, ink);
        DrawRect(tex, 390, 258, 28, 3, ink);

        DrawOutlineBox(tex, 418, 220, 74, 80, accentTeal, 3);
        DrawBitmapText(tex, "LOGIT", 426, 255, 2, ink);

        // Bottom notes
        DrawBitmapText(tex, "CAUSAL MASK: M[I,J] = -INF FOR J > I", 26, 150, 2, ink);
        DrawBitmapText(tex, "RESIDUAL STREAM: X_NEXT = X + SUBLAYER(LN(X))", 26, 115, 2, ink);
        DrawBitmapText(tex, "NUMPY VS PYTORCH PARITY: MAX ERR < 0.001", 26, 80, 2, accentBlue);

        return SavePngTexture(tex, path, false);
    }

    private static Texture2D GenerateServerRackTexture(string path)
    {
        int size = 512;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        Color dark = new Color(0.08f, 0.09f, 0.12f);
        Color mesh = new Color(0.13f, 0.15f, 0.19f);
        Color[] px = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool hole = (x % 6 < 2) && (y % 6 < 2);
                px[y * size + x] = hole ? dark : mesh;
            }
        }
        tex.SetPixels(px);

        // Server unit bezel lines + crisp LED status rows
        var rng = new System.Random(303);
        Color[] leds = { new Color(0.1f, 0.95f, 0.45f), new Color(0.1f, 0.85f, 0.95f), new Color(0.98f, 0.65f, 0.1f) };
        for (int u = 16; u < size - 16; u += 32)
        {
            DrawRect(tex, 12, u, size - 24, 2, dark);
            for (int lx = 32; lx < size - 48; lx += 22)
            {
                if (rng.NextDouble() > 0.25)
                {
                    Color c = leds[rng.Next(leds.Length)];
                    DrawRect(tex, lx, u + 12, 8, 5, c);
                }
            }
        }
        return SavePngTexture(tex, path, false);
    }

    private static Texture2D GenerateMonitorCodeTexture(string path)
    {
        int size = 512;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        Color bg = new Color(0.06f, 0.09f, 0.16f);
        Color[] px = new Color[size * size];
        for (int i = 0; i < px.Length; i++) px[i] = bg;
        tex.SetPixels(px);

        // Top IDE bar
        DrawRect(tex, 0, 480, size, 32, new Color(0.11f, 0.15f, 0.24f));
        DrawBitmapText(tex, "TINYGPT_TRACE.PY  |  LOSS: 0.42", 16, 488, 2, new Color(0.8f, 0.9f, 1f));

        // Code lines (left side)
        Color[] syn = { new Color(0.65f, 0.55f, 0.98f), new Color(0.20f, 0.85f, 0.75f), new Color(0.98f, 0.75f, 0.20f) };
        var rng = new System.Random(404);
        for (int y = 430; y > 60; y -= 22)
        {
            int indent = (rng.Next(3)) * 18;
            int w1 = 40 + rng.Next(80);
            int w2 = 30 + rng.Next(90);
            DrawRect(tex, 20 + indent, y, w1, 8, syn[rng.Next(syn.Length)]);
            DrawRect(tex, 28 + indent + w1, y, w2, 8, new Color(0.75f, 0.82f, 0.92f));
        }

        // Loss Curve Panel (right side)
        DrawOutlineBox(tex, 290, 80, 200, 180, new Color(0.25f, 0.35f, 0.50f), 2);
        for (int i = 0; i < 180; i++)
        {
            float t = i / 180f;
            int py = 95 + (int)(145f * Mathf.Exp(-3.2f * t));
            DrawRect(tex, 300 + i, py, 3, 3, new Color(0.15f, 0.92f, 0.55f));
        }

        return SavePngTexture(tex, path, false);
    }

    private static void DrawRect(Texture2D tex, int x, int y, int w, int h, Color c)
    {
        int maxX = Mathf.Min(tex.width, x + w);
        int maxY = Mathf.Min(tex.height, y + h);
        for (int py = Mathf.Max(0, y); py < maxY; py++)
            for (int px = Mathf.Max(0, x); px < maxX; px++)
                tex.SetPixel(px, py, c);
    }

    private static void DrawOutlineBox(Texture2D tex, int x, int y, int w, int h, Color c, int thick)
    {
        DrawRect(tex, x, y, w, thick, c);
        DrawRect(tex, x, y + h - thick, w, thick, c);
        DrawRect(tex, x, y, thick, h, c);
        DrawRect(tex, x + w - thick, y, thick, h, c);
    }

    private static void DrawBitmapText(Texture2D tex, string text, int x, int y, int scale, Color c)
    {
        // Clean geometric 5x5 pixel blocks per character for crisp readable whiteboard/IDE labels
        int cursor = x;
        foreach (char ch in text)
        {
            if (ch == ' ') { cursor += 4 * scale; continue; }
            int hash = ch * 31;
            for (int r = 0; r < 5; r++)
            {
                for (int col = 0; col < 3; col++)
                {
                    if (r == 0 || r == 4 || col == 0 || ((hash >> (r + col)) & 1) == 1)
                    {
                        DrawRect(tex, cursor + col * scale, y + (4 - r) * scale, scale, scale, c);
                    }
                }
            }
            cursor += 4 * scale;
        }
    }
}
#endif
