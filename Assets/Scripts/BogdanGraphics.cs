using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

[DefaultExecutionOrder(1200)]
public class BogdanGraphics : MonoBehaviour
{
    static BindingFlags flags =
        BindingFlags.Instance |
        BindingFlags.Public |
        BindingFlags.NonPublic;

    OstrieGenerator game;
    BogdanExpansion expansion;
    BogdanAdventure adventure;
    BogdanApocalypse apocalypse;
    BogdanSaveRoom save;
    BogdanCampaign campaign;

    Camera cam;
    Transform player;
    Transform spear;

    Sprite pixel;
    Sprite glow;

    Texture2D vignette;

    bool ready;

    int currentRoom = -100;
    int lastBossID = -1;

    Transform currentBoss;
    Transform bossDecoration;

    Transform spearLight;

    float scanTimer;

    class Dust
    {
        public SpriteRenderer sr;
        public float speed;
        public float phase;
        public float size;
        public Vector2 position;
    }

    class Orb
    {
        public Transform root;
        public float angle;
        public float radius;
        public int direction;
    }

    class Trail
    {
        public SpriteRenderer sr;
        public float life;
    }

    List<Dust> dust = new List<Dust>();
    List<Orb> orbs = new List<Orb>();
    List<Trail> trails = new List<Trail>();

    HashSet<Transform> decorated =
        new HashSet<Transform>();

    Dictionary<Transform, int> specials =
        new Dictionary<Transform, int>();

    SpriteRenderer[] fog = new SpriteRenderer[6];

    SpriteRenderer bossAura;
    SpriteRenderer bossAura2;

    Color atmosphere;
    Color bossColor;

    float trailTimer;

    readonly string[] themes =
    {
        "F29458",
        "81D8AB",
        "A5B4E0",
        "FFD267",
        "69CED7",
        "FFE5A1",
        "559DFF",
        "E54752",
        "A7B6CE",
        "F68748",
        "91E6FF",
        "C14D96",
        "A9ED84",
        "FFF0B0"
    };

    readonly string[] bossColors =
    {
        "EAC477",
        "64DFDB",
        "87D65A",
        "B7D9FF",
        "FFD13D",
        "FF354B",
        "F99C42",
        "B779FF",
        "D48758",
        "EF65CF",
        "6EBFFF",
        "C32138",
        "FFF0A2"
    };

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (FindFirstObjectByType<BogdanGraphics>() == null)
        {
            new GameObject("BOGDAN - Graphics 1.1")
                .AddComponent<BogdanGraphics>();
        }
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

            apocalypse =
                FindFirstObjectByType<BogdanApocalypse>();

            save =
                FindFirstObjectByType<BogdanSaveRoom>();

            campaign =
                FindFirstObjectByType<BogdanCampaign>();

            if (game != null &&
                expansion != null &&
                apocalypse != null &&
                adventure != null &&
                campaign != null &&
                BogdanCampaign.Active &&
                Camera.main != null)
                break;

