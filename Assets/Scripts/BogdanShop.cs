using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Анимация пиксельного портала: пульсация свечения, вращающаяся руническая аура и всплывающие частицы.
/// </summary>
public class BogdanPortalAnim : MonoBehaviour
{
    public SpriteRenderer portalSR;
    public SpriteRenderer glowSR;
    public Transform runeRing;
    public Color tint = new Color(0.35f, 0.90f, 1f, 1f);
    public Sprite pixelSprite;

    float phase;
    float particleTimer;

    void Start()
    {
        phase = Random.Range(0f, 6.28f);
    }

    void Update()
    {
        if (Time.timeScale <= 0f) return;

        float dt = Time.deltaTime;
        phase += dt;

        float pulse = 0.86f + 0.14f * Mathf.Sin(phase * 3.4f);

        if (portalSR != null)
            portalSR.color = Color.Lerp(Color.white, tint, 0.25f);

        if (glowSR != null)
        {
            glowSR.color = new Color(tint.r, tint.g, tint.b, 0.34f * pulse);
            float gs = 1.0f + 0.08f * Mathf.Sin(phase * 2.7f);
            glowSR.transform.localScale = new Vector3(gs * 3.1f, gs * 3.8f, 1f);
        }

        if (runeRing != null)
            runeRing.Rotate(0f, 0f, dt * 38f);

        particleTimer -= dt;
        if (particleTimer <= 0f && pixelSprite != null)
        {
            particleTimer = Random.Range(0.18f, 0.36f);
            SpawnMote();
        }
    }

    void SpawnMote()
    {
        GameObject m = new GameObject("Portal Mote");
        m.transform.position = transform.position + new Vector3(Random.Range(-0.7f, 0.7f), Random.Range(0.2f, 2.2f), 0f);
        float s = Random.Range(0.06f, 0.11f);
        m.transform.localScale = new Vector3(s, s, 1f);

        SpriteRenderer sr = m.AddComponent<SpriteRenderer>();
        sr.sprite = pixelSprite;
        sr.color = new Color(Mathf.Min(1f, tint.r + 0.35f), Mathf.Min(1f, tint.g + 0.35f), Mathf.Min(1f, tint.b + 0.35f), 0.9f);
        sr.sortingOrder = 12;

        StartCoroutine(AnimateMote(m, sr, s));
    }

    IEnumerator AnimateMote(GameObject go, SpriteRenderer sr, float size)
    {
        float life = Random.Range(0.65f, 1.15f);
        float t = 0f;
        float speedY = Random.Range(0.9f, 1.8f);
        float driftX = Random.Range(-0.35f, 0.35f);
        Color baseCol = sr != null ? sr.color : Color.white;

        while (t < life && go != null)
        {
            float dt = Time.deltaTime;
            t += dt;
            float k = Mathf.Clamp01(t / life);
            go.transform.position += new Vector3(driftX * dt, speedY * dt, 0f);
            go.transform.localScale = Vector3.one * (size * (1f - k * 0.5f));
            if (sr != null)
                sr.color = new Color(baseCol.r, baseCol.g, baseCol.b, baseCol.a * (1f - k));
            yield return null;
        }

        if (go != null) Destroy(go);
    }
}

/// <summary>
/// Локация «Лавка между мирами» после каждого босса + пул из 10 рандомных товаров и фабрика пиксельных порталов.
/// </summary>
[DefaultExecutionOrder(1440)]
public class BogdanShop : MonoBehaviour
{
    public static BogdanShop Instance { get; private set; }

    public const float ShopY = 580f;
    public const int RerollCost = 25;
    const string ShopSaveKey = "OSTRIE_SHOP_V1";

    OstrieGenerator game;
    BogdanExpansion expansion;
    BogdanAdventure adventure;
    BogdanApocalypse apocalypse;
    BogdanSaveRoom save;
    BogdanHollowCombat hollow;

    Transform player;
    Camera cam;

    Sprite pixel;
    static Sprite cachedPortalSprite;
    static Sprite cachedRadialGlow;
    static Sprite cachedRuneRing;
    static Sprite cachedPixel;

    Sprite spShopBg;
    Sprite spShopFloor;
    Sprite spCounter;
    Sprite spPedestal;
    Sprite spRerollTotem;
    Sprite spMerchant;

    readonly Texture2D[] itemIconsTex = new Texture2D[10];
    readonly Sprite[] itemIconsSprite = new Sprite[10];

    AudioSource fx;
    AudioClip buyClip;
    AudioClip denyClip;
    AudioClip shieldClip;
    AudioClip healClip;

    bool ready;
    bool prevKnightDead;

    // Описание 10 товаров
    class ShopItemDef
    {
        public int id;
        public string iconFile;
        public string name;
        public string desc;
        public int price;
    }

    readonly ShopItemDef[] catalog =
    {
        new ShopItemDef { id = 0, iconFile = "item_01_whetstone", name = "Точильный камень деда", price = 40, desc = "+15% к урону копьём (стакается)" },
        new ShopItemDef { id = 1, iconFile = "item_02_turnip",    name = "Копчёная репа",         price = 35, desc = "+20 к макс. ХП и сразу лечит 30 ХП" },
        new ShopItemDef { id = 2, iconFile = "item_03_boots",     name = "Сапоги-скороходы",      price = 45, desc = "+12% к скорости бега и плавания" },
        new ShopItemDef { id = 3, iconFile = "item_04_crow",      name = "Тень ворона",           price = 55, desc = "-25% КД рывка и +0.08 с неуязвимости" },
        new ShopItemDef { id = 4, iconFile = "item_05_shaft",     name = "Длинное древко",        price = 60, desc = "+20% к дальности всех ударов копьём" },
        new ShopItemDef { id = 5, iconFile = "item_06_fang",      name = "Клык Мегалодона",       price = 70, desc = "Удар копьём лечит 2 ХП (КД 1.5 с)" },
        new ShopItemDef { id = 6, iconFile = "item_07_gills",     name = "Жабры водяного",        price = 50, desc = "Без штрафа скорости в воде, +25% гребок" },
        new ShopItemDef { id = 7, iconFile = "item_08_flask",     name = "Фляга Богдана",         price = 45, desc = "+30% скорость фокуса и +15 ХП к хилу" },
        new ShopItemDef { id = 8, iconFile = "item_09_amulet",    name = "Амулет скряги",         price = 50, desc = "+35% золота с врагов и боссов" },
        new ShopItemDef { id = 9, iconFile = "item_10_ward",      name = "Оберег стойкости",      price = 80, desc = "Щит на 1 удар (восст. после босса)" }
    };

