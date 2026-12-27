using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DefaultExecutionOrder(1450)]
public class BogdanStoryAndZones : MonoBehaviour
{
    public static BogdanStoryAndZones Instance { get; private set; }
    public static bool IsInDialogue => Instance != null && Instance.inDialogue;
    public static bool IsInCustomZone => Instance != null && Instance.customZone >= 20;
    public static bool IsInAbyss => Instance != null && Instance.customZone == 22;
    public static bool IsInShop => Instance != null && Instance.customZone == 23;
    public int CustomZone => customZone;

    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    const float SwampY = 420f;
    const float JunkyardY = 460f;
    const float AbyssY = 520f;
    const float AbyssWaterTopY = 532.5f;
    const float ShopY = BogdanShop.ShopY;

    void Awake()
    {
        Instance = this;
    }

    public void SanitizeTransitionState(bool keepCutscene = false)
    {
        Time.timeScale = 1f;
        inDialogue = false;
        activeNPC = null;
        nearNPC = null;
        nearPortal = null;

        if (!keepCutscene && BogdanCutscenes.Instance != null)
            BogdanCutscenes.Instance.AbortCutsceneSilent();
        if (BogdanForge.Instance != null)
            BogdanForge.Instance.CloseMenu();
        if (BogdanAbyssBosses.Instance != null)
            BogdanAbyssBosses.Instance.CloseCodePanel();
        if (BogdanHollowCombat.Instance != null)
            BogdanHollowCombat.Instance.ResetTransientCombatState();

        if (game != null)
        {
            game.enabled = true;
            game.VelocityX = 0f;
            game.VelocityY = 0f;
            game.AttackTimer = 0f;
            game.JumpBuffer = 0f;
            game.Grounded = false;
        }

        portalCooldown = 0.65f;
        if (BogdanLabyrinth.Instance != null)
            BogdanLabyrinth.Instance.SetTransitionCooldown(0.65f);
    }

    public void ExitCustomZoneSilent()
    {
        customZone = -1;
        shopReturnCustomZone = -1;
        SanitizeTransitionState(false);

        if (activeBgSR != null)
            activeBgSR.gameObject.SetActive(false);
        if (BogdanAbyssBosses.Instance != null)
            BogdanAbyssBosses.Instance.CleanupActiveEncounter(true);
        if (BogdanShop.Instance != null)
            BogdanShop.Instance.OnExitShop();
        if (BogdanGifts.Instance != null)
            BogdanGifts.Instance.ClearMissilesPublic();
        if (game != null)
        {
            game.MinWorldX = -8f;
            game.MaxWorldX = 44f;
            game.RefreshUnderwaterState(true);
        }
    }

    OstrieGenerator game;
    BogdanExpansion expansion;
    BogdanAdventure adventure;
    BogdanApocalypse apocalypse;
    BogdanSaveRoom save;

    Transform player;
    Camera cam;
    List<Rect> platforms;
    Sprite pixel;

    Texture2D texBogdan, texOkun, texBlind, texHerald;
    Sprite spOkun, spBlind, spHerald, spBgSwamp, spBgJunkyard, spBgAbyss;
    Sprite spPlatformTile;
    SpriteRenderer activeBgSR;
    WaterZone abyssWater;
    bool poseidonExitSpawned;
    float abyssBubbleTimer;

    int customZone = -1; // -1 нет, 20 Топи, 21 Свалка Правил, 22 Затопленная Пучина, 23 Лавка между мирами
    int returnRoom;
    float returnX, returnY;
    // Отдельная точка возврата из Лавки (если вошли в Лавку из Затопленной Пучины, вернёмся прямо туда!)
    int shopReturnCustomZone = -1;
    int shopReturnRoom;
    float shopReturnX, shopReturnY;
    float portalCooldown;

    class Portal
    {
        public int room;
        public float x, y;
        public int targetZone; // 20, 21 или -1 (назад)
        public string label;
    }

    class DialogueLine
    {
        public string speaker;
        public string portraitKey; // bogdan, okun, blind, herald
        public string text;
    }

    class StoryNPC
    {
        public int room;
        public float x, y;
        public string name;
        public DialogueLine[] lines;
        public bool rewarded;
        public int rewardCoins;
        public int rewardXP;
    }

    readonly List<Portal> portals = new List<Portal>();
    readonly List<StoryNPC> npcs = new List<StoryNPC>();

    // Состояние диалога
    bool inDialogue;
    StoryNPC activeNPC;
    int lineIndex;
    float typeTimer;
    int visibleChars;

