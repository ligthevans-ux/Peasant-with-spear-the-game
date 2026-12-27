using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DefaultExecutionOrder(1350)]
public class BogdanWorldArt : MonoBehaviour
{
    public static BogdanWorldArt Instance { get; private set; }
    public static bool HasPixelDashGhost => Instance != null && Instance.ready && Instance.bogdanSR != null;

    OstrieGenerator game;
    BogdanExpansion expansion;
    BogdanAdventure adventure;
    BogdanApocalypse apocalypse;
    BogdanCampaign campaign;
    BogdanSaveRoom save;
    BogdanGifts gifts;
    BogdanHollowCombat hollow;
    BogdanDeadCellsArt deadCells;

    void Awake()
    {
        Instance = this;
    }

    Camera cam;
    Transform player;
    Transform body;
    SpriteRenderer bogdanSR;

    Sprite spBogdanDown;
    Sprite spBogdanUp;
    bool usingNewVerticalSprites;
    Texture2D texPortrait;
    public Texture2D PortraitTexture => texPortrait;

    Sprite spSaveDoor;
    Sprite spGatePortal;
    Sprite spAltar;
    Texture2D texGround;
    Sprite spPlatform;

    Sprite spBgVillage;
    Sprite spBgForest;
    Sprite spBgCitadel;

    // Бесшовный параллакс-фон (3 зеркальных панели — никаких серых краёв)
    Transform bgRoot;
    SpriteRenderer[] bgPanels = new SpriteRenderer[3];
    int lastBgKey = -999;

    // Динамический скин земли и платформ (включая платформы арен боссов)
    Transform worldTerrainRoot;
    Transform bossTerrainRoot;
    List<Rect> platforms;
    int lastBossRectCount = -1;
    int lastState = -1;

    // Вертикальные удары и теневой шлейф
    int visualSlashMode;
    float visualSlashTimer;
    float lastHollowSlashTimer;
    float dashGhostTimer;
    float underwaterBubbleTimer;
    float swimTilt;
    float hurtBorderFlash;
    int lastKnownHP = 5;

    GUIStyle uiStyle;
    bool ready;

    const BindingFlags Flags =
        BindingFlags.Instance |
        BindingFlags.Public |
        BindingFlags.NonPublic;

    readonly string[] bossBgTints =
    {
        "C4A478", "7AA8C4", "6EB582",
        "98D8C4", "E5C268", "C84A5A",
        "E8A858", "A47CD8", "8E82A0",
        "5CA0B5", "C4DAFF", "B84256",
        "FFF0C2"
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (FindFirstObjectByType<BogdanWorldArt>() != null)
            return;

        new GameObject("BOGDAN - World Pixel Art").AddComponent<BogdanWorldArt>();
    }

    object Get(object target, string field)
    {
        if (target == null) return null;
        FieldInfo f = target.GetType().GetField(field, Flags);
        return f != null ? f.GetValue(target) : null;
    }

    void Set(object target, string field, object value)
    {
        if (target == null) return;
        FieldInfo f = target.GetType().GetField(field, Flags);
        if (f != null) f.SetValue(target, value);
    }

    int GetInt(object target, string field)
    {
        object v = Get(target, field);
        return v is int n ? n : 0;
    }

    float GetFloat(object target, string field)
    {
        object v = Get(target, field);
        return v is float n ? n : 0f;
    }

