using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DefaultExecutionOrder(900)]
public class BogdanGifts : MonoBehaviour
{
    static BogdanGifts instance;
    public static BogdanGifts Instance => instance;
    public bool Ready => ready;
    public void ClearMissilesPublic() => ClearMissiles();
    public void PublicDamageEnemy(object enemy, int damage) => DamageEnemy(enemy, damage);
    public void PublicDamageBoss(int damage) => DamageBoss(damage);

    BogdanApocalypse apocalypse;
    BogdanExpansion expansion;
    BogdanAdventure adventure;
    BogdanSaveRoom save;
    OstrieGenerator game;

    Transform player;
    Transform body;

    Sprite pixel;
    AudioSource audioFX;

    AudioClip throwSound;
    AudioClip explosionSound;
    AudioClip unlockSound;
    AudioClip auraSound;

    IList enemies;

    bool ready;

    int count;
    int previousCount;
    int previousState;
    int previousZone;

    float spearCD;
    float turnipCD;
    float auraCD;
    float rainCD;

    float auraTime;
    float auraHitTimer;
    float auraAngle;

    float rainTime;
    float rainTick;

    float unlockTimer;
    string unlocked = "";
    float giftDamageAccum;

    bool showSkills;

    int ScaleGiftDamage(int baseDamage)
    {
        float mult = BogdanForge.Instance != null ? BogdanForge.Instance.GiftsDamageMult : 1f;
        if (mult <= 1.0001f)
            return baseDamage;

        float scaled = baseDamage * mult;
        giftDamageAccum += scaled;
        int finalDmg = Mathf.Max(baseDamage, Mathf.FloorToInt(giftDamageAccum + 0.0001f));
        giftDamageAccum = Mathf.Max(0f, giftDamageAccum - finalDmg);
        return finalDmg;
    }

    readonly string[] skillNames =
    {
        "МЕТКОЕ КОПЬЁ",
        "РАБОТЯГА",
        "БОЕВАЯ РЕПА",
        "ПРОБИВАНИЕ",
        "АУРА КОПЬЯ",
        "ЗАКАЛЁННАЯ СТАЛЬ",
        "УРОЖАЙ",
        "КРЕСТЬЯНСКАЯ ВЫНОСЛИВОСТЬ",
        "ТРЕТЬЯ РУКА",
        "ДВОЙНОЙ БРОСОК",
        "ОТМЕНА ПОДКРУТКИ",
        "БОЖЕСТВЕННЫЙ ОГОРОД"
    };

    readonly string[] descriptions =
    {
        "Q — бросить копьё во врага",
        "Ускоренная перезарядка копья",
        "Z — бросить взрывную репу",
        "Копьё пробивает нескольких врагов",
        "X — призвать вращающиеся копья",
        "Дополнительный урон броска",
        "Увеличенный взрыв репы",
        "Аура действует 8 секунд",
        "Третье вращающееся копьё",
        "Два копья за один бросок",
        "Перезарядка способностей быстрее",
        "V — дождь из небесных копий"
    };

    class Altar
    {
        public int zone;
        public Vector3 position;
        public int[] bosses;

        public Transform symbol;
        public Transform glow;
    }

    class Missile
    {
        public Transform root;

        public Vector3 velocity;

        public float life;
        public float startY;

        public int type;
        public int damage;

        public bool bossHit;

        public HashSet<object> targets =
            new HashSet<object>();
    }

    List<Altar> altars = new List<Altar>();

    List<Missile> missiles = new List<Missile>();

    List<Transform> auraSpears =
        new List<Transform>();

    BindingFlags flags =
        BindingFlags.Instance |
        BindingFlags.NonPublic |
        BindingFlags.Public;

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (FindFirstObjectByType<BogdanGifts>() != null)
            return;

