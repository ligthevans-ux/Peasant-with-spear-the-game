using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Единый пиксельный dark-fantasy UI-менеджер (в стиле Minecraft / Dead Cells / Hollow Knight).
/// Загружает кириллический шрифт Assets/Resources/Fonts/PixelFont.ttf и 16-битные текстуры из Assets/Resources/UI/.
/// Кэширует все GUIStyle и Texture2D без аллокаций в OnGUI.
/// </summary>
[DefaultExecutionOrder(-50)]
public class BogdanUITheme : MonoBehaviour
{
    public static BogdanUITheme Instance { get; private set; }

    static bool initialized;
    static Font pixelFont;

    static Texture2D texPanel;
    static Texture2D texBtnNormal;
    static Texture2D texBtnHover;
    static Texture2D texBarFrame;
    static Texture2D texBossBarFrame;
    static Texture2D texBadge;

    static Texture2D texHeart;
    static Texture2D texCoin;
    static Texture2D texSkull;
    static Texture2D texSpear;
    static Texture2D texWater;
    static Texture2D texSoul;

    static GUIStyle styleText;
    static GUIStyle stylePanel;
    static GUIStyle styleBadge;
    static GUIStyle styleBtnNormal;
    static GUIStyle styleBtnHover;
    static GUIStyle styleBarFrame;
    static GUIStyle styleBossBarFrame;

    // Плавный «догоняющий» хвост потерянного ХП игрока (как в Dead Cells / Souls)
    static float playerTrailHP = -1f;
    static float playerLastHP = -1f;
    static float playerTrailHold;
    static float playerLastUpdateTime = -1f;

    // Плавный «догоняющий» хвост потерянного ХП для каждого босса
    class BossTrail
    {
        public float ratio;
        public float lastRatio;
        public float hold;
        public float lastTime;
    }
    static readonly Dictionary<string, BossTrail> bossTrails = new Dictionary<string, BossTrail>();

    public static Font PixelFont
    {
        get
        {
            EnsureLoaded();
            return pixelFont;
        }
    }

