using UnityEngine;
using System.Collections;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Кузница Окуня в «Проклятых Топях» + система постоянной прокачки (4 ветки по 5 уровней).
/// Сохраняется в отдельный ключ PlayerPrefs (OSTRIE_FORGE_V1), не затрагивая OSTRIE_SAVE_V1 и OSTRIE_SHOP_V1.
/// </summary>
[DefaultExecutionOrder(1455)]
public class BogdanForge : MonoBehaviour
{
    public static BogdanForge Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.menuOpen;

    const float SwampY = 420f;
    const float AnvilX = 23.2f;
    const float FurnaceX = 25.5f;
    const float BarrelX = 27.7f;
    const float RackX = 17.4f;
    const int MaxLevel = 5;
    const string ForgeSaveKey = "OSTRIE_FORGE_V1";

    readonly int[] prices = { 30, 60, 100, 150, 220 };

    OstrieGenerator game;
    BogdanExpansion expansion;
    BogdanApocalypse apocalypse;
    BogdanSaveRoom save;
    BogdanHollowCombat hollow;

    Transform player;
    Sprite pixel;
    Sprite spFurnace, spAnvil, spRack, spBarrel;
    Sprite spGlow;
    readonly Texture2D[] branchIcons = new Texture2D[4];

    Transform forgeRoot;
    Transform furnaceTransform;
    SpriteRenderer furnaceGlowSR;

    AudioSource fx;
    AudioClip anvilHitClip;
    AudioClip denyClip;

    bool ready;
    bool menuOpen;
    bool nearAnvil;
    float interactCooldown;
    float sparkTimer;
    string forgeNotice = "";
    float forgeNoticeTimer;

    // 0: Заточка острия, 1: Закалка тела, 2: Лёгкий шаг, 3: Жила Души
    readonly int[] levels = new int[4];

    class BranchDef
    {
        public string iconFile;
        public string name;
        public string perLevelDesc;
    }

    readonly BranchDef[] branches =
    {
        new BranchDef { iconFile = "icon_edge",     name = "Заточка острия", perLevelDesc = "+12% к базовому урону копьём за ур." },
        new BranchDef { iconFile = "icon_temper",   name = "Закалка тела",   perLevelDesc = "+1 макс. ХП и +10% к силе лечения за ур." },
        new BranchDef { iconFile = "icon_step",     name = "Лёгкий шаг",     perLevelDesc = "+5% скорости и -7% КД рывка за ур." },
        new BranchDef { iconFile = "icon_soulvein", name = "Жила Души",      perLevelDesc = "+15% набора Души и +10% урона даров за ур." }
    };

    [System.Serializable]
    class ForgeSaveData
    {
        public int[] levels = new int[4];
    }

    // --- ПУБЛИЧНЫЕ МОДИФИКАТОРЫ ДЛЯ ВСЕХ СИСТЕМ ---
    public float SpearDamageMult => 1f + 0.12f * levels[0];
    public int BonusMaxHP => levels[1];
    public float HealPowerMult => 1f + 0.10f * levels[1];
    public float MoveSpeedMult => 1f + 0.05f * levels[2];
    public float DashCooldownMult => Mathf.Pow(0.93f, levels[2]);
    public float SoulGainMult => 1f + 0.15f * levels[3];
    public float GiftsDamageMult => 1f + 0.10f * levels[3];
    public int TotalUpgradeLevels => levels[0] + levels[1] + levels[2] + levels[3];
    public int GetLevel(int idx) => (idx >= 0 && idx < levels.Length) ? levels[idx] : 0;

    public static void RecomputeSharedModifiers()
    {
        int shopHP = BogdanShop.Instance != null ? BogdanShop.Instance.BonusMaxHP : 0;
        int forgeHP = Instance != null ? Instance.BonusMaxHP : 0;
        BogdanHollowCombat.BonusMaxHP = shopHP + forgeHP;

        float shopDash = BogdanShop.Instance != null ? BogdanShop.Instance.DashCooldownMult : 1f;
        float forgeDash = Instance != null ? Instance.DashCooldownMult : 1f;
        BogdanHollowCombat.DashCooldownMult = shopDash * forgeDash;

        BogdanHollowCombat.SoulGainMult = Instance != null ? Instance.SoulGainMult : 1f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (FindFirstObjectByType<BogdanForge>() == null)
            new GameObject("BOGDAN - Okun Forge").AddComponent<BogdanForge>();
    }

