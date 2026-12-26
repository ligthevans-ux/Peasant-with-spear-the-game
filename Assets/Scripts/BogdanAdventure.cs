using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DefaultExecutionOrder(250)]
public class BogdanAdventure : MonoBehaviour
{
    public static BogdanAdventure Instance { get; private set; }

    OstrieGenerator game;
    BogdanExpansion expansion;
    BogdanHitEffects effects;
    BogdanCampaign campaign;
    BogdanApocalypse apocalypse;

    Transform player;
    Transform body;
    Camera cam;
    Sprite pixel;

    List<Rect> platforms;

    FieldInfo zoneField;
    FieldInfo hpField;
    FieldInfo coinsField;
    FieldInfo speedField;
    FieldInfo jumpField;
    FieldInfo vyField;
    FieldInfo vxField;
    FieldInfo groundedField;
    FieldInfo deadField;

    int room = -1;
    int previousZone = -1;

    int xp;
    int level = 1;
    int points;

    int speedLevel;
    int jumpLevel;

    bool doubleJump;
    bool airJumpUsed;
    bool ready;
    bool showMap;
    bool showSkills;

    public int Room { get => room; set => room = value; }
    public int XP { get => xp; set => xp = value; }
    public int Level { get => level; set => level = value; }
    public int Points { get => points; set => points = value; }
    public int SpeedLevel { get => speedLevel; set => speedLevel = value; }
    public int JumpLevel { get => jumpLevel; set => jumpLevel = value; }
    public bool DoubleJump { get => doubleJump; set => doubleJump = value; }
    public bool AirJumpUsed { get => airJumpUsed; set => airJumpUsed = value; }
    public bool Ready => ready;
    public bool ShowMap { get => showMap; set => showMap = value; }
    public bool ShowSkills { get => showSkills; set => showSkills = value; }
    public IList LootList => loot;
    public int CurrentRoomPublic() => CurrentRoom();
    public void PublicTravel(int target, float x, float y) => Travel(target, x, y);
    public void PublicAddXP(int amount) => AddXP(amount);

    void Awake()
    {
        Instance = this;
    }

    float noticeTime;
    float doorCooldown;

    string notice = "";

    GUIStyle labelStyle;

    class Loot
    {
        public Transform root;
        public Vector3 origin;
        public int type;
        public bool taken;
        public float phase;
    }

    class Door
    {
        public Vector3 position;
        public int from;
        public int to;
        public float targetX;
        public float targetY;
        public string label;
        public bool locked;
    }

    List<Loot> loot = new List<Loot>();
    List<Door> doors = new List<Door>();

    Door nearby;

    BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
    BindingFlags anyFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (FindFirstObjectByType<BogdanAdventure>() != null)
            return;