    bool GetBool(object target, string field)
    {
        object v = Get(target, field);
        return v is bool b && b;
    }

    Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out Color c);
        return c;
    }

    IEnumerator Start()
    {
        while (true)
        {
            game = FindFirstObjectByType<OstrieGenerator>();
            expansion = FindFirstObjectByType<BogdanExpansion>();
            adventure = FindFirstObjectByType<BogdanAdventure>();
            apocalypse = FindFirstObjectByType<BogdanApocalypse>();
            campaign = FindFirstObjectByType<BogdanCampaign>();
            save = FindFirstObjectByType<BogdanSaveRoom>();
            gifts = FindFirstObjectByType<BogdanGifts>();
            hollow = FindFirstObjectByType<BogdanHollowCombat>();
            deadCells = FindFirstObjectByType<BogdanDeadCellsArt>();

            if (game != null && expansion != null && adventure != null &&
                apocalypse != null && save != null && gifts != null &&
                GetBool(apocalypse, "ready") && GetBool(gifts, "ready") &&
                Camera.main != null)
            {
                if (campaign == null || BogdanCampaign.Active)
                    break;
            }

            yield return null;
        }

        // Ждём пока BogdanDeadCellsArt создаст спрайт Богдана
        for (int i = 0; i < 6; i++)
            yield return null;

        cam = Camera.main;
        player = Get(game, "player") as Transform;
        body = Get(game, "body") as Transform;
        platforms = Get(game, "platforms") as List<Rect>;

        if (deadCells != null)
            bogdanSR = Get(deadCells, "bogdanSR") as SpriteRenderer;

        LoadAssets();
        BuildParallaxBackgrounds();
        HideOldBlockyBackgrounds();
        SkinSaveDoors();
        SkinGates();
        SkinAltars();
        SkinWorldTerrain();

        lastKnownHP = GetInt(expansion, "hp");
        ready = true;
        Debug.Log("WORLD PIXEL ART READY (Vertical Attacks, Portrait, Terrain, Doors, Gates, Altars, Parallax)");
    }

    // -----------------------------------------
    // ЗАГРУЗКА АССЕТОВ
    // -----------------------------------------

    void LoadAssets()
    {
        // Сначала пробуем новые выровненные вертикальные кадры и портрет из BogdanNew/
        if (deadCells != null && deadCells.UsingNewBogdan)
        {
            spBogdanUp = deadCells.NewAttackUp;
            spBogdanDown = deadCells.NewAttackDown;
            usingNewVerticalSprites = spBogdanUp != null || spBogdanDown != null;
        }
        if (spBogdanDown == null) spBogdanDown = LoadSprite("bogdan_down", 3.3f, 0.14f, true);
        if (spBogdanUp == null) spBogdanUp = LoadSprite("bogdan_up", 3.65f, 0.08f, true);

        texPortrait = Resources.Load<Texture2D>("BogdanNew/bogdan_portrait");
        if (texPortrait == null)
        {
            Sprite ps = Resources.Load<Sprite>("BogdanNew/bogdan_portrait");
            if (ps != null) texPortrait = ps.texture;
        }
        if (texPortrait != null)
        {
            texPortrait.filterMode = FilterMode.Point;
            texPortrait.wrapMode = TextureWrapMode.Clamp;
        }
        else
        {
            texPortrait = LoadTexture("bogdan_portrait");
        }

        spSaveDoor = LoadSprite("save_door", 3.85f, 0.03f, true);
        spGatePortal = LoadSprite("gate_portal", 4.7f, 0.03f, true);
        spAltar = LoadSprite("altar", 4.15f, 0.06f, true);
        texGround = LoadTexture("ground_tile");
        spPlatform = LoadSprite("platform_tile", 1.15f, 0.72f, true);

        spBgVillage = LoadSprite("bg_village", 11.8f, 0.5f, false);
        spBgForest = LoadSprite("bg_forest", 11.8f, 0.5f, false);
        spBgCitadel = LoadSprite("bg_citadel", 11.8f, 0.5f, false);
    }

    Texture2D LoadTexture(string name)
    {
        Texture2D tex = Resources.Load<Texture2D>("DeadCellsArt/" + name);
        if (tex == null)
        {
            Sprite s = Resources.Load<Sprite>("DeadCellsArt/" + name);
            if (s != null) tex = s.texture;
        }
        return tex;
    }

    Sprite LoadSprite(string name, float targetHeight, float pivotY, bool stripWhite)
    {
        Texture2D tex = LoadTexture(name);
        if (tex == null)
            return null;

        Texture2D finalTex = tex;
        if (stripWhite && tex.isReadable)
        {
            Color c = tex.GetPixel(1, tex.height - 2);
            if (c.a > 0.95f && c.r > 0.92f && c.g > 0.92f && c.b > 0.92f)
                finalTex = StripWhiteBackground(tex);
        }

        float ppu = Mathf.Max(16f, finalTex.height / targetHeight);
        return Sprite.Create(
            finalTex,
            new Rect(0, 0, finalTex.width, finalTex.height),
            new Vector2(0.5f, pivotY),
            ppu,
            0,
            SpriteMeshType.FullRect
        );
    }

    Texture2D StripWhiteBackground(Texture2D source)
    {
        int w = source.width;
        int h = source.height;
        Color32[] pixels = source.GetPixels32();
        bool[] visited = new bool[w * h];
        Queue<int> q = new Queue<int>();

        void TryPush(int x, int y)
        {
            int idx = y * w + x;
            if (visited[idx]) return;
            Color32 p = pixels[idx];
            if (p.r > 235 && p.g > 235 && p.b > 235)
            {
                visited[idx] = true;
                q.Enqueue(idx);
            }
        }

        for (int x = 0; x < w; x++) { TryPush(x, 0); TryPush(x, h - 1); }
        for (int y = 0; y < h; y++) { TryPush(0, y); TryPush(w - 1, y); }

        while (q.Count > 0)
        {
            int idx = q.Dequeue();
            pixels[idx].a = 0;
            int x = idx % w;
            int y = idx / w;
            if (x > 0) TryPush(x - 1, y);
            if (x < w - 1) TryPush(x + 1, y);
            if (y > 0) TryPush(x, y - 1);
            if (y < h - 1) TryPush(x, y + 1);
        }

        Texture2D clean = new Texture2D(w, h, TextureFormat.RGBA32, false);
        clean.SetPixels32(pixels);
        clean.filterMode = FilterMode.Bilinear;
        clean.Apply();
        return clean;
    }

    // -----------------------------------------
    // ПАРАЛЛАКС-ФОНЫ НА ВСЕ 13 ЗОН + БОССЫ (БЕЗ СЕРЫХ КРАЁВ)
    // -----------------------------------------

    void BuildParallaxBackgrounds()
    {
        // Отключаем одиночный фон из BogdanDeadCellsArt, который не доходил до левого края
        GameObject oldBg = GameObject.Find("DeadCells Village BG");
        if (oldBg != null)
            oldBg.SetActive(false);

        if (deadCells != null)
            Set(deadCells, "bgVillageSR", null);

        bgRoot = new GameObject("DeadCells Seamless Parallax").transform;
        for (int i = 0; i < 3; i++)
        {
            GameObject p = new GameObject("BG Panel " + i);
            p.transform.SetParent(bgRoot, false);
            SpriteRenderer sr = p.AddComponent<SpriteRenderer>();
            sr.sortingOrder = -85;
            sr.flipX = (i % 2 == 1);
            bgPanels[i] = sr;
        }
    }

    void HideOldBlockyBackgrounds()
    {
        HashSet<string> bgNames = new HashSet<string>
        {
            "Sky", "Sky gradient", "Distant forest", "Dead tree", "Ruined house", "Fence", "Fence rail",
            "Forest sky", "Moon", "Forest tree", "Branch",
            "Castle background", "Pillar", "Pillar shadow", "Pillar bottom", "Banner", "Banner symbol",
            "Casino background", "Curtains", "Gold trim", "Lamp",
            "Mine darkness", "Cave pillar", "Stalactite", "Wood support",
            "Tower sky", "Tower pillar", "Pillar light", "Tall window", "Window",
            "Campaign sky", "Distant ruins", "Skull alcove", "Skull", "Empty eyes",
            "Grave", "Cross", "Burnt tree", "Ice pillar", "Ice shine", "Icicle",
            "Chain", "Dark eye", "Pupil", "Ancient tree", "Leaves", "Marble",
            "Gold stripe", "Foundation", "Upper foundation"
        };

        GameObject[] roots = SceneManager.GetActiveScene().GetRootGameObjects();
        foreach (GameObject r in roots)
        {
            if (r == null) continue;
            // Синюю комнату сохранения (y ~ 140) не трогаем!
            if (Mathf.Abs(r.transform.position.y - 140f) < 10f)
                continue;

            if (r.name == "Celestial Arena")
            {
                foreach (Transform child in r.transform)
                {
                    if (child.name == "Sky" || child.name == "Pillar" ||
                        child.name == "Pillar light" || child.name == "Pillar base" ||
                        child.name == "Golden chain")
                    {
                        SpriteRenderer sr = child.GetComponent<SpriteRenderer>();
                        if (sr != null) sr.enabled = false;
                    }
                }
                continue;
            }

            if (bgNames.Contains(r.name))
            {
                foreach (SpriteRenderer sr in r.GetComponentsInChildren<SpriteRenderer>(true))
                    sr.enabled = false;
            }
        }
    }

    int CurrentRoom()
    {
        if (GetBool(save, "inside"))
            return 6;

        int r = GetInt(adventure, "room");
        return r >= 4 ? r : GetInt(expansion, "zone");
    }

    void ResolveBackgroundTheme(int state, int room, out Sprite sprite, out Color tint)
    {
        if (state == 3)
        {
            int bossID = GetInt(apocalypse, "bossID");
            sprite = spBgCitadel != null ? spBgCitadel : (spBgForest != null ? spBgForest : spBgVillage);
            Color bc = Hex(bossBgTints[Mathf.Clamp(bossID, 0, bossBgTints.Length - 1)]);
            tint = Color.Lerp(new Color(0.75f, 0.75f, 0.85f), bc, 0.42f);
            return;
        }

        switch (room)
        {
            case 0:
                sprite = spBgVillage;
                tint = new Color(0.9f, 0.9f, 0.95f);
                break;
            case 1:
                sprite = spBgForest != null ? spBgForest : spBgVillage;
                tint = new Color(0.92f, 0.96f, 0.96f);
                break;
            case 2:
                sprite = spBgCitadel != null ? spBgCitadel : spBgVillage;
                tint = new Color(0.9f, 0.9f, 0.96f);
                break;
            case 3:
                sprite = spBgCitadel != null ? spBgCitadel : spBgVillage;
                tint = new Color(1f, 0.72f, 0.68f);
                break;
            case 4:
                sprite = spBgForest != null ? spBgForest : spBgCitadel;
                tint = new Color(0.55f, 0.74f, 0.92f);
                break;
            case 5:
                sprite = spBgCitadel != null ? spBgCitadel : spBgForest;
                tint = new Color(0.84f, 0.76f, 0.98f);
                break;
            case 7:
                sprite = spBgCitadel != null ? spBgCitadel : spBgVillage;
                tint = new Color(0.88f, 0.46f, 0.52f);
                break;
            case 8:
                sprite = spBgForest != null ? spBgForest : spBgVillage;
                tint = new Color(0.72f, 0.76f, 0.86f);
                break;
            case 9:
                sprite = spBgVillage != null ? spBgVillage : spBgForest;
                tint = new Color(0.96f, 0.68f, 0.54f);
                break;
            case 10:
                sprite = spBgCitadel != null ? spBgCitadel : spBgForest;
                tint = new Color(0.64f, 0.88f, 1f);
                break;
            case 11:
                sprite = spBgCitadel != null ? spBgCitadel : spBgForest;
                tint = new Color(0.8f, 0.46f, 0.72f);
                break;
            case 12:
                sprite = spBgForest != null ? spBgForest : spBgVillage;
                tint = new Color(0.74f, 0.96f, 0.72f);
                break;
            case 13:
                sprite = spBgCitadel != null ? spBgCitadel : spBgVillage;
                tint = new Color(1f, 0.95f, 0.78f);
                break;
            default:
                sprite = spBgVillage != null ? spBgVillage : spBgForest;
                tint = Color.white;
                break;
        }
    }

    void UpdateParallax(int state)
    {
        if (bgRoot == null || cam == null)
            return;

        int room = CurrentRoom();
        bool show = (state == 2 || state == 3 || state == 4) && room != 6 && !BogdanStoryAndZones.IsInCustomZone;
        if (bgRoot.gameObject.activeSelf != show)
            bgRoot.gameObject.SetActive(show);

        if (!show) return;

        int key = state == 3 ? 1000 + (apocalypse != null ? apocalypse.BossID : 0) : room;
        if (key != lastBgKey)
        {
            lastBgKey = key;
            ResolveBackgroundTheme(state, room, out Sprite sp, out Color tint);
            for (int i = 0; i < 3; i++)
            {
                bgPanels[i].sprite = sp;
                bgPanels[i].color = tint;
            }
        }

        Sprite activeSprite = bgPanels[0].sprite;
        if (activeSprite == null)
            return;

        float camH = cam.orthographicSize * 2f;
        float neededH = camH * 1.18f;
        float spriteH = activeSprite.bounds.size.y;
        float scale = spriteH > 0.01f ? neededH / spriteH : 1f;
        float tileW = activeSprite.bounds.size.x * scale;

        Vector3 camPos = cam.transform.position;
        float parallaxShift = camPos.x * 0.32f;
        float offset = Mathf.Repeat(parallaxShift, tileW * 2f);
        float baseX = camPos.x - offset;

        // Выравниваем 3 плитки так, чтобы центр и оба края экрана всегда были полностью закрыты
        while (baseX > camPos.x - tileW * 0.5f) baseX -= tileW;
        while (baseX < camPos.x - tileW * 1.5f) baseX += tileW;

        for (int i = 0; i < 3; i++)
        {
            bgPanels[i].transform.localScale = new Vector3(scale, scale, 1f);
            bgPanels[i].transform.position = new Vector3(baseX + i * tileW, camPos.y + 0.15f, 0f);
            bgPanels[i].flipX = (i % 2 == 1);
        }
    }

    // -----------------------------------------
    // ДВЕРИ СИНЕЙ КОМНАТЫ, ВРАТА, АЛТАРИ
    // -----------------------------------------

    void SkinSaveDoors()
    {
        if (spSaveDoor == null) return;

        HashSet<string> oldDoorParts = new HashSet<string>
        {
            "Save door glow", "Save door", "Save door panel",
            "Save door left", "Save door right", "Save door top",
            "Save icon", "Save icon screen", "Save icon stand", "Save handle"
        };

        GameObject[] roots = SceneManager.GetActiveScene().GetRootGameObjects();
        foreach (GameObject r in roots)
        {
            if (r != null && oldDoorParts.Contains(r.name))
            {
                SpriteRenderer sr = r.GetComponent<SpriteRenderer>();
                if (sr != null) sr.enabled = false;
            }
        }

        IList entrances = Get(save, "entrances") as IList;
        if (entrances == null) return;

        Transform holder = new GameObject("DeadCells Save Doors").transform;
        foreach (object ent in entrances)
        {
            float x = GetFloat(ent, "x");
            float y = GetFloat(ent, "y");

            GameObject d = new GameObject("Pixel Save Door");
            d.transform.SetParent(holder, false);
            d.transform.position = new Vector3(x, y - 0.04f, 0f);

            SpriteRenderer sr = d.AddComponent<SpriteRenderer>();
            sr.sprite = spSaveDoor;
            sr.sortingOrder = 8;
        }
    }

    void SkinGates()
    {
        if (spGatePortal == null) return;

        HashSet<string> oldGateParts = new HashSet<string>
        {
            "Gate darkness", "Gate left", "Gate right", "Gate top", "Gate light",
            "Campaign gate", "Gate center"
        };

        List<Vector2> gatePositions = new List<Vector2>();
        GameObject[] roots = SceneManager.GetActiveScene().GetRootGameObjects();

        foreach (GameObject r in roots)
        {
            if (r == null) continue;
            if (r.name == "Gate darkness" || r.name == "Campaign gate")
            {
                Vector2 p = new Vector2(r.transform.position.x, r.transform.position.y - 2f);
                bool exists = false;
                foreach (Vector2 gp in gatePositions)
                {
                    if (Vector2.Distance(gp, p) < 1f) { exists = true; break; }
                }
                if (!exists)
                    gatePositions.Add(p);
            }

            if (oldGateParts.Contains(r.name))
            {
                SpriteRenderer sr = r.GetComponent<SpriteRenderer>();
                if (sr != null) sr.enabled = false;
            }
        }

        Transform holder = new GameObject("DeadCells Portal Gates").transform;
        foreach (Vector2 gp in gatePositions)
        {
            GameObject g = new GameObject("Pixel Gate");
            g.transform.SetParent(holder, false);
            g.transform.position = new Vector3(gp.x, gp.y - 0.05f, 0f);

            SpriteRenderer sr = g.AddComponent<SpriteRenderer>();
            sr.sprite = spGatePortal;
            sr.sortingOrder = 7;
        }
    }

    void SkinAltars()
    {
        if (spAltar == null) return;

        IList altars = Get(gifts, "altars") as IList;
        if (altars == null) return;

        // Прячем кубические блоки внутри активных алтарей, оставляя только вращающуюся руну/свет
        GameObject[] roots = SceneManager.GetActiveScene().GetRootGameObjects();
        foreach (GameObject r in roots)
        {
            if (r == null || r.name != "Altar of the Apostles" || !r.activeSelf)
                continue;

            foreach (Transform child in r.transform)
            {
                if (child.name == "Divine glow")
                    continue;

                foreach (SpriteRenderer sr in child.GetComponentsInChildren<SpriteRenderer>(true))
                    sr.enabled = false;
            }

            GameObject art = new GameObject("Pixel Altar");
            art.transform.SetParent(r.transform, false);
            art.transform.localPosition = new Vector3(0f, -0.05f, 0f);

            SpriteRenderer artSR = art.AddComponent<SpriteRenderer>();
            artSR.sprite = spAltar;
            artSR.sortingOrder = 9;
        }
    }

    // -----------------------------------------
    // ЗЕМЛЯ И ПЛАТФОРМЫ (С БИОМНОЙ ОКРАСКОЙ)
    // -----------------------------------------

    Color TerrainTintForY(float y)
    {
        if (y < 10f) return new Color(0.95f, 0.92f, 0.88f);      // Сгоревший хутор
        if (y < 26f) return new Color(0.72f, 0.92f, 0.84f);      // Проклятый лес
        if (y < 42f) return new Color(0.84f, 0.80f, 0.94f);      // Цитадель
        if (y < 58f) return new Color(1.00f, 0.82f, 0.76f);      // Казино
        if (y < 86f) return new Color(0.66f, 0.78f, 0.92f);      // Шахты
        if (y < 125f) return new Color(0.84f, 0.78f, 0.92f);     // Колокольня
        if (y >= 170f && y <= 195f) return new Color(0.94f, 0.86f, 0.72f); // Арена боссов
        if (y < 235f) return new Color(0.92f, 0.62f, 0.68f);     // Кровавые катакомбы
        if (y < 263f) return new Color(0.78f, 0.80f, 0.88f);     // Кладбище
        if (y < 291f) return new Color(0.96f, 0.76f, 0.66f);     // Пепельная пустошь
        if (y < 319f) return new Color(0.68f, 0.90f, 1.00f);     // Ледяная крепость
        if (y < 347f) return new Color(0.84f, 0.56f, 0.76f);     // Багровая бездна
        if (y < 375f) return new Color(0.76f, 0.94f, 0.74f);     // Сад богов
        return new Color(1.00f, 0.94f, 0.78f);                   // Небесные врата
    }

    void SkinWorldTerrain()
    {
        if (texGround == null && spPlatform == null)
            return;

        HidePrimitiveTerrain(false);

        if (worldTerrainRoot != null)
            Destroy(worldTerrainRoot.gameObject);

        worldTerrainRoot = new GameObject("DeadCells World Terrain").transform;

        if (platforms == null) return;

        foreach (Rect r in platforms)
        {
            // Пропускаем пол Синей комнаты сохранения (y ~ 140)
            if (Mathf.Abs(r.yMax - 140f) < 5f)
                continue;

            // Платформы арены боссов (y > 180.2 и y < 192) строим отдельно на каждый бой
            if (r.yMax > 180.2f && r.yMax < 192f)
                continue;

            BuildTerrainPiece(r, worldTerrainRoot);
        }
    }

    void HidePrimitiveTerrain(bool bossArenaOnly)
    {
        HashSet<string> terrainNames = new HashSet<string>
        {
            "Earth", "Mud", "Grass", "Stone", "Ground", "Surface", "Details", "Stone detail",
            "Rock", "Edge", "Rock details", "Platform", "Platform edge", "Platform top",
            "Floor", "Floor edge", "Tile",
            "Arena stone", "Arena gold", "Arena shadow", "Arena details"
        };

        GameObject[] roots = SceneManager.GetActiveScene().GetRootGameObjects();
        foreach (GameObject r in roots)
        {
            if (r == null) continue;
            if (Mathf.Abs(r.transform.position.y - 140f) < 8f)
                continue;

            if (r.name == "Celestial Arena" || r.name == "Unique Boss Arena")
            {
                foreach (Transform child in r.transform)
                {
                    if (terrainNames.Contains(child.name))
                    {
                        SpriteRenderer sr = child.GetComponent<SpriteRenderer>();
                        if (sr != null) sr.enabled = false;
                    }
                }
                continue;
            }

            if (!bossArenaOnly && terrainNames.Contains(r.name))
            {
                SpriteRenderer sr = r.GetComponent<SpriteRenderer>();
                if (sr != null) sr.enabled = false;
            }
        }
    }

    void BuildTerrainPiece(Rect r, Transform parent)
    {
        Color tint = TerrainTintForY(r.yMax);
        bool isMainGround = r.width >= 9f || r.height >= 1.5f;

        if (isMainGround && texGround != null)
        {
            float tileHeight = Mathf.Max(4.8f, r.height);
            float aspect = (float)texGround.width / Mathf.Max(1, texGround.height);
            float tileWidth = tileHeight * aspect;
            float ppu = texGround.height / tileHeight;

            float x = r.xMin;
            int guard = 0;

            while (x < r.xMax - 0.02f && guard < 40)
            {
                guard++;
                float remain = r.xMax - x;
                float sliceW = Mathf.Min(tileWidth, remain);
                float frac = Mathf.Clamp01(sliceW / tileWidth);

                Sprite slice = Sprite.Create(
                    texGround,
                    new Rect(0f, 0f, texGround.width * frac, texGround.height),
                    new Vector2(0f, 1f),
                    ppu,
                    0,
                    SpriteMeshType.FullRect
                );

                GameObject seg = new GameObject("GroundTile");
                seg.transform.SetParent(parent, false);
                seg.transform.position = new Vector3(x, r.yMax + 0.09f, 0f);

                SpriteRenderer sr = seg.AddComponent<SpriteRenderer>();
                sr.sprite = slice;
                sr.color = tint;
                sr.sortingOrder = 3;

                x += sliceW - 0.01f;
            }
        }
        else if (spPlatform != null)
        {
            GameObject plat = new GameObject("PlatformTile");
            plat.transform.SetParent(parent, false);
            plat.transform.position = new Vector3(r.center.x, r.yMax + 0.06f, 0f);

            SpriteRenderer sr = plat.AddComponent<SpriteRenderer>();
            sr.sprite = spPlatform;
            sr.color = tint;
            sr.sortingOrder = 5;

            float nativeW = spPlatform.bounds.size.x;
            float scaleX = nativeW > 0.05f ? (r.width * 1.12f) / nativeW : 1f;
            plat.transform.localScale = new Vector3(scaleX, 0.92f, 1f);
        }
    }

    void SyncBossArenaPlatforms(int state)
    {
        if (state == 3)
        {
            IList bRects = campaign != null ? Get(campaign, "battleRects") as IList : null;
            int count = bRects != null ? bRects.Count : 0;

            if (count != lastBossRectCount || bossTerrainRoot == null)
            {
                lastBossRectCount = count;
                HidePrimitiveTerrain(true);

                if (bossTerrainRoot != null)
                    Destroy(bossTerrainRoot.gameObject);

                bossTerrainRoot = new GameObject("DeadCells Boss Platforms").transform;
                if (bRects != null)
                {
                    foreach (object item in bRects)
                    {
                        if (item is Rect r)
                            BuildTerrainPiece(r, bossTerrainRoot);
                    }
                }
            }
        }
        else if (bossTerrainRoot != null)
        {
            Destroy(bossTerrainRoot.gameObject);
            bossTerrainRoot = null;
            lastBossRectCount = -1;
        }
    }

    // -----------------------------------------
    // ВИДИМЫЕ УДАРЫ ВВЕРХ / ВНИЗ + АВТОРАЗВОРОТ + ДЭШ-ШЛЕЙФ
    // -----------------------------------------

    void UpdateBogdanCombatVisuals(int state)
    {
        if (bogdanSR == null && deadCells != null)
            bogdanSR = Get(deadCells, "bogdanSR") as SpriteRenderer;

        if (bogdanSR == null || player == null || body == null)
            return;

        // Проверка получения урона для красной рамки вокруг портрета
        int curHP = state == 3
            ? (apocalypse != null ? apocalypse.PlayerHP : 5)
            : (expansion != null ? expansion.HP : 5);
        if (curHP < lastKnownHP)
            hurtBorderFlash = 0.55f;
        lastKnownHP = curHP;
        hurtBorderFlash = Mathf.MoveTowards(hurtBorderFlash, 0f, Time.unscaledDeltaTime * 1.4f);

        float dt = Time.deltaTime;
        visualSlashTimer = Mathf.Max(0f, visualSlashTimer - dt);

        int hMode = hollow != null ? hollow.SlashMode : 0;
        float hTimer = hollow != null ? hollow.SlashTimer : 0f;
        float dashTimer = hollow != null ? hollow.DashTimer : 0f;

        // Фиксируем момент начала удара вниз (пого) или вверх
        if (hTimer > lastHollowSlashTimer + 0.04f && (hMode == 1 || hMode == 2))
        {
            visualSlashMode = hMode;
            visualSlashTimer = 0.22f;
            AutoTurnBogdan();
        }
        else if (hTimer > 0f && (hMode == 1 || hMode == 2))
        {
            visualSlashMode = hMode;
            visualSlashTimer = Mathf.Max(visualSlashTimer, hTimer + 0.04f);
        }
        lastHollowSlashTimer = hTimer;

        // 1. Вертикальные удары (вниз / вверх) — перекрываем спрайт поверх BogdanDeadCellsArt
        if (visualSlashTimer > 0f && (visualSlashMode == 1 || visualSlashMode == 2))
        {
            float facing = game != null ? Mathf.Sign(game.Facing) : 1f;
            if (facing == 0f) facing = 1f;
            body.localScale = new Vector3(facing, 1f, 1f);
            body.localRotation = Quaternion.identity;

            if (visualSlashMode == 1)
            {
                if (spBogdanDown != null)
                {
                    bogdanSR.sprite = spBogdanDown;
                    bogdanSR.transform.localPosition = usingNewVerticalSprites ? Vector3.zero : new Vector3(0.06f, -0.42f, 0f);
                    bogdanSR.transform.localRotation = Quaternion.identity;
                    bogdanSR.transform.localScale = usingNewVerticalSprites ? Vector3.one : new Vector3(1.06f, 1.06f, 1f);
                }
                else
                {
                    bogdanSR.transform.localPosition = new Vector3(0.15f, 0.2f, 0f);
                    bogdanSR.transform.localRotation = Quaternion.Euler(0, 0, -68f);
                }
            }
            else
            {
                if (spBogdanUp != null)
                {
                    bogdanSR.sprite = spBogdanUp;
                    bogdanSR.transform.localPosition = usingNewVerticalSprites ? Vector3.zero : new Vector3(0.06f, -0.02f, 0f);
                    bogdanSR.transform.localRotation = Quaternion.identity;
                    bogdanSR.transform.localScale = usingNewVerticalSprites ? Vector3.one : new Vector3(1.06f, 1.06f, 1f);
                }
                else
                {
                    bogdanSR.transform.localPosition = new Vector3(0.1f, 0.15f, 0f);
                    bogdanSR.transform.localRotation = Quaternion.Euler(0, 0, 68f);
                }
            }
        }
        else
        {
            if (game != null && game.IsUnderwater)
            {
                float speedAbs = Mathf.Abs(game.VelocityX);
                float targetTilt = game.SwimStrokeTimer > 0f ? -11f : -Mathf.Clamp(speedAbs * 1.2f, 0f, 8f);
                swimTilt = Mathf.Lerp(swimTilt, targetTilt, 1f - Mathf.Exp(-10f * dt));
                bogdanSR.transform.localRotation = Quaternion.Euler(0f, 0f, swimTilt);
            }
            else
            {
                swimTilt = 0f;
                bogdanSR.transform.localRotation = Quaternion.identity;
            }
        }

        bool isUnderwater = game != null && game.IsUnderwater;
        Color baseTint = isUnderwater ? new Color(0.76f, 0.92f, 1.0f, 1f) : Color.white;

        if (isUnderwater && Time.timeScale > 0f)
        {
            underwaterBubbleTimer -= dt;
            if (underwaterBubbleTimer <= 0f)
            {
                underwaterBubbleTimer = Random.Range(0.55f, 0.95f);
                game.SpawnWaterBubbles(player.position + new Vector3(0f, 1.55f, 0f), 1);
            }
        }

        // 2. Теневой рывок (Shift): растягиваем силуэт и рисуем пиксельный шлейф Богдана
        if (dashTimer > 0f)
        {
            bogdanSR.transform.localScale = new Vector3(1.16f, 0.88f, 1f);
            bogdanSR.color = new Color(0.75f, 0.94f, 1f, 0.95f);

            dashGhostTimer -= dt;
            if (dashGhostTimer <= 0f)
            {
                dashGhostTimer = 0.03f;
                SpawnPixelDashGhost();
            }
        }
        else
        {
            bogdanSR.color = baseTint;
        }
    }

    void AutoTurnBogdan()
    {
        float dir = 0f;

#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) dir -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) dir += 1f;
        }
        if (dir == 0f && Mouse.current != null && cam != null)
        {
            Vector2 mp = Mouse.current.position.ReadValue();
            Vector3 worldMouse = cam.ScreenToWorldPoint(new Vector3(mp.x, mp.y, 10f));
            float dx = worldMouse.x - player.position.x;
            if (Mathf.Abs(dx) > 0.35f)
                dir = Mathf.Sign(dx);
        }
