using UnityEngine;
using System;
using System.Collections.Generic;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Единая система катсцен:
/// 1) Вступительное слайд-шоу (3 слайда: Хутор, Сир Вельвет, Клятва Богдана) при Новой игре.
/// 2) Полноэкранная арт-катсцена знакомства с Барыгой Ромчиком (intro04.png) при первом входе в Лавку.
/// 3) Внутриигровые кинематографические катсцены (letterbox + наезд камеры + портреты) перед боссами и дуэлью.
/// Управление строго клавишей [E]: короткое нажатие — допечатать/далее, удержание 0.8 с — пропуск. Space и Esc отключены.
/// </summary>
[DefaultExecutionOrder(1480)]
public class BogdanCutscenes : MonoBehaviour
{
    public static BogdanCutscenes Instance { get; private set; }
    public static bool IsPlaying => Instance != null && Instance.mode != CutsceneMode.None;
    public static bool IsSlideshow => Instance != null && (Instance.mode == CutsceneMode.IntroSlideshow || Instance.mode == CutsceneMode.ShopIntroArt);

    enum CutsceneMode { None, IntroSlideshow, ShopIntroArt, InGameCinematic }

    const float HoldSkipSeconds = 0.80f;

    public class CutsceneBeat
    {
        public string speaker;
        public string portraitKey;
        public string text;
        public string bannerTitle;
        public Transform focusTarget;
        public Vector3 focusPos;
        public float zoomSize = 4.35f;
        public float minHoldAfterType = 2.6f;
        public Action onBeatStart;
    }

    struct IntroSlide
    {
        public string primaryPath;
        public string altPath;
        public string fallbackPath;
        public string text;
        public Vector2 panDir;
    }

    struct ShopIntroLine
    {
        public string speaker;
        public string text;
    }

    // Вступительное слайд-шоу (3 слайда; 4-й арт intro04 перенесён в первую встречу с Барыгой Ромчиком в Лавке!)
    readonly IntroSlide[] introSlides =
    {
        new IntroSlide
        {
            primaryPath = "Cutscenes/intro01",
            altPath = "Cutscenes/intro_01",
            fallbackPath = "DeadCellsArt/bg_village",
            text = "Сгоревший Хутор когда-то был тихим местом. Пока Небесный Порядок не решил, что крестьяне живут неправильно.",
            panDir = new Vector2(0.03f, 0.01f)
        },
        new IntroSlide
        {
            primaryPath = "Cutscenes/intro02",
            altPath = "Cutscenes/intro_02",
            fallbackPath = "DeadCellsArt/bg_citadel",
            text = "Сир Вельвет спустился с небес с огнём и мечом. От деревни остались только пепел и угли.",
            panDir = new Vector2(-0.03f, 0.015f)
        },
        new IntroSlide
        {
            primaryPath = "Cutscenes/intro03",
            altPath = "Cutscenes/intro_03",
            fallbackPath = "DeadCellsArt/bg_swamp",
            text = "Дядя Богдан выжил. В руках — лишь старое копьё. В глазах — злость, которой хватит на всех Апостолов.",
            panDir = new Vector2(0.025f, -0.01f)
        }
    };

    readonly ShopIntroLine[] shopIntroLines =
    {
        new ShopIntroLine
        {
            speaker = "БАРЫГА РОМЧИК",
            text = "Опа, живой! Я думал, тебя первый же рыцарь на шашлык пустит. Добро пожаловать в Лавку между мирами, мужик."
        },
        new ShopIntroLine
        {
            speaker = "БОГДАН",
            text = "Ты ещё кто такой? И откуда у тебя портал посреди этой дыры?"
        },
        new ShopIntroLine
        {
            speaker = "БАРЫГА РОМЧИК",
            text = "Барыга Ромчик. Золото есть — бери товар, нет — иди бей Апостолов. Только по прилавку копьём не стучи, не люблю нахалов."
        }
    };

    readonly HashSet<string> playedIds = new HashSet<string>();
    readonly Dictionary<string, Texture2D> portraits = new Dictionary<string, Texture2D>();
    readonly Texture2D[] introTextures = new Texture2D[3];
    Texture2D shopIntroArtTex;

    Camera cam;
    float baseOrthoSize = 5.5f;
    bool assetsLoaded;

    AudioSource fx;
    AudioClip roarClip;
    AudioClip boomClip;

    // Общее состояние
    CutsceneMode mode = CutsceneMode.None;
    Action onCompleteCallback;
    float inputLockTimer;
    float eHoldTimer;

    // Состояние IntroSlideshow
    int slideIndex;
    float slideTime;
    float slideFade; // 0 = видно, 1 = чёрный экран
    bool slideFadingOut;

    // Состояние ShopIntroArt (полноэкранный арт intro04 + 3 реплики)
    int shopLineIndex;
    float shopArtTime;
    float shopTypeTimer;
    int shopVisibleChars;
    float shopFade;
    bool shopFadingOut;

