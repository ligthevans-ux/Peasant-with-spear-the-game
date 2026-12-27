using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DefaultExecutionOrder(950)]
public class BogdanHollowCombat : MonoBehaviour
{
    public static BogdanHollowCombat Instance;

    // Внешние модификаторы для будущих амулетов (BogdanSoulslike)
    public static float SoulGainMult = 1f;
    public static float DashCooldownMult = 1f;
    public static float FocusSpeedMult = 1f;
    public static float SlashRangeMult = 1f;
    public static int BonusMaxHP = 0;

    OstrieGenerator game;
    BogdanExpansion expansion;
    BogdanAdventure adventure;
    BogdanSaveRoom save;
    BogdanApocalypse apocalypse;
    BogdanCampaign campaign;
    BogdanGifts gifts;

    Transform player;
    Transform body;
    Transform spear;
    Camera cam;

    Sprite pixel;
    Texture2D soulOrbTex;
    GUIStyle uiStyle;

    AudioSource fx;
    AudioClip dashClip;
    AudioClip slashClip;
    AudioClip pogoBounceClip;
    AudioClip metalClangClip;
    AudioClip focusTickClip;
    AudioClip healClip;

    bool ready;

    // --- ДУША И ФОКУС-ЛЕЧЕНИЕ ---
    public float soul = 33f;
    public const float MaxSoul = 100f;
    const float HealCost = 33f;
    const float FocusDuration = 1.0f;

    float focusProgress;
    float focusFxTimer;
    float healFlash;
    bool focusing;
    bool prevSitting;
    int lastRenderedSoul = -1;

    // --- ТЕНЕВОЙ РЫВОК ---
    float dashTimer;
    float dashIFrameTimer;
    float dashCooldown;
    float dashDir = 1f;
    float dashLockY;
    float ghostTimer;
    bool airDashUsed;

    // --- ПОГО (УДАР ВНИЗ) И УДАР ВВЕРХ ---
    int slashMode; // 0 = нет, 1 = вниз (пого), 2 = вверх
    float slashTimer;
    float slashCooldown;
    bool slashHitBoss;
    bool slashHitKnight;
    HashSet<object> slashHitEnemies = new HashSet<object>();

    // --- ОТСЛЕЖИВАНИЕ ПОПАДАНИЙ ДЛЯ НАБОРА ДУШИ И ИМПАКТА ---
    Dictionary<object, int> trackedEnemyHP = new Dictionary<object, int>();
    int lastBossHP = -1;
    int lastBossID = -1;
    int lastState = -1;
    bool prevKnightDead;

    // --- СОСТОЯНИЕ ДЛЯ ВНЕШНИХ СИСТЕМ (БЕЗ РЕФЛЕКСИИ) ---
    public int SlashMode => slashMode;
    public float SlashTimer => slashTimer;
    public float DashTimer => dashTimer;
    public bool DashIFramesActive => dashTimer > 0f || dashIFrameTimer > 0f;
    public float DashCooldown => dashCooldown;
    public float FocusProgress => focusProgress;
    public bool IsFocusing => focusing;
    public bool IsReady => ready;
    public void PublicStartShake(float power, float duration) => StartShake(power, duration);

    public void ResetTransientCombatState()
    {
        dashTimer = 0f;
        slashTimer = 0f;
        slashMode = 0;
        focusing = false;
        focusProgress = 0f;
        airDashUsed = false;
    }

    public bool WantsVerticalAttack(bool grounded)
    {
        if (!ready || dashTimer > 0f || slashTimer > 0f || slashCooldown > 0f)
            return false;
        if (BogdanStoryAndZones.IsInDialogue || BogdanForge.IsOpen || BogdanCutscenes.IsPlaying || BogdanAbyssBosses.IsCodePanelOpen)
            return false;
        int state = apocalypse != null ? apocalypse.State : 0;
        if ((state != 2 && state != 3) || (save != null && save.Inside) || Time.timeScale <= 0f)
            return false;

        bool downHeld = false;
        bool upHeld = false;
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null)
        {
            downHeld = kb.sKey.isPressed || kb.downArrowKey.isPressed;
            upHeld = kb.wKey.isPressed || kb.upArrowKey.isPressed;
        }
#else
        downHeld = Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow);
        upHeld = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow);
