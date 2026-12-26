using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DefaultExecutionOrder(850)]
public class BogdanCampaign : MonoBehaviour
{
    public static bool Active;
    public static BogdanCampaign Instance { get; private set; }

    OstrieGenerator game;
    BogdanExpansion expansion;
    BogdanAdventure adventure;
    BogdanSaveRoom save;
    BogdanApocalypse apocalypse;
    BogdanGifts gifts;

    Transform player;
    Transform body;
    Transform spear;

    Camera cam;

    Sprite pixel;
    GUIStyle labelStyle;

    List<Rect> platforms;

    IList enemies;

    bool ready;

    int previousState = -1;
    int previousRoom = -100;

    float previousAttack;
    float noticeTimer;
    float travelCooldown;
    float customInvulnerability;

    string notice = "";

    readonly HashSet<object> specialOriginals = new HashSet<object>();

    public int[] Route => route;
    public string[] Locations => locations;
    public List<Rect> BattleRects => battleRects;
    public float CustomInvulnerability { get => customInvulnerability; set => customInvulnerability = value; }
    public bool IsSpecialEnemy(object originalEnemy) => originalEnemy != null && specialOriginals.Contains(originalEnemy);
    public void ClearShotsPublic() => ClearShots();
    public void OnLeaveBossArena()
    {
        RemoveBossArena();
        ClearShots();
    }

    void Awake()
    {
        Instance = this;
    }

    Transform battlePlatforms;

    List<Rect> battleRects = new List<Rect>();

    BindingFlags flags =
        BindingFlags.Instance |
        BindingFlags.Public |
        BindingFlags.NonPublic;

    readonly int[] route =
    {
        0, 1, 2, 3, 4,
        7, 8, 9, 10, 11, 12, 13,
        5
    };

    readonly string[] locations =
    {
        "СГОРЕВШИЙ ХУТОР",
        "ПРОКЛЯТЫЙ ЛЕС",
        "ЗАБРОШЕННАЯ ЦИТАДЕЛЬ",
        "КАЗИНО ПОДКРУТКИ",
        "СТАРЫЕ ШАХТЫ",
        "КРОВАВЫЕ КАТАКОМБЫ",
        "ЗАБРОШЕННОЕ КЛАДБИЩЕ",
        "ПЕПЕЛЬНАЯ ПУСТОШЬ",
        "ЛЕДЯНАЯ КРЕПОСТЬ",
        "БАГРОВАЯ БЕЗДНА",
        "САД ЗАБЫТЫХ БОГОВ",
        "НЕБЕСНЫЕ ВРАТА",
        "КОЛОКОЛЬНЯ"
    };

    readonly int[] bossHP =
    {
        25,30,35,40,45,50,55,
        60,65,70,75,85,150
    };

    readonly string[] skyColors =
    {
        "32151D",
        "252734",
        "4B2B27",
        "233B55",
        "290E26",
        "20382F",
        "675B53"
    };

    readonly string[] stoneColors =
    {
        "55313A",
        "414052",
        "593B32",
        "3F6680",
        "581B3C",
        "385341",
        "8C785B"
    };

    readonly string[] accentColors =
    {
        "FF6653",
        "A6AEC7",
        "F9A349",
        "89DEFF",
        "FF3978",
        "98DC88",
        "FFE4A0"
    };

    class NewEnemy
    {
        public object original;

        public Transform root;
        public Transform visual;

        public int room;
        public int difficulty;
        public int type;
        public int maxHP;

        public float cooldown;
        public float phase;

        public bool struck;
    }

    class Shot
    {
        public Transform root;
        public Vector3 velocity;

        public float life;
    }

    List<NewEnemy> newEnemies =
        new List<NewEnemy>();

    List<Shot> shots = new List<Shot>();

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        Active = false;

        if (FindFirstObjectByType<BogdanCampaign>() != null)
            return;

