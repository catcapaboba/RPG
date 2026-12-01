using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Fortnite-inspired HUD supporting both pre-built editable scene Canvas (Edit Mode)
/// and automatic runtime fallback construction.
/// </summary>
public class GameHUD : MonoBehaviour
{
    private const int HotbarSlotCount = 5;

    private static GameHUD instance;

    public static bool IsMenuOpen =>
        instance != null && (instance.inventoryOpen || instance.dialogueOpen || instance.pauseOpen || instance.shopOpen);

    private class HotbarSlotUI
    {
        public RectTransform root;
        public Image bgImage;
        public Image borderImage;
        public Image rarityBar;
        public Text keyText;
        public Text tagText;
        public Text nameText;
        public Text statText;
        public Text countText;
        public Button button;
    }

    private struct CompassMarker
    {
        public float angle;
        public Text label;
        public RectTransform rt;
    }

    [Header("Editable Scene Canvas (Optional — Auto-bound if child exists)")]
    [SerializeField] private Canvas canvas;
    [SerializeField] private Image hpFill;
    [SerializeField] private Text hpText;
    [SerializeField] private Image staminaFill;
    [SerializeField] private Text staminaText;
    [SerializeField] private Image xpFill;
    [SerializeField] private Text levelNumberText;
    [SerializeField] private Text coinsText;
    [SerializeField] private Text weaponText;
    [SerializeField] private Text questText;
    [SerializeField] private Text promptText;
    [SerializeField] private Text toastText;
    [SerializeField] private Text compassDegreeText;
    [SerializeField] private Image damageFlash;

    [SerializeField] private GameObject inventoryPanel;
    [SerializeField] private Transform inventoryListRoot;
    [SerializeField] private GameObject dialoguePanel;
    [SerializeField] private Text dialogueSpeakerText;
    [SerializeField] private Text dialogueBodyText;
    [SerializeField] private GameObject shopPanel;
    [SerializeField] private Text shopTitleText;
    [SerializeField] private Text shopCoinsText;
    [SerializeField] private Transform shopBuyRoot;
    [SerializeField] private Transform shopSellRoot;
    [SerializeField] private GameObject pausePanel;

    private GameObject playerGo;
    private PlayerStats stats;
    private Inventory inventory;
    private PlayerAttack playerAttack;
    private QuestManager questManager;
    private Transform cameraTransform;

    private readonly HotbarSlotUI[] hotbarSlots = new HotbarSlotUI[HotbarSlotCount];
    private readonly List<CompassMarker> compassMarkers = new List<CompassMarker>();
    private int selectedHotbarIndex;

    private MerchantNPC currentMerchant;
    private bool inventoryOpen;
    private bool dialogueOpen;
    private bool shopOpen;
    private bool pauseOpen;
    private float toastHideTime;
    private float damageFlashAlpha;
    private Font uiFont;
    private Sprite whiteSprite;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        Time.timeScale = 1f;

        playerGo = GameObject.FindGameObjectWithTag("Player");
        if (playerGo == null)
        {
            PlayerStats found = FindFirstObjectByType<PlayerStats>();
            if (found != null) playerGo = found.gameObject;
        }

        if (playerGo != null)
        {
            stats = playerGo.GetComponent<PlayerStats>();
            inventory = playerGo.GetComponent<Inventory>();
            playerAttack = playerGo.GetComponent<PlayerAttack>();
            Camera cam = playerGo.GetComponentInChildren<Camera>();
            if (cam != null) cameraTransform = cam.transform;
        }

        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        questManager = QuestManager.Instance;

        EnsureEventSystem();
        InitResources(null);

        Transform existingCanvas = transform.Find("RPG_HUD_Canvas");
        if (existingCanvas != null)
        {
            BindExistingUI(existingCanvas);
        }
        else
        {
            BuildUI();
        }
    }

    private void OnEnable()
    {
        if (stats != null)
        {
            stats.OnStatsChanged += RefreshStats;
            stats.OnDamaged += HandlePlayerDamaged;
        }
        if (inventory != null) inventory.OnInventoryChanged += HandleInventoryChanged;
        if (questManager != null) questManager.OnQuestsChanged += RefreshQuest;
    }

    private void OnDisable()
    {
        if (stats != null)
        {
            stats.OnStatsChanged -= RefreshStats;
            stats.OnDamaged -= HandlePlayerDamaged;
        }
        if (inventory != null) inventory.OnInventoryChanged -= HandleInventoryChanged;
        if (questManager != null) questManager.OnQuestsChanged -= RefreshQuest;
    }

    private void Start()
    {
        RefreshStats();
        RefreshInventory();
        RefreshHotbar();
        RefreshQuest();
    }

    private void Update()
    {
        UpdateCompass();

        if (damageFlash != null && damageFlashAlpha > 0f)
        {
            damageFlashAlpha = Mathf.MoveTowards(damageFlashAlpha, 0f, Time.unscaledDeltaTime * 1.6f);
            Color c = damageFlash.color;
            c.a = damageFlashAlpha;
            damageFlash.color = c;
        }

        if (dialogueOpen)
        {
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space))
            {
                CloseDialogue();
            }
            return;
        }

        if (shopOpen)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                CloseShop();
            }
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (inventoryOpen)
            {
                ToggleInventory(false);
            }
            else
            {
                TogglePause(!pauseOpen);
            }
        }

        if (!pauseOpen && (Input.GetKeyDown(KeyCode.I) || Input.GetKeyDown(KeyCode.Tab)))
        {
            ToggleInventory(!inventoryOpen);
        }

        if (!IsMenuOpen)
        {
            HandleHotbarInput();
        }

        if (promptText != null)
        {
            IInteractable target = !IsMenuOpen && playerAttack != null ? playerAttack.CurrentTarget : null;
            promptText.gameObject.SetActive(target != null);
            if (target != null)
            {
                promptText.text = $"[E] {target.PromptText}";
            }
        }

        if (toastText != null && toastText.gameObject.activeSelf && Time.unscaledTime >= toastHideTime)
        {
            toastText.gameObject.SetActive(false);
        }
    }

#if UNITY_EDITOR
    /// <summary>
    /// Creates or rebuilds RPG_HUD_Canvas as a real editable child GameObject in Edit Mode.
    /// </summary>
    public GameObject BuildEditableCanvasInEditor(Sprite persistentFillSprite)
    {
        Transform existing = transform.Find("RPG_HUD_Canvas");
        if (existing != null)
        {
            DestroyImmediate(existing.gameObject);
        }

        compassMarkers.Clear();
        InitResources(persistentFillSprite);
        BuildUI();
        return canvas != null ? canvas.gameObject : null;
    }
