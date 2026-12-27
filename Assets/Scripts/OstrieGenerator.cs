using UnityEngine;
using System.Collections;
using System.Collections.Generic;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

public class OstrieGenerator : MonoBehaviour
{
#if UNITY_EDITOR
    [MenuItem("OSTRIE/Generate Game")]
    static void Generate()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("Stop Play Mode first.");
            return;
        }

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        var scene = EditorSceneManager.NewScene(
            NewSceneSetup.EmptyScene,
            NewSceneMode.Single);

        GameObject root = new GameObject("OSTRIE - Game");
        root.AddComponent<OstrieGenerator>();

        if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
            AssetDatabase.CreateFolder("Assets", "Scenes");

        string path = AssetDatabase.GenerateUniqueAssetPath(
            "Assets/Scenes/BurnedVillage.unity");

        EditorSceneManager.SaveScene(scene, path);

        Selection.activeGameObject = root;

        Debug.Log("OSTRIE: Scene ready. Press Play!");
    }
#endif

    public static OstrieGenerator Instance { get; private set; }

    Sprite pixel;
    Transform player;
    Transform body;
    Transform spear;
    Transform knight;
    Transform knightBody;

    Camera cam;

    float speed = 7f;
    float jumpPower = 14f;
    float gravity = 34f;

    float velocityY;
    float velocityX;
    float facing = 1;

    float attackTimer;
    float attackCooldown;
    float coyote;
    float jumpBuffer;

    bool grounded;
    bool knightDead;
    bool hitThisAttack;
    bool justJumpedFromGround;

    float knightTimer;
    float messageTimer;

    // Автолевелинг Сира Вельвета
    int velvetHP = 1;
    int velvetMaxHP = 1;
    int velvetTier = 1;
    float velvetCooldownMult = 1f;
    float velvetFlashTimer;
    bool velvetEngaged;

    // --- ПОДВОДНАЯ ФИЗИКА (MARIO-STYLE) ---
    int waterZoneCount;
    int manualWaterCount;
    float waterSurfaceY = float.NegativeInfinity;
    float swimCooldown;
    float swimStrokeTimer;
    bool wasUnderwater;

    const float UnderwaterGravityMult = 0.22f;
    const float UnderwaterMaxSinkSpeed = 3.2f;
    const float SwimUpImpulse = 6.8f;
    const float SwimCooldownDuration = 0.18f;
    const float UnderwaterSpeedMult = 0.70f;
    const float UnderwaterAccel = 18f;
    const float UnderwaterDrag = 10f;
    const float SurfaceExitBoost = 10.6f;

    float minWorldX = -8f;
    float maxWorldX = 44f;
    float roomFloorY = 0f;
    float roomCeilingY = 14.5f;
    bool roomBoundsActive;

    string message = "";
    GUIStyle guiStyle;

    public Transform Player => player;
    public Transform Body => body;
    public Transform Spear => spear;
    public Transform Knight => knight;
    public Transform KnightBody => knightBody;
    public List<Rect> Platforms => platforms;
    public float Speed { get => speed; set => speed = value; }
    public float JumpPower { get => jumpPower; set => jumpPower = value; }
    public float Gravity { get => gravity; set => gravity = value; }
    public float VelocityX { get => velocityX; set => velocityX = value; }
    public float VelocityY { get => velocityY; set => velocityY = value; }
    public float Facing { get => facing; set => facing = value; }
    public float AttackTimer { get => attackTimer; set => attackTimer = value; }
    public float AttackCooldown { get => attackCooldown; set => attackCooldown = value; }
    public float Coyote { get => coyote; set => coyote = value; }
    public float JumpBuffer { get => jumpBuffer; set => jumpBuffer = value; }
    public bool Grounded { get => grounded; set => grounded = value; }
    public bool KnightDead { get => knightDead; set => knightDead = value; }
    public bool HitThisAttack { get => hitThisAttack; set => hitThisAttack = value; }
    public bool JustJumpedFromGround => justJumpedFromGround;
    public float KnightTimer { get => knightTimer; set => knightTimer = value; }
    public float MessageTimer { get => messageTimer; set => messageTimer = value; }
    public int UnderwaterZoneCount => waterZoneCount + manualWaterCount;
    public bool IsUnderwater => UnderwaterZoneCount > 0;
    public float WaterSurfaceY => waterSurfaceY;
    public float SwimStrokeTimer => swimStrokeTimer;
    public float MinWorldX { get => minWorldX; set => minWorldX = value; }
    public float MaxWorldX { get => maxWorldX; set => maxWorldX = value; }
    public float RoomFloorY { get => roomFloorY; set => roomFloorY = value; }
    public float RoomCeilingY { get => roomCeilingY; set => roomCeilingY = value; }
    public bool RoomBoundsActive { get => roomBoundsActive; set => roomBoundsActive = value; }
    public void PublicShowMessage(string text, float duration) => ShowMessage(text, duration);

    public bool DamageKnight(int damage)
    {
        if (knightDead || knight == null)
            return false;

        if (!velvetEngaged)
        {
            var sc = BogdanBossScaling.GetBossScale();
            velvetTier = sc.tier;
            velvetMaxHP = Mathf.Clamp(1 + (sc.tier - 1) / 2, 1, 5);
            velvetHP = velvetMaxHP;
            velvetCooldownMult = sc.cooldownMult;
            velvetEngaged = true;
        }

        velvetHP -= Mathf.Max(1, damage);
        velvetFlashTimer = 0.16f;

        if (velvetHP <= 0)
        {
            velvetHP = 0;
            knightDead = true;
            knight.gameObject.SetActive(false);

            // Бонусная масштабируемая награда при усиленном тире Сира Вельвета
            var sc = BogdanBossScaling.GetBossScale();
            if (sc.tier >= 2)
            {
                int baseGold = BogdanBossScaling.ScaleReward(15, sc);
                int gold = BogdanShop.Instance != null ? BogdanShop.Instance.ScaleGold(baseGold) : baseGold;
                int xp = BogdanBossScaling.ScaleReward(25, sc);
                if (BogdanExpansion.Instance != null)
                    BogdanExpansion.Instance.Coins += gold;
                if (BogdanAdventure.Instance != null)
                    BogdanAdventure.Instance.PublicAddXP(xp);
            }

            ShowMessage(
                "ТЕОРЕМА ДОКАЗАНА\n" +
                "Крестьянин с копьём может победить элитного рыцаря.",
                7);
            return true;
        }

        float dist = knight.position.x - (player != null ? player.position.x : 0f);
        velocityX = -Mathf.Sign(dist == 0f ? 1f : dist) * 5.2f;
        ShowMessage("УДАР ПРОБИЛ КИРАСУ! ОСТАЛОСЬ ХП: " + velvetHP, 1.3f);
        return false;
    }

    public void AddManualWaterZone() => manualWaterCount++;
    public void RemoveManualWaterZone() => manualWaterCount = Mathf.Max(0, manualWaterCount - 1);

    public void RefreshUnderwaterState(bool resetManual = false)
    {
        if (resetManual)
            manualWaterCount = 0;

        if (player == null)
        {
            waterZoneCount = 0;
            waterSurfaceY = float.NegativeInfinity;
            wasUnderwater = false;
            swimCooldown = 0f;
            swimStrokeTimer = 0f;
            return;
        }

        waterZoneCount = WaterZone.CountContaining(player.position, out waterSurfaceY);
        wasUnderwater = IsUnderwater;
        swimCooldown = 0f;
        swimStrokeTimer = 0f;
    }

    public void SpawnWaterBubbles(Vector3 origin, int count)
    {
        if (pixel == null || count <= 0)
            return;

        for (int i = 0; i < count; i++)
        {
            GameObject b = new GameObject("Water Bubble");
            b.transform.position = origin + new Vector3(
                Random.Range(-0.28f, 0.28f),
                Random.Range(-0.2f, 0.25f),
                0f);
            float size = Random.Range(0.08f, 0.15f);
            b.transform.localScale = new Vector3(size, size, 1f);

            SpriteRenderer sr = b.AddComponent<SpriteRenderer>();
            sr.sprite = pixel;
            sr.color = i % 2 == 0
                ? new Color(0.75f, 0.96f, 1f, 0.85f)
                : new Color(0.92f, 0.99f, 1f, 0.92f);
            sr.sortingOrder = 74;

            StartCoroutine(AnimateWaterBubble(b, sr, size, waterSurfaceY));
        }
    }

    IEnumerator AnimateWaterBubble(GameObject obj, SpriteRenderer sr, float size, float surfaceCapY)
    {
        float life = Random.Range(0.55f, 1.15f);
        float elapsed = 0f;
        float speedY = Random.Range(1.3f, 2.6f);
        float wobblePhase = Random.Range(0f, Mathf.PI * 2f);
        float wobbleFreq = Random.Range(5f, 8f);
        float startX = obj != null ? obj.transform.position.x : 0f;
        Color baseCol = sr != null ? sr.color : Color.cyan;

        while (elapsed < life && obj != null)
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            float t = Mathf.Clamp01(elapsed / life);

            Vector3 p = obj.transform.position;
            p.y += speedY * dt;
            p.x = startX + Mathf.Sin(wobblePhase + elapsed * wobbleFreq) * 0.14f;
            obj.transform.position = p;

            float s = size * (1f - t * 0.35f);
            obj.transform.localScale = new Vector3(s, s, 1f);

            if (sr != null)
                sr.color = new Color(baseCol.r, baseCol.g, baseCol.b, baseCol.a * (1f - t));

            if (surfaceCapY > -9000f && p.y >= surfaceCapY)
                break;

            yield return null;
        }

        if (obj != null)
            Destroy(obj);
    }

    List<Rect> platforms = new List<Rect>();
    List<Transform> rain = new List<Transform>();
    List<Transform> ash = new List<Transform>();

    void Awake()
    {
        Instance = this;
    }

    Color C(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out Color color);
        return color;
    }

    void Start()
    {
        Application.targetFrameRate = 120;

        Texture2D texture = new Texture2D(1, 1);
        texture.SetPixel(0, 0, Color.white);
        texture.filterMode = FilterMode.Point;
        texture.Apply();

        pixel = Sprite.Create(
            texture,
            new Rect(0, 0, 1, 1),
            new Vector2(0.5f, 0.5f),
            1);

        CreateCamera();
        CreateWorld();
        CreatePlayer();
        CreateKnight();
        CreateWeather();

        ShowMessage("СГОРЕВШИЙ ХУТОР", 3f);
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
        obj.transform.localPosition = new Vector3(x, y, 0);
        obj.transform.localScale = new Vector3(w, h, 1);

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = pixel;
        sr.color = C(color);
        sr.sortingOrder = order;

        return obj.transform;
    }

    Transform Group(string name, float x, float y)
    {
        GameObject obj = new GameObject(name);
        obj.transform.position = new Vector3(x, y, 0);
        return obj.transform;
    }

    void CreateCamera()
    {
        GameObject obj = new GameObject("Main Camera");

        cam = obj.AddComponent<Camera>();
        obj.AddComponent<AudioListener>();

        obj.tag = "MainCamera";

        cam.orthographic = true;
        cam.orthographicSize = 5.5f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = C("514A50");

        cam.transform.position = new Vector3(0, 3, -10);
    }

    void CreateWorld()
    {
        Random.InitState(42);

        Box("Sky", 15, 8, 120, 35, "504B54", -100);

        for (int i = 0; i < 18; i++)
        {
            Color col = Color.Lerp(
                C("94746A"),
                C("343743"),
                i / 17f);

            Transform layer = Box(
                "Sky gradient",
                15,
                i * 0.8f,
                120,
                0.82f,
                "FFFFFF",
                -99);

            layer.GetComponent<SpriteRenderer>().color = col;
        }

        for (int i = -20; i < 65; i += 2)
        {
            float height = Random.Range(3f, 7f);

            Box("Distant forest",
                i, height / 2,
                Random.Range(2f, 4f),
                height,
                "49444B",
                -80);
        }

        for (int i = -15; i < 65; i += 4)
        {
            CreateTree(i, Random.Range(3f, 7f));
        }

        CreateHouse(-4, 0);
        CreateHouse(6, 0);
        CreateHouse(17, 0);
        CreateHouse(32, 0);
        CreateHouse(44, 0);

        Ground(2, 0, 24);
        Ground(21, 0, 10);
        Ground(37, 0, 18);

        Ground(5, 1.5f, 3);
        Ground(9, 2.8f, 3);
        Ground(14.8f, 1.2f, 2.5f);
        Ground(26.8f, 1.1f, 2);

        for (int i = 0; i < 45; i++)
        {
            float x = Random.Range(-8f, 45f);

            Box("Fence",
                x, 0.45f,
                0.12f, 1.1f,
                "392C29", -10)
                .rotation = Quaternion.Euler(
                    0, 0, Random.Range(-15f, 15f));
        }

        Box("Fence rail", 18, 0.55f, 55, 0.12f,
            "40312E", -11);
    }

    void CreateTree(float x, float h)
    {
        Transform tree = Group("Dead tree", x, 0);

        Box("Trunk", 0, h / 2,
            0.32f, h,
            "302C32", -45, tree);

        for (int i = 0; i < 7; i++)
        {
            float side = i % 2 == 0 ? 1 : -1;

            Transform branch = Box(
                "Branch",
                side * 0.5f,
                h * Random.Range(0.45f, 0.95f),
                0.12f,
                Random.Range(1f, 2.2f),
                "302C32",
                -44,
                tree);

            branch.localRotation =
                Quaternion.Euler(0, 0, -side * 45f);
        }
    }

    void CreateHouse(float x, float y)
    {
        Transform house = Group("Ruined house", x, y);

        Box("Wall", 0, 1.5f, 5, 3,
            "493735", -35, house);

        for (int i = 0; i < 12; i++)
        {
            Box("Wood",
                -2.3f + i * 0.42f,
                1.5f,
                0.055f,
                3,
                "382C2C", -34, house);
        }

        for (int i = 0; i < 12; i++)
        {
            Box("Roof",
                0,
                3 + i * 0.15f,
                5.8f - i * 0.4f,
                0.17f,
                "29242A", -33, house);
        }

        Box("Door", 0, 1,
            1, 2, "201E23", -30, house);

        Box("Window", -1.45f, 1.75f,
            0.75f, 0.8f, "A45A36", -30, house);

        Box("Window frame", -1.45f, 1.75f,
            0.1f, 0.8f, "2D2424", -29, house);

        Box("Window frame", -1.45f, 1.75f,
            0.75f, 0.1f, "2D2424", -29, house);

        Box("Chimney", 1.6f, 4,
            0.55f, 2, "342B2C", -34, house);
    }

    void Ground(float x, float top, float width)
    {
        float thickness = top > 0 ? 0.5f : 6f;

        Box("Earth",
            x,
            top - thickness / 2,
            width,
            thickness,
            "261F22", 0);

        Box("Mud",
            x,
            top - 0.1f,
            width,
            0.2f,
            "604536", 1);

        Box("Grass",
            x,
            top - 0.025f,
            width,
            0.05f,
            "8B714C", 2);

        for (int i = 0; i < width * 5; i++)
        {
            float px = x + Random.Range(
                -width / 2, width / 2);

            Box("Stone",
                px,
                top - Random.Range(0.15f, thickness),
                Random.Range(0.08f, 0.4f),
                Random.Range(0.06f, 0.18f),
                "3C302C", 2);
        }

        platforms.Add(new Rect(
            x - width / 2,
            top - thickness,
            width,
            thickness));
    }
