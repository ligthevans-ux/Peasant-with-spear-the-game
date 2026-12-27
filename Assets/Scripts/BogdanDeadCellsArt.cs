using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

[DefaultExecutionOrder(1300)]
public class BogdanDeadCellsArt : MonoBehaviour
{
    public static BogdanDeadCellsArt Instance { get; private set; }

    OstrieGenerator game;
    BogdanExpansion expansion;
    BogdanAdventure adventure;
    BogdanApocalypse apocalypse;
    BogdanCampaign campaign;
    BogdanSaveRoom save;

    Camera cam;
    Transform player;
    Transform body;
    Transform knight;
    Transform knightBody;

    Sprite spBogdanIdle;
    Sprite spBogdanAttack;
    Sprite spNewIdle;
    Sprite spNewRun;
    Sprite spNewJump;
    Sprite spNewAttackForward;
    Sprite spNewAttackUp;
    Sprite spNewAttackDown;
    bool usingNewBogdan;

    Sprite spVelvet;
    Sprite spSoldier;
    Sprite spBat;
    Sprite spCrossbow;
    Sprite spMage;
    Sprite spApostle;
    Sprite spGod;
    Sprite spBgVillage;

    SpriteRenderer bogdanSR;
    SpriteRenderer velvetSR;
    SpriteRenderer bossSR;
    SpriteRenderer bgVillageSR;

    public bool UsingNewBogdan => usingNewBogdan;
    public Sprite NewAttackUp => spNewAttackUp;
    public Sprite NewAttackDown => spNewAttackDown;
    public SpriteRenderer BogdanSR => bogdanSR;

    void Awake()
    {
        Instance = this;
    }

    Transform currentBoss;
    int currentBossID = -1;
    Color bossBaseColor = Color.white;

    class EnemyVisual
    {
        public object enemy;
        public Transform root;
        public Transform visual;
        public SpriteRenderer sr;
        public Color baseColor;
        public bool isSpecial;
        public int lastHP;
        public float flashTimer;
    }

    List<EnemyVisual> enemyVisuals = new List<EnemyVisual>();
    HashSet<Transform> skinnedEnemies = new HashSet<Transform>();
    Dictionary<Transform, int> specialTypes = new Dictionary<Transform, int>();

    float rescanTimer;
    bool ready;

    const BindingFlags Flags =
        BindingFlags.Instance |
        BindingFlags.Public |
        BindingFlags.NonPublic;

    readonly string[] bossTints =
    {
        "E8C484", "8CD8E8", "8CE09C",
        "C6F2E0", "FFE07A", "FF6E7A",
        "FFBC6E", "C99EFF", "B4A5C8",
        "78DCE8", "DCEAFF", "E86878",
        "FFFFFF"
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (FindFirstObjectByType<BogdanDeadCellsArt>() != null)
            return;

        new GameObject("BOGDAN - DeadCells Pixel Art")
            .AddComponent<BogdanDeadCellsArt>();
    }

    object Get(object target, string field)
    {
        if (target == null) return null;
        FieldInfo f = target.GetType().GetField(field, Flags);
        return f != null ? f.GetValue(target) : null;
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

            if (game != null && expansion != null && apocalypse != null &&
                adventure != null && GetBool(apocalypse, "ready") &&
                Camera.main != null)
            {
                if (campaign == null || BogdanCampaign.Active)
                    break;
            }

            yield return null;
        }

        // Ждём пару кадров, чтобы BogdanGraphics закончил навешивать детали
        yield return null;
        yield return null;

        cam = Camera.main;
        player = Get(game, "player") as Transform;
        body = Get(game, "body") as Transform;
        knight = Get(game, "knight") as Transform;
        knightBody = Get(game, "knightBody") as Transform;

        LoadAllSprites();
        CollectSpecialEnemyTypes();

        SkinBogdan();
        SkinSirVelvet();
        SkinVillageBackground();
        SkinEnemies();