            yield return null;
        }

        cam = Camera.main;

        player = Get(game, "player") as Transform;
        spear = Get(game, "spear") as Transform;

        CreateTextures();

        CreateAtmosphere();

        RegisterSpecials();
        DecorateEnemies();
        DecorateKnight();

        if (spear != null)
        {
            spearLight = Light(
                spear,
                1.9f,
                0,
                1.1f,
                0.45f,
                Hex("FFE4A4"),
                0.12f,
                35
            ).transform;
        }

        CreateTrails();

        ready = true;
    }

    object Get(object target, string field)
    {
        if (target == null)
            return null;

        FieldInfo f =
            target.GetType().GetField(field, flags);

        return f == null ? null : f.GetValue(target);
    }

    int Int(object target, string field)
    {
        object value = Get(target, field);
        return value is int n ? n : 0;
    }

    float Float(object target, string field)
    {
        object value = Get(target, field);
        return value is float n ? n : 0;
    }

    bool Bool(object target, string field)
    {
        object value = Get(target, field);
        return value is bool b && b;
    }

    Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(
            "#" + hex, out Color c);

        return c;
    }

    Color Alpha(Color c, float a)
    {
        c.a = a;
        return c;
    }

    void CreateTextures()
    {
        Texture2D white = new Texture2D(1, 1);

        white.SetPixel(0, 0, Color.white);
        white.filterMode = FilterMode.Point;
        white.Apply();

        pixel = Sprite.Create(
            white,
            new Rect(0, 0, 1, 1),
            Vector2.one * 0.5f,
            1
        );

        int size = 64;

        Texture2D soft = new Texture2D(
            size,
            size,
            TextureFormat.RGBA32,
            false
        );

        soft.wrapMode = TextureWrapMode.Clamp;

        for (int x = 0; x < size; x++)
        {
            for (int y = 0; y < size; y++)
            {
                float dx = (x - 31.5f) / 32f;
                float dy = (y - 31.5f) / 32f;

                float d = Mathf.Sqrt(dx * dx + dy * dy);

                float a = Mathf.Pow(
                    Mathf.Clamp01(1 - d), 2.4f);

                soft.SetPixel(
                    x, y,
                    new Color(1, 1, 1, a)
                );
            }
        }

        soft.Apply();

        glow = Sprite.Create(
            soft,
            new Rect(0, 0, size, size),
            Vector2.one * 0.5f,
            size,
            0,
            SpriteMeshType.FullRect
        );

        vignette = new Texture2D(
            128,
            128,
            TextureFormat.RGBA32,
            false
        );

        vignette.wrapMode = TextureWrapMode.Clamp;

        for (int x = 0; x < 128; x++)
        {
            for (int y = 0; y < 128; y++)
            {
                float dx = (x - 63.5f) / 64f;
                float dy = (y - 63.5f) / 64f;

                float d = Mathf.Sqrt(dx * dx + dy * dy);

                float a = Mathf.SmoothStep(
                    0,
                    0.54f,
                    Mathf.InverseLerp(0.45f, 1.42f, d)
                );

                vignette.SetPixel(
                    x, y,
                    new Color(0.02f, 0.01f, 0.04f, a)
                );
            }
        }

        vignette.Apply();
    }

    Transform Group(Transform parent, string name)
    {
        Transform t = new GameObject(name).transform;

        t.SetParent(parent, false);

        return t;
    }

    SpriteRenderer Draw(
        Transform parent,
        float x,
        float y,
        float w,
        float h,
        Color color,
        int order,
        Sprite sprite)
    {
        Transform t = Group(parent, "Graphics detail");

        t.localPosition = new Vector3(x, y, 0);
        t.localScale = new Vector3(w, h, 1);

        SpriteRenderer sr =
            t.gameObject.AddComponent<SpriteRenderer>();

        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = order;

        return sr;
    }

    SpriteRenderer Box(
        Transform parent,
        float x,
        float y,
        float w,
        float h,
        Color color,
        int order = 45)
    {
        return Draw(
            parent, x, y, w, h,
            color, order, pixel);
    }

    SpriteRenderer Light(
        Transform parent,
        float x,
        float y,
        float w,
        float h,
        Color color,
        float alpha,
        int order)
    {
        return Draw(
            parent, x, y, w, h,
            Alpha(color, alpha),
            order, glow);
    }

    void CreateAtmosphere()
    {
        for (int i = 0; i < 80; i++)
        {
            Dust d = new Dust();

            d.size = Random.Range(0.018f, 0.065f);

            d.sr = Box(
                transform, 0, 0,
                d.size, d.size,
                Color.white, 65);

            d.position = new Vector2(
                Random.value,
                Random.value
            );

            d.speed = Random.Range(0.015f, 0.075f);
            d.phase = Random.Range(0f, 100f);

            dust.Add(d);
        }

        for (int i = 0; i < fog.Length; i++)
        {
            fog[i] = Light(
                transform,
                0,
                0,
                10 + i * 2,
                1.7f + i * 0.35f,
                Color.white,
                0.07f,
                32
            );
        }
    }

    int Room()
    {
        if (Bool(save, "inside"))
            return 6;

        int r = Int(adventure, "room");

        if (r >= 4)
            return r;

        return Int(expansion, "zone");
    }

    void UpdateAtmosphere(int state)
    {
        int room = Room();

        if (room != currentRoom)
        {
            currentRoom = room;

            atmosphere = Hex(
                themes[Mathf.Clamp(
                    room, 0, themes.Length - 1)]
            );
        }

        Color c = state == 3
            ? bossColor
            : atmosphere;

        float time = Time.time;

        float height = cam.orthographicSize * 2;
        float width = height * cam.aspect;

        Vector3 center = cam.transform.position;

        bool ice = room == 10;
        bool calm = room == 6;

        for (int i = 0; i < dust.Count; i++)
        {
            Dust d = dust[i];

            bool visible = !calm || i < 20;

            d.sr.enabled = visible;

            if (!visible)
                continue;

            float direction = ice ? -1 : 1;

            d.position.y = Mathf.Repeat(
                d.position.y +
                d.speed * direction * Time.deltaTime,
                1
            );

            d.position.x = Mathf.Repeat(
                d.position.x -
                Time.deltaTime * 0.014f,
                1
            );

            float wave =
                Mathf.Sin(time * 1.2f + d.phase);

            float x = center.x +
                (d.position.x - 0.5f) * width +
                wave * 0.22f;

            float y = center.y +
                (d.position.y - 0.5f) * height;

            d.sr.transform.position =
                new Vector3(x, y, 0);

            Color particle = Color.Lerp(
                c,
                Color.white,
                i % 4 == 0 ? 0.7f : 0.15f
            );

            d.sr.color = Alpha(
                particle,
                0.24f +
                Mathf.Abs(wave) * 0.39f
            );
        }

        for (int i = 0; i < fog.Length; i++)
        {
            float wave = Mathf.Sin(
                time * 0.12f + i * 1.8f);

            fog[i].transform.position =
                new Vector3(
                    center.x + wave * width * 0.45f,
                    center.y - 3.4f +
                    i * 0.36f +
                    Mathf.Sin(time * 0.25f + i) * 0.2f,
                    0
                );

            fog[i].color = Alpha(
                c, calm ? 0.035f : 0.085f);
        }
    }

    void RegisterSpecials()
    {
        IList list =
            Get(campaign, "newEnemies") as IList;

        if (list == null)
            return;

        foreach (object e in list)
        {
            Transform root =
                Get(e, "root") as Transform;

            if (root != null)
                specials[root] = Int(e, "type");
        }
    }

    float VisualHeight(Transform visual)
    {
        float top = 0;
        bool found = false;

        SpriteRenderer[] sprites =
            visual.GetComponentsInChildren<SpriteRenderer>(
                true);

        foreach (SpriteRenderer sr in sprites)
        {
            if (!sr.enabled ||
                !sr.gameObject.activeSelf)
                continue;

            Vector3 p = visual.InverseTransformPoint(
                sr.bounds.max);

            if (p.y > top)
                top = p.y;

            found = true;
        }

        if (!found || top < 0.2f)
            return 1f;

        return Mathf.Clamp(top, 0.3f, 2.4f);
    }

    void DecorateEnemies()
    {
        IList list = Get(expansion, "enemies") as IList;

        if (list == null)
            return;

        int index = 0;

        foreach (object enemy in list)
        {
            index++;

            Transform root =
                Get(enemy, "root") as Transform;

            Transform visual =
                Get(enemy, "visual") as Transform;

            if (root == null || decorated.Contains(root))
                continue;

            if (visual == null)
                visual = root;

            decorated.Add(root);

            int type = Int(enemy, "type");
            int zone = Int(enemy, "zone");

            float top = VisualHeight(visual);

            Transform detail =
                Group(visual, "Enemy equipment");

            Color accent = Hex(
                themes[Mathf.Clamp(
                    zone, 0, themes.Length - 1)]
            );

            Color dark = Hex("241E2D");
            Color steel = Hex("878698");
            Color gold = Hex("C89B54");

            int variant = (index + zone) % 3;

            if (specials.TryGetValue(
                root, out int special))
            {
                if (special == 0)
                {
                    // Арбалетчик

                    Box(detail, 0, top,
                        0.66f, 0.14f, dark);

                    Box(detail, 0, top + 0.08f,
                        0.42f, 0.15f, steel);

                    Box(detail, 0, top + 0.17f,
                        0.22f, 0.08f, accent);

                    Box(detail, 0.25f, top - 0.27f,
                        0.18f, 0.25f, gold);

                    Box(detail, -0.25f, top - 0.27f,
                        0.18f, 0.25f, steel);

                    if (variant == 1)
                    {
                        Box(detail, 0.12f, top + 0.27f,
                            0.09f, 0.23f, accent);
                    }
                }
                else
                {
                    // Маг в капюшоне

                    for (int i = 0; i < 5; i++)
                    {
                        Box(detail,
                            i * 0.035f,
                            top + i * 0.07f,
                            0.55f - i * 0.1f,
                            0.085f,
                            Color.Lerp(
                                dark, accent, i * 0.13f));
                    }

                    Box(detail, 0, top + 0.02f,
                        0.64f, 0.07f, gold);

                    Light(detail, 0, top,
                        2, 2, accent, 0.22f, 39);

                    Rune(detail,
                        0, top + 0.62f,
                        0.045f, accent,
                        variant);
                }

                continue;
            }

            if (type == 0)
            {
                // Солдаты

                if (variant == 0)
                {
                    Box(detail, 0, top,
                        0.62f, 0.12f, steel);

                    Box(detail, 0, top + 0.1f,
                        0.35f, 0.18f, dark);

                    Box(detail, 0, top + 0.23f,
                        0.09f, 0.23f, accent);

                    Box(detail, 0.09f, top + 0.33f,
                        0.23f, 0.09f, accent);
                }
                else if (variant == 1)
                {
                    Horns(detail, top, accent, 0.8f);
                }
                else
                {
                    Box(detail, 0, top,
                        0.58f, 0.13f, gold);

                    for (int j = -1; j <= 1; j++)
                    {
                        Box(detail,
                            j * 0.2f, top + 0.1f,
                            0.09f, 0.2f, gold);
                    }
                }

                for (int side = -1; side <= 1; side += 2)
                {
                    Box(detail, side * 0.33f,
                        top - 0.36f,
                        0.23f, 0.17f, steel);

                    Box(detail, side * 0.33f,
                        top - 0.29f,
                        0.24f, 0.05f, accent);
                }
            }
            else if (type == 1)
            {
                // Летучие твари

                for (int side = -1; side <= 1; side += 2)
                {
                    Box(detail,
                        side * 0.15f,
                        top - 0.03f,
                        0.09f, 0.24f, dark);

                    Box(detail,
                        side * 0.15f,
                        top + 0.08f,
                        0.07f, 0.07f, accent);
                }

                Light(detail, 0, top - 0.19f,
                    1.3f, 0.8f, accent, 0.22f, 33);
            }
            else
            {
                // Призраки

                Light(detail, 0, top - 0.45f,
                    2.4f, 2.8f, accent, 0.25f, 35);

                Rune(detail, 0, top + 0.22f,
                    0.06f, accent, variant);

                for (int side = -1; side <= 1; side += 2)
                {
                    Box(detail,
                        side * 0.16f, top - 0.1f,
                        0.05f, 0.35f,
                        Alpha(accent, 0.65f));
                }
            }
        }
    }

    void Horns(
        Transform parent,
        float y,
        Color color,
        float scale)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            for (int j = 0; j < 5; j++)
            {
                Box(parent,
                    side * (0.22f + j * 0.06f) * scale,
                    y + j * 0.085f * scale,
                    (0.16f - j * 0.02f) * scale,
                    0.12f * scale,
                    Color.Lerp(
                        Hex("40303B"), color, j / 4f));
            }
        }
    }

    void DecorateKnight()
    {
        Transform knight =
            Get(game, "knightBody") as Transform;

        if (knight == null)
            return;

        float top = VisualHeight(knight);

        Transform d =
            Group(knight, "Velvet royal equipment");

        Color gold = Hex("EDC473");
        Color red = Hex("A51D34");

        for (int i = 0; i < 7; i++)
        {
            Box(d,
                -i * 0.075f,
                top + 0.12f +
                Mathf.Sin(i * 0.48f) * 0.2f,
                0.14f, 0.16f, red);
        }

        Box(d, 0, top,
            0.18f, 0.24f, gold);

        Light(d, 0, top - 0.6f,
            3.2f, 3.2f, gold, 0.12f, 15);
    }

    void Rune(
        Transform parent,
        float x,
        float y,
        float s,
        Color c,
        int type)
    {
        string[] pattern;

        switch (type % 6)
        {
            case 0:
                pattern = new string[]
                {
                    "..X..",
                    ".XXX.",
                    "XXXXX",
                    "..X..",
                    "..X.."
                };
                break;

            case 1:
                pattern = new string[]
                {
                    "X...X",
                    ".X.X.",
                    "..X..",
                    ".X.X.",
                    "X...X"
                };
                break;

            case 2:
                pattern = new string[]
                {
                    "..X..",
                    ".X.X.",
                    "X...X",
                    ".X.X.",
                    "..X.."
                };
                break;

            case 3:
                pattern = new string[]
                {
                    "X.X.X",
                    "X.X.X",
                    "XXXXX",
                    "..X..",
                    "..X.."
                };
                break;

            case 4:
                pattern = new string[]
                {
                    ".XXX.",
                    "X...X",
                    "X.X.X",
                    "X...X",
                    ".XXX."
                };
                break;

            default:
                pattern = new string[]
                {
                    "X...X",
                    "XX.XX",
                    ".XXX.",
                    "..X..",
                    "XXXXX"
                };
                break;
        }

        for (int row = 0; row < 5; row++)
        {
            for (int col = 0; col < 5; col++)
            {
                if (pattern[row][col] == 'X')
                {
                    Box(parent,
                        x + (col - 2) * s,
                        y + (2 - row) * s,
                        s, s, c, 54);
                }
            }
        }
    }

    void BuildBoss(Transform boss, int id)
    {
        if (bossDecoration != null)
            Destroy(bossDecoration.gameObject);

        orbs.Clear();

        currentBoss = boss;
        lastBossID = id;

        bossColor = Hex(
            bossColors[Mathf.Clamp(id, 0, 12)]
        );

        bossDecoration =
            Group(boss, "Divine Regalia");

        Transform d = bossDecoration;

        Color c = bossColor;
        Color gold = Hex("E9BD62");
        Color white = Hex("FFF2D8");
        Color dark = Hex("2A1D35");

        float h = id == 12 ? 3.1f : 2.55f;

        bossAura = Light(
            d, 0, 1.4f,
            5.5f, 5.5f,
            c, 0.27f, 12);

        bossAura2 = Light(
            d, 0, 1.4f,
            3.6f, 4.5f,
            c, 0.15f, 13);

        switch (id)
        {
            case 0:

                // Пётр — каменная корона

                for (int i = -2; i <= 2; i++)
                {
                    Box(d, i * 0.17f, h,
                        0.15f,
                        0.25f + (i % 2 == 0
                        ? 0.16f : 0),
                        gold);
                }
                break;

            case 1:

                // Андрей — бирюзовые рога

                Horns(d, h, c, 1.5f);

                Rune(d, 0, h + 0.32f,
                    0.08f, c, 1);
                break;

            case 2:

                // Иаков — лесные ветви

                for (int side = -1; side <= 1; side += 2)
                {
                    for (int j = 0; j < 6; j++)
                    {
                        Box(d,
                            side * (0.2f + j * 0.11f),
                            h + j * 0.095f,
                            0.14f, 0.13f, c);

                        if (j % 2 == 0)
                        {
                            Box(d,
                                side * (0.2f + j * 0.11f),
                                h + j * 0.095f + 0.13f,
                                0.07f, 0.24f, gold);
                        }
                    }
                }
                break;

            case 3:

                // Иоанн — священный крест

                Box(d, 0, h + 0.2f,
                    0.1f, 0.85f, white);

                Box(d, 0, h + 0.32f,
                    0.55f, 0.1f, white);

                Light(d, 0, h + 0.3f,
                    2.3f, 2.3f, c, 0.4f, 40);
                break;

            case 4:

                // Филипп — золотая корона

                Crown(d, h, gold, 7);

                Box(d, 0, h,
                    0.18f, 0.16f, Hex("EA4052"));
                break;

            case 5:

                // Варфоломей — кровавые шипы

                Horns(d, h, c, 1.8f);

                for (int j = -2; j <= 2; j++)
                {
                    Box(d, j * 0.15f, h,
                        0.07f, 0.42f, c);
                }
                break;

            case 6:

                // Матфей — сборщик золота

                Box(d, 0, h,
                    0.8f, 0.09f, gold);

                Box(d, 0, h + 0.19f,
                    0.48f, 0.34f, dark);

                Box(d, 0, h + 0.09f,
                    0.5f, 0.08f, c);

                Rune(d, 0, h + 0.53f,
                    0.06f, gold, 4);
                break;

            case 7:

                // Фома — око пустоты

                for (int i = 0; i < 18; i++)
                {
                    float a = i * Mathf.PI * 2 / 18;

                    Box(d,
                        Mathf.Cos(a) * 0.55f,
                        h + Mathf.Sin(a) * 0.25f,
                        0.09f, 0.09f, c);
                }

                Box(d, 0, h,
                    0.1f, 0.34f, white);
                break;

            case 8:

                // Иаков Подземный

                for (int i = -3; i <= 3; i++)
                {
                    Box(d, i * 0.13f, h,
                        0.125f,
                        0.2f + Mathf.Abs(i) * 0.1f,
                        i % 2 == 0 ? c : gold);
                }
                break;

            case 9:

                // Фаддей — проклятая корона

                Horns(d, h, c, 1.2f);

                Rune(d, 0, h + 0.4f,
                    0.105f, c, 5);

                Light(d, 0, h + 0.4f,
                    2, 2, c, 0.35f, 40);
                break;

            case 10:

                // Симон — небесные перья

                for (int side = -1; side <= 1; side += 2)
                {
                    for (int j = 0; j < 5; j++)
                    {
                        Box(d,
                            side * (0.24f + j * 0.1f),
                            h + j * 0.09f,
                            0.11f,
                            0.4f - j * 0.045f,
                            j % 2 == 0 ? white : c);
                    }
                }
                break;

            case 11:

                // Иуда — сломанный нимб

                Horns(d, h, c, 1.7f);

                for (int j = 0; j < 26; j++)
                {
                    if (j % 7 < 2)
                        continue;

                    float a = j * Mathf.PI * 2 / 26;

                    Box(d,
                        Mathf.Cos(a) * 0.72f,
                        h + Mathf.Sin(a) * 0.72f,
                        0.1f, 0.1f,
                        j % 2 == 0 ? c : gold);
                }
                break;

            case 12:

                // БОГ-АРХИТЕКТОР

                Crown(d, h, gold, 11);

                Rune(d, 0, h + 0.72f,
                    0.14f, white, 3);

                for (int j = 0; j < 40; j++)
                {
                    float a =
                        j * Mathf.PI * 2 / 40;

                    Box(d,
                        Mathf.Cos(a) * 1.65f,
                        1.65f + Mathf.Sin(a) * 1.65f,
                        0.1f,
                        0.1f,
                        Alpha(gold, 0.8f),
                        16);
                }
                break;
        }

        int count = id == 12 ? 12 : 3 + id % 4;

        for (int i = 0; i < count; i++)
        {
            Orb orb = new Orb();

            orb.root = Group(d, "Divine seal");

            orb.angle =
                i * Mathf.PI * 2 / count;

            orb.radius =
                id == 12 ? 2.25f : 1.45f;

            orb.direction = id % 2 == 0 ? 1 : -1;

            Rune(orb.root,
                0, 0,
                id == 12 ? 0.063f : 0.046f,
                Alpha(c, 0.88f),
                id + i);

            Light(orb.root, 0, 0,
                0.95f, 0.95f,
                c, 0.3f, 42);

            orbs.Add(orb);
        }
    }

    void Crown(
        Transform parent,
        float height,
        Color color,
        int count)
    {
        float width = count * 0.12f;

        Box(parent, 0, height,
            width, 0.14f, color);

        for (int i = 0; i < count; i++)
        {
            float x =
                (i - (count - 1) * 0.5f) * 0.12f;

            float h = i % 2 == 0 ? 0.38f : 0.2f;

            Box(parent,
                x, height + h * 0.5f,
                0.08f, h, color);

            if (i % 2 == 0)
            {
                Box(parent,
                    x, height + h,
                    0.09f, 0.09f,
                    Hex("FFF1BB"));
            }
        }
    }

    void UpdateBossGraphics(int state)
    {
        if (state != 3)
            return;

        Transform boss =
            Get(apocalypse, "boss") as Transform;

        int id = Int(apocalypse, "bossID");

        if (boss == null)
            return;

        if (boss != currentBoss ||
            id != lastBossID ||
            bossDecoration == null)
        {
            BuildBoss(boss, id);
        }

        bool second = Bool(apocalypse, "secondPhase");

        float time = Time.time;

        float pulse =
            1 + Mathf.Sin(time * 3.5f) * 0.12f;

        float size = id == 12 ? 7.5f : 5.2f;

        if (second)
            size *= 1.25f;

        if (bossAura != null)
        {
            bossAura.transform.localScale =
                new Vector3(
                    size * pulse,
                    size * pulse,
                    1);

            bossAura.color = Alpha(
                bossColor,
                second ? 0.39f : 0.24f);
        }

        if (bossAura2 != null)
        {
            bossAura2.color = second
                ? Alpha(Hex("FF293C"), 0.24f)
                : Alpha(bossColor, 0.14f);
        }

        foreach (Orb orb in orbs)
        {
            if (orb.root == null)
                continue;

            orb.angle +=
                Time.deltaTime *
                (second ? 1.25f : 0.55f) *
                orb.direction;

            float radius =
                orb.radius *
                (second ? 1.15f : 1);

            orb.root.localPosition =
                new Vector3(
                    Mathf.Cos(orb.angle) * radius,
                    1.65f +
                    Mathf.Sin(orb.angle) * radius * 0.75f,
                    0
                );
        }
    }

    void CreateTrails()
    {
        for (int i = 0; i < 10; i++)
        {
            Trail trail = new Trail();

            trail.sr = Box(
                transform, 0, 0,
                1, 0.045f,
                Color.white,
                43);

            trail.sr.enabled = false;

            trails.Add(trail);
        }
    }

    void UpdateSpear()
    {
        if (spear == null)
            return;

        float attack = Float(game, "attackTimer");

        float facing = Float(game, "facing");

        bool active = attack > 0.035f;

        if (spearLight != null)
        {
            float scale = active ? 1.65f : 0.65f;

            spearLight.localScale =
                new Vector3(scale, scale * 0.55f, 1);
        }

        trailTimer -= Time.deltaTime;

        if (active && trailTimer <= 0)
        {
            trailTimer = 0.018f;

            foreach (Trail trail in trails)
            {
                if (trail.life > 0)
                    continue;

                trail.life = 0.13f;

                trail.sr.enabled = true;

                Vector3 p = spear.position;

                p.x += facing * 1.15f;
                p.y += Random.Range(-0.055f, 0.055f);

                trail.sr.transform.position = p;

                trail.sr.transform.localScale =
                    new Vector3(
                        Random.Range(0.65f, 1.3f),
                        0.045f,
                        1
                    );

                break;
            }
        }

        foreach (Trail trail in trails)
        {
            if (trail.life <= 0)
                continue;

            trail.life -= Time.deltaTime;

            trail.sr.color = Alpha(
                Hex("FFE9BD"),
                Mathf.Clamp01(trail.life / 0.13f) * 0.48f
            );

            if (trail.life <= 0)
                trail.sr.enabled = false;
        }
    }

    void LateUpdate()
    {
        if (!ready || cam == null)
            return;

        int state = Int(apocalypse, "state");

        bool gameplay =
            state == 2 ||
            state == 3 ||
            state == 4;

        if (!gameplay)
            return;

        scanTimer -= Time.deltaTime;

        if (scanTimer <= 0)
        {
            scanTimer = 2;

            DecorateEnemies();
        }

        UpdateBossGraphics(state);
        UpdateAtmosphere(state);
        UpdateSpear();
    }

    void OnGUI()
    {
        if (!ready || vignette == null)
            return;

        int state = Int(apocalypse, "state");

        if (state != 2 && state != 3)
            return;

        int oldDepth = GUI.depth;
        Color oldColor = GUI.color;

        GUI.depth = 100;
        GUI.color = Color.white;

        GUI.DrawTexture(
            new Rect(0, 0, Screen.width, Screen.height),
            vignette
        );

        GUI.color = oldColor;
        GUI.depth = oldDepth;
    }
}