using UnityEngine;
using System.Collections;
using System.Reflection;

[DefaultExecutionOrder(1500)]
public class BogdanRewards : MonoBehaviour
{
    BogdanApocalypse apocalypse;

    AudioSource source;
    AudioClip fanfare;

    Texture2D pixel;
    Texture2D glow;

    bool ready;
    int previousState = -1;

    float timer;
    const float duration = 4f;

    int reward;

    GUIStyle style;

    const BindingFlags flags =
        BindingFlags.Instance |
        BindingFlags.Public |
        BindingFlags.NonPublic;

    string[] names =
    {
        "МЕТКОЕ КОПЬЁ",
        "РАБОТЯГА",
        "БОЕВАЯ РЕПА",
        "СКВОЗНОЙ УДАР",
        "АУРА КОПИЙ",
        "ТЯЖЁЛОЕ КОПЬЁ",
        "ВЕЛИКАЯ РЕПА",
        "ВЕЧНАЯ СТРАЖА",
        "ТРОЙНАЯ ЗАЩИТА",
        "ДВОЙНОЙ БРОСОК",
        "КРЕСТЬЯНСКАЯ ЯРОСТЬ",
        "БОЖЕСТВЕННЫЙ ОГОРОД"
    };

    string[] descriptions =
    {
        "Бросайте копьё прямо во врагов.\nУрон: 2. Перезарядка: 2 секунды.",

        "Богдан привык к тяжёлому труду.\nПерезарядка броска сокращена до 1.2 секунды.",

        "Бросайте взрывоопасную репу.\nУрон: 4. Перезарядка: 5 секунд.",

        "Брошенное копьё теперь пробивает врагов.\nОдним броском можно поразить нескольких.",

        "Призовите два вращающихся копья.\nОни защищают Богдана в течение 5 секунд.",

        "Мышцы крестьянина окрепли.\nУрон брошенного копья увеличен до 3.",

        "Урожай в этом году особенно хорош.\nРадиус взрыва репы увеличен до 3.5 метра.",

        "Копья дольше защищают своего хозяина.\nДлительность ауры увеличена до 8 секунд.",

        "Вокруг Богдана теперь вращаются\nтри смертоносных копья вместо двух.",

        "Зачем бросать одно копьё,\nесли можно бросить сразу два?",

        "Богдан окончательно перестал терпеть.\nПерезарядка всех способностей снижена на 30%.",

        "Обрушьте на врагов небесный дождь копий.\nПолучено второе копьё. Пора убивать Бога."
    };

    string[] controls =
    {
        "[ Q ]   БРОСИТЬ КОПЬЁ",
        "ПАССИВНОЕ УЛУЧШЕНИЕ   •   Q",
        "[ Z ]   БРОСИТЬ РЕПУ",
        "ПАССИВНОЕ УЛУЧШЕНИЕ   •   Q",
        "[ X ]   АКТИВИРОВАТЬ АУРУ",
        "ПАССИВНОЕ УЛУЧШЕНИЕ   •   Q",
        "ПАССИВНОЕ УЛУЧШЕНИЕ   •   Z",
        "ПАССИВНОЕ УЛУЧШЕНИЕ   •   X",
        "ПАССИВНОЕ УЛУЧШЕНИЕ   •   X",
        "[ Q ]   ДВОЙНОЙ БРОСОК",
        "ПАССИВНОЕ УЛУЧШЕНИЕ",
        "[ V ]   БОЖЕСТВЕННЫЙ ОГОРОД"
    };

    string[] colors =
    {
        "72D9FF",
        "F8D887",
        "BCEB75",
        "A6EBFF",
        "C59AFF",
        "FF9769",
        "D4FF71",
        "8EACFF",
        "E490FF",
        "6CFFE2",
        "FF6259",
        "FFDC73"
    };