#endif
        bool canDown = !grounded || (game != null && game.IsUnderwater);
        return (downHeld && canDown) || upHeld;
    }

    // --- КАМЕРА И ХИТСТОП ---
    float shakeTimer;
    float shakeDuration;
    float shakePower;
    Vector3 lastShake;
    bool hitStopping;

    const BindingFlags Flags =
        BindingFlags.Instance |
        BindingFlags.Public |
        BindingFlags.NonPublic;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (FindFirstObjectByType<BogdanHollowCombat>() != null)
            return;

        new GameObject("BOGDAN - Hollow Combat").AddComponent<BogdanHollowCombat>();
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

    object Call(object target, string method, params object[] args)
    {
        if (target == null) return null;
        MethodInfo m = target.GetType().GetMethod(method, Flags);
        return m != null ? m.Invoke(target, args) : null;
    }

    int GetInt(object target, string field)
    {
        object v = Get(target, field);
        return v is int i ? i : 0;
    }

    float GetFloat(object target, string field)
    {
        object v = Get(target, field);
        return v is float f ? f : 0f;
    }

    bool GetBool(object target, string field)
    {
        object v = Get(target, field);
        return v is bool b && b;
    }

    IEnumerator Start()
    {
        Instance = this;

        while (true)
        {
            game = FindFirstObjectByType<OstrieGenerator>();
            expansion = FindFirstObjectByType<BogdanExpansion>();
            adventure = FindFirstObjectByType<BogdanAdventure>();
            save = FindFirstObjectByType<BogdanSaveRoom>();
            apocalypse = FindFirstObjectByType<BogdanApocalypse>();
            campaign = FindFirstObjectByType<BogdanCampaign>();
            gifts = FindFirstObjectByType<BogdanGifts>();

            if (game != null && expansion != null && adventure != null &&
                save != null && apocalypse != null && gifts != null &&
                GetBool(apocalypse, "ready") && GetBool(gifts, "ready"))
            {
                break;
            }

            yield return null;
        }

        player = Get(game, "player") as Transform;
        body = Get(game, "body") as Transform;
        spear = Get(game, "spear") as Transform;
        cam = Camera.main;

        CreateTextures();
        CreateSounds();
        SnapshotEnemies();

        prevKnightDead = GetBool(game, "knightDead");
        lastState = GetInt(apocalypse, "state");

        ready = true;
        Debug.Log("HOLLOW COMBAT READY (Dash, Pogo, Up-Slash, Soul & Focus)");
    }

    void CreateTextures()
    {
        Texture2D tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.filterMode = FilterMode.Point;
        tex.Apply();

        pixel = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1);

        soulOrbTex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
        soulOrbTex.filterMode = FilterMode.Bilinear;
        soulOrbTex.wrapMode = TextureWrapMode.Clamp;
        RedrawSoulOrb(Mathf.RoundToInt(soul));
    }

    void RedrawSoulOrb(int soulInt)
    {
        lastRenderedSoul = soulInt;
        float fill = Mathf.Clamp01(soulInt / MaxSoul);
        float fillY = -0.82f + fill * 1.64f;
        bool canHeal = soulInt >= 33;

        Color borderCol = canHeal ? new Color(0.92f, 0.96f, 1f, 0.96f) : new Color(0.55f, 0.56f, 0.64f, 0.9f);
        Color bgCol = new Color(0.06f, 0.07f, 0.11f, 0.92f);
        Color liquidCol = canHeal ? new Color(0.84f, 0.96f, 1f, 0.96f) : new Color(0.52f, 0.68f, 0.78f, 0.85f);
        Color glowCol = new Color(0.55f, 0.88f, 1f, 0.5f);

        for (int y = 0; y < 64; y++)
        {
            float ny = (y - 31.5f) / 31.5f;
            for (int x = 0; x < 64; x++)
            {
                float nx = (x - 31.5f) / 31.5f;
                float dist = Mathf.Sqrt(nx * nx + ny * ny);

                if (dist > 0.98f)
                {
                    soulOrbTex.SetPixel(x, y, Color.clear);
                }
                else if (dist > 0.84f)
                {
                    soulOrbTex.SetPixel(x, y, borderCol);
                }
                else
                {
                    float wave = Mathf.Sin(nx * 5f + Time.unscaledTime * 3.5f) * 0.045f;
                    if (ny <= fillY + wave && fill > 0.01f)
                    {
                        float surf = Mathf.Clamp01(1f - Mathf.Abs(ny - (fillY + wave)) * 10f);
                        Color c = Color.Lerp(liquidCol, Color.white, surf * 0.55f);
                        soulOrbTex.SetPixel(x, y, c);
                    }
                    else
                    {
                        float innerGlow = canHeal ? Mathf.Clamp01(1f - dist) * 0.25f : 0f;
                        soulOrbTex.SetPixel(x, y, Color.Lerp(bgCol, glowCol, innerGlow));
                    }
                }
            }
        }

        soulOrbTex.Apply();
    }

    void CreateSounds()
    {
        fx = gameObject.AddComponent<AudioSource>();
        fx.playOnAwake = false;
        fx.spatialBlend = 0f;

        dashClip = MakeNoiseSweep(0.17f, 0.14f, 220f, 70f, 0.65f);
        slashClip = MakeNoiseSweep(0.11f, 0.22f, 480f, 190f, 0.45f);
        pogoBounceClip = MakeToneSweep(280f, 590f, 0.13f);
        metalClangClip = MakeMetalClang(0.24f);
        focusTickClip = MakeToneSweep(340f, 420f, 0.16f);
        healClip = MakeHealChord(0.52f);
    }

    AudioClip MakeNoiseSweep(float duration, float smooth, float f0, float f1, float noiseMix)
    {
        int rate = 22050;
        int count = Mathf.CeilToInt(rate * duration);
        float[] data = new float[count];
        System.Random rng = new System.Random(101);
        float filt = 0f;
        float ph = 0f;

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / rate;
            float p = t / duration;
            float n = (float)rng.NextDouble() * 2f - 1f;
            filt = Mathf.Lerp(filt, n, smooth);

            float freq = Mathf.Lerp(f0, f1, p);
            ph += 6.283185f * freq / rate;

            float env = Mathf.Sin(Mathf.PI * p) * Mathf.Exp(-2.2f * p);
            float sample = filt * noiseMix + Mathf.Sin(ph) * (1f - noiseMix) * 0.5f;
            data[i] = Mathf.Clamp(sample * env, -0.95f, 0.95f);
        }

        AudioClip clip = AudioClip.Create("HK_NoiseSweep", count, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    AudioClip MakeToneSweep(float f0, float f1, float duration)
    {
        int rate = 22050;
        int count = Mathf.CeilToInt(rate * duration);
        float[] data = new float[count];
        float ph = 0f;

        for (int i = 0; i < count; i++)
        {
            float p = (float)i / count;
            float freq = Mathf.Lerp(f0, f1, p);
            ph += 6.283185f * freq / rate;
            float env = Mathf.Sin(Mathf.PI * p) * Mathf.Exp(-1.6f * p);
            data[i] = (Mathf.Sin(ph) * 0.6f + Mathf.Sin(ph * 2f) * 0.15f) * env;
        }

        AudioClip clip = AudioClip.Create("HK_Tone", count, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    AudioClip MakeMetalClang(float duration)
    {
        int rate = 22050;
        int count = Mathf.CeilToInt(rate * duration);
        float[] data = new float[count];

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / rate;
            float v =
                Mathf.Sin(6.283185f * 1240f * t) * 0.35f * Mathf.Exp(-14f * t) +
                Mathf.Sin(6.283185f * 1890f * t) * 0.25f * Mathf.Exp(-17f * t) +
                Mathf.Sin(6.283185f * 2650f * t) * 0.15f * Mathf.Exp(-21f * t);
            data[i] = Mathf.Clamp(v, -0.9f, 0.9f);
        }

        AudioClip clip = AudioClip.Create("HK_Clang", count, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    AudioClip MakeHealChord(float duration)
    {
        int rate = 22050;
        int count = Mathf.CeilToInt(rate * duration);
        float[] data = new float[count];

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / rate;
            float p = t / duration;
            float env = Mathf.Clamp01(t / 0.03f) * Mathf.Exp(-3.2f * p);
            float v =
                Mathf.Sin(6.283185f * 523.25f * t) * 0.32f +
                Mathf.Sin(6.283185f * 659.25f * t) * 0.26f +
                Mathf.Sin(6.283185f * 783.99f * t) * 0.22f +
                Mathf.Sin(6.283185f * 1046.5f * t) * 0.16f;
            data[i] = Mathf.Clamp(v * env, -0.9f, 0.9f);
        }

        AudioClip clip = AudioClip.Create("HK_Heal", count, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    public void AddSoul(float amount)
    {
        soul = Mathf.Clamp(soul + amount * SoulGainMult, 0f, MaxSoul);
    }

    public int GetMaxPlayerHP()
    {
        int raw = BogdanBossScaling.BasePlayerMaxHP + BonusMaxHP;
        if (BogdanShop.Instance != null && BogdanShop.Instance.HasDonDonMark)
            raw = Mathf.CeilToInt(raw * 1.15f);
        return raw;
    }

    int CurrentRoom()
    {
        if (GetBool(save, "inside"))
            return -1;

        int r = GetInt(adventure, "room");
        return r >= 4 ? r : GetInt(expansion, "zone");
    }

    int GetMeleeDamage()
    {
        int mask = GetInt(apocalypse, "defeated");
        int count = 0;
        for (int i = 0; i < 12; i++)
        {
            if ((mask & (1 << i)) != 0)
                count++;
        }
        return count >= 12 ? 2 : 1;
    }

    void SnapshotEnemies()
    {
        trackedEnemyHP.Clear();
        IList enemies = Get(expansion, "enemies") as IList;
        if (enemies == null) return;

        foreach (object e in enemies)
            trackedEnemyHP[e] = GetInt(e, "hp");
    }

    void Update()
    {
        if (!ready || player == null || game == null || apocalypse == null)
            return;

        if (cam != null && lastShake != Vector3.zero)
        {
            cam.transform.position -= lastShake;
            lastShake = Vector3.zero;
        }

        int state = apocalypse.State;
        bool inside = save != null && save.Inside;

        // Полное восстановление Души при отдыхе за ПК в Синей комнате
        bool sitting = save != null && save.Sitting;
        if (sitting && !prevSitting)
            soul = MaxSoul;
        prevSitting = sitting;

        if (state != lastState)
        {
            if (state == 3 && lastState != 6)
            {
                lastBossHP = apocalypse.BossHP;
                lastBossID = apocalypse.BossID;
                dashTimer = 0f;
                slashTimer = 0f;
                slashMode = 0;
                focusing = false;
                focusProgress = 0f;
            }
            else if (state != 2 && state != 3 && state != 6)
            {
                dashTimer = 0f;
                slashTimer = 0f;
                slashMode = 0;
                focusing = false;
                focusProgress = 0f;
            }
            lastState = state;
        }

        healFlash = Mathf.MoveTowards(healFlash, 0f, Time.unscaledDeltaTime * 1.4f);

        if ((state != 2 && state != 3) || inside || Time.timeScale <= 0f || BogdanStoryAndZones.IsInDialogue || BogdanForge.IsOpen || BogdanCutscenes.IsPlaying || BogdanAbyssBosses.IsCodePanelOpen)
        {
            focusing = false;
            focusProgress = 0f;
            return;
        }

        float dt = Time.deltaTime;
        dashCooldown -= dt;
        slashCooldown -= dt;
        if (dashIFrameTimer > 0f) dashIFrameTimer -= dt;

        // Чтение ввода
        bool dashPressed = false;
        bool downHeld = false;
        bool upHeld = false;
        bool attackPressed = false;
        bool focusHeld = false;
        bool moveInput = false;

#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb != null)
        {
            dashPressed = kb.leftShiftKey.wasPressedThisFrame || kb.rightShiftKey.wasPressedThisFrame;
            downHeld = kb.sKey.isPressed || kb.downArrowKey.isPressed;
            upHeld = kb.wKey.isPressed || kb.upArrowKey.isPressed;
            attackPressed = kb.jKey.wasPressedThisFrame;
            focusHeld = kb.cKey.isPressed;
            moveInput = kb.aKey.isPressed || kb.dKey.isPressed ||
                        kb.leftArrowKey.isPressed || kb.rightArrowKey.isPressed ||
                        kb.spaceKey.isPressed;
        }
        var ms = Mouse.current;
        if (ms != null)
        {
            attackPressed |= ms.leftButton.wasPressedThisFrame;
            focusHeld |= ms.rightButton.isPressed;
        }
#else
        dashPressed = Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift);
        downHeld = Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow);
        upHeld = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow);
        attackPressed = Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.J);
        focusHeld = Input.GetKey(KeyCode.C) || Input.GetMouseButton(1);
        moveInput = Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.D) ||
                    Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.RightArrow) ||
                    Input.GetKey(KeyCode.Space);
