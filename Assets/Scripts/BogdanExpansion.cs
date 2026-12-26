using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DefaultExecutionOrder(200)]
public class BogdanExpansion : MonoBehaviour
{
    public static BogdanExpansion Instance { get; private set; }

    OstrieGenerator game;
    Transform player;
    Transform body;
    Transform spear;
    Transform knight;

    Camera cam;
    Sprite pixel;
    GUIStyle guiStyle;

    FieldInfo deadField;
    FieldInfo attackField;
    FieldInfo velocityYField;
    FieldInfo velocityXField;

    List<Rect> platforms;

    int hp = 5;
    int coins = 15;
    int zone = 0;

    float invulnerable;
    float previousAttack;
    float messageTime;
    float casinoTimer;
    float knightDirection = 1;

    string message = "";
    string casinoResult = "";

    bool ready;
    bool spinning;

    public int HP { get => hp; set => hp = value; }
    public int Coins { get => coins; set => coins = value; }
    public int Zone { get => zone; set => zone = value; }
    public float Invulnerable { get => invulnerable; set => invulnerable = value; }
    public bool Ready => ready;
    public IList EnemiesList => enemies;
    public void ResetCasinoState()
    {
        spinning = false;
        casinoResult = "";
    }
    public void KillEnemyDirect(object enemyObj)
    {
        if (enemyObj is Enemy e)
            KillEnemy(e);
    }
    public void FlashEnemyDirect(object enemyObj)
    {
        if (enemyObj is Enemy e && gameObject.activeInHierarchy)
            StartCoroutine(EnemyFlash(e));
    }

    void Awake()
    {
        Instance = this;
    }

    int[] reels = new int[3];

    readonly string[] zones =
    {
        "СГОРЕВШИЙ ХУТОР",
        "ПРОКЛЯТЫЙ ЛЕС",
        "ЗАБРОШЕННАЯ ЦИТАДЕЛЬ",
        "КАЗИНО ПОДКРУТКИ"
    };

    class Enemy
    {
        public Transform root;
        public Transform visual;
        public Transform wingA;
        public Transform wingB;
        public Transform sword;
        public Vector3 home;

        public int type;
        public int zone;
        public int hp;

        public float phase;
        public float hurt;
        public float cooldown;
        public float direction = 1;

        public bool dead;
        public bool hit;
    }

    List<Enemy> enemies = new List<Enemy>();

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (FindFirstObjectByType<BogdanExpansion>() != null)
            return;