    Color Hex(string s)
    {
        ColorUtility.TryParseHtmlString(
            "#" + s, out Color c);

        return c;
    }

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (FindFirstObjectByType<BogdanRewards>() == null)
        {
            new GameObject("BOGDAN - Divine Rewards")
                .AddComponent<BogdanRewards>();
        }
    }

    IEnumerator Start()
    {
        while (apocalypse == null)
        {
            apocalypse =
                FindFirstObjectByType<BogdanApocalypse>();

            yield return null;
        }

        source = gameObject.AddComponent<AudioSource>();

        source.playOnAwake = false;
        source.spatialBlend = 0;
        source.volume = 0.72f;

        CreateTextures();

        fanfare = CreateMusic();

        previousState = GetInt("state");

        ready = true;
    }

    int GetInt(string name)
    {
        FieldInfo f =
            apocalypse.GetType().GetField(name, flags);

        if (f == null)
            return 0;

        return (int)f.GetValue(apocalypse);
    }

    int Count()
    {
        int mask = GetInt("defeated");

        int count = 0;

        for (int i = 0; i < 12; i++)
        {
            if ((mask & (1 << i)) != 0)
                count++;
        }

        return count;
    }

    void Update()
    {
        if (!ready || apocalypse == null)
            return;

        int state = GetInt("state");

        if (state == 4 && previousState != 4)
        {
            int boss = GetInt("bossID");

            if (boss >= 0 && boss < 12)
            {
                int count = Count();

                if (count > 0)
                {
                    reward = Mathf.Clamp(
                        count - 1, 0, 11);

                    timer = duration;

                    source.pitch =
                        reward == 11 ? 1.05f : 1f;

                    source.Stop();
                    source.PlayOneShot(fanfare);
                }
            }
        }

        previousState = state;

        if (timer > 0)
            timer -= Time.unscaledDeltaTime;

        if (state == 0 || state == 1 ||
            state == 3 || state == 5 || state == 8)
        {
            if (timer > 0)
            {
                timer = 0;
                source.Stop();
            }
        }
    }

    void CreateTextures()
    {
        pixel = new Texture2D(1, 1);

        pixel.SetPixel(0, 0, Color.white);
        pixel.Apply();

        int s = 128;

        glow = new Texture2D(
            s, s,
            TextureFormat.RGBA32,
            false
        );

        glow.wrapMode = TextureWrapMode.Clamp;

        for (int x = 0; x < s; x++)
        {
            for (int y = 0; y < s; y++)
            {
                float dx = (x - 63.5f) / 64;
                float dy = (y - 63.5f) / 64;

                float d =
                    Mathf.Sqrt(dx * dx + dy * dy);

                float a = Mathf.Pow(
                    Mathf.Clamp01(1 - d), 2);

                glow.SetPixel(
                    x, y,
                    new Color(1, 1, 1, a)
                );
            }
        }

        glow.Apply();
    }

    // ТОРЖЕСТВЕННАЯ МУЗЫКА

    AudioClip CreateMusic()
    {
        int rate = 22050;

        float[] data = new float[rate * 4];

        Note(data, rate, 0f, 130.81f, 1.5f, 0.18f);
        Note(data, rate, 0f, 261.63f, 1.3f, 0.15f);

        Note(data, rate, 0.12f, 329.63f, 1.3f, 0.14f);
        Note(data, rate, 0.25f, 392f, 1.4f, 0.16f);

        Note(data, rate, 0.42f, 523.25f, 1.3f, 0.16f);

        Note(data, rate, 0.75f, 493.88f, 1.1f, 0.13f);

        Note(data, rate, 1f, 587.33f, 1.6f, 0.16f);

        Note(data, rate, 1.28f, 659.25f, 1.4f, 0.16f);

        Note(data, rate, 1.58f, 196f, 2.3f, 0.17f);
        Note(data, rate, 1.58f, 261.63f, 2.3f, 0.16f);
        Note(data, rate, 1.58f, 329.63f, 2.3f, 0.15f);
        Note(data, rate, 1.58f, 392f, 2.3f, 0.15f);

        Note(data, rate, 1.58f, 783.99f, 2.3f, 0.14f);

        Bell(data, rate, 0f, 523.25f);
        Bell(data, rate, 0.43f, 659.25f);
        Bell(data, rate, 1.58f, 1046.5f);
        Bell(data, rate, 2.1f, 1318.5f);

        for (int i = 0; i < data.Length; i++)
        {
            float t = i / (float)rate;

            float fade = Mathf.Clamp01(
                (4f - t) / 0.55f);

            data[i] =
                Mathf.Clamp(data[i] * 0.72f, -0.9f, 0.9f)
                * fade;
        }

        AudioClip clip = AudioClip.Create(
            "Divine Gift",
            data.Length,
            1,
            rate,
            false
        );

        clip.SetData(data, 0);

        return clip;
    }

    void Note(
        float[] data,
        int rate,
        float start,
        float frequency,
        float length,
        float volume)
    {
        int begin = (int)(start * rate);
        int end = Mathf.Min(
            data.Length,
            begin + (int)(length * rate));

        for (int i = begin; i < end; i++)
        {
            float t = (i - begin) / (float)rate;

            float attack = Mathf.Clamp01(t / 0.055f);

            float release = Mathf.Clamp01(
                (length - t) / 0.65f);

            float envelope =
                attack * release *
                Mathf.Exp(-t * 0.65f);

            float a =
                2 * Mathf.PI * frequency * t;

            float wave =
                Mathf.Sin(a) +
                Mathf.Sin(a * 2) * 0.26f +
                Mathf.Sin(a * 3) * 0.11f +
                Mathf.Sin(a * 1.003f) * 0.25f;

            data[i] += wave * volume * envelope;
        }
    }

    void Bell(
        float[] data,
        int rate,
        float start,
        float frequency)
    {
        int begin = (int)(start * rate);

        for (int i = begin; i < data.Length; i++)
        {
            float t = (i - begin) / (float)rate;

            float a =
                t * frequency * Mathf.PI * 2;

            float v =
                Mathf.Sin(a) +
                Mathf.Sin(a * 2.01f) * 0.4f +
                Mathf.Sin(a * 3.06f) * 0.16f;

            data[i] +=
                v * Mathf.Exp(-t * 2.7f) *
                0.105f *
                Mathf.Clamp01(t / 0.006f);
        }
    }

    // ИНТЕРФЕЙС

    float opacity;

    void Box(
        float x, float y,
        float w, float h,
        Color c)
    {
        c.a *= opacity;

        GUI.color = c;

        GUI.DrawTexture(
            new Rect(x, y, w, h),
            pixel
        );
    }

    void Glow(
        float x, float y,
        float size,
        Color c,
        float alpha)
    {
        c.a = alpha * opacity;

        GUI.color = c;

        GUI.DrawTexture(
            new Rect(
                x - size / 2,
                y - size / 2,
                size, size),
            glow
        );
    }

    void Text(
        string text,
        float y,
        int size,
        Color c,
        float height = 70)
    {
        BogdanUITheme.ApplyFont(style);
        style.fontSize = size;
        style.fontStyle = FontStyle.Bold;
        style.alignment = TextAnchor.MiddleCenter;

        style.normal.textColor = Color.black;
        GUI.color = new Color(1, 1, 1, opacity);

        GUI.Label(
            new Rect(2, y + 3, 1920, height),
            text, style);

        style.normal.textColor = c;

        GUI.Label(
            new Rect(0, y, 1920, height),
            text, style);
    }

    void Frame(
        float x, float y,
        float w, float h,
        Color c,
        float s)
    {
        Box(x, y, w, s, c);
        Box(x, y + h - s, w, s, c);
        Box(x, y, s, h, c);
        Box(x + w - s, y, s, h, c);
    }

    void Spear(
        float x,
        float y,
        float s,
        Color c,
        int direction = 1)
    {
        Color wood = Hex("A97948");

        for (int i = -6; i <= 5; i++)
        {
            Box(
                x + i * s * direction,
                y - i * s,
                s * 1.35f,
                s * 1.35f,
                wood);
        }

        for (int i = 0; i < 4; i++)
        {
            for (int j = 0; j < 4 - i; j++)
            {
                Box(
                    x + (5 + i) * s * direction,
                    y - (5 + j) * s,
                    s, s, c);
            }
        }

        Box(
            x + 7 * s * direction,
            y - 7 * s,
            s, s,
            Color.white);
    }

    void Turnip(float x, float y, float s)
    {
        Color purple = Hex("C36CBE");
        Color white = Hex("FFEAC5");
        Color green = Hex("89D654");

        for (int i = -2; i <= 2; i++)
        {
            Box(
                x + i * s * 1.3f,
                y - 6 * s + Mathf.Abs(i) * s,
                s * 1.4f,
                s * 3,
                green);
        }

        Box(x - 3 * s, y - 3 * s,
            6 * s, 2 * s, purple);

        Box(x - 4 * s, y - 2 * s,
            8 * s, 3 * s, purple);

        Box(x - 3 * s, y + s,
            6 * s, 2 * s, white);

        Box(x - 2 * s, y + 3 * s,
            4 * s, s, white);

        Box(x - s, y + 4 * s,
            2 * s, s, white);

        Box(x, y + 5 * s,
            s, 2 * s, white);

        Box(x - 2 * s, y - s,
            s, s, Color.white);
    }

    void Ring(
        float x,
        float y,
        float radius,
        Color c,
        int count,
        float time)
    {
        for (int i = 0; i < count; i++)
        {
            float a =
                i * Mathf.PI * 2 / count + time;

            Box(
                x + Mathf.Cos(a) * radius - 3,
                y + Mathf.Sin(a) * radius - 3,
                6, 6, c);
        }
    }

    void Icon(
        float x, float y,
        Color c, float time)
    {
        Color gold = Hex("FFD477");

        switch (reward)
        {
            case 0:

                Spear(x, y, 7, c);
                break;

            case 1:

                Spear(x + 8, y, 6, c);

                for (int i = 0; i < 3; i++)
                {
                    Box(x - 52, y - 27 + i * 15,
                        33 - i * 6, 5, gold);
                }

                break;

            case 2:

                Turnip(x, y, 8);
                break;

            case 3:

                for (int i = -1; i <= 1; i++)
                {
                    Box(x + i * 24 - 3,
                        y - i * 24 - 22,
                        6, 44,
                        Hex("9F485A"));
                }

                Spear(x, y, 7, c);
                break;

            case 4:

                Ring(x, y, 55, c, 22, time);

                Spear(x - 15, y, 4, c);
                Spear(x + 15, y, 4, c, -1);

                break;

            case 5:

                Spear(x - 4, y, 8, c);

                Box(x - 32, y + 20,
                    25, 8, gold);

                break;

            case 6:

                Ring(x, y, 61,
                    gold, 18, -time);

                Turnip(x, y, 9);

                break;

            case 7:

                Ring(x, y, 58, c, 24, time);
                Ring(x, y, 46, gold, 18, -time);

                Spear(x, y, 5, c);

                break;

            case 8:

                Ring(x, y, 58, c, 28, time);

                for (int i = 0; i < 3; i++)
                {
                    float a = i * 2.094f + time;

                    Spear(
                        x + Mathf.Cos(a) * 31,
                        y + Mathf.Sin(a) * 31,
                        3, c);
                }

                break;

            case 9:

                Spear(x - 14, y - 12, 6, c);
                Spear(x + 14, y + 12, 6, gold);

                break;

            case 10:

                for (int j = 0; j < 3; j++)
                {
                    float px = x - 36 + j * 31;

                    for (int i = 0; i < 5; i++)
                    {
                        Box(px + i * 5,
                            y - 35 + i * 7,
                            9, 9, c);

                        Box(px + i * 5,
                            y + 35 - i * 7,
                            9, 9, c);
                    }
                }

                break;

            case 11:

                Ring(x, y, 66, gold, 30, time);
                Ring(x, y, 57,
                    Color.white, 22, -time);

                Spear(x, y, 6, gold);
                Spear(x, y, 6, gold, -1);

                Turnip(x, y, 4);

                break;
        }
    }

    void Sparks(float time, Color c)
    {
        int amount = reward == 11 ? 100 : 55;

        for (int i = 0; i < amount; i++)
        {
            float a = i * 2.39996f;

            float speed = 0.6f + (i % 9) * 0.13f;

            float progress = Mathf.Repeat(
                time * speed * 0.4f +
                i * 0.137f,
                1
            );

            float radius = 90 + progress * 430;

            float x =
                960 + Mathf.Cos(a) * radius;

            float y =
                385 +
                Mathf.Sin(a) * radius * 0.67f;

            float s = 3 + (i % 4);

            Color spark =
                i % 3 == 0 ? Color.white : c;

            spark.a =
                Mathf.Sin(progress * Mathf.PI) * 0.85f;

            Box(x, y, s, s, spark);

            if (i % 7 == 0)
            {
                Box(x - s, y + s * 0.35f,
                    s * 3, 2, spark);

                Box(x + s * 0.35f, y - s,
                    2, s * 3, spark);
            }
        }
    }

    void OnGUI()
    {
        if (!ready || timer <= 0)
            return;

        if (Event.current.type != EventType.Repaint)
            return;

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label);
            style.wordWrap = true;
            style.richText = false;
        }

        Matrix4x4 oldMatrix = GUI.matrix;
        Color oldColor = GUI.color;
        int oldDepth = GUI.depth;

        GUI.depth = -10000;

        float elapsed = duration - timer;

        opacity =
            Mathf.Clamp01(elapsed / 0.25f) *
            Mathf.Clamp01(timer / 0.48f);

        GUI.matrix = Matrix4x4.identity;

        Box(0, 0, Screen.width, Screen.height,
            new Color(0.008f, 0.006f, 0.018f, 0.95f));

        float scale = Mathf.Min(
            Screen.width / 1920f,
            Screen.height / 1080f);

        float offsetX =
            (Screen.width - 1920 * scale) * 0.5f;

        float offsetY =
            (Screen.height - 1080 * scale) * 0.5f;

        GUI.matrix = Matrix4x4.TRS(
            new Vector3(offsetX, offsetY, 0),
            Quaternion.identity,
            new Vector3(scale, scale, 1)
        );

        Color gold = Hex("EBC77A");
        Color accent = Hex(colors[reward]);
        Color cream = Hex("FFF2CD");

        float pulse =
            1 + Mathf.Sin(elapsed * 4) * 0.07f;

        Glow(960, 385, 690 * pulse,
            accent, 0.33f);

        Glow(960, 385, 330 * pulse,
            gold, 0.35f);

        Sparks(elapsed, gold);

        // Верхнее оформление

        Box(510, 170, 260, 2, gold);
        Box(1150, 170, 260, 2, gold);

        Text(
            "БОЖЕСТВЕННЫЙ ДАР",
            135, 30, gold);

        Text(
            "АПОСТОЛОВ ПОВЕРЖЕНО: " +
            (reward + 1) + " / 12",
            190, 20,
            Hex("AFA38F"));

        float entrance =
            Mathf.SmoothStep(
                0, 1,
                Mathf.Clamp01(elapsed / 0.42f));

        float iconY =
            385 - (1 - entrance) * 65;

        // Золотая рамка значка

        Box(870, iconY - 90,
            180, 180,
            Hex("17121E"));

        Frame(870, iconY - 90,
            180, 180, gold, 3);

        Frame(878, iconY - 82,
            164, 164,
            Hex("775C39"), 2);

        Glow(960, iconY,
            205, accent, 0.34f);

        for (int x = -1; x <= 1; x += 2)
        {
            for (int y = -1; y <= 1; y += 2)
            {
                Box(
                    960 + x * 90 - 6,
                    iconY + y * 90 - 6,
                    12, 12, gold);

                Box(
                    960 + x * 90 - 3,
                    iconY + y * 90 - 3,
                    6, 6, Color.white);
            }
        }

        Icon(960, iconY, accent, elapsed);

        // Название способности

        Text(names[reward],
            505,
            reward == 11 ? 58 : 55,
            accent,
            85);

        Box(670, 610, 580, 2,
            Hex("907349"));

        Box(954, 605, 12, 12, gold);

        // Описание

        Text(descriptions[reward],
            630, 29,
            cream, 115);

        // Кнопка использования

        Color panel = accent;
        panel.a = 0.1f;

        Box(605, 785, 710, 76, panel);

        Frame(605, 785,
            710, 76, gold, 2);

        Text(controls[reward],
            788, 27, gold);

        Text(
            "[ K ]   ПОСМОТРЕТЬ ВСЕ СПОСОБНОСТИ",
            887, 19,
            Hex("9F96A5"));

        // Полоска оставшегося времени

        Box(760, 968, 400, 3,
            Hex("443745"));

        Box(760, 968,
            400 * Mathf.Clamp01(timer / duration),
            3, gold);

        GUI.matrix = oldMatrix;
        GUI.color = oldColor;
        GUI.depth = oldDepth;
    }
}