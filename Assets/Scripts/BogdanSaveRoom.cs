using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DefaultExecutionOrder(400)]
public class BogdanSaveRoom : MonoBehaviour
{
    public static BogdanSaveRoom Instance { get; private set; }

    OstrieGenerator game;
    BogdanExpansion expansion;
    BogdanAdventure adventure;

    Transform player;
    Transform body;
    Camera cam;
    Sprite pixel;

    List<Rect> platforms;

    const float roomY = 140f;
    const string saveKey = "OSTRIE_SAVE_V1";
    const string bossSaveKey = "OSTRIE_APOSTLES_V1";

    bool ready;
    bool inside;
    bool sitting;
    bool hasCheckpoint;

    public bool Ready => ready;
    public bool Inside => inside;
    public bool Sitting => sitting;
    public bool HasCheckpoint => hasCheckpoint;
    public int CheckpointRoom => checkpointRoom;
    public float CheckpointX => checkpointX;
    public float CheckpointY => checkpointY;
    public void PublicLoadGame() => LoadGame();
    public void PublicSaveGame() => SaveGame();
    public void PublicTravel(int room, float x, float y) => Travel(room, x, y);
    public void SyncLastState(Vector3 pos, int room)
    {
        lastPosition = pos;
        lastRoom = room;
    }

    SpriteRenderer monitorSR;

    void Awake()
    {
        Instance = this;
    }

    float timer;
    float cooldown;
    float restTimer;

    string message = "";

    int returnRoom;
    float returnX;
    float returnY;

    int checkpointRoom;
    float checkpointX;
    float checkpointY;

    int lastHP = 5;
    int lastRoom;
    Vector3 lastPosition;

    Transform monitor;
    Transform chair;

    GUIStyle labelStyle;

    BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    class Entrance
    {
        public int room;
        public float x;
        public float y;
    }

    List<Entrance> entrances = new List<Entrance>();

    [System.Serializable]
    class SaveData
    {
        public int room;
        public float x;
        public float y;

        public int coins;
        public int level;
        public int xp;
        public int points;
        public int speedLevel;
        public int jumpLevel;

        public bool doubleJump;
        public bool knightDead;

        public List<int> collected = new List<int>();
        public List<int> killed = new List<int>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (FindFirstObjectByType<BogdanSaveRoom>() != null)
            return;

        new GameObject("BLUE SAVE ROOM").AddComponent<BogdanSaveRoom>();
    }

    object Get(object obj, string name)
    {
        if (obj == null) return null;
        FieldInfo f = obj.GetType().GetField(name, flags);
        return f != null ? f.GetValue(obj) : null;
    }

    void Set(object obj, string name, object value)
    {
        if (obj == null) return;
        FieldInfo f = obj.GetType().GetField(name, flags);
        if (f != null)
            f.SetValue(obj, value);
    }

    IEnumerator Start()
    {
        while (true)
        {
            game = FindFirstObjectByType<OstrieGenerator>();
            expansion = FindFirstObjectByType<BogdanExpansion>();
            adventure = FindFirstObjectByType<BogdanAdventure>();

            GameObject p = GameObject.Find("Uncle Bogdan");

            if (game != null && expansion != null && adventure != null && p != null)
            {
                player = p.transform;
                break;
            }

            yield return null;
        }

        while (!(bool)Get(adventure, "ready") || !(bool)Get(expansion, "ready"))
            yield return null;

        body = player.Find("Bogdan sprite");
        cam = Camera.main;
        platforms = (List<Rect>)Get(game, "platforms");

        Texture2D tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.filterMode = FilterMode.Point;
        tex.Apply();

        pixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1);

        BuildRoom();

        AddEntrance(0, 2, 0);
        AddEntrance(1, 2, 16);
        AddEntrance(2, 2, 32);
        AddEntrance(3, 3, 48);
        AddEntrance(4, 3, 68);
        AddEntrance(5, 3, 100);

