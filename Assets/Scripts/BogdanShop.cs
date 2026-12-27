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
    public static bool IsRomanDuelActive => Instance != null && Instance.romanDuelActive;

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
    Transform body;
    Transform spear;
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
    Sprite spRomanBattle;
    Sprite spCoinProjectile;

    readonly Texture2D[] itemIconsTex = new Texture2D[16];
    readonly Sprite[] itemIconsSprite = new Sprite[16];

    AudioSource fx;
    AudioClip buyClip;
    AudioClip denyClip;
    AudioClip shieldClip;
    AudioClip healClip;
    AudioClip duelHurtClip;

    bool ready;
    bool prevKnightDead;

    // Описание 16 товаров (9 стартовых + 7 трофейных, открывающихся с боссов и Апостолов)
    class ShopItemDef
    {
        public int id;
        public string iconFile;
        public string name;
        public string desc;
        public int price;
        public bool isTrophy;
    }

    readonly ShopItemDef[] catalog =
    {
        new ShopItemDef { id = 0,  iconFile = "item_01_whetstone",      name = "Точильный камень деда", price = 40, isTrophy = false, desc = "+15% к урону копьём (стакается)" },
        new ShopItemDef { id = 1,  iconFile = "item_02_turnip",         name = "Копчёная репа",         price = 35, isTrophy = false, desc = "+20 к макс. ХП и сразу лечит 30 ХП" },
        new ShopItemDef { id = 2,  iconFile = "item_03_boots",          name = "Сапоги-скороходы",      price = 45, isTrophy = false, desc = "+12% к скорости бега и плавания" },
        new ShopItemDef { id = 3,  iconFile = "item_04_crow",           name = "Тень ворона",           price = 55, isTrophy = false, desc = "-25% КД рывка и +0.08 с неуязвимости" },
        new ShopItemDef { id = 4,  iconFile = "item_05_shaft",          name = "Длинное древко",        price = 60, isTrophy = false, desc = "+20% к дальности всех ударов копьём" },
        new ShopItemDef { id = 5,  iconFile = "item_06_fang",           name = "Клык Мегалодона",       price = 70, isTrophy = true,  desc = "[ТРОФЕЙ] Удар копьём лечит 2 ХП (КД 1.5 с)" },
        new ShopItemDef { id = 6,  iconFile = "item_07_gills",          name = "Жабры водяного",        price = 50, isTrophy = false, desc = "Без штрафа скорости в воде, +25% гребок" },
        new ShopItemDef { id = 7,  iconFile = "item_08_flask",          name = "Фляга Богдана",         price = 45, isTrophy = false, desc = "+30% скорость фокуса и +15 ХП к хилу" },
        new ShopItemDef { id = 8,  iconFile = "item_09_amulet",         name = "Амулет скряги",         price = 50, isTrophy = false, desc = "+35% золота с врагов и боссов" },
        new ShopItemDef { id = 9,  iconFile = "item_10_ward",           name = "Оберег стойкости",      price = 80, isTrophy = false, desc = "Щит на 1 удар (восст. после босса)" },
        new ShopItemDef { id = 10, iconFile = "trophy_velvet_mark",     name = "Знак Вельвета",         price = 50, isTrophy = true,  desc = "[ТРОФЕЙ] +15% к высоте прыжка и быстрее откат пого" },
        new ShopItemDef { id = 11, iconFile = "trophy_poseidon_pearl",  name = "Жемчужина Посейдона",   price = 65, isTrophy = true,  desc = "[ТРОФЕЙ] Полный хил, +1 макс. ХП и реген ХП под водой" },
        new ShopItemDef { id = 12, iconFile = "trophy_guardian_seal",   name = "Печать Стража",         price = 65, isTrophy = true,  desc = "[ТРОФЕЙ] При ХП <= 35% урон копьём растёт на +35%" },
        new ShopItemDef { id = 13, iconFile = "trophy_light_shard",     name = "Осколок Света",         price = 60, isTrophy = true,  desc = "[ТРОФЕЙ] +25% к набору Души и -15% к КД даров" },
        new ShopItemDef { id = 14, iconFile = "trophy_assassin_oil",    name = "Масло Ассасина",        price = 55, isTrophy = true,  desc = "[ТРОФЕЙ] Каждый 4-й удар копьём — крит x1.75" },
        new ShopItemDef { id = 15, iconFile = "trophy_heretic_compass", name = "Компас Еретика",        price = 45, isTrophy = true,  desc = "[ТРОФЕЙ] Секреты на карте [TAB] и +20% золота с сундуков" }
    };

    // Купленные стаки в текущем забеге
    readonly int[] owned = new int[16];
    bool wardShieldReady;
    float fangCooldown;
    float spearDamageAccum;
    float shieldFlashTimer;
    int unlockedTrophiesMask;
    int romanDefeats;
    bool hasRomchikScroll;
    bool hasDonDonMark;
    bool scrollModalOpen;
    int assassinHitCounter;
    float critFlashTimer;
    float underwaterRegenTimer;
    string globalTrophyNotice = "";
    float globalTrophyNoticeTimer;

    // Состояние прилавка (3 слота)
    readonly int[] stockIds = new int[3] { -1, -1, -1 };
    readonly bool[] stockSold = new bool[3];
    bool needFreshStock = true;

    // Временные объекты внутри лавки (чисто удаляются при выходе / LoadGame)
    Transform shopInteriorRoot;
    Transform merchantTransform;
    SpriteRenderer merchantSR;
    readonly Transform[] itemFloatTransforms = new Transform[3];
    readonly SpriteRenderer[] itemFloatRenderers = new SpriteRenderer[3];
    readonly float[] pedestalX = { 0.0f, 3.8f, 7.6f };
    const float MerchantX = -4.2f;
    const float RerollX = 11.4f;

    // Секретная дуэль с Барыгой Ромчиком (самый сложный босс)
    bool romanDuelDone;
    bool romanDuelActive;
    bool shopDiscountActive;
    bool shopIntroSeen;
    int romanProvokeHits;
    float prevPlayerAtkTimer;
    float prevPlayerSlashTimer;
    bool hitRomanThisSwing;

    BogdanBossScaling.BossScaleInfo romanScale;
    int romanHP;
    int romanMaxHP;
    bool romanFacingRight;
    float romanFlashTimer;
    float romanCooldown;
    int romanAttackIndex;
    int romanCurrentAttack = -1; // 0 = рывок-укол, 1 = веер 3 монет, 2 = прыжок с ударом вниз
    int romanAttackStage; // 0 = patrol, 1 = telegraph, 2 = active, 3 = recovery
    float romanStageTimer;
    Vector3 romanStartPos;
    Vector3 romanTargetPos;
    Vector3 romanVel;
    float romanPlayerIFrames;
    float duelHurtFlash;
    string postKickNotice = "";
    float postKickNoticeTimer;

    class CoinProj
    {
        public GameObject go;
        public Vector3 vel;
        public float life;
        public bool isShockwave;
    }

    class RomanLaser
    {
        public GameObject go;
        public SpriteRenderer sr;
        public float x;
        public float telegraphTimer;
        public float activeTimer;
        public bool active;
    }

    bool romanSecondPhase;
    int romanComboTaken;
    int romanDashChargesLeft;
    bool romanSecondFanQueued;
    float romanSecondFanTimer;

    readonly List<CoinProj> romanCoins = new List<CoinProj>();
    readonly List<RomanLaser> romanLasers = new List<RomanLaser>();
    readonly List<GameObject> romanTelegraphs = new List<GameObject>();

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
        "О, живой ещё! Заходи к Ромчику — на площади одна шляпа за оверпрайс, а у меня свежий стаф.",
        "Тормози, усатый! Видишь, какая витрина? Бери пока портал не схлопнулся — товар рабочий, без подкрутки.",
        "Залетай, не стесняйся. Только копьём у прилавка не маши — я человек мирный, но приложить умею лучше любого Апостола.",
        "А, старый знакомый! Есть редкий стаф с самого дна бездны, а для своих найдётся и кое-что в свёртке...",
        "Стой, куда мимо прёшь? Загляни к Ромчику — после следующего босса спасибо скажешь!"
    };

    readonly string[] noGoldLines =
    {
        "А ты забавный... С пустыми карманами пришёл к Ромчику за лучшим стафом?",
        "Нищеброд... Иди ещё пару боссов потряси, потом заходи.",
        "В долг не даю, в рассрочку не верю — приноси звонкую монету!",
        "За такие гроши можешь на площади воздухом подышать. Золото давай!",
        "Эх, батрак, блеск в глазах к оплате не принимаю — подкопи золота."
    };

    readonly string[] purchaseLines =
    {
        "Вот это по-нашему! Держи, только при небесной страже не свети.",
        "Забирай! Вещь проверенная лично Ромчиком — главное не профукай на первом же боссе.",
        "Красава! Приятно иметь дело с человеком при золоте. Докину тебе ещё мелкий свёрток на удачу.",
        "Сделка есть сделка! Зайдёшь ещё, если выживешь.",
        "Отличный выбор, усатый! Теперь Апостолам точно мало не покажется."
    };

    readonly string[] rerollLines =
    {
        "Ладно, щас из закромов другое достану. Держи свежий завоз!",
        "Не зашло? Ну на, перетряхнул мешок Ромчика — смотри, чё выпало.",
        "Капризный пошёл крестьянин! На, перетасовал витрину специально для тебя.",
        "Понял-принял, меняем ассортимент! Только монеты вперёд."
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
        public int[] owned = new int[16];
        public bool wardShieldReady;
        public bool romanDuelDone;
        public bool shopDiscountActive;
        public bool shopIntroSeen;
        public int romanDefeats;
        public int unlockedTrophiesMask;
        public bool hasRomchikScroll;
        public bool hasDonDonMark;
    }

    int GetEffectivePrice(int basePrice)
    {
        if (shopDiscountActive)
            return Mathf.Max(1, Mathf.RoundToInt(basePrice * 0.5f));
        if (romanDefeats > 0)
            return Mathf.Max(1, Mathf.RoundToInt(basePrice * (1f + 0.5f * romanDefeats)));
        return basePrice;
    }

    int GetEffectiveRerollCost()
    {
        return GetEffectivePrice(RerollCost);
    }

    // --- ПУБЛИЧНЫЕ МОДИФИКАТОРЫ ДЛЯ ОСТАЛЬНЫХ СИСТЕМ ---
    public Sprite ShopBackgroundSprite => spShopBg;
    public Sprite ShopFloorSprite => spShopFloor;
    public bool WardShieldReady => wardShieldReady;
    public int BonusMaxHP => 20 * owned[1] + 1 * owned[11];
    public float DashCooldownMult => Mathf.Pow(0.75f, owned[3]);
    public int TotalCombatStacks =>
        owned[0] + owned[1] + owned[2] + owned[3] + owned[4] + owned[5] + owned[6] + owned[7] + owned[9]
        + owned[10] + owned[11] + owned[12] + owned[13] + owned[14] + (hasDonDonMark ? 2 : 0);
    public float MoveSpeedMult => 1f + 0.12f * owned[2];
    public float DashBonusIFrames => 0.08f * owned[3];
    public float SpearReachMult => 1f + 0.20f * owned[4];
    public bool HasWaterGills => owned[6] > 0;
    public float SwimImpulseMult => 1f + 0.25f * owned[6];
    public int FocusHealAmount => 2 + 6 * owned[7];
    public float GoldGainMult => 1f + 0.35f * owned[8];

    public float JumpPowerMult => 1f + 0.15f * owned[10];
    public float PogoCooldownMult => Mathf.Pow(0.80f, owned[10]);
    public float SoulGainMult => 1f + 0.25f * owned[13];
    public float GiftsCooldownMult => Mathf.Pow(0.85f, owned[13]);
    public bool HasHereticCompass => owned[15] > 0;
    public bool HasRomchikScroll => hasRomchikScroll;
    public bool HasDonDonMark => hasDonDonMark;
    public int RomanDefeats => romanDefeats;

    public int ScaleChestGold(int baseGold)
    {
        if (baseGold <= 0) return baseGold;
        int g = ScaleGold(baseGold);
        if (owned[15] > 0)
            g = Mathf.Max(g + 1, Mathf.RoundToInt(g * (1f + 0.20f * owned[15])));
        return g;
    }

    public bool IsTrophyUnlocked(int itemId)
    {
        if (itemId < 0 || itemId >= catalog.Length) return false;
        if (!catalog[itemId].isTrophy) return true;
        return (unlockedTrophiesMask & (1 << itemId)) != 0;
    }

    public void UnlockTrophy(int itemId)
    {
        if (itemId < 0 || itemId >= catalog.Length || !catalog[itemId].isTrophy)
            return;

        int bit = 1 << itemId;
        if ((unlockedTrophiesMask & bit) != 0)
            return;

        unlockedTrophiesMask |= bit;
        needFreshStock = true;
        SaveShopState();

        globalTrophyNotice = "В ЛАВКЕ РОМЧИКА ПОЯВИЛСЯ ТРОФЕЙ: " + catalog[itemId].name.ToUpper();
        globalTrophyNoticeTimer = 4.0f;
    }

    public void GrantDonDonMark()
    {
        bool firstTime = !hasDonDonMark;
        hasDonDonMark = true;
        ApplyPassiveModifiers();

        int maxHP = hollow != null ? hollow.GetMaxPlayerHP() : (BogdanBossScaling.BasePlayerMaxHP + BogdanHollowCombat.BonusMaxHP);
        if (expansion != null)
            expansion.HP = maxHP;

        SaveShopState();
        if (firstTime)
        {
            globalTrophyNotice = "ПОЛУЧЕН ЗНАК ДОН-ДОНА: +15% МАКС. ХП И +15% УРОНА КОПЬЁМ!";
            globalTrophyNoticeTimer = 4.5f;
        }
    }

    public Texture2D GetItemIcon(int id)
    {
        return (id >= 0 && id < itemIconsTex.Length) ? itemIconsTex[id] : null;
    }

    public int ComputeSpearDamage(int baseDamage)
    {
        float forgeMult = BogdanForge.Instance != null ? BogdanForge.Instance.SpearDamageMult : 1f;
        float shopMult = 1f + 0.15f * owned[0];
        float totalMult = forgeMult * shopMult;

        // Печать Стража: при ХП <= 35% урон копьём растёт на +35% за стак
        if (owned[12] > 0)
        {
            int maxHP = hollow != null ? hollow.GetMaxPlayerHP() : (BogdanBossScaling.BasePlayerMaxHP + BogdanHollowCombat.BonusMaxHP);
            int curHP = (apocalypse != null && apocalypse.State == 3)
                ? apocalypse.PlayerHP
                : (expansion != null ? expansion.HP : maxHP);
            if (curHP <= Mathf.Max(1, Mathf.CeilToInt(maxHP * 0.35f)))
                totalMult *= (1f + 0.35f * owned[12]);
        }

        // Знак Дон-Дона: +15% к урону копьём до конца забега
        if (hasDonDonMark)
            totalMult *= 1.15f;

        // Масло Ассасина: каждый 4-й удар копьём — крит x1.75 со вспышкой
        bool isCrit = false;
        if (owned[14] > 0)
        {
            assassinHitCounter++;
            if (assassinHitCounter >= 4)
            {
                assassinHitCounter = 0;
                isCrit = true;
                totalMult *= (1.75f + 0.25f * (owned[14] - 1));
                critFlashTimer = 0.28f;
                if (fx != null && shieldClip != null)
                    fx.PlayOneShot(shieldClip, 0.35f);
            }
        }

        if (totalMult <= 1.0001f && !isCrit)
            return baseDamage;

        float scaled = baseDamage * totalMult;
        spearDamageAccum += scaled;
        int finalDmg = Mathf.Max(baseDamage, Mathf.FloorToInt(spearDamageAccum + 0.0001f));
        if (isCrit && finalDmg <= baseDamage)
            finalDmg = baseDamage + 1;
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
        body = game.Body;
        spear = game.Spear;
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

        // NPC «Барыга Ромчик» (Shop/merchant_roman.png) с безопасным fallback на Shop/merchant
        Texture2D romanTex = LoadShopTex("merchant_roman");
        if (romanTex != null)
        {
            float ppu = Mathf.Max(8f, romanTex.height / 2.75f);
            spMerchant = Sprite.Create(romanTex, new Rect(0, 0, romanTex.width, romanTex.height), new Vector2(0.5f, 0.02f), ppu, 0, SpriteMeshType.FullRect);
        }
        else
        {
            spMerchant = LoadShopSprite("merchant", 2.75f, new Vector2(0.5f, 0.02f));
        }

        // Боевой спрайт Романа для секретной дуэли (Shop/roman_battle.png, fallback на spMerchant)
        Texture2D romanBattleTex = LoadShopTex("roman_battle");
        if (romanBattleTex != null)
        {
            float ppu = Mathf.Max(8f, romanBattleTex.height / 2.85f);
            spRomanBattle = Sprite.Create(romanBattleTex, new Rect(0, 0, romanBattleTex.width, romanBattleTex.height), new Vector2(0.5f, 0.0366f), ppu, 0, SpriteMeshType.FullRect);
        }
        else
        {
            spRomanBattle = spMerchant;
        }

        // Пиксельный спрайт золотой монеты-снаряда для веерного броска Романа
        Texture2D coinTex = BogdanUITheme.IconCoin;
        if (coinTex != null)
        {
            coinTex.filterMode = FilterMode.Point;
            float ppu = Mathf.Max(8f, coinTex.height / 0.55f);
            spCoinProjectile = Sprite.Create(coinTex, new Rect(0, 0, coinTex.width, coinTex.height), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
        }
        else
        {
            const int cs = 12;
            Texture2D ct = new Texture2D(cs, cs, TextureFormat.RGBA32, false);
            ct.filterMode = FilterMode.Point;
            for (int cy = 0; cy < cs; cy++)
            {
                for (int cx = 0; cx < cs; cx++)
                {
                    float dx = (cx - 5.5f) / 5.5f;
                    float dy = (cy - 5.5f) / 5.5f;
                    float d = dx * dx + dy * dy;
                    if (d <= 0.6f) ct.SetPixel(cx, cy, new Color(1f, 0.88f, 0.30f, 1f));
                    else if (d <= 0.95f) ct.SetPixel(cx, cy, new Color(0.68f, 0.44f, 0.10f, 1f));
                    else ct.SetPixel(cx, cy, Color.clear);
                }
            }
            ct.Apply();
            spCoinProjectile = Sprite.Create(ct, new Rect(0, 0, cs, cs), new Vector2(0.5f, 0.5f), cs / 0.55f);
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
        duelHurtClip = MakeTone(new[] { 165f, 95f, 55f }, 0.20f, 0.75f);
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
            wardShieldReady = wardShieldReady,
            romanDuelDone = romanDuelDone,
            shopDiscountActive = shopDiscountActive,
            shopIntroSeen = shopIntroSeen,
            romanDefeats = romanDefeats,
            unlockedTrophiesMask = unlockedTrophiesMask,
            hasRomchikScroll = hasRomchikScroll,
            hasDonDonMark = hasDonDonMark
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
                romanDuelDone = data.romanDuelDone;
                shopDiscountActive = data.shopDiscountActive;
                shopIntroSeen = data.shopIntroSeen;
                romanDefeats = Mathf.Max(0, data.romanDefeats);
                unlockedTrophiesMask = data.unlockedTrophiesMask;
                hasRomchikScroll = data.hasRomchikScroll;
                hasDonDonMark = data.hasDonDonMark;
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
        CleanupRomanDuel();
        for (int i = 0; i < owned.Length; i++)
            owned[i] = 0;
        wardShieldReady = false;
        romanDuelDone = false;
        shopDiscountActive = false;
        shopIntroSeen = false;
        romanDefeats = 0;
        unlockedTrophiesMask = 0;
        hasRomchikScroll = false;
        hasDonDonMark = false;
        scrollModalOpen = false;
        assassinHitCounter = 0;
        critFlashTimer = 0f;
        underwaterRegenTimer = 0f;
        globalTrophyNotice = "";
        globalTrophyNoticeTimer = 0f;
        romanProvokeHits = 0;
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
        CleanupRomanDuel();
        romanProvokeHits = 0;
        if (needFreshStock || stockIds[0] < 0)
        {
            RollStock();
            needFreshStock = false;
        }
        prevNearMerchant = true;
        RebuildShopInterior();

        // Полноэкранная катсцена знакомства с Барыгой Ромчиком (intro04.png) при первом входе в Лавку за забег
        if (!shopIntroSeen && BogdanCutscenes.Instance != null)
        {
            shopIntroSeen = true;
            SaveShopState();
            if (BogdanCutscenes.Instance.PlayShopIntroArtCutscene(() =>
            {
                if (BogdanStoryAndZones.IsInShop)
                    ShowShopNotice(shopDiscountActive ? "ЛАВКА МЕЖДУ МИРАМИ (СКИДКА 50%!)" : "ЛАВКА МЕЖДУ МИРАМИ", 2.0f);
            }))
            {
                return;
            }
        }

        ShowShopNotice(shopDiscountActive ? "ЛАВКА МЕЖДУ МИРАМИ (СКИДКА 50%!)" : "ЛАВКА МЕЖДУ МИРАМИ", 2.2f);
        SpeakMerchant(greetingLines, ref lastGreetingIdx, true, 6.0f);
    }

    public void OnExitShop()
    {
        CleanupRomanDuel();
        romanProvokeHits = 0;
        scrollModalOpen = false;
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
        List<int> regularPool = new List<int>();
        List<int> trophyPool = new List<int>();

        for (int i = 0; i < catalog.Length; i++)
        {
            if (catalog[i].isTrophy)
            {
                if (IsTrophyUnlocked(i))
                    trophyPool.Add(i);
            }
            else
            {
                regularPool.Add(i);
            }
        }

        List<int> picked = new List<int>(3);

        // Если разблокированы трофеи с боссов/Апостолов — гарантируем 1–2 трофея на прилавке
        int trophySlots = 0;
        if (trophyPool.Count == 1)
            trophySlots = 1;
        else if (trophyPool.Count >= 2)
            trophySlots = Random.Range(1, 3); // 1 или 2

        for (int t = 0; t < trophySlots && trophyPool.Count > 0; t++)
        {
            int idx = Random.Range(0, trophyPool.Count);
            picked.Add(trophyPool[idx]);
            trophyPool.RemoveAt(idx);
        }

        // Остальные слоты добираем из стартового пула без дублей
        while (picked.Count < 3 && regularPool.Count > 0)
        {
            int idx = Random.Range(0, regularPool.Count);
            picked.Add(regularPool[idx]);
            regularPool.RemoveAt(idx);
        }

        // Перемешиваем 3 слота на пьедесталах
        for (int i = picked.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            int tmp = picked[i];
            picked[i] = picked[j];
            picked[j] = tmp;
        }

        for (int s = 0; s < 3; s++)
        {
            stockIds[s] = s < picked.Count ? picked[s] : -1;
            stockSold[s] = false;
        }
    }

    void DestroyShopInterior()
    {
        if (shopInteriorRoot != null)
            Destroy(shopInteriorRoot.gameObject);
        shopInteriorRoot = null;
        merchantTransform = null;
        merchantSR = null;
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

        // Торговец «Барыга Ромчик» и прилавок слева
        GameObject merc = new GameObject("Shop Merchant");
        merc.transform.SetParent(shopInteriorRoot, false);
        merc.transform.position = new Vector3(MerchantX, ShopY + 0.06f, 0f);
        merchantTransform = merc.transform;
        merchantSR = merc.AddComponent<SpriteRenderer>();
        merchantSR.sprite = spMerchant;
        merchantSR.sortingOrder = 10;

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
                bool isTrophyItem = catalog[stockIds[i]].isTrophy;
                gsr.color = isTrophyItem
                    ? new Color(1f, 0.56f, 0.96f, 0.45f)
                    : new Color(1f, 0.82f, 0.36f, 0.35f);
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
        int price = GetEffectivePrice(def.price);
        if (expansion.Coins < price)
        {
            if (fx != null && denyClip != null) fx.PlayOneShot(denyClip, 0.7f);
            ShowShopNotice("НЕ ХВАТАЕТ ЗОЛОТА", 1.8f);
            SpeakMerchant(noGoldLines, ref lastNoGoldIdx, false, 4.5f);
            return;
        }

        expansion.Coins -= price;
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
        else if (id == 11) // Жемчужина Посейдона: полный хил + +1 макс ХП
        {
            int maxHP = hollow != null ? hollow.GetMaxPlayerHP() : (BogdanBossScaling.BasePlayerMaxHP + BogdanHollowCombat.BonusMaxHP);
            if (expansion != null)
                expansion.HP = maxHP;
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

        int cost = GetEffectiveRerollCost();
        if (expansion.Coins < cost)
        {
            if (fx != null && denyClip != null) fx.PlayOneShot(denyClip, 0.7f);
            ShowShopNotice("НЕ ХВАТАЕТ ЗОЛОТА", 1.8f);
            SpeakMerchant(noGoldLines, ref lastNoGoldIdx, false, 4.5f);
            return;
        }

        expansion.Coins -= cost;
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
    // СЕКРЕТНЫЙ СУПЕРБОСС: БАРЫГА РОМЧИК (САМЫЙ СЛОЖНЫЙ БОСС ИГРЫ)
    // 2 фазы, 5 атак (двойной рывок 2 ХП, веер 5 монет 2 ХП, прыжок-облава + волны 3/2 ХП,
    // золотые лазеры «Небесный аудит» 5 ХП, телепорт из-за спины 3 ХП) + контр-отскок.
    // ---------------------------------------------------------

    void CleanupRomanDuel()
    {
        romanDuelActive = false;
        romanSecondPhase = false;
        romanComboTaken = 0;
        romanDashChargesLeft = 0;
        romanSecondFanQueued = false;
        romanSecondFanTimer = 0f;
        romanCurrentAttack = -1;
        romanAttackStage = 0;
        romanStageTimer = 0f;
        romanPlayerIFrames = 0f;
        duelHurtFlash = 0f;
        romanFlashTimer = 0f;

        if (body != null && !body.gameObject.activeSelf)
            body.gameObject.SetActive(true);

        ClearRomanCoins();
        ClearRomanLasers();
        ClearRomanTelegraphs();

        if (merchantTransform != null && merchantSR != null)
        {
            merchantTransform.position = new Vector3(MerchantX, ShopY + 0.06f, 0f);
            merchantTransform.rotation = Quaternion.identity;
            merchantTransform.localScale = Vector3.one;
            merchantSR.sprite = spMerchant;
            merchantSR.flipX = false;
            merchantSR.color = Color.white;
            merchantSR.sortingOrder = 10;
            merchantSR.enabled = true;
        }
    }

    void ClearRomanCoins()
    {
        for (int i = 0; i < romanCoins.Count; i++)
        {
            if (romanCoins[i] != null && romanCoins[i].go != null)
                Destroy(romanCoins[i].go);
        }
        romanCoins.Clear();
    }

    void ClearRomanLasers()
    {
        for (int i = 0; i < romanLasers.Count; i++)
        {
            if (romanLasers[i] != null && romanLasers[i].go != null)
                Destroy(romanLasers[i].go);
        }
        romanLasers.Clear();
    }

    void ClearRomanTelegraphs()
    {
        for (int i = 0; i < romanTelegraphs.Count; i++)
        {
            if (romanTelegraphs[i] != null)
                Destroy(romanTelegraphs[i]);
        }
        romanTelegraphs.Clear();
    }

    void CheckRomanProvocation()
    {
        if (romanDuelDone || romanDuelActive || merchantTransform == null || BogdanCutscenes.IsPlaying)
            return;

        float atk = game.AttackTimer;
        float slash = hollow != null ? hollow.SlashTimer : 0f;

        bool newSwing = (atk > prevPlayerAtkTimer + 0.05f) || (slash > prevPlayerSlashTimer + 0.05f);
        prevPlayerAtkTimer = atk;
        prevPlayerSlashTimer = slash;

        if (!newSwing)
            return;

        float dx = MerchantX - player.position.x;
        float facing = body != null ? Mathf.Sign(body.localScale.x) : 1f;
        bool nearCounter = Mathf.Abs(dx) < 4.5f && Mathf.Abs(player.position.y - ShopY) < 2.6f;
        bool aimedOrClose = (dx * facing >= -0.55f) || Mathf.Abs(dx) < 2.4f || slash > 0.05f;

        if (!nearCounter || !aimedOrClose)
            return;

        romanProvokeHits++;
        romanFlashTimer = 0.14f;
        StartCoroutine(SpawnPurchaseBurst(new Vector3(MerchantX, ShopY + 1.35f, 0f)));
        if (fx != null && denyClip != null) fx.PlayOneShot(denyClip, 0.75f);

        if (romanProvokeHits == 1)
        {
            ShowShopNotice("БАРЫГА РОМЧИК НЕДОВОЛЕН (1/3)", 1.6f);
            activeMerchantSpeech = "Эй, аккуратнее с палкой у прилавка! Товар поцарапаешь — двойной счёт выкачу.";
            merchantSpeechTimer = 4.2f;
        }
        else if (romanProvokeHits == 2)
        {
            ShowShopNotice("БАРЫГА РОМЧИК НА ПРЕДЕЛЕ (2/3)", 1.6f);
            activeMerchantSpeech = "Последнее предупреждение, усатый! Ещё один тычок — и узнаешь, почему меня боятся даже Апостолы!";
            merchantSpeechTimer = 4.2f;
        }
        else if (romanProvokeHits >= 3)
        {
            romanProvokeHits = 0;
            activeMerchantSpeech = "";
            merchantSpeechTimer = 0f;

            System.Action swapToBattle = () =>
            {
                if (merchantTransform != null && merchantSR != null)
                {
                    merchantSR.sprite = spRomanBattle != null ? spRomanBattle : spMerchant;
                    merchantSR.sortingOrder = 24;
                    merchantTransform.position = new Vector3(2.8f, ShopY, 0f);
                    merchantTransform.rotation = Quaternion.identity;
                    merchantTransform.localScale = Vector3.one;
                    romanFacingRight = player != null && player.position.x >= merchantTransform.position.x;
                    merchantSR.flipX = !romanFacingRight;
                }
            };

            if (BogdanCutscenes.Instance != null)
            {
                if (!BogdanCutscenes.Instance.PlayRomanDuelCutscene(
                    new Vector3(MerchantX, ShopY + 0.5f, 0f),
                    swapToBattle,
                    BeginRomanDuel))
                {
                    swapToBattle();
                    BeginRomanDuel();
                }
            }
            else
            {
                swapToBattle();
                BeginRomanDuel();
            }
        }
    }

    void BeginRomanDuel()
    {
        if (merchantTransform == null || merchantSR == null)
            return;

        romanScale = BogdanBossScaling.GetBossScale();
        // Самый высокий базовый пул ХП в игре (56 — выше Посейдона 42 и Бога 36!)
        romanMaxHP = BogdanBossScaling.ScaleHP(56, romanScale);
        romanHP = romanMaxHP;
        romanSecondPhase = false;
        romanComboTaken = 0;
        romanDashChargesLeft = 0;
        romanSecondFanQueued = false;
        romanSecondFanTimer = 0f;
        romanDuelActive = true;
        romanAttackIndex = 0;
        romanCurrentAttack = -1;
        romanAttackStage = 0;
        romanCooldown = 0.65f * romanScale.cooldownMult;
        romanPlayerIFrames = 0.6f;
        duelHurtFlash = 0f;
        hitRomanThisSwing = false;

        merchantSR.sprite = spRomanBattle != null ? spRomanBattle : spMerchant;
        merchantSR.enabled = true;
        merchantSR.sortingOrder = 24;
        merchantTransform.position = new Vector3(2.8f, ShopY, 0f);
        romanFacingRight = player.position.x >= merchantTransform.position.x;
        merchantSR.flipX = !romanFacingRight;

        ShowShopNotice("СЕКРЕТНЫЙ БОСС: БАРЫГА РОМЧИК!", 2.5f);
    }

    void UpdateRomanDuel(float dt)
    {
        if (merchantTransform == null || merchantSR == null)
        {
            CleanupRomanDuel();
            return;
        }

        romanPlayerIFrames = Mathf.Max(0f, romanPlayerIFrames - dt);
        romanFlashTimer = Mathf.Max(0f, romanFlashTimer - dt);
        duelHurtFlash = Mathf.MoveTowards(duelHurtFlash, 0f, Time.unscaledDeltaTime * 1.6f);

        // Обнуляем expansion.Invulnerable в Лавке (как в Пучине), чтобы не заморозить iFrames
        if (expansion != null && !expansion.enabled && expansion.Invulnerable > 0f)
            expansion.Invulnerable = 0f;

        if (body != null)
        {
            bool showBody = romanPlayerIFrames <= 0f || Mathf.Sin(Time.time * 38f) > -0.2f;
            if (body.gameObject.activeSelf != showBody)
                body.gameObject.SetActive(showBody);
        }

        // Отложенный второй веер монет во 2-й фазе
        if (romanSecondFanQueued)
        {
            romanSecondFanTimer -= dt;
            if (romanSecondFanTimer <= 0f)
            {
                romanSecondFanQueued = false;
                FireRomanCoinFan(true);
            }
        }

        float phaseMult = romanSecondPhase ? 1.22f : 1.0f;

        if (romanCurrentAttack == -1)
        {
            merchantSR.enabled = true;
            float dx = player.position.x - merchantTransform.position.x;
            romanFacingRight = dx >= 0f;
            merchantSR.flipX = !romanFacingRight;

            Vector3 p = merchantTransform.position;
            float desiredDist = romanSecondPhase ? 4.8f : 5.2f;
            if (Mathf.Abs(dx) > desiredDist)
                p.x += Mathf.Sign(dx) * 5.2f * phaseMult * dt;
            else if (Mathf.Abs(dx) < 2.4f)
                p.x -= Mathf.Sign(dx) * 4.4f * dt;

            p.x = Mathf.Clamp(p.x, -8.2f, 12.2f);
            p.y = ShopY;
            merchantTransform.position = p;
            merchantTransform.rotation = Quaternion.Lerp(merchantTransform.rotation, Quaternion.identity, dt * 10f);

            romanCooldown -= dt;
            if (romanCooldown <= 0f)
            {
                int attackCount = romanSecondPhase ? 5 : 4;
                StartRomanAttack(romanAttackIndex % attackCount);
                romanAttackIndex++;
            }
        }
        else if (romanCurrentAttack == 0)
        {
            // АТАКА 1: Двойной рывок с копьём (2 ХП; во 2-й фазе сразу 2-й обратный рывок!)
            if (romanAttackStage == 1)
            {
                romanFacingRight = player.position.x >= merchantTransform.position.x;
                merchantSR.flipX = !romanFacingRight;
                merchantTransform.rotation = Quaternion.Euler(0f, 0f, romanFacingRight ? 12f : -12f);
                romanStageTimer -= dt;
                PulseRomanTelegraphs(new Color(1f, 0.22f, 0.22f, 0.76f));

                if (romanStageTimer <= 0f)
                {
                    ClearRomanTelegraphs();
                    romanAttackStage = 2;
                    romanStageTimer = 0.36f;
                    float dir = romanFacingRight ? 1f : -1f;
                    romanVel = new Vector3(dir * 21.5f * phaseMult, 0f, 0f);
                    merchantTransform.rotation = Quaternion.Euler(0f, 0f, romanFacingRight ? -12f : 12f);
                }
            }
            else if (romanAttackStage == 2)
            {
                Vector3 p = merchantTransform.position + romanVel * dt;
                p.x = Mathf.Clamp(p.x, -8.4f, 12.4f);
                p.y = ShopY;
                merchantTransform.position = p;
                romanStageTimer -= dt;

                if (romanStageTimer <= 0f)
                {
                    merchantTransform.rotation = Quaternion.identity;
                    if (romanDashChargesLeft > 0)
                    {
                        romanDashChargesLeft--;
                        romanAttackStage = 1;
                        romanFacingRight = player.position.x >= merchantTransform.position.x;
                        merchantSR.flipX = !romanFacingRight;
                        romanStageTimer = Mathf.Max(0.46f, BogdanBossScaling.ScaleTelegraph(0.48f, romanScale));
                        float dir = romanFacingRight ? 1f : -1f;
                        Vector3 from = merchantTransform.position + Vector3.up * 1.3f;
                        SpawnRomanTelegraphLine(from, from + new Vector3(dir * 8.5f, 0f, 0f), 0.32f, new Color(1f, 0.22f, 0.22f, 0.72f));
                    }
                    else
                    {
                        romanCurrentAttack = -1;
                        romanAttackStage = 0;
                        romanCooldown = (romanSecondPhase ? 0.55f : 0.75f) * romanScale.cooldownMult;
                    }
                }
            }
        }
        else if (romanCurrentAttack == 1)
        {
            // АТАКА 2: Веер из 5 золотых монет (2 ХП; во 2-й фазе двойной залп!)
            if (romanAttackStage == 1)
            {
                romanFacingRight = player.position.x >= merchantTransform.position.x;
                merchantSR.flipX = !romanFacingRight;
                romanStageTimer -= dt;
                PulseRomanTelegraphs(new Color(1f, 0.84f, 0.26f, 0.72f));

                if (romanStageTimer <= 0f)
                {
                    ClearRomanTelegraphs();
                    FireRomanCoinFan(false);
                    if (romanSecondPhase)
                    {
                        romanSecondFanQueued = true;
                        romanSecondFanTimer = 0.36f;
                    }
                    romanCurrentAttack = -1;
                    romanAttackStage = 0;
                    romanCooldown = (romanSecondPhase ? 0.68f : 0.90f) * romanScale.cooldownMult;
                }
            }
        }
        else if (romanCurrentAttack == 2)
        {
            // АТАКА 3: Прыжок-облава (3 ХП) + 2 золотые ударные волны по полу (2 ХП)
            if (romanAttackStage == 1)
            {
                romanFacingRight = romanTargetPos.x >= merchantTransform.position.x;
                merchantSR.flipX = !romanFacingRight;
                romanStageTimer -= dt;
                PulseRomanTelegraphs(new Color(1f, 0.32f, 0.20f, 0.52f));

                if (romanStageTimer <= 0f)
                {
                    ClearRomanTelegraphs();
                    romanAttackStage = 2;
                    romanStageTimer = 0.52f;
                    romanStartPos = merchantTransform.position;
                }
            }
            else if (romanAttackStage == 2)
            {
                romanStageTimer -= dt;
                float u = Mathf.Clamp01(1f - romanStageTimer / 0.52f);
                float x = Mathf.Lerp(romanStartPos.x, romanTargetPos.x, u);
                float y = ShopY + Mathf.Sin(u * Mathf.PI) * 5.2f;
                merchantTransform.position = new Vector3(x, y, 0f);
                merchantTransform.rotation = Quaternion.Euler(0f, 0f, (u > 0.5f ? -20f : 15f) * (romanFacingRight ? 1f : -1f));

                if (romanStageTimer <= 0f)
                {
                    merchantTransform.position = new Vector3(romanTargetPos.x, ShopY, 0f);
                    merchantTransform.rotation = Quaternion.identity;
                    StartCoroutine(SpawnPurchaseBurst(new Vector3(romanTargetPos.x, ShopY + 0.35f, 0f)));
                    if (hollow != null) hollow.PublicStartShake(0.18f, 0.16f);

                    // Прямое приземление (Heavy = 3 ХП)
                    Vector3 pCenter = player.position + Vector3.up * 0.9f;
                    if (Mathf.Abs(pCenter.x - romanTargetPos.x) < 2.25f && Mathf.Abs(pCenter.y - (ShopY + 0.9f)) < 1.35f)
                        HurtPlayerInShopDuel(new Vector3(romanTargetPos.x, ShopY + 0.8f, 0f), BogdanBossScaling.AttackTier.Heavy);

                    // Две бегущие ударные волны влево и вправо по полу (Direct = 2 ХП — нужно перепрыгнуть!)
                    float waveSpd = romanSecondPhase ? 13.5f : 11.2f;
                    SpawnRomanShockwave(new Vector3(romanTargetPos.x - 0.8f, ShopY + 0.45f, 0f), -waveSpd);
                    SpawnRomanShockwave(new Vector3(romanTargetPos.x + 0.8f, ShopY + 0.45f, 0f), waveSpd);

                    romanAttackStage = 3;
                    romanStageTimer = 0.30f;
                }
            }
            else if (romanAttackStage == 3)
            {
                romanStageTimer -= dt;
                if (romanStageTimer <= 0f)
                {
                    romanCurrentAttack = -1;
                    romanAttackStage = 0;
                    romanCooldown = (romanSecondPhase ? 0.65f : 0.85f) * romanScale.cooldownMult;
                }
            }
        }
        else if (romanCurrentAttack == 3)
        {
            // АТАКА 4: «НЕБЕСНЫЙ АУДИТ» — золотые лазеры сверху (Beam = 5 ХП!! Телеграф 0.78 с)
            if (romanAttackStage == 1)
            {
                romanStageTimer -= dt;
                if (romanStageTimer <= 0f)
                {
                    SpawnRomanLaserVolley(romanSecondPhase ? 4 : 3);
                    romanCurrentAttack = -1;
                    romanAttackStage = 0;
                    romanCooldown = (romanSecondPhase ? 0.95f : 1.15f) * romanScale.cooldownMult;
                }
            }
        }
        else if (romanCurrentAttack == 4)
        {
            // АТАКА 5 (2-я фаза): Блиц-телепорт из-за спины (Heavy = 3 ХП + фонтан из 3 монет)
            if (romanAttackStage == 1)
            {
                romanStageTimer -= dt;
                PulseRomanTelegraphs(new Color(1f, 0.20f, 0.28f, 0.78f));

                if (romanStageTimer <= 0f)
                {
                    ClearRomanTelegraphs();
                    merchantSR.enabled = true;
                    merchantTransform.position = romanTargetPos;
                    romanFacingRight = player.position.x >= romanTargetPos.x;
                    merchantSR.flipX = !romanFacingRight;
                    StartCoroutine(SpawnPurchaseBurst(romanTargetPos + Vector3.up * 1.2f));
                    if (hollow != null) hollow.PublicStartShake(0.16f, 0.14f);

                    // Широкий внезапный выпад копьём на месте появления
                    romanAttackStage = 2;
                    romanStageTimer = 0.24f;
                    float dir = romanFacingRight ? 1f : -1f;
                    romanVel = new Vector3(dir * 16.5f, 0f, 0f);

                    // И 3 золотые монеты веером вверх-вперёд
                    Vector3 orig = romanTargetPos + Vector3.up * 1.6f;
                    SpawnRomanCoin(orig, new Vector3(dir * 7.5f, 5.5f, 0f));
                    SpawnRomanCoin(orig, new Vector3(dir * 10.5f, 2.2f, 0f));
                    SpawnRomanCoin(orig, new Vector3(-dir * 7.0f, 5.0f, 0f));
                }
            }
            else if (romanAttackStage == 2)
            {
                Vector3 p = merchantTransform.position + romanVel * dt;
                p.x = Mathf.Clamp(p.x, -8.4f, 12.4f);
                p.y = ShopY;
                merchantTransform.position = p;
                romanStageTimer -= dt;

                if (romanStageTimer <= 0f)
                {
                    romanCurrentAttack = -1;
                    romanAttackStage = 0;
                    romanCooldown = 0.72f * romanScale.cooldownMult;
                }
            }
        }

        UpdateRomanCoins(dt);
        UpdateRomanLasers(dt);
        CheckPlayerHitRoman();
        CheckRomanContactDamage();
        UpdateRomanVisualTint();
    }

    void FireRomanCoinFan(bool offsetAngles)
    {
        if (merchantTransform == null) return;
        Vector3 origin = merchantTransform.position + new Vector3(romanFacingRight ? 0.7f : -0.7f, 1.55f, 0f);
        Vector3 toPlayer = ((player.position + Vector3.up * 0.95f) - origin).normalized;
        if (toPlayer.sqrMagnitude < 0.01f)
            toPlayer = romanFacingRight ? Vector3.right : Vector3.left;

        float spd = romanSecondPhase ? 13.0f : 11.4f;
        float[] angles = offsetAngles
            ? new[] { -24f, -8f, 8f, 24f }
            : new[] { -30f, -15f, 0f, 15f, 30f };

        for (int i = 0; i < angles.Length; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, 0f, angles[i]) * toPlayer;
            SpawnRomanCoin(origin, dir * spd);
        }
        if (fx != null && buyClip != null) fx.PlayOneShot(buyClip, 0.5f);
    }

    void StartRomanAttack(int type)
    {
        ClearRomanTelegraphs();
        romanCurrentAttack = type;
        romanAttackStage = 1;

        if (type == 0)
        {
            romanDashChargesLeft = romanSecondPhase ? 1 : 0;
            romanFacingRight = player.position.x >= merchantTransform.position.x;
            merchantSR.flipX = !romanFacingRight;
            romanStageTimer = Mathf.Max(0.46f, BogdanBossScaling.ScaleTelegraph(0.50f, romanScale));
            float dir = romanFacingRight ? 1f : -1f;
            Vector3 from = merchantTransform.position + Vector3.up * 1.3f;
            SpawnRomanTelegraphLine(from, from + new Vector3(dir * 8.5f, 0f, 0f), 0.32f, new Color(1f, 0.22f, 0.22f, 0.70f));
        }
        else if (type == 1)
        {
            romanFacingRight = player.position.x >= merchantTransform.position.x;
            merchantSR.flipX = !romanFacingRight;
            romanStageTimer = Mathf.Max(0.46f, BogdanBossScaling.ScaleTelegraph(0.48f, romanScale));
            Vector3 origin = merchantTransform.position + new Vector3(romanFacingRight ? 0.7f : -0.7f, 1.55f, 0f);
            Vector3 toPlayer = ((player.position + Vector3.up * 0.95f) - origin).normalized;
            if (toPlayer.sqrMagnitude < 0.01f) toPlayer = romanFacingRight ? Vector3.right : Vector3.left;
            float[] angles = { -30f, -15f, 0f, 15f, 30f };
            for (int i = 0; i < angles.Length; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, 0f, angles[i]) * toPlayer;
                SpawnRomanTelegraphLine(origin, origin + dir * 4.2f, 0.12f, new Color(1f, 0.84f, 0.28f, 0.56f));
            }
        }
        else if (type == 2)
        {
            float tx = Mathf.Clamp(player.position.x, -7.8f, 11.8f);
            romanTargetPos = new Vector3(tx, ShopY, 0f);
            romanStageTimer = Mathf.Max(0.46f, BogdanBossScaling.ScaleTelegraph(0.52f, romanScale));
            SpawnRomanTelegraphRect(new Vector3(tx, ShopY + 0.55f, 0f), new Vector2(3.8f, 1.1f), new Color(1f, 0.32f, 0.22f, 0.45f));
        }
        else if (type == 3)
        {
            // Лазеры имеют собственный длинный телеграф 0.78 с
            romanStageTimer = 0.14f;
        }
        else
        {
            // Атака 4 (2-я фаза): телепорт за спину игрока (телеграф 0.55 с)
            StartCoroutine(SpawnPurchaseBurst(merchantTransform.position + Vector3.up * 1.2f));
            merchantSR.enabled = false;
            float pFacing = body != null ? Mathf.Sign(body.localScale.x) : 1f;
            float behindX = Mathf.Clamp(player.position.x - pFacing * 3.1f, -7.8f, 11.8f);
            romanTargetPos = new Vector3(behindX, ShopY, 0f);
            romanStageTimer = Mathf.Max(0.50f, BogdanBossScaling.ScaleTelegraph(0.55f, romanScale));
            SpawnRomanTelegraphRect(new Vector3(behindX, ShopY + 1.4f, 0f), new Vector2(1.8f, 2.8f), new Color(1f, 0.20f, 0.30f, 0.45f));
            SpawnRomanTelegraphLine(new Vector3(behindX - 1.1f, ShopY + 0.4f, 0f), new Vector3(behindX + 1.1f, ShopY + 2.4f, 0f), 0.16f, new Color(1f, 0.88f, 0.32f, 0.85f));
            SpawnRomanTelegraphLine(new Vector3(behindX - 1.1f, ShopY + 2.4f, 0f), new Vector3(behindX + 1.1f, ShopY + 0.4f, 0f), 0.16f, new Color(1f, 0.88f, 0.32f, 0.85f));
        }
    }

    void SpawnRomanLaserVolley(int count)
    {
        List<float> xs = new List<float>();
        float px = Mathf.Clamp(player.position.x, -7.8f, 11.8f);
        xs.Add(px);

        float span = 19.0f; // -7.5 .. +11.5
        for (int i = 0; i < count - 1; i++)
        {
            float cand = -7.5f + span * ((i + 0.5f) / Mathf.Max(1, count - 1)) + Random.Range(-0.7f, 0.7f);
            cand = Mathf.Clamp(cand, -7.8f, 11.8f);
            bool close = false;
            foreach (float ex in xs)
                if (Mathf.Abs(ex - cand) < 2.8f) { close = true; break; }
            if (close)
                cand = Mathf.Clamp(cand + 3.4f, -7.8f, 11.8f);
            xs.Add(cand);
        }

        foreach (float lx in xs)
        {
            GameObject go = new GameObject("Roman Audit Laser");
            go.transform.position = new Vector3(lx, ShopY + 5.2f, 0f);
            go.transform.localScale = new Vector3(0.22f, 10.6f, 1f);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = pixel;
            sr.color = new Color(1f, 0.28f, 0.20f, 0.55f);
            sr.sortingOrder = 64;

            romanLasers.Add(new RomanLaser
            {
                go = go,
                sr = sr,
                x = lx,
                telegraphTimer = 0.78f,
                activeTimer = 0.55f,
                active = false
            });
        }
        if (fx != null && shieldClip != null) fx.PlayOneShot(shieldClip, 0.65f);
    }

    void UpdateRomanLasers(float dt)
    {
        Vector3 pCenter = player.position + Vector3.up * 0.95f;
        for (int i = romanLasers.Count - 1; i >= 0; i--)
        {
            RomanLaser l = romanLasers[i];
            if (l == null || l.go == null) { romanLasers.RemoveAt(i); continue; }

            if (!l.active)
            {
                l.telegraphTimer -= dt;
                float pulse = 0.35f + 0.45f * Mathf.Abs(Mathf.Sin(Time.time * 22f));
                if (l.sr != null)
                    l.sr.color = new Color(1f, 0.30f, 0.22f, pulse);

                if (l.telegraphTimer <= 0f)
                {
                    l.active = true;
                    l.go.transform.localScale = new Vector3(1.18f, 10.6f, 1f);
                    if (l.sr != null)
                        l.sr.color = new Color(1f, 0.88f, 0.44f, 0.96f);
                    if (hollow != null) hollow.PublicStartShake(0.18f, 0.16f);
                    if (fx != null && duelHurtClip != null) fx.PlayOneShot(duelHurtClip, 0.55f);
                }
            }
            else
            {
                l.activeTimer -= dt;
                float fade = Mathf.Clamp01(l.activeTimer / 0.20f);
                if (l.sr != null)
                    l.sr.color = new Color(1f, 0.90f, 0.48f, fade);

                // Прямое попадание золотым лазером «Небесный аудит» — 5 ХП!
                if (fade > 0.3f && Mathf.Abs(pCenter.x - l.x) < 0.74f)
                    HurtPlayerInShopDuel(new Vector3(l.x, pCenter.y, 0f), BogdanBossScaling.AttackTier.Beam);

                if (l.activeTimer <= 0f)
                {
                    Destroy(l.go);
                    romanLasers.RemoveAt(i);
                }
            }
        }
    }

    void SpawnRomanShockwave(Vector3 origin, float speedX)
    {
        GameObject go = new GameObject("Roman Shockwave");
        go.transform.position = origin;
        go.transform.localScale = new Vector3(0.75f, 0.95f, 1f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = pixel;
        sr.color = new Color(1f, 0.74f, 0.22f, 0.92f);
        sr.sortingOrder = 65;
        romanCoins.Add(new CoinProj { go = go, vel = new Vector3(speedX, 0f, 0f), life = 2.2f, isShockwave = true });
    }

    void SpawnRomanCoin(Vector3 origin, Vector3 velocity)
    {
        GameObject go = new GameObject("Roman Gold Coin");
        go.transform.position = origin;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = spCoinProjectile != null ? spCoinProjectile : pixel;
        sr.sortingOrder = 66;
        if (spCoinProjectile == null)
        {
            go.transform.localScale = new Vector3(0.4f, 0.4f, 1f);
            sr.color = new Color(1f, 0.86f, 0.28f, 1f);
        }
        romanCoins.Add(new CoinProj { go = go, vel = velocity, life = 3.6f, isShockwave = false });
    }

    void UpdateRomanCoins(float dt)
    {
        Vector3 pCenter = player.position + Vector3.up * 0.95f;
        for (int i = romanCoins.Count - 1; i >= 0; i--)
        {
            CoinProj c = romanCoins[i];
            if (c == null || c.go == null) { romanCoins.RemoveAt(i); continue; }

            c.life -= dt;
            c.go.transform.position += c.vel * dt;
            if (!c.isShockwave)
                c.go.transform.Rotate(0f, 0f, 480f * dt);

            Vector3 pos = c.go.transform.position;
            float hitX = c.isShockwave ? 0.65f : 0.58f;
            float hitY = c.isShockwave ? 0.85f : 0.72f;
            if (Mathf.Abs(pos.x - pCenter.x) < hitX && Mathf.Abs(pos.y - pCenter.y) < hitY)
            {
                HurtPlayerInShopDuel(pos, BogdanBossScaling.AttackTier.Direct);
                c.life = 0f;
            }

            if (c.life <= 0f || pos.x < -12f || pos.x > 16f || pos.y < ShopY - 2f || pos.y > ShopY + 12f)
            {
                Destroy(c.go);
                romanCoins.RemoveAt(i);
            }
        }
    }

    void CheckPlayerHitRoman()
    {
        if (!romanDuelActive || merchantTransform == null || !merchantSR.enabled || spear == null || body == null)
            return;

        float atk = game.AttackTimer;
        if (atk > prevPlayerAtkTimer + 0.05f)
            hitRomanThisSwing = false;
        prevPlayerAtkTimer = atk;

        if (atk <= 0f || hitRomanThisSwing || spear.localPosition.x <= 0.48f)
            return;

        float facing = Mathf.Sign(body.localScale.x);
        if (facing == 0f) facing = 1f;

        Vector3 rCenter = merchantTransform.position + Vector3.up * 1.35f;
        float reachMult = SpearReachMult;
        Vector3 tip = player.position + new Vector3(facing * (1.45f * reachMult), 1.05f, 0f);
        float dx = rCenter.x - player.position.x;

        if (dx * facing > -0.5f &&
            Mathf.Abs(rCenter.x - tip.x) <= 1.05f + 1.25f * reachMult &&
            Mathf.Abs(rCenter.y - tip.y) <= 1.35f + 0.75f)
        {
            hitRomanThisSwing = true;
            int dmg = ComputeSpearDamage(1);
            ApplyDamageToRoman(dmg, true);
            OnSpearHitEnemyOrBoss();
        }
    }

    public bool TryDamageRomanFromPlayer(Vector3 hitCenter, float reachX, float reachY, int damage, out Vector3 hitPoint)
    {
        hitPoint = Vector3.zero;
        if (!romanDuelActive || merchantTransform == null || !merchantSR.enabled || romanHP <= 0)
            return false;

        Vector3 rCenter = merchantTransform.position + Vector3.up * 1.35f;
        if (Mathf.Abs(rCenter.x - hitCenter.x) <= reachX + 1.05f &&
            Mathf.Abs(rCenter.y - hitCenter.y) <= reachY + 1.35f)
        {
            hitPoint = rCenter;
            ApplyDamageToRoman(damage, false);
            return true;
        }
        return false;
    }

    public bool TryDamageRomanFromPoint(Vector3 pos, float radiusX, float radiusY, int damage)
    {
        if (!romanDuelActive || merchantTransform == null || !merchantSR.enabled || romanHP <= 0)
            return false;

        Vector3 rCenter = merchantTransform.position + Vector3.up * 1.35f;
        if (Mathf.Abs(rCenter.x - pos.x) <= radiusX + 1.05f &&
            Mathf.Abs(rCenter.y - pos.y) <= radiusY + 1.35f)
        {
            if (damage > 0) ApplyDamageToRoman(damage, false);
            return true;
        }
        return false;
    }

    void ApplyDamageToRoman(int damage, bool fromMelee)
    {
        if (!romanDuelActive || romanHP <= 0) return;

        int clamped = BogdanBossScaling.ClampPlayerHitOnBoss(damage, romanMaxHP);
        romanHP -= clamped;
        romanFlashTimer = 0.12f;

        if (merchantTransform != null)
            StartCoroutine(SpawnPurchaseBurst(merchantTransform.position + Vector3.up * 1.35f));

        if (hollow != null)
            hollow.AddSoul(fromMelee ? 14f : 5f);

        // Включение 2-й фазы на <= 50% ХП
        if (!romanSecondPhase && romanHP > 0 && romanHP <= romanMaxHP / 2)
        {
            romanSecondPhase = true;
            if (apocalypse != null)
                apocalypse.PublicNotice("ВТОРАЯ ФАЗА: ТАРИФ БЕЗ СКИДОК!");
            ShowShopNotice("БАРЫГА РОМЧИК — НЕЛЕГАЛЬНАЯ ФАЗА II!", 2.5f);
            if (hollow != null) hollow.PublicStartShake(0.22f, 0.28f);
        }

        // Контр-отскок (не даёт зажать супербосса в углу)
        if (fromMelee && romanHP > 0 && romanCurrentAttack == -1)
        {
            romanComboTaken++;
            if (romanComboTaken >= 3 && merchantTransform != null)
            {
                romanComboTaken = 0;
                StartCoroutine(SpawnPurchaseBurst(merchantTransform.position + Vector3.up * 1.2f));
                float escapeX = player.position.x < 2.0f ? 10.6f : -7.2f;
                merchantTransform.position = new Vector3(escapeX, ShopY, 0f);
                StartCoroutine(SpawnPurchaseBurst(merchantTransform.position + Vector3.up * 1.2f));
                romanCooldown = 0.15f;
            }
        }

        if (romanHP <= 0)
            OnRomanDefeated();
    }

    void CheckRomanContactDamage()
    {
        if (!romanDuelActive || merchantTransform == null || !merchantSR.enabled) return;

        bool isLunge = (romanCurrentAttack == 0 && romanAttackStage == 2);
        bool isBlitz = (romanCurrentAttack == 4 && romanAttackStage == 2);
        float lungeOffset = (isLunge || isBlitz) ? (romanFacingRight ? 0.95f : -0.95f) : 0f;
        float halfW = (isLunge || isBlitz) ? 1.55f : 0.78f;
        Vector3 rCenter = merchantTransform.position + new Vector3(lungeOffset, 1.3f, 0f);
        Vector3 pCenter = player.position + Vector3.up * 0.95f;

        if (Mathf.Abs(pCenter.x - rCenter.x) < halfW + 0.36f &&
            Mathf.Abs(pCenter.y - rCenter.y) < 1.25f + 0.62f)
        {
            BogdanBossScaling.AttackTier tier = isBlitz
                ? BogdanBossScaling.AttackTier.Heavy
                : (isLunge ? BogdanBossScaling.AttackTier.Direct : BogdanBossScaling.AttackTier.Light);
            HurtPlayerInShopDuel(rCenter, tier);
        }
    }

    void HurtPlayerInShopDuel(Vector3 hazardPos, BogdanBossScaling.AttackTier tier = BogdanBossScaling.AttackTier.Direct)
    {
        if (!romanDuelActive || expansion == null || romanPlayerIFrames > 0f)
            return;

        if (hollow != null && hollow.DashIFramesActive)
            return;

        if (player != null && TryAbsorbHit(player.position))
        {
            romanPlayerIFrames = 0.7f;
            return;
        }

        romanPlayerIFrames = tier == BogdanBossScaling.AttackTier.Beam ? 1.15f : 0.90f;
        duelHurtFlash = tier == BogdanBossScaling.AttackTier.Beam ? 0.54f : 0.36f;
        int dmg = BogdanBossScaling.GetAttackDamage(tier, romanScale);
        expansion.HP -= dmg;

        if (fx != null && duelHurtClip != null) fx.PlayOneShot(duelHurtClip, 0.85f);
        if (hollow != null) hollow.PublicStartShake(tier == BogdanBossScaling.AttackTier.Beam ? 0.25f : 0.14f, 0.18f);

        if (expansion.HP <= 0)
        {
            // Поражение от Барыги Ромчика: наценка +50% на всё за каждое поражение, выкидываем с 1 ХП (реванш разрешён!)
            expansion.HP = 1;
            romanDefeats++;
            SaveShopState();
            CleanupRomanDuel();

            int markupPct = romanDefeats * 50;
            postKickNotice = "БАРЫГА РОМЧИК: «Слабовато, усатый! За дерзость наценка +" + markupPct + "% на всё! Подрастёшь — приходи на реванш!»";
            postKickNoticeTimer = 5.2f;

            if (BogdanStoryAndZones.Instance != null)
                BogdanStoryAndZones.Instance.ExitShopForced();
        }
        else
        {
            float knockDir = player.position.x >= hazardPos.x ? 1f : -1f;
            game.VelocityX = knockDir * 8.2f;
            game.VelocityY = Mathf.Max(game.VelocityY, 4.8f);
        }
    }

    void OnRomanDefeated()
    {
        romanDuelDone = true;
        romanDefeats = 0;
        shopDiscountActive = true;
        CleanupRomanDuel();

        if (owned[9] > 0 && !wardShieldReady)
            wardShieldReady = true;

        int maxHP = hollow != null ? hollow.GetMaxPlayerHP() : BogdanBossScaling.BasePlayerMaxHP;
        int baseGold = BogdanBossScaling.ScaleReward(150, romanScale);
        int gold = ScaleGold(baseGold);
        int xp = BogdanBossScaling.ScaleReward(180, romanScale);

        if (expansion != null)
        {
            expansion.Coins += gold;
            expansion.HP = maxHP;
        }
        if (adventure != null) adventure.PublicAddXP(xp);

        SaveShopState();

        if (fx != null && buyClip != null) fx.PlayOneShot(buyClip, 0.95f);
        activeMerchantSpeech = "Охренеть, мужик... Ты реально зверь! Больше не спорю — держи скидку 50% на всё и премию из моей заначки!";
        merchantSpeechTimer = 6.8f;
        ShowShopNotice("БАРЫГА РОМЧИК ПОВЕРЖЕН! +" + gold + " ЗОЛ., +" + xp + " ОПЫТА, СКИДКА 50% НА ВСЁ!", 4.5f);
    }

    void SpawnRomanTelegraphLine(Vector3 a, Vector3 b, float thickness, Color color)
    {
        Vector3 mid = (a + b) * 0.5f;
        Vector3 diff = b - a;
        float len = Mathf.Max(0.2f, diff.magnitude);
        float angle = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;

        GameObject go = new GameObject("Roman Telegraph Line");
        go.transform.position = mid;
        go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        go.transform.localScale = new Vector3(len, thickness, 1f);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = pixel;
        sr.color = color;
        sr.sortingOrder = 19;
        romanTelegraphs.Add(go);
    }

    void SpawnRomanTelegraphRect(Vector3 center, Vector2 size, Color color)
    {
        GameObject go = new GameObject("Roman Telegraph Zone");
        go.transform.position = center;
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = pixel;
        sr.color = color;
        sr.sortingOrder = 19;
        romanTelegraphs.Add(go);
    }

    void PulseRomanTelegraphs(Color baseCol)
    {
        float pulse = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Time.time * 18f));
        Color c = new Color(baseCol.r, baseCol.g, baseCol.b, baseCol.a * pulse);
        for (int i = 0; i < romanTelegraphs.Count; i++)
        {
            if (romanTelegraphs[i] == null) continue;
            SpriteRenderer sr = romanTelegraphs[i].GetComponent<SpriteRenderer>();
            if (sr != null) sr.color = c;
        }
    }

    void UpdateRomanVisualTint()
    {
        if (merchantSR == null) return;
        if (romanFlashTimer > 0f)
            merchantSR.color = new Color(1.8f, 1.8f, 1.8f, 1f);
        else if (romanAttackStage == 1)
        {
            float p = 0.5f + 0.5f * Mathf.Sin(Time.time * 20f);
            merchantSR.color = Color.Lerp(Color.white, new Color(1f, 0.55f, 0.32f, 1f), p * 0.6f);
        }
        else
            merchantSR.color = Color.white;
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
        if (postKickNoticeTimer > 0f) postKickNoticeTimer -= udt;
        if (globalTrophyNoticeTimer > 0f) globalTrophyNoticeTimer -= udt;
        if (critFlashTimer > 0f) critFlashTimer = Mathf.MoveTowards(critFlashTimer, 0f, udt * 1.6f);
        if (shieldFlashTimer > 0f) shieldFlashTimer = Mathf.MoveTowards(shieldFlashTimer, 0f, udt * 1.4f);

        int state = apocalypse != null ? apocalypse.State : 2;
        if (state == 6 || Time.timeScale <= 0f)
            return;

        float dt = Time.deltaTime;
        if (fangCooldown > 0f) fangCooldown -= dt;
        if (interactCooldown > 0f) interactCooldown -= dt;

        // Пассивная регенерация ХП под водой от трофея «Жемчужина Посейдона»
        if (owned[11] > 0 && game.IsUnderwater && expansion != null && state == 2)
        {
            int maxHP = hollow != null ? hollow.GetMaxPlayerHP() : (BogdanBossScaling.BasePlayerMaxHP + BogdanHollowCombat.BonusMaxHP);
            if (expansion.HP > 0 && expansion.HP < maxHP)
            {
                underwaterRegenTimer += dt;
                float interval = Mathf.Max(2.2f, 6.0f / owned[11]);
                if (underwaterRegenTimer >= interval)
                {
                    underwaterRegenTimer = 0f;
                    expansion.HP = Mathf.Min(maxHP, expansion.HP + 1);
                    game.SpawnWaterBubbles(player.position + Vector3.up * 1.0f, 4);
                }
            }
            else
            {
                underwaterRegenTimer = 0f;
            }
        }
        else
        {
            underwaterRegenTimer = 0f;
        }

        // Отслеживаем победу над Сиром Вельветом — открываем портал в Лавку и трофей «Знак Вельвета»
        bool knightDeadNow = game.KnightDead;
        if (knightDeadNow && !prevKnightDead)
        {
            UnlockTrophy(10);
            OnBossDefeated(0, 34f, 0f, "СИР ВЕЛЬВЕТ");
        }
        prevKnightDead = knightDeadNow;

        if (!BogdanStoryAndZones.IsInShop || state != 2 || (save != null && save.Inside))
        {
            scrollModalOpen = false;
            if (romanDuelActive || romanCoins.Count > 0 || romanLasers.Count > 0 || romanTelegraphs.Count > 0)
                CleanupRomanDuel();
            return;
        }

        if (BogdanCutscenes.IsPlaying)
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

        if (romanDuelActive)
        {
            nearPedestal = -1;
            nearReroll = false;
            nearMerchant = false;
            UpdateRomanDuel(dt);
            return;
        }

        // Лёгкое idle-покачивание Романа за прилавком
        if (merchantTransform != null)
        {
            romanFlashTimer = Mathf.Max(0f, romanFlashTimer - dt);
            float breath = Mathf.Sin(Time.time * 2.6f) * 0.02f;
            float sway = Mathf.Sin(Time.time * 1.7f) * 1.2f;
            merchantTransform.localScale = new Vector3(1f - breath * 0.4f, 1f + breath, 1f);
            merchantTransform.localRotation = Quaternion.Euler(0f, 0f, sway);
            if (merchantSR != null)
                merchantSR.color = romanFlashTimer > 0f ? new Color(1.8f, 1.4f, 1.4f, 1f) : Color.white;
        }

        // Проверка секретной провокации (3 удара по прилавку/Роману)
        CheckRomanProvocation();
        if (romanDuelActive || BogdanCutscenes.IsPlaying)
            return;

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

        // При подходе к Барыге Роману подбираем свежую реплику (с 25% шансом на московские координаты)
        if (nearMerchant && !prevNearMerchant)
            SpeakMerchant(greetingLines, ref lastGreetingIdx, true, 6.0f);
        prevNearMerchant = nearMerchant;

        bool interact = false;
        bool pressR = false;
        bool pressEsc = false;
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            interact = Keyboard.current.eKey.wasPressedThisFrame;
            pressR = Keyboard.current.rKey.wasPressedThisFrame;
            pressEsc = Keyboard.current.escapeKey.wasPressedThisFrame;
        }
#else
        interact = Input.GetKeyDown(KeyCode.E);
        pressR = Input.GetKeyDown(KeyCode.R);
        pressEsc = Input.GetKeyDown(KeyCode.Escape);
#endif

        // Модальное окно «Свёрток Ромчика»
        if (scrollModalOpen)
        {
            game.VelocityX = 0f;
            if (pressR || interact || pressEsc)
            {
                scrollModalOpen = false;
                interactCooldown = 0.25f;
            }
            return;
        }

        bool canAskScroll = nearMerchant
            && BogdanAbyssBosses.Instance != null
            && BogdanAbyssBosses.Instance.MegalodonDefeated;

        if (canAskScroll && pressR && interactCooldown <= 0f)
        {
            interactCooldown = 0.30f;
            if (!hasRomchikScroll)
            {
                hasRomchikScroll = true;
                SaveShopState();
                if (fx != null && buyClip != null) fx.PlayOneShot(buyClip, 0.7f);
                activeMerchantSpeech = "Ну и прилипала... На, забирай этот древний свёрток, только меня туда не приплетай! Сам увидишь, кто там на дне спит...";
                merchantSpeechTimer = 6.2f;
                ShowShopNotice("ПОЛУЧЕН СВЁРТОК РОМЧИКА!", 2.5f);
            }
            scrollModalOpen = true;
            return;
        }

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

        // Вспышка срабатывания «Масла Ассасина» (крит x1.75)
        if (critFlashTimer > 0f)
        {
            BogdanUITheme.FillRect(
                new Rect(0f, 0f, Screen.width, Screen.height),
                new Color(1f, 0.82f, 0.24f, critFlashTimer * 0.22f)
            );
            BogdanUITheme.DrawNoticeBanner("КРИТИЧЕСКИЙ УДАР x1.75!", 0.29f, new Color(1f, 0.88f, 0.34f));
        }

        // Глобальное уведомление о разблокировке трофея с босса/Апостола или Знака Дон-Дона
        if (globalTrophyNoticeTimer > 0f && !string.IsNullOrEmpty(globalTrophyNotice) && !BogdanCutscenes.IsPlaying)
            BogdanUITheme.DrawNoticeBanner(globalTrophyNotice, 0.21f, new Color(1f, 0.84f, 0.44f));

        // Ироничная реплика Романа вдогонку, если он выкинул Богдана из Лавки
        if (postKickNoticeTimer > 0f && !string.IsNullOrEmpty(postKickNotice) && !BogdanCutscenes.IsPlaying)
            BogdanUITheme.DrawNoticeBanner(postKickNotice, 0.14f, new Color(1f, 0.72f, 0.38f));

        if (!BogdanStoryAndZones.IsInShop)
        {
            GUI.depth = oldDepth;
            return;
        }

        if ((apocalypse != null && apocalypse.State != 2) || (save != null && save.Inside) || BogdanCutscenes.IsPlaying)
        {
            GUI.depth = oldDepth;
            return;
        }

        // Красная вспышка при получении урона в дуэли с Романом
        if (duelHurtFlash > 0f)
        {
            BogdanUITheme.FillRect(
                new Rect(0f, 0f, Screen.width, Screen.height),
                new Color(0.82f, 0.06f, 0.10f, duelHurtFlash * 0.72f)
            );
        }

        if (shopNoticeTimer > 0f && !string.IsNullOrEmpty(shopNotice))
            BogdanUITheme.DrawNoticeBanner(shopNotice, 0.14f, new Color(1f, 0.88f, 0.52f));

        // Полоска ХП Барыги Ромчика во время секретной дуэли
        if (romanDuelActive && romanMaxHP > 0)
        {
            string bossTitle = romanSecondPhase
                ? "БАРЫГА РОМЧИК — ФАЗА II"
                : "БАРЫГА РОМЧИК";
            BogdanUITheme.DrawBossHPBar(
                "shop_roman",
                BogdanBossScaling.FormatBossName(bossTitle, romanScale.tier),
                romanHP,
                romanMaxHP,
                romanSecondPhase,
                romanAttackStage == 1 || romanLasers.Count > 0,
                romanSecondPhase ? new Color(0.86f, 0.16f, 0.24f, 1f) : new Color(0.86f, 0.54f, 0.16f, 1f),
                true
            );
            GUI.depth = oldDepth;
            return;
        }

        // Статус наценки / скидки вверху справа внутри Лавки
        if (shopDiscountActive || romanDefeats > 0)
        {
            float bwStatus = 240f;
            float bhStatus = 34f;
            float bxStatus = Screen.width - bwStatus - 16f;
            float byStatus = 68f;
            BogdanUITheme.DrawBadge(new Rect(bxStatus, byStatus, bwStatus, bhStatus));
            string statusTxt = shopDiscountActive
                ? "СКИДКА -50%"
                : "НАЦЕНКА +" + (romanDefeats * 50) + "%";
            Color statusCol = shopDiscountActive
                ? new Color(0.46f, 0.96f, 0.56f)
                : new Color(1f, 0.34f, 0.34f);
            BogdanUITheme.DrawOutlinedText(
                new Rect(bxStatus, byStatus, bwStatus, bhStatus),
                statusTxt,
                14,
                statusCol,
                TextAnchor.MiddleCenter,
                true,
                false
            );
        }

        // Модальное окно «Свёрток Ромчика» (секретный код DONDON)
        if (scrollModalOpen)
        {
            BogdanUITheme.FillRect(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.65f));
            float mw = Mathf.Min(560f, Screen.width - 40f);
            float mh = 250f;
            float mx = (Screen.width - mw) * 0.5f;
            float my = (Screen.height - mh) * 0.5f;

            BogdanUITheme.DrawPanel(new Rect(mx, my, mw, mh));
            BogdanUITheme.DrawOutlinedText(
                new Rect(mx + 20f, my + 18f, mw - 40f, 30f),
                "СВЁРТОК РОМЧИКА",
                18,
                new Color(1f, 0.86f, 0.46f),
                TextAnchor.MiddleCenter,
                true,
                false
            );
            BogdanUITheme.DrawBadge(new Rect(mx + mw * 0.5f - 120f, my + 58f, 240f, 40f));
            BogdanUITheme.DrawOutlinedText(
                new Rect(mx + mw * 0.5f - 120f, my + 58f, 240f, 40f),
                "КОД:  DONDON",
                18,
                new Color(1f, 0.36f, 0.28f),
                TextAnchor.MiddleCenter,
                true,
                false
            );
            BogdanUITheme.DrawOutlinedText(
                new Rect(mx + 28f, my + 112f, mw - 56f, 84f),
                "«Найди в Затопленной Пучине табличку древней легенды Дон-Дона и введи код DONDON, если не боишься старшего брата акулы.»",
                13,
                new Color(0.94f, 0.90f, 0.82f),
                TextAnchor.MiddleCenter,
                false,
                true
            );
            BogdanUITheme.DrawOutlinedText(
                new Rect(mx + 20f, my + mh - 38f, mw - 40f, 24f),
                "[R / E / ESC] ЗАКРЫТЬ",
                12,
                new Color(0.76f, 0.74f, 0.68f),
                TextAnchor.MiddleCenter,
                true,
                false
            );

            GUI.depth = oldDepth;
            return;
        }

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

                int effPrice = GetEffectivePrice(def.price);
                bool canAfford = expansion != null && expansion.Coins >= effPrice;
                string priceTag = shopDiscountActive
                    ? " (-50%)"
                    : (romanDefeats > 0 ? " (+" + (romanDefeats * 50) + "%)" : "");
                string priceLabel = "ЦЕНА: " + effPrice + " ЗОЛ." + priceTag;
                BogdanUITheme.DrawOutlinedText(
                    new Rect(tx, cy + ch - 36f, tw * 0.56f, 24f),
                    priceLabel,
                    13,
                    canAfford ? new Color(0.98f, 0.84f, 0.36f) : new Color(0.95f, 0.38f, 0.38f),
                    TextAnchor.MiddleLeft,
                    true,
                    false
                );

                BogdanUITheme.DrawOutlinedText(
                    new Rect(tx + tw * 0.56f, cy + ch - 36f, tw * 0.44f, 24f),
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
            int effReroll = GetEffectiveRerollCost();
            bool canAfford = expansion != null && expansion.Coins >= effReroll;
            string priceTag = shopDiscountActive
                ? " -50%"
                : (romanDefeats > 0 ? " +" + (romanDefeats * 50) + "%" : "");
            BogdanUITheme.DrawPromptBanner(
                canAfford
                    ? "[E] ОБНОВИТЬ ТОВАРЫ (" + effReroll + " ЗОЛОТА" + priceTag + ")"
                    : "ОБНОВИТЬ ТОВАРЫ — НУЖНО " + effReroll + " ЗОЛОТА",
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
                bool canAskScroll = BogdanAbyssBosses.Instance != null && BogdanAbyssBosses.Instance.MegalodonDefeated;
                string rightHint = canAskScroll
                    ? (hasRomchikScroll ? "[R] ПЕРЕЧИТАТЬ СВЁРТОК  •  [E] ФРАЗА" : "[R] ВЫПРОСИТЬ СВЁРТОК  •  [E] ФРАЗА")
                    : "[E] ЕЩЁ ФРАЗА";
                BogdanUITheme.DrawOutlinedText(
                    new Rect(bx + bw - 340f, by + 11f, 322f, 22f),
                    rightHint,
                    10,
                    canAskScroll ? new Color(1f, 0.88f, 0.45f) : new Color(0.75f, 0.72f, 0.64f),
                    TextAnchor.UpperRight,
                    canAskScroll,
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
        CleanupRomanDuel();
        DestroyShopInterior();
    }
}
