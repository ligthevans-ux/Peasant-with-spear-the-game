using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DefaultExecutionOrder(500)]
public class BogdanAtmosphere : MonoBehaviour
{
    public static bool ExternalMusicDucking;

    OstrieGenerator game;
    BogdanExpansion expansion;
    BogdanAdventure adventure;
    BogdanSaveRoom saveRoom;

    Transform player;
    Transform knight;

    AudioSource music;
    AudioSource bass;
    AudioSource sounds;
    AudioSource ambience;
    AudioSource drums;

    AudioClip piano;
    AudioClip bell;
    AudioClip lowTone;
    AudioClip rain;
    AudioClip foot;
    AudioClip jump;
    AudioClip land;
    AudioClip hurt;
    AudioClip coin;
    AudioClip experience;
    AudioClip levelUp;
    AudioClip enemyHit;
    AudioClip enemyDeath;
    AudioClip transition;
    AudioClip saveSound;
    AudioClip drum;

    Sprite pixel;

    bool ready;
    bool musicEnabled = true;
    bool previousGrounded;
    bool previousSitting;
    bool previousKnightDead;

    int previousHP;
    int previousCoins;
    int previousXP;
    int previousLevel;

    int currentZone = -1;
    int currentTheme = -1;
    int beat;

    float beatTimer;
    float stepTimer;
    float damageFlash;
    float fade;
    float levelFlash;
    float volume = 0.7f;

    float previousVerticalSpeed;

    Vector3 previousPosition;

    IList enemies;

    Dictionary<object, int> enemyHealth =
        new Dictionary<object, int>();

    Dictionary<object, bool> enemyDead =
        new Dictionary<object, bool>();

    BindingFlags flags =
        BindingFlags.Instance |
        BindingFlags.Public |
        BindingFlags.NonPublic;

    // Ноты в MIDI
    int[][] melodies =
    {
        // Хутор
        new int[]
        {
            62,0,69,65,0,64,62,0,
            57,0,60,62,65,0,64,0,
            62,0,69,72,0,69,65,0,
            64,0,60,57,0,60,62,0
        },

        // Лес
        new int[]
        {
            64,0,71,0,67,0,74,0,
            72,71,0,67,0,64,0,0,
            60,0,67,0,71,0,76,0,
            74,0,71,67,0,64,0,0
        },

        // Цитадель
        new int[]
        {
            50,57,62,0,65,64,62,57,
            53,60,65,0,69,67,65,60,
            50,57,62,65,69,0,65,62,
            57,64,69,67,65,64,62,0
        },

        // Казино
        new int[]
        {
            60,64,67,72,67,64,60,64,
            65,69,72,77,72,69,65,0,
            67,71,74,79,74,71,67,71,
            72,76,79,84,79,76,72,0
        },

        // Шахты
        new int[]
        {
            50,0,0,57,0,0,53,0,
            48,0,0,55,0,0,52,0,
            46,0,0,53,0,0,58,0,
            45,0,0,52,0,0,50,0
        },

        // Колокольня
        new int[]
        {
            69,0,76,0,72,0,81,0,
            79,0,76,0,72,0,69,0,
            65,0,72,0,76,0,77,0,
            76,0,72,0,69,0,64,0
        },

        // Синяя комната
        new int[]
        {
            60,0,64,67,0,71,67,0,
            57,0,60,64,0,67,64,0,
            53,0,57,60,0,64,60,0,
            55,0,59,62,0,67,62,0
        },

        // Босс
        new int[]
        {
            50,50,57,50,62,57,65,62,
            48,48,55,48,60,55,64,60,
            46,46,53,46,58,53,62,58,
            45,45,52,45,57,64,61,57
        }
    };

    int[][] bassLines =
    {
        new int[] {38,33,34,33},
        new int[] {40,36,33,35},
        new int[] {38,41,38,33},
        new int[] {48,41,43,48},
        new int[] {38,36,34,33},
        new int[] {45,41,38,40},
        new int[] {36,33,29,31},
        new int[] {38,36,34,33}
    };

    float[] tempos =
    {
        0.39f, 0.45f, 0.27f, 0.18f,
        0.52f, 0.43f, 0.35f, 0.17f
    };

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (FindFirstObjectByType<BogdanAtmosphere>() != null)
            return;