Transform leftFoot;
Transform rightFoot;
Transform leftLeg;
Transform rightLeg;
Transform bogdanHand;
Transform bogdanSleeve;
Transform bogdanCuff;

float walkTime;
float movementBlend;
float bodyTilt;

void SetupAnimations()
{
    int bootIndex = 0;

    foreach (Transform child in body)
    {
        if (child.name == "Boot")
        {
            if (bootIndex == 0)
                leftFoot = child;
            else
                rightFoot = child;

            bootIndex++;
        }
    }

    Transform pants = body.Find("Pants");
    Transform shadow = body.Find("Pants shadow");

    if (pants != null)
        pants.gameObject.SetActive(false);

    if (shadow != null)
        shadow.gameObject.SetActive(false);

    leftLeg = Box("Left leg",
        -0.17f, 0.38f,
        0.27f, 0.46f,
        "382A23", 18, body);

    rightLeg = Box("Right leg",
        0.17f, 0.38f,
        0.27f, 0.46f,
        "57402E", 19, body);

    bogdanHand = body.Find("Hand");
    bogdanSleeve = body.Find("Sleeve");
    bogdanCuff = body.Find("Rolled sleeve");
}

void AnimateBogdan(float dt, float thrust)
{
    if (leftFoot == null)
        SetupAnimations();

    float time = Time.time;

    float movement = grounded
        ? Mathf.Clamp01(Mathf.Abs(velocityX) / speed)
        : 0;

    movementBlend = Mathf.MoveTowards(
        movementBlend, movement, dt * 9f);

    walkTime += dt * Mathf.Abs(velocityX) * 2.5f;

    float step = Mathf.Sin(walkTime) * movementBlend;

    float liftLeft =
        Mathf.Max(0, Mathf.Cos(walkTime))
        * 0.22f * movementBlend;

    float liftRight =
        Mathf.Max(0, -Mathf.Cos(walkTime))
        * 0.22f * movementBlend;

    float breathing = Mathf.Sin(time * 3f) * 0.022f;

    float bounce = Mathf.Abs(Mathf.Sin(walkTime))
        * 0.08f * movementBlend;

    float leftX = -0.17f + step * 0.31f;
    float rightX = 0.17f - step * 0.31f;

    float leftY = 0.12f + liftLeft;
    float rightY = 0.12f + liftRight;

    if (!grounded)
    {
        leftX = -0.32f;
        rightX = 0.33f;

        if (velocityY > 0)
        {
            leftY = 0.33f;
            rightY = 0.18f;
        }
        else
        {
            leftY = 0.17f;
            rightY = 0.32f;
        }
    }

    leftFoot.localPosition =
        new Vector3(leftX, leftY, 0);

    rightFoot.localPosition =
        new Vector3(rightX, rightY, 0);

    leftFoot.localRotation =
        Quaternion.Euler(0, 0, step * 18f);

    rightFoot.localRotation =
        Quaternion.Euler(0, 0, -step * 18f);

    leftLeg.localPosition = new Vector3(
        (-0.17f + leftX) / 2,
        (0.59f + leftY) / 2,
        0);

    rightLeg.localPosition = new Vector3(
        (0.17f + rightX) / 2,
        (0.59f + rightY) / 2,
        0);

    leftLeg.localRotation =
        Quaternion.Euler(0, 0, step * 32f);

    rightLeg.localRotation =
        Quaternion.Euler(0, 0, -step * 32f);

    float targetTilt = -movementBlend * 6f;

    if (!grounded)
        targetTilt = velocityY > 0 ? -7f : 4f;

    targetTilt -= thrust * 9f;

    bodyTilt = Mathf.Lerp(
        bodyTilt,
        targetTilt,
        1f - Mathf.Exp(-18f * dt));

    body.localRotation =
        Quaternion.Euler(0, 0, bodyTilt * facing);

    body.localPosition = new Vector3(
        facing * thrust * 0.09f,
        bounce + breathing * (1 - movementBlend),
        0);

    float weaponBob = Mathf.Sin(walkTime)
        * 3.5f * movementBlend;

    float weaponAngle = 8f
        + Mathf.Sin(time * 2.5f) * 1.5f
        + weaponBob;

    if (!grounded)
        weaponAngle = velocityY > 0 ? 18f : -12f;

    float weaponX = 0.18f;
    float weaponY = 1.02f;

    if (attackTimer > 0)
    {
        float progress = 1f - attackTimer / 0.24f;

        float pullback = Mathf.Sin(
            Mathf.Clamp01(progress * 5f) * Mathf.PI);

        weaponX += thrust * 0.85f - pullback * 0.22f;
        weaponY += thrust * 0.08f;

        weaponAngle = -bodyTilt;
    }

    spear.localPosition = new Vector3(
        weaponX, weaponY, 0);

    spear.localRotation =
        Quaternion.Euler(0, 0, weaponAngle);

    bogdanHand.localPosition = new Vector3(
        0.55f + thrust * 0.48f,
        1.02f + thrust * 0.08f,
        0);

    bogdanSleeve.localPosition = new Vector3(
        0.35f + thrust * 0.18f,
        1.06f,
        0);

    bogdanSleeve.localScale = new Vector3(
        0.43f + thrust * 0.45f,
        0.32f,
        1);

    bogdanCuff.localPosition = new Vector3(
        0.43f + thrust * 0.42f,
        1.01f + thrust * 0.06f,
        0);
}
    void CreatePlayer()
{
    player = Group("Uncle Bogdan", 0, 0);
    body = Group("Bogdan sprite", 0, 0);
    body.SetParent(player, false);

    // Сапоги
    Box("Boot", -0.19f, 0.12f,
        0.34f, 0.24f, "261C19", 20, body);

    Box("Boot", 0.22f, 0.12f,
        0.38f, 0.24f, "35251E", 20, body);

    // Штаны
    Box("Pants", 0, 0.4f,
        0.66f, 0.46f, "4B392B", 19, body);

    Box("Pants shadow", -0.19f, 0.4f,
        0.22f, 0.46f, "352920", 20, body);

    // Голубая рубашка
    Box("Shirt outline", 0, 0.94f,
        0.98f, 0.85f, "263B40", 20, body);

    Box("Shirt", 0, 0.96f,
        0.86f, 0.75f, "86B6BE", 21, body);

    Box("Shirt shadow", -0.29f, 0.94f,
        0.25f, 0.75f, "587F89", 22, body);

    Box("Shirt light", 0.31f, 0.97f,
        0.16f, 0.68f, "A8D1D4", 22, body);

    // Расстёгнутый ворот
    Box("Chest", 0.07f, 1.22f,
        0.42f, 0.33f, "B97852", 23, body);

    Box("Chest lower", 0.08f, 1.04f,
        0.24f, 0.25f, "B97852", 23, body);

    Box("Chest hair", 0.06f, 1.13f,
        0.09f, 0.22f, "503326", 24, body);

    Box("Chest hair", 0.15f, 1.19f,
        0.06f, 0.12f, "674231", 24, body);

    Box("Chest hair", -0.04f, 1.21f,
        0.06f, 0.13f, "573528", 24, body);

    Transform collarLeft = Box("Collar",
        -0.18f, 1.24f,
        0.16f, 0.34f, "B5D7D8", 25, body);

    collarLeft.localRotation =
        Quaternion.Euler(0, 0, 30);

    Transform collarRight = Box("Collar",
        0.28f, 1.24f,
        0.14f, 0.32f, "B5D7D8", 25, body);

    collarRight.localRotation =
        Quaternion.Euler(0, 0, -30);

    // Пуговицы
    for (int i = 0; i < 3; i++)
    {
        Box("Button", 0.07f, 0.7f + i * 0.1f,
            0.045f, 0.045f, "DAE5D9", 25, body);
    }

    // Ремень
    Box("Belt", 0, 0.59f,
        0.88f, 0.12f, "30211B", 26, body);

    Box("Buckle", 0.11f, 0.59f,
        0.17f, 0.12f, "B69A57", 27, body);

    // Шея
    Box("Neck", 0.02f, 1.4f,
        0.39f, 0.28f, "A86B48", 26, body);

    // Голова
    Box("Head outline", 0.03f, 1.72f,
        0.76f, 0.76f, "36251F", 27, body);

    Box("Face", 0.06f, 1.72f,
        0.67f, 0.68f, "CE8D62", 28, body);

    Box("Face light", 0.19f, 1.75f,
        0.36f, 0.52f, "E2A477", 29, body);

    Box("Chin", 0.09f, 1.42f,
        0.48f, 0.17f, "CB875E", 29, body);

    Box("Ear", -0.32f, 1.7f,
        0.15f, 0.23f, "BC7953", 29, body);

    // Причёска
    Box("Hair", 0, 2.05f,
        0.77f, 0.23f, "211B19", 30, body);

    Box("Hair top", -0.02f, 2.18f,
        0.57f, 0.12f, "251E1A", 30, body);

    Box("Hair shine", -0.08f, 2.12f,
        0.45f, 0.055f, "49372D", 31, body);

    Box("Side hair", -0.27f, 1.92f,
        0.19f, 0.32f, "241C19", 31, body);

    Box("Sideburn", -0.23f, 1.78f,
        0.09f, 0.17f, "30231D", 31, body);

    // Брови
    Box("Eyebrow", 0.03f, 1.88f,
        0.2f, 0.055f, "39281F", 32, body);

    Box("Eyebrow", 0.29f, 1.88f,
        0.14f, 0.055f, "39281F", 32, body);

    // Глаза
    Box("Eye", 0.05f, 1.8f,
        0.13f, 0.075f, "EBDEC6", 32, body);

    Box("Eye", 0.29f, 1.8f,
        0.11f, 0.075f, "EBDEC6", 32, body);

    Box("Pupil", 0.08f, 1.8f,
        0.055f, 0.075f, "201B19", 33, body);

    Box("Pupil", 0.32f, 1.8f,
        0.055f, 0.075f, "201B19", 33, body);

    // Нос
    Box("Nose", 0.19f, 1.7f,
        0.1f, 0.17f, "BB744D", 33, body);

    Box("Nose tip", 0.23f, 1.65f,
        0.15f, 0.07f, "DF976A", 34, body);

    // ЛЕГЕНДАРНЫЕ УСЫ
    Box("Legendary moustache", 0.14f, 1.59f,
        0.56f, 0.105f, "281C17", 35, body);

    Box("Moustache left", -0.11f, 1.55f,
        0.14f, 0.1f, "30201A", 35, body);

    Box("Moustache right", 0.39f, 1.55f,
        0.12f, 0.1f, "30201A", 35, body);

    Box("Moustache highlight", 0.12f, 1.62f,
        0.32f, 0.03f, "4E3426", 36, body);

    Box("Smile", 0.15f, 1.49f,
        0.22f, 0.035f, "844631", 34, body);

    // Рука и закатанные рукава
    Box("Sleeve", 0.35f, 1.06f,
        0.43f, 0.32f, "79A8B1", 37, body);

    Box("Rolled sleeve", 0.43f, 1.01f,
        0.24f, 0.27f, "B1D1D2", 38, body);

    // Копьё
    spear = Group("Bogdan spear", 0, 0);
    spear.SetParent(body, false);

    Box("Shaft", 0.6f, 0,
        3.2f, 0.085f, "946837", 39, spear);

    Box("Shaft highlight", 0.6f, 0.025f,
        3.2f, 0.025f, "C3995C", 40, spear);

    Box("Binding", 2.05f, 0,
        0.25f, 0.13f, "493226", 41, spear);

    Box("Spearhead", 2.25f, 0,
        0.4f, 0.18f, "949DA4", 42, spear);

    Box("Blade", 2.45f, 0,
        0.24f, 0.12f, "BFC7CB", 43, spear);

    Box("Tip", 2.59f, 0,
        0.13f, 0.06f, "E8E9E5", 44, spear);

    Box("Hand", 0.55f, 1.02f,
        0.24f, 0.24f, "D69667", 45, body);
}

    void CreateKnight()
    {
        knight = Group("Sir Velvet", 35, 0);
        knightBody = Group("Golden armor", 0, 0);
        knightBody.SetParent(knight, false);

        Box("Cape", 0.55f, 1.5f,
            1.25f, 2.8f, "651F27", 10, knightBody);

        Box("Boots", 0, 0.3f,
            1.25f, 0.6f, "5A4828", 11, knightBody);

        Box("Legs", 0, 0.9f,
            1.05f, 1, "8A6E39", 11, knightBody);

        Box("Armor", 0, 1.8f,
            1.5f, 1.4f, "BC9645", 12, knightBody);

        Box("Armor shine", -0.3f, 1.9f,
            0.35f, 1.15f, "E0BC6A", 13, knightBody);

        Box("Shoulders", 0, 2.35f,
            2, 0.55f, "9E7937", 14, knightBody);

        Box("Helmet", -0.1f, 2.95f,
            1.05f, 1, "D5AA51", 15, knightBody);

        Box("Visor", -0.27f, 3,
            0.85f, 0.13f, "1A1518", 16, knightBody);

        Box("Plume", 0.15f, 3.65f,
            0.45f, 0.55f, "85252A", 14, knightBody);

        Transform sword = Box("Sword",
            -1.2f, 1.7f,
            0.23f, 3,
            "B0B2B7", 15, knightBody);

        sword.localRotation = Quaternion.Euler(0, 0, 25);
    }

    void CreateWeather()
    {
        for (int i = 0; i < 150; i++)
        {
            Transform drop = Box(
                "Rain",
                Random.Range(-12f, 12f),
                Random.Range(-4f, 12f),
                0.018f,
                Random.Range(0.13f, 0.35f),
                "87909B55", 40);

            drop.rotation = Quaternion.Euler(0, 0, -15);
            rain.Add(drop);
        }

        for (int i = 0; i < 35; i++)
        {
            ash.Add(Box(
                "Ash",
                Random.Range(-12f, 12f),
                Random.Range(-3f, 10f),
                0.045f,
                0.045f,
                "D99659AA", 41));
        }
    }

    void Update()
    {
        if (player == null || body == null || spear == null)
            return;

        float dt = Time.deltaTime;
        justJumpedFromGround = false;

        if (BogdanStoryAndZones.IsInDialogue || BogdanForge.IsOpen || BogdanCutscenes.IsPlaying || BogdanAbyssBosses.IsCodePanelOpen)
        {
            velocityX = 0f;
            attackTimer = Mathf.Max(0f, attackTimer - dt);
            attackCooldown = Mathf.Max(0f, attackCooldown - dt);
            UpdateWeather(dt);
            messageTimer -= dt;
            return;
        }

        float input = 0;
        bool jump = false;
        bool attack = false;
        bool reset = false;

#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;

        if (kb != null)
        {
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed)
                input -= 1;

            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed)
                input += 1;

            jump = kb.spaceKey.wasPressedThisFrame;
            attack = kb.jKey.wasPressedThisFrame;
            reset = kb.rKey.wasPressedThisFrame;
        }

        if (Mouse.current != null)
            attack |= Mouse.current.leftButton.wasPressedThisFrame;
