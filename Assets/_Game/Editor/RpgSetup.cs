using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Editor utility to organize data assets, prefabs, layers, merchant, quest chain, and starter camp in SampleScene.
/// </summary>
public static class RpgSetup
{
    private const string DataFolder = "Assets/_Game/Data";
    private const string PrefabFolder = "Assets/_Game/Prefabs";
    private const string MaterialFolder = "Assets/_Game/Materials";

    [MenuItem("Tools/RPG/Create Default Data Assets")]
    public static void CreateDefaultDataAssets()
    {
        EnsureFolder(DataFolder);

        EnsurePlayerSettings();

        ItemData potion = EnsureItem("Potion.asset", "Зілля лікування", ItemType.Potion, 40f, 25, 10, "Відновлює 40 HP.");
        EnsureItem("GreaterPotion.asset", "Велике зілля", ItemType.Potion, 90f, 55, 25, "Відновлює 90 HP.");
        EnsureItem("StaminaPotion.asset", "Зілля бадьорості", ItemType.StaminaPotion, 100f, 20, 8, "Відновлює 100 стаміни.");
        EnsureItem("IronSword.asset", "Залізний меч", ItemType.Weapon, 18f, 60, 28, "Збільшує шкоду атаки на +18.");
        EnsureItem("SteelSword.asset", "Сталевий меч", ItemType.Weapon, 32f, 130, 60, "Міцний меч: +32 до шкоди.");
        EnsureItem("KnightBlade.asset", "Клинок варти", ItemType.Weapon, 48f, 240, 110, "Майстерний клинок: +48 до шкоди.");
        ItemData crystal = EnsureItem("QuestCrystal.asset", "Лісовий кристал", ItemType.QuestItem, 0f, 0, 0, "Таємничий кристал для Старости табору.");

        QuestData quest2 = EnsureQuest(
            "Quest_GoblinHunt.asset",
            "quest_goblin_hunt",
            "Зачистка околиць",
            "Переможи 3 гоблінів біля табору.",
            "Дякую за кристали! Але гобліни досі вештаються біля табору. Здолай 3 гоблінів і отримаєш щедру нагороду!",
            "Поки що гоблінів замало переможено. Повертайся, коли зачистиш околиці!",
            "Ти справжній захисник табору! Візьми золото, досвід і зілля.",
            QuestGoalType.DefeatEnemies,
            null,
            3,
            120,
            140,
            potion,
            null
        );

        EnsureQuest(
            "Quest_ForestCrystals.asset",
            "quest_forest_crystals",
            "Лісові кристали",
            "Принеси 3 лісові кристали Старості табору.",
            "Вітаю, мандрівнику! Біля нашого табору з'явилися дивні кристали та гобліни. Принеси мені 3 кристали — отримаєш золото і досвід!",
            "Знайдено ще не все. Повертайся, коли виконаєш завдання!",
            "Чудова робота! Ось твоя нагорода, герою.",
            QuestGoalType.CollectItems,
            crystal,
            3,
            75,
            80,
            null,
            quest2
        );

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    [MenuItem("Tools/RPG/Setup Scene, Camp & Prefabs")]
    public static void SetupSceneCampAndPrefabs()
    {
        if (EditorSceneManager.GetActiveScene().path != "Assets/Scenes/SampleScene.unity")
        {
            EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);
        }

        CreateDefaultDataAssets();
        EnsureFolder(PrefabFolder);

        // Ensure clean root hierarchy
        GameObject playerRoot = GameObject.Find("==PLAYER==");
        if (playerRoot != null)
        {
            NormalizeParentToOrigin(playerRoot.transform);
        }

        GameObject mapRoot = GameObject.Find("==MAP==");
        if (mapRoot != null)
        {
            NormalizeParentToOrigin(mapRoot.transform);
        }

        GameObject worldRoot = GameObject.Find("==RPG_WORLD==");
        if (worldRoot == null)
        {
            worldRoot = new GameObject("==RPG_WORLD==");
        }

        // Set Ground layer on Terrain & Plane
        int groundLayer = LayerMask.NameToLayer("Ground");
        int playerLayer = LayerMask.NameToLayer("Player");
        int enemyLayer = LayerMask.NameToLayer("Enemy");
        int interactableLayer = LayerMask.NameToLayer("Interactable");

        Terrain terrain = Object.FindFirstObjectByType<Terrain>();
        if (terrain != null && groundLayer >= 0)
        {
            terrain.gameObject.layer = groundLayer;
        }

        // Player setup
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            player.name = "Player";
            if (playerLayer >= 0) player.layer = playerLayer;

            PlayerMovement pm = player.GetComponent<PlayerMovement>();
            if (pm != null && playerLayer >= 0)
            {
                pm.groundMask = ~(1 << playerLayer);
            }

            PlayerAttack pa = player.GetComponent<PlayerAttack>();
            if (pa != null && pa.hitVfxPrefab == null)
            {
                GameObject vfx = AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/JMO Assets/Cartoon FX Remaster/CFXR Prefabs/Impacts/CFXR Hit D 3D (Yellow).prefab");
                if (vfx != null) pa.hitVfxPrefab = vfx;
            }

            SavePrefab(player, $"{PrefabFolder}/Player.prefab");
        }