        ready = true;
        Debug.Log("DEAD CELLS PIXEL ART READY");
    }

    Sprite LoadNewBogdanFrame(string name)
    {
        Texture2D tex = Resources.Load<Texture2D>("BogdanNew/" + name);
        if (tex == null)
        {
            Sprite existing = Resources.Load<Sprite>("BogdanNew/" + name);
            if (existing != null) tex = existing.texture;
        }
        if (tex == null)
            return null;

        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        // 420x420 холст с единым пивотом ног (0.4405, 0.0238); видимый рост в 01_idle = 275px -> 2.65 юнита при PPU 104
        float ppu = Mathf.Max(16f, tex.height / 4.04f);
        return Sprite.Create(
            tex,
            new Rect(0f, 0f, tex.width, tex.height),
            new Vector2(0.4405f, 0.0238f),
            ppu,
            0,
            SpriteMeshType.FullRect
        );
    }

    void LoadAllSprites()
    {
        // Сначала грузим новые 6 выровненных кадров из Assets/Resources/BogdanNew/ (с fallback на DeadCellsArt)
        spNewIdle = LoadNewBogdanFrame("01_idle");
        spNewRun = LoadNewBogdanFrame("02_run");
        spNewJump = LoadNewBogdanFrame("03_jump");
        spNewAttackForward = LoadNewBogdanFrame("04_attack_forward");
        spNewAttackUp = LoadNewBogdanFrame("05_attack_up");
        spNewAttackDown = LoadNewBogdanFrame("06_attack_down");
        usingNewBogdan = spNewIdle != null;

        spBogdanIdle = LoadArt("bogdan_idle", 2.95f, 0.08f);
        spBogdanAttack = LoadArt("bogdan_attack", 3.15f, 0.08f);
        spVelvet = LoadArt("sir_velvet", 4.35f, 0.07f);
        spSoldier = LoadArt("soldier", 2.55f, 0.08f);
        spBat = LoadArt("bat", 1.85f, 0.48f);
        spCrossbow = LoadArt("crossbowman", 2.55f, 0.08f);
        spMage = LoadArt("mage", 2.45f, 0.45f);
        spApostle = LoadArt("apostle", 4.5f, 0.06f);
        spGod = LoadArt("god", 5.2f, 0.08f);
        spBgVillage = LoadArt("bg_village", 12.2f, 0.5f, false);
    }

    Sprite LoadArt(string name, float targetWorldHeight, float pivotY, bool stripWhiteIfOpaque = true)
    {
        Texture2D tex = Resources.Load<Texture2D>("DeadCellsArt/" + name);
        if (tex == null)
        {
            Sprite existing = Resources.Load<Sprite>("DeadCellsArt/" + name);
            if (existing != null)
                tex = existing.texture;
        }

        if (tex == null)
        {
            Debug.LogWarning("DeadCellsArt: не найден файл Assets/Resources/DeadCellsArt/" + name + ".png");
            return null;
        }

        Texture2D finalTex = tex;

        // Если файл сохранили без альфа-канала на белом фоне и включён Read/Write — вырезаем фон автоматически
        if (stripWhiteIfOpaque && tex.isReadable)
        {
            Color corner = tex.GetPixel(1, tex.height - 2);
            if (corner.a > 0.95f && corner.r > 0.92f && corner.g > 0.92f && corner.b > 0.92f)
                finalTex = StripWhiteBackground(tex);
        }

        float ppu = Mathf.Max(16f, finalTex.height / targetWorldHeight);
        return Sprite.Create(
            finalTex,
            new Rect(0, 0, finalTex.width, finalTex.height),
            new Vector2(0.5f, pivotY),
            ppu
        );
    }

    Texture2D StripWhiteBackground(Texture2D source)
    {
        int w = source.width;
        int h = source.height;
        Color32[] pixels = source.GetPixels32();
        bool[] visited = new bool[w * h];
        Queue<int> q = new Queue<int>();

        void EnqueueIfWhite(int x, int y)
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

        for (int x = 0; x < w; x++)
        {
            EnqueueIfWhite(x, 0);
            EnqueueIfWhite(x, h - 1);
        }
        for (int y = 0; y < h; y++)
        {
            EnqueueIfWhite(0, y);
            EnqueueIfWhite(w - 1, y);
        }

        while (q.Count > 0)
        {
            int idx = q.Dequeue();
            pixels[idx].a = 0;

            int x = idx % w;
            int y = idx / w;

            if (x > 0) EnqueueIfWhite(x - 1, y);
            if (x < w - 1) EnqueueIfWhite(x + 1, y);
            if (y > 0) EnqueueIfWhite(x, y - 1);
            if (y < h - 1) EnqueueIfWhite(x, y + 1);
        }

        Texture2D clean = new Texture2D(w, h, TextureFormat.RGBA32, false);
        clean.SetPixels32(pixels);
        clean.filterMode = FilterMode.Bilinear;
        clean.Apply();
        return clean;
    }

    void HidePrimitiveChildren(Transform root, bool keepSoftGlow)
    {
        if (root == null) return;
        SpriteRenderer[] renderers = root.GetComponentsInChildren<SpriteRenderer>(true);
        foreach (SpriteRenderer sr in renderers)
        {
            if (sr == null || sr.gameObject.name == "DeadCellsSprite")
                continue;

            if (keepSoftGlow && sr.sprite != null && sr.sprite.rect.width >= 32f)
                continue;

            sr.enabled = false;
        }
    }

    void SkinBogdan()
    {
        Sprite initial = usingNewBogdan ? spNewIdle : spBogdanIdle;
        if (body == null || initial == null)
            return;

        HidePrimitiveChildren(body, true);

        GameObject go = new GameObject("DeadCellsSprite");
        go.transform.SetParent(body, false);
        go.transform.localPosition = usingNewBogdan ? Vector3.zero : new Vector3(0.28f, -0.04f, 0f);

        bogdanSR = go.AddComponent<SpriteRenderer>();
        bogdanSR.sprite = initial;
        bogdanSR.sortingOrder = 32;
    }

    void SkinSirVelvet()
    {
        if (knightBody == null || spVelvet == null)
            return;

        HidePrimitiveChildren(knightBody, true);

        GameObject go = new GameObject("DeadCellsSprite");
        go.transform.SetParent(knightBody, false);
        go.transform.localPosition = new Vector3(-0.35f, -0.02f, 0f);

        velvetSR = go.AddComponent<SpriteRenderer>();
        velvetSR.sprite = spVelvet;
        velvetSR.sortingOrder = 22;
    }

    void SkinVillageBackground()
    {
        if (spBgVillage == null)
            return;

        // Прячем кубические избы, небо и деревья только в Сгоревшем Хуторе (y < 12), землю и платформы оставляем
        GameObject[] roots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
        foreach (GameObject r in roots)
        {
            if (r == null) continue;
            string n = r.name;
            if (n == "Sky" || n == "Sky gradient" || n == "Distant forest" ||
                n == "Dead tree" || n == "Ruined house" || n == "Fence" || n == "Fence rail")
            {
                if (r.transform.position.y < 12f)
                {
                    foreach (SpriteRenderer sr in r.GetComponentsInChildren<SpriteRenderer>(true))
                        sr.enabled = false;
                }
            }
        }

        GameObject bgObj = new GameObject("DeadCells Village BG");
        bgVillageSR = bgObj.AddComponent<SpriteRenderer>();
        bgVillageSR.sprite = spBgVillage;
        bgVillageSR.sortingOrder = -85;
        bgVillageSR.color = new Color(0.86f, 0.86f, 0.92f, 1f);
        bgObj.transform.localScale = new Vector3(1.18f, 1.18f, 1f);
    }

    void CollectSpecialEnemyTypes()
    {
        specialTypes.Clear();
        if (campaign == null) return;

        IList specials = Get(campaign, "newEnemies") as IList;
        if (specials == null) return;

        foreach (object e in specials)
        {
            Transform root = Get(e, "root") as Transform;
            if (root != null)
                specialTypes[root] = GetInt(e, "type");
        }
    }

    void SkinEnemies()
    {
        IList list = Get(expansion, "enemies") as IList;
        if (list == null) return;

        foreach (object enemy in list)
        {
            Transform root = Get(enemy, "root") as Transform;
            Transform visual = Get(enemy, "visual") as Transform;
            if (root == null || skinnedEnemies.Contains(root))
                continue;

            if (visual == null) visual = root;

            Sprite chosen = null;
            Color tint = Color.white;
            bool isSpec = false;
            Vector3 offset = Vector3.zero;

            if (specialTypes.TryGetValue(root, out int specType))
            {
                isSpec = true;
                if (specType == 0)
                {
                    chosen = spCrossbow;
                    offset = new Vector3(0.2f, -0.02f, 0f);
                }
                else
                {
                    chosen = spMage;
                    offset = new Vector3(0.15f, 0.05f, 0f);
                }
            }
            else
            {
                int type = GetInt(enemy, "type");
                if (type == 0)
                {
                    chosen = spSoldier;
                    offset = new Vector3(0.18f, -0.02f, 0f);
                }
                else if (type == 1)
                {
                    chosen = spBat;
                    offset = Vector3.zero;
                }
                else
                {
                    chosen = spMage;
                    tint = new Color(0.58f, 1f, 0.95f, 0.82f);
                    offset = new Vector3(0.1f, 0.05f, 0f);
                }
            }

            if (chosen == null)
                continue;

            skinnedEnemies.Add(root);
            HidePrimitiveChildren(visual, true);

            GameObject go = new GameObject("DeadCellsSprite");
            go.transform.SetParent(visual, false);
            go.transform.localPosition = offset;

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = chosen;
            sr.color = tint;
            sr.sortingOrder = 18;

            enemyVisuals.Add(new EnemyVisual
            {
                enemy = enemy,
                root = root,
                visual = visual,
                sr = sr,
                baseColor = tint,
                isSpecial = isSpec,
                lastHP = GetInt(enemy, "hp")
            });
        }
    }

    void SkinCurrentBoss(Transform boss, int id)
    {
        currentBoss = boss;
        currentBossID = id;
        bossSR = null;

        Sprite chosen = id == 12 ? spGod : spApostle;
        if (chosen == null)
            return;

        HidePrimitiveChildren(boss, true);

        GameObject go = new GameObject("DeadCellsSprite");
        go.transform.SetParent(boss, false);
        go.transform.localPosition = id == 12
            ? new Vector3(0f, -0.05f, 0f)
            : new Vector3(-0.25f, -0.02f, 0f);

        bossSR = go.AddComponent<SpriteRenderer>();
        bossSR.sprite = chosen;
        bossSR.sortingOrder = 24;

        Color tint = Hex(bossTints[Mathf.Clamp(id, 0, bossTints.Length - 1)]);
        bossBaseColor = id == 12 ? Color.white : Color.Lerp(Color.white, tint, 0.34f);
        bossSR.color = bossBaseColor;
    }

    int CurrentRoom()
    {
        if (GetBool(save, "inside"))
            return 6;

        int r = GetInt(adventure, "room");
        return r >= 4 ? r : GetInt(expansion, "zone");
    }

    void LateUpdate()
    {
        if (!ready || player == null)
            return;

        int state = GetInt(apocalypse, "state");

        // 1. Обновление спрайта и плавной анимации Богдана
        UpdateBogdanVisual();

        // 2. Обновление Сира Вельвета (плюс фикс провала под пол!)
        UpdateSirVelvetVisual();

        // 3. Параллакс-фон Сгоревшего Хутора
        UpdateVillageBackground(state);

        // 4. Подсветка и скины врагов
        UpdateEnemiesVisual();

        // 5. Скин и анимация текущего босса (12 Апостолов + Бог)
        UpdateBossVisual(state);

        rescanTimer -= Time.deltaTime;
        if (rescanTimer <= 0f)
        {
            rescanTimer = 1.5f;
            HidePrimitiveChildren(body, true);
            HidePrimitiveChildren(knightBody, true);
            SkinEnemies();
        }
    }

    void UpdateBogdanVisual()
    {
        if (bogdanSR == null || game == null)
            return;

        float attackTimer = game.AttackTimer;
        float vx = game.VelocityX;
        float vy = game.VelocityY;
        bool grounded = game.Grounded;
        bool underwater = game.IsUnderwater;

        if (usingNewBogdan)
        {
            if (attackTimer > 0.01f)
            {
                bogdanSR.sprite = spNewAttackForward != null ? spNewAttackForward : spNewIdle;
                bogdanSR.transform.localPosition = Vector3.zero;
                bogdanSR.transform.localScale = new Vector3(1.03f, 0.98f, 1f);
            }
            else if (underwater && (game.SwimStrokeTimer > 0f || (!grounded && Mathf.Abs(vx) < 0.8f)))
            {
                bogdanSR.sprite = spNewJump != null ? spNewJump : spNewIdle;
                bogdanSR.transform.localPosition = Vector3.zero;
                float strokeScale = game.SwimStrokeTimer > 0f ? 1.04f : 1.0f;
                bogdanSR.transform.localScale = new Vector3(1f / strokeScale, strokeScale, 1f);
            }
            else if (!grounded && !underwater)
            {
                bogdanSR.sprite = spNewJump != null ? spNewJump : spNewIdle;
                bogdanSR.transform.localPosition = Vector3.zero;
                float sx = vy > 0.5f ? 0.96f : 1.03f;
                float sy = vy > 0.5f ? 1.05f : 0.96f;
                bogdanSR.transform.localScale = new Vector3(sx, sy, 1f);
            }
            else if (Mathf.Abs(vx) > 0.45f)
            {
                bogdanSR.sprite = spNewRun != null ? spNewRun : spNewIdle;
                float stride = Mathf.Sin(Time.time * 14f);
                float bob = Mathf.Abs(stride) * 0.055f;
                bogdanSR.transform.localPosition = new Vector3(0f, underwater ? 0f : bob, 0f);
                bogdanSR.transform.localScale = new Vector3(1f + stride * 0.03f, 1f - stride * 0.03f, 1f);
            }
            else
            {
                bogdanSR.sprite = spNewIdle;
                bogdanSR.transform.localPosition = Vector3.zero;
                float breath = Mathf.Sin(Time.time * 3.0f) * 0.018f;
                bogdanSR.transform.localScale = new Vector3(1f - breath * 0.4f, 1f + breath, 1f);
            }
            return;
        }

        if (attackTimer > 0.01f && spBogdanAttack != null)
        {
            bogdanSR.sprite = spBogdanAttack;
            bogdanSR.transform.localPosition = new Vector3(0.75f, -0.04f, 0f);
            bogdanSR.transform.localScale = new Vector3(1.06f, 0.96f, 1f);
        }
        else if (spBogdanIdle != null)
        {
            bogdanSR.sprite = spBogdanIdle;
            bogdanSR.transform.localPosition = new Vector3(0.28f, -0.04f, 0f);

            float squashX = 1f;
            float squashY = 1f;

            if (!grounded)
            {
                squashX = vy > 0 ? 0.94f : 1.04f;
                squashY = vy > 0 ? 1.08f : 0.95f;
            }
            else if (Mathf.Abs(vx) > 0.6f)
            {
                float wave = Mathf.Sin(Time.time * 16f);
                squashX = 1f + wave * 0.045f;
                squashY = 1f - wave * 0.045f;
            }
            else
            {
                float breath = Mathf.Sin(Time.time * 3.2f) * 0.02f;
                squashY = 1f + breath;
            }

            bogdanSR.transform.localScale = new Vector3(squashX, squashY, 1f);
        }
    }

    void UpdateSirVelvetVisual()
    {
        if (velvetSR == null || knight == null || knightBody == null || !knight.gameObject.activeSelf || game == null)
            return;

        if (game.KnightDead)
            return;

        float kt = game.KnightTimer;
        float cycle = kt % 4f;
        bool vulnerable = kt > 0.01f && cycle > 1.5f && cycle < 3.0f;
        bool attacking = kt > 0.01f && cycle > 3.05f && cycle < 3.55f;

        if (vulnerable)
        {
            // Вместо провала под пол рыцарь приседает и открывает забрало
            knightBody.localPosition = new Vector3(0f, -0.22f, 0f);
            knightBody.localRotation = Quaternion.Euler(0, 0, 12f);
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 14f);
            velvetSR.color = Color.Lerp(Color.white, new Color(1f, 0.94f, 0.68f), pulse * 0.5f);
        }
        else if (attacking)
        {
            knightBody.localPosition = new Vector3(-0.38f, 0.04f, 0f);
            knightBody.localRotation = Quaternion.Euler(0, 0, -14f);
            velvetSR.color = new Color(1f, 0.68f, 0.65f);
        }
        else
        {
            float breath = Mathf.Sin(Time.time * 2.5f) * 0.03f;
            knightBody.localPosition = new Vector3(0f, breath, 0f);
            knightBody.localRotation = Quaternion.identity;
            velvetSR.color = Color.white;
        }
    }

    void UpdateVillageBackground(int state)
    {
        if (bgVillageSR == null || cam == null)
            return;

        bool show = state == 2 && CurrentRoom() == 0;
        if (bgVillageSR.gameObject.activeSelf != show)
            bgVillageSR.gameObject.SetActive(show);

        if (!show)
            return;

        Vector3 c = cam.transform.position;
        float parallaxX = Mathf.Lerp(16f, c.x, 0.72f);
        bgVillageSR.transform.position = new Vector3(parallaxX, c.y + 0.65f, 0f);
    }

    void UpdateEnemiesVisual()
    {
        float dt = Time.deltaTime;
        foreach (EnemyVisual ev in enemyVisuals)
        {
            if (ev.sr == null || ev.root == null || !ev.root.gameObject.activeSelf)
                continue;

            int hp = GetInt(ev.enemy, "hp");
            if (hp < ev.lastHP)
                ev.flashTimer = 0.12f;
            ev.lastHP = hp;

            if (ev.flashTimer > 0f)
            {
                ev.flashTimer -= dt;
                ev.sr.color = new Color(1.8f, 1.8f, 1.8f, 1f);
            }
            else
            {
                ev.sr.color = ev.baseColor;
            }
        }
    }

    void UpdateBossVisual(int state)
    {
        if (state != 3 || apocalypse == null || player == null)
            return;

        Transform boss = apocalypse.BossTransform;
        int id = apocalypse.BossID;

        if (boss == null)
            return;

        if (boss != currentBoss || id != currentBossID || bossSR == null)
            SkinCurrentBoss(boss, id);

        if (bossSR == null)
            return;

        // Поворачиваем спрайт босса лицом к Богдану (исходный арт смотрит влево)
        float dx = player.position.x - boss.position.x;
        if (Mathf.Abs(dx) > 0.25f)
            bossSR.flipX = dx > 0f;

        float flash = apocalypse.FlashTimer;
        float warning = apocalypse.WarningTimer;
        bool second = apocalypse.SecondPhase;

        if (flash > 0f)
        {
            bossSR.color = Color.white;
        }
        else if (warning > 0f)
        {
            bossSR.color = Color.Lerp(bossBaseColor, new Color(1f, 0.38f, 0.35f), 0.65f);
        }
        else if (second)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 7f);
            bossSR.color = Color.Lerp(bossBaseColor, new Color(1f, 0.78f, 0.68f), pulse * 0.35f);
        }
        else
        {
            bossSR.color = bossBaseColor;
        }
    }
}