using UnityEngine;
using System.Collections;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Кузница Билли в «Проклятых Топях»:
/// - спрайт мастера Билли у наковальни (Assets/Resources/Forge/billy_blacksmith.png),
/// - зацикленная музыка ковки (Assets/Resources/Forge/forge_music) с приглушением фона локации,
/// - 4 ветки постоянной прокачки (OSTRIE_FORGE_V1),
/// - мини-катсцена ковки (3 удара молота + искры + shake + эпичный баннер в стиле Skyrim).
/// </summary>
[DefaultExecutionOrder(1485)]
public class BogdanForge : MonoBehaviour
{
    public static BogdanForge Instance { get; private set; }
    public static bool IsOpen => Instance != null && (Instance.menuOpen || Instance.forgingCutscene);

    const float SwampY = 420f;
    const float AnvilX = 23.0f;
    const float FurnaceX = 25.8f;
    const float BarrelX = 28.0f;
    const float RackX = 17.6f;
    const int MaxLevel = 5;
    const int MaxTotalSkill = 20;
    const string ForgeSaveKey = "OSTRIE_FORGE_V1";

    readonly int[] prices = { 30, 60, 100, 150, 220 };

    OstrieGenerator game;
    BogdanExpansion expansion;
    BogdanApocalypse apocalypse;
    BogdanSaveRoom save;
    BogdanHollowCombat hollow;

    Transform player;
    Camera cam;
    Sprite pixel;
    Sprite spFurnace, spAnvil, spRack, spBarrel, spBilly;
    Sprite spGlow;
    readonly Texture2D[] branchIcons = new Texture2D[4];

    Transform forgeRoot;
    Transform furnaceTransform;
    Transform billyTransform;
    SpriteRenderer furnaceGlowSR;

    AudioSource fx;
    AudioSource forgeMusicSource;
    AudioClip anvilHitClip;
    AudioClip denyClip;
    AudioClip skyrimChimeClip;
    AudioClip forgeMusicClip;

    bool ready;
    bool menuOpen;
    bool nearAnvil;
    bool prevNearAnvil;
    float interactCooldown;
    float sparkTimer;
    string forgeNotice = "";
    float forgeNoticeTimer;

    // Реплики Билли
    string billySpeech = "";
    float billySpeechTimer;
    int lastApproachIdx = -1;
    int lastOpenIdx = -1;
    int lastNoGoldIdx = -1;

    readonly string[] billyApproachLines =
    {
        "Ого, усатый герой пожаловал! Подходи к наковальне — сделаем из твоего копья легенду.",
        "Не стой в дверях, жар выпускаешь! Молот Билли уже заждался работы.",
        "Сталь поёт, бицепс в тонусе — тащи золото, выкуем тебе судьбу!"
    };

    readonly string[] billyOpenLines =
    {
        "Выбирай, что качаем! У мастера Билли брака не бывает — только чистая сталь и пафос.",
        "Золото на стол — магию в металл! Какую грань отточим сегодня?",
        "Настоящая ковка требует огня, пота и звонкой монеты. Жми, не стесняйся!"
    };

    readonly string[] billyNoGoldLines =
    {
        "Мало звона в карманах, дружище. Иди вытряси пару Апостолов и возвращайся!",
        "Мастер Билли в кредит не куёт — принеси золото, тогда и постучим!",
        "На пустой кошелёк сталь не закалится. Пофарми ещё немного, боец."
    };

    // Состояние мини-катсцены ковки (Skyrim-style)
    bool forgingCutscene;
    Coroutine forgeCutsceneRoutine;
    float forgeLetterbox;
    float forgeFlash;
    float billyStrikeAnim;
    float forgeCamOrtho = 5.5f;
    Vector3 forgeCamPos;
    float forgeSkipHold;

    // Skyrim-баннер повышения навыка (держится ~2.5 с и плавно исчезает)
    bool skyrimBannerActive;
    float skyrimBannerTimer;
    float skyrimBannerDuration = 2.65f;
    int skyrimSkillLevel;
    float skyrimPrevProgress;
    float skyrimTargetProgress;
    string skyrimBranchTitle = "";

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
        new BranchDef { iconFile = "icon_temper",   name = "Закалка тела",   perLevelDesc = "+2 макс. ХП и +10% к силе лечения за ур." },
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
    public int BonusMaxHP => levels[1] * 2;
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