    public static Texture2D IconHeart { get { EnsureLoaded(); return texHeart; } }
    public static Texture2D IconCoin { get { EnsureLoaded(); return texCoin; } }
    public static Texture2D IconSkull { get { EnsureLoaded(); return texSkull; } }
    public static Texture2D IconSpear { get { EnsureLoaded(); return texSpear; } }
    public static Texture2D IconWater { get { EnsureLoaded(); return texWater; } }
    public static Texture2D IconSoul { get { EnsureLoaded(); return texSoul; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void AutoBootstrap()
    {
        if (Instance == null)
        {
            GameObject go = new GameObject("BOGDAN - UI Theme");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<BogdanUITheme>();
        }
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        EnsureLoaded();
    }

    void OnDestroy()
    {
        if (Instance == this)
            Font.textureRebuilt -= OnFontTextureRebuilt;
    }

    static void OnFontTextureRebuilt(Font f)
    {
        if (f != null && f == pixelFont && f.material != null && f.material.mainTexture != null)
            f.material.mainTexture.filterMode = FilterMode.Point;
    }

    public static void EnsureLoaded()
    {
        if (initialized)
            return;

        initialized = true;

        pixelFont = Resources.Load<Font>("Fonts/PixelFont");
        if (pixelFont != null)
        {
            Font.textureRebuilt -= OnFontTextureRebuilt;
            Font.textureRebuilt += OnFontTextureRebuilt;
            if (pixelFont.material != null && pixelFont.material.mainTexture != null)
                pixelFont.material.mainTexture.filterMode = FilterMode.Point;
        }
        else
        {
            Debug.LogWarning("[UITheme] Не найден Assets/Resources/Fonts/PixelFont.ttf — используется шрифт по умолчанию.");
        }

        texPanel = LoadUITex("panel_frame");
        texBtnNormal = LoadUITex("button_normal");
        texBtnHover = LoadUITex("button_hover");
        texBarFrame = LoadUITex("bar_frame");
        texBossBarFrame = LoadUITex("boss_bar_frame");
        texBadge = LoadUITex("badge_frame");

        texHeart = LoadUITex("icon_heart");
        texCoin = LoadUITex("icon_coin");
        texSkull = LoadUITex("icon_skull");
        texSpear = LoadUITex("icon_spear");
        texWater = LoadUITex("icon_water");
        texSoul = LoadUITex("icon_soul");
    }

    static Texture2D LoadUITex(string name)
    {
        Texture2D tex = Resources.Load<Texture2D>("UI/" + name);
        if (tex == null)
        {
            Sprite sp = Resources.Load<Sprite>("UI/" + name);
            if (sp != null) tex = sp.texture;
        }
        if (tex != null)
        {
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
        }
        return tex;
    }

    static void EnsureStyles()
    {
        EnsureLoaded();

        if (styleText == null)
        {
            styleText = new GUIStyle(GUI.skin.label);
            styleText.wordWrap = true;
            if (pixelFont != null) styleText.font = pixelFont;
        }

        if (stylePanel == null)
        {
            stylePanel = new GUIStyle();
            if (texPanel != null)
            {
                stylePanel.normal.background = texPanel;
                stylePanel.border = new RectOffset(10, 10, 10, 10);
            }
        }

        if (styleBadge == null)
        {
            styleBadge = new GUIStyle();
            if (texBadge != null)
            {
                styleBadge.normal.background = texBadge;
                styleBadge.border = new RectOffset(6, 6, 5, 5);
            }
        }

        if (styleBtnNormal == null)
        {
            styleBtnNormal = new GUIStyle();
            if (texBtnNormal != null)
            {
                styleBtnNormal.normal.background = texBtnNormal;
                styleBtnNormal.border = new RectOffset(8, 8, 6, 6);
            }
        }

        if (styleBtnHover == null)
        {
            styleBtnHover = new GUIStyle();
            if (texBtnHover != null)
            {
                styleBtnHover.normal.background = texBtnHover;
                styleBtnHover.border = new RectOffset(8, 8, 6, 6);
            }
        }

        if (styleBarFrame == null)
        {
            styleBarFrame = new GUIStyle();
            if (texBarFrame != null)
            {
                styleBarFrame.normal.background = texBarFrame;
                styleBarFrame.border = new RectOffset(6, 6, 4, 4);
            }
        }

        if (styleBossBarFrame == null)
        {
            styleBossBarFrame = new GUIStyle();
            if (texBossBarFrame != null)
            {
                styleBossBarFrame.normal.background = texBossBarFrame;
                styleBossBarFrame.border = new RectOffset(12, 12, 5, 5);
            }
        }
    }

    public static void ApplyFont(GUIStyle style)
    {
        if (style == null) return;
        EnsureLoaded();
        if (pixelFont != null && style.font != pixelFont)
            style.font = pixelFont;
    }

    public static void FillRect(Rect r, Color c)
    {
        Color prev = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = prev;
    }

    public static void DrawPanel(Rect rect)
    {
        EnsureStyles();
        if (texPanel != null)
        {
            Color prev = GUI.color;
            GUI.color = Color.white;
            GUI.Box(rect, GUIContent.none, stylePanel);
            GUI.color = prev;
        }
        else
        {
            FillRect(rect, new Color(0.07f, 0.07f, 0.11f, 0.94f));
            FillRect(new Rect(rect.x, rect.y, rect.width, 2f), new Color(0.75f, 0.58f, 0.32f, 1f));
            FillRect(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f), new Color(0.75f, 0.58f, 0.32f, 1f));
        }
    }

    public static void DrawBadge(Rect rect)
    {
        EnsureStyles();
        if (texBadge != null)
        {
            Color prev = GUI.color;
            GUI.color = Color.white;
            GUI.Box(rect, GUIContent.none, styleBadge);
            GUI.color = prev;
        }
        else
        {
            FillRect(rect, new Color(0.07f, 0.08f, 0.12f, 0.90f));
        }
    }

    public static void DrawOutlinedText(
        Rect rect,
        string text,
        int fontSize,
        Color color,
        TextAnchor align = TextAnchor.MiddleCenter,
        bool bold = false,
        bool wordWrap = true)
    {
        if (string.IsNullOrEmpty(text)) return;
        EnsureStyles();

        styleText.fontSize = Mathf.Max(9, fontSize);
        styleText.alignment = align;
        styleText.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        styleText.wordWrap = wordWrap;
        if (pixelFont != null) styleText.font = pixelFont;

        float offset = fontSize >= 22 ? 2f : 1.5f;
        Color shadow = new Color(0.03f, 0.02f, 0.05f, color.a * 0.92f);

        styleText.normal.textColor = shadow;
        GUI.Label(new Rect(rect.x + offset, rect.y + offset, rect.width, rect.height), text, styleText);
        GUI.Label(new Rect(rect.x - 1f, rect.y + 1f, rect.width, rect.height), text, styleText);

        styleText.normal.textColor = color;
        GUI.Label(rect, text, styleText);
    }

    public static bool DrawButton(Rect rect, string title, int fontSize = 16)
    {
        EnsureStyles();
        bool hover = rect.Contains(Event.current.mousePosition);

        Color prev = GUI.color;
        GUI.color = Color.white;
        if (hover && texBtnHover != null)
            GUI.Box(rect, GUIContent.none, styleBtnHover);
        else if (texBtnNormal != null)
            GUI.Box(rect, GUIContent.none, styleBtnNormal);
        else
            FillRect(rect, hover ? new Color(0.28f, 0.22f, 0.18f, 0.96f) : new Color(0.10f, 0.09f, 0.14f, 0.95f));
        GUI.color = prev;

        Color textCol = hover ? new Color(1f, 0.90f, 0.62f) : new Color(0.86f, 0.80f, 0.68f);
        DrawOutlinedText(rect, title, fontSize, textCol, TextAnchor.MiddleCenter, true, false);

        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    // ---------------------------------------------------------
    // ПОЛОСКА ХП ИГРОКА (С ИКОНКОЙ СЕРДЦА И ДОГОНЯЮЩИМ ХВОСТОМ)
    // ---------------------------------------------------------

    public static void DrawPlayerHPBar(float x, float y, float width, float height, int currentHP, int maxHP)
    {
        EnsureStyles();
        maxHP = Mathf.Max(1, maxHP);
        currentHP = Mathf.Clamp(currentHP, 0, maxHP);

        float now = Time.unscaledTime;
        if (playerTrailHP < 0f || playerLastUpdateTime < 0f)
        {
            playerTrailHP = currentHP;
            playerLastHP = currentHP;
            playerLastUpdateTime = now;
        }
        else if (now > playerLastUpdateTime)
        {
            float dt = Mathf.Min(0.1f, now - playerLastUpdateTime);
            playerLastUpdateTime = now;

            if (currentHP < playerLastHP)
            {
                playerTrailHold = 0.28f;
            }
            else if (currentHP > playerTrailHP)
            {
                playerTrailHP = currentHP;
            }
            playerLastHP = currentHP;

            if (playerTrailHold > 0f)
                playerTrailHold -= dt;
            else if (playerTrailHP > currentHP)
                playerTrailHP = Mathf.MoveTowards(playerTrailHP, currentHP, dt * Mathf.Max(2.2f, maxHP * 0.55f));
        }

        // Иконка сердца слева в мини-плашке
        float iconBox = height + 4f;
        DrawBadge(new Rect(x, y - 2f, iconBox, iconBox));
        if (texHeart != null)
        {
            Color prev = GUI.color;
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(x + 4f, y + 2f, iconBox - 8f, iconBox - 8f), texHeart, ScaleMode.ScaleToFit);
            GUI.color = prev;
        }

        float bx = x + iconBox + 4f;
        float bw = Mathf.Max(80f, width - iconBox - 4f);
        Rect frameRect = new Rect(bx, y, bw, height);

        // Внутренняя область заливки
        Rect inner = new Rect(bx + 5f, y + 4f, bw - 10f, height - 8f);
        FillRect(inner, new Color(0.08f, 0.06f, 0.11f, 0.96f));

        // Оранжево-белый догоняющий хвост потерянного ХП
        float trailFrac = Mathf.Clamp01(playerTrailHP / maxHP);
        if (trailFrac > 0.001f)
        {
            FillRect(new Rect(inner.x, inner.y, inner.width * trailFrac, inner.height), new Color(0.98f, 0.68f, 0.30f, 0.95f));
            FillRect(new Rect(inner.x, inner.y, inner.width * trailFrac, 2f), new Color(1f, 0.93f, 0.78f, 0.95f));
        }

        // Насыщенная красная заливка ХП + верхний блик + деления
        float hpFrac = Mathf.Clamp01((float)currentHP / maxHP);
        if (hpFrac > 0.001f)
        {
            float fillW = inner.width * hpFrac;
            FillRect(new Rect(inner.x, inner.y, fillW, inner.height), new Color(0.76f, 0.15f, 0.24f, 1f));
            FillRect(new Rect(inner.x, inner.y, fillW, Mathf.Max(2f, inner.height * 0.30f)), new Color(0.96f, 0.38f, 0.44f, 1f));
            FillRect(new Rect(inner.x, inner.yMax - 2f, fillW, 2f), new Color(0.45f, 0.08f, 0.14f, 1f));
        }

        // Тонкие пиксельные насечки сегментов (только при небольшом макс. ХП, чтобы не рябило при 25+ ХП)
        if (maxHP <= 12)
        {
            for (int i = 1; i < maxHP; i++)
            {
                float sx = inner.x + inner.width * ((float)i / maxHP);
                FillRect(new Rect(sx, inner.y, 1.5f, inner.height), new Color(0.05f, 0.04f, 0.08f, 0.65f));
            }
        }

        // Декоративная бронзово-каменная рамка поверх полосы
        if (texBarFrame != null)
        {
            Color prev = GUI.color;
            GUI.color = Color.white;
            GUI.Box(frameRect, GUIContent.none, styleBarFrame);
            GUI.color = prev;
        }

        // Цифры ХП пиксельным шрифтом с тенью
        DrawOutlinedText(
            frameRect,
            currentHP + " / " + maxHP,
            Mathf.Clamp((int)(height * 0.56f), 11, 16),
            new Color(0.99f, 0.95f, 0.88f),
            TextAnchor.MiddleCenter,
            true,
            false
        );

        // Индикатор активного щита от «Оберега стойкости»
        if (BogdanShop.Instance != null && BogdanShop.Instance.WardShieldReady)
        {
            Rect shieldR = new Rect(bx + bw + 4f, y - 2f, iconBox, iconBox);
            DrawBadge(shieldR);
            Texture2D wardTex = BogdanShop.Instance.GetItemIcon(9);
            if (wardTex != null)
            {
                Color prev = GUI.color;
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(shieldR.x + 4f, shieldR.y + 4f, shieldR.width - 8f, shieldR.height - 8f), wardTex, ScaleMode.ScaleToFit);
                GUI.color = prev;
            }
            else
            {
                DrawOutlinedText(shieldR, "Щ", 12, new Color(0.65f, 0.92f, 1f), TextAnchor.MiddleCenter, true, false);
            }
        }
    }