    // Купленные стаки в текущем забеге
    readonly int[] owned = new int[10];
    bool wardShieldReady;
    float fangCooldown;
    float spearDamageAccum;
    float shieldFlashTimer;

    // Состояние прилавка (3 слота)
    readonly int[] stockIds = new int[3] { -1, -1, -1 };
    readonly bool[] stockSold = new bool[3];
    bool needFreshStock = true;

    // Временные объекты внутри лавки (чисто удаляются при выходе / LoadGame)
    Transform shopInteriorRoot;
    readonly Transform[] itemFloatTransforms = new Transform[3];
    readonly SpriteRenderer[] itemFloatRenderers = new SpriteRenderer[3];
    readonly float[] pedestalX = { 0.0f, 3.8f, 7.6f };
    const float MerchantX = -4.2f;
    const float RerollX = 11.4f;

    // Взаимодействие внутри лавки
    int nearPedestal = -1;
    bool nearReroll;
    bool nearMerchant;
    bool prevNearMerchant;
    float interactCooldown;
    string shopNotice = "";
    float shopNoticeTimer;

    // Реплики NPC «Барыга Ромчик»
    const string MerchantDisplayName = "БАРЫГА РОМЧИК";
    string activeMerchantSpeech = "";
    float merchantSpeechTimer;
    int lastGreetingIdx = -1;
    int lastNoGoldIdx = -1;
    int lastPurchaseIdx = -1;
    int lastRerollIdx = -1;

    readonly string[] greetingLines =
    {
        "Тормози. Чё мимо прешь, как неродной? Заходи, тут чисто — свежий стаф завезли, на площади одна шляпа за оверпрайс.",
        "Тормози, живой еще. Подходи ближе, не ссы. Есть нормальный стаф, а для своих найдется кое-чё в свертке...",
        "Залетай. Видишь сверток под прилавком? Бля буду, тема убойная. Чё внутри — не спрашивай, меньше знаешь, крепче спишь.",
        "Стой, не дергайся. Выбирай быстрее, пока портал не схлопнулся. Товар рабочий, без хуйни."
    };

    readonly string[] noGoldLines =
    {
        "А ты забавный... С пустыми карманами пришел за нормальным стафом?",
        "Нищеброд... Иди еще боссов пофарми, потом подходи.",
        "А ты забавный, конечно. В долг не даю, свертки на халяву не раздаю.",
        "Нищеброд... За такие гроши иди на площади воздух покупай."
    };

    readonly string[] purchaseLines =
    {
        "Вот это по-нашему. Держи, только при страже не свети.",
        "Забирай. Вещь проверенная, главное не проеби на первом же боссе.",
        "Красава. На, докину мелкий сверток в изоленте — потом разберешься, чё с ним делать.",
        "Сделка есть сделка. Зайдешь еще, если не сдохнешь."
    };

    readonly string[] rerollLines =
    {
        "Ладно, щас из закромов другое достану. Держи свежий завоз.",
        "Не зашло? Ну на, перетряхнул мешок, смотри чё выпало."
    };

    readonly string[] moscowSpots =
    {
        "под лавкой",
        "за гаражами",
        "у бетонного забора",
        "в кустах за будкой",
        "под плитой у забора",
        "за трансформаторной"
    };

    readonly string[] coordDropTemplates =
    {
        "Кстати, один клиент слился — забери, пока не ушло: {0}, {1}, {2}.",
        "Если чё, там еще сверток лежит: {0}, {1} ({2}). Не тупи.",
        "На всякий — точка на сегодня: {0}, {1}, {2}. Только никому."
    };

    [System.Serializable]
    class ShopSaveData
    {
        public int[] owned = new int[10];
        public bool wardShieldReady;
    }

    // --- ПУБЛИЧНЫЕ МОДИФИКАТОРЫ ДЛЯ ОСТАЛЬНЫХ СИСТЕМ ---
    public Sprite ShopBackgroundSprite => spShopBg;
    public Sprite ShopFloorSprite => spShopFloor;
    public bool WardShieldReady => wardShieldReady;
    public int BonusMaxHP => 20 * owned[1];
    public float DashCooldownMult => Mathf.Pow(0.75f, owned[3]);
    public int TotalCombatStacks => owned[0] + owned[1] + owned[2] + owned[3] + owned[4] + owned[5] + owned[6] + owned[7] + owned[9];
    public float MoveSpeedMult => 1f + 0.12f * owned[2];
    public float DashBonusIFrames => 0.08f * owned[3];
    public float SpearReachMult => 1f + 0.20f * owned[4];
    public bool HasWaterGills => owned[6] > 0;
    public float SwimImpulseMult => 1f + 0.25f * owned[6];
    public int FocusHealAmount => 1 + 15 * owned[7];
    public float GoldGainMult => 1f + 0.35f * owned[8];

    public Texture2D GetItemIcon(int id)
    {
        return (id >= 0 && id < itemIconsTex.Length) ? itemIconsTex[id] : null;
    }

    public int ComputeSpearDamage(int baseDamage)
    {
        float forgeMult = BogdanForge.Instance != null ? BogdanForge.Instance.SpearDamageMult : 1f;
        float shopMult = 1f + 0.15f * owned[0];
        float totalMult = forgeMult * shopMult;

        if (totalMult <= 1.0001f)
            return baseDamage;

        float scaled = baseDamage * totalMult;
        spearDamageAccum += scaled;
        int finalDmg = Mathf.Max(baseDamage, Mathf.FloorToInt(spearDamageAccum + 0.0001f));
        spearDamageAccum = Mathf.Max(0f, spearDamageAccum - finalDmg);
        return finalDmg;
    }

