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
        public bool destructible; // духи-миньоны и самонаводящиеся сферы — сбиваются ударом копья!
        public bool isMinion;
        public bool isPoisonPool;
        public float poolHalfW;
    }

    List<Projectile> bullets = new List<Projectile>();
    List<GameObject> bossTelegraphs = new List<GameObject>();
    List<SpriteRenderer> bossParts = new List<SpriteRenderer>();
    List<Color> originalColors = new List<Color>();

    // Архетипы и состояния расширенных атак 12 Апостолов
    int apostleMoveIndex;
    int queuedMove;
    int dashComboLeft;
    float jumpSlamTimer;
    float jumpSlamDuration;
    Vector3 jumpSlamStart;
    Vector3 jumpSlamTarget;
    float counterStanceTimer;
    GameObject counterShieldVisual;

    public bool CounterStanceActive => counterStanceTimer > 0f;
    public void TriggerCounterRetaliation()
    {
        if (counterStanceTimer <= 0f || boss == null) return;
        counterStanceTimer = 0f;
        DestroyCounterVisual();
        Notice("КОНТРАТАКА!");
        if (fx != null && punch != null) fx.PlayOneShot(punch, 0.95f);
        if (BogdanHollowCombat.Instance != null) BogdanHollowCombat.Instance.PublicStartShake(0.18f, 0.16f);
        Shoot(boss.position + Vector3.up * 1.1f, Vector3.left * 11.5f, 0.65f, "FFE37A", 2.2f);
        Shoot(boss.position + Vector3.up * 1.1f, Vector3.right * 11.5f, 0.65f, "FFE37A", 2.2f);
        if (player != null && Mathf.Abs(player.position.x - boss.position.x) < 3.4f && Mathf.Abs(player.position.y - boss.position.y) < 2.2f)
            DamagePlayer(BogdanBossScaling.AttackTier.Heavy);
    }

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
        if (BogdanLabyrinth.Instance != null)
            BogdanLabyrinth.Instance.ResetLabyrinthState(false);
        if (BogdanAbyssBosses.Instance != null)
            BogdanAbyssBosses.Instance.ResetRunProgress();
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
        dashComboLeft = 0;
        jumpSlamTimer = 0;
        counterStanceTimer = 0;
        apostleMoveIndex = 0;
        queuedMove = 0;
        ClearTelegraphs();
        DestroyCounterVisual();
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
    // СНАРЯДЫ, ТЕЛЕГРАФЫ И 4 БОЕВЫХ АРХЕТИПА 12 АПОСТОЛОВ
    // -------------------------------

    // 0: Тяжёлый рыцарь/страж (0, 4, 8)
    // 1: Стрелок/маг света    (2, 6, 10)
    // 2: Быстрый дуэлянт      (1, 5, 11)
    // 3: Призыватель/чумной   (3, 7, 9)
    // 4: Бог-Архитектор       (12)
    int GetBossArchetype(int id)
    {
        if (id == 12) return 4;
        if (id == 0 || id == 4 || id == 8) return 0;
        if (id == 2 || id == 6 || id == 10) return 1;
        if (id == 1 || id == 5 || id == 11) return 2;
        return 3;
    }

    void ClearTelegraphs()
    {
        for (int i = 0; i < bossTelegraphs.Count; i++)
        {
            if (bossTelegraphs[i] != null)
                Destroy(bossTelegraphs[i]);
        }
        bossTelegraphs.Clear();
    }

    void DestroyCounterVisual()
    {
        if (counterShieldVisual != null)
            Destroy(counterShieldVisual);
        counterShieldVisual = null;
    }

    void SpawnTelegraphLine(Vector3 a, Vector3 b, float thickness, Color color)
    {
        Vector3 mid = (a + b) * 0.5f;
        Vector3 diff = b - a;
        float len = Mathf.Max(0.25f, diff.magnitude);
        float angle = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;
        Transform t = Box("Boss Telegraph Line", mid.x, mid.y, len, thickness, "FFFFFF", 60, null);
        t.rotation = Quaternion.Euler(0f, 0f, angle);
        t.GetComponent<SpriteRenderer>().color = color;
        bossTelegraphs.Add(t.gameObject);
    }

    void SpawnTelegraphRect(Vector3 pos, Vector2 size, Color color)
    {
        Transform t = Box("Boss Telegraph Zone", pos.x, pos.y, size.x, size.y, "FFFFFF", 60, null);
        t.GetComponent<SpriteRenderer>().color = color;
        bossTelegraphs.Add(t.gameObject);
    }

    void Shoot(Vector3 position, Vector3 velocity, float size, string color, float life = 5, bool homing = false, bool destructible = false, bool isMinion = false)
    {
        Projectile p = new Projectile
        {
            root = Box(isMinion ? "Spirit Minion" : "Divine projectile", position.x, position.y, size, size, color, 65, null),
            velocity = velocity,
            radius = size * 0.5f,
            life = life,
            homing = homing,
            destructible = destructible,
            isMinion = isMinion
        };
        bullets.Add(p);
    }

    void Beam(float x)
    {
        // Столб света с яркой подсветкой пола и длинным честным телеграфом 0.78 с (5 ХП!)
        SpawnTelegraphRect(new Vector3(x, floor + 0.12f, 0f), new Vector2(1.4f, 0.24f), new Color(1f, 0.88f, 0.35f, 0.75f));
        Projectile p = new Projectile
        {
            root = Box("Judgement", x, floor + 4, 0.14f, 8, "FFE6A277", 62, null),
            velocity = Vector3.zero,
            life = 1.28f,
            delay = 0.78f,
            beam = true,
            radius = 0.47f
        };
        bullets.Add(p);
    }

    void SpawnPoisonPool(float x, float width)
    {
        Projectile p = new Projectile
        {
            root = Box("Poison Pool", x, floor + 0.14f, width, 0.24f, "55D65A66", 61, null),
            velocity = Vector3.zero,
            life = 5.15f,
            delay = 0.65f,
            isPoisonPool = true,
            poolHalfW = width * 0.5f,
            radius = width * 0.5f
        };
        bullets.Add(p);
    }

    void PrepareNextAttackTelegraph()
    {
        ClearTelegraphs();
        if (boss == null || player == null) return;

        int arch = GetBossArchetype(bossID);
        queuedMove = apostleMoveIndex % 3;
        if (arch == 4) queuedMove = apostleMoveIndex % 4;
        apostleMoveIndex++;

        float dir = Mathf.Sign(player.position.x - boss.position.x);
        if (dir == 0f) dir = 1f;
        Vector3 origin = boss.position + Vector3.up * 1.9f;
        Vector3 target = player.position + Vector3.up;
        Vector3 aim = (target - origin).normalized;

        float baseWarn = secondPhase ? 0.48f : 0.60f;
        warningTimer = BogdanBossScaling.ScaleTelegraph(baseWarn, activeScale);
        attackDelay = warningTimer;
        attackTimer = (secondPhase ? 1.55f : 2.15f) * activeScale.cooldownMult;

        if (arch == 0) // Тяжёлые стражи / рыцари
        {
            if (queuedMove == 0) // Удар с ударными волнами по полу
            {
                SpawnTelegraphRect(new Vector3(boss.position.x, floor + 0.25f, 0f), new Vector2(10.5f, 0.35f), new Color(1f, 0.36f, 0.20f, 0.55f));
            }
            else if (queuedMove == 1) // Рывок со щитом
            {
                Vector3 from = boss.position + Vector3.up * 1.1f;
                SpawnTelegraphLine(from, from + new Vector3(dir * 8.5f, 0f, 0f), 0.36f, new Color(1f, 0.22f, 0.22f, 0.72f));
            }
            else // Прыжок с обрушением сверху + падающие камни
            {
                float tx = Mathf.Clamp(player.position.x, center - 6.6f, center + 6.6f);
                jumpSlamTarget = new Vector3(tx, floor + 0.1f, 0f);
                SpawnTelegraphRect(new Vector3(tx, floor + 0.45f, 0f), new Vector2(3.6f, 0.9f), new Color(1f, 0.26f, 0.20f, 0.52f));
            }
        }
        else if (arch == 1) // Стрелки / маги света
        {
            if (queuedMove == 0) // Веер копий света
            {
                int half = secondPhase ? 2 : 1;
                for (int i = -half; i <= half; i++)
                {
                    Vector3 d = Quaternion.Euler(0f, 0f, i * 14f) * aim;
                    SpawnTelegraphLine(origin, origin + d * 4.2f, 0.12f, new Color(1f, 0.90f, 0.45f, 0.65f));
                }
            }
            else if (queuedMove == 1) // Вертикальные столбы света
            {
                SpawnTelegraphRect(new Vector3(player.position.x, floor + 0.2f, 0f), new Vector2(1.5f, 0.35f), new Color(1f, 0.92f, 0.42f, 0.75f));
            }
            else // Телепортация в противоположный край
            {
                float destX = boss.position.x < center ? (center + 5.8f) : (center - 5.8f);
                SpawnTelegraphRect(new Vector3(destX, floor + 1.8f, 0f), new Vector2(1.5f, 3.4f), new Color(0.75f, 0.92f, 1f, 0.45f));
            }
        }
        else if (arch == 2) // Быстрые дуэлянты / ассасины
        {
            if (queuedMove == 0) // Серия из 2-3 быстрых рывков
            {
                Vector3 from = boss.position + Vector3.up * 1.15f;
                SpawnTelegraphLine(from, from + new Vector3(dir * 7.8f, 0f, 0f), 0.28f, new Color(1f, 0.18f, 0.30f, 0.78f));
            }
            else if (queuedMove == 1) // Отскок с броском кинжалов
            {
                SpawnTelegraphLine(origin, origin - new Vector3(dir * 3.5f, 0f, 0f), 0.18f, new Color(0.95f, 0.80f, 0.35f, 0.65f));
            }
            else // Золотая стойка-контратака (сразу даёт заметное золотое предупреждение)
            {
                SpawnTelegraphRect(boss.position + Vector3.up * 1.9f, new Vector2(2.0f, 3.2f), new Color(1f, 0.86f, 0.25f, 0.45f));
            }
        }
        else if (arch == 3) // Призыватели / чумные
        {
            if (queuedMove == 0) // Призыв 2 духов
            {
                SpawnTelegraphRect(boss.position + new Vector3(-1.8f, 2.5f, 0f), new Vector2(0.9f, 0.9f), new Color(0.72f, 0.45f, 1f, 0.6f));
                SpawnTelegraphRect(boss.position + new Vector3(1.8f, 2.5f, 0f), new Vector2(0.9f, 0.9f), new Color(0.72f, 0.45f, 1f, 0.6f));
            }
            else if (queuedMove == 1) // Самонаводящиеся сферы
            {
                SpawnTelegraphRect(origin, new Vector2(1.4f, 1.4f), new Color(0.85f, 0.45f, 1f, 0.55f));
            }
            else // Ядовитые лужи на полу
            {
                float px = Mathf.Clamp(player.position.x, center - 5.5f, center + 5.5f);
                SpawnTelegraphRect(new Vector3(px, floor + 0.16f, 0f), new Vector2(3.6f, 0.32f), new Color(0.32f, 0.92f, 0.38f, 0.62f));
            }
        }
        else // Бог-Архитектор (комбинирует лучшие приёмы)
        {
            if (queuedMove == 0)
                SpawnTelegraphRect(new Vector3(player.position.x, floor + 0.2f, 0f), new Vector2(1.6f, 0.35f), new Color(1f, 0.92f, 0.45f, 0.8f));
            else if (queuedMove == 1)
            {
                float tx = Mathf.Clamp(player.position.x, center - 6.0f, center + 6.0f);
                jumpSlamTarget = new Vector3(tx, floor + 0.1f, 0f);
                SpawnTelegraphRect(new Vector3(tx, floor + 0.45f, 0f), new Vector2(3.8f, 0.9f), new Color(1f, 0.42f, 0.24f, 0.58f));
            }
            else if (queuedMove == 2)
                SpawnTelegraphLine(origin, origin + aim * 5.0f, 0.20f, new Color(1f, 0.88f, 0.42f, 0.70f));
            else
                SpawnTelegraphRect(new Vector3(player.position.x, floor + 0.16f, 0f), new Vector2(4.0f, 0.34f), new Color(0.45f, 0.95f, 0.52f, 0.62f));
        }
    }

    void Attack()
    {
        ClearTelegraphs();
        if (boss == null)
            return;

        int arch = GetBossArchetype(bossID);
        Vector3 origin = boss.position + Vector3.up * 2f;
        Vector3 target = player.position + Vector3.up;
        Vector3 aim = (target - origin).normalized;

        float dir = Mathf.Sign(player.position.x - boss.position.x);
        if (dir == 0f) dir = 1f;

        float power = secondPhase ? 1.28f : 1f;
        string col = colors[bossID];

        if (fx != null && punch != null)
            fx.PlayOneShot(punch, 0.65f);

        if (arch == 0) // ТЯЖЁЛЫЕ РЫЦАРИ / СТРАЖИ (0: Пётр, 4: Филипп, 8: Иаков Подземный)
        {
            if (queuedMove == 0)
            {
                // Ударная волна по полу влево и вправо (перепрыгнуть!)
                Shoot(new Vector3(boss.position.x, floor + 0.36f, 0), Vector3.right * 7.8f * power, 0.72f, col, 3.2f);
                Shoot(new Vector3(boss.position.x, floor + 0.36f, 0), Vector3.left * 7.8f * power, 0.72f, col, 3.2f);
                if (secondPhase)
                {
                    Shoot(new Vector3(center - 4f, floor + 8f, 0), Vector3.down * 6.2f, 0.5f, "B59B78", 2.5f);
                    Shoot(new Vector3(center + 4f, floor + 8f, 0), Vector3.down * 6.2f, 0.5f, "B59B78", 2.5f);
                }
            }
            else if (queuedMove == 1)
            {
                // Мощный рывок со щитом
                dashDirection = dir;
                dashTimer = secondPhase ? 0.58f : 0.48f;
            }
            else
            {
                // Прыжок с обрушением сверху + падающие камни
                jumpSlamStart = boss.position;
                jumpSlamDuration = secondPhase ? 0.54f : 0.62f;
                jumpSlamTimer = jumpSlamDuration;
            }
        }
        else if (arch == 1) // СТРЕЛКИ / МАГИ СВЕТА (2: Иаков Лесной, 6: Матфей, 10: Симон)
        {
            if (queuedMove == 0)
            {
                int half = secondPhase ? 2 : 1; // 3 копий в 1-й фазе, 5 во 2-й
                for (int i = -half; i <= half; i++)
                    Shoot(origin, Quaternion.Euler(0, 0, i * 14f) * aim * 6.4f * power, 0.34f, "FFF0A6", 3.6f);
            }
            else if (queuedMove == 1)
            {
                // Прицельные столбы света (5 ХП)
                Beam(player.position.x);
                Beam(Mathf.Clamp(player.position.x + (player.position.x < center ? 3.2f : -3.2f), center - 6.8f, center + 6.8f));
                if (secondPhase)
                    Beam(Mathf.Clamp(player.position.x + (player.position.x < center ? 6.0f : -6.0f), center - 6.8f, center + 6.8f));
            }
            else
            {
                // Телепортация в противоположный край арены + залп света
                float destX = boss.position.x < center ? (center + 5.8f) : (center - 5.8f);
                boss.position = new Vector3(destX, floor + 0.1f, 0f);
                Vector3 newOrigin = boss.position + Vector3.up * 1.9f;
                Vector3 newAim = (target - newOrigin).normalized;
                for (int i = -1; i <= 1; i++)
                    Shoot(newOrigin, Quaternion.Euler(0, 0, i * 11f) * newAim * 6.8f * power, 0.34f, col, 3.5f);
            }
        }
        else if (arch == 2) // БЫСТРЫЕ ДУЭЛЯНТЫ / АССАСИНЫ (1: Андрей, 5: Варфоломей, 11: Иуда)
        {
            if (queuedMove == 0)
            {
                // Серия из 2 (во 2-й фазе 3) быстрых рывков-выпадов
                dashDirection = dir;
                dashTimer = 0.34f;
                dashComboLeft = secondPhase ? 2 : 1;
            }
            else if (queuedMove == 1)
            {
                // Резкий отскок назад + веер кинжалов
                Vector3 backPos = boss.position;
                backPos.x = Mathf.Clamp(backPos.x - dir * 3.6f, center - 6.8f, center + 6.8f);
                boss.position = backPos;
                Vector3 dOrigin = boss.position + Vector3.up * 1.6f;
                Vector3 dAim = (target - dOrigin).normalized;
                int count = secondPhase ? 5 : 4;
                for (int i = 0; i < count; i++)
                {
                    float ang = Mathf.Lerp(-22f, 22f, count > 1 ? (float)i / (count - 1) : 0.5f);
                    Shoot(dOrigin, Quaternion.Euler(0, 0, ang) * dAim * 7.4f * power, 0.26f, "F2D49B", 3.0f);
                }
            }
            else
            {
                // Золотая стойка-контратака (если ударить — контратака-волна на 3 ХП!)
                counterStanceTimer = secondPhase ? 1.05f : 0.85f;
                DestroyCounterVisual();
                Transform sh = Box("Counter Gold Stance", boss.position.x, boss.position.y + 3.9f, 0.65f, 0.65f, "FFE164", 72, boss);
                sh.localPosition = new Vector3(0f, 4.1f, 0f);
                sh.localRotation = Quaternion.Euler(0f, 0f, 45f);
                counterShieldVisual = sh.gameObject;
                Notice("ЗОЛОТАЯ СТОЙКА — НЕ БЕЙ!");
            }
        }
        else if (arch == 3) // ПРИЗЫВАТЕЛИ / ЧУМНЫЕ (3: Иоанн, 7: Фома, 9: Фаддей)
        {
            if (queuedMove == 0)
            {
                // Призыв 2 духов-миньонов (сбиваются копьём!)
                int n = secondPhase ? 3 : 2;
                for (int i = 0; i < n; i++)
                {
                    float ox = boss.position.x + (i - (n - 1) * 0.5f) * 2.2f;
                    Shoot(new Vector3(ox, floor + 2.7f, 0f), aim * 2.6f, 0.54f, "9EF5D8", 5.5f, true, true, true);
                }
            }
            else if (queuedMove == 1)
            {
                // Медленные самонаводящиеся сферы (можно сбить копьём!)
                int n = secondPhase ? 3 : 2;
                for (int i = 0; i < n; i++)
                {
                    float ang = (i - (n - 1) * 0.5f) * 24f;
                    Shoot(origin, Quaternion.Euler(0, 0, ang) * aim * 3.0f, 0.48f, "C97EFF", 4.6f, true, true, false);
                }
            }
            else
            {
                // Ядовитые лужи на части пола (заставляют использовать платформы и пого)
                float px = Mathf.Clamp(player.position.x, center - 5.2f, center + 5.2f);
                SpawnPoisonPool(px, 3.6f);
                if (secondPhase)
                    SpawnPoisonPool(Mathf.Clamp(px + (px < center ? 4.4f : -4.4f), center - 5.2f, center + 5.2f), 3.2f);
            }
        }
        else // БОГ-АРХИТЕКТОР (12) — финал со всеми лучшими атаками
        {
            if (queuedMove == 0)
            {
                Beam(player.position.x);
                Beam(center - 4.2f);
                Beam(center + 4.2f);
                if (secondPhase) Beam(center);
            }
            else if (queuedMove == 1)
            {
                jumpSlamStart = boss.position;
                jumpSlamDuration = 0.55f;
                jumpSlamTimer = jumpSlamDuration;
            }
            else if (queuedMove == 2)
            {
                for (int i = -2; i <= 2; i++)
                    Shoot(origin, Quaternion.Euler(0, 0, i * 14f) * aim * 6.8f * power, 0.36f, "FFE39A", 3.5f);
                if (secondPhase)
                    Shoot(origin + Vector3.up, aim * 3.0f, 0.52f, "C8F8FF", 4.8f, true, true, true);
            }
            else
            {
                SpawnPoisonPool(Mathf.Clamp(player.position.x, center - 5f, center + 5f), 3.8f);
                Shoot(new Vector3(boss.position.x, floor + 0.36f, 0), Vector3.left * 8.2f, 0.72f, "FFE39A", 3f);
                Shoot(new Vector3(boss.position.x, floor + 0.36f, 0), Vector3.right * 8.2f, 0.72f, "FFE39A", 3f);
            }
        }
    }

    void UpdateProjectiles(float dt)
    {
        Vector3 target = player.position + Vector3.up;
        bool playerSwinging = game != null && (game.AttackTimer > 0f && spear != null && spear.localPosition.x > 0.45f);
        bool playerVertical = BogdanHollowCombat.Instance != null && BogdanHollowCombat.Instance.SlashTimer > 0f;
        float facing = body != null ? Mathf.Sign(body.localScale.x) : 1f;
        Vector3 strikeCenter = player.position + new Vector3(playerVertical ? 0f : facing * 1.45f, playerVertical ? (BogdanHollowCombat.Instance.SlashMode == 1 ? -0.3f : 2.3f) : 1.05f, 0f);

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
            else if (p.isPoisonPool)
            {
                p.delay -= dt;
                SpriteRenderer psr = p.root.GetComponent<SpriteRenderer>();
                if (p.delay > 0f)
                {
                    if (psr != null)
                        psr.color = new Color(0.32f, 0.90f, 0.38f, 0.25f + 0.30f * Mathf.Abs(Mathf.Sin(Time.time * 16f)));
                }
                else
                {
                    if (psr != null)
                        psr.color = new Color(0.28f, 0.92f, 0.34f, Mathf.Clamp01(p.life / 0.5f) * 0.88f);
                    if (Mathf.Abs(player.position.x - p.root.position.x) < p.poolHalfW &&
                        player.position.y < floor + 0.65f)
                    {
                        DamagePlayer(BogdanBossScaling.AttackTier.Direct);
                    }
                }
            }
            else
            {
                if (p.homing)
                {
                    Vector3 direction = (target - p.root.position).normalized;
                    float spd = p.isMinion ? 3.2f : 3.5f;
                    p.velocity = Vector3.Lerp(p.velocity, direction * spd, dt * 2.4f);
                }

                p.root.position += p.velocity * dt;
                p.root.Rotate(0, 0, (p.isMinion ? 120f : 240f) * dt);

                // Сбивание духов-миньонов и самонаводящихся сфер ударом копья!
                if (p.destructible && (playerSwinging || playerVertical))
                {
                    if (Mathf.Abs(p.root.position.x - strikeCenter.x) < p.radius + 1.25f &&
                        Mathf.Abs(p.root.position.y - strikeCenter.y) < p.radius + 1.05f)
                    {
                        if (BogdanHollowCombat.Instance != null)
                            BogdanHollowCombat.Instance.AddSoul(6f);
                        if (fx != null && punch != null)
                            fx.PlayOneShot(punch, 0.35f);
                        p.life = 0f;
                    }
                }

                if (p.life > 0f)
                {
                    float dx = Mathf.Abs(target.x - p.root.position.x);
                    float dy = Mathf.Abs(target.y - p.root.position.y);

                    if (dx < p.radius + 0.32f && dy < p.radius + 0.78f)
                    {
                        BogdanBossScaling.AttackTier tier = p.isMinion
                            ? BogdanBossScaling.AttackTier.Light
                            : (p.homing ? BogdanBossScaling.AttackTier.Heavy : BogdanBossScaling.AttackTier.Direct);
                        DamagePlayer(tier);
                        p.life = 0;
                    }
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

        if (counterStanceTimer > 0f)
        {
            counterStanceTimer -= dt;
            if (counterShieldVisual != null)
                counterShieldVisual.transform.Rotate(0f, 0f, 140f * dt);
            if (counterStanceTimer <= 0f)
                DestroyCounterVisual();
        }

        if (jumpSlamTimer > 0f)
        {
            jumpSlamTimer -= dt;
            float u = Mathf.Clamp01(1f - jumpSlamTimer / Mathf.Max(0.1f, jumpSlamDuration));
            b.x = Mathf.Lerp(jumpSlamStart.x, jumpSlamTarget.x, u);
            b.y = floor + 0.1f + Mathf.Sin(u * Mathf.PI) * 5.6f;

            if (jumpSlamTimer <= 0f)
            {
                b = new Vector3(jumpSlamTarget.x, floor + 0.1f, 0f);
                if (fx != null && punch != null) fx.PlayOneShot(punch, 0.95f);
                if (BogdanHollowCombat.Instance != null) BogdanHollowCombat.Instance.PublicStartShake(0.22f, 0.18f);

                // Ударная зона приземления (Heavy = 3 ХП)
                if (Mathf.Abs(player.position.x - b.x) < 2.3f && player.position.y < floor + 1.5f)
                    DamagePlayer(BogdanBossScaling.AttackTier.Heavy);

                // Падающие камни + ударные волны
                int rocks = secondPhase ? 6 : 4;
                for (int r = 0; r < rocks; r++)
                    Shoot(new Vector3(center + Random.Range(-6.6f, 6.6f), floor + 8.5f + r * 0.45f, 0f), Vector3.down * 6.4f, 0.52f, "A9947A", 2.6f);
                Shoot(new Vector3(b.x, floor + 0.35f, 0f), Vector3.left * 7.5f, 0.65f, colors[bossID], 2.5f);
                Shoot(new Vector3(b.x, floor + 0.35f, 0f), Vector3.right * 7.5f, 0.65f, colors[bossID], 2.5f);
            }
        }
        else if (dashTimer > 0)
        {
            dashTimer -= dt;
            float dashSpd = GetBossArchetype(bossID) == 2 ? 16.5f : 13.5f;
            b.x += dashDirection * dashSpd * dt;
            b.y = floor + 0.1f;

            if (dashTimer <= 0f && dashComboLeft > 0)
            {
                dashComboLeft--;
                float nextDir = Mathf.Sign(player.position.x - b.x);
                if (nextDir == 0f) nextDir = 1f;
                dashDirection = nextDir;
                queuedMove = 0;
                warningTimer = BogdanBossScaling.ScaleTelegraph(0.45f, activeScale);
                SpawnTelegraphLine(b + Vector3.up * 1.15f, b + new Vector3(nextDir * 7.8f, 1.15f, 0f), 0.28f, new Color(1f, 0.18f, 0.30f, 0.78f));
            }
        }
        else
        {
            float moveSpeed = secondPhase ? 2.7f : 1.55f;
            if (Mathf.Abs(dx) > 2.3f && warningTimer <= 0 && counterStanceTimer <= 0f)
                b.x += Mathf.Sign(dx) * moveSpeed * dt;

            b.y = floor + 0.1f + Mathf.Sin(phase * 2) * 0.09f;
            if (isFloating)
                b.y += 0.16f + Mathf.Sin(phase * 1.5f) * 0.1f;
        }

        b.x = Mathf.Clamp(b.x, center - 6.8f, center + 6.8f);
        boss.position = b;

        // Честный хитбокс: на нижних платформах (>= 1.4) босс не задевает игрока снизу
        float contactTop = Mathf.Min(b.y + 1.2f, floor + 1.35f);

        if (dashTimer > 0)
        {
            if (Mathf.Abs(dx) < 0.95f * bossScale && pBottom < contactTop && pTop > b.y + 0.1f)
                DamagePlayer(GetBossArchetype(bossID) == 0 ? BogdanBossScaling.AttackTier.Heavy : BogdanBossScaling.AttackTier.Direct);
        }
        else if (jumpSlamTimer <= 0f && Mathf.Abs(dx) < 0.72f * bossScale && pBottom < contactTop && pTop > b.y + 0.1f)
        {
            DamagePlayer(BogdanBossScaling.AttackTier.Light);
        }

        if (state != 3)
            return;

        if (attackTimer <= 0 && warningTimer <= 0 && jumpSlamTimer <= 0f && dashTimer <= 0f && counterStanceTimer <= 0f)
        {
            PrepareNextAttackTelegraph();
        }

        if (warningTimer > 0)
        {
            warningTimer -= dt;
            if (warningTimer <= 0)
            {
                if (dashComboLeft > 0 && GetBossArchetype(bossID) == 2 && queuedMove == 0)
                {
                    ClearTelegraphs();
                    dashTimer = 0.32f;
                }
                else
                {
                    Attack();
                }
            }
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
            if (counterStanceTimer > 0f)
            {
                TriggerCounterRetaliation();
            }
            else
            {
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
        }

        for (int i = 0; i < bossParts.Count; i++)
        {
            if (bossParts[i] == null)
                continue;

            if (flashTimer > 0)
                bossParts[i].color = Color.white;
            else if (counterStanceTimer > 0f)
                bossParts[i].color = Color.Lerp(originalColors[i], new Color(1f, 0.88f, 0.25f), 0.72f);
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
        ClearTelegraphs();
        DestroyCounterVisual();
        jumpSlamTimer = 0f;
        dashComboLeft = 0;
        counterStanceTimer = 0f;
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

        // Разблокировка трофейного дропа в Лавке Ромчика по архетипу поверженного Апостола
        if (BogdanShop.Instance != null && bossID >= 0 && bossID < 12)
        {
            int arch = GetBossArchetype(bossID);
            if (arch == 0) BogdanShop.Instance.UnlockTrophy(12);      // Печать Стража
            else if (arch == 1) BogdanShop.Instance.UnlockTrophy(13); // Осколок Света
            else if (arch == 2) BogdanShop.Instance.UnlockTrophy(14); // Масло Ассасина
            else if (arch == 3) BogdanShop.Instance.UnlockTrophy(15); // Компас Еретика
        }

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
            BogdanAbyssBosses.Instance.CloseCodePanel();
        if (BogdanStoryAndZones.Instance != null)
            BogdanStoryAndZones.Instance.SanitizeTransitionState(false);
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

        if (escape && Time.timeScale > 0 && !BogdanCutscenes.IsPlaying && !BogdanForge.IsOpen && !BogdanAbyssBosses.IsCodePanelOpen)
        {
            PauseGame();
            return;
        }

        if (BogdanCutscenes.IsPlaying || BogdanAbyssBosses.IsCodePanelOpen)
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