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
    public int CustomZone => customZone;

    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    const float SwampY = 420f;
    const float JunkyardY = 460f;

    void Awake()
    {
        Instance = this;
    }

    public void ExitCustomZoneSilent()
    {
        customZone = -1;
        inDialogue = false;
        activeNPC = null;
        nearNPC = null;
        nearPortal = null;
        if (activeBgSR != null)
            activeBgSR.gameObject.SetActive(false);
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
    Sprite spOkun, spBlind, spHerald, spBgSwamp, spBgJunkyard;
    SpriteRenderer activeBgSR;

    int customZone = -1; // -1 нет, 20 Топи, 21 Свалка Правил
    int returnRoom;
    float returnX, returnY;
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
        texBogdan = LoadTex("bogdan_portrait");
        texOkun = LoadTex("port_okun");
        texBlind = LoadTex("port_blind");
        texHerald = LoadTex("port_herald");

        spOkun = LoadSp("npc_okun", 2.75f, 0.05f);
        spBlind = LoadSp("npc_blind", 2.75f, 0.05f);
        spHerald = LoadSp("npc_herald", 3.1f, 0.08f);

        spBgSwamp = LoadSp("bg_swamp", 12.5f, 0.5f);
        spBgJunkyard = LoadSp("bg_junkyard", 12.5f, 0.5f);

        GameObject bgObj = new GameObject("StoryZone BG");
        activeBgSR = bgObj.AddComponent<SpriteRenderer>();
        activeBgSR.sortingOrder = -80;
        bgObj.SetActive(false);
    }

    void AddPlatform(float x, float y, float w, Color col)
    {
        GameObject go = new GameObject("StoryPlatform");
        go.transform.position = new Vector3(x, y - 0.35f, 0);
        go.transform.localScale = new Vector3(w, 0.7f, 1);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = pixel;
        sr.color = col;
        sr.sortingOrder = 4;
        platforms.Add(new Rect(x - w * 0.5f, y - 0.7f, w, 0.7f));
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
    }

    void SpawnMarker(float x, float y, Color col, string name)
    {
        GameObject m = new GameObject(name);
        m.transform.position = new Vector3(x, y + 1.3f, 0);
        m.transform.localScale = new Vector3(1.1f, 2.6f, 1);
        SpriteRenderer sr = m.AddComponent<SpriteRenderer>();
        sr.sprite = pixel;
        sr.color = col;
        sr.sortingOrder = 6;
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

        // NPC 2: Кузнец Окунь — в Проклятых Топях (room 20, x=20)
        SpawnNPCSprite(spOkun, 20f, SwampY, "NPC Okun");
        npcs.Add(new StoryNPC
        {
            room = 20, x = 20f, y = SwampY, name = "КУЗНЕЦ ОКУНЬ",
            rewardCoins = 30, rewardXP = 40,
            lines = new[]
            {
                new DialogueLine { speaker = "КУЗНЕЦ ОКУНЬ", portraitKey = "okun", text = "Меня выгнали из столичной гильдии за отсутствие пафоса. Никаких рун, только сталь." },
                new DialogueLine { speaker = "БОГДАН", portraitKey = "bogdan", text = "Мне и не нужен пафос. Лишь бы древко не сломалось об очередного рыцаря." },
                new DialogueLine { speaker = "КУЗНЕЦ ОКУНЬ", portraitKey = "okun", text = "Запомни: у рыцаря две беды — вес и слепая зона. Держи немного золота и точи грань." }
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
        returnRoom = CurrentRoom();
        returnX = player.position.x;
        returnY = player.position.y;

        customZone = zone;
        if (expansion != null) expansion.enabled = false;
        // BogdanAdventure остаётся включённым, чтобы в Топях и на Свалке работал двойной прыжок, опыт, карта и навыки

        float y = zone == 20 ? SwampY : JunkyardY;
        player.position = new Vector3(3f, y + 0.1f, 0);
        if (game != null)
        {
            game.VelocityX = 0f;
            game.VelocityY = 0f;
            game.Grounded = false;
        }
        if (adventure != null)
            adventure.AirJumpUsed = false;
        if (cam != null)
            cam.transform.position = new Vector3(3f, y + 3f, -10f);
        portalCooldown = 0.6f;
    }

    void ExitCustomZone()
    {
        customZone = -1;
        if (activeBgSR != null)
            activeBgSR.gameObject.SetActive(false);
        if (adventure != null)
        {
            adventure.enabled = true;
            adventure.PublicTravel(returnRoom, returnX, returnY);
        }
        if (save != null && player != null)
            save.SyncLastState(player.position, returnRoom);
        portalCooldown = 0.6f;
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
            float baseY = customZone == 20 ? SwampY : JunkyardY;
            Vector3 p = player.position;
            if (p.y < baseY - 25f)
            {
                // Внешний телепорт (например загрузка сохранения) увёл игрока из доп. зоны
                ExitCustomZoneSilent();
                return;
            }
            p.x = Mathf.Clamp(p.x, -5f, 36f);
            if (p.y < baseY - 4f)
            {
                p.x = 3f;
                p.y = baseY + 0.2f;
                if (game != null) game.VelocityY = 0f;
            }
            player.position = p;
        }

        int room = CurrentRoom();
        nearNPC = null;
        foreach (StoryNPC npc in npcs)
        {
            if (npc.room == room && Mathf.Abs(player.position.x - npc.x) < 1.8f && Mathf.Abs(player.position.y - npc.y) < 1.8f)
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

        activeBgSR.sprite = customZone == 20 ? spBgSwamp : spBgJunkyard;
        if (activeBgSR.sprite != null)
        {
            float scale = (cam.orthographicSize * 2.3f) / Mathf.Max(0.1f, activeBgSR.sprite.bounds.size.y);
            activeBgSR.transform.localScale = new Vector3(scale, scale, 1f);
            activeBgSR.transform.position = new Vector3(cam.transform.position.x, cam.transform.position.y + 0.2f, 0f);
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
        if (!ready || (apocalypse != null && apocalypse.State != 2) || (save != null && save.Inside)) return;

        if (uiStyle == null)
        {
            uiStyle = new GUIStyle(GUI.skin.label);
            uiStyle.wordWrap = true;
        }

        int oldDepth = GUI.depth;
        GUI.depth = -250;

        // Название новой локации + ХП и золото (BogdanExpansion и BogdanCampaign в доп. зонах их не рисуют)
        if (customZone >= 20)
        {
            if (expansion != null && !expansion.enabled)
            {
                int hp = expansion.HP;
                int maxHP = BogdanHollowCombat.Instance != null ? BogdanHollowCombat.Instance.GetMaxPlayerHP() : 5;
                for (int i = 0; i < maxHP; i++)
                {
                    GUI.color = i < hp ? new Color(0.74f, 0.21f, 0.28f) : new Color(0.24f, 0.16f, 0.18f);
                    GUI.DrawTexture(new Rect(22 + i * 33, 22, 27, 24), Texture2D.whiteTexture);
                }
                GUI.color = Color.white;
                uiStyle.alignment = TextAnchor.MiddleLeft;
                uiStyle.fontStyle = FontStyle.Bold;
                uiStyle.fontSize = 16;
                uiStyle.normal.textColor = new Color(0.92f, 0.76f, 0.42f);
                GUI.Label(new Rect(22, 52, 240, 30), "ЗОЛОТО: " + expansion.Coins, uiStyle);
            }

            uiStyle.alignment = TextAnchor.MiddleRight;
            uiStyle.fontStyle = FontStyle.Bold;
            uiStyle.fontSize = 18;
            uiStyle.normal.textColor = new Color(0.92f, 0.85f, 0.7f);
            GUI.Label(new Rect(Screen.width - 330, 15, 310, 36), customZone == 20 ? "ПРОКЛЯТЫЕ ТОПИ" : "СВАЛКА ПРАВИЛ", uiStyle);
        }

        // Подсказка [E]
        if (!inDialogue && (nearNPC != null || nearPortal != null))
        {
            string txt = nearNPC != null ? "[E] ПОГОВОРИТЬ: " + nearNPC.name : "[E] " + nearPortal.label;
            GUI.color = new Color(0.06f, 0.08f, 0.13f, 0.88f);
            GUI.DrawTexture(new Rect(Screen.width * 0.5f - 200, Screen.height - 110, 400, 38), Texture2D.whiteTexture);
            GUI.color = Color.white;

            uiStyle.alignment = TextAnchor.MiddleCenter;
            uiStyle.fontSize = 16;
            uiStyle.normal.textColor = new Color(0.95f, 0.88f, 0.68f);
            GUI.Label(new Rect(Screen.width * 0.5f - 200, Screen.height - 110, 400, 38), txt, uiStyle);
        }

        // Диалоговое окно с портретом говорящего
        if (inDialogue && activeNPC != null && activeNPC.lines != null &&
            lineIndex >= 0 && lineIndex < activeNPC.lines.Length)
        {
            DialogueLine line = activeNPC.lines[lineIndex];
            float boxW = Mathf.Min(780f, Screen.width - 40f);
            float boxH = 156f;
            float x = (Screen.width - boxW) * 0.5f;
            float y = Screen.height - boxH - 22f;

            // Подложка и золотая рамка
            GUI.color = new Color(0.05f, 0.06f, 0.10f, 0.95f);
            GUI.DrawTexture(new Rect(x, y, boxW, boxH), Texture2D.whiteTexture);
            GUI.color = new Color(0.76f, 0.60f, 0.34f, 1f);
            GUI.DrawTexture(new Rect(x, y, boxW, 2), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x, y + boxH - 2, boxW, 2), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x, y, 2, boxH), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x + boxW - 2, y, 2, boxH), Texture2D.whiteTexture);

            // Окошко портрета слева
            float pSize = 124f;
            float px = x + 16f;
            float py = y + 16f;
            GUI.color = new Color(0.10f, 0.11f, 0.16f, 1f);
            GUI.DrawTexture(new Rect(px - 2, py - 2, pSize + 4, pSize + 4), Texture2D.whiteTexture);

            Texture2D port = PortraitFor(line.portraitKey);
            GUI.color = Color.white;
            if (port != null)
                GUI.DrawTexture(new Rect(px, py, pSize, pSize), port, ScaleMode.ScaleAndCrop);

            // Имя и текст
            float tx = px + pSize + 20f;
            float tw = boxW - pSize - 52f;

            uiStyle.alignment = TextAnchor.UpperLeft;
            uiStyle.fontStyle = FontStyle.Bold;
            uiStyle.fontSize = 17;
            uiStyle.normal.textColor = new Color(0.95f, 0.80f, 0.48f);
            GUI.Label(new Rect(tx, y + 14f, tw, 28f), line.speaker, uiStyle);

            uiStyle.fontStyle = FontStyle.Normal;
            uiStyle.fontSize = 16;
            uiStyle.normal.textColor = new Color(0.92f, 0.90f, 0.86f);
            string shown = line.text.Substring(0, Mathf.Clamp(visibleChars, 0, line.text.Length));
            GUI.Label(new Rect(tx, y + 46f, tw, 76f), shown, uiStyle);

            uiStyle.alignment = TextAnchor.LowerRight;
            uiStyle.fontSize = 13;
            uiStyle.normal.textColor = new Color(0.68f, 0.65f, 0.60f);
            GUI.Label(new Rect(tx, y + boxH - 30f, tw, 22f), "[SPACE / E] — далее", uiStyle);
        }

        GUI.depth = oldDepth;
    }
}