        ready = true;
        lastPosition = player.position;
        lastRoom = CurrentRoom();

        if (PlayerPrefs.HasKey(saveKey))
            Say("F9 — ПРОДОЛЖИТЬ СОХРАНЕНИЕ", 5f);

        Debug.Log("BLUE SAVE ROOM READY");
    }

    Color C(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out Color color);
        return color;
    }

    Transform Box(string name, float x, float y, float w, float h, string color, int order)
    {
        GameObject obj = new GameObject(name);
        obj.transform.position = new Vector3(x, y, 0);
        obj.transform.localScale = new Vector3(w, h, 1);

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = pixel;
        sr.color = C(color);
        sr.sortingOrder = order;

        return obj.transform;
    }

    Transform RoomBox(string name, float x, float y, float w, float h, string color, int order)
    {
        return Box(name, x, roomY + y, w, h, color, order);
    }

    void BuildRoom()
    {
        RoomBox("Blue wall", 0, 4, 150, 25, "244B86", -30);

        for (int i = 0; i < 20; i++)
        {
            Color col = Color.Lerp(C("18345F"), C("3C74B7"), i / 19f);
            Transform strip = RoomBox("Wallpaper", 0, i * 0.45f, 150, 0.46f, "FFFFFF", -29);
            strip.GetComponent<SpriteRenderer>().color = col;
        }

        for (int i = -35; i <= 35; i++)
            RoomBox("Wallpaper seam", i * 0.65f, 4.3f, 0.025f, 8.6f, "182F553F", -26);

        RoomBox("Ceiling", 0, 8.4f, 150, 0.4f, "A8BAD2", -10);
        RoomBox("Ceiling shadow", 0, 8.15f, 150, 0.12f, "617D9E", -9);

        RoomBox("Floor", 0, -3, 150, 6, "392B2B", 0);
        RoomBox("Floor surface", 0, -0.12f, 150, 0.24f, "967053", 2);
        RoomBox("Baseboard", 0, 0.17f, 150, 0.34f, "B2B4AD", -5);

        for (int i = -30; i < 30; i++)
            RoomBox("Wood plank", i * 1.4f, -0.6f, 1.36f, 0.65f, i % 2 == 0 ? "694735" : "79533C", 1);

        platforms.Add(new Rect(-60, roomY - 6, 120, 6));

        // Окно
        RoomBox("Window frame", -5, 4.8f, 4.4f, 4.6f, "C2D3E2", -20);
        RoomBox("Night sky", -5, 4.8f, 4.05f, 4.2f, "101C38", -19);

        for (int i = 0; i < 35; i++)
            RoomBox("Star", Random.Range(-6.9f, -3.1f), Random.Range(4.4f, 6.8f), 0.04f, 0.04f, "CDDBFF", -18);

        for (int i = 0; i < 7; i++)
        {
            float x = -6.75f + i * 0.58f;
            float h = Random.Range(0.8f, 2.2f);
            RoomBox("Apartment", x, 2.7f + h / 2, 0.54f, h, "27344D", -17);

            for (int j = 0; j < 4; j++)
            {
                if (j * 0.34f + 0.2f < h)
                    RoomBox("Apartment light", x, 2.9f + j * 0.34f, 0.16f, 0.14f, Random.value > 0.5f ? "F8C877" : "486081", -16);
            }
        }

        RoomBox("Window divider", -5, 4.8f, 0.14f, 4.4f, "D4E0E9", -15);
        RoomBox("Window divider", -5, 4.9f, 4.2f, 0.14f, "D4E0E9", -15);
        RoomBox("Windowsill", -5, 2.5f, 4.8f, 0.23f, "C6D7E1", -14);

        for (int i = 0; i < 12; i++)
            RoomBox("Radiator", -6.65f + i * 0.3f, 1.15f, 0.24f, 1.45f, "A5B8C5", -10);

        RoomBox("Carpet", 1, 0.035f, 7.3f, 0.07f, "742E3E", 3);
        RoomBox("Carpet pattern", 1, 0.075f, 6.7f, 0.04f, "D4A55A", 4);

        // Стол
        RoomBox("Desk left", 0.1f, 0.8f, 0.25f, 1.6f, "59402F", 5);
        RoomBox("Desk right", 4.3f, 0.8f, 0.25f, 1.6f, "59402F", 5);
        RoomBox("Desk", 2.2f, 1.65f, 4.9f, 0.22f, "986D47", 6);
        RoomBox("Desk edge", 2.2f, 1.75f, 4.9f, 0.07f, "C39D72", 7);

        // ПК
        RoomBox("PC case", 3.6f, 0.78f, 0.85f, 1.5f, "171D29", 7);
        RoomBox("PC front", 3.7f, 0.8f, 0.52f, 1.35f, "282F3B", 8);
        RoomBox("Power LED", 3.7f, 1.25f, 0.09f, 0.09f, "58D2FF", 9);

        for (int i = 0; i < 8; i++)
            RoomBox("Vent", 3.7f, 0.25f + i * 0.09f, 0.38f, 0.035f, "11141C", 9);

        for (int i = 0; i < 7; i++)
            RoomBox("Monitor glow", 2.15f, 3.2f, 2.7f + i * 0.48f, 1.8f + i * 0.39f, "73BAFF0B", -2);

        RoomBox("Stand", 2.15f, 2.02f, 0.24f, 0.55f, "1D202A", 7);
        RoomBox("Stand base", 2.15f, 1.83f, 1.18f, 0.1f, "121722", 8);
        RoomBox("Monitor frame", 2.15f, 3.05f, 2.9f, 1.85f, "11141D", 8);
        monitor = RoomBox("Monitor screen", 2.15f, 3.08f, 2.66f, 1.57f, "356DA4", 9);

        RoomBox("Taskbar", 2.15f, 2.37f, 2.66f, 0.15f, "1C3859", 10);
        for (int i = 0; i < 5; i++)
            RoomBox("Desktop icon", 1.05f, 3.65f - i * 0.25f, 0.14f, 0.14f, i % 2 == 0 ? "DAC85F" : "E1EAF4", 10);

        RoomBox("Game window", 2.4f, 3.12f, 1.62f, 1.05f, "16212C", 10);
        RoomBox("Game title", 2.4f, 3.58f, 1.62f, 0.13f, "ABBBCD", 11);
        RoomBox("Play button", 2.4f, 3.07f, 0.85f, 0.19f, "59884C", 11);

        RoomBox("Keyboard", 1.3f, 1.86f, 1.55f, 0.12f, "191D26", 11);
        for (int i = 0; i < 12; i++)
            RoomBox("Key", 0.62f + i * 0.12f, 1.94f, 0.09f, 0.05f, "596472", 12);

        RoomBox("Mouse", 2.55f, 1.88f, 0.28f, 0.17f, "16191F", 12);
        RoomBox("Water bottle", 4.12f, 2.13f, 0.3f, 0.7f, "8AC9E8", 11);
        RoomBox("Bottle cap", 4.12f, 2.53f, 0.18f, 0.13f, "254D99", 12);
        RoomBox("Bottle label", 4.12f, 2.14f, 0.31f, 0.23f, "DCECF6", 12);

        chair = RoomBox("Gaming chair", 0.15f, 1.35f, 0.38f, 1.85f, "171A22", 13);
        chair.rotation = Quaternion.Euler(0, 0, 8);
        RoomBox("Chair padding", 0.31f, 1.5f, 0.22f, 1.25f, "30343E", 14);
        RoomBox("Chair seat", 0.62f, 0.78f, 1.22f, 0.29f, "20242E", 14);
        RoomBox("Chair leg", 0.62f, 0.4f, 0.15f, 0.6f, "484C55", 14);
        RoomBox("Chair base", 0.62f, 0.16f, 1.1f, 0.11f, "171A22", 14);
        RoomBox("Wheel", 0.13f, 0.1f, 0.15f, 0.17f, "11131B", 15);
        RoomBox("Wheel", 1.11f, 0.1f, 0.15f, 0.17f, "11131B", 15);

        RoomBox("Wardrobe", 7.6f, 2.65f, 3.3f, 5.3f, "60432F", 5);
        RoomBox("Wardrobe door", 6.82f, 2.64f, 1.46f, 5.05f, "89603F", 6);
        RoomBox("Wardrobe door", 8.38f, 2.64f, 1.46f, 5.05f, "795236", 6);
        RoomBox("Handle", 7.38f, 2.4f, 0.08f, 0.53f, "C2B495", 7);
        RoomBox("Handle", 7.82f, 2.4f, 0.08f, 0.53f, "C2B495", 7);

        RoomBox("Exit door", -8, 1.75f, 1.9f, 3.5f, "47342D", 5);
        RoomBox("Exit door panel", -8, 1.75f, 1.65f, 3.3f, "805B41", 6);
        RoomBox("Door handle", -7.4f, 1.6f, 0.18f, 0.18f, "D2AF73", 7);

        RoomBox("Shelf", 2.2f, 5.45f, 4, 0.14f, "946842", 5);
        for (int i = 0; i < 8; i++)
            RoomBox("Book", 0.55f + i * 0.23f, 5.85f, 0.2f, 0.7f, i % 2 == 0 ? "833C39" : "B69358", 6);
    }

    void AddEntrance(int area, float x, float y)
    {
        entrances.Add(new Entrance { room = area, x = x, y = y });

        Box("Save door glow", x, y + 1.55f, 2.5f, 3.5f, "58AFFF25", 5);
        Box("Save door", x, y + 1.5f, 1.75f, 3, "173460", 6);
        Box("Save door panel", x, y + 1.5f, 1.5f, 2.8f, "285993", 7);
        Box("Save door left", x - 0.94f, y + 1.5f, 0.13f, 3.15f, "74B9FF", 8);
        Box("Save door right", x + 0.94f, y + 1.5f, 0.13f, 3.15f, "74B9FF", 8);
        Box("Save door top", x, y + 3.05f, 2, 0.15f, "9DD6FF", 8);
        Box("Save icon", x, y + 3.7f, 0.87f, 0.62f, "BADDFF", 9);
        Box("Save icon screen", x, y + 3.7f, 0.68f, 0.44f, "2765AC", 10);
        Box("Save icon stand", x, y + 3.32f, 0.16f, 0.2f, "BADDFF", 9);
        Box("Save handle", x + 0.55f, y + 1.4f, 0.13f, 0.13f, "FFDE87", 9);
    }

    int CurrentRoom()
    {
        int room = (int)Get(adventure, "room");
        return room >= 4 ? room : (int)Get(expansion, "zone");
    }

    Entrance NearbyEntrance()
    {
        int current = CurrentRoom();
        foreach (Entrance door in entrances)
        {
            if (door.room != current)
                continue;

            if (Mathf.Abs(player.position.x - door.x) < 1.15f &&
                Mathf.Abs(player.position.y - door.y) < 1.2f)
                return door;
        }
        return null;
    }

    void EnterRoom(Entrance door)
    {
        returnRoom = door.room;
        returnX = door.x;
        returnY = door.y;

        inside = true;
        sitting = false;

        if (expansion != null) expansion.enabled = false;
        if (adventure != null) adventure.enabled = false;
        if (body != null)
            body.gameObject.SetActive(true);

        if (game != null)
        {
            game.AttackTimer = 0f;
            game.AttackCooldown = 0f;
            game.MessageTimer = 0f;
        }

        MovePlayer(-6.7f, roomY);
        cooldown = 0.6f;

        Say("СИНЯЯ КОМНАТА", 3f);
    }

    void MovePlayer(float x, float y)
    {
        if (player != null)
            player.position = new Vector3(x, y + 0.08f, 0);

        if (game != null)
        {
            game.VelocityX = 0f;
            game.VelocityY = 0f;
            game.Grounded = false;
            game.JumpBuffer = 0f;
            game.RefreshUnderwaterState(true);
        }

        if (cam != null)
            cam.transform.position = new Vector3(x, y + 3, -10);
    }

    void Travel(int room, float x, float y)
    {
        if (adventure != null)
        {
            adventure.enabled = true;
            adventure.PublicTravel(room, x, y);
        }

        if (expansion != null)
            expansion.Invulnerable = 2f;

        if (body != null)
            body.gameObject.SetActive(true);

        if (player != null)
            lastPosition = player.position;
        lastRoom = room;
        cooldown = 0.7f;
    }

    void ExitRoom()
    {
        sitting = false;
        inside = false;
        Travel(returnRoom, returnX, returnY);
        lastHP = expansion != null ? expansion.HP : 5;
        Say("ВЫ ВЕРНУЛИСЬ В МИР", 1.5f);
    }

    void Rest()
    {
        sitting = true;
        restTimer = 1.8f;

        int maxHP = BogdanHollowCombat.Instance != null ? BogdanHollowCombat.Instance.GetMaxPlayerHP() : 5;
        if (expansion != null)
            expansion.HP = maxHP;

        checkpointRoom = returnRoom;
        checkpointX = returnX;
        checkpointY = returnY;
        hasCheckpoint = true;
        lastHP = maxHP;

        SaveGame();
        Say("ЗДОРОВЬЕ ВОССТАНОВЛЕНО\nИГРА СОХРАНЕНА", 3f);
    }

    void SaveGame()
    {
        if (expansion == null || adventure == null || game == null)
            return;

        SaveData data = new SaveData
        {
            room = checkpointRoom,
            x = checkpointX,
            y = checkpointY,
            coins = expansion.Coins,
            level = adventure.Level,
            xp = adventure.XP,
            points = adventure.Points,
            speedLevel = adventure.SpeedLevel,
            jumpLevel = adventure.JumpLevel,
            doubleJump = adventure.DoubleJump,
            knightDead = game.KnightDead
        };

        IList loot = adventure.LootList;
        if (loot != null)
        {
            for (int i = 0; i < loot.Count; i++)
            {
                if (Get(loot[i], "taken") is bool taken && taken)
                    data.collected.Add(i);
            }
        }

        IList enemies = expansion.EnemiesList;
        if (enemies != null)
        {
            for (int i = 0; i < enemies.Count; i++)
            {
                if (Get(enemies[i], "dead") is bool dead && dead)
                    data.killed.Add(i);
            }
        }

        PlayerPrefs.SetString(saveKey, JsonUtility.ToJson(data));

        BogdanApocalypse apoc = BogdanApocalypse.Instance != null
            ? BogdanApocalypse.Instance
            : FindFirstObjectByType<BogdanApocalypse>();
        if (apoc != null)
            PlayerPrefs.SetInt(bossSaveKey, apoc.Defeated);

        PlayerPrefs.Save();
        Debug.Log("GAME SAVED");
    }

    void LoadGame()
    {
        if (!PlayerPrefs.HasKey(saveKey))
        {
            Say("СОХРАНЕНИЙ НЕТ", 2f);
            return;
        }

        SaveData data = null;
        try
        {
            data = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(saveKey));
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("BogdanSaveRoom: damaged save data: " + ex.Message);
            Say("ПОВРЕЖДЁННОЕ СОХРАНЕНИЕ", 2.5f);
            return;
        }

        if (data == null || expansion == null || adventure == null || game == null)
            return;

        if (data.collected == null) data.collected = new List<int>();
        if (data.killed == null) data.killed = new List<int>();

        Time.timeScale = 1f;
        inside = false;
        sitting = false;

        // Сбрасываем транзиентные состояния других систем, чтобы не застрять в доп. локациях или атаках
        if (BogdanStoryAndZones.Instance != null)
            BogdanStoryAndZones.Instance.ExitCustomZoneSilent();
        if (BogdanAbyssBosses.Instance != null)
            BogdanAbyssBosses.Instance.CleanupActiveEncounter(true);
        if (BogdanGifts.Instance != null)
            BogdanGifts.Instance.ClearMissilesPublic();
        if (BogdanHollowCombat.Instance != null)
            BogdanHollowCombat.Instance.ResetTransientCombatState();
        game.MinWorldX = -8f;
        game.MaxWorldX = 44f;
        game.RefreshUnderwaterState(true);

        checkpointRoom = data.room;
        checkpointX = data.x;
        checkpointY = data.y;
        hasCheckpoint = true;

        int maxHP = BogdanHollowCombat.Instance != null ? BogdanHollowCombat.Instance.GetMaxPlayerHP() : 5;
        expansion.HP = maxHP;
        expansion.Coins = data.coins;
        expansion.ResetCasinoState();

        adventure.Level = Mathf.Max(1, data.level);
        adventure.XP = Mathf.Max(0, data.xp);
        adventure.Points = Mathf.Max(0, data.points);
        adventure.SpeedLevel = Mathf.Clamp(data.speedLevel, 0, 3);
        adventure.JumpLevel = Mathf.Clamp(data.jumpLevel, 0, 3);
        adventure.DoubleJump = data.doubleJump;
        adventure.AirJumpUsed = false;
        adventure.ShowMap = false;
        adventure.ShowSkills = false;

        game.Speed = 7f + adventure.SpeedLevel * 0.7f;
        game.JumpPower = 14f + adventure.JumpLevel * 0.65f;
        game.KnightDead = data.knightDead;
        game.KnightTimer = 0f;
        game.AttackTimer = 0f;
        game.MessageTimer = 0f;

        Transform knight = game.Knight;
        if (knight != null)
        {
            knight.position = new Vector3(35, 0, 0);
            knight.gameObject.SetActive(!data.knightDead);
        }

        IList loot = adventure.LootList;
        if (loot != null)
        {
            for (int i = 0; i < loot.Count; i++)
            {
                bool taken = data.collected.Contains(i);
                Set(loot[i], "taken", taken);
                Transform root = Get(loot[i], "root") as Transform;
                if (root != null)
                    root.gameObject.SetActive(!taken);
            }
        }

        // Собираем спец. врагов BogdanCampaign, чтобы не сбить им maxHP и hurt = 9999
        BogdanCampaign campaign = BogdanCampaign.Instance != null
            ? BogdanCampaign.Instance
            : FindFirstObjectByType<BogdanCampaign>();
        Dictionary<object, object> specialWrappers = new Dictionary<object, object>();

        if (campaign != null)
        {
            campaign.ClearShotsPublic();

            IList specials = Get(campaign, "newEnemies") as IList;
            if (specials != null)
            {
                foreach (object s in specials)
                {
                    object orig = Get(s, "original");
                    if (orig != null)
                        specialWrappers[orig] = s;
                }
            }
        }

        IList enemies = expansion.EnemiesList;
        if (enemies != null)
        {
            for (int i = 0; i < enemies.Count; i++)
            {
                object enemy = enemies[i];
                bool dead = data.killed.Contains(i);

                Set(enemy, "dead", dead);
                Set(enemy, "hit", false);
                Set(enemy, "cooldown", 0f);

                if (specialWrappers.TryGetValue(enemy, out object wrapper))
                {
                    int sMaxHP = Get(wrapper, "maxHP") is int mh ? mh : 5;
                    Set(enemy, "hurt", 9999f);
                    Set(enemy, "hp", sMaxHP);
                    Set(wrapper, "struck", false);
                    Set(wrapper, "cooldown", 1.2f);
                }
                else
                {
                    int type = Get(enemy, "type") is int et ? et : 0;
                    Set(enemy, "hurt", 0f);
                    Set(enemy, "hp", type == 0 ? 3 : type == 1 ? 1 : 2);
                }

                Transform root = Get(enemy, "root") as Transform;
                if (root != null)
                {
                    if (Get(enemy, "home") is Vector3 home)
                        root.position = home;
                    root.gameObject.SetActive(!dead);
                }
            }
        }

        BogdanApocalypse apoc = BogdanApocalypse.Instance != null
            ? BogdanApocalypse.Instance
            : FindFirstObjectByType<BogdanApocalypse>();
        if (apoc != null)
        {
            apoc.Defeated = PlayerPrefs.GetInt(bossSaveKey, 0);
            apoc.PublicUpdateSecondSpear();
        }

        Travel(checkpointRoom, checkpointX, checkpointY);
        lastHP = maxHP;

        Say("СОХРАНЕНИЕ ЗАГРУЖЕНО", 2.5f);
    }

    void DetectDeath()
    {
        if (expansion == null || player == null || BogdanStoryAndZones.IsInCustomZone)
            return;

        int hp = expansion.HP;
        int current = CurrentRoom();

        // Смерть в локациях 7–13 обрабатывает сам BogdanCampaign
        if (BogdanCampaign.Active && current >= 7)
        {
            lastHP = hp;
            lastPosition = player.position;
            lastRoom = current;
            return;
        }

        int maxHP = BogdanHollowCombat.Instance != null ? BogdanHollowCombat.Instance.GetMaxPlayerHP() : 5;
        bool atSpawn = Mathf.Abs(player.position.x) < 0.15f;
        bool enemyDeath = lastHP == 1 && hp >= maxHP && atSpawn && current == lastRoom;
        bool villageDeath = current == 0 && lastRoom == 0 && atSpawn &&
                            Mathf.Abs(lastPosition.x) > 5f && player.position.y < 0.3f;

        if (hasCheckpoint && cooldown <= 0 && (enemyDeath || villageDeath))
        {
            expansion.HP = maxHP;
            Travel(checkpointRoom, checkpointX, checkpointY);
            Say("ВОЗВРАЩЕНИЕ К СИНЕЙ КОМНАТЕ", 2f);
            lastHP = maxHP;
        }
        else
        {
            lastHP = hp;
        }

        lastPosition = player.position;
        lastRoom = CurrentRoom();
    }

    void Update()
    {
        if (!ready || player == null)
            return;

        timer -= Time.unscaledDeltaTime;
        cooldown -= Time.unscaledDeltaTime;

        bool interact = false;
        bool load = false;
        bool reset = false;

#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k != null)
        {
            interact = k.eKey.wasPressedThisFrame;
            load = k.f9Key.wasPressedThisFrame;
            reset = k.rKey.wasPressedThisFrame;
        }
#else
        interact = Input.GetKeyDown(KeyCode.E);
        load = Input.GetKeyDown(KeyCode.F9);
        reset = Input.GetKeyDown(KeyCode.R);
#endif

        if (load)
        {
            LoadGame();
            return;
        }

        if (reset)
        {
            if (inside)
            {
                sitting = false;
                if (BogdanCampaign.Active)
                {
                    MovePlayer(-6.7f, roomY);
                }
                else
                {
                    inside = false;
                    adventure.enabled = true;
                    expansion.enabled = true;
                    Set(expansion, "zone", 0);
                    Set(adventure, "room", -1);
                    MovePlayer(0, 0);
                }
            }

            cooldown = 1f;
            lastHP = 5;
            lastPosition = player.position;
            lastRoom = CurrentRoom();
            return;
        }

        if (!inside)
        {
            if (!BogdanStoryAndZones.IsInDialogue && !BogdanStoryAndZones.IsInCustomZone)
            {
                Entrance entrance = NearbyEntrance();
                if (entrance != null && interact && cooldown <= 0)
                {
                    EnterRoom(entrance);
                    return;
                }
            }

            DetectDeath();
            return;
        }

        float glow = 0.5f + Mathf.Sin(Time.time * 2.2f) * 0.5f;
        if (monitor != null)
        {
            if (monitorSR == null)
                monitorSR = monitor.GetComponent<SpriteRenderer>();
            if (monitorSR != null)
                monitorSR.color = Color.Lerp(C("315C98"), C("497DB4"), glow);
        }

        Vector3 pos = player.position;
        pos.x = Mathf.Clamp(pos.x, -8.4f, 8.5f);
        player.position = pos;

        if (game != null)
        {
            game.AttackTimer = 0f;
            game.AttackCooldown = 0.15f;
        }

        if (sitting)
        {
            restTimer -= Time.unscaledDeltaTime;
            player.position = new Vector3(0.65f, roomY + 0.55f, 0);
            if (game != null)
            {
                game.VelocityX = 0f;
                game.VelocityY = 0f;
                game.Facing = 1f;
            }

            if (restTimer <= 0)
            {
                sitting = false;
                MovePlayer(0.65f, roomY);
                cooldown = 0.35f;
            }
            return;
        }

        if (interact && cooldown <= 0)
        {
            if (Mathf.Abs(pos.x - 0.65f) < 1.7f)
                Rest();
            else if (Mathf.Abs(pos.x + 8f) < 1.6f)
                ExitRoom();
        }
    }

    void LateUpdate()
    {
        if (!ready || !inside || cam == null)
            return;

        float halfWidth = cam.orthographicSize * cam.aspect;
        float range = Mathf.Max(0, 10f - halfWidth);
        float targetX = Mathf.Clamp(player.position.x, -range, range);
        cam.transform.position = new Vector3(targetX, roomY + 3.1f, -10);
    }

    void Say(string text, float duration)
    {
        message = text;
        timer = duration;
    }

    void OnGUI()
    {
        if (!ready)
            return;

        if (labelStyle == null)
            labelStyle = new GUIStyle(GUI.skin.label);

        GUIStyle style = labelStyle;
        style.alignment = TextAnchor.MiddleCenter;
        style.fontStyle = FontStyle.Bold;
        style.wordWrap = true;
        style.fontSize = Mathf.Max(16, Screen.height / 32);
        style.normal.textColor = C("C0E6FF");

        string prompt = "";

        if (inside)
        {
            if (!sitting)
            {
                if (Mathf.Abs(player.position.x - 0.65f) < 1.7f)
                    prompt = "[E] СЕСТЬ ЗА КОМПЬЮТЕР";
                else if (Mathf.Abs(player.position.x + 8f) < 1.6f)
                    prompt = "[E] ВЕРНУТЬСЯ В МИР";
            }
            else
            {
                prompt = "ОТДЫХ...";
            }

            style.fontSize = 16;
            GUI.Label(new Rect(0, 10, Screen.width, 40), "БЕЗОПАСНАЯ ЗОНА", style);
        }
        else if (!BogdanStoryAndZones.IsInDialogue && !BogdanStoryAndZones.IsInCustomZone && NearbyEntrance() != null)
        {
            prompt = "[E] СИНЯЯ КОМНАТА";
        }

        if (prompt != "")
        {
            GUI.color = C("101D32DA");
            GUI.DrawTexture(new Rect(Screen.width / 2 - 195, Screen.height - 113, 390, 45), Texture2D.whiteTexture);
            GUI.color = Color.white;

            style.fontSize = 18;
            GUI.Label(new Rect(0, Screen.height - 113, Screen.width, 45), prompt, style);
        }

        if (timer > 0)
        {
            style.fontSize = Mathf.Max(18, Screen.height / 29);
            style.normal.textColor = C("A4DCFF");
            GUI.Label(new Rect(0, 65, Screen.width, 90), message, style);
        }
    }
}