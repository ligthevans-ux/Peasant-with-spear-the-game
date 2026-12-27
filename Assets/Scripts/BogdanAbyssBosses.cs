using UnityEngine;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// Боссы локации «Затопленная Пучина»: Мегалодон и Посейдон.
/// Загружает спрайты через Resources.Load("DeadCellsArt/...") — тем же механизмом, что и остальные модули.
/// </summary>
[DefaultExecutionOrder(1460)]
public class BogdanAbyssBosses : MonoBehaviour
{
    public static BogdanAbyssBosses Instance { get; private set; }

    public const float AbyssY = 520f;
    public const float AbyssWaterTopY = 532.5f;
    public const float MegalodonMinX = 18f;
    public const float MegalodonMaxX = 46f;
    public const float PoseidonMinX = 56f;
    public const float PoseidonMaxX = 86f;

    OstrieGenerator game;
    BogdanExpansion expansion;
    BogdanAdventure adventure;
    BogdanApocalypse apocalypse;
    BogdanSaveRoom save;
    BogdanHollowCombat hollow;
    BogdanStoryAndZones story;

    Transform player;
    Transform body;
    Transform spear;

    Sprite pixel;
    Sprite spMegalodon;
    Sprite spPoseidon;
    Sprite spTrident;
    Sprite spGeyser;

    GUIStyle uiStyle;
    bool ready;

    // Прогресс в Пучине
    bool megalodonDefeated;
    bool poseidonDefeated;

    public bool MegalodonDefeated => megalodonDefeated;
    public bool PoseidonDefeated => poseidonDefeated;

    enum ActiveBoss { None, Megalodon, Poseidon }
    ActiveBoss activeBoss = ActiveBoss.None;

    // Барьер за ареной Мегалодона (открывается после победы)
    GameObject passageBarrier;

    // Общее состояние активного босса
    Transform bossRoot;
    SpriteRenderer bossSR;
    int bossHP;
    int bossMaxHP;
    bool bossSecondPhase;
    bool bossFacingRight = false;
    BogdanBossScaling.BossScaleInfo activeScale;
    float bossFlashTimer;
    float bossPhaseTime;
    float bossAttackCooldown;
    float prevPlayerAttack;
    bool hitThisPlayerSwing;

    // Собственные iFrames, вспышка и звук урона в Пучине (т.к. BogdanExpansion отключён в доп. зонах!)
    float abyssInvulnerable;
    float abyssHurtFlash;
    AudioSource fxSource;
    AudioClip hurtClip;

    public float AbyssInvulnerable => abyssInvulnerable;
    public bool HasActiveBoss => activeBoss != ActiveBoss.None;
    public string ActiveBossName => activeBoss == ActiveBoss.Megalodon
        ? "МЕГАЛОДОН"
        : (bossSecondPhase ? "ПОСЕЙДОН — II" : "ПОСЕЙДОН");
    public int ActiveBossHP => bossHP;
    public int ActiveBossMaxHP => bossMaxHP;
    public bool ActiveBossSecondPhase => bossSecondPhase;
    public bool ActiveBossWarning => attackStage == 1;
    public bool ActiveBossIsMegalodon => activeBoss == ActiveBoss.Megalodon;

    // Конечный автомат атак
    // Megalodon: 0=HorizontalCharge, 1=AmbushBite, 2=DiagonalSweep
    // Poseidon:  0=TridentLunge, 1=TridentFan, 2=Geysers, 3=WhirlpoolDoubleGeyser (Phase 2)
    int attackIndex;
    int currentAttack = -1;
    int attackStage; // 0=idle/move, 1=telegraph, 2=active, 3=recovery/window
    float stageTimer;
    Vector3 attackStartPos;
    Vector3 attackTargetPos;
    Vector3 attackVel;
    float bubbleEmitTimer;
    bool secondWaveQueued;
    float secondWaveTimer;

    // Снаряды и эффекты (все строго чистятся при смерти/выходе/загрузке)
    class TridentProj
    {
        public GameObject go;
        public Vector3 vel;
        public float life;
    }

    class GeyserHazard
    {
        public GameObject telegraphGo;
        public SpriteRenderer telegraphSR;
        public GameObject geyserGo;
        public SpriteRenderer geyserSR;
        public float x;
        public float telegraphTimer;
        public float activeTimer;
        public float maxActiveTimer;
        public bool active;
    }

    readonly List<TridentProj> tridents = new List<TridentProj>();
    readonly List<GeyserHazard> geysers = new List<GeyserHazard>();
    readonly List<GameObject> telegraphs = new List<GameObject>();