        new GameObject("Bogdan Expansion")
            .AddComponent<BogdanExpansion>();
    }

    IEnumerator Start()
    {
        while (true)
        {
            game = FindFirstObjectByType<OstrieGenerator>();

            GameObject p = GameObject.Find("Uncle Bogdan");
            GameObject k = GameObject.Find("Sir Velvet");

            if (game != null && p != null && k != null)
            {
                player = p.transform;
                knight = k.transform;
                break;
            }

            yield return null;
        }

        body = player.Find("Bogdan sprite");
        spear = body.Find("Bogdan spear");

        cam = Camera.main;

        BindingFlags flags =
            BindingFlags.Instance |
            BindingFlags.NonPublic;

        System.Type type = typeof(OstrieGenerator);

        deadField = type.GetField("knightDead", flags);

        attackField = type.GetField("attackTimer", flags);

        velocityYField = type.GetField("velocityY", flags);

        velocityXField = type.GetField("velocityX", flags);

        platforms = (List<Rect>)type
            .GetField("platforms", flags)
            .GetValue(game);

        Texture2D tex = new Texture2D(1, 1);

        tex.SetPixel(0, 0, Color.white);
        tex.filterMode = FilterMode.Point;
        tex.Apply();

        pixel = Sprite.Create(
            tex,
            new Rect(0, 0, 1, 1),
            new Vector2(0.5f, 0.5f),
            1);

        BuildWorld();

        ready = true;

        Debug.Log("BOGDAN EXPANSION 0.4 LOADED");
    }

    Color C(string hex)
    {
        ColorUtility.TryParseHtmlString(
            "#" + hex, out Color color);

        return color;
    }

    Transform Box(
        string name,
        float x,
        float y,
        float w,
        float h,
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

    Transform Group(string name, float x, float y)
    {
        GameObject obj = new GameObject(name);

        obj.transform.position =
            new Vector3(x, y, 0);

        return obj.transform;
    }

    void BuildWorld()
    {
        // Новые враги первой деревни
        SpawnEnemy(0, 11, 0, 0);
        SpawnEnemy(1, 19, 2.8f, 0);
        SpawnEnemy(0, 23, 0, 0);

        CreateGate(42, 0);

        // Проклятый лес
        BuildForest();

        // Цитадель
        BuildCastle();

        // Казино
        BuildCasino();
    }

    void Ground(float x, float y, float width,
        string color, string top)
    {
        Box("Ground", x, y - 1.5f,
            width, 3, color, 0);

        Box("Surface", x, y - 0.11f,
            width, 0.22f, top, 2);

        for (int i = 0; i < width * 4; i++)
        {
            Box("Details",
                x + Random.Range(-width / 2, width / 2),
                y - Random.Range(0.3f, 2.8f),
                Random.Range(0.1f, 0.45f),
                0.1f,
                top, 1);
        }

        platforms.Add(new Rect(
            x - width / 2,
            y - 3,
            width, 3));
    }

    void Platform(float x, float y, float width)
    {
        Box("Platform", x, y - 0.2f,
            width, 0.4f, "302B32", 3);

        Box("Platform edge", x, y - 0.05f,
            width, 0.1f, "88775D", 4);

        platforms.Add(new Rect(
            x - width / 2,
            y - 0.4f,
            width,
            0.4f));
    }

    void BuildForest()
    {
        float y = 16;

        Box("Forest sky", 18, y + 4,
            85, 16, "23383D", -30);

        // Луна
        for (int i = -10; i <= 10; i++)
        {
            float w = Mathf.Sqrt(100 - i * i)
                * 0.27f;

            Box("Moon", 20,
                y + 6 + i * 0.13f,
                w, 0.15f,
                "8AA9A6", -27);
        }

        for (int i = -15; i < 60; i += 2)
        {
            float h = Random.Range(5f, 12f);

            Box("Forest tree",
                i, y + h / 2,
                Random.Range(0.35f, 0.85f),
                h, "14262D", -20);

            for (int j = 0; j < 5; j++)
            {
                float side = j % 2 == 0 ? 1 : -1;

                Transform branch = Box("Branch",
                    i + side * 0.6f,
                    y + Random.Range(2f, h),
                    0.15f, 2.4f,
                    "14262D", -19);

                branch.rotation =
                    Quaternion.Euler(0, 0, side * 48);
            }
        }

        Ground(3, y, 18, "172326", "405C48");
        Ground(20, y, 12, "172326", "405C48");
        Ground(37, y, 18, "172326", "405C48");

        Platform(6, y + 1.6f, 3);
        Platform(10, y + 2.8f, 3);
        Platform(13, y + 1.5f, 2);
        Platform(21, y + 1.7f, 4);
        Platform(27, y + 1.2f, 2);
        Platform(34, y + 2, 4);

        for (int i = 0; i < 60; i++)
        {
            float x = Random.Range(-4f, 46f);

            Box("Firefly",
                x,
                y + Random.Range(0.5f, 6f),
                0.055f, 0.055f,
                "96D9B1", -5);
        }

        SpawnEnemy(0, 7, y, 1);
        SpawnEnemy(1, 12, y + 3, 1);
        SpawnEnemy(1, 18, y + 3, 1);
        SpawnEnemy(2, 23, y + 1, 1);
        SpawnEnemy(0, 31, y, 1);
        SpawnEnemy(1, 36, y + 3, 1);
        SpawnEnemy(2, 39, y + 1, 1);

        CreateGate(42, y);
    }

    void BuildCastle()
    {
        float y = 32;

        Box("Castle background",
            20, y + 4,
            85, 16, "282333", -30);

        for (int i = -12; i < 60; i += 4)
        {
            Box("Pillar",
                i, y + 4,
                1.2f, 10,
                "403849", -20);

            Box("Pillar shadow",
                i - 0.4f, y + 4,
                0.3f, 10,
                "312A38", -19);

            Box("Pillar bottom",
                i, y + 0.4f,
                1.7f, 0.8f,
                "514657", -18);

            Box("Banner",
                i + 1.8f, y + 4,
                1.3f, 4,
                "741F32", -17);

            Box("Banner symbol",
                i + 1.8f, y + 4,
                0.18f, 2,
                "C29854", -16);

            Box("Banner symbol",
                i + 1.8f, y + 4.3f,
                0.8f, 0.18f,
                "C29854", -16);
        }

        Ground(4, y, 20, "26222B", "756779");
        Ground(22, y, 12, "26222B", "756779");
        Ground(38, y, 16, "26222B", "756779");

        Platform(7, y + 2, 4);
        Platform(12, y + 3.5f, 4);
        Platform(15, y + 1.5f, 2);
        Platform(20, y + 2, 4);
        Platform(25, y + 3.5f, 4);
        Platform(29, y + 1.7f, 2);
        Platform(34, y + 2, 4);

        SpawnEnemy(0, 6, y, 2);
        SpawnEnemy(0, 11, y, 2);
        SpawnEnemy(1, 15, y + 3, 2);
        SpawnEnemy(2, 20, y + 1, 2);
        SpawnEnemy(0, 24, y, 2);
        SpawnEnemy(1, 28, y + 3, 2);
        SpawnEnemy(2, 33, y + 1, 2);
        SpawnEnemy(0, 38, y, 2);

        CreateGate(42, y);
    }

    void BuildCasino()
    {
        float y = 48;

        Box("Casino background",
            18, y + 4,
            85, 16, "281522", -30);

        Ground(18, y, 58, "321D2A", "A77D3C");

        for (int i = -10; i < 55; i += 5)
        {
            Box("Curtains",
                i, y + 4,
                3, 9,
                "68182B", -20);

            Box("Gold trim",
                i - 1.4f, y + 4,
                0.12f, 9,
                "D2A24F", -19);

            Box("Gold trim",
                i + 1.4f, y + 4,
                0.12f, 9,
                "D2A24F", -19);

            Box("Lamp",
                i, y + 5,
                0.7f, 0.8f,
                "F2C475", -15);
        }

        for (int i = 0; i < 50; i++)
        {
            Box("Golden light",
                Random.Range(-8f, 45f),
                y + Random.Range(1f, 7f),
                0.08f, 0.08f,
                "FFDC7C", -10);
        }

        // Игровой автомат
        Box("Slot machine", 9, y + 1.8f,
            5, 3.6f, "B68A3E", 5);

        Box("Machine body", 9, y + 1.8f,
            4.7f, 3.3f, "8D253A", 6);

        Box("Slot screen", 9, y + 2.25f,
            4.2f, 1.6f, "211723", 7);

        for (int i = 0; i < 3; i++)
        {
            Box("Reel", 7.7f + i * 1.3f,
                y + 2.25f,
                1.1f, 1.3f,
                "EBD6A2", 8);
        }

        Box("Lever", 11.8f, y + 1.8f,
            0.12f, 1.8f, "AAAAAA", 6);

        Box("Lever ball", 11.8f, y + 2.8f,
            0.45f, 0.45f, "E53636", 7);

        CreateGate(42, y);
    }

    void CreateGate(float x, float y)
    {
        Box("Gate darkness",
            x, y + 2,
            2.6f, 4,
            "100F16", 3);

        Box("Gate left",
            x - 1.4f, y + 2,
            0.35f, 4.2f,
            "8B7253", 4);

        Box("Gate right",
            x + 1.4f, y + 2,
            0.35f, 4.2f,
            "8B7253", 4);

        Box("Gate top",
            x, y + 4,
            3.3f, 0.4f,
            "AF925C", 4);

        Box("Gate light",
            x, y + 2,
            0.12f, 3.7f,
            "E5BF73", 5);
    }

    void SpawnEnemy(int type, float x, float y, int area)
    {
        Enemy e = new Enemy();

        e.root = Group("Enemy", x, y);

        e.visual = Group("Enemy visual", 0, 0);
        e.visual.SetParent(e.root, false);

        e.home = e.root.position;
        e.type = type;
        e.zone = area;
        e.hp = type == 0 ? 3 : type == 1 ? 1 : 2;
        e.phase = Random.Range(0f, 10f);

        Transform v = e.visual;

        if (type == 0)
        {
            // Королевский солдат
            Box("Cape", -0.25f, 0.9f,
                0.65f, 1.5f, "652B32", 9, v);

            Box("Left foot", -0.18f, 0.16f,
                0.28f, 0.32f, "332925", 11, v);

            Box("Right foot", 0.18f, 0.16f,
                0.28f, 0.32f, "332925", 11, v);

            Box("Legs", 0, 0.45f,
                0.6f, 0.4f, "453A35", 10, v);

            Box("Armor", 0, 0.95f,
                0.85f, 0.8f, "626774", 12, v);

            Box("Armor light", 0.2f, 0.95f,
                0.2f, 0.72f, "90939B", 13, v);

            Box("Belt", 0, 0.7f,
                0.9f, 0.12f, "392B24", 14, v);

            Box("Helmet", 0, 1.6f,
                0.74f, 0.65f, "858A93", 14, v);

            Box("Visor", 0.1f, 1.6f,
                0.58f, 0.15f, "17171C", 15, v);

            Box("Eye", 0.25f, 1.6f,
                0.1f, 0.07f, "F99563", 16, v);

            Box("Helmet top", 0, 1.96f,
                0.45f, 0.14f, "621D29", 15, v);

            e.sword = Box("Sword", 0.68f, 1.05f,
                0.12f, 1.5f, "B7BBC0", 16, v);

            e.sword.localRotation =
                Quaternion.Euler(0, 0, -30);
        }

        if (type == 1)
        {
            // Летучая мышь
            Box("Bat body", 0, 0,
                0.55f, 0.56f, "251C32", 14, v);

            Box("Bat head", 0, 0.22f,
                0.52f, 0.34f, "382442", 15, v);

            Box("Ear", -0.19f, 0.45f,
                0.13f, 0.28f, "392743", 15, v);

            Box("Ear", 0.19f, 0.45f,
                0.13f, 0.28f, "392743", 15, v);

            Box("Eye", -0.12f, 0.22f,
                0.09f, 0.09f, "FF403C", 16, v);

            Box("Eye", 0.12f, 0.22f,
                0.09f, 0.09f, "FF403C", 16, v);

            e.wingA = Box("Wing",
                -0.55f, 0,
                0.83f, 0.34f, "4D335A", 13, v);

            e.wingB = Box("Wing",
                0.55f, 0,
                0.83f, 0.34f, "4D335A", 13, v);
        }

        if (type == 2)
        {
            // Призрак
            Box("Ghost", 0, 0,
                0.84f, 1.3f, "78B3ABBB", 13, v);

            Box("Ghost head", 0, 0.55f,
                0.72f, 0.55f, "A1D3C6CC", 14, v);

            Box("Face", 0.1f, 0.35f,
                0.55f, 0.45f, "192D36", 15, v);

            Box("Eye", 0, 0.42f,
                0.1f, 0.13f, "ACFFF0", 16, v);

            Box("Eye", 0.23f, 0.42f,
                0.1f, 0.13f, "ACFFF0", 16, v);

            for (int i = 0; i < 4; i++)
            {
                Box("Ghost tail",
                    -0.3f + i * 0.2f,
                    -0.67f,
                    0.12f,
                    Random.Range(0.3f, 0.7f),
                    "79BFB099", 12, v);
            }
        }

        enemies.Add(e);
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

    bool PressR()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null &&
            Keyboard.current.rKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.R);
#endif
    }

    void Update()
    {
        if (!ready || player == null || game == null)
            return;

        float dt = Time.deltaTime;

        messageTime -= dt;
        invulnerable -= dt;

        if (!BogdanCampaign.Active && !BogdanStoryAndZones.IsInDialogue && PressR())
        {
            hp = 5;
            zone = 0;
            coins = 15;
            spinning = false;
            casinoResult = "";

            foreach (Enemy e in enemies)
            {
                e.dead = false;
                e.hp = e.type == 0 ? 3 :
                    e.type == 1 ? 1 : 2;

                if (e.root != null)
                {
                    e.root.position = e.home;
                    e.root.gameObject.SetActive(true);
                }
                e.hurt = 0;
                e.hit = false;
            }

            if (knight != null)
                knight.position = new Vector3(35, 0, 0);
            Teleport(0);
            return;
        }

        float attack = game.AttackTimer;

        if (attack > previousAttack + 0.05f)
        {
            foreach (Enemy e in enemies)
                e.hit = false;
        }

        previousAttack = attack;

        if (zone == 0)
            UpdateKnightMovement(dt);

        foreach (Enemy e in enemies)
        {
            if (!e.dead && e.zone == zone)
                UpdateEnemy(e, dt, attack);
        }

        // Не даём упасть на предыдущую локацию
        if (zone > 0 &&
            player.position.y < zone * 16 - 4)
        {
            HurtPlayer(1);
            Teleport(zone);
        }

        if (!BogdanCampaign.Active && !BogdanStoryAndZones.IsInDialogue &&
            Mathf.Abs(player.position.x - 42) < 1.7f && PressE())
        {
            if (zone == 0 && !game.KnightDead)
            {
                Say("Сначала разберись с рыцарем.");
            }
            else
            {
                zone = (zone + 1) % 4;
                Teleport(zone);
                hp = BogdanHollowCombat.Instance != null ? BogdanHollowCombat.Instance.GetMaxPlayerHP() : 5;

                Say(zones[zone]);
            }
        }

        if (zone == 3)
        {
            if (!BogdanStoryAndZones.IsInDialogue &&
                Mathf.Abs(player.position.x - 9) < 3
                && PressE() && !spinning)
            {
                StartCasino();
            }

            UpdateCasino(dt);
        }

        // Мигание при получении урона
        bool show = invulnerable <= 0 ||
            Mathf.Sin(Time.time * 35) > -0.25f;

        if (body != null && body.gameObject.activeSelf != show)
            body.gameObject.SetActive(show);
    }

    void UpdateKnightMovement(float dt)
    {
        if (game.KnightDead || knight == null)
            return;

        float distance =
            player.position.x - knight.position.x;

        Vector3 pos = knight.position;

        if (Mathf.Abs(distance) < 7 &&
            Mathf.Abs(distance) > 2.4f)
        {
            pos.x += Mathf.Sign(distance) * 1.35f * dt;
        }
        else if (Mathf.Abs(distance) >= 7)
        {
            pos.x += knightDirection * 0.85f * dt;

            if (pos.x > 38)
                knightDirection = -1;

            if (pos.x < 32)
                knightDirection = 1;
        }

        pos.x = Mathf.Clamp(pos.x, 30, 40);

        knight.position = pos;

        knight.localScale = new Vector3(
            distance > 0 ? -1 : 1, 1, 1);
    }

    void UpdateEnemy(Enemy e, float dt, float attack)
    {
        if (e == null || e.root == null || e.visual == null || body == null || spear == null)
            return;

        Vector3 pos = e.root.position;

        float dx = player.position.x - pos.x;
        float abs = Mathf.Abs(dx);

        bool isSpecialControlled = e.hurt > 100f;

        e.phase += dt;

        if (!isSpecialControlled)
            e.hurt -= dt;
        e.cooldown -= dt;

        if (!isSpecialControlled && e.hurt <= 0)
        {
            if (e.type == 0)
            {
                // Солдат патрулирует и преследует
                if (abs < 5f)
                {
                    e.direction = Mathf.Sign(dx);

                    if (abs > 1.1f)
                        pos.x += e.direction * 2.1f * dt;
                }
                else
                {
                    pos.x += e.direction * 1.2f * dt;

                    if (pos.x > e.home.x + 2)
                        e.direction = -1;

                    if (pos.x < e.home.x - 2)
                        e.direction = 1;
                }

                pos.x = Mathf.Clamp(
                    pos.x,
                    e.home.x - 2.5f,
                    e.home.x + 2.5f);

                e.visual.localPosition = new Vector3(
                    0,
                    Mathf.Abs(Mathf.Sin(e.phase * 8))
                        * 0.065f,
                    0);

                float angle = abs < 1.8f
                    ? -75f + Mathf.Sin(e.phase * 9) * 35
                    : -25f;

                e.sword.localRotation =
                    Quaternion.Euler(0, 0, angle);
            }
            else if (e.type == 1)
            {
                // Летучая мышь пикирует на игрока
                if (abs < 7)
                {
                    Vector3 target =
                        player.position +
                        new Vector3(0, 1.15f, 0);

                    pos = Vector3.MoveTowards(
                        pos, target, 3.1f * dt);
                }
                else
                {
                    Vector3 target = e.home +
                        new Vector3(
                            Mathf.Sin(e.phase) * 2,
                            Mathf.Sin(e.phase * 2) * 0.5f,
                            0);

                    pos = Vector3.MoveTowards(
                        pos, target, 2f * dt);
                }

                float flap = Mathf.Sin(e.phase * 22) * 42;

                e.wingA.localRotation =
                    Quaternion.Euler(0, 0, flap);

                e.wingB.localRotation =
                    Quaternion.Euler(0, 0, -flap);
            }
            else
            {
                // Призрак проходит сквозь платформы
                if (abs < 8)
                {
                    Vector3 target = player.position +
                        new Vector3(
                            0,
                            1.2f + Mathf.Sin(e.phase * 4) * 0.3f,
                            0);

                    pos = Vector3.MoveTowards(
                        pos, target, 1.7f * dt);
                }
                else
                {
                    pos.y = e.home.y +
                        Mathf.Sin(e.phase * 3) * 0.4f;
                }

                e.direction = Mathf.Sign(dx);
            }

            e.root.position = pos;

            e.visual.localScale = new Vector3(
                e.direction == 0 ? 1 : e.direction,
                1, 1);
        }

        Vector3 targetCenter = pos +
            Vector3.up * (e.type == 0 ? 1 : 0);

        Vector3 weaponCenter =
            player.position + Vector3.up * 1.05f;

        float verticalDistance =
            Mathf.Abs(targetCenter.y - weaponCenter.y);

        float facing = Mathf.Sign(body.localScale.x);

        float thrust = spear.localPosition.x;

        // Попадание копьём
        if (attack > 0 &&
            thrust > 0.55f &&
            !e.hit &&
            dx * facing < 0.15f &&
            abs < 2.6f + thrust &&
            verticalDistance < 0.85f)
        {
            e.hit = true;
            e.hp--;
            if (!isSpecialControlled)
                e.hurt = 0.2f;

            e.root.position +=
                Vector3.right * facing * 0.45f;

            StartCoroutine(EnemyFlash(e));

            if (e.hp <= 0)
            {
                KillEnemy(e);
                return;
            }
        }

        // Урон Богдану
        float range = e.type == 0 ? 1.35f : 0.85f;

        if (!isSpecialControlled &&
            abs < range &&
            verticalDistance < 0.95f &&
            e.cooldown <= 0 &&
            e.hurt <= 0 &&
            invulnerable <= 0)
        {
            e.cooldown = 1.4f;

            HurtPlayer(1);
        }
    }

    IEnumerator EnemyFlash(Enemy e)
    {
        if (e == null || e.visual == null)
            yield break;

        SpriteRenderer[] parts =
            e.visual.GetComponentsInChildren<SpriteRenderer>();

        Color[] original = new Color[parts.Length];

        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] == null || parts[i].gameObject.name == "DeadCellsSprite")
                continue;
            original[i] = parts[i].color;
            parts[i].color = Color.white;
        }

        yield return new WaitForSecondsRealtime(0.09f);

        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] != null && parts[i].gameObject.name != "DeadCellsSprite")
                parts[i].color = original[i];
        }
    }

    void KillEnemy(Enemy e)
    {
        e.dead = true;

        int reward = e.type == 0 ? 5 :
            e.type == 1 ? 3 : 7;

        coins += reward;

        Vector3 center = e.root.position +
            Vector3.up * (e.type == 0 ? 1 : 0);

        for (int i = 0; i < 13; i++)
        {
            Transform particle = Box(
                "Death particle",
                center.x, center.y,
                0.11f, 0.11f,
                i % 2 == 0 ? "EBC272" : "FFFFFF",
                80);

            StartCoroutine(Particle(particle));
        }

        e.root.gameObject.SetActive(false);

        Say("+" + reward + " монет");
    }

    IEnumerator Particle(Transform p)
    {
        Vector3 velocity = new Vector3(
            Random.Range(-4f, 4f),
            Random.Range(2f, 7f),
            0);

        float t = 0;

        while (t < 0.45f && p != null)
        {
            t += Time.deltaTime;

            velocity.y -= 20 * Time.deltaTime;

            p.position += velocity * Time.deltaTime;

            yield return null;
        }

        if (p != null)
            Destroy(p.gameObject);
    }

    void HurtPlayer(int damage)
    {
        if (invulnerable > 0)
            return;

        hp -= damage;
        invulnerable = 1.2f;

        if (hp <= 0)
        {
            hp = BogdanHollowCombat.Instance != null ? BogdanHollowCombat.Instance.GetMaxPlayerHP() : 5;

            Teleport(zone);

            Say("Ну да, тут точно не подкрутка.");
        }
        else
        {
            Say("-1 здоровье");
        }
    }

    void Teleport(int area)
    {
        Vector3 pos = new Vector3(
            0, area * 16 + 0.15f, 0);

        player.position = pos;

        if (game != null)
        {
            game.VelocityY = 0f;
            game.VelocityX = 0f;
        }

        if (cam != null)
            cam.transform.position = new Vector3(0, pos.y + 3, -10);

        invulnerable = 1f;
    }

    void Say(string text)
    {
        message = text;
        messageTime = 1.7f;
    }

    void StartCasino()
    {
        if (coins < 5)
        {
            casinoResult =
                "Недостаточно монет. Иди работай.";
            return;
        }

        coins -= 5;

        spinning = true;
        casinoTimer = 1.5f;

        casinoResult = "Система рассчитывает подкрутку...";
    }

    void UpdateCasino(float dt)
    {
        if (!spinning)
            return;

        casinoTimer -= dt;

        for (int i = 0; i < 3; i++)
            reels[i] = Random.Range(1, 5);

        if (casinoTimer > 0)
            return;

        spinning = false;

        if (reels[0] == reels[1] &&
            reels[1] == reels[2])
        {
            coins += 30;
            casinoResult = "ДЖЕКПОТ! +30 монет!";
        }
        else if (reels[0] == reels[1] ||
                 reels[1] == reels[2] ||
                 reels[0] == reels[2])
        {
            coins += 5;
            casinoResult = "Вернули ставку.";
        }
        else
        {
            casinoResult = "ПОДКРУТКА! -5 монет.";
        }
    }

    void OnGUI()
    {
        if (!ready || player == null)
            return;

        if (guiStyle == null)
            guiStyle = new GUIStyle(GUI.skin.label);

        GUIStyle style = guiStyle;

        style.fontSize = Mathf.Max(
            15, Screen.height / 38);

        style.fontStyle = FontStyle.Bold;
        style.alignment = TextAnchor.MiddleLeft;

        // Полоски здоровья
        int maxHp = BogdanHollowCombat.Instance != null ? BogdanHollowCombat.Instance.GetMaxPlayerHP() : 5;
        for (int i = 0; i < maxHp; i++)
        {
            GUI.color = i < hp
                ? C("BC3548")
                : C("3C292E");

            GUI.DrawTexture(
                new Rect(22 + i * 33, 22, 27, 24),
                Texture2D.whiteTexture);

            if (i < hp)
            {
                GUI.color = C("E96368");

                GUI.DrawTexture(
                    new Rect(22 + i * 33, 22, 27, 5),
                    Texture2D.whiteTexture);
            }
        }

        GUI.color = Color.white;

        style.normal.textColor = C("F0C567");

        GUI.Label(
            new Rect(22, 52, 350, 35),
            "ЗОЛОТО: " + coins,
            style);

        style.alignment = TextAnchor.MiddleRight;

        style.normal.textColor = C("D9C7A5");

        if (zone >= 0 && zone < zones.Length)
        {
            GUI.Label(
                new Rect(Screen.width - 360,
                    15, 340, 40),
                zones[zone],
                style);
        }

        style.alignment = TextAnchor.MiddleCenter;

        if (messageTime > 0)
        {
            GUI.Label(
                new Rect(0, 130, Screen.width, 40),
                message,
                style);
        }

        if (!BogdanCampaign.Active && !BogdanStoryAndZones.IsInDialogue &&
            Mathf.Abs(player.position.x - 42) < 2)
        {
            string next = zones[(zone + 1) % 4];

            GUI.Label(
                new Rect(0, Screen.height * 0.27f,
                    Screen.width, 50),
                "[E]  " + next,
                style);
        }

        if (zone == 3)
        {
            style.fontSize = 26;
            style.normal.textColor = C("FFCF65");

            GUI.Label(
                new Rect(0, 65, Screen.width, 60),
                "КАЗИНО ПОДКРУТКИ",
                style);

            if (!BogdanStoryAndZones.IsInDialogue && Mathf.Abs(player.position.x - 9) < 3)
            {
                style.fontSize = 20;

                GUI.Label(
                    new Rect(0, Screen.height - 160,
                        Screen.width, 45),
                    "[E] Крутить — 5 игровых монет",
                    style);

                GUI.Label(
                    new Rect(0, Screen.height - 115,
                        Screen.width, 40),
                    casinoResult,
                    style);
            }

            if (cam != null)
            {
                for (int i = 0; i < 3; i++)
                {
                    Vector3 screen = cam.WorldToScreenPoint(
                        new Vector3(
                            7.7f + i * 1.3f,
                            50.25f, 0));

                    style.fontSize = 32;
                    style.normal.textColor = C("652038");

                    GUI.Label(
                        new Rect(
                            screen.x - 30,
                            Screen.height - screen.y - 30,
                            60, 60),
                        reels[i].ToString(),
                        style);
                }
            }
        }
    }
}