    void Awake()
    {
        Instance = this;
    }

    IEnumerator Start()
    {
        while (true)
        {
            game = OstrieGenerator.Instance != null ? OstrieGenerator.Instance : FindFirstObjectByType<OstrieGenerator>();
            expansion = BogdanExpansion.Instance != null ? BogdanExpansion.Instance : FindFirstObjectByType<BogdanExpansion>();
            apocalypse = BogdanApocalypse.Instance != null ? BogdanApocalypse.Instance : FindFirstObjectByType<BogdanApocalypse>();
            save = BogdanSaveRoom.Instance != null ? BogdanSaveRoom.Instance : FindFirstObjectByType<BogdanSaveRoom>();
            hollow = BogdanHollowCombat.Instance != null ? BogdanHollowCombat.Instance : FindFirstObjectByType<BogdanHollowCombat>();

            if (game != null && expansion != null && apocalypse != null && save != null && game.Player != null)
                break;

            yield return null;
        }

        player = game.Player;
        CreateTextures();
        LoadForgeAssets();
        CreateAudio();
        BuildForgeInSwamp();
        RecomputeSharedModifiers();

        ready = true;
    }

    void CreateTextures()
    {
        Texture2D pt = new Texture2D(1, 1);
        pt.SetPixel(0, 0, Color.white);
        pt.filterMode = FilterMode.Point;
        pt.Apply();
        pixel = Sprite.Create(pt, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);

        const int s = 48;
        Texture2D g = new Texture2D(s, s, TextureFormat.RGBA32, false);
        g.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < s; y++)
        {
            for (int x = 0; x < s; x++)
            {
                float dx = (x - s * 0.5f) / (s * 0.5f);
                float dy = (y - s * 0.5f) / (s * 0.5f);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                g.SetPixel(x, y, new Color(1f, 0.54f, 0.14f, a * a * 0.72f));
            }
        }
        g.Apply();
        spGlow = Sprite.Create(g, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
    }

    Texture2D LoadTex(string name)
    {
        Texture2D t = Resources.Load<Texture2D>("Forge/" + name);
        if (t == null)
        {
            Sprite sp = Resources.Load<Sprite>("Forge/" + name);
            if (sp != null) t = sp.texture;
        }
        if (t != null)
        {
            t.filterMode = FilterMode.Point;
            t.wrapMode = TextureWrapMode.Clamp;
        }
        return t;
    }

    Sprite LoadSp(string name, float worldHeight, Vector2 pivot)
    {
        Texture2D t = LoadTex(name);
        if (t == null) return pixel;
        float ppu = Mathf.Max(8f, t.height / worldHeight);
        return Sprite.Create(t, new Rect(0, 0, t.width, t.height), pivot, ppu, 0, SpriteMeshType.FullRect);
    }

    void LoadForgeAssets()
    {
        spFurnace = LoadSp("forge_furnace", 3.6f, new Vector2(0.5f, 0.02f));
        spAnvil = LoadSp("forge_anvil", 1.38f, new Vector2(0.5f, 0.02f));
        spRack = LoadSp("forge_rack", 2.45f, new Vector2(0.5f, 0.02f));
        spBarrel = LoadSp("forge_barrel", 1.32f, new Vector2(0.5f, 0.02f));

        for (int i = 0; i < branches.Length; i++)
            branchIcons[i] = LoadTex(branches[i].iconFile);
    }

    void CreateAudio()
    {
        fx = gameObject.AddComponent<AudioSource>();
        fx.playOnAwake = false;
        fx.spatialBlend = 0f;
        fx.volume = 0.85f;

        // Звук звонкого удара молота по наковальне
        int rate = 44100;
        float dur = 0.48f;
        int len = Mathf.CeilToInt(rate * dur);
        float[] data = new float[len];
        System.Random rng = new System.Random(777);
        for (int i = 0; i < len; i++)
        {
            float t = (float)i / rate;
            float env = Mathf.Exp(-7.5f * t);
            float strike = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-45f * t) * 0.55f;
            float ring1 = Mathf.Sin(t * 1120f * 6.28318f) * 0.42f;
            float ring2 = Mathf.Sin(t * 1685f * 6.28318f) * 0.28f;
            float ring3 = Mathf.Sin(t * 2520f * 6.28318f) * 0.16f * Mathf.Exp(-4f * t);
            data[i] = (strike + (ring1 + ring2 + ring3) * env) * 0.72f;
        }
        anvilHitClip = AudioClip.Create("ForgeAnvilHit", len, 1, rate, false);
        anvilHitClip.SetData(data, 0);

