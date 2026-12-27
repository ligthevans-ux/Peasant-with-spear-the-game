using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DefaultExecutionOrder(800)]
public class BogdanApocalypse : MonoBehaviour
{
    public static BogdanApocalypse Instance { get; private set; }

    OstrieGenerator game;
    BogdanExpansion expansion;
    BogdanAdventure adventure;
    BogdanSaveRoom save;
    BogdanAtmosphere atmosphere;
    BogdanAnimations animations;
    BogdanHitEffects effects;

    Transform player;
    Transform body;
    Transform spear;
    Transform secondSpear;

    public int State => state;
    public int BossID => bossID;
    public int BossHP { get => hp; set => hp = value; }
    public int BossMaxHP { get => maxHP; set => maxHP = value; }
    public int PlayerHP { get => playerHP; set => playerHP = value; }
    public float Invulnerability { get => invulnerability; set => invulnerability = value; }
    public float HurtTimer => hurtTimer;
    public float FlashTimer { get => flashTimer; set => flashTimer = value; }
    public float WarningTimer => warningTimer;
    public bool SecondPhase { get => secondPhase; set => secondPhase = value; }
    public int Defeated { get => defeated; set => defeated = value; }
    public bool Ready => ready;
    public bool AirJumpUsed { get => airJumpUsed; set => airJumpUsed = value; }
    public Transform BossTransform => boss;
    public Transform SecondSpear => secondSpear;
    public BogdanBossScaling.BossScaleInfo ActiveBossScale => activeScale;
    public void PublicWinBoss() => WinBoss();
    public void PublicUpdateSecondSpear() => UpdateSecondSpear();
    public void PublicNotice(string text) => Notice(text);

    void Awake()
    {
        Instance = this;
    }

    Transform boss;
    Transform halo;
    Transform wingL;
    Transform wingR;
    Transform weapon;
    Transform arena;
    Transform sky;

    Camera cam;
    Sprite pixel;

    AudioSource music;
    AudioSource fx;

    AudioSource[] oldAudio;
    Behaviour[] systems;

    bool[] oldStates;
    bool[] audioPlaying;

    bool frozen;
    bool ready;
    bool fighting;
    bool secondPhase;
    bool hit;
    bool previousRest;
    bool previousF9;
    bool airJumpUsed;
    bool wonLastBoss;

    int state = 0;
    // 0 меню, 1 вступление, 2 игра, 3 босс, 4 победа, 5 концовка, 6 пауза, 7 поражение, 8 титры

    int resumeState;
    int page;
    int bossID;

    int defeated;
    int hp;
    int maxHP;
    int playerHP;
    BogdanBossScaling.BossScaleInfo activeScale;
    int lastVictoryGold = 25;
    int lastVictoryXP = 45;

    float attackTimer;
    float attackDelay;
    float previousAttack;
    float hurtTimer;
    float flashTimer;
    float phase;
    float invulnerability;
    float sceneTime;
    float dashTimer;
    float dashDirection;
    float warningTimer;

    float noteTimer;
    int noteIndex;

    float returnX;
    float returnY;

    bool musicOn = true;

    const float floor = 180f;
    const float center = 16f;
    const string BossSave = "OSTRIE_APOSTLES_V1";

    string notice = "";
    float noticeTimer;

    GUIStyle labelStyle;

    readonly string[] names =
    {
        "ПЁТР НЕСОКРУШИМЫЙ", "АНДРЕЙ ЗАБЛУДШИЙ", "ИАКОВ ЛЕСНОЙ",
        "ИОАНН БЕССМЕРТНЫЙ", "ФИЛИПП ЗОЛОТОЙ", "ВАРФОЛОМЕЙ КРОВАВЫЙ",
        "МАТФЕЙ СБОРЩИК", "ФОМА НЕВЕРУЮЩИЙ", "ИАКОВ ПОДЗЕМНЫЙ",
        "ФАДДЕЙ ПРОКЛЯТЫЙ", "СИМОН НЕБЕСНЫЙ", "ИУДА ПРЕДАТЕЛЬ",
        "БОГ-АРХИТЕКТОР"
    };

    readonly string[] titles =
    {
        "Хранитель нерушимых правил", "Апостол бесконечного преследования", "Владыка мёртвого леса",
        "Отрицающий собственную смерть", "Защитник золотой иерархии", "Палач небесного престола",
        "Покровитель налогообложения", "Отрицающий существование копья", "Повелитель глубин",
        "Хранитель забытых проклятий", "Голос небесного суда", "Продавший баланс за тридцать монет",
        "Создатель всего сущего"
    };

    readonly string[] deaths =
    {
        "Это невозможно... Моя защита была абсолютной...",
        "У тебя просто скорость подкручена...",
        "Откуда у палки такая дальность?!",
        "Я же буквально бессмертный...",
        "Моя броня стоила целое королевство...",
        "Нечестный хитбокс...",
        "С этих монет ещё придётся платить налог...",
        "Я всё ещё не верю.",
        "Ты должен был умереть от падения...",
        "Проклятие оказалось недостаточно сильным...",
        "Небеса... почему вы молчите?",
        "Я знал, что не стоило продавать баланс...",
        "У ТЕБЯ НЕ ДОЛЖНО БЫТЬ ДВУХ КОПИЙ..."
    };

    readonly string[] colors =
    {
        "C49758", "829EB8", "569767", "A7DFC1", "E5BC54", "BD3849",
        "F2A943", "9864C9", "81768D", "498C9B", "C8D8EF", "A32B42", "FFE39A"
    };

    readonly string[] intro =
    {
        "В начале Законодатели создали мир.",
        "Они разделили людей на сословия.\nОдним досталось золото. Другим — грязь.",
        "Крестьянину запрещалось побеждать рыцаря.\nТаков был закон.",
        "Однажды королевский отряд\nвытоптал последнее поле репы.",
        "Хозяин поля посмотрел на рыцаря.\nЗатем посмотрел на лежащее у сарая копьё.",
        "Он не был избранным.\nОн просто был недоволен балансом.",
        "КРЕСТЬЯНИН С КОПЬЁМ\nМОЖЕТ ПОБЕДИТЬ ЭЛИТНОГО РЫЦАРЯ."
    };

    readonly string[] ending =
    {
        "Небеса рухнули.",
        "Золотые законы рассыпались в грязь.\nВпервые ветер перестал дуть крестьянину в лицо.",
        "Из погребов начали выходить соседи.",
        "Староста спросил:\n\n«Какой великий герой смог победить Бога?»",
        "Богдан ничего не ответил.",
        "Он вытер оба копья о рукав\nи вернулся к своему огороду.",
        "КРЕСТЬЯНИН С КОПЬЁМ\nМОЖЕТ ПОБЕДИТЬ ЭЛИТНОГО РЫЦАРЯ.",
        "А КРЕСТЬЯНИН С ДВУМЯ КОПЬЯМИ\nМОЖЕТ ПОБЕДИТЬ БОГА.",
        "Месяц спустя.",
        "Репа выросла.\nОба копья стали колышками для забора.",
        "Вдали показался новый сборщик налогов.",
        "Богдан медленно выдернул копьё из земли."
    };

    class Projectile
    {
        public Transform root;
        public Vector3 velocity;
        public float life;
        public float radius;
        public bool homing;
        public float delay;
        public bool beam;
    }

    List<Projectile> bullets = new List<Projectile>();
    List<SpriteRenderer> bossParts = new List<SpriteRenderer>();
    List<Color> originalColors = new List<Color>();

    BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (FindFirstObjectByType<BogdanApocalypse>() != null)
            return;

        new GameObject("OSTRIE - APOCALYPSE").AddComponent<BogdanApocalypse>();
    }

    object Get(object obj, string field)
    {
        if (obj == null) return null;
        FieldInfo f = obj.GetType().GetField(field, flags);
        return f != null ? f.GetValue(obj) : null;
    }

    void Set(object obj, string field, object value)
    {
        if (obj == null) return;
        FieldInfo f = obj.GetType().GetField(field, flags);
        if (f != null) f.SetValue(obj, value);
    }

    IEnumerator Start()
    {
        while (true)
        {
            game = FindFirstObjectByType<OstrieGenerator>();
            expansion = FindFirstObjectByType<BogdanExpansion>();
            adventure = FindFirstObjectByType<BogdanAdventure>();
            save = FindFirstObjectByType<BogdanSaveRoom>();
            atmosphere = FindFirstObjectByType<BogdanAtmosphere>();
            animations = FindFirstObjectByType<BogdanAnimations>();
            effects = FindFirstObjectByType<BogdanHitEffects>();

            if (game != null && expansion != null && adventure != null &&
                save != null && atmosphere != null && animations != null && effects != null)
                break;

            yield return null;
        }

        while (!(bool)Get(save, "ready") || !(bool)Get(atmosphere, "ready"))
            yield return null;

        player = (Transform)Get(game, "player");
        body = (Transform)Get(game, "body");
        spear = (Transform)Get(game, "spear");
        cam = Camera.main;

        CreatePixel();

        music = gameObject.AddComponent<AudioSource>();
        fx = gameObject.AddComponent<AudioSource>();
        music.playOnAwake = false;
        fx.playOnAwake = false;
        music.spatialBlend = 0;
        fx.spatialBlend = 0;

        musicOn = PlayerPrefs.GetInt("BogdanMusic", 1) == 1;

        CreateSounds();
        BuildArena();

        systems = new Behaviour[]
        {
            game, expansion, adventure, save, atmosphere, animations, effects
        };

        oldAudio = atmosphere.GetComponents<AudioSource>();
        oldStates = new bool[systems.Length];
        audioPlaying = new bool[oldAudio.Length];

        ready = true;
        FreezeWorld();
        state = 0;

        Debug.Log("APOCALYPSE READY");
    }

    void CreatePixel()
    {
        Texture2D texture = new Texture2D(1, 1);
        texture.SetPixel(0, 0, Color.white);
        texture.filterMode = FilterMode.Point;
        texture.Apply();

        pixel = Sprite.Create(texture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1);
    }

    Color C(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out Color result);
        return result;
    }

    Transform Box(string name, float x, float y, float w, float h, string color, int order, Transform parent)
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

    Transform Group(string name, Transform parent = null)
    {
        Transform t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    // -------------------------------
    // МУЗЫКА
    // -------------------------------

    AudioClip instrument;
    AudioClip deep;
    AudioClip punch;
    AudioClip victory;

    void CreateSounds()
    {
        instrument = Tone(220, 1.25f, false);
        deep = Tone(110, 1.7f, false);
        punch = Tone(95, 0.22f, true);
        victory = Tone(440, 1.5f, false);
    }

    AudioClip Tone(float frequency, float length, bool impact)
    {
        int rate = 22050;
        int count = (int)(rate * length);
        float[] data = new float[count];
        System.Random rng = new System.Random(41);
        float phaseValue = 0;

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / rate;
            float progress = t / length;
            float frequencyNow = impact ? Mathf.Lerp(frequency, 35, progress) : frequency;
            phaseValue += frequencyNow * 6.283185f / rate;

            float v = Mathf.Sin(phaseValue) * 0.56f +
                      Mathf.Sin(phaseValue * 2.002f) * 0.17f +
                      Mathf.Sin(phaseValue * 3.01f) * 0.08f;

            if (impact)
                v += ((float)rng.NextDouble() * 2 - 1) * 0.33f * Mathf.Exp(-55 * t);

            float envelope = Mathf.Exp(-(impact ? 18f : 2.8f) * t);
            float attack = Mathf.Clamp01(t / 0.008f);
            float release = Mathf.Clamp01((length - t) / 0.08f);

            data[i] = v * envelope * attack * release;
        }

        AudioClip clip = AudioClip.Create("Apocalypse Instrument", count, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    readonly int[] melody = { 0, 7, 12, 3, 10, 7, 5, 3, 0, 7, 15, 12, 10, 5, 7, 3 };

    void UpdateMusic(float dt)
    {
        if (!musicOn || state == 2 || state == 6)
            return;

        noteTimer -= dt;
        if (noteTimer > 0)
            return;

        bool battle = state == 3;
        int root = battle ? 43 + bossID % 7 : 45;
        float speed = battle ? 0.24f - (bossID % 5) * 0.016f : 0.47f;
        if (battle && secondPhase) speed *= 0.78f;

        noteTimer = speed;

        int index = battle ? (noteIndex + bossID * 3) % melody.Length : noteIndex % melody.Length;
        int note = root + melody[index];
        if (battle && bossID % 2 == 1)
            note += noteIndex % 4 == 0 ? 5 : 0;

        music.pitch = Mathf.Pow(2, (note - 57) / 12f);
        music.PlayOneShot(instrument, battle ? 0.29f : 0.18f);

        if (noteIndex % 4 == 0)
        {
            fx.pitch = 1f;
            fx.PlayOneShot(deep, battle ? 0.27f : 0.13f);
            if (battle) fx.PlayOneShot(punch, 0.5f);
        }

        if (battle && secondPhase && noteIndex % 4 == 2)
            fx.PlayOneShot(punch, 0.32f);

        noteIndex++;
    }

    // -------------------------------
    // УПРАВЛЕНИЕ СОСТОЯНИЯМИ
    // -------------------------------

    void FreezeWorld()
    {
        if (frozen)
            return;

        frozen = true;

        if (systems != null)
        {
            for (int i = 0; i < systems.Length; i++)
            {
                if (systems[i] == null) continue;
                oldStates[i] = systems[i].enabled;
                systems[i].enabled = false;
            }
        }

        if (oldAudio != null)
        {
            for (int i = 0; i < oldAudio.Length; i++)
            {
                if (oldAudio[i] == null) continue;
                audioPlaying[i] = oldAudio[i].isPlaying;
                oldAudio[i].Pause();
            }
        }
    }

    void UnfreezeWorld()
    {
        if (!frozen)
            return;

        frozen = false;

        if (systems != null)
        {
            for (int i = 0; i < systems.Length; i++)
            {
                if (systems[i] != null)
                    systems[i].enabled = oldStates[i];
            }
        }

        if (oldAudio != null)
        {
            for (int i = 0; i < oldAudio.Length; i++)
            {
                if (oldAudio[i] != null && audioPlaying[i])
                    oldAudio[i].UnPause();
            }
        }

        if (music != null) music.Stop();
        if (fx != null) fx.Stop();
    }

    void NewGame()
    {
        defeated = 0;
        page = 0;
        sceneTime = 0;
        state = 1;
        noteIndex = 0;
        noteTimer = 0;
        wonLastBoss = false;
        if (BogdanShop.Instance != null)
            BogdanShop.Instance.ResetRunUpgrades(false);
        if (BogdanForge.Instance != null)
            BogdanForge.Instance.ResetForgeUpgrades(false);
        if (BogdanCutscenes.Instance != null)
        {
            BogdanCutscenes.Instance.ResetRunCutscenes();
            BogdanCutscenes.Instance.PlayIntroSlideshow(BeginPlaying);
        }
        UpdateSecondSpear();
    }

    void ContinueGame()
    {
        if (!PlayerPrefs.HasKey("OSTRIE_SAVE_V1"))
            return;

        UnfreezeWorld();
        if (save != null)
            save.PublicLoadGame();
        defeated = PlayerPrefs.GetInt(BossSave, 0);
        state = 2;
        UpdateSecondSpear();
    }

    void BeginPlaying()
    {
        UnfreezeWorld();
        state = 2;
        Set(game, "messageTimer", 0f);
        Notice("ПЕРВАЯ ЦЕЛЬ: ПОБЕДИТЕ СИРА ВЕЛЬВЕТА");
    }

    void PauseGame()
    {
        resumeState = state;
        if (state == 2)
        {
            FreezeWorld();
        }
        else if (state == 3)
        {
            game.enabled = false;
            animations.enabled = false;
        }

        music.Pause();
        fx.Pause();
        state = 6;
    }

    void ResumeGame()
    {
        state = resumeState;
        if (state == 2)
        {
            UnfreezeWorld();
        }
        else if (state == 3)
        {
            game.enabled = true;
            animations.enabled = true;
        }

        music.UnPause();
        fx.UnPause();
    }

    void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    int CurrentRoom()
    {
        if ((bool)Get(save, "inside"))
            return -1;

        int room = (int)Get(adventure, "room");
        return room >= 4 ? room : (int)Get(expansion, "zone");
    }

    int CountDefeated()
    {
        int count = 0;
        for (int i = 0; i < 12; i++)
        {
            if ((defeated & (1 << i)) != 0)
                count++;
        }
        return count;
    }

    void Notice(string text)
    {
        notice = text;
        noticeTimer = 3.2f;
    }

    // -------------------------------
    // АРЕНА И БОСС
    // -------------------------------

    void BuildArena()
    {
        arena = Group("Celestial Arena");
        arena.position = new Vector3(center, floor, 0);

        sky = Box("Sky", 0, 5, 100, 35, "231B30", -35, arena);
        Box("Floor", 0, -3, 60, 6, "211C28", 0, arena);
        Box("Floor edge", 0, -0.12f, 60, 0.24f, "AB8C59", 2, arena);

        for (int i = -8; i <= 8; i++)
        {
            float x = i * 3.1f;
            Box("Pillar", x, 5, 0.8f, 12, "393042", -22, arena);
            Box("Pillar light", x + 0.22f, 5, 0.12f, 12, "5D4A60", -21, arena);
            Box("Pillar base", x, 0.6f, 1.3f, 1.2f, "574757", -20, arena);
            Box("Golden chain", x + 1.1f, 6.5f, 0.055f, 12, "83683C", -18, arena);
        }

        for (int i = 0; i < 120; i++)
            Box("Celestial dust", Random.Range(-16f, 16f), Random.Range(0.5f, 12f), 0.055f, 0.055f, "D9B671", -10, arena);

        for (int i = -15; i < 15; i++)
            Box("Tile", i * 1.4f, -0.5f, 1.36f, 0.65f, "35303D", 1, arena);

        List<Rect> platforms = (List<Rect>)Get(game, "platforms");
        platforms.Add(new Rect(-14, floor - 6, 60, 6));

        arena.gameObject.SetActive(false);
    }

    void CreateBoss(int id)
    {
        if (boss != null)
            Destroy(boss.gameObject);

        boss = Group(names[id]);
        boss.position = new Vector3(center + 4, floor, 0);

        string color = colors[id];

        Box("Robe", 0, 1.55f, 1.55f, 2.7f, "251D2E", 9, boss);
        Box("Robe front", 0, 1.5f, 1.23f, 2.65f, color, 10, boss);
        Box("Robe shadow", -0.4f, 1.4f, 0.35f, 2.5f, "493A48", 11, boss);
        Box("Gold trim", 0, 1.4f, 0.12f, 2.6f, "E2C783", 12, boss);
        Box("Shoulders", 0, 2.55f, 2.2f, 0.52f, color, 12, boss);

        Box("Head", 0, 3.1f, 0.9f, 0.9f, "191622", 15, boss);
        Box("Mask", 0, 3.1f, 0.74f, 0.73f, "CFBDA0", 16, boss);
        Box("Left eye", -0.18f, 3.15f, 0.13f, 0.1f, "E84642", 17, boss);
        Box("Right eye", 0.18f, 3.15f, 0.13f, 0.1f, "E84642", 17, boss);
        Box("Mask slit", 0, 2.93f, 0.09f, 0.22f, "271D25", 17, boss);

        for (int i = -2; i <= 2; i++)
            Box("Crown", i * 0.18f, 3.62f, 0.13f, 0.3f + (2 - Mathf.Abs(i)) * 0.13f, "E4BD61", 18, boss);

        halo = Group("Halo", boss);
        halo.localPosition = new Vector3(0, 3.15f, 0);

        int pieces = 18 + id;
        for (int i = 0; i < pieces; i++)
        {
            float a = i * Mathf.PI * 2 / pieces;
            Transform part = Box("Halo piece", Mathf.Cos(a) * 1.35f, Mathf.Sin(a) * 1.35f, 0.08f, 0.32f, "EFCB76", 5, halo);
            part.localRotation = Quaternion.Euler(0, 0, a * Mathf.Rad2Deg);
        }

        wingL = Group("Left wing", boss);
        wingR = Group("Right wing", boss);
        wingL.localPosition = new Vector3(-0.6f, 2.3f, 0);
        wingR.localPosition = new Vector3(0.6f, 2.3f, 0);

        int feathers = 5 + id % 4;
        for (int i = 0; i < feathers; i++)
        {
            float length = 1.6f - i * 0.11f;
            Box("Feather", -0.65f - i * 0.22f, 0.65f - i * 0.19f, length, 0.24f, i % 2 == 0 ? color : "A8917A", 6, wingL);
            Box("Feather", 0.65f + i * 0.22f, 0.65f - i * 0.19f, length, 0.24f, i % 2 == 0 ? color : "A8917A", 6, wingR);
        }

        weapon = Group("Weapon", boss);
        weapon.localPosition = new Vector3(-1.15f, 1.9f, 0);
        Box("Staff", 0, 0, 0.12f, 3.5f, "927046", 18, weapon);
        Box("Blade", 0, 1.9f, 0.36f, 0.8f, color, 19, weapon);
        Box("Blade light", 0, 2.3f, 0.12f, 0.4f, "FBE6AC", 20, weapon);

        if (id == 12)
        {
            for (int i = 0; i < 3; i++)
            {
                Box("Divine arm", -1.4f, 1.4f + i * 0.65f, 1.6f, 0.32f, "E4C779", 13, boss);
                Box("Divine arm", 1.4f, 1.4f + i * 0.65f, 1.6f, 0.32f, "E4C779", 13, boss);
            }
            boss.localScale = new Vector3(1.3f, 1.3f, 1);
        }

        bossParts.Clear();
        originalColors.Clear();

        foreach (SpriteRenderer sr in boss.GetComponentsInChildren<SpriteRenderer>())
        {
            bossParts.Add(sr);
            originalColors.Add(sr.color);
        }
    }

    void StartBoss(int id)
    {
        if (id < 0 || id >= colors.Length || player == null || game == null)
            return;

        Time.timeScale = 1f;
        returnX = player.position.x;
        returnY = player.position.y;

        FreezeWorld();

        game.enabled = true;
        if (animations != null) animations.enabled = true;
        if (body != null) body.gameObject.SetActive(true);

        bossID = id;
        if (arena != null) arena.gameObject.SetActive(true);

        Color main = C(colors[id]);
        SpriteRenderer skySR = sky != null ? sky.GetComponent<SpriteRenderer>() : null;
        if (skySR != null)
            skySR.color = Color.Lerp(C("110F1C"), main, 0.18f);

        CreateBoss(id);

        player.position = new Vector3(center - 4, floor + 0.08f, 0);

        game.VelocityX = 0f;
        game.VelocityY = 0f;
        game.AttackTimer = 0f;
        game.AttackCooldown = 0f;
        game.JumpBuffer = 0f;
        game.Coyote = 0f;
        game.Grounded = false;
        game.MessageTimer = 0f;
        game.Facing = 1f;

        if (cam != null)
            cam.transform.position = new Vector3(center, floor + 3, -10);

        activeScale = BogdanBossScaling.GetBossScale();
        int baseHP = id == 12 ? 36 : 7 + id;
        maxHP = BogdanBossScaling.ScaleHP(baseHP, activeScale);
        hp = maxHP;
        playerHP = BogdanHollowCombat.Instance != null ? BogdanHollowCombat.Instance.GetMaxPlayerHP() : 5;

        attackTimer = 2.2f * activeScale.cooldownMult;
        attackDelay = 0;
        warningTimer = 0;
        phase = 0;
        dashTimer = 0;
        invulnerability = 1.4f;
        flashTimer = 0;
        hurtTimer = 0;

        secondPhase = false;
        fighting = true;
        hit = false;
        airJumpUsed = false;

        previousAttack = 0;
        sceneTime = 0;
        noteTimer = 0;
        noteIndex = 0;

        state = 3;

        if (id == 12 && BogdanCutscenes.Instance != null && boss != null)
            BogdanCutscenes.Instance.TryPlayGodCutscene(boss, activeScale.tier, null);
    }

    // -------------------------------
    // СНАРЯДЫ И АТАКИ
    // -------------------------------

    void Shoot(Vector3 position, Vector3 velocity, float size, string color, float life = 5, bool homing = false)
    {
        Projectile p = new Projectile
        {
            root = Box("Divine projectile", position.x, position.y, size, size, color, 65, null),
            velocity = velocity,
            radius = size * 0.5f,
            life = life,
            homing = homing
        };
        bullets.Add(p);
    }

    void Beam(float x)
    {
        Projectile p = new Projectile
        {
            root = Box("Judgement", x, floor + 4, 0.14f, 8, "FFE6A277", 62, null),
            velocity = Vector3.zero,
            life = 1.25f,
            delay = 0.78f,
            beam = true,
            radius = 0.47f
        };
        bullets.Add(p);
    }

    void Attack()
    {
        if (boss == null)
            return;

        int pattern = (bossID == 11 || bossID == 12) ? Random.Range(0, 11) : bossID;

        Vector3 origin = boss.position + Vector3.up * 2;
        Vector3 target = player.position + Vector3.up;
        Vector3 aim = (target - origin).normalized;

        float dir = Mathf.Sign(player.position.x - boss.position.x);
        if (dir == 0) dir = 1;

        float power = secondPhase ? 1.3f : 1f;
        string col = colors[bossID];

        fx.PlayOneShot(punch, 0.65f);

        switch (pattern)
        {
            case 0:
                Shoot(new Vector3(boss.position.x, floor + 0.38f, 0), Vector3.right * dir * 6.2f * power, 0.7f, col);
                if (secondPhase)
                    Shoot(new Vector3(boss.position.x, floor + 0.38f, 0), Vector3.left * dir * 6.2f, 0.7f, col);
                break;

            case 1:
                dashDirection = dir;
                dashTimer = 0.52f;
                break;

            case 2:
                for (int i = -2; i <= 2; i++)
                    Shoot(origin, Quaternion.Euler(0, 0, i * 14f) * aim * 4.5f * power, 0.28f, col);
                break;

            case 3:
                Shoot(origin, aim * 5.1f, 0.4f, col);
                if (hp < maxHP && Random.value < 0.35f)
                    hp = Mathf.Min(maxHP, hp + 1);
                break;

            case 4:
                for (int i = 0; i < 10; i++)
                {
                    float a = i * Mathf.PI * 2 / 10;
                    Shoot(origin, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * 4 * power, 0.36f, col);
                }
                break;

            case 5:
                for (int i = 0; i < 3; i++)
                    Shoot(new Vector3(boss.position.x - dir * i * 1.5f, floor + 0.35f, 0), Vector3.right * dir * 5.5f, 0.55f, col);
                break;

            case 6:
                for (int i = 0; i < 6; i++)
                    Shoot(new Vector3(center + Random.Range(-7f, 7f), floor + Random.Range(6f, 9f), 0), Vector3.down * 4.8f, 0.4f, "FFD573");
                break;

            case 7:
                boss.position = new Vector3(Mathf.Clamp(player.position.x - dir * 4, center - 6.5f, center + 6.5f), floor, 0);
                Shoot(boss.position + Vector3.up * 1.5f, (target - (boss.position + Vector3.up * 1.5f)).normalized * 4, 0.38f, col);
                break;

            case 8:
                for (int i = 0; i < 5; i++)
                    Shoot(new Vector3(player.position.x + Random.Range(-3.5f, 3.5f), floor + 7 + i * 0.5f, 0), Vector3.down * 5.4f, 0.55f, col);
                break;

            case 9:
                Shoot(origin, aim * 2.7f, 0.42f, col, 3.5f, true);
                break;

            case 10:
                Beam(player.position.x);
                if (secondPhase)
                {
                    Beam(player.position.x - 2.8f);
                    Beam(player.position.x + 2.8f);
                }
                break;
        }

        if (bossID == 12 && secondPhase)
            Beam(center + Random.Range(-6f, 6f));
    }

    void UpdateProjectiles(float dt)
    {
        Vector3 target = player.position + Vector3.up;

        for (int i = bullets.Count - 1; i >= 0; i--)
        {
            Projectile p = bullets[i];
            if (p == null || p.root == null)
            {
                bullets.RemoveAt(i);
                continue;
            }
            p.life -= dt;

            if (p.beam)
            {
                p.delay -= dt;
                if (p.delay <= 0)
                {
                    p.root.localScale = new Vector3(0.85f, 8, 1);
                    p.root.GetComponent<SpriteRenderer>().color = C("FFE7A2");

                    if (Mathf.Abs(target.x - p.root.position.x) < 0.75f)
                        DamagePlayer(BogdanBossScaling.AttackTier.Beam);
                }
            }
            else
            {
                if (p.homing)
                {
                    Vector3 direction = (target - p.root.position).normalized;
                    p.velocity = Vector3.Lerp(p.velocity, direction * 3.3f, dt * 2);
                }

                p.root.position += p.velocity * dt;
                p.root.Rotate(0, 0, 240 * dt);

                float dx = Mathf.Abs(target.x - p.root.position.x);
                float dy = Mathf.Abs(target.y - p.root.position.y);

                if (dx < p.radius + 0.32f && dy < p.radius + 0.78f)
                {
                    DamagePlayer(p.homing ? BogdanBossScaling.AttackTier.Heavy : BogdanBossScaling.AttackTier.Direct);
                    p.life = 0;
                }
            }

            if (p.life <= 0 || p.root.position.y < floor - 1 || Mathf.Abs(p.root.position.x - center) > 15)
            {
                Destroy(p.root.gameObject);
                bullets.RemoveAt(i);
            }

            if (state != 3)
                return;
        }
    }

    void DamagePlayer(BogdanBossScaling.AttackTier tier = BogdanBossScaling.AttackTier.Direct)
    {
        if (invulnerability > 0 || state != 3)
            return;

        if (BogdanShop.Instance != null && player != null && BogdanShop.Instance.TryAbsorbHit(player.position))
        {
            invulnerability = 0.7f;
            return;
        }

        int dmg = BogdanBossScaling.GetAttackDamage(tier, activeScale);
        playerHP -= dmg;
        invulnerability = tier == BogdanBossScaling.AttackTier.Beam ? 1.25f : 1.05f;
        hurtTimer = tier == BogdanBossScaling.AttackTier.Beam ? 0.38f : 0.24f;

        if (fx != null && punch != null)
            fx.PlayOneShot(punch, tier == BogdanBossScaling.AttackTier.Beam ? 1.0f : 0.9f);

        if (BogdanHollowCombat.Instance != null)
            BogdanHollowCombat.Instance.PublicStartShake(tier == BogdanBossScaling.AttackTier.Beam ? 0.24f : 0.13f, 0.18f);

        if (playerHP <= 0)
        {
            fighting = false;
            game.enabled = false;
            animations.enabled = false;
            state = 7;
            music.Stop();
        }
    }

    void SpawnAirJumpPuff(Vector3 pos)
    {
        for (int i = -1; i <= 1; i++)
        {
            Transform puff = Box("Air jump puff", pos.x + i * 0.22f, pos.y + 0.08f, 0.22f, 0.08f, "E8E0C8", 75, null);
            StartCoroutine(FadePuff(puff, new Vector3(i * 1.4f, -0.35f, 0)));
        }
    }

    IEnumerator FadePuff(Transform t, Vector3 vel)
    {
        SpriteRenderer sr = t != null ? t.GetComponent<SpriteRenderer>() : null;
        float life = 0.22f;
        float elapsed = 0;

        while (elapsed < life && t != null)
        {
            elapsed += Time.deltaTime;
            t.position += vel * Time.deltaTime;
            float a = Mathf.Clamp01(1f - elapsed / life);
            t.localScale = new Vector3(0.24f * (1f + elapsed * 2f), 0.08f * a, 1);
            if (sr != null)
                sr.color = new Color(0.92f, 0.88f, 0.78f, a * 0.75f);
            yield return null;
        }

        if (t != null)
            Destroy(t.gameObject);
    }

    void UpdateBoss(float dt, bool jumpPressed)
    {
        if (boss == null || player == null || game == null || body == null)
            return;

        phase += dt;
        sceneTime += dt;

        invulnerability -= dt;
        flashTimer -= dt;
        hurtTimer -= dt;
        attackTimer -= dt;

        // Двойной прыжок на арене боссов (BogdanAdventure здесь отключён)
        bool grounded = game.Grounded;
        bool underwater = game.IsUnderwater;
        if (grounded || underwater)
        {
            airJumpUsed = false;
        }
        else if (dt > 0 && jumpPressed && !airJumpUsed && !game.JustJumpedFromGround &&
                 adventure != null && adventure.DoubleJump)
        {
            float vy = game.VelocityY;
            if (vy < 11.5f)
            {
                game.VelocityY = 13.5f;
                airJumpUsed = true;
                fx.PlayOneShot(punch, 0.14f);
                SpawnAirJumpPuff(player.position);
            }
        }

        float facing = Mathf.Sign(body.localScale.x);

        Vector3 p = player.position;
        p.x = Mathf.Clamp(p.x, center - 8f, center + 8f);
        if (p.y < floor - 2) p.y = floor + 0.1f;
        player.position = p;

        Vector3 b = boss.position;
        float dx = player.position.x - b.x;

        float flap = Mathf.Sin(phase * (secondPhase ? 6 : 3)) * 16;
        if (wingL != null) wingL.localRotation = Quaternion.Euler(0, 0, flap);
        if (wingR != null) wingR.localRotation = Quaternion.Euler(0, 0, -flap);
        if (halo != null) halo.Rotate(0, 0, dt * (secondPhase ? 85 : 27));

        float weaponAngle = warningTimer > 0 ? 65 : Mathf.Sin(phase * 2.7f) * 18;
        if (weapon != null) weapon.localRotation = Quaternion.Euler(0, 0, weaponAngle);

        float bossScale = bossID == 12 ? 1.3f : 1f;
        float pBottom = player.position.y;
        float pTop = player.position.y + 1.85f;
        bool isFloating = bossID == 2 || bossID == 9 || bossID == 10;

        if (dashTimer > 0)
        {
            dashTimer -= dt;
            b.x += dashDirection * 13f * dt;
        }
        else
        {
            float moveSpeed = secondPhase ? 2.7f : 1.55f;
            if (Mathf.Abs(dx) > 2.3f && warningTimer <= 0)
                b.x += Mathf.Sign(dx) * moveSpeed * dt;
        }

        b.x = Mathf.Clamp(b.x, center - 6.8f, center + 6.8f);
        b.y = floor + 0.1f + Mathf.Sin(phase * 2) * 0.09f;

        if (isFloating)
            b.y += 0.16f + Mathf.Sin(phase * 1.5f) * 0.1f;

        boss.position = b;

        // Честный хитбокс: на нижних платформах (>= 1.4) босс не задевает игрока снизу
        float contactTop = Mathf.Min(b.y + 1.2f, floor + 1.35f);

        if (dashTimer > 0)
        {
            if (Mathf.Abs(dx) < 0.95f * bossScale && pBottom < contactTop && pTop > b.y + 0.1f)
                DamagePlayer(BogdanBossScaling.AttackTier.Heavy);
        }
        else if (Mathf.Abs(dx) < 0.72f * bossScale && pBottom < contactTop && pTop > b.y + 0.1f)
        {
            DamagePlayer(BogdanBossScaling.AttackTier.Light);
        }

        if (state != 3)
            return;

        if (attackTimer <= 0 && warningTimer <= 0)
        {
            float baseWarn = secondPhase ? 0.45f : 0.58f;
            warningTimer = BogdanBossScaling.ScaleTelegraph(baseWarn, activeScale);
            attackDelay = warningTimer;
            attackTimer = (secondPhase ? 1.45f : 2.15f) * activeScale.cooldownMult;
        }

        if (warningTimer > 0)
        {
            warningTimer -= dt;
            if (warningTimer <= 0)
                Attack();
        }

        float attack = game.AttackTimer;
        if (attack > previousAttack + 0.05f)
        {
            hit = false;
            fx.PlayOneShot(punch, 0.12f);
        }
        previousAttack = attack;

        float distance = boss.position.x - player.position.x;
        float height = player.position.y - boss.position.y;
        float reachMult = BogdanShop.Instance != null ? BogdanShop.Instance.SpearReachMult : 1f;

        if (attack > 0 && spear != null && spear.localPosition.x > 0.5f && !hit &&
            distance * facing > -0.2f && Mathf.Abs(distance) < 3.8f * reachMult &&
            height > -1.5f && height < 3.2f)
        {
            hit = true;
            int baseDmg = CountDefeated() >= 12 ? 2 : 1;
            int rawDmg = BogdanShop.Instance != null ? BogdanShop.Instance.ComputeSpearDamage(baseDmg) : baseDmg;
            int damage = BogdanBossScaling.ClampPlayerHitOnBoss(rawDmg, maxHP);
            hp -= damage;
            flashTimer = 0.105f;
            fx.PlayOneShot(punch, 0.9f);

            if (BogdanShop.Instance != null)
                BogdanShop.Instance.OnSpearHitEnemyOrBoss();

            if (hp <= maxHP / 2 && !secondPhase)
            {
                secondPhase = true;
                Notice("ВТОРАЯ ФАЗА");
                fx.PlayOneShot(victory, 0.45f);
            }

            if (hp <= 0)
            {
                WinBoss();
                return;
            }
        }

        for (int i = 0; i < bossParts.Count; i++)
        {
            if (bossParts[i] == null)
                continue;

            if (flashTimer > 0)
                bossParts[i].color = Color.white;
            else if (warningTimer > 0)
                bossParts[i].color = Color.Lerp(originalColors[i], Color.red, 0.55f);
            else
                bossParts[i].color = originalColors[i];
        }

        UpdateProjectiles(dt);
    }

    void ClearProjectiles()
    {
        foreach (Projectile p in bullets)
        {
            if (p.root != null)
                Destroy(p.root.gameObject);
        }
        bullets.Clear();
    }

    void WinBoss()
    {
        defeated |= 1 << bossID;
        fighting = false;
        wonLastBoss = true;
        ClearProjectiles();

        if (game != null) game.enabled = false;
        if (animations != null) animations.enabled = false;
        state = 4;
        sceneTime = 0;

        if (music != null) music.Stop();
        if (fx != null) fx.PlayOneShot(victory, 0.85f);

        int scaledGold = BogdanBossScaling.ScaleReward(25, activeScale);
        lastVictoryGold = BogdanShop.Instance != null ? BogdanShop.Instance.ScaleGold(scaledGold) : scaledGold;
        lastVictoryXP = BogdanBossScaling.ScaleReward(45, activeScale);

        if (expansion != null)
            expansion.Coins += lastVictoryGold;

        if (adventure != null)
            adventure.PublicAddXP(lastVictoryXP);

        UpdateSecondSpear();
    }

    void UpdateSecondSpear()
    {
        if (CountDefeated() >= 12)
        {
            if (secondSpear == null && spear != null && body != null)
            {
                secondSpear = Instantiate(spear, body);
                secondSpear.name = "SECOND SPEAR";
            }
            if (secondSpear != null)
                secondSpear.gameObject.SetActive(true);
        }
        else if (secondSpear != null)
        {
            secondSpear.gameObject.SetActive(false);
        }
    }

    void LeaveArena()
    {
        Time.timeScale = 1f;
        ClearProjectiles();

        // Очищаем платформы арены и снаряды даров даже при выходе из паузы (state 6 -> 2)
        if (BogdanCampaign.Instance != null)
            BogdanCampaign.Instance.OnLeaveBossArena();
        if (BogdanGifts.Instance != null)
            BogdanGifts.Instance.ClearMissilesPublic();
        if (BogdanHollowCombat.Instance != null)
            BogdanHollowCombat.Instance.ResetTransientCombatState();
        if (BogdanAbyssBosses.Instance != null)
            BogdanAbyssBosses.Instance.CleanupActiveEncounter(true);
        if (BogdanCutscenes.Instance != null)
            BogdanCutscenes.Instance.AbortCutsceneSilent();

        if (boss != null)
            Destroy(boss.gameObject);

        if (arena != null) arena.gameObject.SetActive(false);
        fighting = false;
        airJumpUsed = false;

        if (player != null)
            player.position = new Vector3(returnX, returnY + 0.12f, 0);

        if (game != null)
        {
            game.VelocityX = 0f;
            game.VelocityY = 0f;
            game.AttackTimer = 0f;
            game.JumpBuffer = 0f;
            game.Coyote = 0f;
            game.Grounded = false;
            game.MessageTimer = 0f;
            game.MinWorldX = -8f;
            game.MaxWorldX = 44f;
            game.RefreshUnderwaterState(true);

            Transform knight = game.Knight;
            if (knight != null)
                knight.gameObject.SetActive(!game.KnightDead);
        }

        if (expansion != null)
            expansion.Invulnerable = 2f;

        if (save != null && player != null)
            save.SyncLastState(player.position, adventure != null ? adventure.CurrentRoomPublic() : 0);

        if (cam != null)
            cam.transform.position = new Vector3(returnX, returnY + 3, -10);
        if (body != null)
            body.gameObject.SetActive(true);

        UnfreezeWorld();
        state = 2;

        // После победы над любым Апостолом / Богом открываем портал в «Лавку между мирами» рядом с игроком
        if (wonLastBoss)
        {
            wonLastBoss = false;
            int curRoom = adventure != null ? adventure.CurrentRoomPublic() : (expansion != null ? expansion.Zone : 0);
            float portalX = Mathf.Clamp(returnX + 2.4f, 1.5f, 38f);
            if (BogdanShop.Instance != null)
                BogdanShop.Instance.OnBossDefeated(curRoom, portalX, returnY, bossID >= 0 && bossID < names.Length ? names[bossID] : "");
        }
    }

    void RetryBoss()
    {
        int id = bossID;
        float savedReturnX = returnX;
        float savedReturnY = returnY;
        LeaveArena();
        StartBoss(id);
        returnX = savedReturnX;
        returnY = savedReturnY;
    }

    // -------------------------------
    // ВВОД
    // -------------------------------

    void Update()
    {
        if (!ready)
            return;

        float dt = Time.deltaTime;
        noticeTimer -= Time.unscaledDeltaTime;

        bool interact = false;
        bool escape = false;
        bool jumpPressed = false;
        bool next = false;
        bool reset = false;
        bool load = false;
        bool toggleMusic = false;

#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k != null)
        {
            interact = k.fKey.wasPressedThisFrame;
            escape = k.escapeKey.wasPressedThisFrame;
            jumpPressed = k.spaceKey.wasPressedThisFrame;
            next = jumpPressed || k.enterKey.wasPressedThisFrame;
            reset = k.rKey.wasPressedThisFrame;
            load = k.f9Key.wasPressedThisFrame;
            toggleMusic = k.mKey.wasPressedThisFrame;
        }
#else
        interact = Input.GetKeyDown(KeyCode.F);
        escape = Input.GetKeyDown(KeyCode.Escape);
        jumpPressed = Input.GetKeyDown(KeyCode.Space);
        next = jumpPressed || Input.GetKeyDown(KeyCode.Return);
        reset = Input.GetKeyDown(KeyCode.R);
        load = Input.GetKeyDown(KeyCode.F9);
        toggleMusic = Input.GetKeyDown(KeyCode.M);
#endif

        if (toggleMusic)
        {
            if (state == 2)
            {
                musicOn = PlayerPrefs.GetInt("BogdanMusic", 1) == 1;
            }
            else
            {
                musicOn = !musicOn;
                PlayerPrefs.SetInt("BogdanMusic", musicOn ? 1 : 0);
                PlayerPrefs.Save();
                Set(atmosphere, "musicEnabled", musicOn);

                if (!musicOn)
                {
                    AudioSource amb = (AudioSource)Get(atmosphere, "ambience");
                    foreach (AudioSource source in oldAudio)
                    {
                        if (source != null && source != amb)
                            source.Stop();
                    }
                }
            }

            if (!musicOn)
                music.Stop();
        }

        UpdateMusic(Time.unscaledDeltaTime);

        if (state == 0)
            return;

        if (state == 1 || state == 5)
        {
            // Вступительную катсцену (state == 1) ведёт BogdanCutscenes (4 слайда с Ken Burns)
            if (state == 1 && BogdanCutscenes.IsSlideshow)
                return;

            sceneTime += Time.unscaledDeltaTime;
            if (next || sceneTime > 5.2f)
            {
                page++;
                sceneTime = 0;

                if (state == 1 && page >= intro.Length)
                {
                    BeginPlaying();
                    return;
                }

                if (state == 5 && page >= ending.Length)
                {
                    state = 8;
                    return;
                }
            }

            if (escape)
            {
                if (state == 1) BeginPlaying();
                else state = 8;
            }
            return;
        }

        if (state == 6)
        {
            if (escape) ResumeGame();
            return;
        }

        if (state == 7)
        {
            if (next) RetryBoss();
            return;
        }

        if (state == 4)
        {
            sceneTime += Time.unscaledDeltaTime;
            if (boss != null)
            {
                Vector3 scale = boss.localScale;
                scale.y = Mathf.MoveTowards(scale.y, 0, Time.unscaledDeltaTime * 1.15f);
                boss.localScale = scale;
            }

            if (next && sceneTime > 0.4f)
            {
                if (bossID == 12)
                {
                    state = 5;
                    page = 0;
                    sceneTime = 0;
                }
                else
                {
                    LeaveArena();
                }
            }
            return;
        }

        if (state == 8)
            return;

        if (escape && Time.timeScale > 0 && !BogdanCutscenes.IsPlaying && !BogdanForge.IsOpen)
        {
            PauseGame();
            return;
        }

        if (BogdanCutscenes.IsPlaying)
            return;

        if (state == 2)
        {
            bool resting = (bool)Get(save, "sitting");
            if (resting && !previousRest)
            {
                PlayerPrefs.SetInt(BossSave, defeated);
                PlayerPrefs.Save();
            }
            previousRest = resting;

            if (load && !previousF9 && PlayerPrefs.HasKey("OSTRIE_SAVE_V1"))
            {
                defeated = PlayerPrefs.GetInt(BossSave, 0);
                UpdateSecondSpear();
            }
            previousF9 = load;

            if (interact && !(bool)Get(save, "inside") && Time.timeScale > 0)
            {
                int available = BogdanGifts.Next(this);
                if (available >= 0)
                {
                    StartBoss(available);
                    return;
                }

                if (!(bool)Get(game, "knightDead"))
                    Notice("СНАЧАЛА ПОБЕДИТЕ СИРА ВЕЛЬВЕТА");
                else
                    Notice("АПОСТОЛЫ ЭТОЙ ОБЛАСТИ ПОВЕРЖЕНЫ");
            }
        }

        if (state == 3)
        {
            if (reset)
            {
                LeaveArena();
                return;
            }

            UpdateBoss(dt, jumpPressed);
        }
    }

    void LateUpdate()
    {
        if (!ready)
            return;

        if (secondSpear != null && secondSpear.gameObject.activeSelf)
        {
            secondSpear.localPosition = spear.localPosition + new Vector3(-0.15f, -0.38f, 0);
            secondSpear.localRotation = spear.localRotation * Quaternion.Euler(0, 0, -8);
        }

        if (fighting || state == 4 || state == 7)
        {
            float x = Mathf.Clamp(player.position.x, center - 1.5f, center + 1.5f);
            cam.transform.position = new Vector3(x, floor + 3.3f, -10);
        }
    }

    // -------------------------------
    // ИНТЕРФЕЙС
    // -------------------------------

    void Fill(float x, float y, float width, float height, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    void Text(string text, float x, float y, float width, float height, int size, Color color)
    {
        BogdanUITheme.DrawOutlinedText(
            new Rect(x, y, width, height),
            text,
            size,
            color,
            TextAnchor.MiddleCenter,
            true,
            true
        );
    }

    bool Button(string title, float y)
    {
        float width = Mathf.Min(360, Screen.width - 40);
        Rect rect = new Rect((Screen.width - width) / 2, y, width, 44);
        return BogdanUITheme.DrawButton(rect, title, 16);
    }

    void Background()
    {
        float w = Screen.width;
        float h = Screen.height;

        Fill(0, 0, w, h, C("090A10"));

        for (int i = 0; i < 22; i++)
            Fill(0, i * h / 22, w, h / 22 + 1, Color.Lerp(C("12131E"), C("392726"), i / 21f));

        for (int i = 0; i < 22; i++)
        {
            float x = i * w / 21f;
            float height = h * (0.12f + Mathf.Abs(Mathf.Sin(i * 5.14f)) * 0.34f);

            Fill(x - 20, h - height, 52, height, C("111119"));
            Fill(x - 9, h - height - 22, 30, 24, C("111119"));
            Fill(x + 3, h - height - 52, 5, 35, C("111119"));
        }

        for (int i = 0; i < 65; i++)
        {
            float x = Mathf.Repeat(i * 173.7f + Mathf.Sin(Time.unscaledTime + i) * 18, w);
            float y = Mathf.Repeat(i * 73.5f - Time.unscaledTime * (8 + i % 17), h);
            Fill(x, y, 2, 2, new Color(1, 0.65f, 0.25f, 0.57f));
        }

        Fill(0, h - 65, w, 65, C("090A10"));
    }

    void MainMenu()
    {
        Background();
        float w = Screen.width;
        float h = Screen.height;

        Text("О С Т Р И Ё", 0, h * 0.055f, w, h * 0.15f, Mathf.Clamp((int)(h * 0.105f), 32, 90), C("E6C38B"));
        Text("З А К О Н   П Р Я М О Й   С Т А Л И", 0, h * 0.205f, w, 35, 15, C("A49176"));
        Fill(w / 2 - 180, h * 0.30f, 360, 1, C("8A6B46"));

        float y = h * 0.35f;

        if (Button("НОВАЯ ИГРА", y))
            NewGame();

        if (PlayerPrefs.HasKey("OSTRIE_SAVE_V1"))
        {
            if (Button("ПРОДОЛЖИТЬ", y + 52))
                ContinueGame();
        }
        else
        {
            Text("СОХРАНЕНИЙ НЕТ", 0, y + 52, w, 43, 15, C("71665B"));
        }

        if (Button(musicOn ? "МУЗЫКА: ВКЛ" : "МУЗЫКА: ВЫКЛ", y + 104))
        {
            musicOn = !musicOn;
            Set(atmosphere, "musicEnabled", musicOn);
            PlayerPrefs.SetInt("BogdanMusic", musicOn ? 1 : 0);
            PlayerPrefs.Save();
            if (!musicOn) music.Stop();
        }

        if (Button("ВЫХОД", y + 156))
            QuitGame();

        Text("«Крестьянин с копьём может победить элитного рыцаря...»", 0, h - 54, w, 30, 14, C("9E8D76"));
        Text("DEMO 0.8", 0, h - 26, w, 22, 11, C("68616A"));
    }

    void Cutscene()
    {
        Background();
        float w = Screen.width;
        float h = Screen.height;

        Fill(0, 0, w, h, new Color(0, 0, 0, 0.67f));

        string[] lines = state == 1 ? intro : ending;
        if (page >= lines.Length)
            return;

        Color color = C("EAD8B7");
        color.a = Mathf.Clamp01(sceneTime * 1.7f);

        Text(state == 1 ? "П Р О Л О Г" : "Э П И Л О Г", 0, h * 0.18f, w, 45, 18, C("A98A58"));
        Fill(w / 2 - 110, h * 0.29f, 220, 1, C("8C704B"));
        Text(lines[page], w * 0.09f, h * 0.31f, w * 0.82f, h * 0.38f, Mathf.Clamp((int)(h / 22), 17, 34), color);
        Text("SPACE — далее     ESC — пропустить", 0, h - 55, w, 35, 14, C("82776C"));
    }

    void BossUI()
    {
        float w = Screen.width;
        float h = Screen.height;

        int maxPlayerHP = BogdanHollowCombat.Instance != null ? BogdanHollowCombat.Instance.GetMaxPlayerHP() : 5;
        BogdanUITheme.DrawPlayerHPBar(18f, 16f, 192f, 26f, playerHP, maxPlayerHP);

        if (sceneTime < 2.4f && bossID >= 0 && bossID < names.Length)
            BogdanUITheme.DrawNoticeBanner(names[bossID] + "\n" + titles[bossID], 0.14f, C("F2CE84"));

        if (bossID >= 0 && bossID < names.Length)
        {
            BogdanUITheme.DrawBossHPBar(
                "apocalypse_" + bossID,
                BogdanBossScaling.FormatBossName(names[bossID] + (secondPhase ? " — II" : ""), activeScale.tier),
                hp,
                maxHP,
                secondPhase,
                warningTimer > 0,
                secondPhase ? C("DC4439") : C("98283B"),
                true
            );
        }

        if (hurtTimer > 0)
            Fill(0, 0, w, h, new Color(0.8f, 0, 0, hurtTimer));
    }

    void OnGUI()
    {
        if (!ready)
            return;

        GUI.depth = -100;
        float w = Screen.width;
        float h = Screen.height;

        if (state == 0)
        {
            MainMenu();
            return;
        }

        if (state == 1 || state == 5)
        {
            if (state == 1 && BogdanCutscenes.IsSlideshow)
                return;
            Cutscene();
            return;
        }

        if (BogdanCutscenes.IsPlaying)
            return;

        if (state == 2 && (save == null || !save.Inside))
        {
            Rect apRect = new Rect(w - 236f, 52f, 220f, 26f);
            BogdanUITheme.DrawBadge(apRect);
            BogdanUITheme.DrawOutlinedText(apRect, "АПОСТОЛЫ: " + CountDefeated() + "/12", 12, C("E6BE72"), TextAnchor.MiddleCenter, true, false);

            int available = BogdanGifts.Next(this);
            if (available >= 0 && available < names.Length)
            {
                Rect altRect = new Rect(w - 316f, 82f, 300f, 28f);
                BogdanUITheme.DrawBadge(altRect);
                BogdanUITheme.DrawOutlinedText(altRect, "[F] " + names[available], 12, C("F2C088"), TextAnchor.MiddleCenter, true, false);
            }
        }

        if (state == 3)
            BossUI();

        if (state == 4)
        {
            Fill(0, 0, w, h, new Color(0, 0, 0, 0.69f));
            float pw = Mathf.Min(700f, w - 40f);
            BogdanUITheme.DrawPanel(new Rect((w - pw) * 0.5f, h * 0.16f, pw, h * 0.64f));

            Text(bossID == 12 ? "БОГ ПОВЕРЖЕН" : "АПОСТОЛ ПОВЕРЖЕН", 0, h * 0.20f, w, 58, 28, C("F1D196"));
            Text(deaths[bossID], w * 0.12f, h * 0.35f, w * 0.76f, 80, 16, C("E2D6C4"));
            Text("+" + lastVictoryGold + " ЗОЛОТА      +" + lastVictoryXP + " ОПЫТА", 0, h * 0.53f, w, 40, 16, C("E8B961"));

            if (CountDefeated() == 12 && bossID != 12)
                Text("ПОЛУЧЕНО ВТОРОЕ КОПЬЁ", 0, h * 0.62f, w, 40, 20, C("FFEBC0"));

            Text("[SPACE] — продолжить", 0, h * 0.72f, w, 36, 13, C("BCAD98"));
        }

        if (state == 6)
        {
            Fill(0, 0, w, h, new Color(0.02f, 0.02f, 0.03f, 0.84f));
            float pw = Mathf.Min(440f, w - 30f);
            BogdanUITheme.DrawPanel(new Rect((w - pw) * 0.5f, h * 0.14f, pw, h * 0.66f));
            Text("П А У З А", 0, h * 0.18f, w, 52, 28, C("F2CE84"));

            if (Button("ПРОДОЛЖИТЬ", h * 0.35f))
                ResumeGame();

            if (resumeState == 3 && Button("ПОКИНУТЬ АРЕНУ", h * 0.35f + 56))
                LeaveArena();

            if (Button("ВЫХОД ИЗ ИГРЫ", h * 0.35f + 112))
                QuitGame();

            Text("[M] — музыка", 0, h * 0.70f, w, 32, 13, C("A79883"));
        }

        if (state == 7)
        {
            Fill(0, 0, w, h, new Color(0.08f, 0, 0, 0.86f));
            float pw = Mathf.Min(480f, w - 30f);
            BogdanUITheme.DrawPanel(new Rect((w - pw) * 0.5f, h * 0.15f, pw, h * 0.58f));
            Text("БАТРАК ПОВЕРЖЕН", 0, h * 0.20f, w, 56, 26, C("D94A4A"));
            Text("Ну да, тут точно не подкрутка.", 0, h * 0.33f, w, 40, 15, C("D5BFA6"));

            if (Button("ПОВТОРИТЬ БОЙ", h * 0.45f))
                RetryBoss();

            if (Button("ВЕРНУТЬСЯ В МИР", h * 0.45f + 56))
                LeaveArena();
        }

        if (state == 8)
        {
            Background();
            float pw = Mathf.Min(600f, w - 30f);
            BogdanUITheme.DrawPanel(new Rect((w - pw) * 0.5f, h * 0.10f, pw, h * 0.80f));
            Text("К О Н Е Ц", 0, h * 0.14f, w, 68, 38, C("E8C88F"));
            Text("ОСТРИЁ: ЗАКОН ПРЯМОЙ СТАЛИ", 0, h * 0.30f, w, 44, 18, C("DDCCB1"));
            Text("Главный герой — Богдан\nАпостолов повержено: 12\nБогов повержено: 1\nКоличество копий: 2",
                0, h * 0.40f, w, 135, 15, C("BEAF99"));

            if (Button("ВЕРНУТЬСЯ В МИР", h * 0.68f))
                LeaveArena();

            if (Button("ВЫХОД", h * 0.68f + 54))
                QuitGame();
        }

        if (noticeTimer > 0 && (state == 2 || state == 3) && !string.IsNullOrEmpty(notice))
            BogdanUITheme.DrawNoticeBanner(notice, 0.22f, C("FFE1A6"));
    }
}