        new GameObject("OSTRIE - Atmosphere")
            .AddComponent<BogdanAtmosphere>();
    }

    object Get(object target, string field)
    {
        if (target == null)
            return null;

        FieldInfo info = target.GetType()
            .GetField(field, flags);

        return info != null
            ? info.GetValue(target)
            : null;
    }

    IEnumerator Start()
    {
        while (true)
        {
            game = FindFirstObjectByType<OstrieGenerator>();
            expansion = FindFirstObjectByType<BogdanExpansion>();
            adventure = FindFirstObjectByType<BogdanAdventure>();
            saveRoom = FindFirstObjectByType<BogdanSaveRoom>();

            GameObject p = GameObject.Find("Uncle Bogdan");

            if (game != null &&
                expansion != null &&
                adventure != null &&
                saveRoom != null &&
                p != null)
            {
                player = p.transform;
                break;
            }

            yield return null;
        }

        while (!(bool)Get(adventure, "ready") ||
               !(bool)Get(expansion, "ready") ||
               !(bool)Get(saveRoom, "ready"))
        {
            yield return null;
        }

        knight = (Transform)Get(game, "knight");

        music = CreateSource();
        bass = CreateSource();
        sounds = CreateSource();
        ambience = CreateSource();
        drums = CreateSource();

        CreatePixel();
        CreateAudio();

        volume = PlayerPrefs.GetFloat(
            "BogdanVolume", 0.7f);

        musicEnabled = PlayerPrefs.GetInt(
            "BogdanMusic", 1) == 1;

        AudioListener.volume = volume;

        enemies = (IList)Get(expansion, "enemies");

        foreach (object enemy in enemies)
        {
            enemyHealth[enemy] = (int)Get(enemy, "hp");
            enemyDead[enemy] = (bool)Get(enemy, "dead");
        }

        previousPosition = player.position;

        previousHP = (int)Get(expansion, "hp");
        previousCoins = (int)Get(expansion, "coins");

        previousXP = (int)Get(adventure, "xp");
        previousLevel = (int)Get(adventure, "level");

        previousKnightDead =
            (bool)Get(game, "knightDead");

        ambience.clip = rain;
        ambience.loop = true;
        ambience.volume = 0.08f;
        ambience.Play();

        fade = 1;

        ready = true;

        Debug.Log("BOGDAN ATMOSPHERE ENABLED");
    }

    AudioSource CreateSource()
    {
        AudioSource source =
            gameObject.AddComponent<AudioSource>();

        source.playOnAwake = false;
        source.spatialBlend = 0;
        source.loop = false;
        source.volume = 1;

        return source;
    }

    void CreatePixel()
    {
        Texture2D tex = new Texture2D(1, 1);

        tex.SetPixel(0, 0, Color.white);
        tex.filterMode = FilterMode.Point;
        tex.Apply();

        pixel = Sprite.Create(
            tex,
            new Rect(0, 0, 1, 1),
            new Vector2(0.5f, 0.5f),
            1);
    }

    void CreateAudio()
    {
        piano = Tone(261.63f, 1.9f, 0);
        bell = Tone(261.63f, 2.5f, 1);
        lowTone = Tone(130.81f, 2.8f, 2);

        rain = Noise(5f, 0.15f, 0);

        foot = Noise(0.105f, 0.16f, 1);
        jump = Sweep(145, 360, 0.13f);
        land = Noise(0.16f, 0.1f, 1);

        hurt = Sweep(180, 48, 0.29f);

        coin = Sweep(690, 1040, 0.13f);

        experience = Sweep(420, 710, 0.2f);

        levelUp = Sweep(330, 990, 0.55f);

        enemyHit = Noise(0.15f, 0.22f, 1);
        enemyDeath = Sweep(160, 36, 0.35f);

        transition = Noise(0.65f, 0.03f, 2);

        saveSound = Sweep(523, 784, 0.42f);

        drum = Sweep(100, 32, 0.24f);
    }

    AudioClip Tone(float frequency, float duration, int type)
    {
        int rate = 22050;
        int count = Mathf.CeilToInt(duration * rate);

        float[] data = new float[count];

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / rate;

            float a = 6.283185f * frequency * t;

            float sample;

            if (type == 0)
            {
                sample =
                    Mathf.Sin(a) * 0.55f +
                    Mathf.Sin(a * 2.003f) * 0.2f +
                    Mathf.Sin(a * 3.01f) * 0.08f;

                sample *= Mathf.Exp(-2.7f * t);
            }
            else if (type == 1)
            {
                sample =
                    Mathf.Sin(a) * 0.45f +
                    Mathf.Sin(a * 2.01f) * 0.2f +
                    Mathf.Sin(a * 3.98f) * 0.08f +
                    Mathf.Sin(a * 5.51f) * 0.045f;

                sample *= Mathf.Exp(-1.8f * t);
            }
            else
            {
                sample =
                    Mathf.Sin(a) * 0.52f +
                    Mathf.Sin(a * 1.005f) * 0.23f +
                    Mathf.Sin(a * 2) * 0.08f;

                sample *= Mathf.Exp(-0.83f * t);
            }

            float attack = Mathf.Clamp01(
                t / (type == 2 ? 0.09f : 0.012f));

            float release = Mathf.Clamp01(
                (duration - t) / 0.18f);

            data[i] = sample * attack * release;
        }

        return MakeClip("Instrument", data, rate);
    }

    AudioClip Sweep(
        float startFrequency,
        float endFrequency,
        float duration)
    {
        int rate = 22050;

        int count = Mathf.CeilToInt(duration * rate);

        float[] data = new float[count];

        float phase = 0;

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / count;

            float frequency = Mathf.Lerp(
                startFrequency, endFrequency, t);

            phase += frequency * 6.283185f / rate;

            float envelope =
                Mathf.Sin(Mathf.PI * t)
                * Mathf.Exp(-2f * t);

            data[i] = (
                Mathf.Sin(phase) * 0.7f +
                Mathf.Sin(phase * 2) * 0.12f
                ) * envelope;
        }

        return MakeClip("Effect", data, rate);
    }

    AudioClip Noise(float duration, float smooth, int type)
    {
        int rate = 22050;

        int count = Mathf.CeilToInt(duration * rate);

        float[] data = new float[count];

        System.Random rng = new System.Random(736);

        float sample = 0;

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / rate;
            float progress = t / duration;

            float noise =
                (float)rng.NextDouble() * 2f - 1f;

            sample = Mathf.Lerp(sample, noise, smooth);

            float envelope;

            if (type == 0)
            {
                envelope =
                    0.75f +
                    Mathf.Sin(t * 2.513274f) * 0.13f;

                envelope *= Mathf.Clamp01(t / 0.025f);

                envelope *= Mathf.Clamp01(
                    (duration - t) / 0.025f);
            }
            else if (type == 1)
            {
                envelope =
                    Mathf.Exp(-progress * 6f);

                envelope *= Mathf.Clamp01(t / 0.003f);
            }
            else
            {
                envelope =
                    Mathf.Sin(Mathf.PI * progress);
            }

            data[i] = sample * envelope;
        }

        return MakeClip("Noise", data, rate);
    }

    AudioClip MakeClip(
        string name, float[] data, int rate)
    {
        AudioClip clip = AudioClip.Create(
            name, data.Length, 1, rate, false);

        clip.SetData(data, 0);

        return clip;
    }

    void Play(AudioClip clip, float power = 0.5f)
    {
        if (clip != null && sounds != null)
            sounds.PlayOneShot(clip, power);
    }

    int GetZone()
    {
        if ((bool)Get(saveRoom, "inside"))
            return 6;

        int room = (int)Get(adventure, "room");

        if (room >= 4)
            return room;

        return (int)Get(expansion, "zone");
    }

    void UpdateMusic(float dt)
    {
        int zone = GetZone();

        int theme = zone > 6 ? 1 + (zone % 5) : zone;

        bool dead = (bool)Get(game, "knightDead");

        if (zone == 0 && !dead &&
            knight != null &&
            Mathf.Abs(
                player.position.x - knight.position.x) < 8f)
        {
            theme = 7;
        }

        if (zone != currentZone)
        {
            if (currentZone != -1)
            {
                Play(transition, 0.55f);
                fade = 0.85f;
            }

            currentZone = zone;
        }

        float rainTarget = zone == 0 ? 0.17f :
            zone == 1 ? 0.095f :
            zone == 4 ? 0.045f :
            zone == 6 ? 0.025f : 0;

        ambience.volume = Mathf.MoveTowards(
            ambience.volume, rainTarget, dt * 0.3f);

        if (theme != currentTheme)
        {
            currentTheme = theme;

            beat = 0;
            beatTimer = 0;

            music.Stop();
            bass.Stop();
            drums.Stop();
        }

        if (!musicEnabled || ExternalMusicDucking)
        {
            if (ExternalMusicDucking)
            {
                if (music != null && music.isPlaying) music.Stop();
                if (bass != null && bass.isPlaying) bass.Stop();
                if (drums != null && drums.isPlaying) drums.Stop();
            }
            return;
        }

        beatTimer -= dt;

        if (beatTimer > 0)
            return;

        beatTimer += tempos[theme];

        int note = melodies[theme][beat % 32];

        if (note > 0)
        {
            music.pitch = Mathf.Pow(
                2f, (note - 60) / 12f);

            AudioClip instrument =
                theme == 5 || theme == 1
                ? bell : piano;

            float power = theme == 7
                ? 0.32f
                : theme == 6 ? 0.19f : 0.22f;

            music.PlayOneShot(instrument, power);
        }

        if (beat % 8 == 0)
        {
            int index = (beat / 8) % 4;

            int bassNote = bassLines[theme][index];

            bass.pitch = Mathf.Pow(
                2f, (bassNote - 48) / 12f);

            bass.PlayOneShot(
                lowTone,
                theme == 7 ? 0.32f : 0.2f);
        }

        if (theme == 7)
        {
            if (beat % 4 == 0)
                drums.PlayOneShot(drum, 0.65f);

            if (beat % 8 == 6)
                drums.PlayOneShot(drum, 0.32f);
        }
        else if (theme == 2 && beat % 8 == 0)
        {
            drums.PlayOneShot(drum, 0.27f);
        }
        else if (theme == 3 && beat % 4 == 0)
        {
            drums.PlayOneShot(drum, 0.24f);
        }

        beat = (beat + 1) % 32;
    }

    void UpdateMovement(float dt)
    {
        if (dt <= 0)
            return;

        Vector3 velocity =
            (player.position - previousPosition) / dt;

        previousPosition = player.position;

        if (velocity.magnitude > 45)
        {
            previousGrounded =
                (bool)Get(game, "grounded");

            return;
        }

        bool grounded =
            (bool)Get(game, "grounded");

        float vy =
            (float)Get(game, "velocityY");

        bool sitting =
            (bool)Get(saveRoom, "sitting");

        if (!sitting)
        {
            if ((previousGrounded && !grounded && vy > 5) ||
                (!grounded &&
                 vy > previousVerticalSpeed + 5 &&
                 vy > 8))
            {
                Play(jump, 0.24f);
            }

            if (!previousGrounded &&
                grounded &&
                previousVerticalSpeed < -3)
            {
                Play(land, 0.65f);

                if (currentZone != 6)
                    Dust(player.position, 9);
            }

            if (grounded && Mathf.Abs(velocity.x) > 1)
            {
                stepTimer -= dt;

                if (stepTimer <= 0)
                {
                    stepTimer = 0.22f;

                    Play(foot, 0.45f);

                    if (currentZone != 6)
                        Dust(player.position, 2);
                }
            }
            else
            {
                stepTimer = 0;
            }
        }

        if (sitting && !previousSitting)
        {
            Play(saveSound, 0.65f);

            StartCoroutine(SaveChime());

            Burst(
                player.position + Vector3.up,
                20,
                new Color(0.45f, 0.8f, 1));
        }

        previousSitting = sitting;
        previousGrounded = grounded;
        previousVerticalSpeed = vy;
    }

    IEnumerator SaveChime()
    {
        yield return new WaitForSecondsRealtime(0.22f);

        Play(experience, 0.4f);

        yield return new WaitForSecondsRealtime(0.19f);

        Play(coin, 0.32f);
    }

    void UpdateStats()
    {
        int hp = (int)Get(expansion, "hp");
        int coins = (int)Get(expansion, "coins");

        int xp = (int)Get(adventure, "xp");
        int level = (int)Get(adventure, "level");

        if (hp < previousHP)
        {
            Play(hurt, 0.85f);
            damageFlash = 0.32f;
        }

        if (coins > previousCoins)
        {
            Play(coin, 0.36f);
        }

        if (xp > previousXP && level == previousLevel)
        {
            Play(experience, 0.33f);
        }

        if (level > previousLevel)
        {
            Play(levelUp, 0.7f);

            levelFlash = 0.25f;

            Burst(
                player.position + Vector3.up,
                35,
                new Color(1, 0.79f, 0.25f));
        }

        previousHP = hp;
        previousCoins = coins;
        previousXP = xp;
        previousLevel = level;

        bool knightDead = (bool)Get(game, "knightDead");

        if (knightDead && !previousKnightDead)
        {
            Burst(
                knight.position + Vector3.up * 1.6f,
                55,
                new Color(1, 0.82f, 0.38f));

            StartCoroutine(VictoryChime());
        }

        previousKnightDead = knightDead;
    }

    IEnumerator VictoryChime()
    {
        yield return new WaitForSecondsRealtime(0.45f);

        Play(saveSound, 0.55f);

        yield return new WaitForSecondsRealtime(0.3f);

        Play(levelUp, 0.45f);
    }

    void UpdateEnemies()
    {
        foreach (object enemy in enemies)
        {
            int hp = (int)Get(enemy, "hp");

            bool dead = (bool)Get(enemy, "dead");

            if (!enemyHealth.ContainsKey(enemy))
            {
                enemyHealth[enemy] = hp;
                enemyDead[enemy] = dead;
                continue;
            }

            if (dead && !enemyDead[enemy])
            {
                Play(enemyDeath, 0.65f);
                Play(enemyHit, 0.5f);
            }
            else if (hp < enemyHealth[enemy] && !dead)
            {
                Play(enemyHit, 0.9f);

                Transform root =
                    (Transform)Get(enemy, "root");

                int type = (int)Get(enemy, "type");

                Vector3 center = root.position +
                    Vector3.up * (type == 0 ? 1 : 0);

                Burst(
                    center, 8,
                    new Color(1, 0.91f, 0.74f));
            }

            enemyHealth[enemy] = hp;
            enemyDead[enemy] = dead;
        }
    }

    void Dust(Vector3 position, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 velocity = new Vector3(
                Random.Range(-1.4f, 1.4f),
                Random.Range(0.35f, 1.5f),
                0);

            StartCoroutine(Particle(
                position + Vector3.up * 0.08f,
                velocity,
                new Color(0.68f, 0.56f, 0.42f, 0.48f),
                Random.Range(0.04f, 0.12f),
                Random.Range(0.18f, 0.36f),
                3f));
        }
    }

    void Burst(Vector3 position, int count, Color color)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 random = Random.insideUnitCircle;

            Vector3 velocity = new Vector3(
                random.x * 5,
                random.y * 5 + 2,
                0);

            StartCoroutine(Particle(
                position,
                velocity,
                color,
                Random.Range(0.04f, 0.12f),
                Random.Range(0.2f, 0.65f),
                8f));
        }
    }

    IEnumerator Particle(
        Vector3 position,
        Vector3 velocity,
        Color color,
        float size,
        float duration,
        float gravity)
    {
        GameObject obj = new GameObject("Atmosphere FX");

        obj.transform.position = position;

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();

        sr.sprite = pixel;
        sr.color = color;
        sr.sortingOrder = 75;

        float alpha = color.a;
        float t = 0;

        while (t < duration && obj != null)
        {
            float dt = Time.deltaTime;

            t += dt;

            float life = Mathf.Clamp01(1f - t / duration);

            velocity.y -= gravity * dt;

            obj.transform.position += velocity * dt;

            obj.transform.localScale =
                Vector3.one * size * life;

            obj.transform.Rotate(0, 0, 130 * dt);

            color.a = alpha * life;

            if (sr != null)
                sr.color = color;

            yield return null;
        }

        if (obj != null)
            Destroy(obj);
    }

    void Update()
    {
        if (!ready || player == null)
            return;

        float dt = Time.deltaTime;

        bool toggleMusic = false;
        bool quieter = false;
        bool louder = false;

#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;

        if (k != null)
        {
            toggleMusic = k.mKey.wasPressedThisFrame;

            quieter =
                k.minusKey.wasPressedThisFrame ||
                k.numpadMinusKey.wasPressedThisFrame;

            louder =
                k.equalsKey.wasPressedThisFrame ||
                k.numpadPlusKey.wasPressedThisFrame;
        }
#else
        toggleMusic = Input.GetKeyDown(KeyCode.M);

        quieter =
            Input.GetKeyDown(KeyCode.Minus) ||
            Input.GetKeyDown(KeyCode.KeypadMinus);

        louder =
            Input.GetKeyDown(KeyCode.Equals) ||
            Input.GetKeyDown(KeyCode.KeypadPlus);
#endif

        if (toggleMusic)
        {
            musicEnabled = !musicEnabled;

            music.Stop();
            bass.Stop();
            drums.Stop();

            PlayerPrefs.SetInt(
                "BogdanMusic", musicEnabled ? 1 : 0);

            PlayerPrefs.Save();

            ShowVolume();
        }

        if (quieter || louder)
        {
            volume = Mathf.Clamp01(
                volume + (louder ? 0.1f : -0.1f));

            AudioListener.volume = volume;

            PlayerPrefs.SetFloat(
                "BogdanVolume", volume);

            PlayerPrefs.Save();

            ShowVolume();
        }

        UpdateMusic(dt);
        UpdateMovement(dt);
        UpdateStats();
        UpdateEnemies();

        damageFlash = Mathf.MoveTowards(
            damageFlash, 0,
            Time.unscaledDeltaTime * 1.2f);

        levelFlash = Mathf.MoveTowards(
            levelFlash, 0,
            Time.unscaledDeltaTime * 0.65f);

        fade = Mathf.MoveTowards(
            fade, 0,
            Time.unscaledDeltaTime * 2.5f);

        volumeTimer -= Time.unscaledDeltaTime;
    }

    float volumeTimer;
    GUIStyle volumeStyle;

    void ShowVolume()
    {
        volumeTimer = 2f;
    }

    void OnGUI()
    {
        if (!ready)
            return;

        Color original = GUI.color;

        if (damageFlash > 0)
        {
            GUI.color = new Color(
                0.75f, 0.03f, 0.03f, damageFlash);

            GUI.DrawTexture(
                new Rect(0, 0, Screen.width, Screen.height),
                Texture2D.whiteTexture);
        }

        if (levelFlash > 0)
        {
            GUI.color = new Color(
                1f, 0.81f, 0.34f, levelFlash);

            GUI.DrawTexture(
                new Rect(0, 0, Screen.width, Screen.height),
                Texture2D.whiteTexture);
        }

        if (fade > 0)
        {
            GUI.color = new Color(0, 0, 0, fade);

            GUI.DrawTexture(
                new Rect(0, 0, Screen.width, Screen.height),
                Texture2D.whiteTexture);
        }

        GUI.color = original;

        if (volumeTimer > 0)
        {
            Rect r = new Rect(Screen.width * 0.5f - 185f, Screen.height * 0.5f - 44f, 370f, 88f);
            BogdanUITheme.DrawPanel(r);

            BogdanUITheme.DrawOutlinedText(
                new Rect(r.x, r.y + 10f, r.width, 32f),
                "ГРОМКОСТЬ: " + Mathf.RoundToInt(volume * 100) + "%",
                16,
                new Color(0.95f, 0.85f, 0.65f),
                TextAnchor.MiddleCenter,
                true,
                false
            );

            BogdanUITheme.DrawOutlinedText(
                new Rect(r.x, r.y + 44f, r.width, 32f),
                musicEnabled ? "МУЗЫКА: ВКЛ" : "МУЗЫКА: ВЫКЛ",
                15,
                musicEnabled ? new Color(0.68f, 0.95f, 0.74f) : new Color(0.92f, 0.52f, 0.50f),
                TextAnchor.MiddleCenter,
                true,
                false
            );
        }

        GUI.color = original;
    }
}