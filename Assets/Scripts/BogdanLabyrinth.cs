using UnityEngine;
using System.Collections;
using System.Collections.Generic;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Многолокационный лабиринт в стиле Метроидвании (Hollow Knight / Dead Cells):
/// - 2–3 этажа платформ, верхние балки, шахты подъёма и секретные ниши с сундуками в ключевых зонах;
/// - вертикальные и горизонтальные переходы-петли между биомами (Хутор ↔ Лес ↔ Цитадель ↔ Топи ↔ Пучина ↔ Катакомбы ↔ Шахты ↔ Свалка ↔ Колокольня);
/// - рычаги шорткатов и запечатанные преграды (с сохранением в OSTRIE_LABYRINTH_V1);
/// - графическая сетка-карта лабиринта для [TAB] с иконками Синей комнаты, Кузницы Билли, Лавки и боссов.
/// </summary>
[DefaultExecutionOrder(1465)]
public class BogdanLabyrinth : MonoBehaviour
{
    public static BogdanLabyrinth Instance { get; private set; }

    const string SaveKey = "OSTRIE_LABYRINTH_V1";
    const float SwampY = 420f;
    const float JunkyardY = 460f;
    const float AbyssY = 520f;
    const float AbyssWaterTopY = 532.5f;

    OstrieGenerator game;
    BogdanExpansion expansion;
    BogdanAdventure adventure;
    BogdanApocalypse apocalypse;
    BogdanSaveRoom save;
    BogdanStoryAndZones story;

    Transform player;
    List<Rect> platforms;
    Sprite pixel;
    Sprite spTile;
    Sprite spChestClosed;
    Sprite spChestOpen;
    Sprite spLeverOff;
    Sprite spLeverOn;
    Sprite spGateLocked;
    Sprite spGateOpen;

    bool ready;
    float interactCD;
    string labNotice = "";
    float labNoticeTimer;

    // Прогресс метроидвании (сохраняется в OSTRIE_LABYRINTH_V1)
    int visitedRoomsMask = 1; // room 0 посещена со старта
    int openedChestsMask;
    bool shortcutSwampVillage;   // Рычаг #1 в Проклятых Топях -> открывает короткий путь к Синей комнате Хутора
    bool shortcutJunkyardTower;  // Рычаг #2 в Свалке Правил -> открывает петлю в Колокольню / Шахты

    [System.Serializable]
    class LabyrinthSaveData
    {
        public int visitedMask;
        public int chestsMask;
        public bool shortcutSwampVillage;
        public bool shortcutJunkyardTower;
    }

    class SecretChest
    {
        public int id;
        public int room;
        public float x, y;
        public int gold;
        public int xp;
        public string relicName;
        public SpriteRenderer sr;
    }

    class ShortcutLever
    {
        public int id; // 0 = Swamp->Village, 1 = Junkyard->Tower
        public int room;
        public float x, y;
        public string label;
        public string openedMessage;
        public SpriteRenderer sr;
    }

    enum GateRequirement { None, ShortcutSwampVillage, ShortcutJunkyardTower, SirVelvetDefeated, MegalodonDefeated }

    class LabPassage
    {
        public int fromRoom;
        public float x, y;
        public int toRoom;
        public float destX, destY;
        public string label;
        public GateRequirement req;
        public string lockedHint;
        public SpriteRenderer sr;
    }

    readonly List<SecretChest> chests = new List<SecretChest>();
    readonly List<ShortcutLever> levers = new List<ShortcutLever>();
    readonly List<LabPassage> passages = new List<LabPassage>();

    SecretChest nearChest;
    ShortcutLever nearLever;
    LabPassage nearPassage;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (FindFirstObjectByType<BogdanLabyrinth>() == null)
            new GameObject("BOGDAN - Metroidvania Labyrinth").AddComponent<BogdanLabyrinth>();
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
            story = BogdanStoryAndZones.Instance != null ? BogdanStoryAndZones.Instance : FindFirstObjectByType<BogdanStoryAndZones>();

            if (game != null && expansion != null && adventure != null &&
                apocalypse != null && save != null && story != null &&
                apocalypse.Ready && game.Player != null && game.Platforms != null)
                break;