#endif

    private void InitResources(Sprite overrideSprite)
    {
        uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (uiFont == null) uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

        if (overrideSprite != null)
        {
            whiteSprite = overrideSprite;
        }
        else if (whiteSprite == null)
        {
            whiteSprite = Sprite.Create(
                Texture2D.whiteTexture,
                new Rect(0f, 0f, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height),
                new Vector2(0.5f, 0.5f)
            );
        }
    }

    private void BindExistingUI(Transform root)
    {
        canvas = root.GetComponent<Canvas>();

        if (damageFlash == null) damageFlash = FindComp<Image>(root, "DamageFlash");

        if (hpFill == null) hpFill = FindComp<Image>(root, "FortniteStatusCard/HPBar/Fill");
        if (hpText == null) hpText = FindComp<Text>(root, "FortniteStatusCard/HPBar/Text");
        if (staminaFill == null) staminaFill = FindComp<Image>(root, "FortniteStatusCard/StaminaBar/Fill");
        if (staminaText == null) staminaText = FindComp<Text>(root, "FortniteStatusCard/StaminaBar/Text");
        if (xpFill == null) xpFill = FindComp<Image>(root, "FortniteStatusCard/XpBar/Fill");
        if (levelNumberText == null) levelNumberText = FindComp<Text>(root, "FortniteStatusCard/LevelBadge/LvlNum");
        if (coinsText == null) coinsText = FindComp<Text>(root, "FortniteStatusCard/CoinsText");
        if (weaponText == null) weaponText = FindComp<Text>(root, "FortniteStatusCard/WeaponText");

        EnsureFillSprite(hpFill);
        EnsureFillSprite(staminaFill);
        EnsureFillSprite(xpFill);

        if (questText == null) questText = FindComp<Text>(root, "QuestCard/QuestText");
        if (promptText == null) promptText = FindComp<Text>(root, "Prompt");
        if (toastText == null) toastText = FindComp<Text>(root, "Toast");
        if (compassDegreeText == null) compassDegreeText = FindComp<Text>(root, "CompassDeg");

        // Bind compass markers
        compassMarkers.Clear();
        Transform compass = root.Find("FortniteCompass");
        if (compass != null)
        {
            string[] dirs = { "Пн", "ПнСх", "Сх", "ПдСх", "Пд", "ПдЗх", "Зх", "ПнЗх" };
            for (int i = 0; i < dirs.Length; i++)
            {
                Transform markerTf = compass.Find($"Dir_{dirs[i]}");
                if (markerTf == null) continue;
                Text lbl = markerTf.GetComponent<Text>();
                RectTransform rt = markerTf.GetComponent<RectTransform>();
                if (lbl != null && rt != null)
                {
                    compassMarkers.Add(new CompassMarker { angle = i * 45f, label = lbl, rt = rt });
                }
            }
        }

        // Bind hotbar slots
        Transform hotbar = root.Find("FortniteHotbar");
        if (hotbar != null)
        {
            for (int i = 0; i < HotbarSlotCount; i++)
            {
                int slotIdx = i;
                Transform borderTf = hotbar.Find($"SlotBorder_{i}");
                if (borderTf == null) continue;

                Button btn = borderTf.GetComponent<Button>();
                if (btn != null)
                {
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(() => ActivateHotbarSlot(slotIdx));
                }

                hotbarSlots[i] = new HotbarSlotUI
                {
                    root = borderTf.GetComponent<RectTransform>(),
                    borderImage = borderTf.GetComponent<Image>(),
                    bgImage = FindComp<Image>(borderTf, "BG"),
                    rarityBar = FindComp<Image>(borderTf, "BG/RarityBar"),
                    keyText = FindComp<Text>(borderTf, "BG/KeyBadge/Key"),
                    tagText = FindComp<Text>(borderTf, "BG/Tag"),
                    nameText = FindComp<Text>(borderTf, "BG/Name"),
                    statText = FindComp<Text>(borderTf, "BG/Stat"),
                    countText = FindComp<Text>(borderTf, "BG/Count"),
                    button = btn
                };
            }
        }

        // Bind modal panels & wire button listeners
        if (inventoryPanel == null) inventoryPanel = FindGo(root, "InventoryPanel");
        if (inventoryListRoot == null && inventoryPanel != null) inventoryListRoot = inventoryPanel.transform.Find("Box/List");
        Button invClose = inventoryPanel != null ? FindComp<Button>(inventoryPanel.transform, "Box/CloseBtn") : null;
        if (invClose != null)
        {
            invClose.onClick.RemoveAllListeners();
            invClose.onClick.AddListener(() => ToggleInventory(false));
        }

        if (dialoguePanel == null) dialoguePanel = FindGo(root, "DialoguePanel");
        if (dialogueSpeakerText == null && dialoguePanel != null) dialogueSpeakerText = FindComp<Text>(dialoguePanel.transform, "Speaker");
        if (dialogueBodyText == null && dialoguePanel != null) dialogueBodyText = FindComp<Text>(dialoguePanel.transform, "Body");
        Button dlgOk = dialoguePanel != null ? FindComp<Button>(dialoguePanel.transform, "OkButton") : null;
        if (dlgOk != null)
        {
            dlgOk.onClick.RemoveAllListeners();
            dlgOk.onClick.AddListener(CloseDialogue);
        }

        if (shopPanel == null) shopPanel = FindGo(root, "ShopPanel");
        if (shopTitleText == null && shopPanel != null) shopTitleText = FindComp<Text>(shopPanel.transform, "ShopBox/ShopTitle");
        if (shopCoinsText == null && shopPanel != null) shopCoinsText = FindComp<Text>(shopPanel.transform, "ShopBox/ShopCoins");
        if (shopBuyRoot == null && shopPanel != null) shopBuyRoot = shopPanel.transform.Find("ShopBox/BuyList");
        if (shopSellRoot == null && shopPanel != null) shopSellRoot = shopPanel.transform.Find("ShopBox/SellList");
        Button shopClose = shopPanel != null ? FindComp<Button>(shopPanel.transform, "ShopBox/CloseShopBtn") : null;
        if (shopClose != null)
        {
            shopClose.onClick.RemoveAllListeners();
            shopClose.onClick.AddListener(CloseShop);
        }

        if (pausePanel == null) pausePanel = FindGo(root, "PausePanel");
        Button resumeBtn = pausePanel != null ? FindComp<Button>(pausePanel.transform, "PauseBox/ResumeBtn") : null;
        if (resumeBtn != null)
        {
            resumeBtn.onClick.RemoveAllListeners();
            resumeBtn.onClick.AddListener(() => TogglePause(false));
        }
        Button restartBtn = pausePanel != null ? FindComp<Button>(pausePanel.transform, "PauseBox/RestartBtn") : null;
        if (restartBtn != null)
        {
            restartBtn.onClick.RemoveAllListeners();
            restartBtn.onClick.AddListener(() =>
            {
                Time.timeScale = 1f;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            });
        }

        // Ensure modals start closed in Play Mode
        if (inventoryPanel != null) inventoryPanel.SetActive(false);
        if (dialoguePanel != null) dialoguePanel.SetActive(false);
        if (shopPanel != null) shopPanel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (promptText != null) promptText.gameObject.SetActive(false);
        if (toastText != null) toastText.gameObject.SetActive(false);
    }

    private void EnsureFillSprite(Image img)
    {
        if (img != null && img.sprite == null && whiteSprite != null)
        {
            img.sprite = whiteSprite;
        }
    }

    private static T FindComp<T>(Transform root, string path) where T : Component
    {
        Transform t = root.Find(path);
        return t != null ? t.GetComponent<T>() : null;
    }

    private static GameObject FindGo(Transform root, string path)
    {
        Transform t = root.Find(path);
        return t != null ? t.gameObject : null;
    }

    private void HandleHotbarInput()
    {
        for (int i = 0; i < HotbarSlotCount; i++)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1 + i))
            {
                ActivateHotbarSlot(i);
                return;
            }
        }

        float scroll = Input.mouseScrollDelta.y;
        if (Mathf.Abs(scroll) > 0.05f)
        {
            int dir = scroll > 0f ? -1 : 1;
            int next = (selectedHotbarIndex + dir + HotbarSlotCount) % HotbarSlotCount;
            selectedHotbarIndex = next;

            if (inventory != null && next < inventory.items.Count)
            {
                Inventory.Slot slot = inventory.items[next];
                if (slot.item != null && slot.item.itemType == ItemType.Weapon)
                {
                    inventory.UseSlot(next);
                }
            }
            RefreshHotbar();
        }
    }

    private void ActivateHotbarSlot(int index)
    {
        selectedHotbarIndex = Mathf.Clamp(index, 0, HotbarSlotCount - 1);
        if (inventory != null && selectedHotbarIndex < inventory.items.Count)
        {
            inventory.UseSlot(selectedHotbarIndex);
        }
        RefreshHotbar();
    }

    private void UpdateCompass()
    {
        if (cameraTransform == null || compassMarkers.Count == 0) return;

        float heading = Mathf.Repeat(cameraTransform.eulerAngles.y, 360f);
        if (compassDegreeText != null)
        {
            compassDegreeText.text = $"{Mathf.RoundToInt(heading)}°";
        }

        const float pixelsPerDegree = 3.2f;
        for (int i = 0; i < compassMarkers.Count; i++)
        {
            CompassMarker m = compassMarkers[i];
            float delta = Mathf.DeltaAngle(heading, m.angle);
            float x = delta * pixelsPerDegree;
            m.rt.anchoredPosition = new Vector2(x, -2f);
            bool visible = Mathf.Abs(delta) <= 85f;
            m.label.gameObject.SetActive(visible);
        }
    }

    public static void ShowToast(string message)
    {
        if (instance == null || instance.toastText == null) return;
        instance.toastText.text = message;
        instance.toastText.gameObject.SetActive(true);
        instance.toastHideTime = Time.unscaledTime + 2.4f;
    }

    public static void ShowDialogue(string speaker, string text)
    {
        if (instance == null) return;
        instance.dialogueSpeakerText.text = speaker;
        instance.dialogueBodyText.text = text;
        instance.dialogueOpen = true;
        instance.inventoryOpen = false;
        instance.shopOpen = false;
        instance.inventoryPanel.SetActive(false);
        instance.shopPanel.SetActive(false);
        instance.dialoguePanel.SetActive(true);
        PlayerLook.LockCursor(false);
    }

    public static void ShowShop(MerchantNPC merchant)
    {
        if (instance == null || merchant == null) return;
        instance.currentMerchant = merchant;
        instance.shopOpen = true;
        instance.inventoryOpen = false;
        instance.dialogueOpen = false;
        instance.inventoryPanel.SetActive(false);
        instance.dialoguePanel.SetActive(false);
        instance.shopPanel.SetActive(true);
        instance.RefreshShop();
        PlayerLook.LockCursor(false);
    }

    public void CloseDialogue()
    {
        dialogueOpen = false;
        if (dialoguePanel != null) dialoguePanel.SetActive(false);
        PlayerLook.LockCursor(!IsMenuOpen);
    }

    public void CloseShop()
    {
        shopOpen = false;
        currentMerchant = null;
        if (shopPanel != null) shopPanel.SetActive(false);
        PlayerLook.LockCursor(!IsMenuOpen);
    }

    private void ToggleInventory(bool open)
    {
        inventoryOpen = open;
        if (inventoryPanel != null) inventoryPanel.SetActive(open);
        if (open) RefreshInventory();
        PlayerLook.LockCursor(!IsMenuOpen);
    }

    private void TogglePause(bool open)
    {
        pauseOpen = open;
        Time.timeScale = open ? 0f : 1f;
        if (pausePanel != null) pausePanel.SetActive(open);
        PlayerLook.LockCursor(!IsMenuOpen);
    }

    private void HandlePlayerDamaged(float _)
    {
        damageFlashAlpha = 0.36f;
    }

    private void HandleInventoryChanged()
    {
        if (inventory != null && inventory.equippedWeapon != null)
        {
            int equippedIdx = inventory.items.FindIndex(s => s.item == inventory.equippedWeapon);
            if (equippedIdx >= 0 && equippedIdx < HotbarSlotCount)
            {
                selectedHotbarIndex = equippedIdx;
            }
        }
        RefreshInventory();
        RefreshHotbar();
        if (shopOpen) RefreshShop();
    }

    private void RefreshStats()
    {
        if (stats == null) return;

        float hpRatio = stats.MaxHealth > 0f ? stats.Health / stats.MaxHealth : 0f;
        if (hpFill != null)
        {
            hpFill.fillAmount = hpRatio;
            hpFill.color = hpRatio <= 0.3f
                ? new Color(0.92f, 0.22f, 0.22f, 1f)
                : new Color(0.2f, 0.82f, 0.38f, 1f);
        }
        if (hpText != null) hpText.text = $"{Mathf.CeilToInt(stats.Health)} | {Mathf.RoundToInt(stats.MaxHealth)}";

        float stRatio = stats.MaxStamina > 0f ? stats.Stamina / stats.MaxStamina : 0f;
        if (staminaFill != null) staminaFill.fillAmount = stRatio;
        if (staminaText != null) staminaText.text = $"{Mathf.CeilToInt(stats.Stamina)} | {Mathf.RoundToInt(stats.MaxStamina)}";

        if (xpFill != null) xpFill.fillAmount = stats.XpToNextLevel > 0 ? (float)stats.Xp / stats.XpToNextLevel : 0f;
        if (levelNumberText != null) levelNumberText.text = stats.Level.ToString();
        if (coinsText != null) coinsText.text = $"Монети: {stats.Coins}";
        if (shopCoinsText != null) shopCoinsText.text = $"Твої монети: {stats.Coins}";
    }

    private void RefreshQuest()
    {
        if (questText == null) return;
        string summary = questManager != null ? questManager.GetTrackerSummary() : "Поговори з Старостою табору [E]";
        questText.text = summary;
    }

    private void RefreshHotbar()
    {
        if (weaponText != null)
        {
            string wName = inventory != null && inventory.equippedWeapon != null
                ? $"{inventory.equippedWeapon.itemName} (+{inventory.equippedWeapon.power})"
                : "Кулаки";
            weaponText.text = $"Зброя: {wName}";
        }

        for (int i = 0; i < HotbarSlotCount; i++)
        {
            HotbarSlotUI slotUi = hotbarSlots[i];
            if (slotUi == null) continue;

            Inventory.Slot invSlot = inventory != null && i < inventory.items.Count ? inventory.items[i] : null;
            bool hasItem = invSlot != null && invSlot.item != null;
            bool isEquipped = hasItem && inventory != null && inventory.equippedWeapon == invSlot.item;
            bool isSelected = i == selectedHotbarIndex || isEquipped;

            if (hasItem)
            {
                ItemData item = invSlot.item;
                Color rarityColor = GetRarityColor(item);
                slotUi.bgImage.color = new Color(rarityColor.r * 0.34f + 0.06f, rarityColor.g * 0.34f + 0.07f, rarityColor.b * 0.34f + 0.09f, 0.92f);
                slotUi.rarityBar.color = rarityColor;
                slotUi.tagText.text = GetItemTypeTag(item);
                slotUi.tagText.color = rarityColor;
                slotUi.nameText.text = item.itemName;
                slotUi.statText.text = GetItemStatTag(item);
                slotUi.countText.text = invSlot.count > 1 ? $"x{invSlot.count}" : (isEquipped ? "АКТ" : string.Empty);
            }
            else
            {
                slotUi.bgImage.color = new Color(0.08f, 0.1f, 0.14f, 0.68f);
                slotUi.rarityBar.color = new Color(0.24f, 0.28f, 0.35f, 0.7f);
                slotUi.tagText.text = string.Empty;
                slotUi.nameText.text = "Порожньо";
                slotUi.statText.text = string.Empty;
                slotUi.countText.text = string.Empty;
            }

            slotUi.nameText.color = hasItem ? Color.white : new Color(0.55f, 0.6f, 0.68f, 0.65f);
            slotUi.borderImage.color = isSelected
                ? new Color(1f, 0.92f, 0.4f, 1f)
                : new Color(0.25f, 0.3f, 0.38f, 0.75f);

            float targetY = isSelected ? 10f : 0f;
            float targetScale = isSelected ? 1.07f : 1f;
            slotUi.root.anchoredPosition = new Vector2(slotUi.root.anchoredPosition.x, targetY);
            slotUi.root.localScale = new Vector3(targetScale, targetScale, 1f);
        }
    }

    private void RefreshInventory()
    {
        if (inventoryListRoot == null || inventory == null) return;

        ClearChildren(inventoryListRoot);

        if (inventory.items.Count == 0)
        {
            Text empty = CreateText("Empty", inventoryListRoot, "Інвентар порожній", 22, TextAnchor.MiddleCenter, new Color(0.75f, 0.8f, 0.85f, 1f));
            empty.GetComponent<RectTransform>().sizeDelta = new Vector2(540f, 50f);
            return;
        }

        for (int i = 0; i < inventory.items.Count; i++)
        {
            int index = i;
            Inventory.Slot slot = inventory.items[i];
            if (slot.item == null) continue;

            string actionLabel = slot.item.itemType == ItemType.Potion || slot.item.itemType == ItemType.StaminaPotion
                ? "Використати"
                : slot.item.itemType == ItemType.Weapon ? "Екіпірувати" : "Предмет";

            GameObject row = CreatePanel($"Item_{i}", inventoryListRoot, new Color(0.18f, 0.21f, 0.27f, 0.95f));
            LayoutElement le = row.AddComponent<LayoutElement>();
            le.preferredHeight = 68f;
            le.preferredWidth = 540f;

            string equippedTag = inventory.equippedWeapon == slot.item ? " [Екіпіровано]" : string.Empty;
            string slotHint = i < HotbarSlotCount ? $"[{i + 1}] " : string.Empty;
            Text label = CreateText("Title", row.transform, $"{slotHint}{slot.item.itemName} x{slot.count}{equippedTag}", 21, TextAnchor.UpperLeft, Color.white);
            RectTransform lrt = label.GetComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0f, 0.45f);
            lrt.anchorMax = new Vector2(0.66f, 0.95f);
            lrt.offsetMin = new Vector2(14f, 0f);
            lrt.offsetMax = Vector2.zero;

            Text desc = CreateText("Desc", row.transform, slot.item.description, 15, TextAnchor.LowerLeft, new Color(0.75f, 0.82f, 0.9f, 1f));
            RectTransform drt = desc.GetComponent<RectTransform>();
            drt.anchorMin = new Vector2(0f, 0.05f);
            drt.anchorMax = new Vector2(0.66f, 0.5f);
            drt.offsetMin = new Vector2(14f, 4f);
            drt.offsetMax = Vector2.zero;

            Button btn = CreateButton("UseBtn", row.transform, actionLabel, new Color(0.22f, 0.56f, 0.88f, 1f), 17);
            RectTransform brt = btn.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.68f, 0.16f);
            brt.anchorMax = new Vector2(0.97f, 0.84f);
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;
            btn.interactable = slot.item.itemType == ItemType.Potion
                || slot.item.itemType == ItemType.StaminaPotion
                || slot.item.itemType == ItemType.Weapon;
            btn.onClick.AddListener(() => inventory.UseSlot(index));
        }
    }

    private void RefreshShop()
    {
        if (currentMerchant == null || shopBuyRoot == null || shopSellRoot == null) return;

        if (shopTitleText != null) shopTitleText.text = currentMerchant.merchantName.ToUpperInvariant();
        if (shopCoinsText != null && stats != null) shopCoinsText.text = $"Твої монети: {stats.Coins}";

        ClearChildren(shopBuyRoot);
        ClearChildren(shopSellRoot);

        for (int i = 0; i < currentMerchant.offers.Count; i++)
        {
            int offerIndex = i;
            MerchantNPC.ShopOffer offer = currentMerchant.offers[i];
            if (offer.item == null) continue;

            int price = offer.price > 0 ? offer.price : Mathf.Max(1, offer.item.buyPrice);
            string stockLabel = offer.stock < 0 ? "" : $" ({offer.stock} шт.)";

            GameObject row = CreatePanel($"Buy_{i}", shopBuyRoot, new Color(0.18f, 0.21f, 0.28f, 0.96f));
            LayoutElement le = row.AddComponent<LayoutElement>();
            le.preferredHeight = 64f;

            Text title = CreateText("Title", row.transform, $"{offer.item.itemName}{stockLabel}", 19, TextAnchor.UpperLeft, Color.white);
            RectTransform trt = title.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0f, 0.48f);
            trt.anchorMax = new Vector2(0.64f, 0.96f);
            trt.offsetMin = new Vector2(12f, 0f);
            trt.offsetMax = Vector2.zero;

            Text desc = CreateText("Desc", row.transform, offer.item.description, 14, TextAnchor.LowerLeft, new Color(0.75f, 0.82f, 0.9f, 1f));
            RectTransform drt = desc.GetComponent<RectTransform>();
            drt.anchorMin = new Vector2(0f, 0.05f);
            drt.anchorMax = new Vector2(0.64f, 0.5f);
            drt.offsetMin = new Vector2(12f, 4f);
            drt.offsetMax = Vector2.zero;

            bool canAfford = stats != null && stats.Coins >= price && offer.stock != 0;
            Color btnColor = canAfford ? new Color(0.22f, 0.65f, 0.35f, 1f) : new Color(0.35f, 0.37f, 0.42f, 1f);
            Button buyBtn = CreateButton("BuyBtn", row.transform, $"Купити ({price})", btnColor, 16);
            RectTransform brt = buyBtn.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.66f, 0.16f);
            brt.anchorMax = new Vector2(0.97f, 0.84f);
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;
            buyBtn.interactable = canAfford;
            buyBtn.onClick.AddListener(() =>
            {
                if (currentMerchant != null && currentMerchant.TryBuy(offerIndex, playerGo))
                {
                    RefreshShop();
                    RefreshStats();
                }
            });
        }

        if (inventory == null || inventory.items.Count == 0)
        {
            Text empty = CreateText("EmptySell", shopSellRoot, "Немає предметів для продажу", 18, TextAnchor.MiddleCenter, new Color(0.72f, 0.78f, 0.84f, 1f));
            empty.GetComponent<RectTransform>().sizeDelta = new Vector2(360f, 48f);
            return;
        }

        for (int i = 0; i < inventory.items.Count; i++)
        {
            int slotIdx = i;
            Inventory.Slot slot = inventory.items[i];
            if (slot.item == null) continue;

            bool sellable = slot.item.itemType != ItemType.QuestItem;
            int sellVal = slot.item.sellPrice > 0 ? slot.item.sellPrice : Mathf.Max(1, slot.item.buyPrice / 2);

            GameObject row = CreatePanel($"Sell_{i}", shopSellRoot, new Color(0.18f, 0.21f, 0.28f, 0.96f));
            LayoutElement le = row.AddComponent<LayoutElement>();
            le.preferredHeight = 56f;

            Text title = CreateText("Title", row.transform, $"{slot.item.itemName} x{slot.count}", 18, TextAnchor.MiddleLeft, Color.white);
            RectTransform trt = title.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0f, 0f);
            trt.anchorMax = new Vector2(0.62f, 1f);
            trt.offsetMin = new Vector2(12f, 0f);
            trt.offsetMax = Vector2.zero;

            string btnText = sellable ? $"Продати (+{sellVal})" : "Квестовий";
            Color btnColor = sellable ? new Color(0.82f, 0.56f, 0.18f, 1f) : new Color(0.35f, 0.37f, 0.42f, 1f);
            Button sellBtn = CreateButton("SellBtn", row.transform, btnText, btnColor, 15);
            RectTransform brt = sellBtn.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.64f, 0.16f);
            brt.anchorMax = new Vector2(0.97f, 0.84f);
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;
            sellBtn.interactable = sellable;
            sellBtn.onClick.AddListener(() =>
            {
                if (currentMerchant != null && currentMerchant.TrySell(slotIdx, playerGo))
                {
                    RefreshShop();
                    RefreshStats();
                }
            });
        }
    }

    private void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null) return;
        GameObject es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<StandaloneInputModule>();
    }

    private void BuildUI()
    {
        GameObject canvasGo = new GameObject("RPG_HUD_Canvas");
        canvasGo.transform.SetParent(transform, false);
        canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        // Damage flash overlay
        GameObject flashGo = CreatePanel("DamageFlash", canvasGo.transform, new Color(0.85f, 0.08f, 0.08f, 0f));
        StretchFull(flashGo.GetComponent<RectTransform>());
        damageFlash = flashGo.GetComponent<Image>();
        damageFlash.raycastTarget = false;

        BuildFortniteCompass(canvasGo.transform);
        BuildFortniteStatusCard(canvasGo.transform);
        BuildFortniteHotbar(canvasGo.transform);
        BuildQuestCard(canvasGo.transform);

        // Crosshair
        Text crosshair = CreateText("Crosshair", canvasGo.transform, "+", 30, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.82f));
        RectTransform chRt = crosshair.GetComponent<RectTransform>();
        chRt.anchorMin = new Vector2(0.5f, 0.5f);
        chRt.anchorMax = new Vector2(0.5f, 0.5f);
        chRt.sizeDelta = new Vector2(40f, 40f);

        // Interact prompt
        promptText = CreateText("Prompt", canvasGo.transform, string.Empty, 26, TextAnchor.MiddleCenter, new Color(1f, 0.92f, 0.45f, 1f));
        RectTransform prRt = promptText.GetComponent<RectTransform>();
        prRt.anchorMin = new Vector2(0.5f, 0.5f);
        prRt.anchorMax = new Vector2(0.5f, 0.5f);
        prRt.anchoredPosition = new Vector2(0f, -64f);
        prRt.sizeDelta = new Vector2(560f, 44f);
        promptText.gameObject.SetActive(false);

        // Toast
        toastText = CreateText("Toast", canvasGo.transform, string.Empty, 26, TextAnchor.MiddleCenter, new Color(0.55f, 1f, 0.65f, 1f));
        RectTransform tsRt = toastText.GetComponent<RectTransform>();
        tsRt.anchorMin = new Vector2(0.5f, 1f);
        tsRt.anchorMax = new Vector2(0.5f, 1f);
        tsRt.anchoredPosition = new Vector2(0f, -86f);
        tsRt.sizeDelta = new Vector2(680f, 46f);
        toastText.gameObject.SetActive(false);

        // Controls hint at bottom-center
        Text hint = CreateText("ControlsHint", canvasGo.transform,
            "1-5 / Колесо — слоти | ЛКМ/ПКМ — удар | Ctrl/C — ривок | E — дія | H — зілля | I — інвентар",
            17, TextAnchor.MiddleCenter, new Color(0.9f, 0.93f, 0.98f, 0.78f));
        RectTransform hRt = hint.GetComponent<RectTransform>();
        hRt.anchorMin = new Vector2(0.5f, 0f);
        hRt.anchorMax = new Vector2(0.5f, 0f);
        hRt.pivot = new Vector2(0.5f, 0f);
        hRt.anchoredPosition = new Vector2(0f, 12f);
        hRt.sizeDelta = new Vector2(820f, 28f);

        BuildInventoryPanel(canvasGo.transform);
        BuildDialoguePanel(canvasGo.transform);
        BuildShopPanel(canvasGo.transform);
        BuildPausePanel(canvasGo.transform);
    }

    private void BuildFortniteCompass(Transform parent)
    {
        GameObject compass = CreatePanel("FortniteCompass", parent, new Color(0.05f, 0.08f, 0.13f, 0.66f));
        RectTransform crt = compass.GetComponent<RectTransform>();
        crt.anchorMin = new Vector2(0.5f, 1f);
        crt.anchorMax = new Vector2(0.5f, 1f);
        crt.pivot = new Vector2(0.5f, 1f);
        crt.anchoredPosition = new Vector2(0f, -14f);
        crt.sizeDelta = new Vector2(540f, 44f);
        compass.AddComponent<RectMask2D>();

        string[] dirs = { "Пн", "ПнСх", "Сх", "ПдСх", "Пд", "ПдЗх", "Зх", "ПнЗх" };
        for (int i = 0; i < dirs.Length; i++)
        {
            float angle = i * 45f;
            bool isCardinal = i % 2 == 0;
            Text lbl = CreateText($"Dir_{dirs[i]}", compass.transform, dirs[i], isCardinal ? 20 : 15, TextAnchor.MiddleCenter,
                isCardinal ? Color.white : new Color(0.72f, 0.8f, 0.9f, 0.85f));
            lbl.fontStyle = isCardinal ? FontStyle.Bold : FontStyle.Normal;
            RectTransform rt = lbl.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(64f, 30f);

            compassMarkers.Add(new CompassMarker { angle = angle, label = lbl, rt = rt });
        }

        Text centerTick = CreateText("CenterTick", compass.transform, "▼", 13, TextAnchor.UpperCenter, new Color(1f, 0.86f, 0.25f, 1f));
        RectTransform tickRt = centerTick.GetComponent<RectTransform>();
        tickRt.anchorMin = new Vector2(0.5f, 1f);
        tickRt.anchorMax = new Vector2(0.5f, 1f);
        tickRt.pivot = new Vector2(0.5f, 1f);
        tickRt.anchoredPosition = new Vector2(0f, 1f);
        tickRt.sizeDelta = new Vector2(24f, 18f);

        compassDegreeText = CreateText("CompassDeg", parent, "0°", 15, TextAnchor.MiddleCenter, new Color(0.88f, 0.92f, 1f, 0.9f));
        RectTransform degRt = compassDegreeText.GetComponent<RectTransform>();
        degRt.anchorMin = new Vector2(0.5f, 1f);
        degRt.anchorMax = new Vector2(0.5f, 1f);
        degRt.pivot = new Vector2(0.5f, 1f);
        degRt.anchoredPosition = new Vector2(0f, -58f);
        degRt.sizeDelta = new Vector2(70f, 20f);
    }

    private void BuildFortniteStatusCard(Transform parent)
    {
        GameObject card = CreatePanel("FortniteStatusCard", parent, new Color(0.06f, 0.08f, 0.13f, 0.82f));
        RectTransform rt = card.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(0f, 0f);
        rt.pivot = new Vector2(0f, 0f);
        rt.anchoredPosition = new Vector2(26f, 26f);
        rt.sizeDelta = new Vector2(460f, 126f);

        GameObject lvlBadge = CreatePanel("LevelBadge", card.transform, new Color(0.14f, 0.25f, 0.45f, 0.98f));
        PositionTopLeft(lvlBadge.GetComponent<RectTransform>(), new Vector2(12f, -12f), new Vector2(82f, 82f));

        Text lvlCap = CreateText("LvlCaption", lvlBadge.transform, "РІВЕНЬ", 13, TextAnchor.UpperCenter, new Color(0.65f, 0.86f, 1f, 1f));
        lvlCap.fontStyle = FontStyle.Bold;
        PositionTopLeft(lvlCap.GetComponent<RectTransform>(), new Vector2(0f, -8f), new Vector2(82f, 20f));

        levelNumberText = CreateText("LvlNum", lvlBadge.transform, "1", 34, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.3f, 1f));
        levelNumberText.fontStyle = FontStyle.Bold;
        PositionTopLeft(levelNumberText.GetComponent<RectTransform>(), new Vector2(0f, -24f), new Vector2(82f, 48f));

        xpFill = CreateBar(card.transform, "XpBar", new Vector2(12f, -100f), new Vector2(82f, 12f), new Color(0.95f, 0.78f, 0.2f, 1f), out _);

        staminaFill = CreateBar(card.transform, "StaminaBar", new Vector2(106f, -14f), new Vector2(340f, 24f), new Color(0.12f, 0.72f, 0.98f, 1f), out staminaText);
        staminaText.fontSize = 15;

        hpFill = CreateBar(card.transform, "HPBar", new Vector2(106f, -44f), new Vector2(340f, 34f), new Color(0.2f, 0.82f, 0.38f, 1f), out hpText);
        hpText.fontSize = 19;
        hpText.fontStyle = FontStyle.Bold;

        coinsText = CreateText("CoinsText", card.transform, "Монети: 0", 18, TextAnchor.MiddleLeft, new Color(1f, 0.86f, 0.28f, 1f));
        coinsText.fontStyle = FontStyle.Bold;
        PositionTopLeft(coinsText.GetComponent<RectTransform>(), new Vector2(106f, -86f), new Vector2(150f, 28f));

        weaponText = CreateText("WeaponText", card.transform, "Зброя: Кулаки", 16, TextAnchor.MiddleRight, new Color(0.84f, 0.9f, 0.98f, 1f));
        PositionTopLeft(weaponText.GetComponent<RectTransform>(), new Vector2(252f, -86f), new Vector2(194f, 28f));
    }

    private void BuildFortniteHotbar(Transform parent)
    {
        GameObject container = new GameObject("FortniteHotbar");
        container.transform.SetParent(parent, false);
        RectTransform crt = container.AddComponent<RectTransform>();
        crt.anchorMin = new Vector2(1f, 0f);
        crt.anchorMax = new Vector2(1f, 0f);
        crt.pivot = new Vector2(1f, 0f);
        crt.anchoredPosition = new Vector2(-26f, 28f);
        crt.sizeDelta = new Vector2(510f, 108f);

        const float slotW = 92f;
        const float slotH = 98f;
        const float gap = 12f;

        for (int i = 0; i < HotbarSlotCount; i++)
        {
            int slotIdx = i;
            GameObject borderGo = CreatePanel($"SlotBorder_{i}", container.transform, new Color(0.25f, 0.3f, 0.38f, 0.8f));
            RectTransform rt = borderGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(slotW * 0.5f + i * (slotW + gap), 0f);
            rt.sizeDelta = new Vector2(slotW, slotH);

            GameObject bgGo = CreatePanel("BG", borderGo.transform, new Color(0.08f, 0.1f, 0.14f, 0.72f));
            RectTransform bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = new Vector2(3f, 3f);
            bgRt.offsetMax = new Vector2(-3f, -3f);

            GameObject rarityGo = CreatePanel("RarityBar", bgGo.transform, new Color(0.24f, 0.28f, 0.35f, 0.8f));
            RectTransform rrt = rarityGo.GetComponent<RectTransform>();
            rrt.anchorMin = new Vector2(0f, 0f);
            rrt.anchorMax = new Vector2(1f, 0f);
            rrt.pivot = new Vector2(0.5f, 0f);
            rrt.anchoredPosition = Vector2.zero;
            rrt.sizeDelta = new Vector2(0f, 6f);

            GameObject keyBox = CreatePanel("KeyBadge", bgGo.transform, new Color(0.04f, 0.05f, 0.08f, 0.85f));
            PositionTopLeft(keyBox.GetComponent<RectTransform>(), new Vector2(4f, -4f), new Vector2(22f, 20f));
            Text keyText = CreateText("Key", keyBox.transform, (i + 1).ToString(), 13, TextAnchor.MiddleCenter, Color.white);
            keyText.fontStyle = FontStyle.Bold;
            StretchFull(keyText.GetComponent<RectTransform>());

            Text tagText = CreateText("Tag", bgGo.transform, string.Empty, 11, TextAnchor.MiddleRight, Color.white);
            tagText.fontStyle = FontStyle.Bold;
            PositionTopLeft(tagText.GetComponent<RectTransform>(), new Vector2(28f, -4f), new Vector2(54f, 20f));

            Text nameText = CreateText("Name", bgGo.transform, "Порожньо", 14, TextAnchor.MiddleCenter, Color.white);
            nameText.fontStyle = FontStyle.Bold;
            RectTransform nrt = nameText.GetComponent<RectTransform>();
            nrt.anchorMin = new Vector2(0f, 0.24f);
            nrt.anchorMax = new Vector2(1f, 0.76f);
            nrt.offsetMin = new Vector2(5f, 0f);
            nrt.offsetMax = new Vector2(-5f, 0f);

            Text statText = CreateText("Stat", bgGo.transform, string.Empty, 12, TextAnchor.LowerLeft, new Color(0.95f, 0.92f, 0.65f, 1f));
            RectTransform srt = statText.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0f, 0f);
            srt.anchorMax = new Vector2(0.65f, 0.28f);
            srt.offsetMin = new Vector2(5f, 7f);
            srt.offsetMax = Vector2.zero;

            Text countText = CreateText("Count", bgGo.transform, string.Empty, 14, TextAnchor.LowerRight, Color.white);
            countText.fontStyle = FontStyle.Bold;
            RectTransform cntRt = countText.GetComponent<RectTransform>();
            cntRt.anchorMin = new Vector2(0.5f, 0f);
            cntRt.anchorMax = new Vector2(1f, 0.28f);
            cntRt.offsetMin = new Vector2(0f, 7f);
            cntRt.offsetMax = new Vector2(-5f, 0f);

            Button btn = borderGo.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => ActivateHotbarSlot(slotIdx));

            hotbarSlots[i] = new HotbarSlotUI
            {
                root = rt,
                borderImage = borderGo.GetComponent<Image>(),
                bgImage = bgGo.GetComponent<Image>(),
                rarityBar = rarityGo.GetComponent<Image>(),
                keyText = keyText,
                tagText = tagText,
                nameText = nameText,
                statText = statText,
                countText = countText,
                button = btn
            };
        }
    }

    private void BuildQuestCard(Transform parent)
    {
        GameObject questCard = CreatePanel("QuestCard", parent, new Color(0.06f, 0.08f, 0.13f, 0.8f));
        RectTransform qRt = questCard.GetComponent<RectTransform>();
        qRt.anchorMin = new Vector2(1f, 1f);
        qRt.anchorMax = new Vector2(1f, 1f);
        qRt.pivot = new Vector2(1f, 1f);
        qRt.anchoredPosition = new Vector2(-24f, -20f);
        qRt.sizeDelta = new Vector2(390f, 130f);

        GameObject headerBg = CreatePanel("HeaderBar", questCard.transform, new Color(0.14f, 0.22f, 0.36f, 0.92f));
        RectTransform hRt = headerBg.GetComponent<RectTransform>();
        hRt.anchorMin = new Vector2(0f, 1f);
        hRt.anchorMax = new Vector2(1f, 1f);
        hRt.pivot = new Vector2(0.5f, 1f);
        hRt.anchoredPosition = Vector2.zero;
        hRt.sizeDelta = new Vector2(0f, 30f);

        Text header = CreateText("HeaderTitle", headerBg.transform, "ЗАВДАННЯ", 16, TextAnchor.MiddleLeft, new Color(1f, 0.86f, 0.28f, 1f));
        header.fontStyle = FontStyle.Bold;
        RectTransform htRt = header.GetComponent<RectTransform>();
        htRt.anchorMin = Vector2.zero;
        htRt.anchorMax = Vector2.one;
        htRt.offsetMin = new Vector2(12f, 0f);
        htRt.offsetMax = Vector2.zero;

        questText = CreateText("QuestText", questCard.transform, string.Empty, 18, TextAnchor.UpperLeft, Color.white);
        RectTransform qtRt = questText.GetComponent<RectTransform>();
        qtRt.anchorMin = Vector2.zero;
        qtRt.anchorMax = Vector2.one;
        qtRt.offsetMin = new Vector2(12f, 10f);
        qtRt.offsetMax = new Vector2(-12f, -36f);
    }

    private void BuildInventoryPanel(Transform parent)
    {
        inventoryPanel = CreatePanel("InventoryPanel", parent, new Color(0f, 0f, 0f, 0.68f));
        StretchFull(inventoryPanel.GetComponent<RectTransform>());

        GameObject box = CreatePanel("Box", inventoryPanel.transform, new Color(0.11f, 0.13f, 0.18f, 0.98f));
        RectTransform bRt = box.GetComponent<RectTransform>();
        bRt.anchorMin = new Vector2(0.5f, 0.5f);
        bRt.anchorMax = new Vector2(0.5f, 0.5f);
        bRt.sizeDelta = new Vector2(620f, 560f);

        Text header = CreateText("Header", box.transform, "ІНВЕНТАР", 32, TextAnchor.MiddleLeft, Color.white);
        PositionTopLeft(header.GetComponent<RectTransform>(), new Vector2(24f, -18f), new Vector2(300f, 44f));

        Button closeBtn = CreateButton("CloseBtn", box.transform, "Закрити", new Color(0.72f, 0.25f, 0.25f, 1f), 20);
        RectTransform cRt = closeBtn.GetComponent<RectTransform>();
        cRt.anchorMin = new Vector2(1f, 1f);
        cRt.anchorMax = new Vector2(1f, 1f);
        cRt.pivot = new Vector2(1f, 1f);
        cRt.anchoredPosition = new Vector2(-20f, -18f);
        cRt.sizeDelta = new Vector2(130f, 42f);
        closeBtn.onClick.AddListener(() => ToggleInventory(false));

        inventoryListRoot = CreateVerticalList("List", box.transform, new Vector2(24f, 24f), new Vector2(-24f, -80f), 10f);
        inventoryPanel.SetActive(false);
    }

    private void BuildDialoguePanel(Transform parent)
    {
        dialoguePanel = CreatePanel("DialoguePanel", parent, new Color(0.08f, 0.1f, 0.15f, 0.94f));
        RectTransform rt = dialoguePanel.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0f);
        rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, 150f);
        rt.sizeDelta = new Vector2(820f, 240f);

        dialogueSpeakerText = CreateText("Speaker", dialoguePanel.transform, string.Empty, 28, TextAnchor.MiddleLeft, new Color(1f, 0.84f, 0.3f, 1f));
        PositionTopLeft(dialogueSpeakerText.GetComponent<RectTransform>(), new Vector2(26f, -18f), new Vector2(600f, 38f));

        dialogueBodyText = CreateText("Body", dialoguePanel.transform, string.Empty, 23, TextAnchor.UpperLeft, Color.white);
        RectTransform bodyRt = dialogueBodyText.GetComponent<RectTransform>();
        bodyRt.anchorMin = Vector2.zero;
        bodyRt.anchorMax = Vector2.one;
        bodyRt.offsetMin = new Vector2(26f, 68f);
        bodyRt.offsetMax = new Vector2(-26f, -64f);

        Button okBtn = CreateButton("OkButton", dialoguePanel.transform, "Зрозуміло", new Color(0.22f, 0.6f, 0.9f, 1f), 22);
        RectTransform okRt = okBtn.GetComponent<RectTransform>();
        okRt.anchorMin = new Vector2(1f, 0f);
        okRt.anchorMax = new Vector2(1f, 0f);
        okRt.pivot = new Vector2(1f, 0f);
        okRt.anchoredPosition = new Vector2(-24f, 16f);
        okRt.sizeDelta = new Vector2(180f, 44f);
        okBtn.onClick.AddListener(CloseDialogue);

        dialoguePanel.SetActive(false);
    }

    private void BuildShopPanel(Transform parent)
    {
        shopPanel = CreatePanel("ShopPanel", parent, new Color(0f, 0f, 0f, 0.72f));
        StretchFull(shopPanel.GetComponent<RectTransform>());

        GameObject box = CreatePanel("ShopBox", shopPanel.transform, new Color(0.11f, 0.13f, 0.18f, 0.98f));
        RectTransform bRt = box.GetComponent<RectTransform>();
        bRt.anchorMin = new Vector2(0.5f, 0.5f);
        bRt.anchorMax = new Vector2(0.5f, 0.5f);
        bRt.sizeDelta = new Vector2(1060f, 640f);

        shopTitleText = CreateText("ShopTitle", box.transform, "ТОРГОВЕЦЬ", 30, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.3f, 1f));
        PositionTopLeft(shopTitleText.GetComponent<RectTransform>(), new Vector2(24f, -18f), new Vector2(520f, 42f));

        shopCoinsText = CreateText("ShopCoins", box.transform, "Твої монети: 0", 24, TextAnchor.MiddleRight, new Color(1f, 0.85f, 0.25f, 1f));
        RectTransform scRt = shopCoinsText.GetComponent<RectTransform>();
        scRt.anchorMin = new Vector2(1f, 1f);
        scRt.anchorMax = new Vector2(1f, 1f);
        scRt.pivot = new Vector2(1f, 1f);
        scRt.anchoredPosition = new Vector2(-170f, -18f);
        scRt.sizeDelta = new Vector2(320f, 42f);

        Button closeBtn = CreateButton("CloseShopBtn", box.transform, "Закрити", new Color(0.72f, 0.25f, 0.25f, 1f), 20);
        RectTransform cRt = closeBtn.GetComponent<RectTransform>();
        cRt.anchorMin = new Vector2(1f, 1f);
        cRt.anchorMax = new Vector2(1f, 1f);
        cRt.pivot = new Vector2(1f, 1f);
        cRt.anchoredPosition = new Vector2(-22f, -18f);
        cRt.sizeDelta = new Vector2(130f, 42f);
        closeBtn.onClick.AddListener(CloseShop);

        Text buyHeader = CreateText("BuyHeader", box.transform, "ТОВАРИ КРАМНИЦІ", 20, TextAnchor.MiddleLeft, new Color(0.65f, 0.9f, 1f, 1f));
        PositionTopLeft(buyHeader.GetComponent<RectTransform>(), new Vector2(24f, -72f), new Vector2(480f, 30f));

        Text sellHeader = CreateText("SellHeader", box.transform, "ПРОДАТИ З ІНВЕНТАРЮ", 20, TextAnchor.MiddleLeft, new Color(1f, 0.82f, 0.55f, 1f));
        PositionTopLeft(sellHeader.GetComponent<RectTransform>(), new Vector2(556f, -72f), new Vector2(460f, 30f));

        shopBuyRoot = CreateVerticalList("BuyList", box.transform, new Vector2(24f, 24f), new Vector2(-536f, -110f), 8f);
        shopSellRoot = CreateVerticalList("SellList", box.transform, new Vector2(556f, 24f), new Vector2(-24f, -110f), 8f);

        shopPanel.SetActive(false);
    }

    private void BuildPausePanel(Transform parent)
    {
        pausePanel = CreatePanel("PausePanel", parent, new Color(0f, 0f, 0f, 0.72f));
        StretchFull(pausePanel.GetComponent<RectTransform>());

        GameObject box = CreatePanel("PauseBox", pausePanel.transform, new Color(0.12f, 0.14f, 0.2f, 0.98f));
        RectTransform bRt = box.GetComponent<RectTransform>();
        bRt.anchorMin = new Vector2(0.5f, 0.5f);
        bRt.anchorMax = new Vector2(0.5f, 0.5f);
        bRt.sizeDelta = new Vector2(420f, 300f);

        Text title = CreateText("Title", box.transform, "ПАУЗА", 36, TextAnchor.MiddleCenter, Color.white);
        RectTransform tRt = title.GetComponent<RectTransform>();
        tRt.anchorMin = new Vector2(0.5f, 1f);
        tRt.anchorMax = new Vector2(0.5f, 1f);
        tRt.anchoredPosition = new Vector2(0f, -52f);
        tRt.sizeDelta = new Vector2(360f, 50f);

        Button resumeBtn = CreateButton("ResumeBtn", box.transform, "ПРОДОВЖИТИ", new Color(0.22f, 0.7f, 0.35f, 1f), 24);
        RectTransform rRt = resumeBtn.GetComponent<RectTransform>();
        rRt.anchorMin = new Vector2(0.5f, 0.5f);
        rRt.anchorMax = new Vector2(0.5f, 0.5f);
        rRt.anchoredPosition = new Vector2(0f, 10f);
        rRt.sizeDelta = new Vector2(260f, 58f);
        resumeBtn.onClick.AddListener(() => TogglePause(false));

        Button restartBtn = CreateButton("RestartBtn", box.transform, "ПОЧАТИ ЗАНОВО", new Color(0.32f, 0.42f, 0.55f, 1f), 22);
        RectTransform rsRt = restartBtn.GetComponent<RectTransform>();
        rsRt.anchorMin = new Vector2(0.5f, 0.5f);
        rsRt.anchorMax = new Vector2(0.5f, 0.5f);
        rsRt.anchoredPosition = new Vector2(0f, -68f);
        rsRt.sizeDelta = new Vector2(260f, 58f);
        restartBtn.onClick.AddListener(() =>
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        });

        pausePanel.SetActive(false);
    }

    private static Color GetRarityColor(ItemData item)
    {
        if (item == null) return new Color(0.5f, 0.55f, 0.65f, 1f);
        return item.itemType switch
        {
            ItemType.Weapon when item.power >= 40f => new Color(0.72f, 0.34f, 0.98f, 1f),
            ItemType.Weapon when item.power >= 28f => new Color(0.22f, 0.65f, 1f, 1f),
            ItemType.Weapon => new Color(0.28f, 0.85f, 0.42f, 1f),
            ItemType.Potion when item.power >= 70f => new Color(0.22f, 0.65f, 1f, 1f),
            ItemType.Potion => new Color(0.92f, 0.3f, 0.35f, 1f),
            ItemType.StaminaPotion => new Color(0.14f, 0.78f, 0.98f, 1f),
            ItemType.QuestItem => new Color(1f, 0.78f, 0.22f, 1f),
            _ => new Color(0.65f, 0.7f, 0.78f, 1f)
        };
    }

    private static string GetItemTypeTag(ItemData item)
    {
        return item.itemType switch
        {
            ItemType.Weapon => "ЗБРОЯ",
            ItemType.Potion => "ЗІЛЛЯ",
            ItemType.StaminaPotion => "ЕНЕРГІЯ",
            ItemType.QuestItem => "КВЕСТ",
            _ => "РІЧ"
        };
    }

    private static string GetItemStatTag(ItemData item)
    {
        return item.itemType switch
        {
            ItemType.Weapon => $"+{Mathf.RoundToInt(item.power)} DMG",
            ItemType.Potion => $"+{Mathf.RoundToInt(item.power)} HP",
            ItemType.StaminaPotion => $"+{Mathf.RoundToInt(item.power)} ST",
            _ => string.Empty
        };
    }

    private Transform CreateVerticalList(string name, Transform parent, Vector2 offsetMin, Vector2 offsetMax, float spacing)
    {
        GameObject listGo = new GameObject(name);
        listGo.transform.SetParent(parent, false);
        RectTransform lRt = listGo.AddComponent<RectTransform>();
        lRt.anchorMin = Vector2.zero;
        lRt.anchorMax = Vector2.one;
        lRt.offsetMin = offsetMin;
        lRt.offsetMax = offsetMax;
        VerticalLayoutGroup vlg = listGo.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = spacing;
        vlg.childControlHeight = false;
        vlg.childControlWidth = true;
        vlg.childForceExpandHeight = false;
        vlg.childForceExpandWidth = true;
        return listGo.transform;
    }

    private Image CreateBar(Transform parent, string name, Vector2 pos, Vector2 size, Color fillColor, out Text label)
    {
        GameObject bg = CreatePanel(name, parent, new Color(0.13f, 0.16f, 0.22f, 0.95f));
        PositionTopLeft(bg.GetComponent<RectTransform>(), pos, size);

        GameObject fillGo = new GameObject("Fill");
        fillGo.transform.SetParent(bg.transform, false);
        RectTransform frt = fillGo.AddComponent<RectTransform>();
        StretchFull(frt);
        Image fill = fillGo.AddComponent<Image>();
        fill.color = fillColor;
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        fill.sprite = whiteSprite;
        fill.raycastTarget = false;

        label = CreateText("Text", bg.transform, string.Empty, 17, TextAnchor.MiddleCenter, Color.white);
        StretchFull(label.GetComponent<RectTransform>());
        return fill;
    }

    private GameObject CreatePanel(string name, Transform parent, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<RectTransform>();
        Image img = go.AddComponent<Image>();
        img.color = color;
        return go;
    }

    private Text CreateText(string name, Transform parent, string content, int size, TextAnchor align, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<RectTransform>();
        Text t = go.AddComponent<Text>();
        t.font = uiFont;
        t.text = content;
        t.fontSize = size;
        t.alignment = align;
        t.color = color;
        t.raycastTarget = false;
        return t;
    }

    private Button CreateButton(string name, Transform parent, string label, Color bgColor, int fontSize)
    {
        GameObject go = CreatePanel(name, parent, bgColor);
        Button btn = go.AddComponent<Button>();
        Text txt = CreateText("Label", go.transform, label, fontSize, TextAnchor.MiddleCenter, Color.white);
        StretchFull(txt.GetComponent<RectTransform>());
        return btn;
    }

    private static void ClearChildren(Transform root)
    {
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            Destroy(root.GetChild(i).gameObject);
        }
    }

    private static void PositionTopLeft(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