#else
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) dir -= 1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) dir += 1f;
        if (dir == 0f && cam != null)
        {
            Vector3 worldMouse = cam.ScreenToWorldPoint(new Vector3(Input.mousePosition.x, Input.mousePosition.y, 10f));
            float dx = worldMouse.x - player.position.x;
            if (Mathf.Abs(dx) > 0.35f)
                dir = Mathf.Sign(dx);
        }
#endif

        if (dir != 0f)
        {
            if (game != null) game.Facing = dir;
            if (body != null)
                body.localScale = new Vector3(dir, 1f, 1f);
        }
    }

    void SpawnPixelDashGhost()
    {
        if (bogdanSR == null || bogdanSR.sprite == null)
            return;

        GameObject g = new GameObject("Pixel Dash Ghost");
        g.transform.position = bogdanSR.transform.position;
        g.transform.rotation = bogdanSR.transform.rotation;
        g.transform.localScale = bogdanSR.transform.lossyScale;

        SpriteRenderer sr = g.AddComponent<SpriteRenderer>();
        sr.sprite = bogdanSR.sprite;
        sr.color = new Color(0.45f, 0.85f, 1f, 0.5f);
        sr.sortingOrder = 29;

        StartCoroutine(FadeGhost(g, sr, 0.16f));
    }

    IEnumerator FadeGhost(GameObject go, SpriteRenderer sr, float duration)
    {
        float t = 0f;
        Color start = sr.color;
        while (t < duration && go != null)
        {
            t += Time.deltaTime;
            float a = Mathf.Clamp01(1f - t / duration);
            if (sr != null)
                sr.color = new Color(start.r, start.g, start.b, start.a * a);
            yield return null;
        }
        if (go != null) Destroy(go);
    }

    void LateUpdate()
    {
        if (!ready || player == null)
            return;

        int state = apocalypse != null ? apocalypse.State : 2;

        if (state != lastState)
        {
            lastState = state;
            lastBgKey = -999;
        }

        UpdateParallax(state);
        SyncBossArenaPlatforms(state);

        bool inSave = save != null && save.Inside;
        if ((state == 2 || state == 3) && !inSave)
            UpdateBogdanCombatVisuals(state);
    }

    // -----------------------------------------
    // ПОРТРЕТ ПРОФИЛЯ БОГДАНА В HUD
    // -----------------------------------------

    void DrawRect(float x, float y, float w, float h, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
    }

    void OnGUI()
    {
        if (!ready || texPortrait == null)
            return;

        int state = apocalypse != null ? apocalypse.State : 2;
        if ((state != 2 && state != 3) || (save != null && save.Inside) || BogdanCutscenes.IsPlaying)
            return;

        int oldDepth = GUI.depth;
        Color oldColor = GUI.color;
        GUI.depth = -112;

        float size = state == 3 ? 50f : 56f;
        float x = 250f;
        float y = 66f;

        // Каменная рамка портрета из единой пиксельной темы
        BogdanUITheme.DrawPanel(new Rect(x - 5f, y - 5f, size + 10f, size + 10f));

        GUI.color = hurtBorderFlash > 0f
            ? Color.Lerp(Color.white, new Color(1f, 0.42f, 0.42f), hurtBorderFlash * 0.85f)
            : Color.white;
        GUI.DrawTexture(new Rect(x, y, size, size), texPortrait, ScaleMode.ScaleToFit);

        if (hurtBorderFlash > 0f)
        {
            Color flashCol = new Color(1f, 0.22f, 0.26f, hurtBorderFlash * 0.85f);
            DrawRect(x - 2f, y - 2f, size + 4f, 2f, flashCol);
            DrawRect(x - 2f, y + size, size + 4f, 2f, flashCol);
            DrawRect(x - 2f, y - 2f, 2f, size + 4f, flashCol);
            DrawRect(x + size, y - 2f, 2f, size + 4f, flashCol);
        }

        if (state == 2)
        {
            BogdanUITheme.DrawOutlinedText(
                new Rect(x - 6f, y + size + 5f, size + 12f, 16f),
                "БОГДАН",
                10,
                Hex("E8D0A0"),
                TextAnchor.MiddleCenter,
                true,
                false
            );
        }

        GUI.color = oldColor;
        GUI.depth = oldDepth;
    }
}