    Portal nearPortal;
    StoryNPC nearNPC;
    GUIStyle uiStyle;
    bool ready;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (FindFirstObjectByType<BogdanStoryAndZones>() == null)
            new GameObject("BOGDAN - Story & Zones").AddComponent<BogdanStoryAndZones>();
    }

    object Get(object obj, string field) => obj?.GetType().GetField(field, Flags)?.GetValue(obj);
    void Set(object obj, string field, object val) => obj?.GetType().GetField(field, Flags)?.SetValue(obj, val);
    int GetInt(object obj, string field) => Get(obj, field) is int v ? v : 0;
    bool GetBool(object obj, string field) => Get(obj, field) is bool v && v;

    IEnumerator Start()
    {
        while (true)
        {
            game = FindFirstObjectByType<OstrieGenerator>();
            expansion = FindFirstObjectByType<BogdanExpansion>();
            adventure = FindFirstObjectByType<BogdanAdventure>();
            apocalypse = FindFirstObjectByType<BogdanApocalypse>();
            save = FindFirstObjectByType<BogdanSaveRoom>();

            if (game != null && expansion != null && adventure != null &&
                apocalypse != null && save != null && GetBool(apocalypse, "ready") && Camera.main != null)
                break;

            yield return null;
        }

        yield return null;
        player = Get(game, "player") as Transform;
        cam = Camera.main;
        platforms = Get(game, "platforms") as List<Rect>;

        Texture2D pt = new Texture2D(1, 1);
        pt.SetPixel(0, 0, Color.white);
        pt.Apply();
        pixel = Sprite.Create(pt, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1);

        LoadAssets();
        BuildCustomZones();
        SetupPortalsAndNPCs();

        ready = true;
    }

    public void ExitShopForced()
    {
        if (customZone == 23)
            ExitCustomZone();
    }

    public void EnterCustomZoneAt(int zone, float spawnX, float spawnY, int backRoom, float backX, float backY)
    {
        if (player == null) return;

        // Гарантируем валидную точку возврата (нельзя запомнить Y=420 при backRoom=0!)
        int safeBackRoom = (backRoom >= 0 && backRoom < 20) ? backRoom : 0;
        float expectedFloor = BogdanLabyrinth.GetRoomFloorY(safeBackRoom);
        float safeBackY = Mathf.Abs(backY - expectedFloor) <= 10f ? backY : expectedFloor;
        float safeBackX = Mathf.Clamp(backX, -4f, 39f);

        if (zone == 23)
        {
            shopReturnCustomZone = (customZone >= 20 && customZone != 23) ? customZone : -1;
            shopReturnRoom = safeBackRoom;
            shopReturnX = shopReturnCustomZone >= 20 ? player.position.x : safeBackX;
            shopReturnY = shopReturnCustomZone >= 20 ? player.position.y : safeBackY;
        }
        else if (customZone < 20)
        {
            returnRoom = safeBackRoom;
            returnX = safeBackX;
            returnY = safeBackY;
        }

        SanitizeTransitionState(false);

        if (customZone == 22 && zone != 22 && BogdanAbyssBosses.Instance != null)
            BogdanAbyssBosses.Instance.CleanupActiveEncounter(true);
        if (customZone == 23 && zone != 23 && BogdanShop.Instance != null)
            BogdanShop.Instance.OnExitShop();
        if (BogdanGifts.Instance != null)
            BogdanGifts.Instance.ClearMissilesPublic();

        customZone = zone;
        if (expansion != null) expansion.enabled = false;
        if (adventure != null) adventure.enabled = true;

        player.position = new Vector3(spawnX, spawnY + 0.15f, 0f);
        BogdanLabyrinth.SyncRoomBoundsFor(zone);
        if (game != null)
            game.RefreshUnderwaterState(true);
        if (adventure != null) adventure.AirJumpUsed = false;
        if (cam != null) cam.transform.position = new Vector3(spawnX, spawnY + 3f, -10f);
        if (zone == 22 && BogdanAbyssBosses.Instance != null) BogdanAbyssBosses.Instance.OnEnterAbyss();
        if (zone == 23 && BogdanShop.Instance != null) BogdanShop.Instance.OnEnterShop();
    }

    Texture2D LoadTex(string name)
    {
        Texture2D t = Resources.Load<Texture2D>("DeadCellsArt/" + name);
        if (t != null) return t;
        Sprite s = Resources.Load<Sprite>("DeadCellsArt/" + name);
        return s != null ? s.texture : null;
    }

    Sprite LoadSp(string name, float h, float pivotY)
    {
        Texture2D t = LoadTex(name);
        if (t == null) return null;
        return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, pivotY), Mathf.Max(16f, t.height / h));
    }

    void LoadAssets()
    {
        // Новый портрет Богдана из BogdanNew/ с безопасным fallback на DeadCellsArt
        texBogdan = Resources.Load<Texture2D>("BogdanNew/bogdan_portrait");
        if (texBogdan == null)
        {
            Sprite bp = Resources.Load<Sprite>("BogdanNew/bogdan_portrait");
            if (bp != null) texBogdan = bp.texture;
        }
        if (texBogdan != null)
        {
            texBogdan.filterMode = FilterMode.Point;
            texBogdan.wrapMode = TextureWrapMode.Clamp;
        }
        else
        {
            texBogdan = LoadTex("bogdan_portrait");
        }

        texOkun = Resources.Load<Texture2D>("Forge/billy_blacksmith");
        if (texOkun != null) texOkun.filterMode = FilterMode.Point;
        if (texOkun == null) texOkun = LoadTex("port_okun");

        texBlind = LoadTex("port_blind");
        texHerald = LoadTex("port_herald");

        spOkun = LoadSp("npc_okun", 2.75f, 0.05f);
        spBlind = LoadSp("npc_blind", 2.75f, 0.05f);
        spHerald = LoadSp("npc_herald", 3.1f, 0.08f);

        spBgSwamp = LoadSp("bg_swamp", 12.5f, 0.5f);
        spBgJunkyard = LoadSp("bg_junkyard", 12.5f, 0.5f);
        spBgAbyss = LoadSp("bg_abyss", 12.5f, 0.5f);
        spPlatformTile = LoadSp("platform_tile", 0.95f, 0.72f);

        GameObject bgObj = new GameObject("StoryZone BG");
        activeBgSR = bgObj.AddComponent<SpriteRenderer>();
        activeBgSR.sortingOrder = -80;
        bgObj.SetActive(false);
    }

    void AddPlatform(float x, float y, float w, Color col, Sprite tileOverride = null)
    {
        platforms.Add(new Rect(x - w * 0.5f, y - 0.7f, w, 0.7f));

        Sprite tile = tileOverride != null ? tileOverride : spPlatformTile;
        if (tile != null)
        {
            GameObject holder = new GameObject("StoryPlatformTiled");
            holder.transform.position = new Vector3(x, y, 0f);
            float tileW = Mathf.Max(0.8f, tile.bounds.size.x);
            int count = Mathf.Clamp(Mathf.CeilToInt(w / tileW), 1, 60);
            float step = w / count;
            float sx = step / tileW * 1.03f;
            float startX = -w * 0.5f + step * 0.5f;

            for (int i = 0; i < count; i++)
            {
                GameObject seg = new GameObject("Tile");
                seg.transform.SetParent(holder.transform, false);
                seg.transform.localPosition = new Vector3(startX + i * step, 0.04f, 0f);
                seg.transform.localScale = new Vector3(sx, 0.85f, 1f);
                SpriteRenderer sr = seg.AddComponent<SpriteRenderer>();
                sr.sprite = tile;
                sr.color = Color.Lerp(Color.white, col, 0.45f);
                sr.sortingOrder = 4;
            }
            return;
        }

        GameObject go = new GameObject("StoryPlatform");
        go.transform.position = new Vector3(x, y - 0.35f, 0);
        go.transform.localScale = new Vector3(w, 0.7f, 1);
        SpriteRenderer fallbackSr = go.AddComponent<SpriteRenderer>();
        fallbackSr.sprite = pixel;
        fallbackSr.color = col;
        fallbackSr.sortingOrder = 4;
    }

    void BuildCustomZones()
    {
        // Локация 1: Проклятые Топи (y = 420)
        Color swampGround = new Color(0.16f, 0.24f, 0.21f);
        AddPlatform(16f, SwampY, 46f, swampGround);
        AddPlatform(10f, SwampY + 2.0f, 5f, new Color(0.24f, 0.32f, 0.27f));
        AddPlatform(20f, SwampY + 3.4f, 5f, new Color(0.24f, 0.32f, 0.27f));
        AddPlatform(29f, SwampY + 1.8f, 5f, new Color(0.24f, 0.32f, 0.27f));

        // Локация 2: Свалка Правил (y = 460)
        Color junkGround = new Color(0.18f, 0.20f, 0.27f);
        AddPlatform(16f, JunkyardY, 46f, junkGround);
        AddPlatform(8f, JunkyardY + 2.1f, 5f, new Color(0.27f, 0.31f, 0.39f));
        AddPlatform(17f, JunkyardY + 3.8f, 6f, new Color(0.27f, 0.31f, 0.39f));
        AddPlatform(27f, JunkyardY + 2.2f, 5f, new Color(0.27f, 0.31f, 0.39f));

        // Локация 3: Затопленная Пучина (y = 520, водная механика + Мегалодон + Посейдон)
        Color abyssFloor = new Color(0.08f, 0.17f, 0.22f);
        Color abyssReef = new Color(0.13f, 0.27f, 0.34f);
        Color abyssDry = new Color(0.24f, 0.34f, 0.36f);

        // Дно всей Пучины (-6 .. 90)
        AddPlatform(42f, AbyssY, 96f, abyssFloor);

        // Безопасный участок у входа для обкатки плавания и выныривания
        AddPlatform(2.5f, AbyssWaterTopY + 0.35f, 4.2f, abyssDry); // Сухой каменный выступ над поверхностью воды
        AddPlatform(7.5f, AbyssY + 3.4f, 4.2f, abyssReef);
        AddPlatform(13.0f, AbyssY + 6.2f, 4.2f, abyssReef);

        // Подводные платформы арены Мегалодона (x = 18..46)
        AddPlatform(25.0f, AbyssY + 3.6f, 4.5f, abyssReef);
        AddPlatform(39.0f, AbyssY + 3.6f, 4.5f, abyssReef);
        AddPlatform(32.0f, AbyssY + 7.2f, 5.0f, abyssReef);

        // Проход к Посейдону (x = 46..56)
        AddPlatform(51.0f, AbyssY + 3.0f, 5.0f, abyssReef);

        // Глубокая арена Посейдона (x = 56..86)
        AddPlatform(63.0f, AbyssY + 4.0f, 4.5f, abyssReef);
        AddPlatform(79.0f, AbyssY + 4.0f, 4.5f, abyssReef);
        AddPlatform(71.0f, AbyssY + 7.8f, 5.5f, abyssReef);

        // Объём воды всей Пучины (плавный градиент и мерцающая поверхность без плоских прямоугольников)
        abyssWater = WaterZone.Create(
            "Sunken Abyss Water",
            new Rect(-6f, AbyssY - 1.5f, 98f, AbyssWaterTopY - (AbyssY - 1.5f)),
            new Color(0.08f, 0.42f, 0.58f, 0.24f),
            38
        );

        // Локация 4: Лавка между мирами (y = 580, безопасный пол)
        Texture2D sfTex = Resources.Load<Texture2D>("Shop/shop_floor");
        Sprite sfSprite = null;
        if (sfTex != null)
        {
            sfTex.filterMode = FilterMode.Point;
            sfSprite = Sprite.Create(sfTex, new Rect(0, 0, sfTex.width, sfTex.height), new Vector2(0.5f, 0.92f), Mathf.Max(8f, sfTex.height / 1.15f));
        }
        AddPlatform(2f, ShopY, 28f, new Color(0.85f, 0.80f, 0.75f), sfSprite);
    }

    public void SpawnPoseidonExitPortal()
    {
        if (poseidonExitSpawned)
            return;
        poseidonExitSpawned = true;
        portals.Add(new Portal { room = 22, x = 82f, y = AbyssY, targetZone = -1, label = "ВЕРНУТЬСЯ НА ХУТОР" });
        SpawnMarker(82f, AbyssY, new Color(0.22f, 0.88f, 0.96f, 1f), "Portal Abyss Victory Exit");
    }

    public void SpawnShopPortal(int room, float x, float y)
    {
        // Если портал в Лавку уже стоит рядом в этой комнате — не дублируем
        for (int i = 0; i < portals.Count; i++)
        {
            if (portals[i].targetZone == 23 && portals[i].room == room && Mathf.Abs(portals[i].x - x) < 2.2f)
                return;
        }

        portals.Add(new Portal
        {
            room = room,
            x = x,
            y = y,
            targetZone = 23,
            label = "ЛАВКА МЕЖДУ МИРАМИ"
        });
        SpawnMarker(x, y, new Color(1f, 0.80f, 0.34f, 1f), "Portal Shop Room " + room);
    }

    void SpawnMarker(float x, float y, Color col, string name)
    {
        BogdanShop.CreatePortalVisual(name, new Vector3(x, y, 0f), col);
    }

    void SpawnNPCSprite(Sprite sp, float x, float y, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.position = new Vector3(x, y, 0);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp != null ? sp : pixel;
        sr.color = Color.white;
        sr.sortingOrder = 22;
        if (sp == null) go.transform.localScale = new Vector3(0.9f, 2f, 1);
    }

    void SetupPortalsAndNPCs()
    {
        // Вход в Проклятые Топи из Проклятого леса (zone 1, x=14) и выход
        portals.Add(new Portal { room = 1, x = 14f, y = 16f, targetZone = 20, label = "ПРОКЛЯТЫЕ ТОПИ" });
        SpawnMarker(14f, 16f, new Color(0.25f, 0.78f, 0.55f, 0.55f), "Portal Swamp");

        portals.Add(new Portal { room = 20, x = 1f, y = SwampY, targetZone = -1, label = "ВЕРНУТЬСЯ В ЛЕС" });
        SpawnMarker(1f, SwampY, new Color(0.25f, 0.78f, 0.55f, 0.55f), "Portal Swamp Exit");

        // Вход в Свалку Правил из Старых шахт (room 4, x=22) и выход
        portals.Add(new Portal { room = 4, x = 22f, y = 68f, targetZone = 21, label = "СВАЛКА ПРАВИЛ" });
        SpawnMarker(22f, 68f, new Color(0.35f, 0.75f, 0.95f, 0.55f), "Portal Junkyard");

        portals.Add(new Portal { room = 21, x = 1f, y = JunkyardY, targetZone = -1, label = "ВЕРНУТЬСЯ В ШАХТЫ" });
        SpawnMarker(1f, JunkyardY, new Color(0.35f, 0.75f, 0.95f, 0.55f), "Portal Junkyard Exit");

        // Вход в Затопленную Пучину из Сгоревшего Хутора (room 0, x=10, y=0) и выход у входа
        portals.Add(new Portal { room = 0, x = 10f, y = 0f, targetZone = 22, label = "ЗАТОПЛЕННАЯ ПУЧИНА" });
        SpawnMarker(10f, 0f, new Color(0.18f, 0.80f, 0.94f, 0.62f), "Portal Sunken Abyss");

        portals.Add(new Portal { room = 22, x = 0.5f, y = AbyssY, targetZone = -1, label = "ВЕРНУТЬСЯ НА ХУТОР" });
        SpawnMarker(0.5f, AbyssY, new Color(0.18f, 0.80f, 0.94f, 1f), "Portal Sunken Abyss Exit");

        // Выходной портал из Лавки между мирами (x = -8, y = 580)
        portals.Add(new Portal { room = 23, x = -8.0f, y = ShopY, targetZone = -1, label = "ВЕРНУТЬСЯ В МИР" });
        SpawnMarker(-8.0f, ShopY, new Color(1f, 0.82f, 0.36f, 1f), "Portal Shop Exit");

        // NPC 1: Вестник Подкрутки — в Сгоревшем Хуторе (room 0, x=18)
        SpawnNPCSprite(spHerald, 18f, 0f, "NPC Herald");
        npcs.Add(new StoryNPC
        {
            room = 0, x = 18f, y = 0f, name = "ВЕСТНИК ПОДКРУТКИ",
            rewardCoins = 10, rewardXP = 20,
            lines = new[]
            {
                new DialogueLine { speaker = "ВЕСТНИК ПОДКРУТКИ", portraitKey = "herald", text = "Смертный, ты нарушил формулу урона. Крестьянин не может пробивать золотую кирасу." },
                new DialogueLine { speaker = "БОГДАН", portraitKey = "bogdan", text = "У любой кирасы есть щель для глаз. И вообще, вы мне репу вытоптали." },
                new DialogueLine { speaker = "ВЕСТНИК ПОДКРУТКИ", portraitKey = "herald", text = "Небеса уже переписывают баланс. Чем выше поднимешься — тем злее будет подкрутка." }
            }
        });

        // NPC 2: Кузнец Билли — диалог у оружейной стойки в Проклятых Топях (room 20, x=19.2; сам Билли у наковальни на x=23.0 в BogdanForge)
        npcs.Add(new StoryNPC
        {
            room = 20, x = 19.2f, y = SwampY, name = "КУЗНЕЦ БИЛЛИ",
            rewardCoins = 30, rewardXP = 40,
            lines = new[]
            {
                new DialogueLine { speaker = "КУЗНЕЦ БИЛЛИ", portraitKey = "okun", text = "Добро пожаловать в мою кузню, усатый! Я Билли — лучший мастер стали по эту сторону болот." },
                new DialogueLine { speaker = "БОГДАН", portraitKey = "bogdan", text = "Мне бы копьё поточить, да чтоб древко об очередного Апостола не треснуло." },
                new DialogueLine { speaker = "КУЗНЕЦ БИЛЛИ", portraitKey = "okun", text = "Сделаем в лучшем виде! Подходи прямо к наковальне — бери стартовый задаток золота и зови, как будешь готов ковать легенду!" }
            }
        });

        // NPC 3: Слепой Копейщик — в Свалке Правил (room 21, x=24)
        SpawnNPCSprite(spBlind, 24f, JunkyardY, "NPC Blind");
        npcs.Add(new StoryNPC
        {
            room = 21, x = 24f, y = JunkyardY, name = "СЛЕПОЙ КОПЕЙЩИК",
            rewardCoins = 45, rewardXP = 60,
            lines = new[]
            {
                new DialogueLine { speaker = "СЛЕПОЙ КОПЕЙЩИК", portraitKey = "blind", text = "Слышу звук ясеневого древка... Значит, ещё один батрак дошёл до Свалки Правил." },
                new DialogueLine { speaker = "БОГДАН", portraitKey = "bogdan", text = "Что это за место? Горы сломанных мечей и корон." },
                new DialogueLine { speaker = "СЛЕПОЙ КОПЕЙЩИК", portraitKey = "blind", text = "Сюда боги сбрасывают тех, кто бил одним копьём. Бог всегда поймает один удар — чтобы победить его, тебе понадобятся два копья." }
            }
        });
    }

    int CurrentRoom()
    {
        if (customZone >= 20) return customZone;
        if (save != null && save.Inside) return -1;
        if (adventure != null) return adventure.CurrentRoomPublic();
        return expansion != null ? expansion.Zone : 0;
    }

    void EnterCustomZone(int zone)
    {
        if (player == null) return;

        int cur = CurrentRoom();
        if (zone == 23)
        {
            shopReturnCustomZone = (customZone >= 20 && customZone != 23) ? customZone : -1;
            shopReturnRoom = (cur >= 0 && cur < 20) ? cur : 0;
            shopReturnX = player.position.x;
            shopReturnY = player.position.y;
        }
        else
        {
            returnRoom = (cur >= 0 && cur < 20) ? cur : 0;
            float fl = BogdanLabyrinth.GetRoomFloorY(returnRoom);
            returnX = Mathf.Clamp(player.position.x, -4f, 39f);
            returnY = Mathf.Abs(player.position.y - fl) <= 10f ? player.position.y : fl;
        }

        SanitizeTransitionState(false);

        customZone = zone;
        if (expansion != null) expansion.enabled = false;
        if (adventure != null) adventure.enabled = true;

        float y = zone == 20 ? SwampY : (zone == 21 ? JunkyardY : (zone == 22 ? AbyssY : ShopY));
        float startX = zone == 22 ? 2.5f : (zone == 23 ? -6.2f : 3f);
        player.position = new Vector3(startX, y + 0.15f, 0);
        BogdanLabyrinth.SyncRoomBoundsFor(zone);
        if (game != null)
            game.RefreshUnderwaterState(true);
        if (adventure != null)
            adventure.AirJumpUsed = false;
        if (cam != null)
            cam.transform.position = new Vector3(startX, y + 3f, -10f);
        if (zone == 22 && BogdanAbyssBosses.Instance != null)
            BogdanAbyssBosses.Instance.OnEnterAbyss();
        if (zone == 23 && BogdanShop.Instance != null)
            BogdanShop.Instance.OnEnterShop();
    }

    void ExitCustomZone()
    {
        if (player == null) return;
        int leaving = customZone;
        SanitizeTransitionState(false);

        if (leaving == 23)
        {
            if (BogdanShop.Instance != null)
                BogdanShop.Instance.OnExitShop();
            if (BogdanGifts.Instance != null)
                BogdanGifts.Instance.ClearMissilesPublic();

            // Если входили в Лавку из Затопленной Пучины (или другой доп. зоны) — возвращаем прямо туда
            if (shopReturnCustomZone >= 20 && shopReturnCustomZone != 23)
            {
                int destCustom = shopReturnCustomZone;
                customZone = destCustom;
                shopReturnCustomZone = -1;
                float destFloor = BogdanLabyrinth.GetRoomFloorY(destCustom);
                float safeY = Mathf.Abs(shopReturnY - destFloor) <= 16f ? shopReturnY : destFloor;
                player.position = new Vector3(shopReturnX, safeY + 0.15f, 0f);
                BogdanLabyrinth.SyncRoomBoundsFor(destCustom);
                if (game != null) game.RefreshUnderwaterState(true);
                if (cam != null)
                    cam.transform.position = new Vector3(shopReturnX, safeY + 3f, -10f);
                return;
            }

            customZone = -1;
            shopReturnCustomZone = -1;
            if (activeBgSR != null) activeBgSR.gameObject.SetActive(false);

            int safeRoom = (shopReturnRoom >= 0 && shopReturnRoom < 20) ? shopReturnRoom : 0;
            float safeFloor = BogdanLabyrinth.GetRoomFloorY(safeRoom);
            float sx = Mathf.Clamp(shopReturnX, -4f, 39f);
            float sy = Mathf.Abs(shopReturnY - safeFloor) <= 10f ? shopReturnY : safeFloor;

            if (adventure != null)
            {
                adventure.enabled = true;
                adventure.PublicTravel(safeRoom, sx, sy);
            }
            BogdanLabyrinth.SyncRoomBoundsFor(safeRoom);
            if (game != null) game.RefreshUnderwaterState(true);
            if (save != null) save.SyncLastState(player.position, safeRoom);
            return;
        }

        customZone = -1;
        if (activeBgSR != null)
            activeBgSR.gameObject.SetActive(false);
        if (BogdanAbyssBosses.Instance != null)
            BogdanAbyssBosses.Instance.CleanupActiveEncounter(true);
        if (BogdanGifts.Instance != null)
            BogdanGifts.Instance.ClearMissilesPublic();

        // Подбираем гарантированно безопасную основную комнату возврата
        int targetRoom = (returnRoom >= 0 && returnRoom < 20) ? returnRoom : (leaving == 20 ? 1 : (leaving == 21 ? 4 : 0));
        float targetFloor = BogdanLabyrinth.GetRoomFloorY(targetRoom);
        float rx = Mathf.Abs(returnY - targetFloor) <= 10f ? Mathf.Clamp(returnX, -4f, 39f) : (leaving == 20 ? 14f : (leaving == 21 ? 22f : 10f));
        float ry = Mathf.Abs(returnY - targetFloor) <= 10f ? returnY : targetFloor;

        if (adventure != null)
        {
            adventure.enabled = true;
            adventure.PublicTravel(targetRoom, rx, ry);
        }
        BogdanLabyrinth.SyncRoomBoundsFor(targetRoom);
        if (game != null)
            game.RefreshUnderwaterState(true);
        if (save != null)
            save.SyncLastState(player.position, targetRoom);
    }

    void StartDialogue(StoryNPC npc)
    {
        if (npc == null || npc.lines == null || npc.lines.Length == 0)
            return;

        inDialogue = true;
        activeNPC = npc;
        lineIndex = 0;
        visibleChars = 0;
        typeTimer = 0f;
        if (game != null)
            game.VelocityX = 0f;
    }

    void AdvanceDialogue()
    {
        if (activeNPC == null || activeNPC.lines == null || lineIndex < 0 || lineIndex >= activeNPC.lines.Length)
        {
            inDialogue = false;
            activeNPC = null;
            return;
        }

        string full = activeNPC.lines[lineIndex].text;
        if (visibleChars < full.Length)
        {
            visibleChars = full.Length;
            return;
        }

        lineIndex++;
        if (lineIndex >= activeNPC.lines.Length)
        {
            inDialogue = false;
            if (!activeNPC.rewarded)
            {
                activeNPC.rewarded = true;
                if (expansion != null)
                    expansion.Coins += activeNPC.rewardCoins;
                if (adventure != null)
                    adventure.PublicAddXP(activeNPC.rewardXP);
            }
            activeNPC = null;
            portalCooldown = 0.35f;
            return;
        }

        visibleChars = 0;
        typeTimer = 0f;
    }

    void Update()
    {
        if (!ready || player == null) return;

        int state = apocalypse != null ? apocalypse.State : 2;
        bool inSave = save != null && save.Inside;
        if (state != 2 || inSave)
        {
            inDialogue = false;
            activeNPC = null;
            if (state == 0 || state == 1)
                customZone = -1;
            if (activeBgSR != null)
                activeBgSR.gameObject.SetActive(false);
            return;
        }

        portalCooldown -= Time.unscaledDeltaTime;

        bool interact = false;
        bool next = false;
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null)
        {
            interact = kb.eKey.wasPressedThisFrame;
            next = interact || kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame;
        }