    // ---------------------------------------------------------
    // ПЛАШКИ ЗОЛОТА, ОПЫТА, ВОДЫ И МИНИ-ПОЛОСКИ
    // ---------------------------------------------------------

    public static void DrawGoldBadge(float x, float y, int coins)
    {
        EnsureStyles();
        Rect r = new Rect(x, y, 142f, 26f);
        DrawBadge(r);

        if (texCoin != null)
        {
            Color prev = GUI.color;
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(x + 7f, y + 4f, 18f, 18f), texCoin, ScaleMode.ScaleToFit);
            GUI.color = prev;
        }

        DrawOutlinedText(
            new Rect(x + 28f, y, r.width - 34f, r.height),
            coins.ToString(),
            14,
            new Color(0.98f, 0.82f, 0.38f),
            TextAnchor.MiddleLeft,
            true,
            false
        );
    }

    public static void DrawXPPanel(float x, float y, float width, int level, int xp, int needed, int points)
    {
        EnsureStyles();
        needed = Mathf.Max(1, needed);

        Rect r = new Rect(x, y, width, 46f);
        DrawBadge(r);

        DrawOutlinedText(
            new Rect(x + 8f, y + 3f, width - 16f, 18f),
            "УР. " + level + "   " + xp + "/" + needed,
            11,
            new Color(0.88f, 0.84f, 0.72f),
            TextAnchor.MiddleLeft,
            true,
            false
        );

        DrawMiniBar(x + 8f, y + 22f, width - 16f, 7f, Mathf.Clamp01((float)xp / needed), new Color(0.35f, 0.78f, 0.94f, 1f));

        string hint = points > 0
            ? "[P] НАВЫКИ (+" + points + ")   [TAB] КАРТА"
            : "[P] НАВЫКИ   [TAB] КАРТА";
        Color hintCol = points > 0 ? new Color(1f, 0.88f, 0.45f) : new Color(0.66f, 0.68f, 0.75f);

        DrawOutlinedText(
            new Rect(x + 8f, y + 30f, width - 16f, 15f),
            hint,
            9,
            hintCol,
            TextAnchor.MiddleLeft,
            false,
            false
        );
    }

    public static void DrawWaterBadge(float x, float y, bool underwater)
    {
        if (!underwater) return;
        EnsureStyles();

        Rect r = new Rect(x, y, 154f, 26f);
        DrawBadge(r);

        if (texWater != null)
        {
            Color prev = GUI.color;
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(x + 7f, y + 4f, 18f, 18f), texWater, ScaleMode.ScaleToFit);
            GUI.color = prev;
        }

        DrawOutlinedText(
            new Rect(x + 28f, y, r.width - 34f, r.height),
            "ПОД ВОДОЙ",
            12,
            new Color(0.55f, 0.94f, 1f),
            TextAnchor.MiddleLeft,
            true,
            false
        );
    }

    public static void DrawMiniBar(float x, float y, float w, float h, float ratio, Color fillColor)
    {
        FillRect(new Rect(x - 1f, y - 1f, w + 2f, h + 2f), new Color(0.04f, 0.04f, 0.07f, 0.95f));
        FillRect(new Rect(x, y, w, h), new Color(0.11f, 0.10f, 0.16f, 0.95f));
        float fw = w * Mathf.Clamp01(ratio);
        if (fw > 0.5f)
        {
            FillRect(new Rect(x, y, fw, h), fillColor);
            FillRect(new Rect(x, y, fw, Mathf.Max(1f, h * 0.35f)), Color.Lerp(fillColor, Color.white, 0.35f));
        }
    }

    // ---------------------------------------------------------
    // ЭПИЧНАЯ ПОЛОСКА ХП БОССА (С МЕТКОЙ 50% И ДОГОНЯЮЩИМ ХВОСТОМ)
    // ---------------------------------------------------------

    public static void DrawBossHPBar(
        string bossKey,
        string bossName,
        int hp,
        int maxHP,
        bool secondPhase,
        bool warning,
        Color fillColor,
        bool showPhaseMarker = true)
    {
        EnsureStyles();
        maxHP = Mathf.Max(1, maxHP);
        hp = Mathf.Clamp(hp, 0, maxHP);
        float frac = Mathf.Clamp01((float)hp / maxHP);

        float now = Time.unscaledTime;
        if (!bossTrails.TryGetValue(bossKey, out BossTrail trail))
        {
            trail = new BossTrail { ratio = frac, lastRatio = frac, hold = 0f, lastTime = now };
            bossTrails[bossKey] = trail;
        }
        else if (now > trail.lastTime)
        {
            float dt = Mathf.Min(0.1f, now - trail.lastTime);
            trail.lastTime = now;

            if (frac < trail.lastRatio)
                trail.hold = 0.25f;
            else if (frac > trail.ratio)
                trail.ratio = frac;

            trail.lastRatio = frac;
            if (trail.hold > 0f)
                trail.hold -= dt;
            else if (trail.ratio > frac)
                trail.ratio = Mathf.MoveTowards(trail.ratio, frac, dt * 0.38f);
        }

        float w = Screen.width;
        float h = Screen.height;
        float barW = Mathf.Clamp(w * 0.62f, 320f, 760f);
        float barH = 26f;
        float barX = (w - barW) * 0.5f;
        float barY = h - 88f;

        // Имя босса + череп
        float titleY = barY - 34f;
        if (texSkull != null)
        {
            Color prev = GUI.color;
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(barX - 4f, titleY + 3f, 22f, 22f), texSkull, ScaleMode.ScaleToFit);
            GUI.DrawTexture(new Rect(barX + barW - 18f, titleY + 3f, 22f, 22f), texSkull, ScaleMode.ScaleToFit);
            GUI.color = prev;
        }

        Color nameCol = secondPhase ? new Color(1f, 0.82f, 0.52f) : new Color(0.95f, 0.89f, 0.74f);
        DrawOutlinedText(new Rect(barX + 20f, titleY, barW - 40f, 30f), bossName, 19, nameCol, TextAnchor.MiddleCenter, true, false);

        // Внутренний канал заливки
        Rect frameRect = new Rect(barX, barY, barW, barH);
        Rect inner = new Rect(barX + 10f, barY + 6f, barW - 20f, barH - 12f);
        FillRect(inner, new Color(0.07f, 0.05f, 0.10f, 0.96f));

        // Догоняющий белый/оранжевый хвост урона
        if (trail.ratio > 0.001f)
        {
            float tw = inner.width * trail.ratio;
            FillRect(new Rect(inner.x, inner.y, tw, inner.height), new Color(1f, 0.74f, 0.34f, 0.96f));
            FillRect(new Rect(inner.x, inner.y, tw, 2f), new Color(1f, 0.96f, 0.84f, 0.96f));
        }

        // Основная заливка ХП босса
        if (frac > 0.001f)
        {
            float fw = inner.width * frac;
            FillRect(new Rect(inner.x, inner.y, fw, inner.height), fillColor);
            FillRect(new Rect(inner.x, inner.y, fw, Mathf.Max(2f, inner.height * 0.32f)), Color.Lerp(fillColor, Color.white, 0.36f));
            FillRect(new Rect(inner.x, inner.yMax - 2f, fw, 2f), Color.Lerp(fillColor, Color.black, 0.45f));
        }

        // Метка 50% (вторая фаза)
        if (showPhaseMarker)
        {
            float midX = inner.x + inner.width * 0.5f;
            FillRect(new Rect(midX - 1f, inner.y - 2f, 2.5f, inner.height + 4f), new Color(1f, 0.88f, 0.48f, 0.95f));
        }

        // Эпичная золотая рамка босса поверх заливки
        if (texBossBarFrame != null)
        {
            Color prev = GUI.color;
            GUI.color = Color.white;
            GUI.Box(frameRect, GUIContent.none, styleBossBarFrame);
            GUI.color = prev;
        }

        // Цифры ХП босса справа внутри полосы (если maxHP > 1)
        if (maxHP > 1)
        {
            DrawOutlinedText(
                new Rect(inner.x, barY, inner.width, barH),
                hp + " / " + maxHP,
                11,
                new Color(0.96f, 0.93f, 0.86f, 0.92f),
                TextAnchor.MiddleCenter,
                true,
                false
            );
        }

        // Телеграф-предупреждение «!» вверху по центру
        if (warning)
        {
            float pulse = 0.72f + 0.28f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 16f));
            Rect warnR = new Rect(w * 0.5f - 28f, 24f, 56f, 50f);
            DrawBadge(warnR);
            DrawOutlinedText(warnR, "!", 34, new Color(1f, 0.32f, 0.28f, pulse), TextAnchor.MiddleCenter, true, false);
        }
    }

    // ---------------------------------------------------------
    // ПЛАШКИ ЗОН, ПОДСКАЗОК [E] И БАННЕРЫ УВЕДОМЛЕНИЙ
    // ---------------------------------------------------------

    public static void DrawZoneTag(string title, Color? accent = null)
    {
        if (string.IsNullOrEmpty(title)) return;
        EnsureStyles();

        float w = Mathf.Clamp(title.Length * 13f + 40f, 180f, 360f);
        Rect r = new Rect(Screen.width - w - 16f, 14f, w, 32f);
        DrawBadge(r);
        DrawOutlinedText(
            r,
            title,
            14,
            accent ?? new Color(0.93f, 0.86f, 0.70f),
            TextAnchor.MiddleCenter,
            true,
            false
        );
    }

    public static void DrawPromptBanner(string text, float yFromBottom = 114f)
    {
        if (string.IsNullOrEmpty(text)) return;
        EnsureStyles();

        float w = Mathf.Clamp(text.Length * 12f + 48f, 240f, Mathf.Min(560f, Screen.width - 40f));
        Rect r = new Rect((Screen.width - w) * 0.5f, Screen.height - yFromBottom, w, 38f);
        DrawBadge(r);
        DrawOutlinedText(r, text, 14, new Color(0.99f, 0.90f, 0.64f), TextAnchor.MiddleCenter, true, false);
    }

    public static void DrawNoticeBanner(string text, float yNorm = 0.20f, Color? accent = null)
    {
        if (string.IsNullOrEmpty(text)) return;
        EnsureStyles();

        int lines = 1;
        for (int i = 0; i < text.Length; i++)
            if (text[i] == '\n') lines++;

        float w = Mathf.Min(680f, Screen.width - 40f);
        float h = 24f + lines * 26f;
        Rect r = new Rect((Screen.width - w) * 0.5f, Screen.height * yNorm, w, h);
        DrawPanel(r);
        DrawOutlinedText(
            new Rect(r.x + 14f, r.y + 6f, r.width - 28f, r.height - 12f),
            text,
            16,
            accent ?? new Color(0.98f, 0.88f, 0.62f),
            TextAnchor.MiddleCenter,
            true,
            true
        );
    }
}