        new GameObject("BOGDAN CAMPAIGN 1.0")
            .AddComponent<BogdanCampaign>();
    }

    object Get(object target, string field)
    {
        if (target == null) return null;
        FieldInfo f = target.GetType().GetField(field, flags);
        return f != null ? f.GetValue(target) : null;
    }

    void Set(object target, string field, object value)
    {
        if (target == null) return;
        FieldInfo f = target.GetType().GetField(field, flags);
        if (f != null) f.SetValue(target, value);
    }

    object Call(object target, string method, params object[] args)
    {
        if (target == null) return null;
        MethodInfo m = target.GetType().GetMethod(method, flags);
        return m != null ? m.Invoke(target, args) : null;
    }

    IEnumerator Start()
    {
        while (true)
        {
            game = FindFirstObjectByType<OstrieGenerator>();

            expansion =
                FindFirstObjectByType<BogdanExpansion>();

            adventure =
                FindFirstObjectByType<BogdanAdventure>();

            save =
                FindFirstObjectByType<BogdanSaveRoom>();

            apocalypse =
                FindFirstObjectByType<BogdanApocalypse>();

            gifts =
                FindFirstObjectByType<BogdanGifts>();

            if (game != null &&
                expansion != null &&
                adventure != null &&
                save != null &&
                apocalypse != null &&
                gifts != null)
                break;

            yield return null;
        }

        while (!(bool)Get(gifts, "ready"))
            yield return null;

        player = (Transform)Get(game, "player");
        body = (Transform)Get(game, "body");
        spear = (Transform)Get(game, "spear");

        cam = Camera.main;

        platforms =
            (List<Rect>)Get(game, "platforms");

        enemies = (IList)Get(expansion, "enemies");

        CreatePixel();

        RemoveOldRoutes();
        BuildNewLocations();
        BuildAltars();
        SpawnNewEnemies();

        Active = true;
        ready = true;

        Debug.Log("CAMPAIGN 1.0 READY");
    }

    void CreatePixel()
    {
        Texture2D tex = new Texture2D(1, 1);

        tex.SetPixel(0, 0, Color.white);
        tex.filterMode = FilterMode.Point;
        tex.Apply();

        pixel = Sprite.Create(
            tex,
            new Rect(0, 0, 1, 1),
            new Vector2(0.5f, 0.5f),
            1);
    }

    Color C(string hex)
    {
        ColorUtility.TryParseHtmlString(
            "#" + hex, out Color color);

        return color;
    }

    Transform Box(
        string name,
        float x, float y,
        float w, float h,
        string color,
        int order,
        Transform parent = null)
    {
        GameObject obj = new GameObject(name);

        obj.transform.SetParent(parent, false);

        obj.transform.localPosition =
            new Vector3(x, y, 0);

        obj.transform.localScale =
            new Vector3(w, h, 1);

        SpriteRenderer sr =
            obj.AddComponent<SpriteRenderer>();

        sr.sprite = pixel;
        sr.color = C(color);
        sr.sortingOrder = order;

        return obj.transform;
    }

    int State()
    {
        return (int)Get(apocalypse, "state");
    }

    int Room()
    {
        if ((bool)Get(save, "inside"))
            return -1;

        int room = (int)Get(adventure, "room");

        return room >= 4
            ? room
            : (int)Get(expansion, "zone");
    }

    int RouteIndex(int room)
    {
        return System.Array.IndexOf(route, room);
    }

    float GroundY(int room)
    {
        switch (room)
        {
            case 0: return 0;
            case 1: return 16;
            case 2: return 32;
            case 3: return 48;
            case 4: return 68;
            case 5: return 100;

            default:
                return 220 + (room - 7) * 28;
        }
    }

    void RemoveOldRoutes()
    {
        // Убираем старые переходы на W.
        IList doors = (IList)Get(adventure, "doors");

        doors.Clear();

        Set(adventure, "nearby", null);

        // Убираем старые алтари.
        IList oldAltars = (IList)Get(gifts, "altars");

        oldAltars.Clear();

        Transform[] all =
            FindObjectsByType<Transform>(
                FindObjectsSortMode.None);

        foreach (Transform t in all)
        {
            if (t == null)
                continue;

            if (t.name == "Altar of the Apostles")
            {
                t.gameObject.SetActive(false);
                continue;
            }

            if (t.name == "Door shadow" ||
                t.name == "Door frame" ||
                t.name == "Door top" ||
                t.name == "Door light" ||
                t.name == "Rune")
            {
                t.gameObject.SetActive(false);
            }
        }
    }

    // ------------------------------
    // НОВЫЕ ЛОКАЦИИ
    // ------------------------------

    void BuildNewLocations()
    {
        for (int i = 0; i < 7; i++)
        {
            int room = 7 + i;

            float y = GroundY(room);

            BuildLocation(i, room, y);

            Call(save, "AddEntrance",
                room, 2f, y);
        }

        // Дополнительные ворота в старых областях
        CreateGate(42, 68, "D1A969");
        CreateGate(42, 100, "D1A969");
    }

    void BuildLocation(int id, int room, float y)
    {
        string sky = skyColors[id];
        string stone = stoneColors[id];
        string accent = accentColors[id];

        Box("Campaign sky",
            18, y + 5,
            110, 26,
            sky, -60);

        // Дальний многослойный фон
        for (int i = -15; i < 60; i += 2)
        {
            float h = Random.Range(3f, 11f);

            Box("Distant ruins",
                i, y + h / 2,
                Random.Range(1.5f, 3.7f),
                h,
                stone + "77", -45);
        }

        // Разное окружение
        for (int i = -12; i < 60; i += 4)
        {
            if (id == 0)
            {
                // Кровавые катакомбы
                Box("Pillar",
                    i, y + 4,
                    0.8f, 9,
                    "351720", -20);

                Box("Skull alcove",
                    i + 1.5f, y + 2,
                    1.6f, 2.6f,
                    "190E15", -18);

                for (int j = 0; j < 4; j++)
                {
                    Box("Skull",
                        i + 1.5f,
                        y + 1.1f + j * 0.5f,
                        0.4f, 0.35f,
                        "9D8072", -17);

                    Box("Empty eyes",
                        i + 1.5f,
                        y + 1.15f + j * 0.5f,
                        0.32f, 0.09f,
                        "281317", -16);
                }
            }
            else if (id == 1)
            {
                // Кладбище
                float h = Random.Range(1.3f, 3.8f);

                Box("Grave",
                    i, y + h / 2,
                    0.65f, h,
                    "555467", -15);

                Box("Cross",
                    i, y + h,
                    0.15f, 1.4f,
                    "686478", -14);

                Box("Cross",
                    i, y + h + 0.23f,
                    0.87f, 0.15f,
                    "686478", -14);

                Box("Dead tree",
                    i + 1.5f, y + 3.5f,
                    0.25f, 7,
                    "151622", -17);
            }
            else if (id == 2)
            {
                // Пепельная пустошь
                Box("Burnt tree",
                    i, y + 2.5f,
                    0.24f, 5,
                    "24191D", -15);

                Box("Flames",
                    i + 1, y + 0.7f,
                    0.5f, 1.4f,
                    "A54427", -12);

                Box("Embers",
                    i + 1, y + 0.6f,
                    0.24f, 1.2f,
                    "F7A245", -11);
            }
            else if (id == 3)
            {
                // Ледяная крепость
                Box("Ice pillar",
                    i, y + 4,
                    1.1f, 9,
                    "42617E", -18);

                Box("Ice shine",
                    i - 0.28f, y + 4,
                    0.22f, 9,
                    "6F91AC", -17);

                for (int j = 0; j < 5; j++)
                {
                    Box("Icicle",
                        i + j * 0.5f,
                        y + 7.3f,
                        0.15f,
                        Random.Range(1f, 3f),
                        "A1DBEF", -14);
                }
            }
            else if (id == 4)
            {
                // Багровая бездна
                Box("Chain",
                    i, y + 5,
                    0.09f, 12,
                    "97586E", -17);

                Box("Dark eye",
                    i + 1.6f, y + 4,
                    1.4f, 0.65f,
                    "8F2554", -15);

                Box("Pupil",
                    i + 1.6f, y + 4,
                    0.19f, 0.52f,
                    "170D20", -14);
            }
            else if (id == 5)
            {
                // Сад богов
                Box("Ancient tree",
                    i, y + 3,
                    0.6f, 6,
                    "273C2C", -20);

                for (int j = 0; j < 5; j++)
                {
                    Box("Leaves",
                        i + Random.Range(-1.4f, 1.4f),
                        y + Random.Range(4.7f, 7f),
                        Random.Range(1.8f, 3.5f),
                        Random.Range(1f, 2f),
                        "456C47", -18);
                }

                Box("Golden flower",
                    i + 1, y + 0.6f,
                    0.15f, 1.2f,
                    "91B875", -11);

                Box("Flower",
                    i + 1, y + 1.25f,
                    0.45f, 0.35f,
                    "D9C579", -10);
            }
            else
            {
                // Небесные врата
                Box("Marble",
                    i, y + 4,
                    0.95f, 9,
                    "C2AB87", -18);

                Box("Gold stripe",
                    i + 0.32f, y + 4,
                    0.12f, 9,
                    "F6D187", -17);

                Box("Foundation",
                    i, y + 0.55f,
                    1.6f, 1.1f,
                    "AE9878", -16);

                Box("Upper foundation",
                    i, y + 7,
                    1.7f, 0.5f,
                    "D9B46C", -16);
            }
        }

        // Частицы окружения
        for (int i = 0; i < 90; i++)
        {
            Box("Ambient dust",
                Random.Range(-8f, 48f),
                y + Random.Range(0.5f, 9f),
                0.05f, 0.05f,
                accent + "AA", -5);
        }

        // Земля с пропастями
        Ground(3, y, 18, stone, accent);
        Ground(21, y, 14, stone, accent);
        Ground(38, y, 16, stone, accent);

        // Разные схемы платформинга
        if (id % 3 == 0)
        {
            Platform(5, y + 1.6f, 4, stone);
            Platform(9, y + 3.3f, 3, stone);
            Platform(13, y + 1.8f, 2.6f, stone);
            Platform(18, y + 1.5f, 4, stone);
            Platform(23, y + 3.2f, 4, stone);
            Platform(29, y + 1.5f, 3, stone);
            Platform(34, y + 2, 4, stone);
        }
        else if (id % 3 == 1)
        {
            Platform(6, y + 2, 4, stone);
            Platform(11, y + 3.8f, 4, stone);
            Platform(13, y + 1.4f, 2, stone);
            Platform(16, y + 5.2f, 4, stone);
            Platform(21, y + 3.3f, 4, stone);
            Platform(26, y + 1.5f, 3, stone);
            Platform(29, y + 2.1f, 3, stone);
            Platform(34, y + 3.8f, 3, stone);
        }
        else
        {
            Platform(4, y + 1.6f, 3, stone);
            Platform(8, y + 3.3f, 3, stone);
            Platform(13, y + 1.6f, 3, stone);
            Platform(17, y + 3.5f, 3, stone);
            Platform(22, y + 5.2f, 3, stone);
            Platform(26, y + 3.5f, 3, stone);
            Platform(29, y + 1.8f, 3, stone);
            Platform(33, y + 2.2f, 4, stone);
        }

        CreateGate(42, y, accent);

        // Дополнительный лут
        Call(adventure, "AddLoot", 5f, y + 0.8f, 0);
        Call(adventure, "AddLoot", 10f, y + 0.8f, 1);
        Call(adventure, "AddLoot", 17f, y + 0.8f, 2);
        Call(adventure, "AddLoot", 22f, y + 0.8f, 1);
        Call(adventure, "AddLoot", 27f, y + 0.8f, 0);
        Call(adventure, "AddLoot", 33f, y + 0.8f, 3);
        Call(adventure, "AddLoot", 36f, y + 0.8f, 2);
    }

    void Ground(
        float x, float y, float width,
        string stone, string accent)
    {
        Box("Ground",
            x, y - 3,
            width, 6,
            stone, 0);

        Box("Surface",
            x, y - 0.09f,
            width, 0.18f,
            accent, 2);

        for (int i = 0; i < width * 5; i++)
        {
            Box("Stone detail",
                x + Random.Range(
                    -width / 2, width / 2),
                y - Random.Range(0.22f, 4.5f),
                Random.Range(0.12f, 0.55f),
                0.11f,
                "1D1828AA", 1);
        }

        platforms.Add(new Rect(
            x - width / 2, y - 6, width, 6));
    }

    void Platform(float x, float y, float width, string color)
    {
        Box("Platform",
            x, y - 0.23f,
            width, 0.46f,
            color, 3);

        Box("Platform top",
            x, y - 0.055f,
            width, 0.11f,
            "C5AC84", 4);

        platforms.Add(new Rect(
            x - width / 2,
            y - 0.46f,
            width, 0.46f));
    }

    void CreateGate(float x, float y, string color)
    {
        Box("Campaign gate",
            x, y + 2,
            2.8f, 4,
            "10101B", 5);

        Box("Gate left",
            x - 1.5f, y + 2,
            0.24f, 4.3f,
            color, 6);

        Box("Gate right",
            x + 1.5f, y + 2,
            0.24f, 4.3f,
            color, 6);

        Box("Gate top",
            x, y + 4.1f,
            3.4f, 0.25f,
            color, 6);

        Box("Gate center",
            x, y + 2,
            0.12f, 3.7f,
            color, 7);
    }

    // ------------------------------
    // АЛТАРИ
    // ------------------------------

    void BuildAltars()
    {
        for (int i = 1; i < route.Length; i++)
        {
            int room = route[i];

            float x = 37;
            float y = GroundY(room);

            if (room == 4)
            {
                x = 8;
                y = 78.8f;
            }

            if (room == 5)
            {
                x = 6;
                y = 113.3f;
            }

            Call(gifts, "AddAltar",
                room, x, y, new int[] { i - 1 });
        }
    }

    // ------------------------------
    // НОВЫЕ ПРОТИВНИКИ
    // ------------------------------

    void SpawnNewEnemies()
    {
        for (int i = 0; i < route.Length; i++)
        {
            int room = route[i];
            float y = GroundY(room);

            SpawnSpecial(room, i, 0, 8, y);
            SpawnSpecial(room, i, 1, 19, y + 2.7f);

            if (i >= 3)
                SpawnSpecial(room, i, 0, 25, y);

            if (i >= 5)
                SpawnSpecial(room, i, 1, 32, y + 2.5f);

            if (i >= 8)
                SpawnSpecial(room, i, 1, 11, y + 3.3f);
        }
    }

    void SpawnSpecial(
        int room,
        int difficulty,
        int type,
        float x,
        float y)
    {
        Call(expansion, "SpawnEnemy",
            type == 0 ? 0 : 1,
            x, y, room);

        object original = enemies[enemies.Count - 1];
        specialOriginals.Add(original);

        NewEnemy e = new NewEnemy();

        e.original = original;
        e.root = (Transform)Get(original, "root");
        e.visual = (Transform)Get(original, "visual");

        e.room = room;
        e.type = type;
        e.difficulty = difficulty;

        e.maxHP = type == 0
            ? 4 + difficulty
            : 3 + difficulty;

        Set(original, "hp", e.maxHP);

        // Блокируем старый ИИ для специальных врагов.
        Set(original, "hurt", 9999f);

        e.phase = Random.Range(0f, 6f);
        e.cooldown = Random.Range(1f, 2.4f);

        foreach (Transform child in e.visual)
            child.gameObject.SetActive(false);

        string accent = difficulty >= 5 &&
                        difficulty <= 11
            ? accentColors[difficulty - 5]
            : "DD9D5A";

        if (type == 0)
        {
            e.root.name = "Heavenly Crossbowman";

            Box("Boot",
                -0.18f, 0.15f,
                0.28f, 0.3f,
                "251D20", 10, e.visual);

            Box("Boot",
                0.18f, 0.15f,
                0.28f, 0.3f,
                "251D20", 10, e.visual);

            Box("Robe",
                0, 0.83f,
                0.8f, 1.15f,
                "422A35", 11, e.visual);

            Box("Armor",
                0, 1.05f,
                0.87f, 0.63f,
                "515664", 12, e.visual);

            Box("Chest",
                0, 1.1f,
                0.25f, 0.6f,
                accent, 13, e.visual);

            Box("Hood",
                0, 1.65f,
                0.79f, 0.78f,
                "30232E", 13, e.visual);

            Box("Mask",
                0.12f, 1.62f,
                0.55f, 0.45f,
                "17151A", 14, e.visual);

            Box("Eye",
                0.23f, 1.65f,
                0.18f, 0.075f,
                accent, 15, e.visual);

            Box("Crossbow",
                0.6f, 1.13f,
                1.35f, 0.16f,
                "906037", 16, e.visual);

            Box("Bow",
                1.12f, 1.13f,
                0.11f, 0.85f,
                "B79A65", 17, e.visual);

            Box("Arrow",
                1.27f, 1.14f,
                0.45f, 0.075f,
                "D3D5DB", 18, e.visual);
        }
        else
        {
            e.root.name = "Cursed Magician";

            Box("Floating robe",
                0, 0,
                0.87f, 1.25f,
                "39244F", 11, e.visual);

            Box("Hood",
                0, 0.57f,
                0.8f, 0.68f,
                "493260", 12, e.visual);

            Box("Face",
                0, 0.54f,
                0.55f, 0.42f,
                "171222", 13, e.visual);

            Box("Eye",
                -0.15f, 0.58f,
                0.1f, 0.1f,
                accent, 14, e.visual);

            Box("Eye",
                0.15f, 0.58f,
                0.1f, 0.1f,
                accent, 14, e.visual);

            for (int i = -2; i <= 2; i++)
            {
                Box("Torn cloth",
                    i * 0.16f, -0.65f,
                    0.13f,
                    Random.Range(0.3f, 0.8f),
                    "513466", 11, e.visual);
            }

            Box("Staff",
                0.65f, 0,
                0.09f, 1.8f,
                "927047", 15, e.visual);

            Box("Magic stone",
                0.65f, 0.95f,
                0.34f, 0.34f,
                accent, 16, e.visual)
                .localRotation =
                    Quaternion.Euler(0, 0, 45);
        }

        newEnemies.Add(e);
    }

    void UpdateEnemies(float dt, int room)
    {
        if (game == null || player == null || body == null || spear == null)
            return;

        float attack = game.AttackTimer;

        if (attack > previousAttack + 0.05f)
        {
            foreach (NewEnemy e in newEnemies)
                e.struck = false;
        }

        previousAttack = attack;

        foreach (NewEnemy e in newEnemies)
        {
            if (e.room != room || e.root == null || e.visual == null)
                continue;

            if (Get(e.original, "dead") is bool isDead && isDead)
                continue;

            Set(e.original, "hurt", 9999f);

            e.phase += dt;

            Vector3 home =
                (Vector3)Get(e.original, "home");

            Vector3 pos = e.root.position;

            float dx = player.position.x - pos.x;

            float distance = Mathf.Abs(dx);

            float dir = Mathf.Sign(dx);

            if (dir == 0)
                dir = 1;

            e.visual.localScale =
                new Vector3(dir, 1, 1);

            e.cooldown -= dt;

            if (e.type == 0)
            {
                // Арбалетчик
                if (distance > 6 && distance < 10)
                {
                    pos.x += dir * 1.2f * dt;
                }
                else if (distance < 2)
                {
                    pos.x -= dir * 1.4f * dt;
                }
                else if (distance > 10)
                {
                    pos.x = home.x +
                        Mathf.Sin(e.phase) * 1.3f;
                }

                pos.x = Mathf.Clamp(
                    pos.x,
                    home.x - 1.65f,
                    home.x + 1.65f);

                pos.y = home.y;

                e.visual.localPosition =
                    new Vector3(
                        0,
                        Mathf.Sin(e.phase * 4) * 0.035f,
                        0);

                if (distance < 10 &&
                    e.cooldown <= 0)
                {
                    float speed = 5.2f +
                        e.difficulty * 0.24f;

                    Fire(
                        pos + Vector3.up * 1.12f,
                        Vector3.right * dir * speed,
                        false);

                    if (e.difficulty >= 6)
                    {
                        Fire(
                            pos + Vector3.up * 1.85f,
                            Vector3.right * dir * speed,
                            false);
                    }

                    e.cooldown = Mathf.Max(
                        1.3f,
                        2.65f - e.difficulty * 0.07f);
                }
            }
            else
            {
                // Летающий маг
                pos.x = home.x +
                    Mathf.Sin(e.phase * 0.85f) * 1.6f;

                pos.y = home.y +
                    Mathf.Sin(e.phase * 2) * 0.6f;

                if (distance < 9 &&
                    e.cooldown <= 0)
                {
                    Vector3 target =
                        player.position + Vector3.up;

                    Vector3 aim =
                        (target - pos).normalized;

                    float speed =
                        3.1f + e.difficulty * 0.16f;

                    Fire(pos, aim * speed, true);

                    if (e.difficulty >= 4)
                    {
                        Fire(pos,
                            Quaternion.Euler(0, 0, 19)
                            * aim * speed,
                            true);
                    }

                    if (e.difficulty >= 8)
                    {
                        Fire(pos,
                            Quaternion.Euler(0, 0, -19)
                            * aim * speed,
                            true);
                    }

                    e.cooldown = Mathf.Max(
                        1.7f,
                        3f - e.difficulty * 0.075f);
                }
            }

            e.root.position = pos;

            // В дополнительных комнатах старый
            // контроллер противников отключён.
            if (!expansion.enabled)
            {
                Vector3 target = pos +
                    Vector3.up * (e.type == 0 ? 1 : 0);

                float vertical = Mathf.Abs(
                    target.y - player.position.y - 1.05f);

                float facing = Mathf.Sign(body.localScale.x);

                float delta = target.x - player.position.x;

                if (attack > 0 &&
                    spear.localPosition.x > 0.55f &&
                    !e.struck &&
                    delta * facing > -0.15f &&
                    Mathf.Abs(delta) <
                        2.6f + spear.localPosition.x &&
                    vertical < 0.85f)
                {
                    e.struck = true;

                    if (gifts != null)
                        gifts.PublicDamageEnemy(e.original, 1);
                }

                if (Mathf.Abs(delta) < 0.7f &&
                    vertical < 0.9f)
                {
                    HurtPlayer();
                }
            }
        }
    }

    void Fire(Vector3 position, Vector3 velocity, bool magic)
    {
        Shot shot = new Shot();

        shot.root = Box(
            "Enemy ranged attack",
            position.x,
            position.y,
            magic ? 0.32f : 0.65f,
            magic ? 0.32f : 0.085f,
            magic ? "CE83FF" : "F1D394",
            60);

        shot.velocity = velocity;

        shot.life = 4.5f;

        if (magic)
        {
            shot.root.rotation =
                Quaternion.Euler(0, 0, 45);
        }
        else
        {
            float angle = Mathf.Atan2(
                velocity.y, velocity.x) * Mathf.Rad2Deg;

            shot.root.rotation =
                Quaternion.Euler(0, 0, angle);
        }

        shots.Add(shot);
    }

    void UpdateShots(float dt)
    {
        Vector3 center =
            player.position + Vector3.up;

        for (int i = shots.Count - 1; i >= 0; i--)
        {
            Shot shot = shots[i];
            if (shot.root == null)
            {
                shots.RemoveAt(i);
                continue;
            }

            shot.life -= dt;

            shot.root.position += shot.velocity * dt;

            Vector3 pos = shot.root.position;

            if (Mathf.Abs(pos.x - center.x) < 0.42f &&
                Mathf.Abs(pos.y - center.y) < 0.78f)
            {
                HurtPlayer();

                shot.life = 0;
            }

            if (shot.life <= 0)
            {
                if (shot.root != null)
                    Destroy(shot.root.gameObject);
                shots.RemoveAt(i);
            }
        }
    }

    void HurtPlayer()
    {
        if (customInvulnerability > 0 || expansion == null)
            return;

        if (expansion.enabled && expansion.Invulnerable > 0)
            return;

        customInvulnerability = 1.2f;

        int hp = expansion.HP - 1;
        int maxHP = BogdanHollowCombat.Instance != null ? BogdanHollowCombat.Instance.GetMaxPlayerHP() : 5;

        if (hp <= 0)
        {
            expansion.HP = maxHP;

            if (save != null && save.HasCheckpoint)
            {
                save.PublicTravel(save.CheckpointRoom, save.CheckpointX, save.CheckpointY);
            }
            else if (adventure != null)
            {
                int room = Room();
                adventure.PublicTravel(room, 0f, GroundY(room));
            }

            Notice("БАТРАК ПОВЕРЖЕН");
        }
        else
        {
            expansion.HP = hp;
            expansion.Invulnerable = 1.2f;
        }
    }

    void ClearShots()
    {
        foreach (Shot shot in shots)
        {
            if (shot.root != null)
                Destroy(shot.root.gameObject);
        }

        shots.Clear();
    }

    // ------------------------------
    // АРЕНЫ АПОСТОЛОВ
    // ------------------------------

    void ArenaPlatform(float x, float height, float width)
    {
        float worldX = 16 + x;
        float worldY = 180 + height;

        Box("Arena stone",
            worldX, worldY - 0.2f,
            width, 0.4f,
            "514252", 3, battlePlatforms);

        Box("Arena gold",
            worldX, worldY - 0.05f,
            width, 0.1f,
            "E1B96E", 4, battlePlatforms);

        Box("Arena shadow",
            worldX, worldY - 0.38f,
            width * 0.84f, 0.12f,
            "302735", 3, battlePlatforms);

        for (int i = 0; i < width * 3; i++)
        {
            Box("Arena details",
                worldX + Random.Range(
                    -width * 0.45f,
                    width * 0.45f),
                worldY - Random.Range(0.12f, 0.3f),
                0.18f, 0.06f,
                "807060", 5, battlePlatforms);
        }

        Rect rect = new Rect(
            worldX - width / 2,
            worldY - 0.4f,
            width, 0.4f);

        platforms.Add(rect);
        battleRects.Add(rect);
    }

    void BuildBossArena()
    {
        RemoveBossArena();

        if (apocalypse == null)
            return;

        int id = apocalypse.BossID;

        if (id < 0 || id >= bossHP.Length)
            return;

        apocalypse.BossMaxHP = bossHP[id];
        apocalypse.BossHP = bossHP[id];

        battlePlatforms =
            new GameObject("Unique Boss Arena").transform;

        switch (id)
        {
            case 0:
                ArenaPlatform(-5, 1.8f, 3.5f);
                ArenaPlatform(5, 1.8f, 3.5f);
                break;

            case 1:
                ArenaPlatform(-5, 1.7f, 3);
                ArenaPlatform(5, 1.7f, 3);
                ArenaPlatform(0, 3.4f, 3.5f);
                break;

            case 2:
                ArenaPlatform(-6, 1.7f, 2.7f);
                ArenaPlatform(-2, 3.3f, 2.7f);
                ArenaPlatform(2, 1.7f, 2.7f);
                ArenaPlatform(6, 3.3f, 2.7f);
                break;

            case 3:
                ArenaPlatform(0, 1.8f, 4);
                ArenaPlatform(-5, 3.4f, 3);
                ArenaPlatform(5, 3.4f, 3);
                break;

            case 4:
                ArenaPlatform(-6, 1.5f, 3);
                ArenaPlatform(-3, 3, 2.5f);
                ArenaPlatform(0, 4.5f, 3);
                ArenaPlatform(4, 2.1f, 3);
                break;

            case 5:
                ArenaPlatform(-5.5f, 2, 3);
                ArenaPlatform(0, 2, 2.5f);
                ArenaPlatform(5.5f, 2, 3);
                break;

            case 6:
                ArenaPlatform(-6, 1.6f, 2);
                ArenaPlatform(-2, 3.4f, 3);
                ArenaPlatform(3, 3.4f, 3);
                ArenaPlatform(6, 1.6f, 2);
                break;

            case 7:
                ArenaPlatform(-5, 2.2f, 4);
                ArenaPlatform(4, 1.6f, 3);
                ArenaPlatform(1, 3.7f, 2.7f);
                break;

            case 8:
                ArenaPlatform(-6, 1.5f, 3);
                ArenaPlatform(-2, 2.9f, 3);
                ArenaPlatform(2, 4.3f, 3);
                ArenaPlatform(6, 2, 3);
                break;

            case 9:
                ArenaPlatform(-6, 1.7f, 2.5f);
                ArenaPlatform(6, 1.7f, 2.5f);
                ArenaPlatform(-3, 3.4f, 2);
                ArenaPlatform(3, 3.4f, 2);
                ArenaPlatform(0, 5, 2.5f);
                break;

            case 10:
                ArenaPlatform(-5, 2.1f, 3.5f);
                ArenaPlatform(0, 3.9f, 3);
                ArenaPlatform(5, 2.1f, 3.5f);
                ArenaPlatform(0, 1.4f, 2);
                break;

            case 11:
                ArenaPlatform(-6, 3.7f, 3);
                ArenaPlatform(6, 3.7f, 3);
                ArenaPlatform(0, 2.8f, 3);
                ArenaPlatform(-3, 1.5f, 2.5f);
                ArenaPlatform(3, 1.5f, 2.5f);
                break;

            case 12:
                ArenaPlatform(-6, 3.6f, 3);
                ArenaPlatform(6, 3.6f, 3);
                ArenaPlatform(-3, 1.7f, 3);
                ArenaPlatform(3, 1.7f, 3);
                ArenaPlatform(0, 5.1f, 4);
                break;
        }
    }

    void RemoveBossArena()
    {
        foreach (Rect rect in battleRects)
            platforms.Remove(rect);

        battleRects.Clear();

        if (battlePlatforms != null)
            Destroy(battlePlatforms.gameObject);
    }

    // ------------------------------
    // КОРИДОРНОЕ ПРОХОЖДЕНИЕ
    // ------------------------------

    bool Cleared(int index)
    {
        if (index == 0)
            return game != null && game.KnightDead;

        int mask = apocalypse != null ? apocalypse.Defeated : 0;

        return (mask & (1 << (index - 1))) != 0;
    }

    void TravelToIndex(int index, bool backwards)
    {
        if (index < 0 || index >= route.Length || adventure == null)
            return;

        int room = route[index];

        float x = backwards ? 39 : 0;

        adventure.PublicTravel(room, x, GroundY(room));

        if (expansion != null)
            expansion.Invulnerable = 1.5f;

        if (save != null && player != null)
            save.SyncLastState(player.position, room);

        customInvulnerability = 1.5f;

        travelCooldown = 0.8f;

        ClearShots();

        Notice(locations[index]);
    }

    void Notice(string value)
    {
        notice = value;
        noticeTimer = 2.5f;
    }

    bool PressE()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null &&
            Keyboard.current.eKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.E);