        // QuestManager on GameHUD or standalone
        GameHUD hud = Object.FindFirstObjectByType<GameHUD>();
        if (hud != null && hud.GetComponent<QuestManager>() == null)
        {
            hud.gameObject.AddComponent<QuestManager>();
        }

        // Wire QuestGiver with 2-step QuestData chain
        QuestData q1 = AssetDatabase.LoadAssetAtPath<QuestData>($"{DataFolder}/Quest_ForestCrystals.asset");
        QuestGiver campLeader = Object.FindFirstObjectByType<QuestGiver>();
        if (campLeader != null)
        {
            if (interactableLayer >= 0) campLeader.gameObject.layer = interactableLayer;
            if (q1 != null)
            {
                campLeader.quests = new List<QuestData> { q1 };
            }
            SavePrefab(campLeader.gameObject, $"{PrefabFolder}/CampLeader.prefab");
        }

        // Spawn or update Merchant NPC near camp
        SetupMerchant(worldRoot.transform, campLeader != null ? campLeader.transform.position : new Vector3(134f, 14f, 804f), interactableLayer);

        // Configure Enemies & Loot Drops
        ItemData potion = AssetDatabase.LoadAssetAtPath<ItemData>($"{DataFolder}/Potion.asset");
        ItemData staminaPotion = AssetDatabase.LoadAssetAtPath<ItemData>($"{DataFolder}/StaminaPotion.asset");
        foreach (EnemyAI enemy in Object.FindObjectsByType<EnemyAI>(FindObjectsSortMode.None))
        {
            if (enemyLayer >= 0) enemy.gameObject.layer = enemyLayer;
            if (enemy.dropItem == null)
            {
                enemy.dropItem = enemy.name.Contains("3") ? staminaPotion : potion;
            }
            if (enemy.name == "Enemy_1")
            {
                SavePrefab(enemy.gameObject, $"{PrefabFolder}/Enemy_Goblin.prefab");
            }
            else if (enemy.name == "Enemy_3")
            {
                SavePrefab(enemy.gameObject, $"{PrefabFolder}/Enemy_Boss.prefab");
            }
        }

        // Configure Pickups & Chests layers and prefabs
        Chest firstChest = null;
        foreach (Chest chest in Object.FindObjectsByType<Chest>(FindObjectsSortMode.None))
        {
            if (interactableLayer >= 0) chest.gameObject.layer = interactableLayer;
            if (firstChest == null) firstChest = chest;
        }
        if (firstChest != null) SavePrefab(firstChest.gameObject, $"{PrefabFolder}/Chest.prefab");

        foreach (Pickup p in Object.FindObjectsByType<Pickup>(FindObjectsSortMode.None))
        {
            if (interactableLayer >= 0) p.gameObject.layer = interactableLayer;
        }

        // Build decorative starter camp props from RPGPP_LT
        BuildStarterCamp(campLeader != null ? campLeader.transform.position : new Vector3(134f, 14f, 804f));

        // Add trunk colliders to tree prefabs and flush TerrainCollider
        FixTreeColliders();