    // Состояние InGameCinematic
    List<CutsceneBeat> activeBeats;
    int beatIndex;
    float beatTypeTimer;
    int beatVisibleChars;
    float letterbox; // 0..1
    bool cinematicExiting;
    Vector3 camFocusCurrent;
    float camOrthoCurrent = 5.5f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (FindFirstObjectByType<BogdanCutscenes>() == null)
            new GameObject("BOGDAN - Cutscenes").AddComponent<BogdanCutscenes>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        CreateAudio();
    }

    void CreateAudio()
    {
        fx = gameObject.AddComponent<AudioSource>();
        fx.playOnAwake = false;
        fx.spatialBlend = 0f;
        fx.volume = 0.8f;

        int rate = 22050;
        float rDur = 0.85f;
        int rLen = Mathf.CeilToInt(rate * rDur);
        float[] rData = new float[rLen];
        System.Random rng = new System.Random(404);
        float lp = 0f;
        for (int i = 0; i < rLen; i++)
        {
            float t = (float)i / rate;
            float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / rDur)) * Mathf.Exp(-1.6f * t);
            float n = (float)rng.NextDouble() * 2f - 1f;
            lp = Mathf.Lerp(lp, n, 0.08f);
            float growl = Mathf.Sin(6.28318f * (72f - 28f * t) * t) * 0.55f
                        + Mathf.Sin(6.28318f * (112f - 35f * t) * t) * 0.25f;
            rData[i] = Mathf.Clamp((growl + lp * 0.7f) * env, -0.95f, 0.95f);
        }
        roarClip = AudioClip.Create("CutsceneRoar", rLen, 1, rate, false);
        roarClip.SetData(rData, 0);

        float bDur = 0.55f;
        int bLen = Mathf.CeilToInt(rate * bDur);
        float[] bData = new float[bLen];
        for (int i = 0; i < bLen; i++)
        {
            float t = (float)i / rate;
            float env = Mathf.Exp(-5.5f * t);
            float tone = Mathf.Sin(6.28318f * Mathf.Lerp(120f, 38f, t / bDur) * t) * 0.72f;
            bData[i] = tone * env;
        }
        boomClip = AudioClip.Create("CutsceneBoom", bLen, 1, rate, false);
        boomClip.SetData(bData, 0);
    }

    Texture2D LoadTexPoint(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        Texture2D tex = Resources.Load<Texture2D>(path);
        if (tex == null)
        {
            Sprite sp = Resources.Load<Sprite>(path);
            if (sp != null) tex = sp.texture;
        }
        if (tex != null)
        {
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
        }
        return tex;
    }

    void EnsureAssetsLoaded()
    {
        if (assetsLoaded) return;
        assetsLoaded = true;

        for (int i = 0; i < introSlides.Length; i++)
        {
            Texture2D t = LoadTexPoint(introSlides[i].primaryPath);
            if (t == null) t = LoadTexPoint(introSlides[i].altPath);
            if (t == null) t = LoadTexPoint(introSlides[i].fallbackPath);
            introTextures[i] = t;
        }

        // Полноэкранный арт первой встречи с Барыгой Ромчиком (intro04.png / intro_04.png)
        shopIntroArtTex = LoadTexPoint("Cutscenes/intro04");
        if (shopIntroArtTex == null) shopIntroArtTex = LoadTexPoint("Cutscenes/intro_04");
        if (shopIntroArtTex == null) shopIntroArtTex = LoadTexPoint("Shop/shop_bg");

        Texture2D bogdanPort = LoadTexPoint("BogdanNew/bogdan_portrait");
        if (bogdanPort == null) bogdanPort = LoadTexPoint("DeadCellsArt/bogdan_portrait");
        portraits["bogdan"] = bogdanPort;

        portraits["velvet"] = LoadTexPoint("DeadCellsArt/sir_velvet");
        portraits["megalodon"] = LoadTexPoint("DeadCellsArt/megalodon");
        portraits["dondon"] = LoadTexPoint("Abyss/megalodon_dondon");
        portraits["poseidon"] = LoadTexPoint("DeadCellsArt/poseidon");
        portraits["god"] = LoadTexPoint("DeadCellsArt/god");

        Texture2D romanPort = LoadTexPoint("Shop/merchant_roman");
        if (romanPort == null) romanPort = LoadTexPoint("Shop/merchant");
        portraits["roman"] = romanPort;

        portraits["billy"] = LoadTexPoint("Forge/billy_blacksmith");
    }

    public Texture2D GetPortrait(string key)
    {
        EnsureAssetsLoaded();
        if (string.IsNullOrEmpty(key) || key == "none") return null;
        return portraits.TryGetValue(key, out Texture2D tex) ? tex : null;
    }

    public void ResetRunCutscenes()
    {
        playedIds.Clear();
        AbortCutsceneSilent();
    }

    public void AbortCutsceneSilent()
    {
        mode = CutsceneMode.None;
        activeBeats = null;
        onCompleteCallback = null;
        letterbox = 0f;
        cinematicExiting = false;
        eHoldTimer = 0f;

        if (cam == null) cam = Camera.main;
        if (cam != null)
            cam.orthographicSize = baseOrthoSize;
    }

    // ---------------------------------------------------------
    // 1. ВСТУПИТЕЛЬНАЯ КАТСЦЕНА (3 СЛАЙДА ПРИ НОВОЙ ИГРЕ)
    // ---------------------------------------------------------

    public void PlayIntroSlideshow(Action onFinished)
    {
        EnsureAssetsLoaded();
        if (cam == null) cam = Camera.main;

        mode = CutsceneMode.IntroSlideshow;
        onCompleteCallback = onFinished;
        slideIndex = 0;
        slideTime = 0f;
        slideFade = 1f;
        slideFadingOut = false;
        eHoldTimer = 0f;
        inputLockTimer = 0.25f;
    }

    // ---------------------------------------------------------
    // 2. ПОЛНОЭКРАННАЯ АРТ-КАТСЦЕНА ПЕРВОГО ВХОДА В ЛАВКУ (intro04.png)
    // ---------------------------------------------------------

    public bool PlayShopIntroArtCutscene(Action onFinished)
    {
        if (IsPlaying) return false;
        EnsureAssetsLoaded();
        if (cam == null) cam = Camera.main;

        if (OstrieGenerator.Instance != null)
        {
            OstrieGenerator.Instance.VelocityX = 0f;
            OstrieGenerator.Instance.AttackTimer = 0f;
        }

        mode = CutsceneMode.ShopIntroArt;
        onCompleteCallback = onFinished;
        shopLineIndex = 0;
        shopArtTime = 0f;
        shopTypeTimer = 0f;
        shopVisibleChars = 0;
        shopFade = 1f;
        shopFadingOut = false;
        eHoldTimer = 0f;
        inputLockTimer = 0.30f;

        if (fx != null && boomClip != null)
            fx.PlayOneShot(boomClip, 0.45f);
        return true;
    }

    // ---------------------------------------------------------
    // 3. ВНУТРИИГРОВЫЕ КИНЕМАТОГРАФИЧЕСКИЕ КАТСЦЕНЫ
    // ---------------------------------------------------------

    public bool HasPlayed(string id) => !string.IsNullOrEmpty(id) && playedIds.Contains(id);

    public bool PlayInGameCutscene(string id, List<CutsceneBeat> beats, Action onFinished, bool oncePerRun = true)
    {
        if (beats == null || beats.Count == 0)
            return false;
        if (IsPlaying)
            return false;
        if (oncePerRun && !string.IsNullOrEmpty(id) && playedIds.Contains(id))
            return false;

        EnsureAssetsLoaded();
        if (cam == null) cam = Camera.main;
        if (cam != null)
        {
            camFocusCurrent = cam.transform.position;
            camOrthoCurrent = cam.orthographicSize;
        }

        if (!string.IsNullOrEmpty(id))
            playedIds.Add(id);

        if (OstrieGenerator.Instance != null)
        {
            OstrieGenerator.Instance.VelocityX = 0f;
            OstrieGenerator.Instance.AttackTimer = 0f;
        }

        mode = CutsceneMode.InGameCinematic;
        activeBeats = beats;
        beatIndex = 0;
        beatTypeTimer = 0f;
        beatVisibleChars = 0;
        letterbox = 0f;
        cinematicExiting = false;
        onCompleteCallback = onFinished;
        eHoldTimer = 0f;
        inputLockTimer = 0.25f;

        if (fx != null && boomClip != null)
            fx.PlayOneShot(boomClip, 0.55f);

        TriggerBeatStart(0);
        return true;
    }

    void TriggerBeatStart(int idx)
    {
        if (activeBeats == null || idx < 0 || idx >= activeBeats.Count)
            return;
        Action cb = activeBeats[idx].onBeatStart;
        activeBeats[idx].onBeatStart = null;
        if (cb != null) cb.Invoke();
    }

    // --- ГОТОВЫЕ КИНЕМАТОГРАФИЧЕСКИЕ КАТСЦЕНЫ БОССОВ ---

    public bool TryPlayVelvetCutscene(Transform knight, Action onFinished)
    {
        if (knight == null) return false;
        Transform player = OstrieGenerator.Instance != null ? OstrieGenerator.Instance.Player : null;

        var beats = new List<CutsceneBeat>
        {
            new CutsceneBeat
            {
                speaker = "СИР ВЕЛЬВЕТ",
                portraitKey = "velvet",
                text = "Именем Небесного Порядка ты приговорён, смерд. Ни один крестьянин не смеет поднимать сталь против золотой кирасы!",
                bannerTitle = "СИР ВЕЛЬВЕТ — ЭЛИТНЫЙ РЫЦАРЬ",
                focusTarget = knight,
                focusPos = knight.position + Vector3.up * 2.1f,
                zoomSize = 4.25f
            },
            new CutsceneBeat
            {
                speaker = "БОГДАН",
                portraitKey = "bogdan",
                text = "Много болтаешь для консервной банки. За репу ответишь.",
                focusTarget = player,
                focusPos = player != null ? player.position + Vector3.up * 1.3f : knight.position,
                zoomSize = 4.35f
            }
        };

        return PlayInGameCutscene("boss_velvet", beats, onFinished, true);
    }

    public bool TryPlayMegalodonCutscene(Vector3 deepFocusPos, int bossTier, Action onSpawnBossVisual, Action onFinished)
    {
        string tierTitle = BogdanBossScaling.FormatBossName("МЕГАЛОДОН", bossTier);
        var beats = new List<CutsceneBeat>
        {
            new CutsceneBeat
            {
                speaker = "ЗАТОПЛЕННАЯ ПУЧИНА",
                portraitKey = "none",
                text = "Вода внезапно холодеет. Из чёрной бездны доносится глухой хищный рык...",
                focusPos = deepFocusPos,
                zoomSize = 4.5f,
                onBeatStart = () =>
                {
                    if (fx != null && roarClip != null) fx.PlayOneShot(roarClip, 0.85f);
                    if (OstrieGenerator.Instance != null)
                        OstrieGenerator.Instance.SpawnWaterBubbles(deepFocusPos, 14);
                    if (BogdanHollowCombat.Instance != null)
                        BogdanHollowCombat.Instance.PublicStartShake(0.18f, 0.35f);
                }
            },
            new CutsceneBeat
            {
                speaker = "МЕГАЛОДОН",
                portraitKey = "megalodon",
                text = "Древний хозяин глубин поднимается на охоту!",
                bannerTitle = tierTitle,
                focusPos = deepFocusPos,
                zoomSize = 4.65f,
                onBeatStart = () =>
                {
                    if (onSpawnBossVisual != null) onSpawnBossVisual();
                    if (fx != null && roarClip != null) fx.PlayOneShot(roarClip, 0.9f);
                    if (BogdanHollowCombat.Instance != null)
                        BogdanHollowCombat.Instance.PublicStartShake(0.22f, 0.3f);
                }
            }
        };

        return PlayInGameCutscene("boss_megalodon", beats, onFinished, true);
    }

    public bool TryPlayDonDonCutscene(Vector3 deepFocusPos, int bossTier, Action onSpawnBossVisual, Action onFinished)
    {
        string tierTitle = BogdanBossScaling.FormatBossName("МЕГАЛОДОН ДОН-ДОН", bossTier);
        var beats = new List<CutsceneBeat>
        {
            new CutsceneBeat
            {
                speaker = "ТАБЛИЧКА ДРЕВНЕЙ ЛЕГЕНДЫ",
                portraitKey = "none",
                text = "Древние руны вспыхивают багровым золотом... Вода Пучины тяжелеет, а со дна поднимается сокрушительный рёв!",
                focusPos = deepFocusPos,
                zoomSize = 4.65f,
                onBeatStart = () =>
                {
                    if (fx != null && roarClip != null) fx.PlayOneShot(roarClip, 0.95f);
                    if (OstrieGenerator.Instance != null)
                        OstrieGenerator.Instance.SpawnWaterBubbles(deepFocusPos, 18);
                    if (BogdanHollowCombat.Instance != null)
                        BogdanHollowCombat.Instance.PublicStartShake(0.24f, 0.40f);
                }
            },
            new CutsceneBeat
            {
                speaker = "МЕГАЛОДОН ДОН-ДОН",
                portraitKey = "dondon",
                text = "Старший брат акулы пробудился от векового сна! Древняя легенда Пучины требует битвы!",
                bannerTitle = tierTitle,
                focusPos = deepFocusPos,
                zoomSize = 4.85f,
                onBeatStart = () =>
                {
                    if (onSpawnBossVisual != null) onSpawnBossVisual();
                    if (fx != null && roarClip != null) fx.PlayOneShot(roarClip, 1.0f);
                    if (BogdanHollowCombat.Instance != null)
                        BogdanHollowCombat.Instance.PublicStartShake(0.28f, 0.35f);
                }
            }
        };

        return PlayInGameCutscene("boss_megalodon_dondon", beats, onFinished, false);
    }

    public bool TryPlayPoseidonCutscene(Vector3 bossPos, int bossTier, Action onFinished)
    {
        Transform player = OstrieGenerator.Instance != null ? OstrieGenerator.Instance.Player : null;
        string tierTitle = BogdanBossScaling.FormatBossName("ПОСЕЙДОН", bossTier);

        var beats = new List<CutsceneBeat>
        {
            new CutsceneBeat
            {
                speaker = "ПОСЕЙДОН",
                portraitKey = "poseidon",
                text = "Ха! Крестьянин с деревянной палкой явился в мои владения? Глубины сотрут тебя в пыль вместе с твоим упрямством!",
                bannerTitle = tierTitle,
                focusPos = bossPos + Vector3.up * 2.2f,
                zoomSize = 4.35f
            },
            new CutsceneBeat
            {
                speaker = "БОГДАН",
                portraitKey = "bogdan",
                text = "У тебя трезубец — у меня остриё. Сейчас посмотрим, у кого железо крепче.",
                focusTarget = player,
                focusPos = player != null ? player.position + Vector3.up * 1.4f : bossPos,
                zoomSize = 4.4f
            }
        };

        return PlayInGameCutscene("boss_poseidon", beats, onFinished, true);
    }

    public bool TryPlayGodCutscene(Transform boss, int bossTier, Action onFinished)
    {
        if (boss == null) return false;
        Transform player = OstrieGenerator.Instance != null ? OstrieGenerator.Instance.Player : null;
        string tierTitle = BogdanBossScaling.FormatBossName("БОГ-АРХИТЕКТОР", bossTier);

        var beats = new List<CutsceneBeat>
        {
            new CutsceneBeat
            {
                speaker = "БОГ-АРХИТЕКТОР",
                portraitKey = "god",
                text = "Ты перебил двенадцать моих Апостолов и нарушил каждый закон этого мира. Неужели ты веришь, что смертный победит Творца?",
                bannerTitle = tierTitle,
                focusTarget = boss,
                focusPos = boss.position + Vector3.up * 2.8f,
                zoomSize = 4.35f
            },
            new CutsceneBeat
            {
                speaker = "БОГДАН",
                portraitKey = "bogdan",
                text = "Мне плевать на твои законы. Вы сожгли мой хутор — я пришёл закрыть долг.",
                focusTarget = player,
                focusPos = player != null ? player.position + Vector3.up * 1.3f : boss.position,
                zoomSize = 4.35f
            },
            new CutsceneBeat
            {
                speaker = "БОГ-АРХИТЕКТОР",
                portraitKey = "god",
                text = "Тогда узри истинную мощь Небес. Я сотру тебя из самой формулы бытия!",
                focusTarget = boss,
                focusPos = boss.position + Vector3.up * 2.8f,
                zoomSize = 4.5f
            }
        };

        return PlayInGameCutscene("boss_god", beats, onFinished, true);
    }

    public bool PlayRomanDuelCutscene(Vector3 romanPos, Action onSwapToBattle, Action onFinished)
    {
        var beats = new List<CutsceneBeat>
        {
            new CutsceneBeat
            {
                speaker = "БАРЫГА РОМЧИК",
                portraitKey = "roman",
                text = "Ах ты жмот, бесплатно захотел?! По прилавку моему палкой машешь?! Зря ты это, усатый — щас узнаешь, кто тут настоящий босс!",
                bannerTitle = "СЕКРЕТНЫЙ БОСС: БАРЫГА РОМЧИК",
                focusPos = romanPos + Vector3.up * 1.5f,
                zoomSize = 4.15f,
                onBeatStart = () =>
                {
                    if (onSwapToBattle != null) onSwapToBattle();
                    if (BogdanHollowCombat.Instance != null)
                        BogdanHollowCombat.Instance.PublicStartShake(0.18f, 0.28f);
                }
            }
        };

        return PlayInGameCutscene("secret_roman_duel", beats, onFinished, false);
    }

    // ---------------------------------------------------------
    // ОБНОВЛЕНИЕ КАТСЦЕН (УПРАВЛЕНИЕ СТРОГО НА [E], БЕЗ SPACE/ESC!)
    // ---------------------------------------------------------

    void Update()
    {
        if (mode == CutsceneMode.None)
            return;

        if (BogdanApocalypse.Instance != null && BogdanApocalypse.Instance.State == 6)
            return;

        float udt = Time.unscaledDeltaTime;
        if (inputLockTimer > 0f) inputLockTimer -= udt;

        bool ePressed = false;
        bool eHeld = false;

#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null)
        {
            ePressed = kb.eKey.wasPressedThisFrame;
            eHeld = kb.eKey.isPressed;
        }
#else
        ePressed = Input.GetKeyDown(KeyCode.E);
        eHeld = Input.GetKey(KeyCode.E);
#endif

        if (inputLockTimer > 0f)
        {
            ePressed = false;
            eHeld = false;
        }

        if (eHeld)
        {
            eHoldTimer += udt;
            if (eHoldTimer >= HoldSkipSeconds)
            {
                eHoldTimer = 0f;
                SkipEntireCutscene();
                return;
            }
        }
        else
        {
            eHoldTimer = Mathf.MoveTowards(eHoldTimer, 0f, udt * 3f);
        }

        if (mode == CutsceneMode.IntroSlideshow)
            UpdateIntroSlideshow(udt, ePressed);
        else if (mode == CutsceneMode.ShopIntroArt)
            UpdateShopIntroArt(udt, ePressed);
        else if (mode == CutsceneMode.InGameCinematic)
            UpdateInGameCinematic(udt, ePressed);
    }

    void SkipEntireCutscene()
    {
        if (mode == CutsceneMode.InGameCinematic && activeBeats != null)
        {
            for (int i = beatIndex; i < activeBeats.Count; i++)
                TriggerBeatStart(i);
        }
        FinishCurrentCutscene();
    }

    void UpdateIntroSlideshow(float dt, bool ePressed)
    {
        if (slideIndex < 0 || slideIndex >= introSlides.Length)
        {
            FinishCurrentCutscene();
            return;
        }

        slideTime += dt;
        string full = introSlides[slideIndex].text;
        int shown = Mathf.Min(full.Length, Mathf.FloorToInt(slideTime * 38f));

        if (!slideFadingOut)
        {
            slideFade = Mathf.MoveTowards(slideFade, 0f, dt * 2.2f);
            if (ePressed)
            {
                if (shown < full.Length)
                    slideTime = full.Length / 38f + 0.05f;
                else
                    slideFadingOut = true;
            }
        }
        else
        {
            slideFade = Mathf.MoveTowards(slideFade, 1f, dt * 2.5f);
            if (slideFade >= 0.99f)
            {
                slideIndex++;
                if (slideIndex >= introSlides.Length)
                {
                    FinishCurrentCutscene();
                    return;
                }
                slideTime = 0f;
                slideFadingOut = false;
            }
        }
    }

    void UpdateShopIntroArt(float dt, bool ePressed)
    {
        shopArtTime += dt;

        if (!shopFadingOut)
        {
            shopFade = Mathf.MoveTowards(shopFade, 0f, dt * 2.4f);
            if (shopLineIndex < 0 || shopLineIndex >= shopIntroLines.Length)
            {
                shopFadingOut = true;
                return;
            }

            string full = shopIntroLines[shopLineIndex].text;
            shopTypeTimer += dt * 42f;
            shopVisibleChars = Mathf.Min(full.Length, Mathf.FloorToInt(shopTypeTimer));

            if (ePressed)
            {
                if (shopVisibleChars < full.Length)
                {
                    shopTypeTimer = full.Length + 1f;
                    shopVisibleChars = full.Length;
                }
                else
                {
                    shopLineIndex++;
                    if (shopLineIndex >= shopIntroLines.Length)
                    {
                        shopFadingOut = true;
                    }
                    else
                    {
                        shopTypeTimer = 0f;
                        shopVisibleChars = 0;
                    }
                }
            }
        }
        else
        {
            shopFade = Mathf.MoveTowards(shopFade, 1f, dt * 2.6f);
            if (shopFade >= 0.99f)
                FinishCurrentCutscene();
        }
    }

    void UpdateInGameCinematic(float dt, bool ePressed)
    {
        if (cinematicExiting)
        {
            letterbox = Mathf.MoveTowards(letterbox, 0f, dt * 3.2f);
            if (letterbox <= 0.01f)
                FinishCurrentCutscene();
            return;
        }

        letterbox = Mathf.MoveTowards(letterbox, 1f, dt * 3.0f);

        if (activeBeats == null || beatIndex >= activeBeats.Count)
        {
            cinematicExiting = true;
            return;
        }

        CutsceneBeat beat = activeBeats[beatIndex];
        string full = beat.text ?? "";
        beatTypeTimer += dt * 42f;
        beatVisibleChars = Mathf.Min(full.Length, Mathf.FloorToInt(beatTypeTimer));

        if (ePressed)
        {
            if (beatVisibleChars < full.Length)
            {
                beatTypeTimer = full.Length + 1f;
                beatVisibleChars = full.Length;
            }
            else
            {
                beatIndex++;
                if (beatIndex >= activeBeats.Count)
                {
                    cinematicExiting = true;
                }
                else
                {
                    beatTypeTimer = 0f;
                    beatVisibleChars = 0;
                    TriggerBeatStart(beatIndex);
                }
            }
        }
    }

    void FinishCurrentCutscene()
    {
        Action cb = onCompleteCallback;
        mode = CutsceneMode.None;
        activeBeats = null;
        onCompleteCallback = null;
        letterbox = 0f;
        cinematicExiting = false;
        eHoldTimer = 0f;

        if (cam == null) cam = Camera.main;
        if (cam != null)
            cam.orthographicSize = baseOrthoSize;

        if (cb != null)
            cb.Invoke();
    }

    void LateUpdate()
    {
        if (mode != CutsceneMode.InGameCinematic)
            return;

        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        float dt = Time.unscaledDeltaTime;

        if (cinematicExiting || activeBeats == null || beatIndex >= activeBeats.Count)
        {
            camOrthoCurrent = Mathf.Lerp(camOrthoCurrent, baseOrthoSize, 1f - Mathf.Exp(-8f * dt));
            cam.orthographicSize = camOrthoCurrent;
            return;
        }

        CutsceneBeat beat = activeBeats[beatIndex];
        Vector3 desired = beat.focusTarget != null
            ? new Vector3(beat.focusTarget.position.x, beat.focusTarget.position.y + 1.5f, -10f)
            : new Vector3(beat.focusPos.x, beat.focusPos.y, -10f);

        camFocusCurrent = Vector3.Lerp(camFocusCurrent, desired, 1f - Mathf.Exp(-5.5f * dt));
        camOrthoCurrent = Mathf.Lerp(camOrthoCurrent, beat.zoomSize, 1f - Mathf.Exp(-5.5f * dt));

        cam.transform.position = new Vector3(camFocusCurrent.x, camFocusCurrent.y, -10f);
        cam.orthographicSize = camOrthoCurrent;
    }

    // ---------------------------------------------------------
    // ОТРИСОВКА КАТСЦЕН (OnGUI поверх HUD)
    // ---------------------------------------------------------

    void DrawTextureAspectFill(Rect bounds, Texture2D tex, float zoom, Vector2 pan)
    {
        if (tex == null)
        {
            BogdanUITheme.FillRect(bounds, new Color(0.05f, 0.05f, 0.08f, 1f));
            return;
        }

        float texAspect = (float)tex.width / Mathf.Max(1, tex.height);
        float screenAspect = bounds.width / Mathf.Max(1f, bounds.height);

        float drawW, drawH;
        if (screenAspect > texAspect)
        {
            drawW = bounds.width * zoom;
            drawH = drawW / texAspect;
        }
        else
        {
            drawH = bounds.height * zoom;
            drawW = drawH * texAspect;
        }

        float x = bounds.x + (bounds.width - drawW) * 0.5f + pan.x * bounds.width;
        float y = bounds.y + (bounds.height - drawH) * 0.5f + pan.y * bounds.height;

        Color prev = GUI.color;
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(x, y, drawW, drawH), tex, ScaleMode.StretchToFill);
        GUI.color = prev;
    }

    void DrawEControlHint()
    {
        float w = 310f;
        float h = eHoldTimer > 0.02f ? 38f : 30f;
        Rect r = new Rect(Screen.width - w - 16f, 14f, w, h);
        BogdanUITheme.DrawBadge(r);
        BogdanUITheme.DrawOutlinedText(
            new Rect(r.x, r.y + 2f, r.width, 24f),
            "[E] ДАЛЕЕ  •  УДЕРЖ. [E] ПРОПУСТИТЬ",
            10,
            new Color(0.95f, 0.88f, 0.68f),
            TextAnchor.MiddleCenter,
            true,
            false
        );

        if (eHoldTimer > 0.02f)
        {
            float frac = Mathf.Clamp01(eHoldTimer / HoldSkipSeconds);
            BogdanUITheme.DrawMiniBar(r.x + 12f, r.yMax - 9f, r.width - 24f, 5f, frac, new Color(1f, 0.82f, 0.34f, 1f));
        }
    }

    void OnGUI()
    {
        if (mode == CutsceneMode.None)
            return;

        int oldDepth = GUI.depth;
        Color oldColor = GUI.color;
        GUI.depth = -350;

        float w = Screen.width;
        float h = Screen.height;

        if (mode == CutsceneMode.IntroSlideshow)
        {
            BogdanUITheme.FillRect(new Rect(0f, 0f, w, h), Color.black);

            if (slideIndex >= 0 && slideIndex < introSlides.Length)
            {
                IntroSlide slide = introSlides[slideIndex];
                float kbProgress = Mathf.Clamp01(slideTime / 6.5f);
                float zoom = Mathf.Lerp(1.00f, 1.09f, kbProgress);
                Vector2 pan = slide.panDir * kbProgress;

                DrawTextureAspectFill(new Rect(0f, 0f, w, h), introTextures[slideIndex], zoom, pan);

                float barH = h * 0.08f;
                BogdanUITheme.FillRect(new Rect(0f, 0f, w, barH), new Color(0f, 0f, 0f, 0.92f));
                BogdanUITheme.FillRect(new Rect(0f, h - barH, w, barH), new Color(0f, 0f, 0f, 0.92f));

                float boxW = Mathf.Min(820f, w - 48f);
                float boxH = 124f;
                float bx = (w - boxW) * 0.5f;
                float by = h - barH - boxH - 12f;

                BogdanUITheme.DrawPanel(new Rect(bx, by, boxW, boxH));

                int shown = Mathf.Min(slide.text.Length, Mathf.FloorToInt(slideTime * 38f));
                string visibleText = slide.text.Substring(0, Mathf.Clamp(shown, 0, slide.text.Length));

                BogdanUITheme.DrawOutlinedText(
                    new Rect(bx + 22f, by + 16f, boxW - 44f, boxH - 46f),
                    visibleText,
                    16,
                    new Color(0.96f, 0.92f, 0.84f),
                    TextAnchor.MiddleCenter,
                    false,
                    true
                );

                BogdanUITheme.DrawOutlinedText(
                    new Rect(bx + 22f, by + boxH - 30f, boxW - 44f, 22f),
                    "СЛАЙД " + (slideIndex + 1) + " / " + introSlides.Length + "     [E] ДАЛЕЕ",
                    10,
                    new Color(0.78f, 0.74f, 0.62f),
                    TextAnchor.MiddleRight,
                    false,
                    false
                );

                if (slideFade > 0.005f)
                    BogdanUITheme.FillRect(new Rect(0f, 0f, w, h), new Color(0f, 0f, 0f, slideFade));
            }

            DrawEControlHint();
        }
        else if (mode == CutsceneMode.ShopIntroArt)
        {
            BogdanUITheme.FillRect(new Rect(0f, 0f, w, h), Color.black);

            float kb = Mathf.Clamp01(shopArtTime / 14f);
            float zoom = Mathf.Lerp(1.00f, 1.07f, kb);
            Vector2 pan = new Vector2(-0.02f * kb, 0.01f * kb);
            DrawTextureAspectFill(new Rect(0f, 0f, w, h), shopIntroArtTex, zoom, pan);

            float barH = h * 0.08f;
            BogdanUITheme.FillRect(new Rect(0f, 0f, w, barH), new Color(0f, 0f, 0f, 0.92f));
            BogdanUITheme.FillRect(new Rect(0f, h - barH, w, barH), new Color(0f, 0f, 0f, 0.92f));

            if (!shopFadingOut && shopLineIndex >= 0 && shopLineIndex < shopIntroLines.Length)
            {
                ShopIntroLine line = shopIntroLines[shopLineIndex];
                float boxW = Mathf.Min(800f, w - 44f);
                float boxH = 144f;
                float bx = (w - boxW) * 0.5f;
                float by = h - barH - boxH - 12f;

                BogdanUITheme.DrawPanel(new Rect(bx, by, boxW, boxH));

                Texture2D port = line.speaker == "БОГДАН" ? GetPortrait("bogdan") : GetPortrait("roman");
                float tx = bx + 20f;
                float tw = boxW - 40f;
                if (port != null)
                {
                    float pSize = 108f;
                    float px = bx + 18f;
                    float py = by + (boxH - pSize) * 0.5f;
                    BogdanUITheme.DrawBadge(new Rect(px - 4f, py - 4f, pSize + 8f, pSize + 8f));
                    GUI.color = Color.white;
                    GUI.DrawTexture(new Rect(px, py, pSize, pSize), port, ScaleMode.ScaleToFit);
                    tx = px + pSize + 20f;
                    tw = boxW - pSize - 56f;
                }

                BogdanUITheme.DrawOutlinedText(
                    new Rect(tx, by + 12f, tw, 26f),
                    line.speaker,
                    15,
                    new Color(1f, 0.86f, 0.48f),
                    TextAnchor.UpperLeft,
                    true,
                    false
                );

                string shown = line.text.Substring(0, Mathf.Clamp(shopVisibleChars, 0, line.text.Length));
                BogdanUITheme.DrawOutlinedText(
                    new Rect(tx, by + 42f, tw, 72f),
                    shown,
                    14,
                    new Color(0.95f, 0.92f, 0.86f),
                    TextAnchor.UpperLeft,
                    false,
                    true
                );

                BogdanUITheme.DrawOutlinedText(
                    new Rect(tx, by + boxH - 28f, tw, 20f),
                    "[E] ДАЛЕЕ",
                    10,
                    new Color(0.78f, 0.74f, 0.62f),
                    TextAnchor.LowerRight,
                    false,
                    false
                );
            }

            if (shopFade > 0.005f)
                BogdanUITheme.FillRect(new Rect(0f, 0f, w, h), new Color(0f, 0f, 0f, shopFade));

            DrawEControlHint();
        }
        else if (mode == CutsceneMode.InGameCinematic)
        {
            float barH = h * 0.12f * letterbox;
            if (barH > 0.5f)
            {
                BogdanUITheme.FillRect(new Rect(0f, 0f, w, barH), Color.black);
                BogdanUITheme.FillRect(new Rect(0f, h - barH, w, barH), Color.black);
            }

            if (!cinematicExiting && activeBeats != null && beatIndex >= 0 && beatIndex < activeBeats.Count)
            {
                CutsceneBeat beat = activeBeats[beatIndex];

                if (!string.IsNullOrEmpty(beat.bannerTitle))
                    BogdanUITheme.DrawNoticeBanner(beat.bannerTitle, 0.145f, new Color(1f, 0.84f, 0.46f));

                float boxW = Mathf.Min(780f, w - 44f);
                float boxH = 148f;
                float bx = (w - boxW) * 0.5f;
                float by = h - barH - boxH - 10f;
                by = Mathf.Max(barH + 10f, by);

                BogdanUITheme.DrawPanel(new Rect(bx, by, boxW, boxH));

                Texture2D port = GetPortrait(beat.portraitKey);
                float textX = bx + 20f;
                float textW = boxW - 40f;

                if (port != null)
                {
                    float pSize = 112f;
                    float px = bx + 18f;
                    float py = by + (boxH - pSize) * 0.5f;
                    BogdanUITheme.DrawBadge(new Rect(px - 4f, py - 4f, pSize + 8f, pSize + 8f));
                    GUI.color = Color.white;
                    GUI.DrawTexture(new Rect(px, py, pSize, pSize), port, ScaleMode.ScaleToFit);
                    textX = px + pSize + 20f;
                    textW = boxW - pSize - 56f;
                }

                BogdanUITheme.DrawOutlinedText(
                    new Rect(textX, by + 12f, textW, 26f),
                    beat.speaker ?? "",
                    15,
                    new Color(1f, 0.84f, 0.48f),
                    TextAnchor.UpperLeft,
                    true,
                    false
                );

                string full = beat.text ?? "";
                string shown = full.Substring(0, Mathf.Clamp(beatVisibleChars, 0, full.Length));
                BogdanUITheme.DrawOutlinedText(
                    new Rect(textX, by + 42f, textW, 74f),
                    shown,
                    14,
                    new Color(0.95f, 0.92f, 0.86f),
                    TextAnchor.UpperLeft,
                    false,
                    true
                );

                BogdanUITheme.DrawOutlinedText(
                    new Rect(textX, by + boxH - 28f, textW, 20f),
                    "[E] ДАЛЕЕ",
                    10,
                    new Color(0.75f, 0.71f, 0.62f),
                    TextAnchor.LowerRight,
                    false,
                    false
                );
            }

            DrawEControlHint();
        }

        GUI.color = oldColor;
        GUI.depth = oldDepth;
    }
}