#endif
    }

    void UpdateTravel(int room)
    {
        int index = RouteIndex(room);

        if (index < 0)
            return;

        float x = player.position.x;

        if (travelCooldown <= 0 && PressE())
        {
            if (x > 40 && index < route.Length - 1)
            {
                if (Cleared(index))
                {
                    TravelToIndex(index + 1, false);
                }
                else
                {
                    Notice("ВРАТА ЗАПЕЧАТАНЫ. ПОБЕДИТЕ БОССА.");
                }
            }
            else if (x < -2 && index > 0)
            {
                TravelToIndex(index - 1, true);
            }
        }

        // Падение в пропасть в новых комнатах
        if (room >= 7 &&
            player.position.y < GroundY(room) - 4)
        {
            HurtPlayer();

            if (Room() == room &&
                player.position.y < GroundY(room) - 4)
            {
                Call(adventure, "Travel",
                    room, 0f, GroundY(room));
            }
        }
    }

    void Update()
    {
        if (!ready || player == null)
            return;

        float dt = Time.deltaTime;

        noticeTimer -= dt;
        travelCooldown -= dt;
        customInvulnerability -= dt;

        int state = State();
        int room = Room();

        if (state != previousState)
        {
            if (state == 3 && previousState != 6)
            {
                BuildBossArena();
                ClearShots();
            }

            if (state == 2 &&
                previousState != 6)
            {
                RemoveBossArena();
                ClearShots();
            }

            if (state == 4 || state == 7)
            {
                RemoveBossArena();
            }

            previousState = state;
        }

        if (room != previousRoom)
        {
            ClearShots();

            previousRoom = room;

            customInvulnerability = 1.4f;
        }

        if (state != 2 || room < 0 || BogdanStoryAndZones.IsInCustomZone)
            return;

        if (!BogdanStoryAndZones.IsInDialogue)
            UpdateTravel(room);

        if (Room() != room)
            return;

        UpdateEnemies(dt, room);
        UpdateShots(dt);
    }

    void Label(
        string text,
        float x, float y,
        float width, float height,
        int size,
        string color)
    {
        if (labelStyle == null)
            labelStyle = new GUIStyle(GUI.skin.label);

        labelStyle.alignment = TextAnchor.MiddleCenter;
        labelStyle.fontStyle = FontStyle.Bold;
        labelStyle.fontSize = size;
        labelStyle.normal.textColor = C(color);

        GUI.Label(
            new Rect(x, y, width, height),
            text, labelStyle);
    }

    void OnGUI()
    {
        if (!ready || player == null || BogdanStoryAndZones.IsInCustomZone)
            return;

        int state = State();

        if (state != 2)
            return;

        int room = Room();
        int index = RouteIndex(room);

        if (index < 0)
            return;

        GUI.depth = -130;

        float w = Screen.width;
        float h = Screen.height;

        if (room >= 7)
        {
            Label(
                locations[index],
                w - 370, 10,
                350, 35,
                17, "D9C8AB");
        }

        // Здоровье и золото в дополнительных локациях
        if (expansion != null && !expansion.enabled)
        {
            int hp = expansion.HP;
            int coins = expansion.Coins;
            int maxHP = BogdanHollowCombat.Instance != null ? BogdanHollowCombat.Instance.GetMaxPlayerHP() : 5;

            for (int i = 0; i < maxHP; i++)
            {
                GUI.color = i < hp
                    ? C("BC3548")
                    : C("3C292E");

                GUI.DrawTexture(
                    new Rect(22 + i * 33, 22, 27, 24),
                    Texture2D.whiteTexture);
            }

            GUI.color = Color.white;

            Label(
                "ЗОЛОТО: " + coins,
                12, 50, 180, 30,
                16, "EAC26C");
        }

        // Полоски здоровья новых врагов
        if (cam != null)
        {
            foreach (NewEnemy enemy in newEnemies)
            {
                if (enemy.room != room || enemy.root == null)
                    continue;

                if (Get(enemy.original, "dead") is bool dead && dead)
                    continue;

                if (Mathf.Abs(
                    player.position.x - enemy.root.position.x) > 10)
                    continue;

                int hp = Get(enemy.original, "hp") is int ehp ? ehp : 0;

                Vector3 world = enemy.root.position +
                    Vector3.up * (enemy.type == 0 ? 2.4f : 1.45f);

                Vector3 screen = cam.WorldToScreenPoint(world);

                float x = screen.x - 26;
                float y = h - screen.y;

                GUI.color = C("251822");

                GUI.DrawTexture(
                    new Rect(x, y, 52, 5),
                    Texture2D.whiteTexture);

                GUI.color = enemy.type == 0
                    ? C("C64D45")
                    : C("AF62CC");

                GUI.DrawTexture(
                    new Rect(
                        x, y,
                        52 * Mathf.Clamp01(
                            (float)hp / Mathf.Max(1, enemy.maxHP)), 5),
                    Texture2D.whiteTexture);

                GUI.color = Color.white;
            }
        }

        if (!BogdanStoryAndZones.IsInDialogue && player.position.x > 40 &&
            index < route.Length - 1)
        {
            string text = Cleared(index)
                ? "[E] " + locations[index + 1]
                : "ВРАТА ЗАПЕЧАТАНЫ — ПОБЕДИТЕ БОССА";

            Label(text,
                0, h * 0.38f,
                w, 45,
                19,
                Cleared(index) ? "EED18B" : "E88472");
        }

        if (!BogdanStoryAndZones.IsInDialogue && player.position.x < -2 && index > 0)
        {
            Label(
                "[E] НАЗАД: " + locations[index - 1],
                0, h * 0.38f,
                w, 45,
                18, "BCD5E9");
        }

        if (noticeTimer > 0)
        {
            Label(notice,
                0, h * 0.22f,
                w, 45,
                20, "E9CFA0");
        }

        if (state == 2 && index > 0)
        {
            string objective;

            if (Cleared(index))
            {
                objective = index == route.Length - 1
                    ? "ФИНАЛЬНЫЙ АЛТАРЬ НА ВЕРШИНЕ"
                    : "ОБЛАСТЬ ПРОЙДЕНА";
            }
            else
            {
                objective = room == 4 || room == 5
                    ? "НАЙДИТЕ АЛТАРЬ НАВЕРХУ"
                    : "НАЙДИТЕ АЛТАРЬ В КОНЦЕ ОБЛАСТИ";
            }

            Label(
                objective,
                w - 360, 112,
                345, 26,
                12, "B9A887");
        }
    }

    void OnDestroy()
    {
        Active = false;
    }
}