using UnityEngine;
using System.Collections;
using System.Reflection;

[DefaultExecutionOrder(300)]
public class BogdanHitEffects : MonoBehaviour
{
    OstrieGenerator game;

    Transform knight;
    Transform armor;
    Transform player;
    Transform spear;

    Camera cam;
    AudioSource audioSource;

    AudioClip metalSound;
    AudioClip killSound;
    AudioClip swingSound;

    Sprite pixel;

    FieldInfo hitField;
    FieldInfo deadField;
    FieldInfo attackField;

    bool previousHit;
    float previousAttack;

    float shakeTimer;
    float shakePower;
    float shakeDuration;

    Vector3 lastShake;

    bool ready;
    bool stoppingTime;

    float originalTimeScale;

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (FindFirstObjectByType<BogdanHitEffects>() != null)
            return;

        GameObject obj = new GameObject("Bogdan Hit Effects");
        obj.AddComponent<BogdanHitEffects>();
    }

    IEnumerator Start()
    {
        while (true)
        {
            game = FindFirstObjectByType<OstrieGenerator>();

            GameObject k = GameObject.Find("Sir Velvet");
            GameObject p = GameObject.Find("Uncle Bogdan");

            if (game != null && k != null && p != null)
            {
                knight = k.transform;
                player = p.transform;
                break;
            }

            yield return null;
        }

        armor = knight.Find("Golden armor");

        spear = player.Find(
            "Bogdan sprite/Bogdan spear");

        cam = Camera.main;

        BindingFlags flags =
            BindingFlags.NonPublic |
            BindingFlags.Instance;

        hitField = typeof(OstrieGenerator)
            .GetField("hitThisAttack", flags);

        deadField = typeof(OstrieGenerator)
            .GetField("knightDead", flags);

        attackField = typeof(OstrieGenerator)
            .GetField("attackTimer", flags);

        if (hitField == null || deadField == null ||
            attackField == null || armor == null ||
            spear == null || cam == null)
        {
            Debug.LogWarning("Hit Effects: missing objects.");
            yield break;
        }

        audioSource = gameObject.AddComponent<AudioSource>();

        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0;
        audioSource.volume = 0.8f;

        CreatePixel();
        CreateSounds();

        ready = true;

        Debug.Log("BOGDAN: Hit effects enabled!");
    }

    void CreatePixel()
    {
        Texture2D texture = new Texture2D(1, 1);

        texture.SetPixel(0, 0, Color.white);
        texture.filterMode = FilterMode.Point;
        texture.Apply();

        pixel = Sprite.Create(
            texture,
            new Rect(0, 0, 1, 1),
            new Vector2(0.5f, 0.5f),
            1);
    }

    void CreateSounds()
    {
        metalSound = GenerateSound(0);
        killSound = GenerateSound(1);
        swingSound = GenerateSound(2);
    }

    AudioClip GenerateSound(int type)
    {
        int rate = 44100;

        float duration = type == 0
            ? 0.65f
            : type == 1 ? 0.48f : 0.18f;

        int count = Mathf.CeilToInt(rate * duration);

        float[] data = new float[count];

        System.Random rng = new System.Random(456);

        float filteredNoise = 0;

        for (int i = 0; i < count; i++)
        {
            float t = (float)i / rate;

            float noise = (float)rng.NextDouble() * 2f - 1f;

            filteredNoise = Mathf.Lerp(
                filteredNoise, noise, 0.18f);

            float sample = 0;

            if (type == 0)
            {
                // Металлический звон
                sample += Mathf.Sin(t * 1310f * 6.283f)
                    * 0.32f * Mathf.Exp(-8f * t);

                sample += Mathf.Sin(t * 1973f * 6.283f)
                    * 0.22f * Mathf.Exp(-10f * t);

                sample += Mathf.Sin(t * 2870f * 6.283f)
                    * 0.14f * Mathf.Exp(-13f * t);

                sample += noise * 0.55f
                    * Mathf.Exp(-65f * t);

                sample += Mathf.Sin(t * 180f * 6.283f)
                    * 0.25f * Mathf.Exp(-25f * t);
            }
            else if (type == 1)
            {
                // Тяжёлый смертельный удар
                sample += Mathf.Sin(
                    6.283f * (120f * t - 90f * t * t))
                    * 0.75f * Mathf.Exp(-11f * t);

                sample += filteredNoise * 1.8f
                    * Mathf.Exp(-13f * t);

                sample += noise * 0.5f
                    * Mathf.Exp(-45f * t);

                sample += Mathf.Sin(t * 870f * 6.283f)
                    * 0.22f * Mathf.Exp(-20f * t);

                sample += Mathf.Sin(t * 63f * 6.283f)
                    * 0.5f * Mathf.Exp(-9f * t);
            }
            else
            {
                // Свист копья
                float envelope =
                    Mathf.Sin(Mathf.PI * t / duration);

                sample = filteredNoise
                    * envelope * 0.85f;
            }

            float fade = Mathf.Clamp01(
                (duration - t) / 0.015f);

            data[i] = Mathf.Clamp(
                sample * fade, -0.95f, 0.95f);
        }

        AudioClip clip = AudioClip.Create(
            "Bogdan Sound " + type,
            count, 1, rate, false);

        clip.SetData(data, 0);

        return clip;
    }

    void Update()
    {
        if (!ready || game == null)
            return;

        // Убираем смещение предыдущего кадра
        if (cam != null)
        {
            cam.transform.position -= lastShake;
            lastShake = Vector3.zero;
        }

        float attack = game.AttackTimer;
        bool hit = game.HitThisAttack;
        bool dead = game.KnightDead;

        // Начало новой атаки
        if (attack > previousAttack + 0.05f)
        {
            if (audioSource != null && swingSound != null)
                audioSource.PlayOneShot(swingSound, 0.55f);
            previousHit = false;
        }

        // Реальное попадание
        if (hit && !previousHit && attack > 0)
        {
            Impact(dead);
        }

        previousHit = hit;
        previousAttack = attack;
    }

    void Impact(bool killed)
    {
        if (player == null || knight == null)
            return;

        float side = Mathf.Sign(
            player.position.x - knight.position.x);

        if (side == 0)
            side = -1;

        Vector3 hitPosition = new Vector3(
            knight.position.x + side * 0.6f,
            player.position.y + 1.08f,
            0);

        if (killed)
        {
            audioSource.PlayOneShot(killSound, 1f);

            StartShake(0.23f, 0.22f);

            StartCoroutine(HitStop(0.11f));

            StartCoroutine(WhiteFlash(0.16f));

            CreateSparks(hitPosition, 32, true);

            StartCoroutine(ImpactLight(
                hitPosition, 2.4f, 0.18f));
        }
        else
        {
            audioSource.PlayOneShot(metalSound, 0.85f);

            StartShake(0.08f, 0.12f);

            StartCoroutine(HitStop(0.045f));

            StartCoroutine(WhiteFlash(0.09f));

            CreateSparks(hitPosition, 17, false);

            StartCoroutine(ImpactLight(
                hitPosition, 1.4f, 0.12f));
        }
    }

    IEnumerator WhiteFlash(float duration)
    {
        if (armor == null)
            yield break;

        // Копия силуэта, чтобы вспышка работала
        // даже после исчезновения рыцаря
        GameObject flash = Instantiate(
            armor.gameObject,
            armor.position,
            armor.rotation);

        flash.name = "White Hit Flash";
        flash.SetActive(true);

        SpriteRenderer[] parts =
            flash.GetComponentsInChildren<SpriteRenderer>(true);

        foreach (SpriteRenderer part in parts)
        {
            part.color = Color.white;
            part.sortingOrder += 50;
        }

        float elapsed = 0;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;

            float alpha = 1f -
                Mathf.Clamp01(elapsed / duration);

            foreach (SpriteRenderer part in parts)
            {
                if (part != null)
                {
                    part.color = new Color(
                        1, 1, 1, alpha);
                }
            }

            yield return null;
        }

        Destroy(flash);
    }

    IEnumerator ImpactLight(
        Vector3 position,
        float size,
        float duration)
    {
        Transform horizontal = CreateParticle(
            position, Color.white, 100);

        Transform vertical = CreateParticle(
            position, Color.white, 101);

        Transform diagonal = CreateParticle(
            position, Color.white, 102);

        diagonal.rotation =
            Quaternion.Euler(0, 0, 45);

        float elapsed = 0;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(elapsed / duration);

            float scale = (1f - t) * size;

            if (horizontal != null)
                horizontal.localScale = new Vector3(
                    scale * 1.6f, scale * 0.09f, 1);

            if (vertical != null)
                vertical.localScale = new Vector3(
                    scale * 0.09f, scale, 1);

            if (diagonal != null)
                diagonal.localScale = new Vector3(
                    scale * 0.07f, scale * 0.8f, 1);

            yield return null;
        }

        if (horizontal != null) Destroy(horizontal.gameObject);
        if (vertical != null) Destroy(vertical.gameObject);
        if (diagonal != null) Destroy(diagonal.gameObject);
    }

    Transform CreateParticle(
        Vector3 position,
        Color color,
        int order)
    {
        GameObject obj = new GameObject("Impact Particle");

        obj.transform.position = position;

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();

        sr.sprite = pixel;
        sr.color = color;
        sr.sortingOrder = order;

        return obj.transform;
    }

    void CreateSparks(
        Vector3 position,
        int amount,
        bool killed)
    {
        for (int i = 0; i < amount; i++)
        {
            Color color;

            if (i % 3 == 0)
                color = Color.white;
            else if (i % 3 == 1)
                color = new Color(1f, 0.72f, 0.22f);
            else
                color = new Color(1f, 0.91f, 0.55f);

            Transform spark = CreateParticle(
                position, color, 95);

            float angle = Random.Range(0f, Mathf.PI * 2f);

            float speed = killed
                ? Random.Range(5f, 14f)
                : Random.Range(3f, 9f);

            Vector3 velocity = new Vector3(
                Mathf.Cos(angle) * speed,
                Mathf.Sin(angle) * speed + 2f,
                0);

            StartCoroutine(
                AnimateSpark(spark, velocity, color));
        }
    }

    IEnumerator AnimateSpark(
        Transform spark,
        Vector3 velocity,
        Color color)
    {
        float duration = Random.Range(0.15f, 0.42f);

        float length = Random.Range(0.12f, 0.38f);

        float elapsed = 0;

        SpriteRenderer sr =
            spark.GetComponent<SpriteRenderer>();

        while (elapsed < duration && spark != null)
        {
            float dt = Time.unscaledDeltaTime;

            elapsed += dt;

            float life = 1f -
                Mathf.Clamp01(elapsed / duration);

            velocity.y -= 22f * dt;

            spark.position += velocity * dt;

            spark.localScale = new Vector3(
                length * life,
                0.045f * life,
                1);

            spark.rotation = Quaternion.Euler(
                0, 0,
                Mathf.Atan2(velocity.y, velocity.x)
                * Mathf.Rad2Deg);

            color.a = life;

            if (sr != null)
                sr.color = color;

            yield return null;
        }

        if (spark != null)
            Destroy(spark.gameObject);
    }

    void StartShake(float power, float duration)
    {
        shakePower = power;
        shakeTimer = duration;
        shakeDuration = duration;
    }

    void LateUpdate()
    {
        if (!ready || cam == null)
            return;

        if (shakeTimer > 0)
        {
            shakeTimer -= Time.unscaledDeltaTime;

            float intensity = Mathf.Clamp01(
                shakeTimer / shakeDuration);

            Vector2 offset =
                Random.insideUnitCircle
                * shakePower
                * intensity;

            lastShake = new Vector3(
                offset.x, offset.y, 0);

            cam.transform.position += lastShake;
        }
    }

    IEnumerator HitStop(float duration)
    {
        if (stoppingTime || Time.timeScale <= 0)
            yield break;

        stoppingTime = true;

        originalTimeScale = Time.timeScale;

        Time.timeScale = 0f;

        yield return new WaitForSecondsRealtime(duration);

        if (BogdanApocalypse.Instance == null || BogdanApocalypse.Instance.State != 6)
            Time.timeScale = originalTimeScale;

        stoppingTime = false;
    }

    void OnDisable()
    {
        if (stoppingTime)
        {
            if (BogdanApocalypse.Instance == null || BogdanApocalypse.Instance.State != 6)
                Time.timeScale = originalTimeScale;
            stoppingTime = false;
        }

        if (cam != null)
            cam.transform.position -= lastShake;

        lastShake = Vector3.zero;
    }
}