        float forgeSoul = Instance != null ? Instance.SoulGainMult : 1f;
        float shopSoul = BogdanShop.Instance != null ? BogdanShop.Instance.SoulGainMult : 1f;
        BogdanHollowCombat.SoulGainMult = forgeSoul * shopSoul;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (FindFirstObjectByType<BogdanForge>() == null)
            new GameObject("BOGDAN - Billy Forge").AddComponent<BogdanForge>();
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

            if (game != null && expansion != null && apocalypse != null && save != null && game.Player != null && Camera.main != null)
                break;

            yield return null;
        }

        player = game.Player;
        cam = Camera.main;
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
        if (t == null) return null;
        float ppu = Mathf.Max(8f, t.height / worldHeight);
        return Sprite.Create(t, new Rect(0, 0, t.width, t.height), pivot, ppu, 0, SpriteMeshType.FullRect);
    }

    void LoadForgeAssets()
    {
        spFurnace = LoadSp("forge_furnace", 3.6f, new Vector2(0.5f, 0.02f)) ?? pixel;
        spAnvil = LoadSp("forge_anvil", 1.38f, new Vector2(0.5f, 0.02f)) ?? pixel;
        spRack = LoadSp("forge_rack", 2.45f, new Vector2(0.5f, 0.02f)) ?? pixel;
        spBarrel = LoadSp("forge_barrel", 1.32f, new Vector2(0.5f, 0.02f)) ?? pixel;

        // Мастер Билли (2048x2048, ноги на y=0.04, рост выровнен с новым Богданом ~2.65 юнита)
        spBilly = LoadSp("billy_blacksmith", 3.25f, new Vector2(0.5f, 0.04f));

        for (int i = 0; i < branches.Length; i++)
            branchIcons[i] = LoadTex(branches[i].iconFile);

        forgeMusicClip = Resources.Load<AudioClip>("Forge/forge_music");
    }

    void CreateAudio()
    {
        fx = gameObject.AddComponent<AudioSource>();
        fx.playOnAwake = false;
        fx.spatialBlend = 0f;
        fx.volume = 0.85f;

        forgeMusicSource = gameObject.AddComponent<AudioSource>();
        forgeMusicSource.playOnAwake = false;
        forgeMusicSource.spatialBlend = 0f;
        forgeMusicSource.loop = true;
        forgeMusicSource.volume = 0f;
        if (forgeMusicClip != null)
            forgeMusicSource.clip = forgeMusicClip;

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

        // Эпичный аккорд повышения навыка в стиле Skyrim
        float cDur = 0.95f;
        int cLen = Mathf.CeilToInt(rate * cDur);
        float[] cData = new float[cLen];
        for (int i = 0; i < cLen; i++)
        {
            float t = (float)i / rate;
            float env = Mathf.Clamp01(t / 0.04f) * Mathf.Exp(-2.4f * t);
            float low = Mathf.Sin(t * 146.83f * 6.28318f) * 0.35f;  // D3
            float mid = Mathf.Sin(t * 220.00f * 6.28318f) * 0.32f;  // A3
            float hi1 = Mathf.Sin(t * 293.66f * 6.28318f) * 0.28f;  // D4
            float hi2 = Mathf.Sin(t * 440.00f * 6.28318f) * 0.20f;  // A4
            cData[i] = (low + mid + hi1 + hi2) * env * 0.75f;
        }
        skyrimChimeClip = AudioClip.Create("ForgeSkillUp", cLen, 1, rate, false);
        skyrimChimeClip.SetData(cData, 0);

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
        forgeRoot = new GameObject("Billy Blacksmith Forge").transform;

        // Стойка с копьями и инструментами слева от кузни
        SpawnProp("Forge Weapon Rack", spRack, new Vector3(RackX, SwampY, 0f), 12);

        // Мастер Билли со своей наковальней (если billy_blacksmith.png не найден — fallback на forge_anvil)
        if (spBilly != null)
        {
            billyTransform = SpawnProp("Billy Blacksmith", spBilly, new Vector3(AnvilX, SwampY, 0f), 16);
        }
        else
        {
            billyTransform = SpawnProp("Forge Anvil Fallback", spAnvil, new Vector3(AnvilX, SwampY, 0f), 15);
        }

        // Каменный горн с огнём и тёплым свечением справа от Билли
        furnaceTransform = SpawnProp("Forge Furnace", spFurnace, new Vector3(FurnaceX, SwampY, 0f), 13);

        GameObject glow = new GameObject("Forge Warm Glow");
        glow.transform.SetParent(forgeRoot, false);
        glow.transform.position = new Vector3(FurnaceX, SwampY + 1.1f, 0f);
        glow.transform.localScale = new Vector3(5.6f, 4.4f, 1f);
        furnaceGlowSR = glow.AddComponent<SpriteRenderer>();
        furnaceGlowSR.sprite = spGlow;
        furnaceGlowSR.color = new Color(1f, 0.62f, 0.22f, 0.52f);
        furnaceGlowSR.sortingOrder = 11;

        // Бочка с водой для закалки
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
        StopForgeCutsceneImmediate();
        StopForgeMusicImmediate();
    }

    void StopForgeCutsceneImmediate()
    {
        if (forgeCutsceneRoutine != null)
        {
            StopCoroutine(forgeCutsceneRoutine);
            forgeCutsceneRoutine = null;
        }
        forgingCutscene = false;
        forgeLetterbox = 0f;
        billyStrikeAnim = 0f;
        if (cam != null)
            cam.orthographicSize = 5.5f;
    }

    void StopForgeMusicImmediate()
    {
        BogdanAtmosphere.ExternalMusicDucking = false;
        if (forgeMusicSource != null && forgeMusicSource.isPlaying)
        {
            forgeMusicSource.volume = 0f;
            forgeMusicSource.Stop();
        }
    }

    string PickLine(string[] pool, ref int lastIdx)
    {
        if (pool == null || pool.Length == 0) return "";
        if (pool.Length == 1) { lastIdx = 0; return pool[0]; }
        int idx = Random.Range(0, pool.Length);
        if (idx == lastIdx)
            idx = (idx + Random.Range(1, pool.Length)) % pool.Length;
        lastIdx = idx;
        return pool[idx];
    }

    void BillySay(string text, float dur = 4.2f)
    {
        billySpeech = text;
        billySpeechTimer = dur;
    }

    // ---------------------------------------------------------
    // ПОКУПКА УЛУЧШЕНИЯ + МИНИ-КАТСЦЕНА КОВКИ В СТИЛЕ SKYRIM
    // ---------------------------------------------------------

    void TryUpgrade(int idx)
    {
        if (idx < 0 || idx >= levels.Length || expansion == null || forgingCutscene)
            return;

        if (levels[idx] >= MaxLevel)
        {
            BillySay("Эта ветка уже сияет ярче солнца! Даже мастеру Билли добавить нечего.", 3.2f);
            ShowNotice("МАКСИМАЛЬНЫЙ УРОВЕНЬ", 1.5f);
            return;
        }

        int cost = prices[levels[idx]];
        if (expansion.Coins < cost)
        {
            if (fx != null && denyClip != null) fx.PlayOneShot(denyClip, 0.7f);
            BillySay(PickLine(billyNoGoldLines, ref lastNoGoldIdx), 3.6f);
            ShowNotice("НЕ ХВАТАЕТ ЗОЛОТА", 1.6f);
            return;
        }

        int prevTotal = TotalUpgradeLevels;
        expansion.Coins -= cost;
        levels[idx]++;
        RecomputeSharedModifiers();

        // Закалка тела: сразу долечивает +2 ХП (и поднимает к новому макс. ХП)
        if (idx == 1)
        {
            int maxHP = hollow != null ? hollow.GetMaxPlayerHP() : (BogdanBossScaling.BasePlayerMaxHP + BogdanHollowCombat.BonusMaxHP);
            expansion.HP = Mathf.Min(maxHP, expansion.HP + 2);
        }

        SaveForgeState();

        // Запускаем мини-катсцену ковки (~2.2 с, 3 удара молота + баннер Skyrim)
        menuOpen = false;
        if (forgeCutsceneRoutine != null) StopCoroutine(forgeCutsceneRoutine);
        forgeCutsceneRoutine = StartCoroutine(PlayForgingCutscene(idx, prevTotal, TotalUpgradeLevels));
    }

    IEnumerator PlayForgingCutscene(int branchIdx, int prevTotal, int newTotal)
    {
        forgingCutscene = true;
        forgeLetterbox = 0f;
        forgeSkipHold = 0f;
        if (cam == null) cam = Camera.main;
        if (cam != null)
        {
            forgeCamPos = cam.transform.position;
            forgeCamOrtho = cam.orthographicSize;
        }

        Vector3 sparkPoint = new Vector3(AnvilX - 0.58f, SwampY + 0.94f, 0f);
        float elapsed = 0f;
        int strikesDone = 0;
        float[] strikeTimes = { 0.25f, 0.60f, 0.95f };
        bool bannerShown = false;
        bool skipped = false;

        while (elapsed < 2.15f)
        {
            float dt = Time.unscaledDeltaTime;
            elapsed += dt;
            forgeLetterbox = Mathf.MoveTowards(forgeLetterbox, 1f, dt * 4.5f);

            // Пропуск мини-катсцены ковки строго удержанием [E] (0.8 с), без Space/Esc!
            bool eHeld = false;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null)
                eHeld = Keyboard.current.eKey.isPressed;
#else
            eHeld = Input.GetKey(KeyCode.E);
#endif
            if (eHeld && elapsed > 0.20f)
            {
                forgeSkipHold += dt;
                if (forgeSkipHold >= 0.80f)
                {
                    skipped = true;
                    break;
                }
            }
            else
            {
                forgeSkipHold = Mathf.MoveTowards(forgeSkipHold, 0f, dt * 3f);
            }

            // 3 ритмичных удара молота с интервалом 0.35 с
            while (strikesDone < strikeTimes.Length && elapsed >= strikeTimes[strikesDone])
            {
                strikesDone++;
                PerformHammerStrike(sparkPoint, strikesDone);
            }

            // Сразу после 3-го удара выезжает эпичный баннер в стиле Skyrim
            if (!bannerShown && strikesDone >= 3 && elapsed >= 1.12f)
            {
                bannerShown = true;
                TriggerSkyrimSkillBanner(branchIdx, prevTotal, newTotal);
            }

            yield return null;
        }

        if (skipped && !bannerShown)
        {
            if (strikesDone < 3)
                PerformHammerStrike(sparkPoint, 3);
            TriggerSkyrimSkillBanner(branchIdx, prevTotal, newTotal);
        }

        // Плавно убираем полосы и возвращаем камеру
        float exitT = 0f;
        while (exitT < 0.25f && !skipped)
        {
            float dt = Time.unscaledDeltaTime;
            exitT += dt;
            forgeLetterbox = Mathf.MoveTowards(forgeLetterbox, 0f, dt * 5f);
            yield return null;
        }

        forgeLetterbox = 0f;
        forgingCutscene = false;
        forgeCutsceneRoutine = null;
        billyStrikeAnim = 0f;
        if (cam != null)
            cam.orthographicSize = 5.5f;

        BillySay("Вот это звон! Держи обновлённую сталь, боец.", 3.5f);
    }

    void PerformHammerStrike(Vector3 sparkPoint, int strikeNumber)
    {
        billyStrikeAnim = 0.24f;
        forgeFlash = strikeNumber == 3 ? 0.55f : 0.36f;

        if (fx != null && anvilHitClip != null)
        {
            fx.pitch = 0.94f + strikeNumber * 0.08f;
            fx.PlayOneShot(anvilHitClip, 0.95f);
        }

        if (hollow != null)
            hollow.PublicStartShake(strikeNumber == 3 ? 0.20f : 0.13f, 0.15f);

        SpawnForgeSparks(sparkPoint, strikeNumber == 3 ? 30 : 20);
    }

    void TriggerSkyrimSkillBanner(int branchIdx, int prevTotal, int newTotal)
    {
        skyrimBannerActive = true;
        skyrimBannerTimer = 0f;
        skyrimSkillLevel = Mathf.Clamp(newTotal, 1, MaxTotalSkill);
        skyrimPrevProgress = Mathf.Clamp01((float)prevTotal / MaxTotalSkill);
        skyrimTargetProgress = Mathf.Clamp01((float)newTotal / MaxTotalSkill);
        skyrimBranchTitle = branches[branchIdx].name.ToUpper() + " — УР. " + levels[branchIdx] + "/" + MaxLevel;

        if (fx != null && skyrimChimeClip != null)
        {
            fx.pitch = 1f;
            fx.PlayOneShot(skyrimChimeClip, 0.85f);
        }
    }

    void ShowNotice(string text, float duration)
    {
        forgeNotice = text;
        forgeNoticeTimer = duration;
    }

    // ---------------------------------------------------------
    // ЦИКЛ ОБНОВЛЕНИЯ, МУЗЫКА КОВКИ, ОГОНЬ ГОРНА И ИСКРЫ
    // ---------------------------------------------------------

    void UpdateForgeMusic(float udt, bool shouldPlay)
    {
        bool musicPrefOn = PlayerPrefs.GetInt("BogdanMusic", 1) == 1;
        bool wantMusic = shouldPlay && musicPrefOn && forgeMusicClip != null;

        BogdanAtmosphere.ExternalMusicDucking = wantMusic;

        if (forgeMusicSource == null)
            return;

        if (wantMusic)
        {
            if (forgeMusicSource.clip != forgeMusicClip)
                forgeMusicSource.clip = forgeMusicClip;
            if (!forgeMusicSource.isPlaying)
                forgeMusicSource.Play();
            forgeMusicSource.volume = Mathf.MoveTowards(forgeMusicSource.volume, 0.62f, udt * 1.8f);
        }
        else if (forgeMusicSource.isPlaying)
        {
            forgeMusicSource.volume = Mathf.MoveTowards(forgeMusicSource.volume, 0f, udt * 2.2f);
            if (forgeMusicSource.volume <= 0.01f)
                forgeMusicSource.Stop();
        }
    }

    void Update()
    {
        if (!ready || player == null || game == null)
            return;

        float udt = Time.unscaledDeltaTime;
        if (forgeNoticeTimer > 0f) forgeNoticeTimer -= udt;
        if (billySpeechTimer > 0f) billySpeechTimer -= udt;
        if (forgeFlash > 0f) forgeFlash = Mathf.MoveTowards(forgeFlash, 0f, udt * 2.1f);
        if (billyStrikeAnim > 0f) billyStrikeAnim = Mathf.Max(0f, billyStrikeAnim - udt);

        if (skyrimBannerActive)
        {
            skyrimBannerTimer += udt;
            if (skyrimBannerTimer >= skyrimBannerDuration)
                skyrimBannerActive = false;
        }

        int state = apocalypse != null ? apocalypse.State : 2;
        bool inSwamp = BogdanStoryAndZones.Instance != null && BogdanStoryAndZones.Instance.CustomZone == 20;

        if (!inSwamp || state != 2 || (save != null && save.Inside) || BogdanStoryAndZones.IsInDialogue || BogdanCutscenes.IsPlaying || BogdanAbyssBosses.IsCodePanelOpen)
        {
            if (menuOpen || forgingCutscene)
            {
                menuOpen = false;
                StopForgeCutsceneImmediate();
            }
            nearAnvil = false;
            prevNearAnvil = false;
            UpdateForgeMusic(udt, false);
            return;
        }

        UpdateForgeMusic(udt, menuOpen || forgingCutscene);

        if (Time.timeScale <= 0f)
            return;

        float dt = Time.deltaTime;
        if (interactCooldown > 0f) interactCooldown -= dt;

        // Анимация огня, тёплого света и idle-дыхания Билли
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
        if (billyTransform != null)
        {
            if (billyStrikeAnim > 0f)
            {
                float k = Mathf.Sin((billyStrikeAnim / 0.24f) * Mathf.PI);
                billyTransform.localScale = new Vector3(1f + k * 0.08f, 1f - k * 0.08f, 1f);
                billyTransform.localRotation = Quaternion.Euler(0f, 0f, k * 6f);
            }
            else
            {
                float breath = Mathf.Sin(Time.time * 2.7f) * 0.018f;
                billyTransform.localScale = new Vector3(1f - breath * 0.35f, 1f + breath, 1f);
                billyTransform.localRotation = Quaternion.identity;
            }
        }

        // Редкие вылетающие искры из горна
        sparkTimer -= dt;
        if (sparkTimer <= 0f)
        {
            sparkTimer = Random.Range(0.45f, 0.95f);
            SpawnForgeSparks(new Vector3(FurnaceX + Random.Range(-0.55f, 0.55f), SwampY + 1.15f, 0f), Random.Range(1, 3));
        }

        if (forgingCutscene)
        {
            game.VelocityX = 0f;
            game.AttackTimer = 0f;
            game.AttackCooldown = 0.25f;
            return;
        }

        nearAnvil = Mathf.Abs(player.position.x - AnvilX) < 1.95f && Mathf.Abs(player.position.y - SwampY) < 2.2f;
        if (nearAnvil && !prevNearAnvil && !menuOpen)
            BillySay(PickLine(billyApproachLines, ref lastApproachIdx), 4.2f);
        prevNearAnvil = nearAnvil;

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
            BillySay(PickLine(billyOpenLines, ref lastOpenIdx), 4.5f);
        }
    }

    void LateUpdate()
    {
        if (!ready || !forgingCutscene)
            return;

        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        float udt = Time.unscaledDeltaTime;
        Vector3 targetPos = new Vector3(AnvilX - 0.15f, SwampY + 1.65f, -10f);
        float targetOrtho = forgeLetterbox > 0.2f ? 4.30f : 5.5f;

        forgeCamPos = Vector3.Lerp(forgeCamPos, targetPos, 1f - Mathf.Exp(-7f * udt));
        forgeCamOrtho = Mathf.Lerp(forgeCamOrtho, targetOrtho, 1f - Mathf.Exp(-7f * udt));

        cam.transform.position = new Vector3(forgeCamPos.x, forgeCamPos.y, -10f);
        cam.orthographicSize = forgeCamOrtho;
    }

    void SpawnForgeSparks(Vector3 origin, int count)
    {
        for (int i = 0; i < count; i++)
        {
            GameObject sp = new GameObject("Forge Spark");
            sp.transform.position = origin;
            float sz = Random.Range(0.06f, 0.13f);
            sp.transform.localScale = new Vector3(sz, sz, 1f);
            SpriteRenderer sr = sp.AddComponent<SpriteRenderer>();
            sr.sprite = pixel;
            sr.color = i % 3 == 0
                ? new Color(1f, 0.96f, 0.65f, 1f)
                : (i % 2 == 0 ? new Color(1f, 0.78f, 0.24f, 1f) : new Color(1f, 0.42f, 0.12f, 1f));
            sr.sortingOrder = 78;

            Vector3 vel = new Vector3(Random.Range(-3.4f, 3.4f), Random.Range(2.2f, 6.2f), 0f);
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
            float dt = Time.unscaledDeltaTime;
            t += dt;
            float k = Mathf.Clamp01(t / life);
            vel.y -= 6.5f * dt;
            go.transform.position += vel * dt;
            go.transform.localScale = Vector3.one * (sz * (1f - k * 0.5f));
            if (sr != null)
                sr.color = new Color(baseCol.r, baseCol.g, baseCol.b, 1f - k);
            yield return null;
        }
        if (go != null) Destroy(go);
    }

    // ---------------------------------------------------------
    // UI КУЗНИЦЫ БИЛЛИ И БАННЕРА В СТИЛЕ SKYRIM (BogdanUITheme)
    // ---------------------------------------------------------

    void DrawSkyrimSkillBanner()
    {
        if (!skyrimBannerActive) return;

        float t = skyrimBannerTimer;
        float alpha = 1f;
        if (t < 0.28f) alpha = Mathf.Clamp01(t / 0.28f);
        else if (t > skyrimBannerDuration - 0.55f) alpha = Mathf.Clamp01((skyrimBannerDuration - t) / 0.55f);

        float slideY = Mathf.Lerp(-28f, 0f, Mathf.Clamp01(t / 0.30f));
        float w = Mathf.Min(700f, Screen.width - 40f);
        float h = 112f;
        float x = (Screen.width - w) * 0.5f;
        float y = Screen.height * 0.12f + slideY;

        Color prev = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, alpha);

        // Тёмная кинематографическая подложка с золотыми линиями сверху и снизу
        BogdanUITheme.FillRect(new Rect(x, y, w, h), new Color(0.04f, 0.04f, 0.07f, 0.86f * alpha));
        BogdanUITheme.FillRect(new Rect(x, y, w, 2.5f), new Color(0.95f, 0.80f, 0.42f, 0.95f * alpha));
        BogdanUITheme.FillRect(new Rect(x, y + h - 2.5f, w, 2.5f), new Color(0.95f, 0.80f, 0.42f, 0.95f * alpha));

        BogdanUITheme.DrawOutlinedText(
            new Rect(x + 14f, y + 10f, w - 28f, 34f),
            "НАВЫК \"КУЗНЕЧНОЕ ДЕЛО\" ПОВЫШАЕТСЯ ДО " + skyrimSkillLevel,
            18,
            new Color(1f, 0.92f, 0.66f, alpha),
            TextAnchor.MiddleCenter,
            true,
            false
        );

        // Плавно заполняющаяся полоска прогресса навыка
        float fillT = Mathf.Clamp01((t - 0.12f) / 0.85f);
        float smooth = fillT * fillT * (3f - 2f * fillT);
        float barRatio = Mathf.Lerp(skyrimPrevProgress, skyrimTargetProgress, smooth);
        float barW = w * 0.66f;
        float barX = x + (w - barW) * 0.5f;
        float barY = y + 52f;

        BogdanUITheme.FillRect(new Rect(barX - 2f, barY - 2f, barW + 4f, 16f), new Color(0.95f, 0.82f, 0.48f, 0.85f * alpha));
        BogdanUITheme.FillRect(new Rect(barX, barY, barW, 12f), new Color(0.09f, 0.08f, 0.12f, 0.96f * alpha));
        float fw = barW * Mathf.Clamp01(barRatio);
        if (fw > 1f)
        {
            BogdanUITheme.FillRect(new Rect(barX, barY, fw, 12f), new Color(0.96f, 0.72f, 0.24f, alpha));
            BogdanUITheme.FillRect(new Rect(barX, barY, fw, 4f), new Color(1f, 0.96f, 0.82f, alpha));
        }

        BogdanUITheme.DrawOutlinedText(
            new Rect(x + 14f, y + 74f, w - 28f, 26f),
            skyrimBranchTitle + "   (" + skyrimSkillLevel + " / " + MaxTotalSkill + ")",
            12,
            new Color(0.90f, 0.88f, 0.82f, alpha),
            TextAnchor.MiddleCenter,
            false,
            false
        );

        GUI.color = prev;
    }

    void OnGUI()
    {
        if (!ready) return;

        int state = apocalypse != null ? apocalypse.State : 2;
        bool inSwamp = BogdanStoryAndZones.Instance != null && BogdanStoryAndZones.Instance.CustomZone == 20;
        if (!inSwamp || state != 2 || (save != null && save.Inside) || BogdanStoryAndZones.IsInDialogue || BogdanCutscenes.IsPlaying || BogdanAbyssBosses.IsCodePanelOpen)
            return;

        int oldDepth = GUI.depth;
        GUI.depth = -260;

        // Вспышка от удара молота
        if (forgeFlash > 0.005f)
        {
            BogdanUITheme.FillRect(
                new Rect(0f, 0f, Screen.width, Screen.height),
                new Color(1f, 0.76f, 0.34f, forgeFlash * 0.42f)
            );
        }

        // Тонкие киношные полосы во время мини-катсцены ковки
        if (forgeLetterbox > 0.01f)
        {
            float barH = Screen.height * 0.085f * forgeLetterbox;
            BogdanUITheme.FillRect(new Rect(0f, 0f, Screen.width, barH), Color.black);
            BogdanUITheme.FillRect(new Rect(0f, Screen.height - barH, Screen.width, barH), Color.black);

            float sw = 280f;
            float sh = forgeSkipHold > 0.02f ? 38f : 30f;
            Rect skipR = new Rect(Screen.width - sw - 16f, 12f, sw, sh);
            BogdanUITheme.DrawBadge(skipR);
            BogdanUITheme.DrawOutlinedText(new Rect(skipR.x, skipR.y + 2f, skipR.width, 24f), "УДЕРЖ. [E] ПРОПУСТИТЬ", 10, new Color(0.95f, 0.86f, 0.64f), TextAnchor.MiddleCenter, true, false);
            if (forgeSkipHold > 0.02f)
                BogdanUITheme.DrawMiniBar(skipR.x + 12f, skipR.yMax - 9f, skipR.width - 24f, 5f, Mathf.Clamp01(forgeSkipHold / 0.80f), new Color(1f, 0.82f, 0.34f, 1f));
        }

        DrawSkyrimSkillBanner();

        if (forgingCutscene)
        {
            GUI.depth = oldDepth;
            return;
        }

        if (forgeNoticeTimer > 0f && !string.IsNullOrEmpty(forgeNotice))
            BogdanUITheme.DrawNoticeBanner(forgeNotice, 0.11f, new Color(1f, 0.78f, 0.38f));

        if (!menuOpen)
        {
            if (nearAnvil)
                BogdanUITheme.DrawPromptBanner("[E] КУЗНИЦА БИЛЛИ", 118f);

            if ((nearAnvil || billySpeechTimer > 0f) && !string.IsNullOrEmpty(billySpeech))
            {
                float bw = Mathf.Min(640f, Screen.width - 40f);
                float bh = 86f;
                float bx = (Screen.width - bw) * 0.5f;
                float by = Screen.height - (nearAnvil ? 216f : 122f);
                BogdanUITheme.DrawPanel(new Rect(bx, by, bw, bh));
                BogdanUITheme.DrawOutlinedText(new Rect(bx + 16f, by + 8f, bw - 32f, 22f), "МАСТЕР БИЛЛИ", 13, new Color(1f, 0.80f, 0.42f), TextAnchor.UpperLeft, true, false);
                BogdanUITheme.DrawOutlinedText(new Rect(bx + 16f, by + 32f, bw - 32f, 46f), billySpeech, 12, new Color(0.94f, 0.91f, 0.86f), TextAnchor.UpperLeft, false, true);
            }

            GUI.depth = oldDepth;
            return;
        }

        // Окно ковки Билли
        float w = Mathf.Min(730f, Screen.width - 36f);
        float h = Mathf.Min(525f, Screen.height - 32f);
        float x = (Screen.width - w) * 0.5f;
        float y = (Screen.height - h) * 0.5f;

        BogdanUITheme.DrawPanel(new Rect(x, y, w, h));

        BogdanUITheme.DrawOutlinedText(
            new Rect(x, y + 12f, w, 34f),
            "КУЗНИЦА БИЛЛИ",
            22,
            new Color(1f, 0.80f, 0.42f),
            TextAnchor.MiddleCenter,
            true,
            false
        );

        int coins = expansion != null ? expansion.Coins : 0;
        BogdanUITheme.DrawOutlinedText(
            new Rect(x, y + 44f, w, 22f),
            "ЗОЛОТО: " + coins + "   •   КУЗНЕЧНОЕ ДЕЛО: " + TotalUpgradeLevels + "/" + MaxTotalSkill + "   •   [1-4]",
            12,
            new Color(0.95f, 0.86f, 0.62f),
            TextAnchor.MiddleCenter,
            true,
            false
        );

        if (!string.IsNullOrEmpty(billySpeech))
        {
            BogdanUITheme.DrawOutlinedText(
                new Rect(x + 22f, y + 66f, w - 44f, 34f),
                "«" + billySpeech + "»",
                11,
                new Color(0.88f, 0.86f, 0.80f),
                TextAnchor.MiddleCenter,
                false,
                true
            );
        }

        float rowTop = y + 104f;
        float rowH = 84f;

        for (int i = 0; i < branches.Length; i++)
        {
            float ry = rowTop + i * (rowH + 6f);
            Rect rowR = new Rect(x + 18f, ry, w - 36f, rowH);
            BogdanUITheme.DrawBadge(rowR);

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

            for (int p = 0; p < MaxLevel; p++)
            {
                Color pipCol = p < lv
                    ? new Color(1f, 0.72f, 0.24f, 1f)
                    : new Color(0.18f, 0.16f, 0.24f, 0.95f);
                BogdanUITheme.FillRect(new Rect(tx + p * 26f, ry + 58f, 21f, 10f), new Color(0.05f, 0.04f, 0.08f, 1f));
                BogdanUITheme.FillRect(new Rect(tx + p * 26f + 1.5f, ry + 59.5f, 18f, 7f), pipCol);
            }

            Rect btnR = new Rect(rowR.xMax - 144f, ry + 18f, 132f, 46f);
            if (maxed)
            {
                BogdanUITheme.DrawBadge(btnR);
                BogdanUITheme.DrawOutlinedText(btnR, "МАКС.", 13, new Color(0.62f, 0.96f, 0.72f), TextAnchor.MiddleCenter, true, false);
            }
            else
            {
                string lbl = "УЛУЧШИТЬ\n" + cost + " ЗОЛ.";
                if (BogdanUITheme.DrawButton(btnR, lbl, 12))
                    TryUpgrade(i);
            }
        }

        if (BogdanUITheme.DrawButton(new Rect(x + (w - 180f) * 0.5f, y + h - 46f, 180f, 34f), "ЗАКРЫТЬ [E]", 13))
        {
            menuOpen = false;
            interactCooldown = 0.3f;
        }

        GUI.depth = oldDepth;
    }

    void OnDestroy()
    {
        StopForgeMusicImmediate();
    }
}