    // Уведомление победы/событий в Пучине
    string bannerText = "";
    float bannerTimer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (FindFirstObjectByType<BogdanAbyssBosses>() == null)
            new GameObject("BOGDAN - Abyss Bosses").AddComponent<BogdanAbyssBosses>();
    }

    void Awake()
    {
        Instance = this;
    }

    IEnumerator Start()
    {
        while (true)
        {
            game = OstrieGenerator.Instance != null ? OstrieGenerator.Instance : FindFirstObjectByType<OstrieGenerator>();
            expansion = BogdanExpansion.Instance != null ? BogdanExpansion.Instance : FindFirstObjectByType<BogdanExpansion>();
            adventure = BogdanAdventure.Instance != null ? BogdanAdventure.Instance : FindFirstObjectByType<BogdanAdventure>();
            apocalypse = BogdanApocalypse.Instance != null ? BogdanApocalypse.Instance : FindFirstObjectByType<BogdanApocalypse>();
            save = BogdanSaveRoom.Instance != null ? BogdanSaveRoom.Instance : FindFirstObjectByType<BogdanSaveRoom>();
            hollow = BogdanHollowCombat.Instance != null ? BogdanHollowCombat.Instance : FindFirstObjectByType<BogdanHollowCombat>();
            story = BogdanStoryAndZones.Instance != null ? BogdanStoryAndZones.Instance : FindFirstObjectByType<BogdanStoryAndZones>();

            if (game != null && expansion != null && adventure != null &&
                apocalypse != null && save != null && story != null &&
                apocalypse.Ready && game.Player != null)
                break;

            yield return null;
        }

        player = game.Player;
        body = game.Body;
        spear = game.Spear;

        CreatePixel();
        CreateAudio();
        LoadSprites();
        BuildPassageBarrier();

        ready = true;
    }

    void CreateAudio()
    {
        fxSource = gameObject.AddComponent<AudioSource>();
        fxSource.playOnAwake = false;
        fxSource.spatialBlend = 0f;
        fxSource.volume = 0.85f;

        int rate = 44100;
        float dur = 0.22f;
        int len = Mathf.CeilToInt(rate * dur);
        float[] data = new float[len];
        System.Random rng = new System.Random(1337);
        for (int i = 0; i < len; i++)
        {
            float t = (float)i / rate;
            float env = Mathf.Exp(-14f * t);
            float thud = Mathf.Sin(t * (165f - 90f * t) * 6.28318f) * 0.65f;
            float noise = ((float)rng.NextDouble() * 2f - 1f) * 0.35f;
            data[i] = (thud + noise) * env;
        }
        hurtClip = AudioClip.Create("AbyssHurtClip", len, 1, rate, false);
        hurtClip.SetData(data, 0);
    }

    void CreatePixel()
    {
        Texture2D tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.filterMode = FilterMode.Point;
        tex.Apply();
        pixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
    }

    Texture2D LoadTex(string name)
    {
        Texture2D tex = Resources.Load<Texture2D>("DeadCellsArt/" + name);
        if (tex != null) return tex;
        Sprite sp = Resources.Load<Sprite>("DeadCellsArt/" + name);
        return sp != null ? sp.texture : null;
    }

    Sprite LoadArt(string name, float targetWorldHeight, Vector2 pivot)
    {
        Texture2D tex = LoadTex(name);
        if (tex == null)
        {
            Debug.LogWarning("[AbyssBosses] Не найден спрайт Resources/DeadCellsArt/" + name + " — используется fallback.");
            return pixel;
        }

        float ppu = Mathf.Max(16f, tex.height / targetWorldHeight);
        return Sprite.Create(
            tex,
            new Rect(0f, 0f, tex.width, tex.height),
            pivot,
            ppu,
            0,
            SpriteMeshType.FullRect
        );
    }

    void LoadSprites()
    {
        // Все 4 боевых спрайта грузятся из Assets/Scripts/Resources/DeadCellsArt/
        spMegalodon = LoadArt("megalodon", 3.4f, new Vector2(0.5f, 0.5f));
        spPoseidon = LoadArt("poseidon", 4.6f, new Vector2(0.5f, 0.05f));
        spTrident = LoadArt("proj_trident", 1.35f, new Vector2(0.5f, 0.5f));
        spGeyser = LoadArt("proj_geyser", 8.2f, new Vector2(0.5f, 0.03f));
    }

    void BuildPassageBarrier()
    {
        passageBarrier = new GameObject("Abyss Megalodon Barrier");
        passageBarrier.transform.position = new Vector3(MegalodonMaxX + 0.35f, AbyssY + 6.5f, 0f);
        passageBarrier.transform.localScale = new Vector3(0.45f, 13f, 1f);
        SpriteRenderer sr = passageBarrier.AddComponent<SpriteRenderer>();
        sr.sprite = pixel;
        sr.color = new Color(0.28f, 0.85f, 0.96f, 0.42f);
        sr.sortingOrder = 21;
        passageBarrier.SetActive(false);
    }

    // ---------------------------------------------------------
    // ПУБЛИЧНЫЕ ХУКИ ДЛЯ BogdanStoryAndZones / BogdanHollowCombat / BogdanGifts
    // ---------------------------------------------------------

    public void OnEnterAbyss()
    {
        CleanupActiveEncounter(true);
        abyssInvulnerable = 0.35f;
        abyssHurtFlash = 0f;
        if (expansion != null)
            expansion.Invulnerable = 0f;
        if (passageBarrier != null)
            passageBarrier.SetActive(!megalodonDefeated);
    }

    public void CleanupActiveEncounter(bool destroyBoss)
    {
        ClearTelegraphs();
        ClearTridents();
        ClearGeysers();

        secondWaveQueued = false;
        secondWaveTimer = 0f;
        currentAttack = -1;
        attackStage = 0;
        stageTimer = 0f;
        abyssInvulnerable = 0f;
        abyssHurtFlash = 0f;

        if (body != null && !body.gameObject.activeSelf)
            body.gameObject.SetActive(true);

        if (destroyBoss)
        {
            if (bossRoot != null)
                Destroy(bossRoot.gameObject);
            bossRoot = null;
            bossSR = null;
            activeBoss = ActiveBoss.None;
            bossHP = 0;
            bossMaxHP = 0;
            bossSecondPhase = false;
        }

        if (passageBarrier != null)
            passageBarrier.SetActive(BogdanStoryAndZones.IsInAbyss && !megalodonDefeated);
    }

    public void GetPlayerXBounds(out float minX, out float maxX)
    {
        if (activeBoss == ActiveBoss.Megalodon)
        {
            minX = MegalodonMinX;
            maxX = MegalodonMaxX;
            return;
        }

        if (activeBoss == ActiveBoss.Poseidon)
        {
            minX = PoseidonMinX;
            maxX = PoseidonMaxX;
            return;
        }

        minX = -4f;
        maxX = megalodonDefeated ? 88f : MegalodonMaxX;
    }

    public bool TryDamageFromPlayer(Vector3 hitCenter, float reachX, float reachY, int damage, out Vector3 hitPoint)
    {
        hitPoint = Vector3.zero;
        if (activeBoss == ActiveBoss.None || bossRoot == null || bossHP <= 0)
            return false;

        GetBossHurtbox(out Vector3 center, out float halfW, out float halfH);
        if (Mathf.Abs(center.x - hitCenter.x) <= reachX + halfW &&
            Mathf.Abs(center.y - hitCenter.y) <= reachY + halfH)
        {
            hitPoint = center;
            ApplyDamageToActiveBoss(damage, false);
            return true;
        }
        return false;
    }

    public bool TryDamageFromPoint(Vector3 pos, float radiusX, float radiusY, int damage)
    {
        if (activeBoss == ActiveBoss.None || bossRoot == null || bossHP <= 0)
            return false;

        GetBossHurtbox(out Vector3 center, out float halfW, out float halfH);
        if (Mathf.Abs(center.x - pos.x) <= radiusX + halfW &&
            Mathf.Abs(center.y - pos.y) <= radiusY + halfH)
        {
            if (damage > 0)
                ApplyDamageToActiveBoss(damage, false);
            return true;
        }
        return false;
    }

    void GetBossHurtbox(out Vector3 center, out float halfW, out float halfH)
    {
        if (activeBoss == ActiveBoss.Megalodon)
        {
            // megalodon.png: 2688x1512 @ height 3.4 -> width ~6.04, честный хитбокс по корпусу/челюстям
            center = bossRoot.position;
            halfW = 2.45f;
            halfH = 1.05f;
        }
        else
        {
            // poseidon.png: 2048x2048 @ height 4.6, pivot bottom (0.5, 0.05) -> центр торса +2.0
            center = bossRoot.position + Vector3.up * 2.0f;
            halfW = 1.35f;
            halfH = 1.85f;
        }
    }

    void GetBossContactHitbox(out Vector3 center, out float halfW, out float halfH)
    {
        if (activeBoss == ActiveBoss.Megalodon)
        {
            center = bossRoot.position;
            float zAngle = Mathf.Abs(Mathf.DeltaAngle(0f, bossRoot.eulerAngles.z));
            if (zAngle > 45f)
            {
                // Во время вертикального укуса снизу вверх разворачиваем хитбокс по вертикали спрайта
                halfW = 1.05f;
                halfH = 2.05f;
            }
            else
            {
                halfW = 2.10f;
                halfH = 0.88f;
            }
        }
        else
        {
            float lungeBonusX = (currentAttack == 0 && attackStage == 2) ? (bossFacingRight ? 1.05f : -1.05f) : 0f;
            float extraW = (currentAttack == 0 && attackStage == 2) ? 0.85f : ((currentAttack == 3 && attackStage == 2) ? 0.70f : 0f);
            center = bossRoot.position + new Vector3(lungeBonusX, 1.8f, 0f);
            halfW = 1.00f + extraW;
            halfH = 1.55f;
        }
    }

    // ---------------------------------------------------------
    // СПАВН БОССОВ
    // ---------------------------------------------------------

    void StartMegalodon()
    {
        CleanupActiveEncounter(true);

        activeScale = BogdanBossScaling.GetBossScale();
        activeBoss = ActiveBoss.Megalodon;
        bossMaxHP = BogdanBossScaling.ScaleHP(28, activeScale);
        bossHP = bossMaxHP;
        bossSecondPhase = false;
        bossFacingRight = false;
        bossPhaseTime = 0f;
        bossAttackCooldown = 1.0f * activeScale.cooldownMult;
        attackIndex = 0;
        currentAttack = -1;
        attackStage = 0;

        GameObject go = new GameObject("Boss Megalodon");
        go.transform.position = new Vector3(41f, AbyssY + 4.8f, 0f);
        bossRoot = go.transform;

        bossSR = go.AddComponent<SpriteRenderer>();
        bossSR.sprite = spMegalodon != null ? spMegalodon : pixel;
        bossSR.sortingOrder = 24;
        if (spMegalodon == pixel)
        {
            go.transform.localScale = new Vector3(5.2f, 2.2f, 1f);
            bossSR.color = new Color(0.25f, 0.42f, 0.52f, 1f);
        }
        bossSR.flipX = true;

        if (passageBarrier != null)
            passageBarrier.SetActive(true);

        ShowBanner("МЕГАЛОДОН — ХОЗЯИН ГЛУБИН", 2.6f);
    }

    void StartPoseidon()
    {
        CleanupActiveEncounter(true);

        activeScale = BogdanBossScaling.GetBossScale();
        activeBoss = ActiveBoss.Poseidon;
        bossMaxHP = BogdanBossScaling.ScaleHP(42, activeScale);
        bossHP = bossMaxHP;
        bossSecondPhase = false;
        bossFacingRight = false;
        bossPhaseTime = 0f;
        bossAttackCooldown = 1.1f * activeScale.cooldownMult;
        attackIndex = 0;
        currentAttack = -1;
        attackStage = 0;

        GameObject go = new GameObject("Boss Poseidon");
        go.transform.position = new Vector3(78f, AbyssY, 0f);
        bossRoot = go.transform;

        bossSR = go.AddComponent<SpriteRenderer>();
        bossSR.sprite = spPoseidon != null ? spPoseidon : pixel;
        bossSR.sortingOrder = 24;
        if (spPoseidon == pixel)
        {
            go.transform.localScale = new Vector3(2.2f, 4.2f, 1f);
            bossSR.color = new Color(0.32f, 0.68f, 0.85f, 1f);
        }
        bossSR.flipX = true;

        ShowBanner("ПОСЕЙДОН — ВЛАДЫКА ЗАТОПЛЕННОЙ ПУЧИНЫ", 2.8f);
    }

    // ---------------------------------------------------------
    // ГЛАВНЫЙ ЦИКЛ
    // ---------------------------------------------------------

    void Update()
    {
        if (!ready || player == null || game == null)
            return;

        if (bannerTimer > 0f)
            bannerTimer -= Time.unscaledDeltaTime;

        int state = apocalypse != null ? apocalypse.State : 2;

        // Строго уважаем паузу (state == 6) и hitstop
        if (state == 6 || Time.timeScale <= 0f)
            return;

        // Если вышли из Затопленной Пучины или в меню/синей комнате — полностью чистим сцену босса
        bool inAbyss = BogdanStoryAndZones.IsInAbyss && state == 2 && (save == null || !save.Inside);
        if (!inAbyss)
        {
            if (activeBoss != ActiveBoss.None || tridents.Count > 0 || geysers.Count > 0 || telegraphs.Count > 0)
                CleanupActiveEncounter(true);
            return;
        }

        if (BogdanStoryAndZones.IsInDialogue || BogdanCutscenes.IsPlaying)
            return;

        float dt = Time.deltaTime;
        abyssInvulnerable = Mathf.Max(0f, abyssInvulnerable - dt);
        abyssHurtFlash = Mathf.MoveTowards(abyssHurtFlash, 0f, Time.unscaledDeltaTime * 1.6f);

        // Держим expansion.Invulnerable = 0 в Пучине, чтобы его не заморозило от рывка/телепорта
        if (expansion != null && !expansion.enabled && expansion.Invulnerable > 0f)
            expansion.Invulnerable = 0f;

        // Мигание тела Богдана во время кадров неуязвимости в Пучине
        if (body != null)
        {
            bool showBody = abyssInvulnerable <= 0f || Mathf.Sin(Time.time * 38f) > -0.2f;
            if (body.gameObject.activeSelf != showBody)
                body.gameObject.SetActive(showBody);
        }

        if (passageBarrier != null && passageBarrier.activeSelf)
        {
            SpriteRenderer bsr = passageBarrier.GetComponent<SpriteRenderer>();
            if (bsr != null)
            {
                float pulse = 0.32f + 0.16f * Mathf.Sin(Time.time * 5f);
                bsr.color = new Color(0.28f, 0.85f, 0.96f, pulse);
            }
        }

        // Триггеры начала боёв по позиции в Пучине (с кинематографическими катсценами 1 раз за забег)
        if (activeBoss == ActiveBoss.None)
        {
            if (!megalodonDefeated && player.position.x >= 20f)
            {
                var sc = BogdanBossScaling.GetBossScale();
                if (BogdanCutscenes.Instance != null &&
                    BogdanCutscenes.Instance.TryPlayMegalodonCutscene(
                        new Vector3(38f, AbyssY + 5.2f, 0f),
                        sc.tier,
                        StartMegalodon,
                        null))
                {
                    return;
                }
                StartMegalodon();
            }
            else if (megalodonDefeated && !poseidonDefeated && player.position.x >= 59f)
            {
                StartPoseidon();
                if (BogdanCutscenes.Instance != null && bossRoot != null)
                    BogdanCutscenes.Instance.TryPlayPoseidonCutscene(bossRoot.position, activeScale.tier, null);
            }
            return;
        }

        if (bossRoot == null || bossSR == null)
        {
            CleanupActiveEncounter(true);
            return;
        }

        bossPhaseTime += dt;
        bossFlashTimer = Mathf.Max(0f, bossFlashTimer - dt);

        if (activeBoss == ActiveBoss.Megalodon)
            UpdateMegalodon(dt);
        else if (activeBoss == ActiveBoss.Poseidon)
            UpdatePoseidon(dt);

        if (activeBoss == ActiveBoss.None)
            return;

        UpdateTridents(dt);
        UpdateGeysers(dt);
        CheckPlayerMeleeHit();
        CheckBossContactDamage();
        UpdateBossTint();
    }

    // ---------------------------------------------------------
    // ИИ МЕГАЛОДОНА (3 АТАКИ С ТЕЛЕГРАФАМИ 0.55–0.60 С)
    // ---------------------------------------------------------

    void UpdateMegalodon(float dt)
    {
        if (currentAttack == -1)
        {
            // Спокойное патрулирование и выбор следующей атаки
            float targetX = player.position.x < (MegalodonMinX + MegalodonMaxX) * 0.5f ? MegalodonMaxX - 4f : MegalodonMinX + 4f;
            float targetY = Mathf.Clamp(player.position.y + 1.4f, AbyssY + 2.2f, AbyssY + 9.5f);
            Vector3 p = bossRoot.position;
            p.x = Mathf.MoveTowards(p.x, targetX, 6.5f * dt);
            p.y = Mathf.MoveTowards(p.y, targetY + Mathf.Sin(bossPhaseTime * 2.5f) * 0.6f, 4.5f * dt);
            bossRoot.position = p;
            bossRoot.rotation = Quaternion.Lerp(bossRoot.rotation, Quaternion.identity, dt * 8f);

            bossFacingRight = player.position.x >= p.x;
            bossSR.flipX = !bossFacingRight;

            bossAttackCooldown -= dt;
            if (bossAttackCooldown <= 0f)
            {
                StartMegalodonAttack(attackIndex % 3);
                attackIndex++;
            }
            return;
        }

        if (currentAttack == 0)
        {
            // АТАКА 1: Горизонтальный таран (телеграф 0.55с -> рывок)
            if (attackStage == 1)
            {
                bossRoot.position = Vector3.MoveTowards(bossRoot.position, attackStartPos, 18f * dt);
                bossRoot.rotation = Quaternion.identity;
                stageTimer -= dt;
                PulseTelegraphs(new Color(1f, 0.2f, 0.2f, 0.72f));

                if (stageTimer <= 0f)
                {
                    ClearTelegraphs();
                    attackStage = 2;
                    stageTimer = 1.45f;
                    game.SpawnWaterBubbles(bossRoot.position, 6);
                }
            }
            else if (attackStage == 2)
            {
                bossRoot.position += attackVel * dt;
                EmitTrailBubbles(dt, 0.055f);
                stageTimer -= dt;

                bool reached = (attackVel.x > 0f && bossRoot.position.x >= attackTargetPos.x) ||
                               (attackVel.x < 0f && bossRoot.position.x <= attackTargetPos.x);
                if (reached || stageTimer <= 0f)
                {
                    currentAttack = -1;
                    attackStage = 0;
                    bossAttackCooldown = 0.85f * activeScale.cooldownMult;
                }
            }
        }
        else if (currentAttack == 1)
        {
            // АТАКА 2: Бросок снизу вверх с укусом (телеграф снизу 0.60с -> вылет вверх)
            if (attackStage == 1)
            {
                bossRoot.position = Vector3.MoveTowards(bossRoot.position, attackStartPos, 24f * dt);
                stageTimer -= dt;
                PulseTelegraphs(new Color(1f, 0.22f, 0.28f, 0.62f));
                EmitTrailBubbles(dt, 0.08f, new Vector3(attackStartPos.x, AbyssY + 0.2f, 0f));

                if (stageTimer <= 0f)
                {
                    ClearTelegraphs();
                    attackStage = 2;
                    attackVel = new Vector3(0f, 18.8f, 0f);
                    bossRoot.rotation = Quaternion.Euler(0f, 0f, bossFacingRight ? 74f : -74f);
                    game.SpawnWaterBubbles(new Vector3(attackStartPos.x, AbyssY + 0.4f, 0f), 8);
                }
            }
            else if (attackStage == 2)
            {
                attackVel.y -= 25f * dt;
                bossRoot.position += attackVel * dt;
                EmitTrailBubbles(dt, 0.05f);

                float angle = Mathf.Clamp(attackVel.y * 4.2f, -65f, 74f);
                bossRoot.rotation = Quaternion.Euler(0f, 0f, bossFacingRight ? angle : -angle);

                if (attackVel.y < 0f && bossRoot.position.y <= AbyssY + 3.6f)
                {
                    Vector3 p = bossRoot.position;
                    p.y = AbyssY + 3.6f;
                    bossRoot.position = p;
                    bossRoot.rotation = Quaternion.identity;
                    currentAttack = -1;
                    attackStage = 0;
                    bossAttackCooldown = 0.95f * activeScale.cooldownMult;
                }
            }
        }
        else if (currentAttack == 2)
        {
            // АТАКА 3: Диагональный проход + пауза-разворот (окно для атак копьём)
            if (attackStage == 1)
            {
                bossRoot.position = Vector3.MoveTowards(bossRoot.position, attackStartPos, 20f * dt);
                stageTimer -= dt;
                PulseTelegraphs(new Color(1f, 0.28f, 0.2f, 0.72f));

                if (stageTimer <= 0f)
                {
                    ClearTelegraphs();
                    attackStage = 2;
                    Vector3 dir = (attackTargetPos - bossRoot.position).normalized;
                    attackVel = dir * 16.8f;
                    float tiltDeg = Mathf.Atan2(dir.y, Mathf.Abs(dir.x)) * Mathf.Rad2Deg;
                    bossRoot.rotation = Quaternion.Euler(0f, 0f, bossFacingRight ? tiltDeg : -tiltDeg);
                    stageTimer = 1.6f;
                    game.SpawnWaterBubbles(bossRoot.position, 6);
                }
            }
            else if (attackStage == 2)
            {
                bossRoot.position += attackVel * dt;
                EmitTrailBubbles(dt, 0.06f);
                stageTimer -= dt;

                if (Vector3.Distance(bossRoot.position, attackTargetPos) < 1.1f || stageTimer <= 0f)
                {
                    // Переходим в окно уязвимости / разворота (1.35 сек)
                    attackStage = 3;
                    stageTimer = 1.35f;
                    bossFacingRight = !bossFacingRight;
                    bossSR.flipX = !bossFacingRight;
                }
            }
            else if (attackStage == 3)
            {
                bossRoot.rotation = Quaternion.Lerp(bossRoot.rotation, Quaternion.identity, dt * 8f);
                Vector3 p = bossRoot.position;
                p.y = Mathf.Lerp(p.y, AbyssY + 3.4f + Mathf.Sin(bossPhaseTime * 4f) * 0.35f, dt * 4f);
                bossRoot.position = p;
                stageTimer -= dt;

                if (stageTimer <= 0f)
                {
                    currentAttack = -1;
                    attackStage = 0;
                    bossAttackCooldown = 0.65f * activeScale.cooldownMult;
                }
            }
        }
    }

    void StartMegalodonAttack(int type)
    {
        ClearTelegraphs();
        currentAttack = type;
        attackStage = 1;

        if (type == 0)
        {
            bool fromLeft = bossRoot.position.x < (MegalodonMinX + MegalodonMaxX) * 0.5f;
            float y = Mathf.Clamp(player.position.y + 1.1f, AbyssY + 1.8f, AbyssY + 9.6f);
            attackStartPos = new Vector3(fromLeft ? MegalodonMinX + 2.2f : MegalodonMaxX - 2.2f, y, 0f);
            attackTargetPos = new Vector3(fromLeft ? MegalodonMaxX - 2.2f : MegalodonMinX + 2.2f, y, 0f);
            bossFacingRight = fromLeft;
            bossSR.flipX = !bossFacingRight;
            attackVel = new Vector3(fromLeft ? 19.5f : -19.5f, 0f, 0f);
            stageTimer = BogdanBossScaling.ScaleTelegraph(0.55f, activeScale);

            SpawnTelegraphLine(attackStartPos, attackTargetPos, 0.42f, new Color(1f, 0.18f, 0.18f, 0.65f));
        }
        else if (type == 1)
        {
            float tx = Mathf.Clamp(player.position.x, MegalodonMinX + 3f, MegalodonMaxX - 3f);
            attackStartPos = new Vector3(tx, AbyssY - 1.4f, 0f);
            attackTargetPos = new Vector3(tx, AbyssY + 10.2f, 0f);
            bossFacingRight = player.position.x >= bossRoot.position.x;
            bossSR.flipX = !bossFacingRight;
            stageTimer = BogdanBossScaling.ScaleTelegraph(0.60f, activeScale);

            SpawnTelegraphRect(new Vector3(tx, AbyssY + 4.8f, 0f), new Vector2(2.6f, 9.8f), new Color(1f, 0.18f, 0.24f, 0.38f));
        }
        else
        {
            bool fromLeft = bossRoot.position.x < (MegalodonMinX + MegalodonMaxX) * 0.5f;
            attackStartPos = new Vector3(fromLeft ? MegalodonMinX + 2.5f : MegalodonMaxX - 2.5f, AbyssY + 9.4f, 0f);
            attackTargetPos = new Vector3(fromLeft ? MegalodonMaxX - 3.5f : MegalodonMinX + 3.5f, AbyssY + 2.6f, 0f);
            bossFacingRight = fromLeft;
            bossSR.flipX = !bossFacingRight;
            stageTimer = BogdanBossScaling.ScaleTelegraph(0.55f, activeScale);

            SpawnTelegraphLine(attackStartPos, attackTargetPos, 0.36f, new Color(1f, 0.28f, 0.18f, 0.62f));
        }
    }

    // ---------------------------------------------------------
    // ИИ ПОСЕЙДОНА (2 ФАЗЫ, ВЫПАД, ВЕЕР ТРЕЗУБЦЕВ, ГЕЙЗЕРЫ, ВОДОВОРОТ)
    // ---------------------------------------------------------

    void UpdatePoseidon(float dt)
    {
        // Отложенная вторая волна гейзеров во 2-й фазе
        if (secondWaveQueued)
        {
            secondWaveTimer -= dt;
            if (secondWaveTimer <= 0f)
            {
                secondWaveQueued = false;
                SpawnGeyserWave(3, 1.8f);
            }
        }

        if (currentAttack == -1)
        {
            float dx = player.position.x - bossRoot.position.x;
            bossFacingRight = dx >= 0f;
            bossSR.flipX = !bossFacingRight;

            Vector3 p = bossRoot.position;
            float idealDist = bossSecondPhase ? 6.5f : 8.0f;
            float moveSpeed = bossSecondPhase ? 4.4f : 3.0f;
            if (Mathf.Abs(dx) > idealDist)
                p.x += Mathf.Sign(dx) * moveSpeed * dt;
            else if (Mathf.Abs(dx) < 3.4f)
                p.x -= Mathf.Sign(dx) * (moveSpeed * 0.8f) * dt;

            p.x = Mathf.Clamp(p.x, PoseidonMinX + 2f, PoseidonMaxX - 2f);
            p.y = AbyssY + Mathf.Sin(bossPhaseTime * 2.2f) * 0.14f;
            bossRoot.position = p;
            bossRoot.rotation = Quaternion.Lerp(bossRoot.rotation, Quaternion.identity, dt * 8f);

            bossAttackCooldown -= dt;
            if (bossAttackCooldown <= 0f)
            {
                int count = bossSecondPhase ? 4 : 3;
                StartPoseidonAttack(attackIndex % count);
                attackIndex++;
            }
            return;
        }

        float phaseSpeedMult = bossSecondPhase ? 1.25f : 1.0f;

        if (currentAttack == 0)
        {
            // АТАКА 1: Быстрый выпад трезубцем (замах 0.50с -> выпад)
            if (attackStage == 1)
            {
                bossFacingRight = player.position.x >= bossRoot.position.x;
                bossSR.flipX = !bossFacingRight;
                bossRoot.rotation = Quaternion.Euler(0f, 0f, bossFacingRight ? 12f : -12f);
                stageTimer -= dt;
                PulseTelegraphs(new Color(0.35f, 0.92f, 1f, 0.72f));

                if (stageTimer <= 0f)
                {
                    ClearTelegraphs();
                    attackStage = 2;
                    stageTimer = 0.36f;
                    float dir = bossFacingRight ? 1f : -1f;
                    attackVel = new Vector3(dir * 18.5f * phaseSpeedMult, 0f, 0f);
                    bossRoot.rotation = Quaternion.Euler(0f, 0f, bossFacingRight ? -10f : 10f);
                    game.SpawnWaterBubbles(bossRoot.position + Vector3.up * 1.8f, 7);
                }
            }
            else if (attackStage == 2)
            {
                Vector3 p = bossRoot.position + attackVel * dt;
                p.x = Mathf.Clamp(p.x, PoseidonMinX + 1.8f, PoseidonMaxX - 1.8f);
                bossRoot.position = p;
                EmitTrailBubbles(dt, 0.045f, p + Vector3.up * 1.6f);
                stageTimer -= dt;

                if (stageTimer <= 0f)
                {
                    bossRoot.rotation = Quaternion.identity;
                    currentAttack = -1;
                    attackStage = 0;
                    bossAttackCooldown = (bossSecondPhase ? 0.75f : 1.1f) * activeScale.cooldownMult;
                }
            }
        }
        else if (currentAttack == 1)
        {
            // АТАКА 2: Веерный бросок 3 снарядов proj_trident (телеграф 0.52с)
            if (attackStage == 1)
            {
                bossFacingRight = player.position.x >= bossRoot.position.x;
                bossSR.flipX = !bossFacingRight;
                stageTimer -= dt;
                PulseTelegraphs(new Color(0.45f, 0.96f, 1f, 0.68f));

                if (stageTimer <= 0f)
                {
                    ClearTelegraphs();
                    Vector3 origin = bossRoot.position + new Vector3(bossFacingRight ? 1.2f : -1.2f, 2.2f, 0f);
                    Vector3 toPlayer = ((player.position + Vector3.up * 1.0f) - origin).normalized;
                    if (toPlayer.sqrMagnitude < 0.01f)
                        toPlayer = bossFacingRight ? Vector3.right : Vector3.left;

                    float speed = bossSecondPhase ? 13.6f : 11.4f;
                    float[] spread = { -18f, 0f, 18f };
                    for (int i = 0; i < spread.Length; i++)
                    {
                        Vector3 dir = Quaternion.Euler(0f, 0f, spread[i]) * toPlayer;
                        SpawnTrident(origin, dir * speed);
                    }

                    game.SpawnWaterBubbles(origin, 6);
                    currentAttack = -1;
                    attackStage = 0;
                    bossAttackCooldown = (bossSecondPhase ? 0.85f : 1.25f) * activeScale.cooldownMult;
                }
            }
        }
        else if (currentAttack == 2)
        {
            // АТАКА 3: Призыв 3–4 вертикальных гейзеров proj_geyser (телеграф столбов 0.60с)
            if (attackStage == 1)
            {
                stageTimer -= dt;
                if (stageTimer <= 0f)
                {
                    SpawnGeyserWave(bossSecondPhase ? 4 : 3, 0f);
                    currentAttack = -1;
                    attackStage = 0;
                    bossAttackCooldown = (bossSecondPhase ? 1.0f : 1.4f) * activeScale.cooldownMult;
                }
            }
        }
        else if (currentAttack == 3)
        {
            // АТАКА 4 (2-я фаза): Рывок-водоворот по арене + двойная серия гейзеров
            if (attackStage == 1)
            {
                stageTimer -= dt;
                PulseTelegraphs(new Color(0.28f, 0.92f, 1f, 0.78f));
                EmitTrailBubbles(dt, 0.05f, bossRoot.position + Vector3.up * 1.8f);

                if (stageTimer <= 0f)
                {
                    ClearTelegraphs();
                    attackStage = 2;
                    stageTimer = 0.85f;
                    bool goRight = bossRoot.position.x < (PoseidonMinX + PoseidonMaxX) * 0.5f;
                    bossFacingRight = goRight;
                    bossSR.flipX = !bossFacingRight;
                    attackVel = new Vector3(goRight ? 22f : -22f, 0f, 0f);
                    game.SpawnWaterBubbles(bossRoot.position + Vector3.up * 2.0f, 10);
                }
            }
            else if (attackStage == 2)
            {
                Vector3 p = bossRoot.position + attackVel * dt;
                p.x = Mathf.Clamp(p.x, PoseidonMinX + 2f, PoseidonMaxX - 2f);
                p.y = AbyssY + 0.5f + Mathf.Sin(bossPhaseTime * 22f) * 0.3f;
                bossRoot.position = p;
                bossRoot.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(bossPhaseTime * 28f) * 18f);
                EmitTrailBubbles(dt, 0.035f, p + Vector3.up * 1.8f);
                stageTimer -= dt;

                bool atEdge = (attackVel.x > 0f && p.x >= PoseidonMaxX - 2.2f) ||
                              (attackVel.x < 0f && p.x <= PoseidonMinX + 2.2f);
                if (atEdge || stageTimer <= 0f)
                {
                    bossRoot.rotation = Quaternion.identity;
                    // Двойная серия гейзеров сразу после водоворота
                    SpawnGeyserWave(3, 0f);
                    secondWaveQueued = true;
                    secondWaveTimer = 0.78f;

                    currentAttack = -1;
                    attackStage = 0;
                    bossAttackCooldown = 1.25f * activeScale.cooldownMult;
                }
            }
        }
    }

    void StartPoseidonAttack(int type)
    {
        ClearTelegraphs();
        currentAttack = type;
        attackStage = 1;

        if (type == 0)
        {
            bossFacingRight = player.position.x >= bossRoot.position.x;
            bossSR.flipX = !bossFacingRight;
            stageTimer = BogdanBossScaling.ScaleTelegraph(0.50f, activeScale);
            float dir = bossFacingRight ? 1f : -1f;
            Vector3 from = bossRoot.position + Vector3.up * 1.9f;
            Vector3 to = from + new Vector3(dir * 9.5f, 0f, 0f);
            SpawnTelegraphLine(from, to, 0.36f, new Color(0.28f, 0.92f, 1f, 0.65f));
        }
        else if (type == 1)
        {
            bossFacingRight = player.position.x >= bossRoot.position.x;
            bossSR.flipX = !bossFacingRight;
            stageTimer = BogdanBossScaling.ScaleTelegraph(0.52f, activeScale);

            Vector3 origin = bossRoot.position + new Vector3(bossFacingRight ? 1.2f : -1.2f, 2.2f, 0f);
            Vector3 toPlayer = ((player.position + Vector3.up * 1.0f) - origin).normalized;
            if (toPlayer.sqrMagnitude < 0.01f)
                toPlayer = bossFacingRight ? Vector3.right : Vector3.left;

            float[] spread = { -18f, 0f, 18f };
            for (int i = 0; i < spread.Length; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, 0f, spread[i]) * toPlayer;
                SpawnTelegraphLine(origin, origin + dir * 4.5f, 0.16f, new Color(0.45f, 0.95f, 1f, 0.55f));
            }
        }
        else if (type == 2)
        {
            // Сама волна гейзеров имеет собственный телеграф столбов (>= 0.42с)
            stageTimer = 0.12f;
        }
        else
        {
            stageTimer = BogdanBossScaling.ScaleTelegraph(0.55f, activeScale);
            bool goRight = bossRoot.position.x < (PoseidonMinX + PoseidonMaxX) * 0.5f;
            Vector3 from = bossRoot.position + Vector3.up * 1.8f;
            Vector3 to = new Vector3(goRight ? PoseidonMaxX - 2f : PoseidonMinX + 2f, from.y, 0f);
            SpawnTelegraphLine(from, to, 1.35f, new Color(0.25f, 0.88f, 1f, 0.35f));
            SpawnTelegraphRect(from, new Vector2(3.2f, 3.2f), new Color(1f, 0.35f, 0.42f, 0.32f));
        }
    }

    // ---------------------------------------------------------
    // СНАРЯДЫ ПОСЕЙДОНА (proj_trident, proj_geyser)
    // ---------------------------------------------------------

    void SpawnTrident(Vector3 origin, Vector3 velocity)
    {
        GameObject go = new GameObject("Abyss Trident");
        go.transform.position = origin;
        float angle = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;
        go.transform.rotation = Quaternion.Euler(0f, 0f, angle);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = spTrident != null ? spTrident : pixel;
        sr.sortingOrder = 65;
        if (spTrident == pixel)
        {
            go.transform.localScale = new Vector3(1.6f, 0.25f, 1f);
            sr.color = new Color(0.5f, 0.95f, 1f, 1f);
        }

        tridents.Add(new TridentProj
        {
            go = go,
            vel = velocity,
            life = 4.2f
        });
    }

    void UpdateTridents(float dt)
    {
        Vector3 pCenter = player.position + Vector3.up * 1.0f;

        for (int i = tridents.Count - 1; i >= 0; i--)
        {
            TridentProj t = tridents[i];
            if (t == null || t.go == null)
            {
                tridents.RemoveAt(i);
                continue;
            }

            t.life -= dt;
            t.go.transform.position += t.vel * dt;

            Vector3 pos = t.go.transform.position;
            bool outOfBounds = pos.x < PoseidonMinX - 6f || pos.x > PoseidonMaxX + 6f ||
                               pos.y < AbyssY - 3f || pos.y > AbyssY + 18f;

            if (Mathf.Abs(pos.x - pCenter.x) < 0.68f && Mathf.Abs(pos.y - pCenter.y) < 0.76f)
            {
                HurtPlayerInAbyss(pos, BogdanBossScaling.AttackTier.Direct);
                t.life = 0f;
            }

            if (t.life <= 0f || outOfBounds)
            {
                Destroy(t.go);
                tridents.RemoveAt(i);
            }
        }
    }

    void SpawnGeyserWave(int count, float xShift)
    {
        List<float> xs = new List<float>();
        float pX = Mathf.Clamp(player.position.x + xShift, PoseidonMinX + 2.2f, PoseidonMaxX - 2.2f);
        xs.Add(pX);

        float span = (PoseidonMaxX - 2.4f) - (PoseidonMinX + 2.4f);
        for (int i = 0; i < count - 1; i++)
        {
            float candidate = PoseidonMinX + 2.4f + span * ((i + 0.5f) / Mathf.Max(1, count - 1)) + xShift;
            candidate = Mathf.Clamp(candidate, PoseidonMinX + 2.2f, PoseidonMaxX - 2.2f);

            bool tooClose = false;
            foreach (float existing in xs)
            {
                if (Mathf.Abs(existing - candidate) < 2.6f)
                {
                    tooClose = true;
                    break;
                }
            }
            if (tooClose)
                candidate = Mathf.Clamp(candidate + 3.4f, PoseidonMinX + 2.2f, PoseidonMaxX - 2.2f);

            xs.Add(candidate);
        }

        foreach (float gx in xs)
        {
            GameObject tel = new GameObject("Abyss Geyser Telegraph");
            tel.transform.position = new Vector3(gx, AbyssY + 4.1f, 0f);
            tel.transform.localScale = new Vector3(1.55f, 8.2f, 1f);
            SpriteRenderer tsr = tel.AddComponent<SpriteRenderer>();
            tsr.sprite = pixel;
            tsr.color = new Color(1f, 0.28f, 0.35f, 0.32f);
            tsr.sortingOrder = 19;

            game.SpawnWaterBubbles(new Vector3(gx, AbyssY + 0.3f, 0f), 4);

            geysers.Add(new GeyserHazard
            {
                telegraphGo = tel,
                telegraphSR = tsr,
                x = gx,
                telegraphTimer = BogdanBossScaling.ScaleTelegraph(0.60f, activeScale),
                activeTimer = 0.92f,
                maxActiveTimer = 0.92f,
                active = false
            });
        }
    }

    void UpdateGeysers(float dt)
    {
        Vector3 pCenter = player.position + Vector3.up * 0.95f;

        for (int i = geysers.Count - 1; i >= 0; i--)
        {
            GeyserHazard g = geysers[i];
            if (!g.active)
            {
                g.telegraphTimer -= dt;
                if (g.telegraphSR != null)
                {
                    float pulse = 0.25f + 0.35f * Mathf.Abs(Mathf.Sin(Time.time * 16f));
                    g.telegraphSR.color = new Color(1f, 0.26f, 0.34f, pulse);
                }

                if (g.telegraphTimer <= 0f)
                {
                    if (g.telegraphGo != null) Destroy(g.telegraphGo);
                    g.telegraphGo = null;
                    g.telegraphSR = null;

                    g.active = true;
                    GameObject col = new GameObject("Abyss Geyser");
                    col.transform.position = new Vector3(g.x, AbyssY, 0f);
                    SpriteRenderer gsr = col.AddComponent<SpriteRenderer>();
                    gsr.sprite = spGeyser != null ? spGeyser : pixel;
                    gsr.sortingOrder = 62;
                    if (spGeyser == pixel)
                    {
                        col.transform.localScale = new Vector3(1.5f, 8.0f, 1f);
                        gsr.color = new Color(0.45f, 0.95f, 1f, 0.92f);
                    }
                    g.geyserGo = col;
                    g.geyserSR = gsr;

                    game.SpawnWaterBubbles(new Vector3(g.x, AbyssY + 1.0f, 0f), 6);
                }
            }
            else
            {
                g.activeTimer -= dt;
                float elapsed = g.maxActiveTimer - g.activeTimer;
                float rise = Mathf.Clamp01(elapsed / 0.14f);
                float fade = Mathf.Clamp01(g.activeTimer / 0.22f);

                if (g.geyserGo != null && spGeyser != pixel)
                    g.geyserGo.transform.localScale = new Vector3(1f, Mathf.Lerp(0.25f, 1f, rise), 1f);

                if (g.geyserSR != null)
                    g.geyserSR.color = new Color(1f, 1f, 1f, fade);

                // Честный 2D-хитбокс (только X и Y) по центральному столбу гейзера (урон как у луча: 5 ХП)
                if (fade > 0.35f &&
                    Mathf.Abs(pCenter.x - g.x) < 0.76f &&
                    pCenter.y >= AbyssY &&
                    pCenter.y <= AbyssY + 7.5f * rise)
                {
                    HurtPlayerInAbyss(new Vector3(g.x, pCenter.y, 0f), BogdanBossScaling.AttackTier.Beam);
                }

                if (g.activeTimer <= 0f)
                {
                    if (g.geyserGo != null) Destroy(g.geyserGo);
                    geysers.RemoveAt(i);
                }
            }
        }
    }

    // ---------------------------------------------------------
    // УРОН, БОЙ И ПОБЕДА
    // ---------------------------------------------------------

    void CheckPlayerMeleeHit()
    {
        float atk = game.AttackTimer;
        if (atk > prevPlayerAttack + 0.05f)
            hitThisPlayerSwing = false;
        prevPlayerAttack = atk;

        if (atk <= 0f || hitThisPlayerSwing || spear == null || body == null)
            return;

        if (spear.localPosition.x <= 0.48f)
            return;

        float facing = Mathf.Sign(body.localScale.x);
        if (facing == 0f) facing = 1f;

        GetBossHurtbox(out Vector3 bCenter, out float halfW, out float halfH);
        float reachMult = BogdanShop.Instance != null ? BogdanShop.Instance.SpearReachMult : 1f;
        Vector3 spearTip = player.position + new Vector3(facing * (1.45f * reachMult), 1.05f, 0f);

        float dx = bCenter.x - player.position.x;
        if (dx * facing > -0.6f &&
            Mathf.Abs(bCenter.x - spearTip.x) <= halfW + 1.35f * reachMult &&
            Mathf.Abs(bCenter.y - spearTip.y) <= halfH + 0.85f)
        {
            hitThisPlayerSwing = true;
            int baseDmg = CountDefeatedApostles() >= 12 ? 2 : 1;
            int dmg = BogdanShop.Instance != null ? BogdanShop.Instance.ComputeSpearDamage(baseDmg) : baseDmg;
            ApplyDamageToActiveBoss(dmg, true);
            if (BogdanShop.Instance != null)
                BogdanShop.Instance.OnSpearHitEnemyOrBoss();
        }
    }

    int CountDefeatedApostles()
    {
        if (apocalypse == null) return 0;
        int mask = apocalypse.Defeated;
        int count = 0;
        for (int i = 0; i < 12; i++)
        {
            if ((mask & (1 << i)) != 0) count++;
        }
        return count;
    }

    void ApplyDamageToActiveBoss(int damage, bool fromMelee)
    {
        if (activeBoss == ActiveBoss.None || bossHP <= 0)
            return;

        int clamped = BogdanBossScaling.ClampPlayerHitOnBoss(damage, bossMaxHP);
        bossHP -= clamped;
        bossFlashTimer = 0.12f;

        if (bossRoot != null)
            game.SpawnWaterBubbles(bossRoot.position + Vector3.up * (activeBoss == ActiveBoss.Poseidon ? 1.8f : 0f), 4);

        if (hollow != null)
            hollow.AddSoul(fromMelee ? 14f : 5f);

        if (activeBoss == ActiveBoss.Poseidon && !bossSecondPhase && bossHP > 0 && bossHP <= bossMaxHP / 2)
        {
            bossSecondPhase = true;
            if (apocalypse != null)
                apocalypse.PublicNotice("ВТОРАЯ ФАЗА");
            ShowBanner("ПОСЕЙДОН — ВТОРАЯ ФАЗА!", 2.2f);
        }

        if (bossHP <= 0)
            OnBossDefeated();
    }

    void OnBossDefeated()
    {
        ActiveBoss defeatedBoss = activeBoss;
        Vector3 deathPos = bossRoot != null ? bossRoot.position : player.position;
        game.SpawnWaterBubbles(deathPos + Vector3.up * 1.2f, 14);

        int maxHP = hollow != null ? hollow.GetMaxPlayerHP() : 5;

        if (defeatedBoss == ActiveBoss.Megalodon)
        {
            megalodonDefeated = true;
            CleanupActiveEncounter(true);

            int baseGold = BogdanBossScaling.ScaleReward(40, activeScale);
            int gold = BogdanShop.Instance != null ? BogdanShop.Instance.ScaleGold(baseGold) : baseGold;
            int xp = BogdanBossScaling.ScaleReward(60, activeScale);
            if (expansion != null)
            {
                expansion.Coins += gold;
                expansion.HP = maxHP;
            }
            if (adventure != null)
                adventure.PublicAddXP(xp);
            if (hollow != null)
                hollow.AddSoul(35f);

            if (BogdanShop.Instance != null)
                BogdanShop.Instance.OnBossDefeated(22, 43.5f, AbyssY, "МЕГАЛОДОН");

            ShowBanner("МЕГАЛОДОН ПОВЕРЖЕН!\n+" + gold + " ЗОЛОТА, +" + xp + " ОПЫТА, ХП ВОССТАНОВЛЕНО — ПОРТАЛ В ЛАВКУ И ПУТЬ К ПОСЕЙДОНУ ОТКРЫТЫ", 4.2f);
        }
        else if (defeatedBoss == ActiveBoss.Poseidon)
        {
            poseidonDefeated = true;
            CleanupActiveEncounter(true);

            int baseGold = BogdanBossScaling.ScaleReward(100, activeScale);
            int gold = BogdanShop.Instance != null ? BogdanShop.Instance.ScaleGold(baseGold) : baseGold;
            int xp = BogdanBossScaling.ScaleReward(120, activeScale);
            if (expansion != null)
            {
                expansion.Coins += gold;
                expansion.HP = maxHP;
            }
            if (adventure != null)
                adventure.PublicAddXP(xp);
            if (hollow != null)
                hollow.AddSoul(50f);

            if (story != null)
                story.SpawnPoseidonExitPortal();

            if (BogdanShop.Instance != null)
                BogdanShop.Instance.OnBossDefeated(22, 76.0f, AbyssY, "ПОСЕЙДОН");

            ShowBanner("ПОСЕЙДОН ПОВЕРЖЕН!\n+" + gold + " ЗОЛОТА, +" + xp + " ОПЫТА — ОТКРЫТЫ ПОРТАЛЫ В ЛАВКУ И НА ХУТОР", 4.5f);
        }
    }

    void CheckBossContactDamage()
    {
        if (activeBoss == ActiveBoss.None || bossRoot == null)
            return;

        GetBossContactHitbox(out Vector3 bCenter, out float halfW, out float halfH);
        Vector3 pCenter = player.position + Vector3.up * 0.95f;

        // Строго 2D-пересечение по X и Y (игнорируем Z)
        if (Mathf.Abs(pCenter.x - bCenter.x) < halfW + 0.38f &&
            Mathf.Abs(pCenter.y - bCenter.y) < halfH + 0.68f)
        {
            BogdanBossScaling.AttackTier tier = BogdanBossScaling.AttackTier.Light;
            if (activeBoss == ActiveBoss.Megalodon)
            {
                if (currentAttack == 1 && attackStage == 2)
                    tier = BogdanBossScaling.AttackTier.Heavy; // Бросок снизу с укусом: 3 ХП
                else if ((currentAttack == 0 || currentAttack == 2) && attackStage == 2)
                    tier = BogdanBossScaling.AttackTier.Direct; // Таран / проход: 2 ХП
            }
            else if (activeBoss == ActiveBoss.Poseidon)
            {
                if (currentAttack == 3 && attackStage == 2)
                    tier = BogdanBossScaling.AttackTier.Heavy; // Рывок-водоворот: 3 ХП
                else if (currentAttack == 0 && attackStage == 2)
                    tier = BogdanBossScaling.AttackTier.Direct; // Выпад трезубцем: 2 ХП
            }
            HurtPlayerInAbyss(bCenter, tier);
        }
    }

    void HurtPlayerInAbyss(Vector3 hazardPos, BogdanBossScaling.AttackTier tier = BogdanBossScaling.AttackTier.Direct)
    {
        if (expansion == null || abyssInvulnerable > 0f)
            return;

        // Уважаем iFrames теневого рывка Shift (включая бонус от «Тени ворона»)
        if (hollow != null && hollow.DashIFramesActive)
            return;

        // Проверяем щит «Оберега стойкости»
        if (BogdanShop.Instance != null && player != null && BogdanShop.Instance.TryAbsorbHit(player.position))
        {
            abyssInvulnerable = 0.7f;
            return;
        }

        abyssInvulnerable = tier == BogdanBossScaling.AttackTier.Beam ? 1.15f : 0.92f;
        abyssHurtFlash = tier == BogdanBossScaling.AttackTier.Beam ? 0.52f : 0.36f;
        int dmg = BogdanBossScaling.GetAttackDamage(tier, activeScale);
        expansion.HP -= dmg;

        if (fxSource != null && hurtClip != null)
            fxSource.PlayOneShot(hurtClip, 0.85f);

        if (hollow != null)
            hollow.PublicStartShake(tier == BogdanBossScaling.AttackTier.Beam ? 0.24f : 0.14f, 0.18f);

        if (expansion.HP <= 0)
        {
            int maxHP = hollow != null ? hollow.GetMaxPlayerHP() : 5;
            expansion.HP = maxHP;
            CleanupActiveEncounter(true);
            abyssInvulnerable = 1.0f;

            // Возвращаем к безопасному входу Затопленной Пучины
            player.position = new Vector3(2.5f, AbyssY + 0.15f, 0f);
            game.VelocityX = 0f;
            game.VelocityY = 0f;
            game.Grounded = false;
            game.RefreshUnderwaterState(true);

            if (Camera.main != null)
                Camera.main.transform.position = new Vector3(2.5f, AbyssY + 3f, -10f);

            ShowBanner("ПУЧИНА ПОГЛОТИЛА БАТРАКА", 2.5f);
        }
        else
        {
            float knockDir = player.position.x >= hazardPos.x ? 1f : -1f;
            game.VelocityX = knockDir * 7.8f;
            game.VelocityY = Mathf.Max(game.VelocityY, 4.4f);
            game.SpawnWaterBubbles(player.position + Vector3.up * 0.9f, 5);
        }
    }

    // ---------------------------------------------------------
    // ТЕЛЕГРАФЫ И ВИЗУАЛЬНЫЕ ЭФФЕКТЫ
    // ---------------------------------------------------------

    void SpawnTelegraphLine(Vector3 a, Vector3 b, float thickness, Color color)
    {
        Vector3 mid = (a + b) * 0.5f;
        Vector3 diff = b - a;
        float len = Mathf.Max(0.2f, diff.magnitude);
        float angle = Mathf.Atan2(diff.y, diff.x) * Mathf.Rad2Deg;

        GameObject go = new GameObject("Abyss Telegraph Line");
        go.transform.position = mid;
        go.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        go.transform.localScale = new Vector3(len, thickness, 1f);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = pixel;
        sr.color = color;
        sr.sortingOrder = 19;
        telegraphs.Add(go);
    }

    void SpawnTelegraphRect(Vector3 center, Vector2 size, Color color)
    {
        GameObject go = new GameObject("Abyss Telegraph Zone");
        go.transform.position = center;
        go.transform.localScale = new Vector3(size.x, size.y, 1f);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = pixel;
        sr.color = color;
        sr.sortingOrder = 19;
        telegraphs.Add(go);
    }

    void PulseTelegraphs(Color baseCol)
    {
        float pulse = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Time.time * 18f));
        Color c = new Color(baseCol.r, baseCol.g, baseCol.b, baseCol.a * pulse);
        for (int i = 0; i < telegraphs.Count; i++)
        {
            if (telegraphs[i] == null) continue;
            SpriteRenderer sr = telegraphs[i].GetComponent<SpriteRenderer>();
            if (sr != null) sr.color = c;
        }
    }

    void ClearTelegraphs()
    {
        for (int i = 0; i < telegraphs.Count; i++)
        {
            if (telegraphs[i] != null)
                Destroy(telegraphs[i]);
        }
        telegraphs.Clear();
    }

    void ClearTridents()
    {
        for (int i = 0; i < tridents.Count; i++)
        {
            if (tridents[i] != null && tridents[i].go != null)
                Destroy(tridents[i].go);
        }
        tridents.Clear();
    }

    void ClearGeysers()
    {
        for (int i = 0; i < geysers.Count; i++)
        {
            if (geysers[i].telegraphGo != null) Destroy(geysers[i].telegraphGo);
            if (geysers[i].geyserGo != null) Destroy(geysers[i].geyserGo);
        }
        geysers.Clear();
    }

    void EmitTrailBubbles(float dt, float interval, Vector3? customPos = null)
    {
        bubbleEmitTimer -= dt;
        if (bubbleEmitTimer <= 0f)
        {
            bubbleEmitTimer = interval;
            game.SpawnWaterBubbles(customPos ?? bossRoot.position, 2);
        }
    }

    void UpdateBossTint()
    {
        if (bossSR == null) return;

        if (bossFlashTimer > 0f)
        {
            bossSR.color = new Color(1.8f, 1.8f, 1.8f, 1f);
        }
        else if (attackStage == 1)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 20f);
            bossSR.color = Color.Lerp(Color.white, new Color(1f, 0.45f, 0.42f, 1f), pulse * 0.6f);
        }
        else if (bossSecondPhase)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 8f);
            bossSR.color = Color.Lerp(Color.white, new Color(0.65f, 0.95f, 1f, 1f), pulse * 0.4f);
        }
        else
        {
            bossSR.color = Color.white;
        }
    }

    void ShowBanner(string text, float duration)
    {
        bannerText = text;
        bannerTimer = duration;
    }

    // ---------------------------------------------------------
    // HUD ПОЛОСКИ ХП БОССОВ ПУЧИНЫ
    // ---------------------------------------------------------

    void OnGUI()
    {
        if (!ready || !BogdanStoryAndZones.IsInAbyss)
            return;

        if (apocalypse != null && apocalypse.State != 2)
            return;

        if (save != null && save.Inside)
            return;

        int oldDepth = GUI.depth;
        Color oldColor = GUI.color;
        GUI.depth = -240;

        // Красная вспышка при получении урона в Пучине
        if (abyssHurtFlash > 0f)
        {
            BogdanUITheme.FillRect(
                new Rect(0f, 0f, Screen.width, Screen.height),
                new Color(0.82f, 0.06f, 0.10f, abyssHurtFlash * 0.72f)
            );
        }

        if (bannerTimer > 0f && !string.IsNullOrEmpty(bannerText))
            BogdanUITheme.DrawNoticeBanner(bannerText, 0.16f, new Color(0.74f, 0.96f, 1f));

        if (activeBoss != ActiveBoss.None && !BogdanStoryAndZones.IsInDialogue && !BogdanCutscenes.IsPlaying && bossMaxHP > 0)
        {
            string key = activeBoss == ActiveBoss.Megalodon ? "abyss_megalodon" : "abyss_poseidon";
            string title = activeBoss == ActiveBoss.Megalodon
                ? "МЕГАЛОДОН"
                : (bossSecondPhase ? "ПОСЕЙДОН — II" : "ПОСЕЙДОН");

            Color fillCol = activeBoss == ActiveBoss.Megalodon
                ? new Color(0.78f, 0.20f, 0.30f, 1f)
                : (bossSecondPhase ? new Color(0.18f, 0.80f, 0.98f, 1f) : new Color(0.15f, 0.56f, 0.84f, 1f));

            BogdanUITheme.DrawBossHPBar(
                key,
                BogdanBossScaling.FormatBossName(title, activeScale.tier),
                bossHP,
                bossMaxHP,
                bossSecondPhase,
                attackStage == 1,
                fillCol,
                activeBoss == ActiveBoss.Poseidon
            );
        }

        GUI.color = oldColor;
        GUI.depth = oldDepth;
    }

    void OnDestroy()
    {
        CleanupActiveEncounter(true);
    }
}