#endif

        bool grounded = game.Grounded;
        if (grounded)
            airDashUsed = false;

        // 1. Теневой рывок (Shift)
        if (dashPressed && dashTimer <= 0f && dashCooldown <= 0f && (grounded || !airDashUsed))
            StartDash(grounded);

        if (dashTimer > 0f)
        {
            UpdateDash(dt, state);
        }
        else
        {
            // 2. Пого (S + ЛКМ в воздухе или под водой) и Удар вверх (W + ЛКМ)
            if (attackPressed && slashTimer <= 0f && slashCooldown <= 0f)
            {
                if (downHeld && (!grounded || game.IsUnderwater))
                    StartVerticalSlash(1);
                else if (upHeld)
                    StartVerticalSlash(2);
            }

            if (slashTimer > 0f)
                UpdateVerticalSlash(dt, state);

            // 3. Фокус-лечение (зажать ПКМ или C на земле)
            UpdateFocus(dt, state, grounded, focusHeld, moveInput || attackPressed);
        }

        // 4. Отслеживаем обычные попадания копьём для набора Души и сочного импакта
        TrackCombatHits(state);
    }

    // -----------------------------------------
    // ТЕНЕВОЙ РЫВОК
    // -----------------------------------------

    void StartDash(bool grounded)
    {
        focusing = false;
        focusProgress = 0f;
        slashTimer = 0f;
        slashMode = 0;

        dashDir = Mathf.Sign(game.Facing);
        if (dashDir == 0f) dashDir = 1f;

        dashTimer = 0.17f;
        dashCooldown = 0.65f * DashCooldownMult;
        dashLockY = player.position.y;
        ghostTimer = 0f;

        if (!grounded)
            airDashUsed = true;

        float bonusInv = BogdanShop.Instance != null ? BogdanShop.Instance.DashBonusIFrames : 0f;
        dashIFrameTimer = 0.24f + bonusInv;
        GrantIFrames(dashIFrameTimer);
        game.VelocityY = 0f;
        game.VelocityX = dashDir * 19f;

        if (fx != null && dashClip != null)
            fx.PlayOneShot(dashClip, 0.7f);
        SpawnSparks(player.position + Vector3.up * 0.9f, 10, new Color(0.75f, 0.92f, 1f, 0.9f), 5f);
    }

    void UpdateDash(float dt, int state)
    {
        dashTimer -= dt;
        ghostTimer -= dt;

        GrantIFrames(0.12f);

        Vector3 pos = player.position;
        pos.y = dashLockY;
        pos.x += dashDir * 13.5f * dt;

        if (state == 3)
            pos.x = Mathf.Clamp(pos.x, 16f - 8f, 16f + 8f);
        else
            pos.x = Mathf.Clamp(pos.x, game.MinWorldX, game.MaxWorldX);

        player.position = pos;
        game.VelocityX = dashDir * 19f;
        game.VelocityY = 0f;

        if (ghostTimer <= 0f)
        {
            ghostTimer = 0.032f;
            // Избегаем двойного силуэта: если BogdanWorldArt рисует спрайтовый шлейф, 1x1-прямоугольник не спавним
            if (!BogdanWorldArt.HasPixelDashGhost)
                SpawnDashGhost(pos);
        }

        if (dashTimer <= 0f)
            game.VelocityX = dashDir * 5.5f;
    }

    void GrantIFrames(float duration)
    {
        if (expansion != null && expansion.Invulnerable < duration)
            expansion.Invulnerable = duration;

        if (apocalypse != null && apocalypse.Invulnerability < duration)
            apocalypse.Invulnerability = duration;

        if (campaign != null && campaign.CustomInvulnerability < duration)
            campaign.CustomInvulnerability = duration;
    }

    void SpawnDashGhost(Vector3 pos)
    {
        GameObject ghost = new GameObject("Dash Ghost");
        ghost.transform.position = pos + new Vector3(0, 1.05f, 0);
        ghost.transform.localScale = new Vector3(0.85f, 1.85f, 1f);

        SpriteRenderer sr = ghost.AddComponent<SpriteRenderer>();
        sr.sprite = pixel;
        sr.color = new Color(0.16f, 0.22f, 0.34f, 0.52f);
        sr.sortingOrder = 17;

        StartCoroutine(FadeObject(ghost, 0.18f));
    }

    // -----------------------------------------
    // ПОГО (УДАР ВНИЗ) И УДАР ВВЕРХ
    // -----------------------------------------

    void StartVerticalSlash(int mode)
    {
        slashMode = mode;
        slashTimer = 0.16f;
        float pogoMult = (mode == 1 && BogdanShop.Instance != null) ? BogdanShop.Instance.PogoCooldownMult : 1f;
        slashCooldown = 0.32f * pogoMult;
        slashHitBoss = false;
        slashHitKnight = false;
        slashHitEnemies.Clear();

        // Отменяем горизонтальный укол OstrieGenerator на этом кадре, чтобы не было двойного удара
        if (game != null)
        {
            game.AttackTimer = 0f;
            if (game.IsUnderwater)
            {
                game.VelocityY += mode == 1 ? 1.6f : -1.2f;
                Vector3 bubblePos = mode == 1
                    ? player.position + new Vector3(0f, -0.25f, 0f)
                    : player.position + new Vector3(0f, 2.25f, 0f);
                game.SpawnWaterBubbles(bubblePos, Random.Range(2, 5));
            }
        }

        if (fx != null && slashClip != null)
            fx.PlayOneShot(slashClip, 0.55f);
        SpawnSlashArc(mode);
    }

    void UpdateVerticalSlash(float dt, int state)
    {
        slashTimer -= dt;

        Vector3 hitCenter = slashMode == 1
            ? player.position + new Vector3(0f, -0.45f, 0f)
            : player.position + new Vector3(0f, 2.55f, 0f);

        float reachX = 1.45f * SlashRangeMult;
        float reachY = 1.55f * SlashRangeMult;
        int baseDmg = GetMeleeDamage();
        int dmg = BogdanShop.Instance != null ? BogdanShop.Instance.ComputeSpearDamage(baseDmg) : baseDmg;

        if (state == 3)
        {
            Transform boss = apocalypse != null ? apocalypse.BossTransform : null;
            if (boss != null && !slashHitBoss)
            {
                Vector3 bCenter = boss.position + Vector3.up * 1.65f;
                if (Mathf.Abs(bCenter.x - hitCenter.x) < reachX + 0.75f &&
                    Mathf.Abs(bCenter.y - hitCenter.y) < reachY + 0.9f)
                {
                    slashHitBoss = true;
                    if (gifts != null)
                        gifts.PublicDamageBoss(dmg);
                    lastBossHP = apocalypse.BossHP;
                    OnSuccessfulSlashHit(bCenter, true);
                }
            }
        }
        else if (state == 2)
        {
            int room = CurrentRoom();

            // 1. Враги в текущей комнате
            IList enemies = expansion != null ? expansion.EnemiesList : null;
            if (enemies != null)
            {
                foreach (object enemy in enemies)
                {
                    if (enemy == null || slashHitEnemies.Contains(enemy)) continue;
                    if (GetBool(enemy, "dead")) continue;
                    if (GetInt(enemy, "zone") != room) continue;

                    Transform root = Get(enemy, "root") as Transform;
                    if (root == null) continue;

                    int type = GetInt(enemy, "type");
                    Vector3 eCenter = root.position + Vector3.up * (type == 0 ? 1.0f : 0f);

                    if (Mathf.Abs(eCenter.x - hitCenter.x) < reachX + 0.45f &&
                        Mathf.Abs(eCenter.y - hitCenter.y) < reachY + 0.45f)
                    {
                        slashHitEnemies.Add(enemy);
                        if (gifts != null)
                            gifts.PublicDamageEnemy(enemy, dmg);
                        trackedEnemyHP[enemy] = GetInt(enemy, "hp");
                        OnSuccessfulSlashHit(eCenter, true);
                    }
                }
            }

            // 2. Боссы Затопленной Пучины (Мегалодон и Посейдон)
            if (BogdanStoryAndZones.IsInAbyss && !slashHitBoss && BogdanAbyssBosses.Instance != null)
            {
                if (BogdanAbyssBosses.Instance.TryDamageFromPlayer(hitCenter, reachX, reachY, dmg, out Vector3 abyssHit))
                {
                    slashHitBoss = true;
                    OnSuccessfulSlashHit(abyssHit, false); // Душу уже начисляет ApplyDamageToActiveBoss
                }
            }

            // 2б. Секретная дуэль с Барыгой Романом в Лавке
            if (BogdanStoryAndZones.IsInShop && !slashHitBoss && BogdanShop.Instance != null)
            {
                if (BogdanShop.Instance.TryDamageRomanFromPlayer(hitCenter, reachX, reachY, dmg, out Vector3 romanHit))
                {
                    slashHitBoss = true;
                    OnSuccessfulSlashHit(romanHit, false);
                }
            }

            // 3. Сир Вельвет (пого от шлема или смертельный удар в окно уязвимости)
            if (room == 0 && game != null && !game.KnightDead && !slashHitKnight)
            {
                Transform knight = game.Knight;
                if (knight != null)
                {
                    Vector3 kHead = knight.position + Vector3.up * 2.2f;
                    if (Mathf.Abs(kHead.x - hitCenter.x) < reachX + 0.8f &&
                        Mathf.Abs(kHead.y - hitCenter.y) < reachY + 1.2f)
                    {
                        slashHitKnight = true;
                        float cycle = game.KnightTimer % 4f;
                        bool vulnerable = cycle > 1.5f && cycle < 3f;

                        if (vulnerable)
                        {
                            bool killed = game.DamageKnight(dmg);
                            OnSuccessfulSlashHit(kHead, true);
                            if (killed)
                                AddSoul(36f);
                        }
                        else
                        {
                            // Классический Hollow Knight отскок от золотого шлема со звоном!
                            if (fx != null && metalClangClip != null)
                                fx.PlayOneShot(metalClangClip, 0.85f);
                            SpawnSparks(kHead, 16, new Color(1f, 0.9f, 0.55f), 8f);
                            StartShake(0.08f, 0.1f);
                            if (slashMode == 1)
                                ApplyPogoBounce();
                        }
                    }
                }
            }
        }

        if (slashTimer <= 0f)
            slashMode = 0;
    }

    void OnSuccessfulSlashHit(Vector3 pos, bool giveSoul)
    {
        if (giveSoul)
            AddSoul(14f);

        if (BogdanShop.Instance != null)
            BogdanShop.Instance.OnSpearHitEnemyOrBoss();

        SpawnSparks(pos, 14, new Color(1f, 0.95f, 0.82f), 7.5f);
        StartShake(0.09f, 0.1f);
        StartCoroutine(HitStop(0.032f));

        if (slashMode == 1)
        {
            ApplyPogoBounce();
            if (fx != null && pogoBounceClip != null)
                fx.PlayOneShot(pogoBounceClip, 0.65f);
        }
    }

    void ApplyPogoBounce()
    {
        if (game != null)
        {
            game.VelocityY = 13.8f;
            game.Grounded = false;
        }
        if (adventure != null) adventure.AirJumpUsed = false;
        if (apocalypse != null) apocalypse.AirJumpUsed = false;
        airDashUsed = false;
    }

    void SpawnSlashArc(int mode)
    {
        Transform arc = new GameObject("Slash Arc").transform;
        arc.position = mode == 1
            ? player.position + new Vector3(0f, -0.35f, 0f)
            : player.position + new Vector3(0f, 2.45f, 0f);

        float sign = mode == 1 ? -1f : 1f;
        for (int i = -3; i <= 3; i++)
        {
            float angle = i * 20f * Mathf.Deg2Rad;
            GameObject seg = new GameObject("ArcSeg");
            seg.transform.SetParent(arc, false);
            seg.transform.localPosition = new Vector3(
                Mathf.Sin(angle) * 1.15f * SlashRangeMult,
                Mathf.Cos(angle) * 0.45f * sign * SlashRangeMult,
                0f);
            seg.transform.localScale = new Vector3(0.36f, 0.09f, 1f);
            seg.transform.localRotation = Quaternion.Euler(0, 0, -i * 18f * sign);

            SpriteRenderer sr = seg.AddComponent<SpriteRenderer>();
            sr.sprite = pixel;
            sr.color = new Color(0.94f, 0.97f, 1f, 0.92f);
            sr.sortingOrder = 72;
        }

        StartCoroutine(FadeObject(arc.gameObject, 0.14f));
    }

    // -----------------------------------------
    // ФОКУС-ЛЕЧЕНИЕ (КАК В HOLLOW KNIGHT)
    // -----------------------------------------

    void UpdateFocus(float dt, int state, bool grounded, bool focusHeld, bool interruptedByInput)
    {
        int currentHP = state == 3
            ? (apocalypse != null ? apocalypse.PlayerHP : 5)
            : (expansion != null ? expansion.HP : 5);
        int maxHP = GetMaxPlayerHP();
        bool justHurt = state == 3
            ? (apocalypse != null && apocalypse.HurtTimer > 0.05f)
            : ((expansion != null && expansion.enabled && expansion.Invulnerable > 1.05f)
               || (campaign != null && campaign.CustomInvulnerability > 1.05f)
               || (BogdanAbyssBosses.Instance != null && BogdanAbyssBosses.Instance.AbyssInvulnerable > 0.65f));

        bool canChannel = focusHeld && grounded && !interruptedByInput && !justHurt &&
                          currentHP < maxHP && (soul >= HealCost || (focusing && soul > 0.5f));

        if (!canChannel)
        {
            focusing = false;
            focusProgress = 0f;
            return;
        }

        focusing = true;
        if (game != null)
        {
            game.VelocityX = 0f;
            game.AttackCooldown = 0.15f;
        }

        float rate = FocusSpeedMult / FocusDuration;
        float drain = HealCost * rate * dt;

        soul = Mathf.Max(0f, soul - drain);
        focusProgress += rate * dt;

        focusFxTimer -= dt;
        if (focusFxTimer <= 0f)
        {
            focusFxTimer = 0.075f;
            SpawnFocusParticle();
            if (fx != null && focusTickClip != null &&
                (focusProgress < 0.12f || Mathf.Abs(focusProgress - 0.5f) < 0.06f))
                fx.PlayOneShot(focusTickClip, 0.28f);
        }

        if (focusProgress >= 1f)
        {
            focusProgress = 0f;
            int baseHeal = BogdanShop.Instance != null ? BogdanShop.Instance.FocusHealAmount : 2;
            float forgeHealMult = BogdanForge.Instance != null ? BogdanForge.Instance.HealPowerMult : 1f;
            int healAmt = Mathf.Max(baseHeal, Mathf.RoundToInt(baseHeal * forgeHealMult));
            int newHP = Mathf.Min(maxHP, currentHP + healAmt);

            if (state == 3)
            {
                if (apocalypse != null) apocalypse.PlayerHP = newHP;
            }
            else if (expansion != null)
            {
                expansion.HP = newHP;
            }

            healFlash = 0.35f;
            if (fx != null && healClip != null)
                fx.PlayOneShot(healClip, 0.85f);
            SpawnSparks(player.position + Vector3.up * 1.05f, 26, new Color(0.85f, 0.97f, 1f), 6.5f);
            StartShake(0.06f, 0.12f);
        }
    }

    void SpawnFocusParticle()
    {
        float a = Random.Range(0f, Mathf.PI * 2f);
        float dist = Random.Range(1.2f, 2.2f);
        Vector3 center = player.position + Vector3.up * 1.05f;
        Vector3 startPos = center + new Vector3(Mathf.Cos(a) * dist, Mathf.Sin(a) * dist, 0f);

        GameObject obj = new GameObject("Focus Soul");
        obj.transform.position = startPos;
        obj.transform.localScale = Vector3.one * Random.Range(0.07f, 0.14f);

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = pixel;
        sr.color = new Color(0.86f, 0.97f, 1f, 0.9f);
        sr.sortingOrder = 76;

        StartCoroutine(PullToPlayer(obj, 0.26f));
    }

    IEnumerator PullToPlayer(GameObject obj, float duration)
    {
        float elapsed = 0f;
        Vector3 start = obj.transform.position;
        SpriteRenderer sr = obj.GetComponent<SpriteRenderer>();

        while (elapsed < duration && obj != null && player != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            Vector3 target = player.position + Vector3.up * 1.05f;
            obj.transform.position = Vector3.Lerp(start, target, t * t);
            if (sr != null)
                sr.color = new Color(0.88f, 0.97f, 1f, (1f - t) * 0.9f);
            yield return null;
        }

        if (obj != null) Destroy(obj);
    }

    // -----------------------------------------
    // НАБОР ДУШИ И БОЕВОЙ ИМПАКТ ПРИ УДАРАХ
    // -----------------------------------------

    void TrackCombatHits(int state)
    {
        if (game == null) return;

        float attackTimer = game.AttackTimer;
        bool meleeActive = attackTimer > 0f;

        if (state == 3 && apocalypse != null)
        {
            int bossID = apocalypse.BossID;
            int bossHP = apocalypse.BossHP;

            if (bossID != lastBossID)
            {
                lastBossID = bossID;
                lastBossHP = bossHP;
            }
            else if (bossHP < lastBossHP)
            {
                if (meleeActive)
                {
                    AddSoul(14f);
                    ApplyMeleeRecoil();
                    Transform boss = apocalypse.BossTransform;
                    if (boss != null)
                        SpawnSparks(boss.position + Vector3.up * 1.6f, 16, new Color(1f, 0.92f, 0.68f), 8f);
                    StartShake(0.1f, 0.1f);
                    StartCoroutine(HitStop(0.03f));
                }
                else
                {
                    // Способности дают меньше Души, чтобы мотивировать ближний бой
                    AddSoul(4f);
                }
                lastBossHP = bossHP;
            }
            else
            {
                lastBossHP = bossHP;
            }
        }
        else if (state == 2)
        {
            IList enemies = expansion != null ? expansion.EnemiesList : null;
            if (enemies != null)
            {
                foreach (object enemy in enemies)
                {
                    if (enemy == null) continue;
                    int hp = GetInt(enemy, "hp");
                    if (!trackedEnemyHP.TryGetValue(enemy, out int prevHP))
                    {
                        trackedEnemyHP[enemy] = hp;
                        continue;
                    }

                    if (hp < prevHP)
                    {
                        if (meleeActive)
                        {
                            AddSoul(14f);
                            ApplyMeleeRecoil();
                            Transform root = Get(enemy, "root") as Transform;
                            if (root != null)
                                SpawnSparks(root.position + Vector3.up * 0.9f, 12, Color.white, 7f);
                            StartShake(0.07f, 0.08f);
                            StartCoroutine(HitStop(0.025f));
                        }
                        else
                        {
                            AddSoul(4f);
                        }
                    }

                    trackedEnemyHP[enemy] = hp;
                }
            }

            bool knightDead = game.KnightDead;
            if (knightDead && !prevKnightDead)
                AddSoul(50f);
            prevKnightDead = knightDead;
        }
    }

    void ApplyMeleeRecoil()
    {
        if (dashTimer > 0f || game == null) return;
        float facing = Mathf.Sign(game.Facing);
        if (facing == 0f) facing = 1f;
        game.VelocityX = -facing * 4.6f;
    }

    // -----------------------------------------
    // ЭФФЕКТЫ И LATEUPDATE
    // -----------------------------------------

    void SpawnSparks(Vector3 pos, int count, Color color, float speed)
    {
        for (int i = 0; i < count; i++)
        {
            GameObject p = new GameObject("HK Spark");
            p.transform.position = pos;
            SpriteRenderer sr = p.AddComponent<SpriteRenderer>();
            sr.sprite = pixel;
            sr.color = i % 3 == 0 ? Color.white : color;
            sr.sortingOrder = 85;

            float a = Random.Range(0f, Mathf.PI * 2f);
            float spd = Random.Range(speed * 0.45f, speed);
            Vector3 vel = new Vector3(Mathf.Cos(a) * spd, Mathf.Sin(a) * spd + 1.2f, 0f);
            StartCoroutine(AnimateSpark(p, vel, sr.color));
        }
    }

    IEnumerator AnimateSpark(GameObject obj, Vector3 vel, Color col)
    {
        float life = Random.Range(0.14f, 0.3f);
        float elapsed = 0f;
        SpriteRenderer sr = obj.GetComponent<SpriteRenderer>();

        while (elapsed < life && obj != null)
        {
            float dt = Time.unscaledDeltaTime;
            elapsed += dt;
            float k = Mathf.Clamp01(1f - elapsed / life);

            vel.y -= 18f * dt;
            obj.transform.position += vel * dt;
            obj.transform.localScale = new Vector3(0.24f * k, 0.05f * k, 1f);
            obj.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(vel.y, vel.x) * Mathf.Rad2Deg);

            if (sr != null)
                sr.color = new Color(col.r, col.g, col.b, k);

            yield return null;
        }

        if (obj != null) Destroy(obj);
    }

    IEnumerator FadeObject(GameObject obj, float duration)
    {
        SpriteRenderer[] srs = obj.GetComponentsInChildren<SpriteRenderer>();
        Color[] baseCols = new Color[srs.Length];
        for (int i = 0; i < srs.Length; i++)
            baseCols[i] = srs[i].color;

        float elapsed = 0f;
        while (elapsed < duration && obj != null)
        {
            elapsed += Time.deltaTime;
            float k = Mathf.Clamp01(1f - elapsed / duration);
            for (int i = 0; i < srs.Length; i++)
            {
                if (srs[i] != null)
                    srs[i].color = new Color(baseCols[i].r, baseCols[i].g, baseCols[i].b, baseCols[i].a * k);
            }
            yield return null;
        }

        if (obj != null) Destroy(obj);
    }

    void StartShake(float power, float duration)
    {
        if (power >= shakePower || shakeTimer <= 0f)
        {
            shakePower = power;
            shakeDuration = duration;
            shakeTimer = duration;
        }
    }

    IEnumerator HitStop(float duration)
    {
        if (hitStopping || Time.timeScale <= 0f)
            yield break;

        hitStopping = true;
        Time.timeScale = 0f;
        yield return new WaitForSecondsRealtime(duration);
        if (GetInt(apocalypse, "state") != 6)
            Time.timeScale = 1f;
        hitStopping = false;
    }

    void LateUpdate()
    {
        if (!ready) return;

        // Поворачиваем копьё вниз (пого) или вверх во время вертикального удара
        if (slashTimer > 0f && spear != null)
        {
            float angle = slashMode == 1 ? -90f : 90f;
            float offsetY = slashMode == 1 ? 0.55f : 1.75f;
            spear.localPosition = new Vector3(0.05f, offsetY, 0f);
            spear.localRotation = Quaternion.Euler(0, 0, angle);

            Transform secondSpear = apocalypse != null ? apocalypse.SecondSpear : null;
            if (secondSpear != null && secondSpear.gameObject.activeSelf)
            {
                secondSpear.localPosition = spear.localPosition + new Vector3(-0.22f, 0f, 0f);
                secondSpear.localRotation = spear.localRotation;
            }
        }

        // Тряска камеры поверх OstrieGenerator и BogdanApocalypse
        if (cam != null && shakeTimer > 0f)
        {
            shakeTimer -= Time.unscaledDeltaTime;
            float k = shakeDuration > 0f ? Mathf.Clamp01(shakeTimer / shakeDuration) : 0f;
            Vector2 rnd = Random.insideUnitCircle * shakePower * k;
            lastShake = new Vector3(rnd.x, rnd.y, 0f);
            cam.transform.position += lastShake;
        }
    }

    // -----------------------------------------
    // ИНТЕРФЕЙС (СОСУД ДУШИ + ИНДИКАТОР РЫВКА)
    // -----------------------------------------

    void OnGUI()
    {
        if (!ready || apocalypse == null) return;

        int state = apocalypse.State;
        if ((state != 2 && state != 3) || (save != null && save.Inside) || BogdanCutscenes.IsPlaying)
            return;

        int oldDepth = GUI.depth;
        Color oldColor = GUI.color;
        GUI.depth = -115;

        int soulInt = Mathf.RoundToInt(soul);
        if (soulInt != lastRenderedSoul || focusing)
            RedrawSoulOrb(soulInt);

        // Компактная пиксельная плашка Души и Рывка справа от ХП-бара и щита (x=250, y=14)
        float ox = 250f;
        float oy = 14f;
        float panelW = 218f;
        float panelH = 48f;
        BogdanUITheme.DrawBadge(new Rect(ox, oy, panelW, panelH));

        GUI.color = Color.white;
        if (soulOrbTex != null)
            GUI.DrawTexture(new Rect(ox + 6f, oy + 5f, 38f, 38f), soulOrbTex);

        float bx = ox + 50f;
        float by = oy + 5f;
        float barW = panelW - 58f;

        Color soulTextCol = soul >= HealCost
            ? new Color(0.78f, 0.96f, 1f)
            : new Color(0.68f, 0.74f, 0.82f);

        BogdanUITheme.DrawOutlinedText(
            new Rect(bx, by - 2f, barW, 15f),
            "ДУША " + soulInt + (soul >= HealCost ? " [ПКМ/C]" : "/100"),
            10,
            soulTextCol,
            TextAnchor.MiddleLeft,
            true,
            false
        );

        // Полоска Души с 3 делениями
        Color soulFill = soul >= HealCost
            ? new Color(0.68f, 0.94f, 1f, 0.98f)
            : new Color(0.38f, 0.58f, 0.72f, 0.95f);
        BogdanUITheme.DrawMiniBar(bx, by + 15f, barW, 8f, soul / MaxSoul, soulFill);
        BogdanUITheme.FillRect(new Rect(bx + barW * 0.333f, by + 15f, 1.5f, 8f), new Color(0.05f, 0.06f, 0.1f, 1f));
        BogdanUITheme.FillRect(new Rect(bx + barW * 0.666f, by + 15f, 1.5f, 8f), new Color(0.05f, 0.06f, 0.1f, 1f));

        // Индикатор готовности рывка (Shift)
        float dashReady = dashCooldown <= 0f
            ? 1f
            : Mathf.Clamp01(1f - dashCooldown / (0.65f * DashCooldownMult));

        Color dashFill = dashReady >= 0.99f
            ? new Color(0.56f, 0.84f, 1f, 0.98f)
            : new Color(0.32f, 0.38f, 0.48f, 0.9f);
        BogdanUITheme.DrawMiniBar(bx, by + 27f, barW * 0.54f, 6f, dashReady, dashFill);

        BogdanUITheme.DrawOutlinedText(
            new Rect(bx + barW * 0.57f, by + 23f, barW * 0.45f, 14f),
            "[SHIFT]",
            9,
            dashReady >= 0.99f ? new Color(0.82f, 0.94f, 1f) : new Color(0.55f, 0.60f, 0.68f),
            TextAnchor.MiddleLeft,
            true,
            false
        );

        // Полоска концентрации над головой Богдана во время Фокуса
        if (focusing && cam != null && player != null)
        {
            Vector3 sp = cam.WorldToScreenPoint(player.position + Vector3.up * 2.55f);
            BogdanUITheme.DrawMiniBar(sp.x - 32f, Screen.height - sp.y, 64f, 7f, Mathf.Clamp01(focusProgress), new Color(0.84f, 0.98f, 1f, 1f));
        }

        // Мягкая белая вспышка при исцелении
        if (healFlash > 0f)
        {
            GUI.color = new Color(0.85f, 0.97f, 1f, healFlash * 0.45f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        }

        GUI.color = oldColor;
        GUI.depth = oldDepth;
    }

    void OnDisable()
    {
        if (hitStopping)
        {
            if (apocalypse == null || apocalypse.State != 6)
                Time.timeScale = 1f;
            hitStopping = false;
        }
        if (cam != null && lastShake != Vector3.zero)
        {
            cam.transform.position -= lastShake;
            lastShake = Vector3.zero;
        }
    }
}