        new GameObject("BOGDAN - Divine Gifts")
            .AddComponent<BogdanGifts>();
    }

    object Get(object target, string field)
    {
        if (target == null) return null;
        FieldInfo f = target.GetType().GetField(field, flags);
        return f != null ? f.GetValue(target) : null;
    }

    void Set(object target, string field, object value)
    {
        if (target == null) return;
        FieldInfo f = target.GetType().GetField(field, flags);
        if (f != null) f.SetValue(target, value);
    }

    IEnumerator Start()
    {
        instance = this;

        while (true)
        {
            apocalypse =
                FindFirstObjectByType<BogdanApocalypse>();

            game =
                FindFirstObjectByType<OstrieGenerator>();

            expansion =
                FindFirstObjectByType<BogdanExpansion>();

            adventure =
                FindFirstObjectByType<BogdanAdventure>();

            save =
                FindFirstObjectByType<BogdanSaveRoom>();

            if (apocalypse != null &&
                game != null &&
                expansion != null &&
                adventure != null &&
                save != null)
                break;

            yield return null;
        }

        while (!(bool)Get(apocalypse, "ready"))
            yield return null;

        player = (Transform)Get(game, "player");
        body = (Transform)Get(game, "body");

        enemies = (IList)Get(expansion, "enemies");

        CreatePixel();
        CreateAudio();
        CreateAltars();

        previousCount = GetCount();
        count = previousCount;

        previousState = State();
        previousZone = Zone();

        ready = true;

        Debug.Log("DIVINE GIFTS 0.9 READY");
    }

    int State()
    {
        return (int)Get(apocalypse, "state");
    }

    int Zone()
    {
        if ((bool)Get(save, "inside"))
            return -1;

        int room = (int)Get(adventure, "room");

        return room >= 4
            ? room
            : (int)Get(expansion, "zone");
    }

    int GetCount()
    {
        int mask = (int)Get(apocalypse, "defeated");

        int result = 0;

        for (int i = 0; i < 12; i++)
        {
            if ((mask & (1 << i)) != 0)
                result++;
        }

        return result;
    }

    // Новая система вызова боссов
    public static int Next(BogdanApocalypse source)
    {
        if (instance == null || !instance.ready)
            return -1;

        return instance.FindBoss();
    }

    int FindBoss()
    {
        if (!(bool)Get(game, "knightDead"))
            return -1;

        int zone = Zone();

        if (zone <= 0)
            return -1;

        int mask = (int)Get(apocalypse, "defeated");

        foreach (Altar altar in altars)
        {
            if (altar.zone != zone)
                continue;

            if (Mathf.Abs(
                player.position.x - altar.position.x) > 2.1f)
                continue;

            if (Mathf.Abs(
                player.position.y - altar.position.y) > 1.5f)
                continue;

            foreach (int id in altar.bosses)
            {
                if ((mask & (1 << id)) == 0)
                    return id;
            }

            if (zone == 5 &&
                GetCount() == 12 &&
                (mask & (1 << 12)) == 0)
                return 12;
        }

        return -1;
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

    Color C(string hex)
    {
        ColorUtility.TryParseHtmlString(
            "#" + hex, out Color color);

        return color;
    }

    Transform Box(
        string name,
        float x, float y,
        float w, float h,
        string color,
        int order,
        Transform parent = null)
    {
        GameObject obj = new GameObject(name);

        obj.transform.SetParent(parent, false);

        obj.transform.localPosition =
            new Vector3(x, y, 0);

        obj.transform.localScale =
            new Vector3(w, h, 1);

        SpriteRenderer sr =
            obj.AddComponent<SpriteRenderer>();

        sr.sprite = pixel;
        sr.color = C(color);
        sr.sortingOrder = order;

        return obj.transform;
    }

    Transform Group(string name, Vector3 position)
    {
        Transform obj = new GameObject(name).transform;

        obj.position = position;

        return obj;
    }

    // ------------------------
    // АЛТАРИ
    // ------------------------

    void CreateAltars()
    {
        // Проклятый лес
        AddAltar(
            1, 38, 16,
            new int[] { 0, 1 });

        // Цитадель
        AddAltar(
            2, 38, 32,
            new int[] { 2, 3, 4 });

        // Казино
        AddAltar(
            3, 38, 48,
            new int[] { 5, 6 });

        // Вершина шахт
        AddAltar(
            4, 8, 78.8f,
            new int[] { 7, 8 });

        // Вершина колокольни
        AddAltar(
            5, 6, 113.3f,
            new int[] { 9, 10, 11 });
    }

    void AddAltar(
        int zone,
        float x,
        float y,
        int[] ids)
    {
        Altar altar = new Altar();

        altar.zone = zone;
        altar.bosses = ids;
        altar.position = new Vector3(x, y, 0);

        altars.Add(altar);

        Transform root = Group(
            "Altar of the Apostles",
            altar.position);

        Box("Base", 0, 0.15f,
            3.2f, 0.3f,
            "534143", 5, root);

        Box("Stone", 0, 0.4f,
            2.7f, 0.3f,
            "786156", 6, root);

        Box("Gold", 0, 0.58f,
            2.8f, 0.08f,
            "D9B169", 7, root);

        Box("Altar", 0, 1,
            1.45f, 0.85f,
            "403341", 7, root);

        Box("Top", 0, 1.48f,
            2, 0.18f,
            "9B7952", 8, root);

        for (int i = -1; i <= 1; i += 2)
        {
            Box("Pillar",
                i * 1.38f, 1.6f,
                0.2f, 3.2f,
                "6D5351", 7, root);

            Box("Pillar light",
                i * 1.38f, 3.25f,
                0.36f, 0.25f,
                "E4B762", 8, root);

            Box("Flame",
                i * 1.38f, 3.58f,
                0.19f, 0.42f,
                "FFAD53", 9, root);
        }

        altar.glow = Box(
            "Divine glow",
            0, 2.5f,
            2.3f, 2.3f,
            "FFD76723", 9, root);

        altar.symbol = new GameObject(
            "Seal").transform;

        altar.symbol.SetParent(root, false);

        altar.symbol.localPosition =
            new Vector3(0, 2.5f, 0);

        for (int i = 0; i < 16; i++)
        {
            float a = i * Mathf.PI * 2 / 16;

            Box("Rune",
                Mathf.Cos(a) * 0.78f,
                Mathf.Sin(a) * 0.78f,
                0.09f, 0.17f,
                "EFC477", 10, altar.symbol)
                .localRotation = Quaternion.Euler(
                    0, 0,
                    a * Mathf.Rad2Deg);
        }

        Box("Seal center",
            0, 0,
            0.14f, 1.1f,
            "FFF0B3", 11, altar.symbol);

        Box("Seal center",
            0, 0.17f,
            0.85f, 0.14f,
            "FFF0B3", 11, altar.symbol);
    }

    void AnimateAltars(float dt)
    {
        int mask = (int)Get(apocalypse, "defeated");

        foreach (Altar altar in altars)
        {
            bool completed = true;

            foreach (int id in altar.bosses)
            {
                if ((mask & (1 << id)) == 0)
                    completed = false;
            }

            if (altar.zone == 5 &&
                count == 12 &&
                (mask & (1 << 12)) == 0)
                completed = false;

            altar.symbol.Rotate(
                0, 0,
                dt * (completed ? 8 : 30));

            altar.symbol.localPosition =
                new Vector3(
                    0,
                    2.5f + Mathf.Sin(Time.time * 2)
                    * 0.12f,
                    0);

            SpriteRenderer sr =
                altar.glow.GetComponent<SpriteRenderer>();

            sr.color = completed
                ? new Color(0.3f, 0.9f, 0.7f, 0.14f)
                : new Color(
                    1, 0.76f, 0.28f,
                    0.12f + Mathf.Sin(Time.time * 3)
                    * 0.035f);
        }
    }

    // ------------------------
    // ЗВУКИ
    // ------------------------

    void CreateAudio()
    {
        audioFX = gameObject.AddComponent<AudioSource>();

        audioFX.playOnAwake = false;
        audioFX.spatialBlend = 0;

        throwSound = Sound(280, 95, 0.12f);
        explosionSound = Sound(130, 32, 0.32f);
        unlockSound = Sound(330, 990, 0.65f);
        auraSound = Sound(220, 660, 0.45f);
    }

    AudioClip Sound(float start, float end, float time)
    {
        int rate = 22050;

        int size = (int)(rate * time);

        float[] data = new float[size];

        float phase = 0;

        for (int i = 0; i < size; i++)
        {
            float t = (float)i / size;

            float freq = Mathf.Lerp(start, end, t);

            phase += 6.283185f * freq / rate;

            float env = Mathf.Sin(Mathf.PI * t)
                * Mathf.Exp(-1.7f * t);

            data[i] =
                (Mathf.Sin(phase) * 0.55f +
                Mathf.Sin(phase * 2) * 0.13f) * env;
        }

        AudioClip clip = AudioClip.Create(
            "Divine sound",
            size, 1, rate, false);

        clip.SetData(data, 0);

        return clip;
    }

    // ------------------------
    // СПОСОБНОСТИ
    // ------------------------

    Transform CreateSpear(Vector3 position)
    {
        Transform root = Group(
            "Divine Spear", position);

        Box("Wood", -0.35f, 0,
            1.9f, 0.09f,
            "9D7543", 70, root);

        Box("Light", -0.35f, 0.03f,
            1.9f, 0.025f,
            "EDC889", 71, root);

        Box("Binding", 0.5f, 0,
            0.23f, 0.15f,
            "674528", 72, root);

        Box("Blade", 0.75f, 0,
            0.42f, 0.19f,
            "D6DCE3", 73, root);

        Box("Tip", 1, 0,
            0.22f, 0.08f,
            "FFF4C9", 74, root);

        return root;
    }

    void ThrowSpear(float height)
    {
        float facing = Mathf.Sign(body.localScale.x);

        Vector3 position = player.position +
            new Vector3(facing * 0.6f, height, 0);

        Missile m = new Missile();

        m.root = CreateSpear(position);

        m.root.localScale =
            new Vector3(facing, 1, 1);

        m.velocity = Vector3.right * facing * 17f;

        m.type = 0;
        m.damage = ScaleGiftDamage(count >= 6 ? 3 : 2);
        m.life = 1.15f;

        missiles.Add(m);
    }

    void ThrowTurnip()
    {
        float facing = Mathf.Sign(body.localScale.x);

        Missile m = new Missile();

        Vector3 position =
            player.position + Vector3.up * 1.4f;

        m.root = Group("Explosive Turnip", position);

        Box("Turnip", 0, 0,
            0.49f, 0.43f,
            "D9B47A", 72, m.root);

        Box("Turnip top", 0, 0.15f,
            0.43f, 0.2f,
            "B9719B", 73, m.root);

        Box("Turnip bottom", 0, -0.25f,
            0.17f, 0.18f,
            "E9D3A1", 73, m.root);

        Box("Leaf", -0.1f, 0.37f,
            0.12f, 0.32f,
            "62A54D", 74, m.root)
            .localRotation =
                Quaternion.Euler(0, 0, 30);

        Box("Leaf", 0.1f, 0.37f,
            0.12f, 0.32f,
            "7FC35A", 74, m.root)
            .localRotation =
                Quaternion.Euler(0, 0, -30);

        m.velocity = new Vector3(
            facing * 7.5f, 7.5f, 0);

        m.type = 1;
        m.life = 1.3f;
        m.damage = 4;
        m.startY = player.position.y;

        missiles.Add(m);

        audioFX.PlayOneShot(throwSound, 0.55f);
    }

    void ActivateAura()
    {
        ClearAura();

        auraTime = count >= 8 ? 8 : 5;
        auraHitTimer = 0;

        int amount = count >= 9 ? 3 : 2;

        for (int i = 0; i < amount; i++)
        {
            Transform s = CreateSpear(
                player.position + Vector3.up);

            foreach (SpriteRenderer sr in
                s.GetComponentsInChildren<SpriteRenderer>())
            {
                sr.color = Color.Lerp(
                    sr.color,
                    new Color(0.5f, 0.87f, 1f),
                    0.65f);
            }

            auraSpears.Add(s);
        }

        audioFX.PlayOneShot(auraSound, 0.7f);
    }

    void UpdateAura(float dt)
    {
        if (auraTime <= 0)
            return;

        auraTime -= dt;
        auraHitTimer -= dt;
        auraAngle += dt * 4.7f;

        Vector3 center = player.position +
            Vector3.up * 1.1f;

        for (int i = 0; i < auraSpears.Count; i++)
        {
            float a = auraAngle +
                i * Mathf.PI * 2 / auraSpears.Count;

            Transform obj = auraSpears[i];

            obj.position = center +
                new Vector3(
                    Mathf.Cos(a) * 2.15f,
                    Mathf.Sin(a) * 1.15f,
                    0);

            obj.rotation =
                Quaternion.Euler(
                    0, 0,
                    a * Mathf.Rad2Deg + 90);
        }

        if (auraHitTimer <= 0)
        {
            auraHitTimer = 0.62f;

            AreaDamage(center, 2.75f, ScaleGiftDamage(1));
        }

        if (auraTime <= 0)
            ClearAura();
    }

    void ClearAura()
    {
        foreach (Transform s in auraSpears)
        {
            if (s != null)
                Destroy(s.gameObject);
        }

        auraSpears.Clear();
        auraTime = 0;
    }

    void StartRain()
    {
        rainTime = 3.8f;
        rainTick = 0;

        audioFX.PlayOneShot(unlockSound, 0.75f);
    }

    void UpdateRain(float dt)
    {
        if (rainTime <= 0)
            return;

        rainTime -= dt;
        rainTick -= dt;

        if (rainTick > 0)
            return;

        rainTick = 0.155f;

        float x = player.position.x +
            Random.Range(-6f, 6f);

        if (State() == 3)
        {
            Transform boss =
                (Transform)Get(apocalypse, "boss");

            if (boss != null && Random.value < 0.45f)
            {
                x = boss.position.x +
                    Random.Range(-1.1f, 1.1f);
            }
        }

        Vector3 position = new Vector3(
            x, player.position.y + 8, 0);

        Missile m = new Missile();

        m.root = CreateSpear(position);

        m.root.rotation =
            Quaternion.Euler(0, 0, -90);

        m.velocity = Vector3.down * 15;

        m.type = 2;
        m.damage = ScaleGiftDamage(1);
        m.life = 0.85f;

        missiles.Add(m);
    }

    // ------------------------
    // УРОН
    // ------------------------

    Vector3 EnemyCenter(object enemy)
    {
        Transform root = (Transform)Get(enemy, "root");

        int type = (int)Get(enemy, "type");

        return root.position +
            Vector3.up * (type == 0 ? 1 : 0);
    }

    void DamageEnemy(object enemy, int damage)
    {
        if (enemy == null || expansion == null)
            return;

        if (Get(enemy, "dead") is bool isDead && isDead)
            return;

        int curHp = Get(enemy, "hp") is int hVal ? hVal : 0;
        int hp = curHp - damage;

        Set(enemy, "hp", hp);

        // Не сбиваем hurt = 9999f у спец. врагов BogdanCampaign, иначе старый ИИ BogdanExpansion перехватит их!
        bool isSpecial = (BogdanCampaign.Instance != null && BogdanCampaign.Instance.IsSpecialEnemy(enemy))
            || (Get(enemy, "hurt") is float curHurt && curHurt > 100f);

        if (!isSpecial)
            Set(enemy, "hurt", 0.17f);

        Vector3 position = EnemyCenter(enemy);

        Burst(position, 6, "FFFFFF");

        if (hp <= 0)
        {
            expansion.KillEnemyDirect(enemy);
        }
        else
        {
            expansion.FlashEnemyDirect(enemy);
        }
    }

    void DamageBoss(int damage)
    {
        if (apocalypse == null || State() != 3)
            return;

        if (apocalypse.CounterStanceActive)
        {
            apocalypse.TriggerCounterRetaliation();
            return;
        }

        int max = apocalypse.BossMaxHP;
        int clamped = BogdanBossScaling.ClampPlayerHitOnBoss(damage, max);
        int hp = apocalypse.BossHP - clamped;

        apocalypse.BossHP = hp;
        apocalypse.FlashTimer = 0.11f;

        if (hp <= max / 2 && !apocalypse.SecondPhase)
        {
            apocalypse.SecondPhase = true;
            apocalypse.PublicNotice("ВТОРАЯ ФАЗА");
        }

        Transform boss = apocalypse.BossTransform;

        if (boss != null)
        {
            Burst(
                boss.position + Vector3.up * 1.6f,
                10, "FFE4A2");
        }

        if (audioFX != null && explosionSound != null)
            audioFX.PlayOneShot(explosionSound, 0.38f);

        if (hp <= 0)
        {
            apocalypse.PublicWinBoss();
        }
    }

    void AreaDamage(Vector3 position, float radius, int damage)
    {
        if (State() == 3)
        {
            Transform boss = apocalypse != null ? apocalypse.BossTransform : null;

            if (boss == null)
                return;

            Vector3 center =
                boss.position + Vector3.up * 1.5f;

            if (Vector3.Distance(position, center)
                < radius + 0.65f)
            {
                DamageBoss(damage);
            }

            return;
        }

        if (State() == 2 && BogdanStoryAndZones.IsInAbyss && BogdanAbyssBosses.Instance != null)
        {
            BogdanAbyssBosses.Instance.TryDamageFromPoint(position, radius, radius, damage);
        }

        if (State() == 2 && BogdanStoryAndZones.IsInShop && BogdanShop.Instance != null)
        {
            BogdanShop.Instance.TryDamageRomanFromPoint(position, radius, radius, damage);
        }

        if (enemies == null)
            return;

        int zone = Zone();

        foreach (object enemy in enemies)
        {
            if (enemy == null || (Get(enemy, "dead") is bool dead && dead))
                continue;

            if (!(Get(enemy, "zone") is int ez) || ez != zone)
                continue;

            if (Vector3.Distance(
                position, EnemyCenter(enemy)) < radius)
            {
                DamageEnemy(enemy, damage);
            }
        }
    }

    void Explode(Missile m)
    {
        float radius = count >= 7 ? 3.5f : 2.4f;

        Vector3 position = m.root.position;

        AreaDamage(position, radius, ScaleGiftDamage(4));

        Burst(position, 30, "FFB64D");
        Burst(position, 18, "FFF0A6");

        StartCoroutine(ExplosionRing(position, radius));

        audioFX.PlayOneShot(explosionSound, 1);

        m.life = 0;
    }

    IEnumerator ExplosionRing(Vector3 position, float radius)
    {
        List<Transform> ring = new List<Transform>();

        for (int i = 0; i < 24; i++)
        {
            ring.Add(Box(
                "Explosion",
                position.x, position.y,
                0.12f, 0.12f,
                "FFD676", 95));
        }

        float t = 0;

        while (t < 0.25f)
        {
            t += Time.deltaTime;

            float progress = Mathf.Clamp01(t / 0.25f);

            for (int i = 0; i < ring.Count; i++)
            {
                if (ring[i] == null) continue;
                float a = i * Mathf.PI * 2 / ring.Count;

                ring[i].position = position +
                    new Vector3(
                        Mathf.Cos(a),
                        Mathf.Sin(a), 0)
                    * radius * progress;

                ring[i].localScale =
                    Vector3.one * (1 - progress) * 0.2f;
            }

            yield return null;
        }

        foreach (Transform p in ring)
        {
            if (p != null)
                Destroy(p.gameObject);
        }
    }

    void UpdateMissiles(float dt)
    {
        int zone = Zone();

        for (int i = missiles.Count - 1; i >= 0; i--)
        {
            Missile m = missiles[i];
            if (m == null || m.root == null)
            {
                missiles.RemoveAt(i);
                continue;
            }

            m.life -= dt;

            if (m.type == 1)
            {
                m.velocity.y -= 22f * dt;

                m.root.Rotate(0, 0, 360 * dt);
            }

            m.root.position += m.velocity * dt;

            Vector3 pos = m.root.position;

            bool collide = false;

            if (State() == 3)
            {
                Transform boss =
                    (Transform)Get(apocalypse, "boss");

                if (boss != null && !m.bossHit)
                {
                    Vector3 target =
                        boss.position + Vector3.up * 1.7f;

                    if (Mathf.Abs(pos.x - target.x) < 1.1f &&
                        Mathf.Abs(pos.y - target.y) < 1.8f)
                    {
                        if (m.type == 1)
                        {
                            collide = true;
                        }
                        else
                        {
                            m.bossHit = true;
                            DamageBoss(m.damage);

                            m.life = 0;
                        }
                    }
                }
            }
            else if (State() == 2)
            {
                // Проверка попадания по боссам Затопленной Пучины (Мегалодон / Посейдон)
                if (BogdanStoryAndZones.IsInAbyss && !m.bossHit && BogdanAbyssBosses.Instance != null)
                {
                    if (BogdanAbyssBosses.Instance.TryDamageFromPoint(pos, 0.55f, 0.65f, m.type == 1 ? 0 : m.damage))
                    {
                        if (m.type == 1)
                        {
                            collide = true;
                        }
                        else
                        {
                            m.bossHit = true;
                            if (count < 4 || m.type == 2)
                                m.life = 0;
                        }
                    }
                }

                // Проверка попадания по Барыге Роману во время дуэли в Лавке
                if (!collide && m.life > 0 && BogdanStoryAndZones.IsInShop && !m.bossHit && BogdanShop.Instance != null)
                {
                    if (BogdanShop.Instance.TryDamageRomanFromPoint(pos, 0.55f, 0.65f, m.type == 1 ? 0 : m.damage))
                    {
                        if (m.type == 1)
                        {
                            collide = true;
                        }
                        else
                        {
                            m.bossHit = true;
                            if (count < 4 || m.type == 2)
                                m.life = 0;
                        }
                    }
                }

                if (!collide && m.life > 0 && enemies != null)
                {
                    foreach (object enemy in enemies)
                    {
                        if (enemy == null || (Get(enemy, "dead") is bool dead && dead))
                            continue;

                        if (!(Get(enemy, "zone") is int ez) || ez != zone)
                            continue;

                        if (m.targets.Contains(enemy))
                            continue;

                        Vector3 target = EnemyCenter(enemy);

                        if (Mathf.Abs(pos.x - target.x) < 0.8f &&
                            Mathf.Abs(pos.y - target.y) < 0.85f)
                        {
                            if (m.type == 1)
                            {
                                collide = true;
                                break;
                            }

                            DamageEnemy(enemy, m.damage);

                            m.targets.Add(enemy);

                            if (count < 4 || m.type == 2)
                            {
                                m.life = 0;
                                break;
                            }
                        }
                    }
                }
            }

            if (m.type == 1)
            {
                if (collide ||
                    m.life <= 0 ||
                    (pos.y < m.startY + 0.25f &&
                     m.velocity.y < 0))
                {
                    Explode(m);
                }
            }

            if (m.life <= 0)
            {
                if (m.root != null)
                    Destroy(m.root.gameObject);
                missiles.RemoveAt(i);
            }

            if (State() != 2 && State() != 3)
                return;
        }
    }

    void ClearMissiles()
    {
        foreach (Missile m in missiles)
        {
            if (m != null && m.root != null)
                Destroy(m.root.gameObject);
        }

        missiles.Clear();

        ClearAura();

        rainTime = 0;
    }

    // ------------------------
    // ЧАСТИЦЫ
    // ------------------------

    void Burst(Vector3 position, int amount, string color)
    {
        for (int i = 0; i < amount; i++)
        {
            Transform p = Box(
                "Divine particles",
                position.x, position.y,
                0.1f, 0.1f,
                color, 98);

            Vector3 velocity = new Vector3(
                Random.Range(-5f, 5f),
                Random.Range(-2f, 7f),
                0);

            StartCoroutine(Particle(p, velocity));
        }
    }

    IEnumerator Particle(Transform p, Vector3 velocity)
    {
        float duration = Random.Range(0.2f, 0.55f);

        float t = 0;

        while (t < duration && p != null)
        {
            float dt = Time.deltaTime;

            t += dt;

            velocity.y -= 13f * dt;

            p.position += velocity * dt;

            p.localScale = Vector3.one *
                Mathf.Max(0, 1f - t / duration) * 0.13f;

            yield return null;
        }

        if (p != null)
            Destroy(p.gameObject);
    }

    // ------------------------
    // ОБНОВЛЕНИЕ
    // ------------------------

    void Update()
    {
        if (!ready || player == null)
            return;

        int state = State();
        int zone = Zone();

        float dt = Time.deltaTime;

        count = GetCount();

        if (count > previousCount &&
            state == 4 &&
            count <= 12)
        {
            unlocked = skillNames[count - 1] +
                "\n" + descriptions[count - 1];

            unlockTimer = 5;

            audioFX.PlayOneShot(unlockSound, 0.75f);
        }

        previousCount = count;

        if (state != previousState || zone != previousZone)
        {
            if (state != 6 && previousState != 6)
            {
                ClearMissiles();
                showSkills = false;
            }

            if (state == 3 && previousState != 6)
            {
                spearCD = 0;
                turnipCD = 0;
                auraCD = 0;
                rainCD = 0;
            }

            previousState = state;
            previousZone = zone;
        }

        unlockTimer -= Time.unscaledDeltaTime;

        if (state != 2 && state != 3)
            return;

        if (zone == -1)
            return;

        AnimateAltars(dt);

        if (BogdanCutscenes.IsPlaying || BogdanAbyssBosses.IsCodePanelOpen)
            return;

        if (BogdanStoryAndZones.IsInDialogue || BogdanForge.IsOpen)
        {
            UpdateAura(dt);
            UpdateRain(dt);
            UpdateMissiles(dt);
            return;
        }

        bool q = false;
        bool z = false;
        bool x = false;
        bool v = false;
        bool skills = false;

#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;

        if (k != null)
        {
            q = k.qKey.wasPressedThisFrame;
            z = k.zKey.wasPressedThisFrame;
            x = k.xKey.wasPressedThisFrame;
            v = k.vKey.wasPressedThisFrame;
            skills = k.kKey.wasPressedThisFrame;
        }
#else
        q = Input.GetKeyDown(KeyCode.Q);
        z = Input.GetKeyDown(KeyCode.Z);
        x = Input.GetKeyDown(KeyCode.X);
        v = Input.GetKeyDown(KeyCode.V);
        skills = Input.GetKeyDown(KeyCode.K);
#endif

        if (skills)
            showSkills = !showSkills;

        float reduction = (count >= 11 ? 0.7f : 1f) * (BogdanShop.Instance != null ? BogdanShop.Instance.GiftsCooldownMult : 1f);

        spearCD -= dt;
        turnipCD -= dt;
        auraCD -= dt;
        rainCD -= dt;

        if (q && count >= 1 && spearCD <= 0)
        {
            spearCD = (count >= 2 ? 1.2f : 2f)
                * reduction;

            ThrowSpear(1.05f);

            if (count >= 10)
                ThrowSpear(1.55f);

            audioFX.PlayOneShot(throwSound, 0.55f);
        }

        if (z && count >= 3 && turnipCD <= 0)
        {
            turnipCD = 5f * reduction;
            ThrowTurnip();
        }

        if (x && count >= 5 && auraCD <= 0)
        {
            auraCD = 15f * reduction;
            ActivateAura();
        }

        if (v && count >= 12 && rainCD <= 0)
        {
            rainCD = 25f * reduction;
            StartRain();
        }

        UpdateAura(dt);
        UpdateRain(dt);
        UpdateMissiles(dt);
    }

    // ------------------------
    // ИНТЕРФЕЙС
    // ------------------------

    void Fill(
        float x, float y,
        float w, float h,
        Color color)
    {
        GUI.color = color;

        GUI.DrawTexture(
            new Rect(x, y, w, h),
            Texture2D.whiteTexture);

        GUI.color = Color.white;
    }

    void Text(
        string value,
        float x, float y,
        float w, float h,
        int fontSize,
        Color color)
    {
        BogdanUITheme.DrawOutlinedText(
            new Rect(x, y, w, h),
            value,
            fontSize,
            color,
            TextAnchor.MiddleCenter,
            true,
            true
        );
    }

    void SkillIcon(
        float x, float y,
        string key,
        string shortTag,
        bool available,
        float cooldown,
        string color)
    {
        const float sz = 44f;
        BogdanUITheme.DrawBadge(new Rect(x, y, sz, sz));

        Color border = available
            ? C(color)
            : C("49454B");

        Fill(x + 3f, y + 3f, sz - 6f, 2f, border);

        if (!available)
        {
            // Компактный пиксельный замок вместо громоздкой надписи «ЗАКРЫТО»
            float lx = x + sz * 0.5f;
            float ly = y + 17f;
            Fill(lx - 4f, ly - 5f, 8f, 2f, C("6E6874"));
            Fill(lx - 4f, ly - 3f, 2f, 4f, C("6E6874"));
            Fill(lx + 2f, ly - 3f, 2f, 4f, C("6E6874"));
            Fill(lx - 6f, ly + 1f, 12f, 9f, C("58525F"));
            Fill(lx - 1f, ly + 4f, 2f, 3f, C("1A1722"));
            Text(key, x, y + sz - 15f, sz, 13f, 9, C("6E6874"));
        }
        else if (cooldown > 0)
        {
            Text(
                Mathf.CeilToInt(cooldown).ToString(),
                x, y + 6f, sz, 20f,
                14, C("C4B5A4"));
            Text(key, x, y + sz - 15f, sz, 13f, 9, C("9A9186"));
        }
        else
        {
            Text(key,
                x, y + 5f, sz, 20f,
                15, C(color));
            Text(shortTag,
                x, y + sz - 15f, sz, 13f,
                9, border);
        }
    }

    void OnGUI()
    {
        if (!ready)
            return;

        GUI.depth = -120;

        int state = State();

        float w = Screen.width;
        float h = Screen.height;

        bool hideForUI = BogdanStoryAndZones.IsInDialogue
            || BogdanCutscenes.IsPlaying
            || BogdanForge.IsOpen
            || (BogdanStoryAndZones.IsInShop && !BogdanShop.IsRomanDuelActive);

        if (state == 2 || state == 3)
        {
            if (Zone() != -1 && !hideForUI)
            {
                // Компактная вертикальная полоска 4 слотов (44x44 px) у правого края экрана по центру —
                // никогда не перекрывает полоску ХП босса, диалоги, субтитры и нижнюю подсказку.
                const float slotSize = 44f;
                const float gap = 6f;
                float x = w - slotSize - 12f;
                float totalH = slotSize * 4f + gap * 3f;
                float topY = Mathf.Clamp((h - totalH) * 0.5f, 128f, h - totalH - 130f);

                SkillIcon(x, topY + (slotSize + gap) * 0f, "Q", "КОП", count >= 1, spearCD, "ECCD84");
                SkillIcon(x, topY + (slotSize + gap) * 1f, "Z", "РЕП", count >= 3, turnipCD, "ADDB72");
                SkillIcon(x, topY + (slotSize + gap) * 2f, "X", "АУР", count >= 5, auraCD, "70D9F5");
                SkillIcon(x, topY + (slotSize + gap) * 3f, "V", "ДОЖ", count >= 12, rainCD, "D499FF");

                BogdanUITheme.DrawOutlinedText(
                    new Rect(x - 14f, topY + totalH + 4f, slotSize + 18f, 16f),
                    "[K] ДАРЫ",
                    9,
                    C("CFB790"),
                    TextAnchor.MiddleCenter,
                    false,
                    false
                );

                if (auraTime > 0)
                {
                    Text(
                        "АУРА " + Mathf.CeilToInt(auraTime) + "с",
                        x - 36f, topY - 22f,
                        slotSize + 40f, 18f,
                        10, C("79DDFA"));
                }

                if (state == 2)
                {
                    int id = FindBoss();

                    if (id >= 0)
                    {
                        BogdanUITheme.DrawPromptBanner(
                            id == 12
                                ? "[F] ПРЕДСТАТЬ ПЕРЕД БОГОМ"
                                : "[F] ВЫЗВАТЬ АПОСТОЛА",
                            158f
                        );
                    }
                }
            }
        }

        if (unlockTimer > 0 &&
            (state == 4 || state == 2))
        {
            float panelWidth = Mathf.Min(
                480, w - 20);

            float x = (w - panelWidth) / 2;

            BogdanUITheme.DrawPanel(new Rect(x, 12, panelWidth, 82));

            Text(
                "ПОЛУЧЕН НОВЫЙ НАВЫК",
                x, 18, panelWidth, 23,
                12, C("E4B868"));

            Text(
                unlocked,
                x + 10, 40, panelWidth - 20, 48,
                13, C("F3DEC0"));
        }

        if (showSkills &&
            (state == 2 || state == 3))
        {
            float width = Mathf.Min(
                700, w - 30);

            float height = Mathf.Min(
                480, h - 30);

            float x = (w - width) / 2;
            float y = (h - height) / 2;

            BogdanUITheme.DrawPanel(new Rect(x, y, width, height));

            Text(
                "НАСЛЕДИЕ АПОСТОЛОВ",
                x, y + 12,
                width, 38,
                20, C("E7C27C"));

            Text(
                "Получено способностей: " +
                count + " / 12",
                x, y + 45,
                width, 28,
                15, C("AC9C87"));

            float row = (height - 110) / 12f;

            for (int i = 0; i < 12; i++)
            {
                bool obtained = i < count;

                Color color = obtained
                    ? C("E9CA91")
                    : C("716A72");

                float lineY = y + 75 + i * row;

                Text(
                    (i + 1) + ". " + skillNames[i],
                    x + 8,
                    lineY,
                    width * 0.49f,
                    row,
                    12, color);

                Text(
                    obtained
                        ? descriptions[i]
                        : "Победите ещё апостолов",
                    x + width * 0.49f,
                    lineY,
                    width * 0.5f,
                    row,
                    12, color);
            }

            Text(
                "K — закрыть",
                x, y + height - 33,
                width, 28,
                14, C("938474"));
        }
    }
}