        // Build editable HUD Canvas directly inside GameHUD in Edit Mode
        BuildEditableHudInScene();

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[RPG Setup] Scene, prefabs, quest chain, merchant, and starter camp configured!");
    }

    [MenuItem("Tools/RPG/Build Editable HUD in Scene")]
    public static void BuildEditableHudInScene()
    {
        EnsureFolder(PrefabFolder);

        GameHUD hud = Object.FindFirstObjectByType<GameHUD>();
        if (hud == null)
        {
            GameObject hudGo = new GameObject("GameHUD");
            hud = hudGo.AddComponent<GameHUD>();
        }

        if (hud.GetComponent<QuestManager>() == null)
        {
            hud.gameObject.AddComponent<QuestManager>();
        }

        if (Object.FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        Sprite builtinSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd");
        GameObject canvasGo = hud.BuildEditableCanvasInEditor(builtinSprite);
        if (canvasGo != null)
        {
            EditorUtility.SetDirty(hud);
            SavePrefab(hud.gameObject, $"{PrefabFolder}/GameHUD.prefab");
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        Debug.Log("[RPG Setup] Built editable RPG_HUD_Canvas inside GameHUD!");
    }

    [MenuItem("Tools/RPG/Fix Tree Colliders")]
    public static void FixTreeColliders()
    {
        int fixedCount = 0;
        HashSet<string> treePrefabPaths = new HashSet<string>();

        Terrain terrain = Object.FindFirstObjectByType<Terrain>();
        if (terrain != null && terrain.terrainData != null)
        {
            foreach (TreePrototype proto in terrain.terrainData.treePrototypes)
            {
                if (proto.prefab == null) continue;
                string p = AssetDatabase.GetAssetPath(proto.prefab);
                if (!string.IsNullOrEmpty(p)) treePrefabPaths.Add(p);
            }
        }

        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
        foreach (string guid in guids)
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            string fileName = Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
            if (fileName.Contains("clutter") || fileName.Contains("bush") || fileName.Contains("grass") || fileName.Contains("flower"))
            {
                continue;
            }
            if (p.Contains("/Trees/") || fileName.StartsWith("tree_") || fileName.Contains("_tree_"))
            {
                treePrefabPaths.Add(p);
            }
        }

        foreach (string path in treePrefabPaths)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null || prefab.GetComponent<Collider>() != null) continue;

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            if (root != null && root.GetComponent<Collider>() == null)
            {
                Bounds bounds = TreeColliderFixer.CalculateLocalBounds(root);
                CapsuleCollider cap = root.AddComponent<CapsuleCollider>();
                cap.radius = Mathf.Clamp(Mathf.Min(bounds.size.x, bounds.size.z) * 0.14f, 0.35f, 0.85f);
                cap.height = Mathf.Clamp(bounds.size.y * 0.75f, 2.5f, 8f);
                cap.center = new Vector3(0f, cap.height * 0.5f, 0f);

                PrefabUtility.SaveAsPrefabAsset(root, path);
                fixedCount++;
            }
            if (root != null) PrefabUtility.UnloadPrefabContents(root);
        }

        if (terrain != null)
        {
            TerrainCollider tc = terrain.GetComponent<TerrainCollider>();
            if (tc != null)
            {
                tc.enabled = false;
                tc.enabled = true;
            }
            terrain.Flush();
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"[RPG Setup] Added trunk colliders to {fixedCount} tree prefabs.");
    }

    [MenuItem("Tools/RPG/Snap Selected Objects to Ground")]
    public static void SnapSelectedToGround()
    {
        foreach (Transform t in Selection.transforms)
        {
            Undo.RecordObject(t, "Snap to Ground");
            GroundSnap.SnapTransform(t, 0.5f);
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    private static void SetupMerchant(Transform worldRoot, Vector3 campCenter, int interactableLayer)
    {
        MerchantNPC existing = Object.FindFirstObjectByType<MerchantNPC>();
        GameObject merchantGo;
        if (existing != null)
        {
            merchantGo = existing.gameObject;
        }
        else
        {
            merchantGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            merchantGo.name = "Merchant_Bogdan";
            merchantGo.transform.SetParent(worldRoot, true);
            Vector3 pos = campCenter + new Vector3(-6.5f, 0f, -1.5f);
            if (GroundSnap.TryGetGroundY(pos, out float gy)) pos.y = gy + 0.95f;
            merchantGo.transform.position = pos;
            merchantGo.transform.rotation = Quaternion.Euler(0f, 140f, 0f);

            Material merchantMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            merchantMat.color = new Color(0.18f, 0.58f, 0.78f, 1f);
            AssetDatabase.CreateAsset(merchantMat, $"{MaterialFolder}/MerchantMat.mat");
            Renderer r = merchantGo.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = merchantMat;

            GameObject pack = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pack.name = "Backpack";
            Object.DestroyImmediate(pack.GetComponent<Collider>());
            pack.transform.SetParent(merchantGo.transform, false);
            pack.transform.localPosition = new Vector3(0f, 0.1f, -0.52f);
            pack.transform.localScale = new Vector3(0.55f, 0.7f, 0.35f);
            Material chestMat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialFolder}/ChestMat.mat");
            if (chestMat != null)
            {
                Renderer pr = pack.GetComponent<Renderer>();
                if (pr != null) pr.sharedMaterial = chestMat;
            }

            existing = merchantGo.AddComponent<MerchantNPC>();
        }

        if (interactableLayer >= 0) merchantGo.layer = interactableLayer;

        existing.merchantName = "Торговець Богдан";
        existing.offers = new List<MerchantNPC.ShopOffer>
        {
            new MerchantNPC.ShopOffer { item = LoadItem("Potion.asset"), price = 25, stock = -1 },
            new MerchantNPC.ShopOffer { item = LoadItem("GreaterPotion.asset"), price = 55, stock = -1 },
            new MerchantNPC.ShopOffer { item = LoadItem("StaminaPotion.asset"), price = 20, stock = -1 },
            new MerchantNPC.ShopOffer { item = LoadItem("IronSword.asset"), price = 60, stock = 1 },
            new MerchantNPC.ShopOffer { item = LoadItem("SteelSword.asset"), price = 130, stock = 1 },
            new MerchantNPC.ShopOffer { item = LoadItem("KnightBlade.asset"), price = 240, stock = 1 }
        };

        SavePrefab(merchantGo, $"{PrefabFolder}/Merchant.prefab");
    }

    private static void BuildStarterCamp(Vector3 campCenter)
    {
        GameObject oldCamp = GameObject.Find("==CAMP_PROPS==");
        if (oldCamp != null)
        {
            Object.DestroyImmediate(oldCamp);
        }

        GameObject campRoot = new GameObject("==CAMP_PROPS==");
        int groundLayer = LayerMask.NameToLayer("Ground");

        SpawnCampProp(campRoot.transform, "Assets/RPGPP_LT/Prefabs/Exterior/Wood_path/rpgpp_lt_shed_wood_01.prefab",
            campCenter + new Vector3(-7.5f, 0f, -2.5f), new Vector3(0f, 120f, 0f), groundLayer);
        SpawnCampProp(campRoot.transform, "Assets/RPGPP_LT/Prefabs/Exterior/Wood_path/rpgpp_lt_awning_standing_01a.prefab",
            campCenter + new Vector3(2.8f, 0f, 2.2f), new Vector3(0f, -155f, 0f), groundLayer);
        SpawnCampProp(campRoot.transform, "Assets/RPGPP_LT/Prefabs/Props/rpgpp_lt_table_01.prefab",
            campCenter + new Vector3(-5.2f, 0f, -1.8f), new Vector3(0f, 35f, 0f), groundLayer);
        SpawnCampProp(campRoot.transform, "Assets/RPGPP_LT/Prefabs/Props/rpgpp_lt_bench_wood_01.prefab",
            campCenter + new Vector3(2.2f, 0f, -2.8f), new Vector3(0f, 25f, 0f), groundLayer);
        SpawnCampProp(campRoot.transform, "Assets/RPGPP_LT/Prefabs/Props/rpgpp_lt_barrel_01.prefab",
            campCenter + new Vector3(-8.4f, 0f, -0.4f), Vector3.zero, groundLayer);
        SpawnCampProp(campRoot.transform, "Assets/RPGPP_LT/Prefabs/Props/rpgpp_lt_crate_01.prefab",
            campCenter + new Vector3(-4.2f, 0f, -3.5f), new Vector3(0f, 15f, 0f), groundLayer);
        SpawnCampProp(campRoot.transform, "Assets/RPGPP_LT/Prefabs/Props/rpgpp_lt_well_01.prefab",
            campCenter + new Vector3(5.5f, 0f, -5.5f), Vector3.zero, groundLayer);
        SpawnCampProp(campRoot.transform, "Assets/RPGPP_LT/Prefabs/Exterior/Wood_path/rpgpp_lt_fence_wood_01a.prefab",
            campCenter + new Vector3(-9.5f, 0f, -6.5f), new Vector3(0f, 25f, 0f), groundLayer);
        SpawnCampProp(campRoot.transform, "Assets/RPGPP_LT/Prefabs/Exterior/Wood_path/rpgpp_lt_fence_wood_01b.prefab",
            campCenter + new Vector3(-5.5f, 0f, -8.3f), new Vector3(0f, 25f, 0f), groundLayer);
    }

    private static void SpawnCampProp(Transform parent, string assetPath, Vector3 worldPos, Vector3 euler, int layer)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if (prefab == null) return;

        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        if (GroundSnap.TryGetGroundY(worldPos, out float gy))
        {
            worldPos.y = gy;
        }
        go.transform.position = worldPos;
        go.transform.rotation = Quaternion.Euler(euler);
        if (layer >= 0)
        {
            SetLayerRecursively(go, layer);
        }
    }

    private static void SetLayerRecursively(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform child in go.transform)
        {
            SetLayerRecursively(child.gameObject, layer);
        }
    }

    private static void NormalizeParentToOrigin(Transform parent)
    {
        if (parent.position == Vector3.zero && parent.rotation == Quaternion.identity && parent.localScale == Vector3.one)
        {
            return;
        }

        List<Transform> children = new List<Transform>();
        for (int i = 0; i < parent.childCount; i++)
        {
            children.Add(parent.GetChild(i));
        }

        foreach (Transform c in children) c.SetParent(null, true);
        parent.position = Vector3.zero;
        parent.rotation = Quaternion.identity;
        parent.localScale = Vector3.one;
        foreach (Transform c in children) c.SetParent(parent, true);
    }

    private static void SavePrefab(GameObject source, string path)
    {
        if (source == null) return;
        PrefabUtility.SaveAsPrefabAssetAndConnect(source, path, InteractionMode.AutomatedAction);
    }

    private static ItemData LoadItem(string fileName)
    {
        return AssetDatabase.LoadAssetAtPath<ItemData>($"{DataFolder}/{fileName}");
    }

    private static void EnsureFolder(string assetPath)
    {
        if (!Directory.Exists(assetPath))
        {
            Directory.CreateDirectory(assetPath);
        }
    }

    private static PlayerSettings EnsurePlayerSettings()
    {
        string path = $"{DataFolder}/PlayerSettings.asset";
        PlayerSettings existing = AssetDatabase.LoadAssetAtPath<PlayerSettings>(path);
        if (existing != null) return existing;

        PlayerSettings asset = ScriptableObject.CreateInstance<PlayerSettings>();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    private static ItemData EnsureItem(string fileName, string itemName, ItemType type, float power, int buyPrice, int sellPrice, string desc)
    {
        string path = $"{DataFolder}/{fileName}";
        ItemData asset = AssetDatabase.LoadAssetAtPath<ItemData>(path);
        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<ItemData>();
            AssetDatabase.CreateAsset(asset, path);
        }

        asset.itemName = itemName;
        asset.itemType = type;
        asset.power = power;
        asset.buyPrice = buyPrice;
        asset.sellPrice = sellPrice;
        asset.description = desc;
        EditorUtility.SetDirty(asset);
        return asset;
    }

    private static QuestData EnsureQuest(
        string fileName,
        string questId,
        string title,
        string description,
        string intro,
        string progress,
        string complete,
        QuestGoalType goalType,
        ItemData requiredItem,
        int requiredAmount,
        int rewardCoins,
        int rewardXp,
        ItemData rewardItem,
        QuestData nextQuest)
    {
        string path = $"{DataFolder}/{fileName}";
        QuestData asset = AssetDatabase.LoadAssetAtPath<QuestData>(path);
        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<QuestData>();
            AssetDatabase.CreateAsset(asset, path);
        }

        asset.questId = questId;
        asset.title = title;
        asset.description = description;
        asset.introText = intro;
        asset.progressText = progress;
        asset.completeText = complete;
        asset.goalType = goalType;
        asset.requiredItem = requiredItem;
        asset.requiredAmount = requiredAmount;
        asset.rewardCoins = rewardCoins;
        asset.rewardXp = rewardXp;
        asset.rewardItem = rewardItem;
        asset.rewardItemCount = 1;
        asset.nextQuest = nextQuest;
        EditorUtility.SetDirty(asset);
        return asset;
    }
}