            yield return null;
        }

        // Ждём 1 кадр, чтобы BogdanStoryAndZones закончил строить базовые полы
        yield return null;

        player = game.Player;
        platforms = game.Platforms;

        CreatePixelSprites();
        BuildRoomIsolationBoundaries();
        BuildMultiLevelGeometry();
        BuildChestsLeversAndPassages();

        SyncRoomBoundsFor(CurrentRoom());
        ready = true;
    }

    public void SetTransitionCooldown(float seconds)
    {
        interactCD = Mathf.Max(interactCD, seconds);
    }

    public static float GetRoomFloorY(int room)
    {
        switch (room)
        {
            case 0: return 0f;
            case 1: return 16f;
            case 2: return 32f;
            case 3: return 48f;
            case 4: return 68f;
            case 5: return 100f;
            case 7: return 212f;
            case 8: return 240f;
            case 9: return 268f;
            case 10: return 296f;
            case 11: return 324f;
            case 12: return 352f;
            case 13: return 380f;
            case 20: return SwampY;
            case 21: return JunkyardY;
            case 22: return AbyssY;
            case 23: return BogdanShop.ShopY;
            default: return 0f;
        }
    }

    public static void GetRoomBounds(int room, out float minX, out float maxX, out float floorY, out float ceilingY)
    {
        floorY = GetRoomFloorY(room);
        minX = -8f;
        maxX = 44f;
        ceilingY = floorY + 14.2f;

        if (room == 4) ceilingY = 86.0f;
        else if (room == 5) ceilingY = 122.0f;
        else if (room >= 7 && room <= 13) ceilingY = floorY + 18.0f;
        else if (room == 20 || room == 21) { minX = -5f; maxX = 36f; ceilingY = floorY + 15.0f; }
        else if (room == 22) { minX = -4f; maxX = 88f; ceilingY = AbyssY + 21.0f; }
        else if (room == 23) { minX = -9.5f; maxX = 13.5f; ceilingY = BogdanShop.ShopY + 13.0f; }
    }

    public static void SyncRoomBoundsFor(int room)
    {
        if (OstrieGenerator.Instance == null) return;
        if (room < 0)
        {
            OstrieGenerator.Instance.RoomBoundsActive = false;
            return;
        }
        GetRoomBounds(room, out float minX, out float maxX, out float floorY, out float ceilingY);
        OstrieGenerator.Instance.MinWorldX = minX;
        OstrieGenerator.Instance.MaxWorldX = maxX;
        OstrieGenerator.Instance.RoomFloorY = floorY;
        OstrieGenerator.Instance.RoomCeilingY = ceilingY;
        OstrieGenerator.Instance.RoomBoundsActive = true;
    }

    void BuildRoomIsolationBoundaries()
    {
        Transform boundsRoot = new GameObject("Labyrinth Room Isolation Bounds").transform;
        int[] allRooms = { 0, 1, 2, 3, 4, 5, 7, 8, 9, 10, 11, 12, 13, 20, 21, 22, 23 };

        foreach (int r in allRooms)
        {
            GetRoomBounds(r, out float minX, out float maxX, out float floorY, out float ceilingY);
            float w = (maxX - minX) + 24f;
            float cx = (minX + maxX) * 0.5f;
            float h = (ceilingY - floorY) + 8f;
            float cy = (floorY + ceilingY) * 0.5f;

            // Сплошной непробиваемый пол для кастомной физики платформ (убирает падение сквозь этажи!)
            platforms.Add(new Rect(minX - 12f, floorY - 6f, w, 6f));

            // Реальные BoxCollider2D: сплошной пол, потолок и левая/правая стены
            GameObject box = new GameObject("RoomBounds_" + r);
            box.transform.SetParent(boundsRoot, false);

            BoxCollider2D floorCol = box.AddComponent<BoxCollider2D>();
            floorCol.offset = new Vector2(cx, floorY - 3f);
            floorCol.size = new Vector2(w, 6f);

            BoxCollider2D ceilCol = box.AddComponent<BoxCollider2D>();
            ceilCol.offset = new Vector2(cx, ceilingY + 2f);
            ceilCol.size = new Vector2(w, 4f);

            BoxCollider2D leftCol = box.AddComponent<BoxCollider2D>();
            leftCol.offset = new Vector2(minX - 2f, cy);
            leftCol.size = new Vector2(4f, h);

            BoxCollider2D rightCol = box.AddComponent<BoxCollider2D>();
            rightCol.offset = new Vector2(maxX + 2f, cy);
            rightCol.size = new Vector2(4f, h);
        }
    }

    // ---------------------------------------------------------
    // ПИКСЕЛЬНЫЕ СПРАЙТЫ (FilterMode.Point)
    // ---------------------------------------------------------

    void CreatePixelSprites()
    {
        Texture2D pt = new Texture2D(1, 1);
        pt.SetPixel(0, 0, Color.white);
        pt.filterMode = FilterMode.Point;
        pt.Apply();
        pixel = Sprite.Create(pt, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);

        Texture2D tileTex = Resources.Load<Texture2D>("DeadCellsArt/platform_tile");
        if (tileTex != null)
        {
            tileTex.filterMode = FilterMode.Point;
            spTile = Sprite.Create(tileTex, new Rect(0, 0, tileTex.width, tileTex.height), new Vector2(0.5f, 0.72f), Mathf.Max(16f, tileTex.height / 0.95f));
        }

        spChestClosed = MakeChestSprite(false);
        spChestOpen = MakeChestSprite(true);
        spLeverOff = MakeLeverSprite(false);
        spLeverOn = MakeLeverSprite(true);
        spGateLocked = MakeGateSprite(true);
        spGateOpen = MakeGateSprite(false);
    }

    Sprite MakeChestSprite(bool open)
    {
        const int w = 24, h = 18;
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.filterMode = FilterMode.Point;
        Color clear = Color.clear;
        Color wood = new Color(0.45f, 0.27f, 0.14f, 1f);
        Color woodDark = new Color(0.28f, 0.16f, 0.08f, 1f);
        Color gold = new Color(0.95f, 0.78f, 0.28f, 1f);
        Color glow = new Color(1f, 0.94f, 0.56f, 1f);
        Color outline = new Color(0.08f, 0.06f, 0.09f, 1f);

        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                t.SetPixel(x, y, clear);

        for (int y = 1; y <= 13; y++)
        {
            for (int x = 2; x <= 21; x++)
            {
                bool border = x == 2 || x == 21 || y == 1 || y == 13;
                if (border) t.SetPixel(x, y, outline);
                else if (y == 8 || x == 5 || x == 18) t.SetPixel(x, y, gold);
                else if (open && y >= 9) t.SetPixel(x, y, glow);
                else t.SetPixel(x, y, y < 5 ? woodDark : wood);
            }
        }
        // Замок по центру
        for (int y = 6; y <= 9; y++)
            for (int x = 10; x <= 13; x++)
                t.SetPixel(x, y, gold);
        if (open)
        {
            for (int y = 13; y <= 16; y++)
                for (int x = 3; x <= 20; x++)
                    t.SetPixel(x, y, y == 16 || x == 3 || x == 20 ? outline : woodDark);
        }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.05f), 20f);
    }

    Sprite MakeLeverSprite(bool active)
    {
        const int w = 20, h = 24;
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.filterMode = FilterMode.Point;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                t.SetPixel(x, y, Color.clear);

        Color baseCol = new Color(0.32f, 0.34f, 0.40f, 1f);
        Color metal = new Color(0.75f, 0.78f, 0.84f, 1f);
        Color knob = active ? new Color(0.32f, 0.96f, 0.56f, 1f) : new Color(0.96f, 0.34f, 0.28f, 1f);
        Color outCol = new Color(0.08f, 0.07f, 0.10f, 1f);

        for (int y = 1; y <= 5; y++)
            for (int x = 4; x <= 15; x++)
                t.SetPixel(x, y, (y == 1 || y == 5 || x == 4 || x == 15) ? outCol : baseCol);

        for (int i = 0; i < 12; i++)
        {
            int px = active ? (10 + i / 2) : (10 - i / 2);
            int py = 6 + i;
            if (px >= 1 && px < w - 1 && py < h - 2)
            {
                t.SetPixel(px, py, metal);
                t.SetPixel(px + 1, py, outCol);
            }
        }
        int kx = active ? 15 : 4;
        for (int dy = -2; dy <= 2; dy++)
            for (int dx = -2; dx <= 2; dx++)
                if (kx + dx >= 0 && kx + dx < w && 18 + dy >= 0 && 18 + dy < h)
                    t.SetPixel(kx + dx, 18 + dy, (Mathf.Abs(dx) == 2 || Mathf.Abs(dy) == 2) ? outCol : knob);

        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.04f), 20f);
    }

    Sprite MakeGateSprite(bool locked)
    {
        const int w = 28, h = 44;
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.filterMode = FilterMode.Point;
        Color stone = new Color(0.24f, 0.25f, 0.32f, 1f);
        Color stoneHi = new Color(0.42f, 0.44f, 0.52f, 1f);
        Color core = locked ? new Color(0.52f, 0.14f, 0.18f, 0.85f) : new Color(0.18f, 0.74f, 0.72f, 0.82f);
        Color rune = locked ? new Color(1f, 0.36f, 0.30f, 1f) : new Color(0.65f, 1f, 0.92f, 1f);
        Color outCol = new Color(0.06f, 0.05f, 0.09f, 1f);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                bool arch = x < 4 || x >= w - 4 || y >= h - 5;
                if (arch)
                {
                    bool edge = x == 0 || x == w - 1 || y == 0 || y == h - 1 || x == 3 || x == w - 4 || y == h - 5;
                    t.SetPixel(x, y, edge ? outCol : ((x + y) % 5 == 0 ? stoneHi : stone));
                }
                else
                {
                    bool bar = locked && (x % 5 == 0 || y == 22);
                    t.SetPixel(x, y, bar ? rune : core);
                }
            }
        }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, w, h), new Vector2(0.5f, 0.02f), 16f);
    }

    // ---------------------------------------------------------
    // 1. МНОГОУРОВНЕВАЯ ГЕОМЕТРИЯ ЛАБИРИНТА (2–3 ЭТАЖА + ШАХТЫ)
    // ---------------------------------------------------------

    void AddLabPlatform(float x, float y, float w, Color tint)
    {
        platforms.Add(new Rect(x - w * 0.5f, y - 0.55f, w, 0.55f));

        if (spTile != null)
        {
            GameObject holder = new GameObject("LabPlatform");
            holder.transform.position = new Vector3(x, y, 0f);
            float tileW = Mathf.Max(0.8f, spTile.bounds.size.x);
            int count = Mathf.Clamp(Mathf.CeilToInt(w / tileW), 1, 30);
            float step = w / count;
            float sx = step / tileW * 1.04f;
            float startX = -w * 0.5f + step * 0.5f;

            for (int i = 0; i < count; i++)
            {
                GameObject seg = new GameObject("Tile");
                seg.transform.SetParent(holder.transform, false);
                seg.transform.localPosition = new Vector3(startX + i * step, 0.04f, 0f);
                seg.transform.localScale = new Vector3(sx, 0.82f, 1f);
                SpriteRenderer sr = seg.AddComponent<SpriteRenderer>();
                sr.sprite = spTile;
                sr.color = Color.Lerp(Color.white, tint, 0.42f);
                sr.sortingOrder = 5;
            }
        }
        else
        {
            GameObject go = new GameObject("LabPlatformFallback");
            go.transform.position = new Vector3(x, y - 0.28f, 0f);
            go.transform.localScale = new Vector3(w, 0.55f, 1f);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = pixel;
            sr.color = tint;
            sr.sortingOrder = 5;
        }
    }

    void BuildMultiLevelGeometry()
    {
        // Сгоревший Хутор (room 0, y = 0): 2-й и 3-й этажи балок (не мешают Вестнику x=18 и Синей комнате x=2)
        Color cVillage = new Color(0.55f, 0.44f, 0.36f);
        AddLabPlatform(12.2f, 4.4f, 4.0f, cVillage);
        AddLabPlatform(16.0f, 6.2f, 4.6f, cVillage); // Секретный тайник + подъём в Лес
        AddLabPlatform(23.5f, 3.8f, 3.8f, cVillage);

        // Проклятый Лес (room 1, y = 16): 2–3 яруса ветвей и вертикальная шахта к Цитадели
        Color cForest = new Color(0.32f, 0.52f, 0.42f);
        AddLabPlatform(11.5f, 18.8f, 4.0f, cForest);
        AddLabPlatform(18.0f, 21.2f, 4.6f, cForest);
        AddLabPlatform(24.5f, 23.6f, 5.2f, cForest); // Верхний переход в Цитадель
        AddLabPlatform(30.5f, 23.6f, 4.0f, cForest); // Секретный сундук на вершине крон

        // Цитадель (room 2, y = 32): верхние балки и тайник
        Color cCitadel = new Color(0.45f, 0.40f, 0.58f);
        AddLabPlatform(10.0f, 35.0f, 4.4f, cCitadel);
        AddLabPlatform(15.5f, 37.6f, 4.2f, cCitadel);
        AddLabPlatform(21.0f, 37.6f, 4.4f, cCitadel); // Секретный сундук с реликвией

        // Проклятые Топи (room 20, y = 420): 2–3 этажа над кузницей (Билли на x=23, горн x=25.8 — чистый пол!)
        Color cSwamp = new Color(0.24f, 0.42f, 0.34f);
        AddLabPlatform(4.8f, SwampY + 3.2f, 4.4f, cSwamp);
        AddLabPlatform(4.8f, SwampY + 5.8f, 5.0f, cSwamp); // Рычаг шортката к Хутору / Синей комнате!
        AddLabPlatform(11.0f, SwampY + 5.2f, 3.8f, cSwamp);
        AddLabPlatform(15.8f, SwampY + 7.4f, 4.6f, cSwamp); // Верхний тайник над Топями
        AddLabPlatform(32.5f, SwampY + 4.4f, 4.2f, cSwamp);

        // Свалка Правил (room 21, y = 460): 3 яруса обломков (Слепой на x=24 — не перекрыт)
        Color cJunk = new Color(0.32f, 0.38f, 0.50f);
        AddLabPlatform(12.5f, JunkyardY + 4.2f, 4.0f, cJunk);
        AddLabPlatform(17.5f, JunkyardY + 6.4f, 4.8f, cJunk); // Рычаг шортката к Колокольне
        AddLabPlatform(25.0f, JunkyardY + 5.6f, 4.2f, cJunk);
        AddLabPlatform(31.5f, JunkyardY + 6.4f, 4.4f, cJunk); // Секретный сундук реликвии

        // Затопленная Пучина (room 22, y = 520): верхняя сухая пещера над входом
        Color cAbyss = new Color(0.20f, 0.46f, 0.54f);
        AddLabPlatform(10.5f, AbyssY + 14.5f, 4.8f, cAbyss); // Секретная верхняя пещера над водой

        // Катакомбы Апостолов (room 7, y = 212): верхние балки и тайник
        Color cCata = new Color(0.55f, 0.28f, 0.32f);
        AddLabPlatform(9.5f, 215.6f, 4.2f, cCata);
        AddLabPlatform(15.0f, 218.2f, 4.4f, cCata);
        AddLabPlatform(20.5f, 218.2f, 4.2f, cCata); // Секретный сундук в Катакомбах
    }

    // ---------------------------------------------------------
    // 2. СУНДУКИ, РЫЧАГИ ШОРТКАТОВ И ПЕРЕХОДЫ-ПЕТЛИ
    // ---------------------------------------------------------

    void AddChest(int id, int room, float x, float y, int gold, int xp, string relicName)
    {
        GameObject go = new GameObject("Secret Chest " + id);
        go.transform.position = new Vector3(x, y, 0f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = spChestClosed;
        sr.sortingOrder = 15;
        chests.Add(new SecretChest { id = id, room = room, x = x, y = y, gold = gold, xp = xp, relicName = relicName, sr = sr });
    }

    void AddLever(int id, int room, float x, float y, string label, string openedMsg)
    {
        GameObject go = new GameObject("Shortcut Lever " + id);
        go.transform.position = new Vector3(x, y, 0f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = spLeverOff;
        sr.sortingOrder = 15;
        levers.Add(new ShortcutLever { id = id, room = room, x = x, y = y, label = label, openedMessage = openedMsg, sr = sr });
    }

    void AddPassage(int fromRoom, float x, float y, int toRoom, float destX, float destY, string label, GateRequirement req, string lockedHint)
    {
        GameObject go = new GameObject("Lab Passage " + fromRoom + "->" + toRoom);
        go.transform.position = new Vector3(x, y, 0f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = req == GateRequirement.None ? spGateOpen : spGateLocked;
        sr.sortingOrder = 10;
        passages.Add(new LabPassage
        {
            fromRoom = fromRoom, x = x, y = y,
            toRoom = toRoom, destX = destX, destY = destY,
            label = label, req = req, lockedHint = lockedHint, sr = sr
        });
    }

    void BuildChestsLeversAndPassages()
    {
        // Секретные сундуки на верхних этажах лабиринта
        AddChest(0, 0,  16.2f, 6.2f,            30, 35, "МЕШОЧЕК ХУТОРЯНИНА");
        AddChest(1, 1,  30.5f, 23.6f,           35, 40, "ЛЕСНОЙ ТАЛИСМАН");
        AddChest(2, 2,  21.0f, 37.6f,           45, 50, "ЗОЛОТО СТРАЖИ");
        AddChest(3, 20, 15.8f, SwampY + 7.4f,   40, 45, "СЛИТОК БИЛЛИ");
        AddChest(4, 21, 31.5f, JunkyardY + 6.4f,50, 60, "РЕЛИКВИЯ СВАЛКИ");
        AddChest(5, 22, 10.5f, AbyssY + 14.5f,  45, 55, "ЖЕМЧУЖИНА ПУЧИНЫ");
        AddChest(6, 7,  20.5f, 218.2f,          50, 60, "ЧАША КАТАКОМБ");

        // 2 рычага шорткатов метроидвании
        AddLever(0, 20, 4.2f, SwampY + 5.8f, "РЫЧАГ ШОРТКАТА К ХУТОРУ", "ОТКРЫТ КОРОТКИЙ ПУТЬ: ТОПИ ↔ СИНЯЯ КОМНАТА ХУТОРА!");
        AddLever(1, 21, 17.5f, JunkyardY + 6.4f, "РЫЧАГ ШОРТКАТА К КОЛОКОЛЬНЕ", "ОТКРЫТ КОРОТКИЙ ПУТЬ: СВАЛКА ПРАВИЛ ↔ КОЛОКОЛЬНЯ!");

        // Перекрёстки, вертикальные шахты и петли между локациями:
        // 1. Хутор (верхняя балка) ↑↓ Проклятый Лес
        AddPassage(0,  12.2f, 4.4f,  1,  11.5f, 16.0f, "ПОДНЯТЬСЯ В ПРОКЛЯТЫЙ ЛЕС", GateRequirement.None, "");
        AddPassage(1,  11.5f, 16.0f, 0,  12.2f, 4.6f,  "СПУСТИТЬСЯ НА ХУТОР", GateRequirement.None, "");

        // 2. Шорткат #1: Хутор (возле Синей комнаты) ↔ Проклятые Топи (открывается рычагом сверху в Топях!)
        AddPassage(0,  5.4f,  0.0f,  20, 4.5f,  SwampY, "ШОРТКАТ: ПРОКЛЯТЫЕ ТОПИ", GateRequirement.ShortcutSwampVillage, "ЗАПЕРТО С ОБРАТНОЙ СТОРОНЫ (РЫЧАГ В ПРОКЛЯТЫХ ТОПЯХ)");
        AddPassage(20, 4.5f,  SwampY, 0, 5.4f,  0.0f,   "ШОРТКАТ: СИНЯЯ КОМНАТА ХУТОРА", GateRequirement.ShortcutSwampVillage, "АКТИВИРУЙТЕ РЫЧАГ НА ВЕРХНЕМ ЯРУСЕ ТОПЕЙ");

        // 3. Проклятый Лес (верхняя ветвь) ↑↓ Цитадель (открывается после победы над Сиром Вельветом)
        AddPassage(1,  24.5f, 23.6f, 2,  24.0f, 32.0f, "ПОДНЯТЬСЯ В ЦИТАДЕЛЬ", GateRequirement.SirVelvetDefeated, "ПЕЧАТЬ РЫЦАРЯ — ПОБЕДИТЕ СИРА ВЕЛЬВЕТА");
        AddPassage(2,  24.0f, 32.0f, 1,  24.5f, 23.8f, "СПУСТИТЬСЯ В ПРОКЛЯТЫЙ ЛЕС", GateRequirement.None, "");

        // 4. Проклятые Топи ↓↑ Затопленная Пучина (вертикальная петля Топи ↔ Пучина)
        AddPassage(20, 33.2f, SwampY, 22, 3.2f, AbyssWaterTopY + 0.45f, "СПУСТИТЬСЯ В ЗАТОПЛЕННУЮ ПУЧИНУ", GateRequirement.None, "");
        AddPassage(22, 3.2f, AbyssWaterTopY + 0.35f, 20, 33.2f, SwampY, "ПОДНЯТЬСЯ В ПРОКЛЯТЫЕ ТОПИ", GateRequirement.None, "");

        // 5. Проклятые Топи → Катакомбы Апостолов (room 7) и обратно (печать Сира Вельвета)
        AddPassage(20, 35.5f, SwampY, 7,  3.8f, 212.0f, "ВРАТА В КАТАКОМБЫ АПОСТОЛОВ", GateRequirement.SirVelvetDefeated, "ЗАПЕЧАТАНО — ПОБЕДИТЕ СИРА ВЕЛЬВЕТА");
        AddPassage(7,  3.8f,  212.0f, 20, 34.8f, SwampY, "ВЕРНУТЬСЯ В ПРОКЛЯТЫЕ ТОПИ", GateRequirement.None, "");

        // 6. Цитадель ↔ Проклятые Топи (боковая петля)
        AddPassage(2,  4.8f,  32.0f, 20, 8.0f, SwampY, "ПРОХОД В ПРОКЛЯТЫЕ ТОПИ", GateRequirement.None, "");

        // 7. Затопленная Пучина (за Мегалодоном) ↑ Катакомбы Апостолов (открывается после победы над Мегалодоном!)
        AddPassage(22, 51.0f, AbyssY + 3.0f, 7, 15.0f, 212.0f, "ПОДЪЁМ В КАТАКОМБЫ АПОСТОЛОВ", GateRequirement.MegalodonDefeated, "ЗАПЕЧАТАНО — ПОБЕДИТЕ МЕГАЛОДОНА");

        // 8. Шорткат #2: Свалка Правил ↔ Колокольня (открывается рычагом в Свалке Правил)
        AddPassage(21, 34.5f, JunkyardY, 5, 10.0f, 100.0f, "ШОРТКАТ: КОЛОКОЛЬНЯ", GateRequirement.ShortcutJunkyardTower, "АКТИВИРУЙТЕ РЫЧАГ НА ВЕРХНЕМ ЯРУСЕ СВАЛКИ");
        AddPassage(5,  10.0f, 100.0f, 21, 34.0f, JunkyardY, "ШОРТКАТ: СВАЛКА ПРАВИЛ", GateRequirement.ShortcutJunkyardTower, "ЗАПЕРТО С ОБРАТНОЙ СТОРОНЫ (РЫЧАГ В СВАЛКЕ ПРАВИЛ)");
    }

    bool IsPassageUnlocked(LabPassage p)
    {
        switch (p.req)
        {
            case GateRequirement.None: return true;
            case GateRequirement.ShortcutSwampVillage: return shortcutSwampVillage;
            case GateRequirement.ShortcutJunkyardTower: return shortcutJunkyardTower;
            case GateRequirement.SirVelvetDefeated: return game != null && game.KnightDead;
            case GateRequirement.MegalodonDefeated: return BogdanAbyssBosses.Instance != null && BogdanAbyssBosses.Instance.MegalodonDefeated;
            default: return true;
        }
    }

    int CurrentRoom()
    {
        if (story != null && story.CustomZone >= 20) return story.CustomZone;
        if (save != null && save.Inside) return -1;
        if (adventure != null) return adventure.CurrentRoomPublic();
        return expansion != null ? expansion.Zone : 0;
    }

    public void MarkRoomVisited(int room)
    {
        int bit = RoomToBit(room);
        if (bit >= 0)
            visitedRoomsMask |= (1 << bit);
    }

    public bool IsRoomVisited(int room)
    {
        int bit = RoomToBit(room);
        return bit >= 0 && (visitedRoomsMask & (1 << bit)) != 0;
    }

    int RoomToBit(int room)
    {
        switch (room)
        {
            case 0: return 0;   // Сгоревший Хутор
            case 1: return 1;   // Проклятый Лес
            case 2: return 2;   // Цитадель
            case 3: return 3;   // Казино
            case 4: return 4;   // Старые Шахты
            case 5: return 5;   // Колокольня
            case 7: return 6;   // Катакомбы Апостолов
            case 20: return 7;  // Проклятые Топи (Кузница Билли)
            case 21: return 8;  // Свалка Правил
            case 22: return 9;  // Затопленная Пучина
            case 23: return 10; // Лавка между мирами
            default: return (room >= 8 && room <= 13) ? (11 + (room - 8)) : -1;
        }
    }

    void UsePassage(LabPassage p)
    {
        if (p == null) return;
        int cur = CurrentRoom();
        if (story != null)
            story.SanitizeTransitionState(false);

        if (p.toRoom >= 20)
        {
            if (story != null)
            {
                int safeBackRoom = (cur >= 0 && cur < 20) ? cur : 0;
                float safeBackY = (cur >= 0 && cur < 20) ? player.position.y : GetRoomFloorY(safeBackRoom);
                float safeBackX = (cur >= 0 && cur < 20) ? player.position.x : 10f;
                story.EnterCustomZoneAt(p.toRoom, p.destX, p.destY, safeBackRoom, safeBackX, safeBackY);
            }
        }
        else
        {
            if (story != null && story.CustomZone >= 20)
                story.ExitCustomZoneSilent();
            if (adventure != null)
            {
                adventure.enabled = true;
                adventure.PublicTravel(p.toRoom, p.destX, p.destY);
            }
            SyncRoomBoundsFor(p.toRoom);
            if (save != null && player != null)
                save.SyncLastState(player.position, p.toRoom);
        }

        MarkRoomVisited(p.toRoom);
        SetTransitionCooldown(0.65f);
    }

    // ---------------------------------------------------------
    // СОХРАНЕНИЕ / ЗАГРУЗКА / СБРОС (OSTRIE_LABYRINTH_V1)
    // ---------------------------------------------------------

    public void SaveLabyrinthState()
    {
        LabyrinthSaveData data = new LabyrinthSaveData
        {
            visitedMask = visitedRoomsMask,
            chestsMask = openedChestsMask,
            shortcutSwampVillage = shortcutSwampVillage,
            shortcutJunkyardTower = shortcutJunkyardTower
        };
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
    }

    public void LoadLabyrinthState()
    {
        ResetLabyrinthState(false);
        if (!PlayerPrefs.HasKey(SaveKey))
            return;

        try
        {
            LabyrinthSaveData data = JsonUtility.FromJson<LabyrinthSaveData>(PlayerPrefs.GetString(SaveKey));
            if (data != null)
            {
                visitedRoomsMask = data.visitedMask | 1;
                openedChestsMask = data.chestsMask;
                shortcutSwampVillage = data.shortcutSwampVillage;
                shortcutJunkyardTower = data.shortcutJunkyardTower;
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[BogdanLabyrinth] Damaged labyrinth save: " + ex.Message);
        }
        RefreshVisualStates();
    }

    public void ResetLabyrinthState(bool clearPref = false)
    {
        visitedRoomsMask = 1;
        openedChestsMask = 0;
        shortcutSwampVillage = false;
        shortcutJunkyardTower = false;
        RefreshVisualStates();

        if (clearPref && PlayerPrefs.HasKey(SaveKey))
        {
            PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.Save();
        }
    }

    void RefreshVisualStates()
    {
        foreach (SecretChest c in chests)
        {
            if (c.sr != null)
                c.sr.sprite = ((openedChestsMask & (1 << c.id)) != 0) ? spChestOpen : spChestClosed;
        }
        foreach (ShortcutLever l in levers)
        {
            bool on = l.id == 0 ? shortcutSwampVillage : shortcutJunkyardTower;
            if (l.sr != null) l.sr.sprite = on ? spLeverOn : spLeverOff;
        }
        foreach (LabPassage p in passages)
        {
            if (p.sr != null) p.sr.sprite = IsPassageUnlocked(p) ? spGateOpen : spGateLocked;
        }
    }

    void ShowNotice(string text, float dur = 2.6f)
    {
        labNotice = text;
        labNoticeTimer = dur;
    }

    // ---------------------------------------------------------
    // ОБНОВЛЕНИЕ
    // ---------------------------------------------------------

    void Update()
    {
        if (!ready || player == null) return;

        float udt = Time.unscaledDeltaTime;
        if (labNoticeTimer > 0f) labNoticeTimer -= udt;
        if (interactCD > 0f) interactCD -= udt;

        int state = apocalypse != null ? apocalypse.State : 2;
        if (state != 2 || (save != null && save.Inside) || BogdanCutscenes.IsPlaying || BogdanStoryAndZones.IsInDialogue || BogdanForge.IsOpen || BogdanShop.IsRomanDuelActive || BogdanAbyssBosses.IsCodePanelOpen)
        {
            nearChest = null;
            nearLever = null;
            nearPassage = null;
            return;
        }

        int room = CurrentRoom();
        MarkRoomVisited(room);
        SyncRoomBoundsFor(room);

        // Обновляем спрайты ворот в текущей комнате (например, сразу после победы над Вельветом / Мегалодоном)
        foreach (LabPassage p in passages)
        {
            if (p.fromRoom == room && p.sr != null)
            {
                Sprite desired = IsPassageUnlocked(p) ? spGateOpen : spGateLocked;
                if (p.sr.sprite != desired) p.sr.sprite = desired;
            }
        }

        nearChest = null;
        foreach (SecretChest c in chests)
        {
            if (c.room == room && (openedChestsMask & (1 << c.id)) == 0 &&
                Mathf.Abs(player.position.x - c.x) < 1.35f && Mathf.Abs(player.position.y - c.y) < 1.5f)
            {
                nearChest = c;
                break;
            }
        }

        nearLever = null;
        if (nearChest == null)
        {
            foreach (ShortcutLever l in levers)
            {
                bool on = l.id == 0 ? shortcutSwampVillage : shortcutJunkyardTower;
                if (l.room == room && !on &&
                    Mathf.Abs(player.position.x - l.x) < 1.45f && Mathf.Abs(player.position.y - l.y) < 1.6f)
                {
                    nearLever = l;
                    break;
                }
            }
        }

        nearPassage = null;
        if (nearChest == null && nearLever == null)
        {
            foreach (LabPassage p in passages)
            {
                if (p.fromRoom == room &&
                    Mathf.Abs(player.position.x - p.x) < 1.45f && Mathf.Abs(player.position.y - p.y) < 1.85f)
                {
                    nearPassage = p;
                    break;
                }
            }
        }

        bool pressE = false;
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null) pressE = Keyboard.current.eKey.wasPressedThisFrame;
#else
        pressE = Input.GetKeyDown(KeyCode.E);
#endif

        if (pressE && interactCD <= 0f)
        {
            if (nearChest != null)
            {
                openedChestsMask |= (1 << nearChest.id);
                if (nearChest.sr != null) nearChest.sr.sprite = spChestOpen;
                int baseGold = BogdanShop.Instance != null ? BogdanShop.Instance.ScaleChestGold(nearChest.gold) : nearChest.gold;
                int gold = BogdanShop.Instance != null ? BogdanShop.Instance.ScaleGold(baseGold) : baseGold;
                if (expansion != null) expansion.Coins += gold;
                if (adventure != null) adventure.PublicAddXP(nearChest.xp);
                SaveLabyrinthState();
                ShowNotice("НАЙДЕН ТАЙНИК: " + nearChest.relicName + " (+" + gold + " ЗОЛ., +" + nearChest.xp + " ОПЫТА)", 3.0f);
                interactCD = 0.35f;
            }
            else if (nearLever != null)
            {
                if (nearLever.id == 0) shortcutSwampVillage = true;
                else shortcutJunkyardTower = true;
                RefreshVisualStates();
                SaveLabyrinthState();
                if (BogdanHollowCombat.Instance != null) BogdanHollowCombat.Instance.PublicStartShake(0.16f, 0.22f);
                ShowNotice(nearLever.openedMessage, 3.6f);
                interactCD = 0.45f;
            }
            else if (nearPassage != null)
            {
                if (IsPassageUnlocked(nearPassage))
                    UsePassage(nearPassage);
                else
                {
                    ShowNotice(nearPassage.lockedHint, 2.5f);
                    interactCD = 0.35f;
                }
            }
        }
    }

    void OnGUI()
    {
        if (!ready) return;
        int state = apocalypse != null ? apocalypse.State : 2;
        if (state != 2 || (save != null && save.Inside) || BogdanCutscenes.IsPlaying || BogdanStoryAndZones.IsInDialogue || BogdanForge.IsOpen || BogdanAbyssBosses.IsCodePanelOpen)
            return;

        int oldDepth = GUI.depth;
        GUI.depth = -242;

        if (labNoticeTimer > 0f && !string.IsNullOrEmpty(labNotice))
            BogdanUITheme.DrawNoticeBanner(labNotice, 0.19f, new Color(0.75f, 0.96f, 0.78f));

        if (nearChest != null)
            BogdanUITheme.DrawPromptBanner("[E] ОТКРЫТЬ СУНДУК (" + nearChest.relicName + ")", 156f);
        else if (nearLever != null)
            BogdanUITheme.DrawPromptBanner("[E] ПОТЯНУТЬ: " + nearLever.label, 156f);
        else if (nearPassage != null)
        {
            string txt = IsPassageUnlocked(nearPassage)
                ? "[E] " + nearPassage.label
                : nearPassage.lockedHint;
            BogdanUITheme.DrawPromptBanner(txt, 156f);
        }

        GUI.depth = oldDepth;
    }

    // ---------------------------------------------------------
    // 3. ГРАФИЧЕСКАЯ СЕТКА-КАРТА ЛАБИРИНТА [TAB] (ВЫЗЫВАЕТСЯ ИЗ BogdanAdventure)
    // ---------------------------------------------------------

    struct MapNode
    {
        public int room;
        public string shortName;
        public int gx, gy; // координаты на сетке 5x4
        public Color color;
        public bool hasSaveRoom;
        public bool hasForge;
        public bool hasShop;
    }

    readonly MapNode[] mapNodes =
    {
        new MapNode { room = 5,  shortName = "КОЛОКОЛЬНЯ",   gx = 0, gy = 0, color = new Color(0.56f, 0.48f, 0.78f), hasSaveRoom = true },
        new MapNode { room = 2,  shortName = "ЦИТАДЕЛЬ",     gx = 1, gy = 0, color = new Color(0.46f, 0.42f, 0.70f), hasSaveRoom = true },
        new MapNode { room = 3,  shortName = "КАЗИНО",       gx = 2, gy = 0, color = new Color(0.76f, 0.44f, 0.36f), hasSaveRoom = true },
        new MapNode { room = 21, shortName = "СВАЛКА",       gx = 0, gy = 1, color = new Color(0.36f, 0.56f, 0.74f) },
        new MapNode { room = 1,  shortName = "ЛЕС",          gx = 1, gy = 1, color = new Color(0.28f, 0.56f, 0.44f), hasSaveRoom = true },
        new MapNode { room = 20, shortName = "ТОПИ (БИЛЛИ)", gx = 2, gy = 1, color = new Color(0.26f, 0.62f, 0.46f), hasForge = true },
        new MapNode { room = 7,  shortName = "КАТАКОМБЫ",    gx = 3, gy = 1, color = new Color(0.68f, 0.28f, 0.34f) },
        new MapNode { room = 4,  shortName = "ШАХТЫ",        gx = 0, gy = 2, color = new Color(0.38f, 0.48f, 0.64f), hasSaveRoom = true },
        new MapNode { room = 0,  shortName = "ХУТОР",        gx = 1, gy = 2, color = new Color(0.62f, 0.48f, 0.36f), hasSaveRoom = true },
        new MapNode { room = 22, shortName = "ПУЧИНА",       gx = 2, gy = 2, color = new Color(0.18f, 0.54f, 0.72f) },
        new MapNode { room = 23, shortName = "ЛАВКА",        gx = 3, gy = 2, color = new Color(0.78f, 0.62f, 0.24f), hasShop = true }
    };

    struct MapEdge
    {
        public int a, b;
        public bool isShortcut;
        public GateRequirement req;
    }

    readonly MapEdge[] mapEdges =
    {
        new MapEdge { a = 0,  b = 1,  isShortcut = false, req = GateRequirement.None },
        new MapEdge { a = 0,  b = 4,  isShortcut = false, req = GateRequirement.None },
        new MapEdge { a = 0,  b = 22, isShortcut = false, req = GateRequirement.None },
        new MapEdge { a = 0,  b = 20, isShortcut = true,  req = GateRequirement.ShortcutSwampVillage },
        new MapEdge { a = 1,  b = 2,  isShortcut = false, req = GateRequirement.SirVelvetDefeated },
        new MapEdge { a = 1,  b = 20, isShortcut = false, req = GateRequirement.None },
        new MapEdge { a = 2,  b = 3,  isShortcut = false, req = GateRequirement.None },
        new MapEdge { a = 2,  b = 20, isShortcut = false, req = GateRequirement.None },
        new MapEdge { a = 4,  b = 21, isShortcut = false, req = GateRequirement.None },
        new MapEdge { a = 4,  b = 5,  isShortcut = false, req = GateRequirement.None },
        new MapEdge { a = 21, b = 5,  isShortcut = true,  req = GateRequirement.ShortcutJunkyardTower },
        new MapEdge { a = 20, b = 22, isShortcut = false, req = GateRequirement.None },
        new MapEdge { a = 20, b = 7,  isShortcut = false, req = GateRequirement.SirVelvetDefeated },
        new MapEdge { a = 22, b = 7,  isShortcut = true,  req = GateRequirement.MegalodonDefeated }
    };

    bool IsEdgeUnlocked(MapEdge e)
    {
        switch (e.req)
        {
            case GateRequirement.ShortcutSwampVillage: return shortcutSwampVillage;
            case GateRequirement.ShortcutJunkyardTower: return shortcutJunkyardTower;
            case GateRequirement.SirVelvetDefeated: return game != null && game.KnightDead;
            case GateRequirement.MegalodonDefeated: return BogdanAbyssBosses.Instance != null && BogdanAbyssBosses.Instance.MegalodonDefeated;
            default: return true;
        }
    }

    bool RoomHasUndefeatedBoss(int room)
    {
        if (room == 0) return game != null && !game.KnightDead;
        if (room == 22) return BogdanAbyssBosses.Instance == null || !BogdanAbyssBosses.Instance.MegalodonDefeated || !BogdanAbyssBosses.Instance.PoseidonDefeated;
        if (apocalypse == null) return false;
        int m = apocalypse.Defeated;
        if (room == 1) return (m & (1 << 0)) == 0;
        if (room == 2) return (m & (1 << 1)) == 0;
        if (room == 3) return (m & (1 << 2)) == 0;
        if (room == 4) return (m & (1 << 3)) == 0;
        if (room == 5) return (m & (1 << 4)) == 0 || (m & (1 << 12)) == 0;
        if (room == 7) return (m & (1 << 5)) == 0;
        return false;
    }

    bool RoomHasUnclaimedSecret(int room)
    {
        foreach (SecretChest c in chests)
            if (c.room == room && (openedChestsMask & (1 << c.id)) == 0) return true;
        foreach (ShortcutLever l in levers)
        {
            bool on = l.id == 0 ? shortcutSwampVillage : shortcutJunkyardTower;
            if (l.room == room && !on) return true;
        }
        return false;
    }

    public void DrawLabyrinthMap()
    {
        float w = Mathf.Min(780f, Screen.width - 30f);
        float h = Mathf.Min(500f, Screen.height - 28f);
        float x = (Screen.width - w) * 0.5f;
        float y = (Screen.height - h) * 0.5f;

        BogdanUITheme.DrawPanel(new Rect(x, y, w, h));

        BogdanUITheme.DrawOutlinedText(
            new Rect(x, y + 12f, w, 34f),
            "КАРТА ЛАБИРИНТА",
            22,
            new Color(0.96f, 0.80f, 0.44f),
            TextAnchor.MiddleCenter,
            true,
            false
        );

        int curRoom = CurrentRoom();
        float cellW = (w - 96f) / 4f;
        float cellH = 92f;
        float boxW = cellW - 34f;
        float boxH = 58f;
        float startX = x + 48f;
        float startY = y + 66f;

        Dictionary<int, Vector2> centers = new Dictionary<int, Vector2>();
        for (int i = 0; i < mapNodes.Length; i++)
        {
            MapNode n = mapNodes[i];
            float cx = startX + n.gx * cellW + boxW * 0.5f;
            float cy = startY + n.gy * cellH + boxH * 0.5f;
            centers[n.room] = new Vector2(cx, cy);
        }

        // Рисуем связи между комнатами (горизонтальные и вертикальные коридоры/шорткаты)
        for (int i = 0; i < mapEdges.Length; i++)
        {
            MapEdge e = mapEdges[i];
            if (!centers.TryGetValue(e.a, out Vector2 ca) || !centers.TryGetValue(e.b, out Vector2 cb))
                continue;
            if (!IsRoomVisited(e.a) && !IsRoomVisited(e.b))
                continue;

            bool open = IsEdgeUnlocked(e);
            Color lineCol = !open
                ? new Color(0.92f, 0.28f, 0.28f, 0.85f)
                : (e.isShortcut ? new Color(0.38f, 0.94f, 0.56f, 0.95f) : new Color(0.84f, 0.80f, 0.68f, 0.72f));

            DrawMapLine(ca, cb, lineCol, open ? 3f : 2f);
        }

        // Рисуем узлы комнат
        for (int i = 0; i < mapNodes.Length; i++)
        {
            MapNode n = mapNodes[i];
            bool visited = IsRoomVisited(n.room) || n.room == curRoom;
            bool isHere = n.room == curRoom;

            // Показываем непосещённые комнаты, только если они рядом с посещёнными
            bool adjacentToVisited = false;
            if (!visited)
            {
                foreach (MapEdge e in mapEdges)
                    if ((e.a == n.room && IsRoomVisited(e.b)) || (e.b == n.room && IsRoomVisited(e.a)))
                    { adjacentToVisited = true; break; }
                if (!adjacentToVisited && n.room != 23) continue;
            }

            float rx = startX + n.gx * cellW;
            float ry = startY + n.gy * cellH;
            Rect r = new Rect(rx, ry, boxW, boxH);

            Color borderCol = isHere
                ? Color.Lerp(new Color(0.45f, 0.98f, 0.92f), Color.white, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f))
                : (visited ? new Color(0.86f, 0.76f, 0.54f, 0.95f) : new Color(0.36f, 0.36f, 0.44f, 0.8f));

            BogdanUITheme.FillRect(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), borderCol);
            Color fill = visited
                ? Color.Lerp(n.color, new Color(0.08f, 0.08f, 0.12f), 0.35f)
                : new Color(0.10f, 0.10f, 0.15f, 0.94f);
            BogdanUITheme.FillRect(r, fill);

            string title = visited ? n.shortName : "???";
            BogdanUITheme.DrawOutlinedText(
                new Rect(r.x + 2f, r.y + 4f, r.width - 4f, 22f),
                isHere ? "> " + title : title,
                10,
                isHere ? new Color(0.65f, 1f, 0.95f) : (visited ? new Color(0.95f, 0.92f, 0.84f) : new Color(0.55f, 0.56f, 0.62f)),
                TextAnchor.MiddleCenter,
                isHere,
                false
            );

            // Иконки прямо внутри прямоугольника комнаты: [S] Синяя комната, [F] Кузница, [$] Лавка, [!] Босс, [*] Компас Еретика
            if (visited)
            {
                string badges = "";
                if (n.hasSaveRoom) badges += "[S] ";
                if (n.hasForge) badges += "[F] ";
                if (n.hasShop) badges += "[$] ";
                if (RoomHasUndefeatedBoss(n.room)) badges += "[!] ";
                if (BogdanShop.Instance != null && BogdanShop.Instance.HasHereticCompass && RoomHasUnclaimedSecret(n.room))
                    badges += "[*]";

                if (!string.IsNullOrEmpty(badges))
                {
                    BogdanUITheme.DrawOutlinedText(
                        new Rect(r.x + 2f, r.y + 30f, r.width - 4f, 22f),
                        badges.Trim(),
                        10,
                        RoomHasUndefeatedBoss(n.room) ? new Color(1f, 0.56f, 0.42f) : new Color(0.88f, 0.86f, 0.62f),
                        TextAnchor.MiddleCenter,
                        true,
                        false
                    );
                }
            }
        }

        // Подсчёт открытых сундуков и легенда внизу карты (+ заметка Свёртка Ромчика, если получен!)
        int chestCount = 0;
        for (int i = 0; i < chests.Count; i++)
            if ((openedChestsMask & (1 << i)) != 0) chestCount++;

        int shCount = (shortcutSwampVillage ? 1 : 0) + (shortcutJunkyardTower ? 1 : 0);

        if (BogdanShop.Instance != null && BogdanShop.Instance.HasRomchikScroll)
        {
            BogdanUITheme.DrawOutlinedText(
                new Rect(x + 18f, y + h - 106f, w - 36f, 22f),
                "СВЁРТОК РОМЧИКА: Код «DONDON» — введи у Таблички древней легенды в Затопленной Пучине!",
                10,
                new Color(1f, 0.86f, 0.42f),
                TextAnchor.MiddleCenter,
                true,
                false
            );
        }

        BogdanUITheme.DrawOutlinedText(
            new Rect(x + 18f, y + h - 82f, w - 36f, 24f),
            "ТАЙНИКИ: " + chestCount + "/" + chests.Count + "   •   ШОРТКАТЫ: " + shCount + "/2   •   ЗЕЛЁНАЯ ЛИНИЯ — ШОРТКАТ   •   КРАСНАЯ — ЗАПЕЧАТАНО",
            10,
            new Color(0.86f, 0.84f, 0.74f),
            TextAnchor.MiddleCenter,
            false,
            false
        );

        BogdanUITheme.DrawOutlinedText(
            new Rect(x + 18f, y + h - 54f, w - 36f, 24f),
            "[S] Синяя комната   [F] Кузница Билли   [$] Лавка Ромчика   [!] Босс   [*] Тайник   [TAB] Закрыть",
            11,
            new Color(0.95f, 0.84f, 0.56f),
            TextAnchor.MiddleCenter,
            true,
            false
        );
    }

    void DrawMapLine(Vector2 a, Vector2 b, Color col, float thickness)
    {
        // Ломаная ортогональная линия (в стиле карты Hollow Knight)
        float midX = (a.x + b.x) * 0.5f;
        if (Mathf.Abs(a.y - b.y) < 2f)
        {
            BogdanUITheme.FillRect(new Rect(Mathf.Min(a.x, b.x), a.y - thickness * 0.5f, Mathf.Abs(b.x - a.x), thickness), col);
        }
        else if (Mathf.Abs(a.x - b.x) < 2f)
        {
            BogdanUITheme.FillRect(new Rect(a.x - thickness * 0.5f, Mathf.Min(a.y, b.y), thickness, Mathf.Abs(b.y - a.y)), col);
        }
        else
        {
            BogdanUITheme.FillRect(new Rect(Mathf.Min(a.x, midX), a.y - thickness * 0.5f, Mathf.Abs(midX - a.x) + thickness, thickness), col);
            BogdanUITheme.FillRect(new Rect(midX - thickness * 0.5f, Mathf.Min(a.y, b.y), thickness, Mathf.Abs(b.y - a.y)), col);
            BogdanUITheme.FillRect(new Rect(Mathf.Min(midX, b.x), b.y - thickness * 0.5f, Mathf.Abs(b.x - midX) + thickness, thickness), col);
        }
    }
}