        new GameObject("Bogdan Adventure").AddComponent<BogdanAdventure>();
    }

    IEnumerator Start()
    {
        while (true)
        {
            game = FindFirstObjectByType<OstrieGenerator>();
            expansion = FindFirstObjectByType<BogdanExpansion>();
            effects = FindFirstObjectByType<BogdanHitEffects>();

            GameObject p = GameObject.Find("Uncle Bogdan");

            if (game != null && expansion != null && p != null)
            {
                player = p.transform;
                break;
            }

            yield return null;
        }

        yield return null;
        yield return null;

        body = player.Find("Bogdan sprite");
        cam = Camera.main;

        System.Type g = typeof(OstrieGenerator);
        System.Type e = typeof(BogdanExpansion);

        zoneField = e.GetField("zone", flags);
        hpField = e.GetField("hp", flags);
        coinsField = e.GetField("coins", flags);

        speedField = g.GetField("speed", flags);
        jumpField = g.GetField("jumpPower", flags);

        vyField = g.GetField("velocityY", flags);
        vxField = g.GetField("velocityX", flags);

        groundedField = g.GetField("grounded", flags);
        deadField = g.GetField("knightDead", flags);

        platforms = (List<Rect>)g.GetField("platforms", flags).GetValue(game);

        Texture2D tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.filterMode = FilterMode.Point;
        tex.Apply();

        pixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1);

        BuildMine();
        BuildTower();
        BuildDoors();
        ScatterLoot();

        ChangeSounds();

        ready = true;

        Debug.Log("BOGDAN ADVENTURE 0.5");
    }

    Color C(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out Color color);
        return color;
    }

    Transform Box(string name, float x, float y, float w, float h, string color, int order, Transform parent = null)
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

    void Platform(float x, float y, float width, string color)
    {
        Box("Rock", x, y - 0.28f, width, 0.56f, color, 3);
        Box("Edge", x, y - 0.05f, width, 0.1f, "A79172", 4);

        for (int i = 0; i < width * 3; i++)
        {
            Box("Rock details",
                x + Random.Range(-width * 0.48f, width * 0.48f),
                y - Random.Range(0.15f, 0.5f),
                Random.Range(0.08f, 0.35f),
                0.08f,
                "302D38", 5);
        }

        platforms.Add(new Rect(x - width / 2, y - 0.56f, width, 0.56f));
    }

    void BuildMine()
    {
        float y = 68;

        Box("Mine darkness", 15, y + 5, 90, 29, "101621", -9);

        for (int i = -15; i < 55; i += 2)
        {
            float height = Random.Range(3f, 14f);
            Box("Cave pillar", i, y + height / 2, Random.Range(0.7f, 2.4f), height, "192231", -7);
            Box("Stalactite", i, y + 13, Random.Range(0.25f, 0.8f), Random.Range(2f, 7f), "253044", -6);
        }

        for (int i = 0; i < 85; i++)
        {
            Box("Crystal glow", Random.Range(-10f, 45f), y + Random.Range(0.5f, 12f), 0.12f, 0.12f, "3C738D", -3);
        }

        for (int i = 0; i < 12; i++)
        {
            float x = -5 + i * 4;
            Box("Wood support", x, y + 2, 0.23f, 4, "4C3830", -2);
            Box("Wood support", x, y + 4, 3, 0.24f, "624938", -2);
            Box("Lantern", x + 0.5f, y + 3.4f, 0.23f, 0.38f, "F6AA5F", -1);
        }

        Platform(17, y, 52, "252A36");
        Platform(5, y + 1.8f, 4, "394354");
        Platform(10, y + 3.6f, 4, "394354");
        Platform(15, y + 5.4f, 4, "394354");
        Platform(20, y + 7.2f, 4, "394354");
        Platform(14, y + 9, 5, "394354");
        Platform(8, y + 10.8f, 5, "394354");
        Platform(25, y + 5.5f, 4, "394354");
        Platform(30, y + 3.5f, 4, "394354");
        Platform(35, y + 1.7f, 4, "394354");

        for (int i = 0; i < 30; i++)
        {
            float x = Random.Range(-6f, 41f);
            float h = Random.Range(0.2f, 1.1f);
            Transform crystal = Box("Blue crystal", x, y + h / 2, 0.18f, h, "326E90", 6);
            crystal.rotation = Quaternion.Euler(0, 0, Random.Range(-28f, 28f));
        }
    }

    void BuildTower()
    {
        float y = 100;

        Box("Tower sky", 15, y + 8, 90, 34, "302D49", -9);

        for (int i = -10; i < 55; i += 5)
        {
            Box("Tower pillar", i, y + 7, 1.3f, 24, "423C56", -6);
            Box("Pillar light", i + 0.45f, y + 7, 0.18f, 24, "62546C", -5);
            Box("Tall window", i + 2.5f, y + 7, 2.3f, 10, "6F5269", -4);
            Box("Window", i + 2.5f, y + 7, 0.13f, 10, "302C40", -3);
            Box("Window", i + 2.5f, y + 8, 2.3f, 0.13f, "302C40", -3);
        }

        for (int i = 0; i < 90; i++)
        {
            Box("Golden dust", Random.Range(-8f, 40f), y + Random.Range(0f, 17f), 0.05f, 0.05f, "E0B994", -1);
        }

        Platform(17, y, 52, "3D3446");
        Platform(6, y + 1.9f, 4, "55475D");
        Platform(11, y + 3.8f, 4, "55475D");
        Platform(16, y + 5.7f, 4, "55475D");
        Platform(21, y + 7.6f, 4, "55475D");
        Platform(16, y + 9.5f, 4, "55475D");
        Platform(11, y + 11.4f, 4, "55475D");
        Platform(6, y + 13.3f, 5, "55475D");
        Platform(28, y + 4.5f, 5, "8B7454");

        Box("Bell rope", 6, y + 17, 0.12f, 4, "AF8550", 6);
        Box("Bell top", 6, y + 16, 1.2f, 0.8f, "AF8746", 7);
        Box("Bell body", 6, y + 15.4f, 1.7f, 0.75f, "C39B52", 7);
        Box("Bell bottom", 6, y + 14.95f, 2.1f, 0.22f, "D8B76B", 8);
        Box("Bell hammer", 6, y + 14.7f, 0.32f, 0.4f, "806239", 7);
    }

    void BuildDoors()
    {
        AddDoor(-4, 0, 0, 4, 0, 68, "СТАРЫЕ ШАХТЫ");
        AddDoor(0, 68, 4, 0, -4, 0, "СГОРЕВШИЙ ХУТОР");
        AddDoor(8, 78.8f, 4, 5, 6, 113.3f, "ТАЙНЫЙ ПРОХОД В БАШНЮ", true);
        AddDoor(6, 113.3f, 5, 4, 8, 78.8f, "СТАРЫЕ ШАХТЫ");
        AddDoor(-3, 16, 1, 0, 40, 0, "ВЕРНУТЬСЯ В ХУТОР");
        AddDoor(21, 17.7f, 1, 5, 0, 100, "КОЛОКОЛЬНЯ");
        AddDoor(0, 100, 5, 1, 21, 17.7f, "ПРОКЛЯТЫЙ ЛЕС", true);
        AddDoor(38, 68, 4, 1, 5, 16, "ПРОКЛЯТЫЙ ЛЕС", true);
        AddDoor(5, 16, 1, 4, 38, 68, "СТАРЫЕ ШАХТЫ");
        AddDoor(-3, 32, 2, 1, 40, 16, "ПРОКЛЯТЫЙ ЛЕС");
        AddDoor(-3, 48, 3, 2, 40, 32, "ЦИТАДЕЛЬ");
    }

    void AddDoor(float x, float y, int from, int to, float targetX, float targetY, string label, bool locked = false)
    {
        Door d = new Door
        {
            position = new Vector3(x, y, 0),
            from = from,
            to = to,
            targetX = targetX,
            targetY = targetY,
            label = label,
            locked = locked
        };

        doors.Add(d);

        Box("Door shadow", x, y + 1.4f, 1.9f, 2.8f, "11131D", 6);
        Box("Door frame", x - 1, y + 1.4f, 0.16f, 2.9f, "59848D", 7);
        Box("Door frame", x + 1, y + 1.4f, 0.16f, 2.9f, "59848D", 7);
        Box("Door top", x, y + 2.8f, 2.15f, 0.22f, "80BBC0", 7);
        Box("Door light", x, y + 1.35f, 0.09f, 2.5f, "79B6D0", 8);
        Box("Rune", x, y + 3.15f, 0.25f, 0.25f, "A9E8EE", 8).rotation = Quaternion.Euler(0, 0, 45);
    }

    void ScatterLoot()
    {
        // Хутор
        AddLoot(3, 0.8f, 0);
        AddLoot(5, 2.3f, 1);
        AddLoot(9, 3.6f, 1);
        AddLoot(14.8f, 2, 0);
        AddLoot(19, 0.8f, 2);
        AddLoot(26.8f, 2, 1);
        AddLoot(31, 0.8f, 2);
        AddLoot(39, 0.8f, 3);

        // Лес
        AddLoot(6, 18.4f, 1);
        AddLoot(10, 19.6f, 3);
        AddLoot(13, 18.3f, 0);
        AddLoot(19, 16.8f, 2);
        AddLoot(27, 18, 1);
        AddLoot(34, 18.8f, 3);

        // Цитадель
        AddLoot(7, 34.8f, 0);
        AddLoot(12, 36.3f, 3);
        AddLoot(20, 34.8f, 1);
        AddLoot(25, 36.3f, 3);
        AddLoot(29, 34.5f, 2);
        AddLoot(34, 34.8f, 1);

        // Шахты
        AddLoot(5, 70.6f, 1);
        AddLoot(10, 72.4f, 0);
        AddLoot(15, 74.2f, 1);
        AddLoot(20, 76, 3);
        AddLoot(14, 77.8f, 1);
        AddLoot(8, 79.6f, 3);
        AddLoot(25, 74.3f, 1);
        AddLoot(30, 72.3f, 0);
        AddLoot(35, 70.5f, 2);

        // Колокольня
        AddLoot(6, 102.7f, 1);
        AddLoot(11, 104.6f, 0);
        AddLoot(16, 106.5f, 1);
        AddLoot(21, 108.4f, 3);
        AddLoot(16, 110.3f, 0);
        AddLoot(11, 112.2f, 1);
        AddLoot(6, 114.1f, 3);
        AddLoot(28, 105.3f, 3);
    }

    void AddLoot(float x, float y, int type)
    {
        Loot item = new Loot
        {
            root = new GameObject("Collectible").transform,
            origin = new Vector3(x, y, 0),
            type = type,
            phase = Random.Range(0f, 6f)
        };

        item.root.position = item.origin;

        string color = type == 0 ? "FFD564" :
            type == 1 ? "53D8FF" :
            type == 2 ? "F65365" :
            "C984FF";

        Transform gem = Box("Pickup", 0, 0, 0.29f, 0.29f, color, 48, item.root);
        gem.localRotation = Quaternion.Euler(0, 0, 45);

        Box("Shine", -0.045f, 0.045f, 0.09f, 0.09f, "FFFFFF", 49, item.root);
        Box("Glow", 0, 0, 0.48f, 0.48f, color + "33", 47, item.root);

        if (type == 2)
        {
            Box("Cross", 0, 0, 0.28f, 0.07f, "FFFFFF", 50, item.root);
            Box("Cross", 0, 0, 0.07f, 0.28f, "FFFFFF", 50, item.root);
        }

        loot.Add(item);
    }

    void UpdateLoot()
    {
        foreach (Loot item in loot)
        {
            if (item.taken)
                continue;

            item.root.position = item.origin + Vector3.up * Mathf.Sin(Time.time * 3 + item.phase) * 0.12f;

            Vector3 center = player.position + Vector3.up;

            if (Vector3.Distance(center, item.root.position) > 1.05f)
                continue;

            if (item.type == 2)
            {
                int hp = (int)hpField.GetValue(expansion);
                if (hp >= 5)
                    continue;

                hpField.SetValue(expansion, Mathf.Min(5, hp + 2));
                Say("РЕПА: +2 ЗДОРОВЬЯ");
            }

            if (item.type == 0)
            {
                int coins = (int)coinsField.GetValue(expansion);
                coinsField.SetValue(expansion, coins + 8);
                Say("+8 ЗОЛОТА");
            }

            if (item.type == 1)
                AddXP(15);

            if (item.type == 3)
                AddXP(40);

            item.taken = true;
            item.root.gameObject.SetActive(false);
        }
    }

    int XPNeeded()
    {
        return 30 + (level - 1) * 15;
    }

    void AddXP(int amount)
    {
        xp += amount;
        Say("+" + amount + " ОПЫТА");

        while (xp >= XPNeeded())
        {
            xp -= XPNeeded();
            level++;
            points++;
            Say("НОВЫЙ УРОВЕНЬ! +1 ОЧКО НАВЫКОВ");
        }
    }

    void ChangeSounds()
    {
        if (effects == null)
            return;

        System.Type t = typeof(BogdanHitEffects);
        FieldInfo swing = t.GetField("swingSound", flags);
        FieldInfo metal = t.GetField("metalSound", flags);

        if (swing != null)
            swing.SetValue(effects, CreateSoftSound(false));

        if (metal != null)
            metal.SetValue(effects, CreateSoftSound(true));
    }

    AudioClip CreateSoftSound(bool impact)
    {
        int rate = 44100;
        float duration = impact ? 0.23f : 0.12f;
        int count = Mathf.CeilToInt(rate * duration);

        float[] data = new float[count];
        System.Random rng = new System.Random(42);
        float smooth = 0;

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / rate;
            float n = (float)rng.NextDouble() * 2 - 1;
            smooth = Mathf.Lerp(smooth, n, 0.07f);

            float sound;
            if (impact)
            {
                sound = Mathf.Sin(t * 190f * 6.283f) * 0.32f * Mathf.Exp(-22f * t);
                sound += Mathf.Sin(t * 580f * 6.283f) * 0.15f * Mathf.Exp(-29f * t);
                sound += smooth * 0.65f * Mathf.Exp(-17f * t);
            }
            else
            {
                float envelope = Mathf.Sin(Mathf.PI * t / duration);
                sound = smooth * envelope * 0.24f;
            }

            data[i] = sound * Mathf.Clamp01((duration - t) / 0.012f);
        }

        AudioClip clip = AudioClip.Create("Soft spear sound", count, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    void Update()
    {
        if (!ready || player == null)
            return;

        bool up = false;
        bool map = false;
        bool skills = false;
        bool jump = false;
        bool reset = false;
        bool one = false;
        bool two = false;
        bool three = false;

#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k == null)
            return;

        up = k.wKey.wasPressedThisFrame;
        map = k.tabKey.wasPressedThisFrame;
        skills = k.pKey.wasPressedThisFrame;
        jump = k.spaceKey.wasPressedThisFrame;
        reset = k.rKey.wasPressedThisFrame;

        one = k.digit1Key.wasPressedThisFrame;
        two = k.digit2Key.wasPressedThisFrame;
        three = k.digit3Key.wasPressedThisFrame;
#else
        up = Input.GetKeyDown(KeyCode.W);
        map = Input.GetKeyDown(KeyCode.Tab);
        skills = Input.GetKeyDown(KeyCode.P);
        jump = Input.GetKeyDown(KeyCode.Space);
        reset = Input.GetKeyDown(KeyCode.R);

        one = Input.GetKeyDown(KeyCode.Alpha1);
        two = Input.GetKeyDown(KeyCode.Alpha2);
        three = Input.GetKeyDown(KeyCode.Alpha3);
#endif

        noticeTime -= Time.deltaTime;
        doorCooldown -= Time.deltaTime;

        if (reset && !BogdanStoryAndZones.IsInDialogue)
        {
            if (!BogdanCampaign.Active && expansion != null)
            {
                room = -1;
                expansion.enabled = true;
                expansion.Zone = 0;
                if (body != null)
                    body.gameObject.SetActive(true);
            }

            showSkills = false;
            showMap = false;
            airJumpUsed = false;
            return;
        }

        if (BogdanStoryAndZones.IsInDialogue)
        {
            showMap = false;
            showSkills = false;
            return;
        }

        if (map)
        {
            showMap = !showMap;
            showSkills = false;
        }

        if (skills)
        {
            showSkills = !showSkills;
            showMap = false;
        }

        if (showSkills && game != null)
        {
            if (one && points >= 1 && speedLevel < 3)
            {
                speedLevel++;
                points--;
                game.Speed = 7f + speedLevel * 0.7f;
                Say("СКОРОСТЬ УВЕЛИЧЕНА");
            }

            if (two && points >= 1 && jumpLevel < 3)
            {
                jumpLevel++;
                points--;
                game.JumpPower = 14f + jumpLevel * 0.65f;
                Say("ПРЫЖОК УЛУЧШЕН");
            }

            if (three && points >= 2 && !doubleJump)
            {
                points -= 2;
                doubleJump = true;
                Say("ПОЛУЧЕН ДВОЙНОЙ ПРЫЖОК");
            }
        }

        if (game != null)
        {
            bool grounded = game.Grounded;
            bool underwater = game.IsUnderwater;
            float vy = game.VelocityY;

            if (grounded || underwater)
                airJumpUsed = false;

            // В воде Space делает гребок вверх и не тратит наземный двойной прыжок
            if (!underwater && doubleJump && jump && !grounded && !airJumpUsed &&
                !game.JustJumpedFromGround && vy < 11.5f)
            {
                game.VelocityY = 13.5f;
                airJumpUsed = true;
            }
        }

        if (BogdanStoryAndZones.IsInCustomZone)
            return;

        UpdateLoot();

        int current = CurrentRoom();
        if (previousZone != current)
        {
            previousZone = current;
            if (current == 4)
                Say("СТАРЫЕ ШАХТЫ");
            if (current == 5)
                Say("КОЛОКОЛЬНЯ");
        }

        nearby = null;

        if (!BogdanCampaign.Active)
        {
            foreach (Door d in doors)
            {
                if (d.from != current)
                    continue;

                if (Mathf.Abs(player.position.x - d.position.x) < 1.2f &&
                    Mathf.Abs(player.position.y - d.position.y) < 1.3f)
                {
                    nearby = d;
                    break;
                }
            }

            if (nearby != null && up && doorCooldown <= 0)
            {
                if (nearby.locked && game != null && !game.KnightDead)
                    Say("ПЕЧАТЬ РЫЦАРЯ. ПОБЕДИ ВЕЛЬВЕТА.");
                else
                    Travel(nearby.to, nearby.targetX, nearby.targetY);
            }
        }

        if (room == 4 && player.position.y < 63)
            Travel(4, 0, 68);

        if (room == 5 && player.position.y < 95)
            Travel(5, 0, 100);
    }

    int CurrentRoom()
    {
        if (room >= 4) return room;
        return expansion != null ? expansion.Zone : 0;
    }

    void Travel(int target, float x, float y)
    {
        if (expansion != null)
        {
            if (target >= 4)
            {
                room = target;
                expansion.enabled = false;
            }
            else
            {
                room = -1;
                expansion.Zone = target;
                expansion.enabled = true;
            }
        }

        if (body != null)
            body.gameObject.SetActive(true);

        if (player != null)
            player.position = new Vector3(x, y + 0.12f, 0);

        if (game != null)
        {
            game.VelocityX = 0f;
            game.VelocityY = 0f;
            game.Grounded = false;
            game.MinWorldX = -8f;
            game.MaxWorldX = 44f;
            game.RefreshUnderwaterState(true);
        }

        if (cam != null)
            cam.transform.position = new Vector3(x, y + 3, -10);

        airJumpUsed = false;
        doorCooldown = 0.5f;
        nearby = null;
    }

    void Say(string text)
    {
        notice = text;
        noticeTime = 2.2f;
    }

    void Panel(float x, float y, float w, float h)
    {
        GUI.color = C("10121AF2");
        GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);

        GUI.color = C("B18D52");
        GUI.DrawTexture(new Rect(x, y, w, 2), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(x, y + h - 2, w, 2), Texture2D.whiteTexture);

        GUI.color = Color.white;
    }

    void DrawCampaignMap(GUIStyle text)
    {
        if (campaign == null)
            campaign = BogdanCampaign.Instance != null ? BogdanCampaign.Instance : FindFirstObjectByType<BogdanCampaign>();

        if (apocalypse == null)
            apocalypse = BogdanApocalypse.Instance != null ? BogdanApocalypse.Instance : FindFirstObjectByType<BogdanApocalypse>();

        int[] route = campaign != null ? campaign.Route : null;
        string[] locations = campaign != null ? campaign.Locations : null;

        if (route == null || locations == null || route.Length != locations.Length)
            return;

        int defeated = apocalypse != null ? apocalypse.Defeated : 0;

        bool knightDead = game != null && game.KnightDead;
        int currentRoom = CurrentRoom();

        float w = Mathf.Min(680, Screen.width - 30);
        float h = Mathf.Min(545, Screen.height - 24);
        float x = (Screen.width - w) / 2;
        float y = (Screen.height - h) / 2;

        Panel(x, y, w, h);

        text.alignment = TextAnchor.MiddleCenter;
        text.fontSize = 22;
        text.normal.textColor = C("EBC278");
        GUI.Label(new Rect(x, y + 10, w, 36), "КАРТА КАМПАНИИ (13 ЗОН)", text);

        float listTop = y + 52;
        float rowH = Mathf.Max(20f, (h - 98f) / route.Length);
        text.fontSize = rowH < 25f ? 12 : 14;

        for (int i = 0; i < route.Length; i++)
        {
            bool isCurrent = currentRoom == route[i];
            bool cleared = i == 0 ? knightDead : ((defeated & (1 << (i - 1))) != 0);

            text.normal.textColor = isCurrent
                ? C("70E6DA")
                : (cleared ? C("9AE094") : C("D8C9AD"));

            string mark = isCurrent ? "> " : (cleared ? "[+] " : "    ");
            string bossNote = i == 0
                ? "Сир Вельвет"
                : (i == route.Length - 1 ? "Финальный алтарь / Бог" : "Апостол " + i);

            GUI.Label(
                new Rect(x + 16, listTop + i * rowH, w - 32, rowH),
                mark + (i + 1) + ". " + locations[i] + "  —  " + bossNote,
                text);
        }

        text.fontSize = 13;
        text.normal.textColor = C("A8A19B");
        GUI.Label(new Rect(x, y + h - 38, w, 28),
            "Врата — E    Синяя комната — E    Алтарь — F    TAB — закрыть", text);
    }

    void OnGUI()
    {
        if (!ready)
            return;

        if (labelStyle == null)
            labelStyle = new GUIStyle(GUI.skin.label);

        int oldDepth = GUI.depth;
        GUI.depth = (showMap || showSkills) ? -220 : -90;

        GUIStyle text = labelStyle;
        text.alignment = TextAnchor.MiddleLeft;
        text.fontStyle = FontStyle.Normal;
        text.wordWrap = false;
        text.fontSize = 16;
        text.normal.textColor = C("E9D7B2");

        // Опыт
        int needed = Mathf.Max(1, XPNeeded());
        GUI.color = C("242638");
        GUI.DrawTexture(new Rect(22, 92, 165, 8), Texture2D.whiteTexture);

        GUI.color = C("69CAE5");
        GUI.DrawTexture(new Rect(22, 92, 165f * Mathf.Clamp01((float)xp / needed), 8), Texture2D.whiteTexture);
        GUI.color = Color.white;

        GUI.Label(new Rect(22, 102, 290, 25), "УР. " + level + "  ОПЫТ " + xp + "/" + needed, text);

        text.fontSize = 13;
        GUI.Label(new Rect(22, 127, 300, 25), "P — навыки (" + points + ")", text);
        GUI.Label(new Rect(22, 145, 300, 25), "TAB — карта", text);

        text.alignment = TextAnchor.MiddleCenter;
        text.fontSize = 19;

        if (nearby != null && !BogdanCampaign.Active && !BogdanStoryAndZones.IsInDialogue)
        {
            GUI.Label(new Rect(0, Screen.height - 105, Screen.width, 40), "[W] " + nearby.label, text);
        }

        if (noticeTime > 0)
        {
            text.normal.textColor = C("8DE1EB");
            GUI.Label(new Rect(0, Screen.height * 0.32f, Screen.width, 38), notice, text);
        }

        // Названия для 7–13 локаций теперь рисует только BogdanCampaign
        if ((room == 4 || room == 5) && !BogdanStoryAndZones.IsInCustomZone)
        {
            text.alignment = TextAnchor.MiddleRight;
            text.normal.textColor = C("E9D7B2");
            GUI.Label(
                new Rect(Screen.width - 320, 15, 300, 40),
                room == 4 ? "СТАРЫЕ ШАХТЫ" : "КОЛОКОЛЬНЯ",
                text);
        }

        if (showSkills)
        {
            float w = Mathf.Min(620, Screen.width - 30);
            float h = 330;
            float x = (Screen.width - w) / 2;
            float y = (Screen.height - h) / 2;

            Panel(x, y, w, h);

            text.alignment = TextAnchor.MiddleCenter;
            text.fontSize = 25;
            text.normal.textColor = C("EBC278");
            GUI.Label(new Rect(x, y + 15, w, 45), "НАВЫКИ БАТРАКА", text);

            text.fontSize = 18;
            text.normal.textColor = Color.white;
            GUI.Label(new Rect(x, y + 65, w, 35), "Свободные очки: " + points, text);
            GUI.Label(new Rect(x, y + 110, w, 35), "[1] Скорость — " + speedLevel + "/3    Цена: 1", text);
            GUI.Label(new Rect(x, y + 155, w, 35), "[2] Высота прыжка — " + jumpLevel + "/3    Цена: 1", text);
            GUI.Label(
                new Rect(x, y + 200, w, 35),
                doubleJump ? "[3] Двойной прыжок — ИЗУЧЕНО" : "[3] Двойной прыжок — Цена: 2",
                text);

            text.fontSize = 14;
            text.normal.textColor = C("A8A19B");
            GUI.Label(new Rect(x, y + 240, w, 28), "Двойной прыжок работает и на аренах боссов.", text);
            GUI.Label(new Rect(x, y + 275, w, 35), "P — закрыть", text);
        }

        if (showMap)
        {
            if (BogdanCampaign.Active)
            {
                DrawCampaignMap(text);
            }
            else
            {
                float w = Mathf.Min(720, Screen.width - 30);
                float h = 350;
                float x = (Screen.width - w) / 2;
                float y = (Screen.height - h) / 2;

                Panel(x, y, w, h);

                text.alignment = TextAnchor.MiddleCenter;
                text.fontSize = 24;
                text.normal.textColor = C("EBC278");
                GUI.Label(new Rect(x, y + 15, w, 45), "КАРТА МИРА", text);

                string[] names =
                {
                    "Сгоревший хутор", "Проклятый лес", "Цитадель",
                    "Казино", "Старые шахты", "Колокольня"
                };

                string[] routes =
                {
                    "Лес / Шахты", "Хутор / Шахты / Башня / Цитадель", "Лес / Казино",
                    "Цитадель / Хутор", "Хутор / Лес / Башня", "Лес / Шахты"
                };

                text.fontSize = 15;
                for (int i = 0; i < names.Length; i++)
                {
                    bool current = CurrentRoom() == i;
                    text.normal.textColor = current ? C("70E6DA") : C("D8C9AD");
                    GUI.Label(new Rect(x, y + 65 + i * 36, w, 32),
                        (current ? "> " : "") + names[i] + " — " + routes[i], text);
                }

                GUI.Label(new Rect(x, y + 295, w, 35), "Голубые двери — W. Золотые ворота — E.", text);
            }
        }

        GUI.depth = oldDepth;
    }
}