#else
        interact = Input.GetKeyDown(KeyCode.E);
        next = interact || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return);
#endif

        if (inDialogue)
        {
            if (activeNPC == null || activeNPC.lines == null || lineIndex < 0 || lineIndex >= activeNPC.lines.Length)
            {
                inDialogue = false;
                activeNPC = null;
                return;
            }

            if (game != null)
            {
                game.VelocityX = 0f;
                game.AttackTimer = 0f;
                game.AttackCooldown = 0.2f;
            }

            typeTimer += Time.unscaledDeltaTime * 42f;
            visibleChars = Mathf.Min(activeNPC.lines[lineIndex].text.Length, Mathf.FloorToInt(typeTimer));

            if (next) AdvanceDialogue();
            return;
        }

        // Ограничения и падение в новых локациях
        if (customZone >= 20)
        {
            float baseY = customZone == 20 ? SwampY : (customZone == 21 ? JunkyardY : (customZone == 22 ? AbyssY : ShopY));
            Vector3 p = player.position;
            if (p.y < baseY - 25f)
            {
                // Внешний телепорт (например загрузка сохранения) увёл игрока из доп. зоны
                ExitCustomZoneSilent();
                return;
            }

            if (customZone == 23)
            {
                p.x = Mathf.Clamp(p.x, -9.5f, 13.5f);
                if (p.y < baseY - 4f)
                {
                    p.x = -6.2f;
                    p.y = baseY + 0.25f;
                    if (game != null) game.VelocityY = 0f;
                }
                player.position = p;
            }
            else if (customZone == 22)
            {
                float minX = -4f;
                float maxX = 88f;
                if (BogdanAbyssBosses.Instance != null)
                    BogdanAbyssBosses.Instance.GetPlayerXBounds(out minX, out maxX);

                p.x = Mathf.Clamp(p.x, minX, maxX);
                if (p.y < baseY - 4f)
                {
                    p.x = Mathf.Clamp(p.x, minX + 1f, maxX - 1f);
                    p.y = baseY + 0.25f;
                    if (game != null) game.VelocityY = 0f;
                }
                player.position = p;

                // Восходящие фоновые пузырьки в Затопленной Пучине
                if (Time.timeScale > 0f && cam != null && game != null)
                {
                    abyssBubbleTimer -= Time.deltaTime;
                    if (abyssBubbleTimer <= 0f)
                    {
                        abyssBubbleTimer = Random.Range(0.24f, 0.45f);
                        float bx = cam.transform.position.x + Random.Range(-9f, 9f);
                        float by = AbyssY + Random.Range(0.3f, 6.5f);
                        game.SpawnWaterBubbles(new Vector3(bx, by, 0f), Random.Range(1, 3));
                    }
                }
            }
            else
            {
                p.x = Mathf.Clamp(p.x, -5f, 36f);
                if (p.y < baseY - 4f)
                {
                    p.x = 3f;
                    p.y = baseY + 0.2f;
                    if (game != null) game.VelocityY = 0f;
                }
                player.position = p;
            }
        }

        if (BogdanForge.IsOpen || BogdanCutscenes.IsPlaying || BogdanShop.IsRomanDuelActive || BogdanAbyssBosses.IsCodePanelOpen)
        {
            nearNPC = null;
            nearPortal = null;
            return;
        }

        int room = CurrentRoom();
        nearNPC = null;
        foreach (StoryNPC npc in npcs)
        {
            float npcRadius = (npc.room == 20 && Mathf.Abs(npc.x - 19.2f) < 0.5f) ? 1.55f : 1.8f;
            if (npc.room == room && Mathf.Abs(player.position.x - npc.x) < npcRadius && Mathf.Abs(player.position.y - npc.y) < 1.8f)
            {
                nearNPC = npc;
                break;
            }
        }

        nearPortal = null;
        foreach (Portal pt in portals)
        {
            if (pt.room == room && Mathf.Abs(player.position.x - pt.x) < 1.4f && Mathf.Abs(player.position.y - pt.y) < 1.6f)
            {
                nearPortal = pt;
                break;
            }
        }

        if (interact && portalCooldown <= 0f)
        {
            if (nearNPC != null) StartDialogue(nearNPC);
            else if (nearPortal != null)
            {
                if (nearPortal.targetZone >= 20) EnterCustomZone(nearPortal.targetZone);
                else ExitCustomZone();
            }
        }
    }

    void LateUpdate()
    {
        if (!ready || cam == null || activeBgSR == null) return;

        int state = apocalypse != null ? apocalypse.State : 2;
        bool showBg = customZone >= 20 && state == 2;
        activeBgSR.gameObject.SetActive(showBg);
        if (!showBg) return;

        activeBgSR.sprite = customZone == 20 ? spBgSwamp
            : (customZone == 21 ? spBgJunkyard
            : (customZone == 22 ? spBgAbyss
            : (BogdanShop.Instance != null ? BogdanShop.Instance.ShopBackgroundSprite : null)));
        if (activeBgSR.sprite != null)
        {
            float camH = cam.orthographicSize * 2f;
            float camW = camH * cam.aspect;
            float spH = Mathf.Max(0.1f, activeBgSR.sprite.bounds.size.y);
            float spW = Mathf.Max(0.1f, activeBgSR.sprite.bounds.size.x);
            float scale = Mathf.Max((camH * 1.16f) / spH, (camW * 1.16f) / spW);
            activeBgSR.transform.localScale = new Vector3(scale, scale, 1f);
            activeBgSR.transform.position = new Vector3(cam.transform.position.x, cam.transform.position.y + 0.15f, 0f);
        }
    }

    Texture2D PortraitFor(string key)
    {
        if (key == "okun") return texOkun;
        if (key == "blind") return texBlind;
        if (key == "herald") return texHerald;
        return texBogdan;
    }

    void OnGUI()
    {
        if (!ready || (apocalypse != null && apocalypse.State != 2) || (save != null && save.Inside) || BogdanCutscenes.IsPlaying) return;

        int oldDepth = GUI.depth;
        GUI.depth = -250;

        // Название новой локации + ХП и золото (единая пиксельная тема)
        if (customZone >= 20)
        {
            if (expansion != null && !expansion.enabled)
            {
                int hp = expansion.HP;
                int maxHP = BogdanHollowCombat.Instance != null ? BogdanHollowCombat.Instance.GetMaxPlayerHP() : 5;
                BogdanUITheme.DrawPlayerHPBar(18f, 16f, 192f, 26f, hp, maxHP);
                BogdanUITheme.DrawGoldBadge(18f, 46f, expansion.Coins);
            }

            Color zoneColor = customZone == 22 ? new Color(0.62f, 0.94f, 1f)
                : (customZone == 23 ? new Color(1f, 0.86f, 0.48f) : new Color(0.92f, 0.85f, 0.7f));
            string zoneTitle = customZone == 20 ? "ПРОКЛЯТЫЕ ТОПИ"
                : (customZone == 21 ? "СВАЛКА ПРАВИЛ"
                : (customZone == 22 ? "ЗАТОПЛЕННАЯ ПУЧИНА" : "ЛАВКА МЕЖДУ МИРАМИ"));
            BogdanUITheme.DrawZoneTag(zoneTitle, zoneColor);
        }

        // Подсказка [E]
        if (!inDialogue && !BogdanForge.IsOpen && !BogdanShop.IsRomanDuelActive && !BogdanAbyssBosses.IsCodePanelOpen && (nearNPC != null || nearPortal != null))
        {
            string txt = nearNPC != null ? "[E] ПОГОВОРИТЬ: " + nearNPC.name : "[E] " + nearPortal.label;
            BogdanUITheme.DrawPromptBanner(txt, 118f);
        }

        // Диалоговое окно с портретом говорящего в едином пиксельном dark-fantasy стиле
        if (inDialogue && activeNPC != null && activeNPC.lines != null &&
            lineIndex >= 0 && lineIndex < activeNPC.lines.Length)
        {
            DialogueLine line = activeNPC.lines[lineIndex];
            float boxW = Mathf.Min(780f, Screen.width - 40f);
            float boxH = 160f;
            float x = (Screen.width - boxW) * 0.5f;
            float y = Screen.height - boxH - 22f;

            BogdanUITheme.DrawPanel(new Rect(x, y, boxW, boxH));

            // Окошко портрета слева
            float pSize = 122f;
            float px = x + 18f;
            float py = y + 19f;
            BogdanUITheme.DrawBadge(new Rect(px - 4f, py - 4f, pSize + 8f, pSize + 8f));

            Texture2D port = PortraitFor(line.portraitKey);
            Color prev = GUI.color;
            GUI.color = Color.white;
            if (port != null)
                GUI.DrawTexture(new Rect(px, py, pSize, pSize), port, ScaleMode.ScaleToFit);
            GUI.color = prev;

            // Имя и текст пиксельным шрифтом с тенью
            float tx = px + pSize + 20f;
            float tw = boxW - pSize - 56f;

            BogdanUITheme.DrawOutlinedText(
                new Rect(tx, y + 14f, tw, 28f),
                line.speaker,
                15,
                new Color(0.98f, 0.82f, 0.48f),
                TextAnchor.UpperLeft,
                true,
                false
            );

            string shown = line.text.Substring(0, Mathf.Clamp(visibleChars, 0, line.text.Length));
            BogdanUITheme.DrawOutlinedText(
                new Rect(tx, y + 46f, tw, 78f),
                shown,
                14,
                new Color(0.93f, 0.91f, 0.86f),
                TextAnchor.UpperLeft,
                false,
                true
            );

            BogdanUITheme.DrawOutlinedText(
                new Rect(tx, y + boxH - 30f, tw, 22f),
                "[SPACE / E] — далее",
                11,
                new Color(0.75f, 0.72f, 0.64f),
                TextAnchor.LowerRight,
                false,
                false
            );
        }

        GUI.depth = oldDepth;
    }
}