        int dLen = Mathf.CeilToInt(rate * 0.16f);
        float[] dData = new float[dLen];
        for (int i = 0; i < dLen; i++)
        {
            float t = (float)i / rate;
            dData[i] = Mathf.Sin(t * 170f * 6.28318f) * Mathf.Exp(-14f * t) * 0.5f;
        }
        denyClip = AudioClip.Create("ForgeDeny", dLen, 1, rate, false);
        denyClip.SetData(dData, 0);
    }

    void BuildForgeInSwamp()
    {
        forgeRoot = new GameObject("Okun Blacksmith Forge").transform;

        // Стойка с копьями и инструментами слева от Окуня
        SpawnProp("Forge Weapon Rack", spRack, new Vector3(RackX, SwampY, 0f), 12);

        // Наковальня прямо рядом с Окунем (x = 23)
        SpawnProp("Forge Anvil", spAnvil, new Vector3(AnvilX, SwampY, 0f), 15);

        // Каменный горн с огнём и тёплым свечением (x = 25.4)
        furnaceTransform = SpawnProp("Forge Furnace", spFurnace, new Vector3(FurnaceX, SwampY, 0f), 13);

        GameObject glow = new GameObject("Forge Warm Glow");
        glow.transform.SetParent(forgeRoot, false);
        glow.transform.position = new Vector3(FurnaceX, SwampY + 1.1f, 0f);
        glow.transform.localScale = new Vector3(5.6f, 4.4f, 1f);
        furnaceGlowSR = glow.AddComponent<SpriteRenderer>();
        furnaceGlowSR.sprite = spGlow;
        furnaceGlowSR.color = new Color(1f, 0.62f, 0.22f, 0.52f);
        furnaceGlowSR.sortingOrder = 11;

        // Бочка с водой для закалки (x = 27.6)
        SpawnProp("Forge Quench Barrel", spBarrel, new Vector3(BarrelX, SwampY, 0f), 14);
    }

    Transform SpawnProp(string name, Sprite sp, Vector3 pos, int order)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(forgeRoot, false);
        go.transform.position = pos;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp;
        sr.sortingOrder = order;
        return go.transform;
    }

    // ---------------------------------------------------------
    // СОХРАНЕНИЕ / ЗАГРУЗКА / СБРОС (OSTRIE_FORGE_V1)
    // ---------------------------------------------------------

    public void SaveForgeState()
    {
        ForgeSaveData data = new ForgeSaveData { levels = (int[])levels.Clone() };
        PlayerPrefs.SetString(ForgeSaveKey, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
    }

    public void LoadForgeState()
    {
        CloseMenu();
        ResetForgeUpgrades(false);

        if (!PlayerPrefs.HasKey(ForgeSaveKey))
            return;

        try
        {
            ForgeSaveData data = JsonUtility.FromJson<ForgeSaveData>(PlayerPrefs.GetString(ForgeSaveKey));
            if (data != null && data.levels != null)
            {
                int n = Mathf.Min(levels.Length, data.levels.Length);
                for (int i = 0; i < n; i++)
                    levels[i] = Mathf.Clamp(data.levels[i], 0, MaxLevel);
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[BogdanForge] Damaged forge save: " + ex.Message);
        }

        RecomputeSharedModifiers();
    }

    public void ResetForgeUpgrades(bool clearSavedPref = false)
    {
        CloseMenu();
        for (int i = 0; i < levels.Length; i++)
            levels[i] = 0;
        RecomputeSharedModifiers();

        if (clearSavedPref && PlayerPrefs.HasKey(ForgeSaveKey))
        {
            PlayerPrefs.DeleteKey(ForgeSaveKey);
            PlayerPrefs.Save();
        }
    }

    public void CloseMenu()
    {
        menuOpen = false;
    }

    // ---------------------------------------------------------
    // ПОКУПКА УЛУЧШЕНИЯ В КУЗНИЦЕ
    // ---------------------------------------------------------

    void TryUpgrade(int idx)
    {
        if (idx < 0 || idx >= levels.Length || expansion == null)
            return;

        if (levels[idx] >= MaxLevel)
        {
            ShowNotice("МАКСИМАЛЬНЫЙ УРОВЕНЬ", 1.5f);
            return;
        }

        int cost = prices[levels[idx]];
        if (expansion.Coins < cost)
        {
            if (fx != null && denyClip != null) fx.PlayOneShot(denyClip, 0.7f);
            ShowNotice("НЕ ХВАТАЕТ ЗОЛОТА", 1.6f);
            return;
        }

        expansion.Coins -= cost;
        levels[idx]++;
        RecomputeSharedModifiers();

        // Закалка тела: сразу долечивает +1 ХП (и поднимает к новому макс. ХП)
        if (idx == 1)
        {
            int maxHP = hollow != null ? hollow.GetMaxPlayerHP() : (5 + BogdanHollowCombat.BonusMaxHP);
            expansion.HP = Mathf.Min(maxHP, expansion.HP + 1);
        }

        SaveForgeState();

        if (fx != null && anvilHitClip != null)
            fx.PlayOneShot(anvilHitClip, 0.9f);

        SpawnForgeSparks(new Vector3(AnvilX, SwampY + 1.05f, 0f), 18);
        ShowNotice("ВЫКОВАНО: " + branches[idx].name.ToUpper() + " (УР. " + levels[idx] + ")", 2.2f);
    }

    void ShowNotice(string text, float duration)
    {
        forgeNotice = text;
        forgeNoticeTimer = duration;
    }

    // ---------------------------------------------------------
    // ЦИКЛ ОБНОВЛЕНИЯ, ОГОНЬ ГОРНА И ИСКРЫ
    // ---------------------------------------------------------

    void Update()
    {
        if (!ready || player == null || game == null)
            return;

        if (forgeNoticeTimer > 0f)
            forgeNoticeTimer -= Time.unscaledDeltaTime;

        int state = apocalypse != null ? apocalypse.State : 2;
        bool inSwamp = BogdanStoryAndZones.Instance != null && BogdanStoryAndZones.Instance.CustomZone == 20;

        if (!inSwamp || state != 2 || (save != null && save.Inside) || BogdanStoryAndZones.IsInDialogue)
        {
            menuOpen = false;
            nearAnvil = false;
            return;
        }

        if (Time.timeScale <= 0f)
            return;

        float dt = Time.deltaTime;
        if (interactCooldown > 0f) interactCooldown -= dt;

        // Анимация огня и пульсации тёплого света вокруг горна
        float flicker = 0.85f + 0.15f * Mathf.Sin(Time.time * 9.5f) + 0.08f * Mathf.Sin(Time.time * 19.3f);
        if (furnaceGlowSR != null)
        {
            furnaceGlowSR.color = new Color(1f, 0.56f, 0.16f, Mathf.Clamp(0.46f * flicker, 0.30f, 0.65f));
            furnaceGlowSR.transform.localScale = new Vector3(5.4f + flicker * 0.45f, 4.2f + flicker * 0.35f, 1f);
        }
        if (furnaceTransform != null)
        {
            float sx = 1f + (flicker - 0.9f) * 0.025f;
            float sy = 1f + (flicker - 0.9f) * 0.035f;
            furnaceTransform.localScale = new Vector3(sx, sy, 1f);
        }

        // Редкие вылетающие искры из горна
        sparkTimer -= dt;
        if (sparkTimer <= 0f)
        {
            sparkTimer = Random.Range(0.45f, 0.95f);
            SpawnForgeSparks(new Vector3(FurnaceX + Random.Range(-0.55f, 0.55f), SwampY + 1.15f, 0f), Random.Range(1, 3));
        }

        nearAnvil = Mathf.Abs(player.position.x - AnvilX) < 1.75f && Mathf.Abs(player.position.y - SwampY) < 2.2f;

        bool interact = false;
        bool escape = false;
        bool k1 = false, k2 = false, k3 = false, k4 = false;

#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null)
        {
            interact = kb.eKey.wasPressedThisFrame;
            escape = kb.escapeKey.wasPressedThisFrame;
            k1 = kb.digit1Key.wasPressedThisFrame;
            k2 = kb.digit2Key.wasPressedThisFrame;
            k3 = kb.digit3Key.wasPressedThisFrame;
            k4 = kb.digit4Key.wasPressedThisFrame;
        }
#else
        interact = Input.GetKeyDown(KeyCode.E);
        escape = Input.GetKeyDown(KeyCode.Escape);
        k1 = Input.GetKeyDown(KeyCode.Alpha1);
        k2 = Input.GetKeyDown(KeyCode.Alpha2);
        k3 = Input.GetKeyDown(KeyCode.Alpha3);
        k4 = Input.GetKeyDown(KeyCode.Alpha4);
#endif

        if (menuOpen)
        {
            game.VelocityX = 0f;
            game.AttackTimer = 0f;
            game.AttackCooldown = 0.2f;

            if (escape || (interact && interactCooldown <= 0f))
            {
                menuOpen = false;
                interactCooldown = 0.3f;
                return;
            }

            if (k1) TryUpgrade(0);
            else if (k2) TryUpgrade(1);
            else if (k3) TryUpgrade(2);
            else if (k4) TryUpgrade(3);
            return;
        }

        if (nearAnvil && interact && interactCooldown <= 0f)
        {
            menuOpen = true;
            interactCooldown = 0.3f;
        }
    }

    void SpawnForgeSparks(Vector3 origin, int count)
    {
        for (int i = 0; i < count; i++)
        {
            GameObject sp = new GameObject("Forge Spark");
            sp.transform.position = origin;
            float sz = Random.Range(0.06f, 0.12f);
            sp.transform.localScale = new Vector3(sz, sz, 1f);
            SpriteRenderer sr = sp.AddComponent<SpriteRenderer>();
            sr.sprite = pixel;
            sr.color = i % 2 == 0 ? new Color(1f, 0.86f, 0.38f, 1f) : new Color(1f, 0.45f, 0.14f, 1f);
            sr.sortingOrder = 76;

            Vector3 vel = new Vector3(Random.Range(-2.2f, 2.2f), Random.Range(1.8f, 4.8f), 0f);
            StartCoroutine(AnimateSpark(sp, sr, vel, sz));
        }
    }

    IEnumerator AnimateSpark(GameObject go, SpriteRenderer sr, Vector3 vel, float sz)
    {
        float life = Random.Range(0.45f, 0.95f);
        float t = 0f;
        Color baseCol = sr != null ? sr.color : Color.yellow;
        while (t < life && go != null)
        {
            float dt = Time.deltaTime;
            t += dt;
            float k = Mathf.Clamp01(t / life);
            vel.y -= 4.5f * dt;
            go.transform.position += vel * dt;
            go.transform.localScale = Vector3.one * (sz * (1f - k * 0.5f));
            if (sr != null)
                sr.color = new Color(baseCol.r, baseCol.g, baseCol.b, 1f - k);
            yield return null;
        }
        if (go != null) Destroy(go);
    }

    // ---------------------------------------------------------
    // UI КУЗНИЦЫ ОКУНЯ (BogdanUITheme + Minecraft шрифт)
    // ---------------------------------------------------------

    void OnGUI()
    {
        if (!ready) return;

        int state = apocalypse != null ? apocalypse.State : 2;
        bool inSwamp = BogdanStoryAndZones.Instance != null && BogdanStoryAndZones.Instance.CustomZone == 20;
        if (!inSwamp || state != 2 || (save != null && save.Inside) || BogdanStoryAndZones.IsInDialogue)
            return;

        int oldDepth = GUI.depth;
        GUI.depth = -255;

        if (forgeNoticeTimer > 0f && !string.IsNullOrEmpty(forgeNotice))
            BogdanUITheme.DrawNoticeBanner(forgeNotice, 0.11f, new Color(1f, 0.78f, 0.38f));

        if (!menuOpen)
        {
            if (nearAnvil)
                BogdanUITheme.DrawPromptBanner("[E] КУЗНИЦА ОКУНЯ", 118f);
            GUI.depth = oldDepth;
            return;
        }

        // Окно ковки
        float w = Mathf.Min(720f, Screen.width - 36f);
        float h = Mathf.Min(490f, Screen.height - 36f);
        float x = (Screen.width - w) * 0.5f;
        float y = (Screen.height - h) * 0.5f;

        BogdanUITheme.DrawPanel(new Rect(x, y, w, h));

        BogdanUITheme.DrawOutlinedText(
            new Rect(x, y + 14f, w, 34f),
            "КУЗНИЦА ОКУНЯ",
            22,
            new Color(1f, 0.80f, 0.42f),
            TextAnchor.MiddleCenter,
            true,
            false
        );

        int coins = expansion != null ? expansion.Coins : 0;
        BogdanUITheme.DrawOutlinedText(
            new Rect(x, y + 48f, w, 24f),
            "ЗОЛОТО: " + coins + "   •   КЛАВИШИ [1-4] ИЛИ КНОПКИ НИЖЕ",
            12,
            new Color(0.95f, 0.86f, 0.62f),
            TextAnchor.MiddleCenter,
            true,
            false
        );

        float rowTop = y + 82f;
        float rowH = 84f;

        for (int i = 0; i < branches.Length; i++)
        {
            float ry = rowTop + i * (rowH + 6f);
            Rect rowR = new Rect(x + 18f, ry, w - 36f, rowH);
            BogdanUITheme.DrawBadge(rowR);

            // Иконка ветки
            float iSz = 50f;
            Rect iconR = new Rect(rowR.x + 10f, ry + (rowH - iSz) * 0.5f, iSz, iSz);
            if (branchIcons[i] != null)
            {
                Color prev = GUI.color;
                GUI.color = Color.white;
                GUI.DrawTexture(iconR, branchIcons[i], ScaleMode.ScaleToFit);
                GUI.color = prev;
            }

            int lv = levels[i];
            bool maxed = lv >= MaxLevel;
            int cost = maxed ? 0 : prices[lv];
            bool canAfford = !maxed && coins >= cost;

            float tx = iconR.xMax + 14f;
            float tw = rowR.width - iSz - 178f;

            BogdanUITheme.DrawOutlinedText(
                new Rect(tx, ry + 7f, tw, 24f),
                "[" + (i + 1) + "] " + branches[i].name + "   (УР. " + lv + "/" + MaxLevel + ")",
                14,
                maxed ? new Color(0.62f, 0.96f, 0.72f) : new Color(0.98f, 0.88f, 0.64f),
                TextAnchor.MiddleLeft,
                true,
                false
            );

            BogdanUITheme.DrawOutlinedText(
                new Rect(tx, ry + 31f, tw, 22f),
                branches[i].perLevelDesc,
                11,
                new Color(0.86f, 0.85f, 0.82f),
                TextAnchor.MiddleLeft,
                false,
                false
            );

            // 5 пиксельных ячеек уровня
            for (int p = 0; p < MaxLevel; p++)
            {
                Color pipCol = p < lv
                    ? new Color(1f, 0.72f, 0.24f, 1f)
                    : new Color(0.18f, 0.16f, 0.24f, 0.95f);
                BogdanUITheme.FillRect(new Rect(tx + p * 26f, ry + 58f, 21f, 10f), new Color(0.05f, 0.04f, 0.08f, 1f));
                BogdanUITheme.FillRect(new Rect(tx + p * 26f + 1.5f, ry + 59.5f, 18f, 7f), pipCol);
            }

            // Кнопка ковки справа
            Rect btnR = new Rect(rowR.xMax - 144f, ry + 18f, 132f, 46f);
            if (maxed)
            {
                BogdanUITheme.DrawBadge(btnR);
                BogdanUITheme.DrawOutlinedText(btnR, "МАКС.", 13, new Color(0.62f, 0.96f, 0.72f), TextAnchor.MiddleCenter, true, false);
            }
            else
            {
                string lbl = "КОВАТЬ\n" + cost + " ЗОЛ.";
                if (BogdanUITheme.DrawButton(btnR, lbl, 12))
                    TryUpgrade(i);
            }
        }

        // Кнопка закрытия
        if (BogdanUITheme.DrawButton(new Rect(x + (w - 180f) * 0.5f, y + h - 46f, 180f, 34f), "ЗАКРЫТЬ [E]", 13))
        {
            menuOpen = false;
            interactCooldown = 0.3f;
        }

        GUI.depth = oldDepth;
    }
}