    public int ScaleGold(int baseCoins)
    {
        if (baseCoins <= 0 || owned[8] <= 0)
            return baseCoins;
        return Mathf.Max(baseCoins + 1, Mathf.RoundToInt(baseCoins * GoldGainMult));
    }

    public void OnSpearHitEnemyOrBoss()
    {
        if (owned[5] <= 0 || fangCooldown > 0f)
            return;

        fangCooldown = 1.5f;
        int heal = 2 * owned[5];
        HealPlayer(heal);
        if (fx != null && healClip != null)
            fx.PlayOneShot(healClip, 0.38f);
    }

    public bool TryAbsorbHit(Vector3 pos)
    {
        if (!wardShieldReady)
            return false;

        wardShieldReady = false;
        shieldFlashTimer = 0.45f;

        if (fx != null && shieldClip != null)
            fx.PlayOneShot(shieldClip, 0.85f);

        StartCoroutine(SpawnShieldBurst(pos + Vector3.up * 1.0f));
        SaveShopState();
        return true;
    }

    public void OnBossDefeated(int portalRoom, float portalX, float portalY, string bossName = "")
    {
        // Восстанавливаем щит «Оберега стойкости» после победы над боссом
        if (owned[9] > 0 && !wardShieldReady)
        {
            wardShieldReady = true;
            SaveShopState();
        }

        // Следующий заход в лавку даст свежий набор из 3 рандомных товаров
        needFreshStock = true;

        if (BogdanStoryAndZones.Instance != null)
            BogdanStoryAndZones.Instance.SpawnShopPortal(portalRoom, portalX, portalY);

        if (apocalypse != null && apocalypse.State == 2)
            apocalypse.PublicNotice("ОТКРЫТ ПОРТАЛ В ЛАВКУ МЕЖДУ МИРАМИ!");
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (FindFirstObjectByType<BogdanShop>() == null)
            new GameObject("BOGDAN - Shop Between Worlds").AddComponent<BogdanShop>();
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
            adventure = BogdanAdventure.Instance != null ? BogdanAdventure.Instance : FindFirstObjectByType<BogdanAdventure>();
            apocalypse = BogdanApocalypse.Instance != null ? BogdanApocalypse.Instance : FindFirstObjectByType<BogdanApocalypse>();
            save = BogdanSaveRoom.Instance != null ? BogdanSaveRoom.Instance : FindFirstObjectByType<BogdanSaveRoom>();
            hollow = BogdanHollowCombat.Instance != null ? BogdanHollowCombat.Instance : FindFirstObjectByType<BogdanHollowCombat>();

            if (game != null && expansion != null && adventure != null &&
                apocalypse != null && save != null && game.Player != null && Camera.main != null)
                break;

            yield return null;
        }

        player = game.Player;
        cam = Camera.main;
        prevKnightDead = game.KnightDead;

        EnsureSharedPortalResources();
        LoadShopAssets();
        CreateAudio();