#else
        if (Input.GetKey(KeyCode.A)) input -= 1;
        if (Input.GetKey(KeyCode.D)) input += 1;

        jump = Input.GetKeyDown(KeyCode.Space);
        attack = Input.GetMouseButtonDown(0)
                 || Input.GetKeyDown(KeyCode.J);
        reset = Input.GetKeyDown(KeyCode.R);
#endif

        bool allowStandaloneReset = !BogdanCampaign.Active
            && (BogdanApocalypse.Instance == null || BogdanApocalypse.Instance.State == 2)
            && (BogdanSaveRoom.Instance == null || !BogdanSaveRoom.Instance.Inside)
            && !BogdanStoryAndZones.IsInCustomZone;

        if (reset && allowStandaloneReset)
        {
            Respawn();
            knightDead = false;
            if (knight != null)
                knight.gameObject.SetActive(true);
        }

        if (input != 0)
            facing = Mathf.Sign(input);

        // Обновляем статус водных зон по текущим координатам игрока
        waterZoneCount = WaterZone.CountContaining(player.position, out waterSurfaceY);
        bool underwater = IsUnderwater;

        swimCooldown = Mathf.Max(0f, swimCooldown - dt);
        swimStrokeTimer = Mathf.Max(0f, swimStrokeTimer - dt);

        float shopSpeedMult = BogdanShop.Instance != null ? BogdanShop.Instance.MoveSpeedMult : 1f;
        float forgeSpeedMult = BogdanForge.Instance != null ? BogdanForge.Instance.MoveSpeedMult : 1f;
        float totalSpeedMult = shopSpeedMult * forgeSpeedMult;
        bool hasWaterGills = BogdanShop.Instance != null && BogdanShop.Instance.HasWaterGills;
        float swimBoostMult = BogdanShop.Instance != null ? BogdanShop.Instance.SwimImpulseMult : 1f;

        if (underwater)
        {
            float waterSpd = hasWaterGills ? 1.0f : UnderwaterSpeedMult;
            float targetVx = input * speed * waterSpd * totalSpeedMult;
            float rate = input != 0 ? UnderwaterAccel : UnderwaterDrag;
            velocityX = Mathf.MoveTowards(velocityX, targetVx, rate * dt);

            coyote = 0f;
            jumpBuffer = 0f;

            // Гребок вверх как в Mario: работает в любой момент без проверки земли и не тратит двойной прыжок
            if (jump && swimCooldown <= 0f)
            {
                velocityY = SwimUpImpulse * swimBoostMult;
                grounded = false;
                swimCooldown = SwimCooldownDuration;
                swimStrokeTimer = 0.24f;
                SpawnWaterBubbles(player.position + new Vector3(-facing * 0.15f, 0.55f, 0f), Random.Range(2, 4));
            }
        }
        else
        {
            velocityX = Mathf.MoveTowards(
                velocityX,
                input * speed * totalSpeedMult,
                55f * dt);

            if (grounded)
                coyote = 0.1f;
            else
                coyote -= dt;

            if (jump)
                jumpBuffer = 0.12f;
            else
                jumpBuffer -= dt;

            if (jumpBuffer > 0 && coyote > 0)
            {
                float jumpMult = BogdanShop.Instance != null ? BogdanShop.Instance.JumpPowerMult : 1f;
                velocityY = jumpPower * jumpMult;
                grounded = false;
                coyote = 0;
                jumpBuffer = 0;
                justJumpedFromGround = true;
            }
        }

        Vector3 pos = player.position;

        float oldY = pos.y;

        pos.x += velocityX * dt;
        pos.x = Mathf.Clamp(pos.x, minWorldX, maxWorldX);

        if (underwater)
        {
            velocityY -= gravity * UnderwaterGravityMult * dt;
            if (velocityY < -UnderwaterMaxSinkSpeed)
                velocityY = -UnderwaterMaxSinkSpeed;
        }
        else
        {
            velocityY -= gravity * dt;
        }

        pos.y += velocityY * dt;

        grounded = false;

        if (velocityY <= 0)
        {
            foreach (Rect platform in platforms)
            {
                if (pos.x + 0.25f < platform.xMin ||
                    pos.x - 0.25f > platform.xMax)
                    continue;

                if (oldY >= platform.yMax - 0.01f &&
                    pos.y <= platform.yMax)
                {
                    pos.y = platform.yMax;
                    velocityY = 0;
                    grounded = true;
                }
            }
        }

        // Изоляция этажей лабиринта: потолок и страховка по полу (safety clamp),
        // чтобы нельзя было упасть на нижний этаж или выпрыгнуть в чужую комнату сверху!
        bool inBossArena = BogdanApocalypse.Instance != null && BogdanApocalypse.Instance.State == 3;
        bool inSaveRoom = BogdanSaveRoom.Instance != null && BogdanSaveRoom.Instance.Inside;
        if (roomBoundsActive && !inBossArena && !inSaveRoom)
        {
            if (pos.y + 2.25f > roomCeilingY)
            {
                pos.y = roomCeilingY - 2.25f;
                if (velocityY > 0f) velocityY = 0f;
            }
            if (pos.y < roomFloorY - 2.0f)
            {
                pos.y = roomFloorY + 0.12f;
                velocityY = 0f;
                grounded = true;
            }
        }

        player.position = pos;

        // Проверяем выход через верхнюю границу воды — даём лёгкий буст выныривания
        waterZoneCount = WaterZone.CountContaining(pos, out float postSurfaceY);
        if (postSurfaceY > -9000f)
            waterSurfaceY = postSurfaceY;
        bool nowUnderwater = IsUnderwater;

        if (wasUnderwater && !nowUnderwater && velocityY > 0.6f && pos.y + 0.75f >= waterSurfaceY - 0.15f)
        {
            velocityY = Mathf.Max(velocityY, SurfaceExitBoost);
            SpawnWaterBubbles(new Vector3(pos.x, waterSurfaceY - 0.1f, 0f), 4);
        }
        wasUnderwater = nowUnderwater;

        if (!roomBoundsActive && pos.y < -5)
        {
            Respawn();
            ShowMessage("Прыгнул туда, куда не видел.", 2);
        }

        body.localScale = new Vector3(facing, 1, 1);

        float bob = grounded && Mathf.Abs(velocityX) > 0.5f
            ? Mathf.Abs(Mathf.Sin(Time.time * 13)) * 0.09f
            : 0;

        body.localPosition = new Vector3(0, bob, 0);

        attackCooldown -= dt;
        attackTimer -= dt;

        bool verticalSlashOverride = attack
            && BogdanHollowCombat.Instance != null
            && BogdanHollowCombat.Instance.WantsVerticalAttack(grounded);

        if (attack && attackCooldown <= 0 && !verticalSlashOverride)
        {
            attackTimer = 0.24f;
            attackCooldown = 0.38f;
            hitThisAttack = false;

            if (nowUnderwater)
            {
                velocityX -= facing * 1.8f;
                SpawnWaterBubbles(player.position + new Vector3(facing * 1.05f, 1.02f, 0f), Random.Range(2, 5));
            }
        }

        float thrust = attackTimer > 0
            ? Mathf.Sin((1 - attackTimer / 0.24f) * Mathf.PI)
            : 0;

        spear.localPosition = new Vector3(
            0.18f + thrust * 0.85f, 1.02f, 0);

        spear.localRotation = Quaternion.Euler(
            0, 0, attackTimer > 0 ? 0 : 8);

        UpdateKnight(dt, thrust);
        UpdateWeather(dt);

        messageTimer -= dt;
    }

    void UpdateKnight(float dt, float thrust)
    {
        if (knightDead || knight == null || knightBody == null)
            return;

        if (velvetFlashTimer > 0f)
        {
            velvetFlashTimer = Mathf.Max(0f, velvetFlashTimer - dt);
            float pulse = 1f + velvetFlashTimer * 0.45f;
            knightBody.localScale = new Vector3(pulse, pulse, 1f);
        }
        else if (knightBody.localScale != Vector3.one)
        {
            knightBody.localScale = Vector3.one;
        }

        float distance = knight.position.x - player.position.x;
        float dy = Mathf.Abs(player.position.y - knight.position.y);

        if (Mathf.Abs(distance) > 8 || dy > 5f)
        {
            knightTimer = 0;
            velvetEngaged = false;
            knightBody.localPosition = Vector3.zero;
            return;
        }

        if (!velvetEngaged && Mathf.Abs(distance) <= 7.5f && dy <= 4f &&
            BogdanCutscenes.Instance != null &&
            BogdanCutscenes.Instance.TryPlayVelvetCutscene(knight, null))
        {
            knightTimer = 0;
            return;
        }

        if (!velvetEngaged)
        {
            var sc = BogdanBossScaling.GetBossScale();
            velvetTier = sc.tier;
            velvetMaxHP = Mathf.Clamp(1 + (sc.tier - 1) / 2, 1, 5);
            velvetHP = velvetMaxHP;
            velvetCooldownMult = sc.cooldownMult;
            velvetEngaged = true;
        }

        knightTimer += dt / Mathf.Max(BogdanBossScaling.MinCooldownMultiplier, velvetCooldownMult);

        float cycle = knightTimer % 4f;

        bool vulnerable = cycle > 1.5f && cycle < 3f;

        float crouch = vulnerable ? -1.85f : 0;

        knightBody.localPosition = Vector3.Lerp(
            knightBody.localPosition,
            new Vector3(0, crouch, 0),
            dt * 15);

        float reachMult = BogdanShop.Instance != null ? BogdanShop.Instance.SpearReachMult : 1f;

        if (thrust > 0.5f && !hitThisAttack &&
            distance * facing >= -0.25f &&
            Mathf.Abs(distance) <= 3.5f * reachMult &&
            dy < 1.15f)
        {
            hitThisAttack = true;

            if (vulnerable)
            {
                int dmg = BogdanShop.Instance != null ? BogdanShop.Instance.ComputeSpearDamage(1) : 1;
                DamageKnight(dmg);
                if (BogdanShop.Instance != null)
                    BogdanShop.Instance.OnSpearHitEnemyOrBoss();
            }
            else
            {
                ShowMessage("0 урона. Золотая кираса.", 1);
            }
        }

        if (!knightDead &&
            cycle > 3.1f && cycle < 3.5f &&
            Mathf.Abs(distance) < 2.6f &&
            dy < 1.5f)
        {
            if (BogdanShop.Instance != null && BogdanShop.Instance.TryAbsorbHit(player.position))
            {
                knightTimer = 3.55f;
                velocityX = -Mathf.Sign(distance == 0f ? 1f : distance) * 8f;
            }
            else
            {
                Respawn();
                ShowMessage("Жадность на втором ударе.", 2);
            }
        }
    }

    void Respawn()
    {
        if (player == null)
            return;
        player.position = Vector3.zero;
        velocityX = 0;
        velocityY = 0;
        knightTimer = 0;
        velvetEngaged = false;
        attackTimer = 0;
        grounded = false;
        RefreshUnderwaterState(true);
    }

    void UpdateWeather(float dt)
    {
        if (cam == null)
            return;

        float cx = cam.transform.position.x;

        foreach (Transform drop in rain)
        {
            if (drop == null) continue;
            drop.position += new Vector3(-3, -13, 0) * dt;

            if (drop.position.y < -4 ||
                Mathf.Abs(drop.position.x - cx) > 14)
            {
                drop.position = new Vector3(
                    cx + Random.Range(-11f, 13f),
                    Random.Range(9f, 14f),
                    0);
            }
        }

        foreach (Transform ember in ash)
        {
            if (ember == null) continue;
            ember.position += new Vector3(
                -0.8f,
                0.55f,
                0) * dt;

            if (ember.position.y > 10 ||
                Mathf.Abs(ember.position.x - cx) > 14)
            {
                ember.position = new Vector3(
                    cx + Random.Range(-10f, 10f),
                    0, 0);
            }
        }
    }

    void LateUpdate()
    {
        if (player == null || cam == null)
            return;

        float desiredY = Mathf.Max(3f, player.position.y + 1.5f);
        bool inBossArena = BogdanApocalypse.Instance != null && BogdanApocalypse.Instance.State == 3;
        bool inSaveRoom = BogdanSaveRoom.Instance != null && BogdanSaveRoom.Instance.Inside;

        // Зажимаем камеру по вертикали в границах текущей комнаты, чтобы соседние этажи не попадали в кадр
        if (roomBoundsActive && !inBossArena && !inSaveRoom)
        {
            float halfH = cam.orthographicSize;
            float minCamY = roomFloorY + halfH - 1.55f;
            float maxCamY = Mathf.Max(minCamY, roomCeilingY - halfH + 0.35f);
            desiredY = Mathf.Clamp(player.position.y + 1.5f, minCamY, maxCamY);
        }

        Vector3 target = new Vector3(
            player.position.x + facing * 1.3f,
            desiredY,
            -10);

        cam.transform.position = Vector3.Lerp(
            cam.transform.position,
            target,
            1f - Mathf.Exp(-6f * Time.deltaTime));
    }

    void ShowMessage(string text, float duration)
    {
        message = text;
        messageTimer = duration;
    }

    void OnGUI()
    {
        if (player == null)
            return;

        bool inBoss = BogdanApocalypse.Instance != null && BogdanApocalypse.Instance.State == 3;
        bool inSaveRoom = BogdanSaveRoom.Instance != null && BogdanSaveRoom.Instance.Inside;
        bool inAbyssBoss = BogdanAbyssBosses.Instance != null && BogdanAbyssBosses.Instance.HasActiveBoss;
        bool inCutscene = BogdanCutscenes.IsPlaying;

        if (messageTimer > 0 && !string.IsNullOrEmpty(message) && !inCutscene)
            BogdanUITheme.DrawNoticeBanner(message, 0.08f, C("F2DFB4"));

        if (!inBoss && !inSaveRoom && !inCutscene && IsUnderwater)
            BogdanUITheme.DrawWaterBadge(18f, 126f, true);

        if (!knightDead && !inBoss && !inSaveRoom && !inCutscene && knight != null &&
            Mathf.Abs(player.position.x - knight.position.x) < 8f &&
            Mathf.Abs(player.position.y - knight.position.y) < 5f)
        {
            int displayTier = velvetEngaged ? velvetTier : BogdanBossScaling.GetBossScale().tier;
            BogdanUITheme.DrawBossHPBar(
                "sir_velvet",
                BogdanBossScaling.FormatBossName("СИР ВЕЛЬВЕТ — ЭЛИТНЫЙ РЫЦАРЬ", displayTier),
                velvetHP,
                Mathf.Max(1, velvetMaxHP),
                false,
                false,
                C("8C1F2E"),
                false
            );
        }

        if (!inBoss && !inSaveRoom && !inAbyssBoss && !inCutscene && !BogdanStoryAndZones.IsInDialogue && !BogdanForge.IsOpen && !BogdanShop.IsRomanDuelActive)
        {
            string hint = IsUnderwater
                ? "A/D — плавание   SPACE — гребок вверх   ЛКМ/W/S — копьё"
                : "A/D — движение   SPACE — прыжок   ЛКМ — укол   SHIFT — рывок";
            float bw = Mathf.Min(640f, Screen.width - 40f);
            Rect r = new Rect((Screen.width - bw) * 0.5f, Screen.height - 36f, bw, 26f);
            BogdanUITheme.DrawBadge(r);
            BogdanUITheme.DrawOutlinedText(r, hint, 11, C("D9CBAE"), TextAnchor.MiddleCenter, false, false);
        }
    }
}