        ready = true;
    }

    // ---------------------------------------------------------
    // ОБЩАЯ ФАБРИКА ПИКСЕЛЬНЫХ ПОРТАЛОВ (ДЛЯ ВСЕХ ЛОКАЦИЙ И ЛАВКИ)
    // ---------------------------------------------------------

    static void EnsureSharedPortalResources()
    {
        if (cachedPixel == null)
        {
            Texture2D pt = new Texture2D(1, 1);
            pt.SetPixel(0, 0, Color.white);
            pt.filterMode = FilterMode.Point;
            pt.Apply();
            cachedPixel = Sprite.Create(pt, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
        }

        if (cachedPortalSprite == null)
        {
            Texture2D tex = Resources.Load<Texture2D>("Shop/portal");
            if (tex == null)
            {
                Sprite sp = Resources.Load<Sprite>("Shop/portal");
                if (sp != null) tex = sp.texture;
            }
            if (tex == null)
            {
                tex = Resources.Load<Texture2D>("DeadCellsArt/gate_portal");
                if (tex == null)
                {
                    Sprite sp = Resources.Load<Sprite>("DeadCellsArt/gate_portal");
                    if (sp != null) tex = sp.texture;
                }
            }
            if (tex != null)
            {
                tex.filterMode = FilterMode.Point;
                float ppu = Mathf.Max(16f, tex.height / 3.4f);
                cachedPortalSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.04f), ppu, 0, SpriteMeshType.FullRect);
            }
        }

        if (cachedRadialGlow == null)
        {
            const int s = 32;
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
                    g.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            }
            g.Apply();
            cachedRadialGlow = Sprite.Create(g, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
        }

        if (cachedRuneRing == null)
        {
            const int s = 32;
            Texture2D r = new Texture2D(s, s, TextureFormat.RGBA32, false);
            r.filterMode = FilterMode.Point;
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = (x - s * 0.5f) / (s * 0.5f);
                    float dy = (y - s * 0.5f) / (s * 0.5f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    bool onRing = d >= 0.72f && d <= 0.88f && Mathf.Sin(ang * 8f) > 0.1f;
                    r.SetPixel(x, y, onRing ? new Color(1f, 1f, 1f, 0.78f) : Color.clear);
                }
            }
            r.Apply();
            cachedRuneRing = Sprite.Create(r, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
        }
    }

    public static GameObject CreatePortalVisual(string name, Vector3 groundPos, Color tint, Transform parent = null)
    {
        EnsureSharedPortalResources();

        GameObject root = new GameObject(name);
        if (parent != null)
            root.transform.SetParent(parent, false);
        root.transform.position = groundPos;

        // Мягкое радиальное свечение позади портала
        GameObject glow = new GameObject("PortalGlow");
        glow.transform.SetParent(root.transform, false);
        glow.transform.localPosition = new Vector3(0f, 1.65f, 0f);
        glow.transform.localScale = new Vector3(3.1f, 3.8f, 1f);
        SpriteRenderer gsr = glow.AddComponent<SpriteRenderer>();
        gsr.sprite = cachedRadialGlow;
        gsr.color = new Color(tint.r, tint.g, tint.b, 0.34f);
        gsr.sortingOrder = 6;

        // Вращающееся руническое кольцо
        GameObject ring = new GameObject("PortalRuneRing");
        ring.transform.SetParent(root.transform, false);
        ring.transform.localPosition = new Vector3(0f, 1.68f, 0f);
        ring.transform.localScale = new Vector3(2.25f, 2.25f, 1f);
        SpriteRenderer rsr = ring.AddComponent<SpriteRenderer>();
        rsr.sprite = cachedRuneRing;
        rsr.color = new Color(Mathf.Min(1f, tint.r + 0.3f), Mathf.Min(1f, tint.g + 0.3f), Mathf.Min(1f, tint.b + 0.3f), 0.45f);
        rsr.sortingOrder = 7;

        // Пиксельный спрайт каменных врат с вихрем
        GameObject art = new GameObject("PortalArt");
        art.transform.SetParent(root.transform, false);
        art.transform.localPosition = Vector3.zero;
        SpriteRenderer psr = art.AddComponent<SpriteRenderer>();
        psr.sprite = cachedPortalSprite != null ? cachedPortalSprite : cachedRadialGlow;
        psr.color = Color.Lerp(Color.white, tint, 0.25f);
        psr.sortingOrder = 8;

        BogdanPortalAnim anim = root.AddComponent<BogdanPortalAnim>();
        anim.portalSR = psr;
        anim.glowSR = gsr;
        anim.runeRing = ring.transform;
        anim.tint = tint;
        anim.pixelSprite = cachedPixel;

        return root;
    }

    // ---------------------------------------------------------
    // ЗАГРУЗКА ПИКСЕЛЬНЫХ АССЕТОВ ЛАВКИ (FilterMode.Point)
    // ---------------------------------------------------------

    Texture2D LoadShopTex(string name)
    {
        Texture2D tex = Resources.Load<Texture2D>("Shop/" + name);
        if (tex == null)
        {
            Sprite sp = Resources.Load<Sprite>("Shop/" + name);
            if (sp != null) tex = sp.texture;
        }
        if (tex != null)
        {
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
        }
        return tex;
    }

    Sprite LoadShopSprite(string name, float targetWorldHeight, Vector2 pivot)
    {
        Texture2D tex = LoadShopTex(name);
        if (tex == null) return cachedPixel;
        float ppu = Mathf.Max(8f, tex.height / targetWorldHeight);
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), pivot, ppu, 0, SpriteMeshType.FullRect);
    }

    void LoadShopAssets()
    {
        pixel = cachedPixel;
        spShopBg = LoadShopSprite("shop_bg", 12.2f, new Vector2(0.5f, 0.5f));
        spShopFloor = LoadShopSprite("shop_floor", 1.15f, new Vector2(0.5f, 1.0f));
        spCounter = LoadShopSprite("shop_counter", 1.45f, new Vector2(0.5f, 0.0f));
        spPedestal = LoadShopSprite("pedestal", 1.45f, new Vector2(0.5f, 0.0f));
        spRerollTotem = LoadShopSprite("reroll_totem", 1.85f, new Vector2(0.5f, 0.0f));

        // Новый NPC «Барыга Ромчик» (Shop/merchant_roman.png) с безопасным fallback на Shop/merchant
        Texture2D romchikTex = LoadShopTex("merchant_roman");
        if (romchikTex != null)
        {
            float ppu = Mathf.Max(8f, romchikTex.height / 2.85f);
            spMerchant = Sprite.Create(romchikTex, new Rect(0, 0, romchikTex.width, romchikTex.height), new Vector2(0.5f, 0.04f), ppu, 0, SpriteMeshType.FullRect);
        }
        else
        {
            spMerchant = LoadShopSprite("merchant", 2.75f, new Vector2(0.5f, 0.02f));
        }

        for (int i = 0; i < catalog.Length; i++)
        {
            Texture2D t = LoadShopTex(catalog[i].iconFile);
            itemIconsTex[i] = t;
            if (t != null)
            {
                float ppu = Mathf.Max(8f, t.height / 0.92f);
                itemIconsSprite[i] = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
            }
            else
            {
                itemIconsSprite[i] = pixel;
            }
        }
    }

    void CreateAudio()
    {
        fx = gameObject.AddComponent<AudioSource>();
        fx.playOnAwake = false;
        fx.spatialBlend = 0f;
        fx.volume = 0.78f;

        buyClip = MakeTone(new[] { 587f, 880f, 1174f }, 0.24f, 0.55f);
        denyClip = MakeTone(new[] { 190f, 150f }, 0.18f, 0.5f);
        shieldClip = MakeTone(new[] { 440f, 660f, 990f }, 0.28f, 0.65f);
        healClip = MakeTone(new[] { 523f, 784f }, 0.16f, 0.45f);
    }

    AudioClip MakeTone(float[] freqs, float dur, float vol)
    {
        int rate = 44100;
        int len = Mathf.CeilToInt(rate * dur);
        float[] data = new float[len];
        for (int i = 0; i < len; i++)
        {
            float t = (float)i / rate;
            float prog = Mathf.Clamp01(t / dur);
            int idx = Mathf.Min(freqs.Length - 1, Mathf.FloorToInt(prog * freqs.Length));
            float env = Mathf.Sin(Mathf.PI * prog) * Mathf.Exp(-3.5f * t);
            data[i] = Mathf.Sin(t * freqs[idx] * 6.28318f) * vol * env;
        }
        AudioClip c = AudioClip.Create("ShopSFX", len, 1, rate, false);
        c.SetData(data, 0);
        return c;
    }

    // ---------------------------------------------------------
    // СОХРАНЕНИЕ И СБРОС КУПЛЕННЫХ АПГРЕЙДОВ (НЕ ЛОМАЯ OSTRIE_SAVE_V1)
    // ---------------------------------------------------------

    public void SaveShopState()
    {
        ShopSaveData data = new ShopSaveData
        {
            owned = (int[])owned.Clone(),
            wardShieldReady = wardShieldReady
        };
        PlayerPrefs.SetString(ShopSaveKey, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
    }

    public void LoadShopState()
    {
        ResetRunUpgrades(false);

        if (!PlayerPrefs.HasKey(ShopSaveKey))
            return;

        try
        {
            ShopSaveData data = JsonUtility.FromJson<ShopSaveData>(PlayerPrefs.GetString(ShopSaveKey));
            if (data != null && data.owned != null)
            {
                int n = Mathf.Min(owned.Length, data.owned.Length);
                for (int i = 0; i < n; i++)
                    owned[i] = Mathf.Max(0, data.owned[i]);
                wardShieldReady = data.wardShieldReady && owned[9] > 0;
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[BogdanShop] Damaged shop save: " + ex.Message);
        }

        ApplyPassiveModifiers();
    }

    public void ResetRunUpgrades(bool clearSavedPref = false)
    {
        for (int i = 0; i < owned.Length; i++)
            owned[i] = 0;
        wardShieldReady = false;
        fangCooldown = 0f;
        spearDamageAccum = 0f;
        needFreshStock = true;
        ApplyPassiveModifiers();

        if (clearSavedPref && PlayerPrefs.HasKey(ShopSaveKey))
        {
            PlayerPrefs.DeleteKey(ShopSaveKey);
            PlayerPrefs.Save();
        }
    }

    void ApplyPassiveModifiers()
    {
        BogdanForge.RecomputeSharedModifiers();
        BogdanHollowCombat.SlashRangeMult = 1f + 0.20f * owned[4];
        BogdanHollowCombat.FocusSpeedMult = 1f + 0.30f * owned[7];
    }

    void HealPlayer(int amount)
    {
        if (amount <= 0) return;
        float healMult = BogdanForge.Instance != null ? BogdanForge.Instance.HealPowerMult : 1f;
        int finalAmt = Mathf.Max(amount, Mathf.RoundToInt(amount * healMult));
        int maxHP = hollow != null ? hollow.GetMaxPlayerHP() : (5 + BogdanHollowCombat.BonusMaxHP);
        if (apocalypse != null && apocalypse.State == 3)
            apocalypse.PlayerHP = Mathf.Min(maxHP, apocalypse.PlayerHP + finalAmt);
        else if (expansion != null)
            expansion.HP = Mathf.Min(maxHP, expansion.HP + finalAmt);
    }

    // ---------------------------------------------------------
    // ВХОД / ВЫХОД ИЗ ЛАВКИ, РЕПЛИКИ РОМЧИКА И РОЛЛ 3 ТОВАРОВ
    // ---------------------------------------------------------

    string PickRandomLine(string[] pool, ref int lastIdx)
    {
        if (pool == null || pool.Length == 0) return "";
        if (pool.Length == 1) { lastIdx = 0; return pool[0]; }
        int idx = Random.Range(0, pool.Length);
        if (idx == lastIdx)
            idx = (idx + Random.Range(1, pool.Length)) % pool.Length;
        lastIdx = idx;
        return pool[idx];
    }

    string GenerateMoscowDropLine()
    {
        float latVal = Random.Range(55.55f, 55.90f);
        float lonVal = Random.Range(37.35f, 37.85f);
        string lat = latVal.ToString("F6", CultureInfo.InvariantCulture);
        string lon = lonVal.ToString("F6", CultureInfo.InvariantCulture);
        string spot = moscowSpots[Random.Range(0, moscowSpots.Length)];
        string tpl = coordDropTemplates[Random.Range(0, coordDropTemplates.Length)];
        return string.Format(CultureInfo.InvariantCulture, tpl, lat, lon, spot);
    }

    void SpeakMerchant(string[] pool, ref int lastIdx, bool allowCoordDrop, float duration = 5.5f)
    {
        string line = PickRandomLine(pool, ref lastIdx);
        if (allowCoordDrop && Random.value < 0.25f)
        {
            string drop = GenerateMoscowDropLine();
            // В половине случаев отдельный вброс, в половине — хвост к реплике
            line = Random.value < 0.5f ? drop : (line + "\n" + drop);
        }

        activeMerchantSpeech = line;
        merchantSpeechTimer = duration;
    }

    public void OnEnterShop()
    {
        if (needFreshStock || stockIds[0] < 0)
        {
            RollStock();
            needFreshStock = false;
        }
        prevNearMerchant = true;
        RebuildShopInterior();
        ShowShopNotice("ЛАВКА МЕЖДУ МИРАМИ", 2.0f);
        SpeakMerchant(greetingLines, ref lastGreetingIdx, true, 6.0f);
    }

    public void OnExitShop()
    {
        nearPedestal = -1;
        nearReroll = false;
        nearMerchant = false;
        prevNearMerchant = false;
        merchantSpeechTimer = 0f;
        activeMerchantSpeech = "";
        DestroyShopInterior();
    }

    void RollStock()
    {
        List<int> pool = new List<int>(catalog.Length);
        for (int i = 0; i < catalog.Length; i++)
            pool.Add(i);

        for (int s = 0; s < 3; s++)
        {
            int pick = Random.Range(0, pool.Count);
            stockIds[s] = pool[pick];
            stockSold[s] = false;
            pool.RemoveAt(pick);
        }
    }

    void DestroyShopInterior()
    {
        if (shopInteriorRoot != null)
            Destroy(shopInteriorRoot.gameObject);
        shopInteriorRoot = null;
        for (int i = 0; i < 3; i++)
        {
            itemFloatTransforms[i] = null;
            itemFloatRenderers[i] = null;
        }
    }

    void RebuildShopInterior()
    {
        DestroyShopInterior();
        shopInteriorRoot = new GameObject("Shop Interior Objects").transform;

        // Торговец и прилавок слева
        GameObject merc = new GameObject("Shop Merchant");
        merc.transform.SetParent(shopInteriorRoot, false);
        merc.transform.position = new Vector3(MerchantX, ShopY + 0.1f, 0f);
        SpriteRenderer msr = merc.AddComponent<SpriteRenderer>();
        msr.sprite = spMerchant;
        msr.sortingOrder = 10;

        GameObject cnt = new GameObject("Shop Counter");
        cnt.transform.SetParent(shopInteriorRoot, false);
        cnt.transform.position = new Vector3(MerchantX, ShopY, 0f);
        SpriteRenderer csr = cnt.AddComponent<SpriteRenderer>();
        csr.sprite = spCounter;
        csr.sortingOrder = 14;

        // 3 пьедестала с парящими товарами
        for (int i = 0; i < 3; i++)
        {
            float px = pedestalX[i];

            GameObject ped = new GameObject("Shop Pedestal " + i);
            ped.transform.SetParent(shopInteriorRoot, false);
            ped.transform.position = new Vector3(px, ShopY, 0f);
            SpriteRenderer psr = ped.AddComponent<SpriteRenderer>();
            psr.sprite = spPedestal;
            psr.sortingOrder = 12;

            if (!stockSold[i] && stockIds[i] >= 0 && stockIds[i] < catalog.Length)
            {
                GameObject glow = new GameObject("Item Glow " + i);
                glow.transform.SetParent(ped.transform, false);
                glow.transform.localPosition = new Vector3(0f, 2.05f, 0f);
                glow.transform.localScale = new Vector3(1.65f, 1.65f, 1f);
                SpriteRenderer gsr = glow.AddComponent<SpriteRenderer>();
                gsr.sprite = cachedRadialGlow;
                gsr.color = new Color(1f, 0.82f, 0.36f, 0.35f);
                gsr.sortingOrder = 15;

                GameObject itemGo = new GameObject("Shop Item " + i);
                itemGo.transform.SetParent(shopInteriorRoot, false);
                itemGo.transform.position = new Vector3(px, ShopY + 2.05f, 0f);
                SpriteRenderer isr = itemGo.AddComponent<SpriteRenderer>();
                isr.sprite = itemIconsSprite[stockIds[i]];
                isr.sortingOrder = 16;

                itemFloatTransforms[i] = itemGo.transform;
                itemFloatRenderers[i] = isr;
            }
        }

        // Столбик реролла справа
        GameObject rr = new GameObject("Shop Reroll Totem");
        rr.transform.SetParent(shopInteriorRoot, false);
        rr.transform.position = new Vector3(RerollX, ShopY, 0f);
        SpriteRenderer rsr = rr.AddComponent<SpriteRenderer>();
        rsr.sprite = spRerollTotem;
        rsr.sortingOrder = 12;
    }

    void TryBuySlot(int slot)
    {
        if (slot < 0 || slot >= 3 || stockSold[slot]) return;
        int id = stockIds[slot];
        if (id < 0 || id >= catalog.Length || expansion == null) return;

        ShopItemDef def = catalog[id];
        if (expansion.Coins < def.price)
        {
            if (fx != null && denyClip != null) fx.PlayOneShot(denyClip, 0.7f);
            ShowShopNotice("НЕ ХВАТАЕТ ЗОЛОТА", 1.8f);
            SpeakMerchant(noGoldLines, ref lastNoGoldIdx, false, 4.5f);
            return;
        }

        expansion.Coins -= def.price;
        owned[id]++;
        stockSold[slot] = true;

        ApplyPassiveModifiers();

        // Немедленные эффекты при покупке
        if (id == 1) // Копчёная репа: +20 макс ХП и сразу лечит 30 ХП
        {
            HealPlayer(30);
        }
        else if (id == 9) // Оберег стойкости: сразу активирует щит
        {
            wardShieldReady = true;
        }

        SaveShopState();

        if (fx != null && buyClip != null)
            fx.PlayOneShot(buyClip, 0.85f);

        if (itemFloatTransforms[slot] != null)
        {
            StartCoroutine(SpawnPurchaseBurst(itemFloatTransforms[slot].position));
            Destroy(itemFloatTransforms[slot].gameObject);
            itemFloatTransforms[slot] = null;
            itemFloatRenderers[slot] = null;
        }

        ShowShopNotice("КУПЛЕНО: " + def.name.ToUpper(), 2.2f);
        SpeakMerchant(purchaseLines, ref lastPurchaseIdx, true, 5.8f);
    }

    void TryReroll()
    {
        if (expansion == null) return;

        if (expansion.Coins < RerollCost)
        {
            if (fx != null && denyClip != null) fx.PlayOneShot(denyClip, 0.7f);
            ShowShopNotice("НЕ ХВАТАЕТ ЗОЛОТА", 1.8f);
            SpeakMerchant(noGoldLines, ref lastNoGoldIdx, false, 4.5f);
            return;
        }

        expansion.Coins -= RerollCost;
        RollStock();
        RebuildShopInterior();

        if (fx != null && buyClip != null)
            fx.PlayOneShot(buyClip, 0.75f);

        StartCoroutine(SpawnPurchaseBurst(new Vector3(RerollX, ShopY + 1.6f, 0f)));
        ShowShopNotice("ТОВАРЫ ОБНОВЛЕНЫ!", 1.8f);
        SpeakMerchant(rerollLines, ref lastRerollIdx, false, 4.8f);
    }

    void ShowShopNotice(string text, float duration)
    {
        shopNotice = text;
        shopNoticeTimer = duration;
    }

    // ---------------------------------------------------------
    // ЦИКЛ ОБНОВЛЕНИЯ И ЭФФЕКТЫ
    // ---------------------------------------------------------

    void Update()
    {
        if (!ready || player == null || game == null)
            return;

        float udt = Time.unscaledDeltaTime;
        if (shopNoticeTimer > 0f) shopNoticeTimer -= udt;
        if (merchantSpeechTimer > 0f) merchantSpeechTimer -= udt;
        if (shieldFlashTimer > 0f) shieldFlashTimer = Mathf.MoveTowards(shieldFlashTimer, 0f, udt * 1.4f);

        int state = apocalypse != null ? apocalypse.State : 2;
        if (state == 6 || Time.timeScale <= 0f)
            return;

        float dt = Time.deltaTime;
        if (fangCooldown > 0f) fangCooldown -= dt;
        if (interactCooldown > 0f) interactCooldown -= dt;

        // Отслеживаем победу над Сиром Вельветом — сразу открываем портал в Лавку на его месте
        bool knightDeadNow = game.KnightDead;
        if (knightDeadNow && !prevKnightDead)
            OnBossDefeated(0, 34f, 0f, "СИР ВЕЛЬВЕТ");
        prevKnightDead = knightDeadNow;

        if (!BogdanStoryAndZones.IsInShop || state != 2 || (save != null && save.Inside))
            return;

        // Плавное парение иконок товаров над пьедесталами
        for (int i = 0; i < 3; i++)
        {
            if (itemFloatTransforms[i] != null)
            {
                float bob = Mathf.Sin(Time.time * 3.1f + i * 1.4f) * 0.14f;
                itemFloatTransforms[i].position = new Vector3(pedestalX[i], ShopY + 2.05f + bob, 0f);
            }
        }

        // Определяем ближайший объект взаимодействия в лавке
        float px = player.position.x;
        nearPedestal = -1;
        float bestDist = 1.45f;
        for (int i = 0; i < 3; i++)
        {
            float d = Mathf.Abs(px - pedestalX[i]);
            if (d < bestDist)
            {
                bestDist = d;
                nearPedestal = i;
            }
        }

        nearReroll = nearPedestal < 0 && Mathf.Abs(px - RerollX) < 1.55f;
        nearMerchant = nearPedestal < 0 && !nearReroll && Mathf.Abs(px - MerchantX) < 2.2f;

        // При подходе к Барыге Ромчику подбираем свежую реплику (с 25% шансом на московские координаты)
        if (nearMerchant && !prevNearMerchant)
            SpeakMerchant(greetingLines, ref lastGreetingIdx, true, 6.0f);
        prevNearMerchant = nearMerchant;

        bool interact = false;
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
            interact = Keyboard.current.eKey.wasPressedThisFrame;
#else
        interact = Input.GetKeyDown(KeyCode.E);
#endif

        if (interact && interactCooldown <= 0f)
        {
            if (nearPedestal >= 0)
            {
                interactCooldown = 0.25f;
                TryBuySlot(nearPedestal);
            }
            else if (nearReroll)
            {
                interactCooldown = 0.35f;
                TryReroll();
            }
            else if (nearMerchant)
            {
                interactCooldown = 0.35f;
                SpeakMerchant(greetingLines, ref lastGreetingIdx, true, 6.0f);
            }
        }
    }

    IEnumerator SpawnPurchaseBurst(Vector3 origin)
    {
        for (int i = 0; i < 12; i++)
        {
            GameObject p = new GameObject("Shop Spark");
            p.transform.position = origin;
            float s = Random.Range(0.08f, 0.14f);
            p.transform.localScale = Vector3.one * s;
            SpriteRenderer sr = p.AddComponent<SpriteRenderer>();
            sr.sprite = pixel;
            sr.color = i % 2 == 0 ? new Color(1f, 0.88f, 0.42f, 1f) : new Color(0.65f, 0.96f, 1f, 1f);
            sr.sortingOrder = 80;

            float a = Random.Range(0f, Mathf.PI * 2f);
            float spd = Random.Range(2.5f, 6.2f);
            StartCoroutine(AnimateSpark(p, sr, new Vector3(Mathf.Cos(a) * spd, Mathf.Sin(a) * spd + 1.5f, 0f)));
        }
        yield break;
    }

    IEnumerator SpawnShieldBurst(Vector3 center)
    {
        GameObject ring = new GameObject("Ward Shield Burst");
        ring.transform.position = center;
        SpriteRenderer sr = ring.AddComponent<SpriteRenderer>();
        sr.sprite = cachedRuneRing != null ? cachedRuneRing : cachedRadialGlow;
        sr.color = new Color(0.75f, 0.96f, 1f, 0.95f);
        sr.sortingOrder = 92;

        float t = 0f;
        const float dur = 0.36f;
        while (t < dur && ring != null)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / dur);
            ring.transform.localScale = Vector3.one * Mathf.Lerp(1.2f, 3.6f, k);
            ring.transform.Rotate(0f, 0f, 240f * Time.unscaledDeltaTime);
            sr.color = new Color(0.85f, 0.95f, 1f, 1f - k);
            yield return null;
        }
        if (ring != null) Destroy(ring);
    }

    IEnumerator AnimateSpark(GameObject go, SpriteRenderer sr, Vector3 vel)
    {
        float life = Random.Range(0.28f, 0.52f);
        float t = 0f;
        Color baseCol = sr != null ? sr.color : Color.yellow;
        while (t < life && go != null)
        {
            float dt = Time.deltaTime;
            t += dt;
            float k = Mathf.Clamp01(t / life);
            vel.y -= 11f * dt;
            go.transform.position += vel * dt;
            if (sr != null)
                sr.color = new Color(baseCol.r, baseCol.g, baseCol.b, 1f - k);
            yield return null;
        }
        if (go != null) Destroy(go);
    }

    // ---------------------------------------------------------
    // UI КАРТОЧКИ ТОВАРОВ, ТОРГОВЦА И ВСПЫШКИ ЩИТА (BogdanUITheme)
    // ---------------------------------------------------------

    void OnGUI()
    {
        if (!ready) return;

        int oldDepth = GUI.depth;
        GUI.depth = -245;

        // Вспышка срабатывания «Оберега стойкости» в любой локации
        if (shieldFlashTimer > 0f)
        {
            BogdanUITheme.FillRect(
                new Rect(0f, 0f, Screen.width, Screen.height),
                new Color(0.55f, 0.90f, 1f, shieldFlashTimer * 0.38f)
            );
            BogdanUITheme.DrawNoticeBanner("ОБЕРЕГ СТОЙКОСТИ ПОГЛОТИЛ УДАР!", 0.24f, new Color(0.74f, 0.96f, 1f));
        }

        if (!BogdanStoryAndZones.IsInShop)
        {
            GUI.depth = oldDepth;
            return;
        }

        if ((apocalypse != null && apocalypse.State != 2) || (save != null && save.Inside))
        {
            GUI.depth = oldDepth;
            return;
        }

        if (shopNoticeTimer > 0f && !string.IsNullOrEmpty(shopNotice))
            BogdanUITheme.DrawNoticeBanner(shopNotice, 0.14f, new Color(1f, 0.88f, 0.52f));

        // Карточка товара при подходе к пьедесталу
        if (nearPedestal >= 0 && nearPedestal < 3)
        {
            int id = stockIds[nearPedestal];
            float cw = Mathf.Min(540f, Screen.width - 40f);
            float ch = 132f;
            float cx = (Screen.width - cw) * 0.5f;
            float cy = Screen.height - ch - 46f;

            BogdanUITheme.DrawPanel(new Rect(cx, cy, cw, ch));

            if (stockSold[nearPedestal] || id < 0 || id >= catalog.Length)
            {
                BogdanUITheme.DrawOutlinedText(
                    new Rect(cx, cy, cw, ch),
                    "ПРОДАНО",
                    22,
                    new Color(0.65f, 0.62f, 0.68f),
                    TextAnchor.MiddleCenter,
                    true,
                    false
                );
            }
            else
            {
                ShopItemDef def = catalog[id];

                // Иконка товара в рамке слева
                float iSize = 72f;
                float ix = cx + 18f;
                float iy = cy + (ch - iSize) * 0.5f;
                BogdanUITheme.DrawBadge(new Rect(ix - 4f, iy - 4f, iSize + 8f, iSize + 8f));
                if (itemIconsTex[id] != null)
                {
                    Color prev = GUI.color;
                    GUI.color = Color.white;
                    GUI.DrawTexture(new Rect(ix, iy, iSize, iSize), itemIconsTex[id], ScaleMode.ScaleToFit);
                    GUI.color = prev;
                }

                float tx = ix + iSize + 18f;
                float tw = cw - iSize - 54f;

                BogdanUITheme.DrawOutlinedText(
                    new Rect(tx, cy + 12f, tw, 26f),
                    def.name + (owned[id] > 0 ? "  (x" + owned[id] + ")" : ""),
                    15,
                    new Color(1f, 0.88f, 0.54f),
                    TextAnchor.UpperLeft,
                    true,
                    false
                );

                BogdanUITheme.DrawOutlinedText(
                    new Rect(tx, cy + 42f, tw, 44f),
                    def.desc,
                    12,
                    new Color(0.92f, 0.90f, 0.86f),
                    TextAnchor.UpperLeft,
                    false,
                    true
                );

                bool canAfford = expansion != null && expansion.Coins >= def.price;
                BogdanUITheme.DrawOutlinedText(
                    new Rect(tx, cy + ch - 36f, tw * 0.45f, 24f),
                    "ЦЕНА: " + def.price + " ЗОЛ.",
                    13,
                    canAfford ? new Color(0.98f, 0.84f, 0.36f) : new Color(0.95f, 0.38f, 0.38f),
                    TextAnchor.MiddleLeft,
                    true,
                    false
                );

                BogdanUITheme.DrawOutlinedText(
                    new Rect(tx + tw * 0.45f, cy + ch - 36f, tw * 0.55f, 24f),
                    canAfford ? "[E] КУПИТЬ" : "НЕ ХВАТАЕТ ЗОЛОТА",
                    13,
                    canAfford ? new Color(0.62f, 0.96f, 0.72f) : new Color(0.82f, 0.45f, 0.45f),
                    TextAnchor.MiddleRight,
                    true,
                    false
                );
            }
        }
        else if (nearReroll)
        {
            bool canAfford = expansion != null && expansion.Coins >= RerollCost;
            BogdanUITheme.DrawPromptBanner(
                canAfford
                    ? "[E] ОБНОВИТЬ ТОВАРЫ (" + RerollCost + " ЗОЛОТА)"
                    : "ОБНОВИТЬ ТОВАРЫ — НУЖНО " + RerollCost + " ЗОЛОТА",
                118f
            );
        }

        // Окно реплики «Барыга Ромчик» — показывается при подходе или при покупке/реролле/нехватке золота,
        // автоматически сдвигаясь выше карточки товара или подсказки, чтобы текст и координаты не обрезались и не перекрывались
        bool showSpeech = (nearMerchant || merchantSpeechTimer > 0f) && !string.IsNullOrEmpty(activeMerchantSpeech);
        if (showSpeech)
        {
            float bw = Mathf.Min(700f, Screen.width - 40f);
            bool hasMultiLine = activeMerchantSpeech.Contains("\n") || activeMerchantSpeech.Length > 105;
            float bh = hasMultiLine ? 132f : 108f;
            float bx = (Screen.width - bw) * 0.5f;
            float by = nearPedestal >= 0
                ? Screen.height - 132f - 46f - bh - 12f
                : (nearReroll ? Screen.height - 124f - bh - 12f : Screen.height - bh - 44f);
            by = Mathf.Max(148f, by);

            BogdanUITheme.DrawPanel(new Rect(bx, by, bw, bh));

            BogdanUITheme.DrawOutlinedText(
                new Rect(bx + 18f, by + 10f, bw - 180f, 24f),
                MerchantDisplayName,
                14,
                new Color(1f, 0.85f, 0.48f),
                TextAnchor.UpperLeft,
                true,
                false
            );

            if (nearMerchant)
            {
                BogdanUITheme.DrawOutlinedText(
                    new Rect(bx + bw - 170f, by + 11f, 152f, 22f),
                    "[E] ЕЩЁ ФРАЗА",
                    10,
                    new Color(0.75f, 0.72f, 0.64f),
                    TextAnchor.UpperRight,
                    false,
                    false
                );
            }

            BogdanUITheme.DrawOutlinedText(
                new Rect(bx + 18f, by + 36f, bw - 36f, bh - 46f),
                activeMerchantSpeech,
                12,
                new Color(0.93f, 0.91f, 0.86f),
                TextAnchor.UpperLeft,
                false,
                true
            );
        }

        GUI.depth = oldDepth;
    }

    void OnDestroy()
    {
        DestroyShopInterior();
    }
}
