using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using System.Collections.Generic;

[DefaultExecutionOrder(1400)]
public class BogdanVfxArt : MonoBehaviour
{
    Sprite spSpear, spTurnip, spRainSpear, spOrb, spBolt, spWave, spBeam, spSlash, spExplosion;
    Sprite[] lootSprites = new Sprite[4];

    readonly HashSet<GameObject> handled = new HashSet<GameObject>();
    float scanTimer;
    float lastExplosionTime = -10f;
    Vector3 lastExplosionPos;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (FindFirstObjectByType<BogdanVfxArt>() == null)
            new GameObject("BOGDAN - VFX Art").AddComponent<BogdanVfxArt>();
    }

    void Start() => LoadSprites();

    Texture2D LoadTex(string name)
    {
        Texture2D t = Resources.Load<Texture2D>("DeadCellsArt/" + name);
        if (t != null) return t;
        Sprite s = Resources.Load<Sprite>("DeadCellsArt/" + name);
        return s != null ? s.texture : null;
    }

    Sprite LoadSingle(string name, float worldHeight)
    {
        Texture2D tex = LoadTex(name);
        if (tex == null) return null;
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), Mathf.Max(16f, tex.height / worldHeight));
    }

    void LoadSprites()
    {
        spSpear = LoadSingle("proj_spear", 2.0f);
        spTurnip = LoadSingle("proj_turnip", 0.85f);
        spRainSpear = LoadSingle("proj_rain_spear", 2.3f);
        spOrb = LoadSingle("proj_orb", 0.8f);
        spBolt = LoadSingle("proj_bolt", 1.0f);
        spWave = LoadSingle("proj_wave", 1.45f);
        spBeam = LoadSingle("proj_beam", 8.0f);
        spSlash = LoadSingle("vfx_slash", 1.5f);
        spExplosion = LoadSingle("vfx_explosion", 3.4f);

        Texture2D lootTex = LoadTex("loot_sheet");
        if (lootTex != null)
        {
            float w = lootTex.width * 0.5f;
            float h = lootTex.height * 0.5f;
            float ppu = Mathf.Max(16f, h / 0.72f);
            lootSprites[0] = Sprite.Create(lootTex, new Rect(0, h, w, h), new Vector2(0.5f, 0.5f), ppu);
            lootSprites[1] = Sprite.Create(lootTex, new Rect(w, h, w, h), new Vector2(0.5f, 0.5f), ppu);
            lootSprites[2] = Sprite.Create(lootTex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), ppu);
            lootSprites[3] = Sprite.Create(lootTex, new Rect(w, 0, w, h), new Vector2(0.5f, 0.5f), ppu);
        }

        int loaded = 0;
        foreach (var s in new[] { spSpear, spTurnip, spRainSpear, spOrb, spBolt, spWave, spBeam, spSlash, spExplosion, lootSprites[0] })
            if (s != null) loaded++;
        Debug.Log($"[VfxArt] Загружено ассетов: {loaded}/10 (лут: {(lootTex != null ? "OK" : "нет loot_sheet")})");
    }

    void LateUpdate()
    {
        scanTimer -= Time.deltaTime;
        if (scanTimer > 0f) return;
        scanTimer = 0.05f;

        handled.RemoveWhere(o => o == null);

        foreach (GameObject go in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (go == null || !go.activeInHierarchy || handled.Contains(go)) continue;

            string n = go.name;

            if (n == "Explosion")
            {
                handled.Add(go);
                HideAllSR(go);
                if (spExplosion != null && (Time.time - lastExplosionTime > 0.12f || Vector3.Distance(go.transform.position, lastExplosionPos) > 1f))
                {
                    lastExplosionTime = Time.time;
                    lastExplosionPos = go.transform.position;
                    StartCoroutine(PlayExplosion(go.transform.position));
                }
                continue;
            }

            if (n == "Judgement")
            {
                if (go.transform.localScale.x < 0.5f) continue; // ждём пока тонкий луч предупреждения станет ударом
                handled.Add(go);
                AttachCompensated(go, spBeam, false);
                continue;
            }

            if (n == "Divine Spear")
            {
                handled.Add(go);
                bool falling = Mathf.Abs(Mathf.DeltaAngle(go.transform.eulerAngles.z, -90f)) < 20f;
                AttachCompensated(go, falling && spRainSpear != null ? spRainSpear : spSpear, !falling);
                continue;
            }

            if (n == "Explosive Turnip")
            {
                handled.Add(go);
                AttachCompensated(go, spTurnip, true);
                continue;
            }

            if (n == "Enemy ranged attack")
            {
                handled.Add(go);
                Vector3 ls = go.transform.localScale;
                bool isMagic = Mathf.Abs(ls.x - ls.y) < 0.06f;
                AttachCompensated(go, isMagic ? spOrb : spBolt, !isMagic);
                continue;
            }

            if (n == "Divine projectile")
            {
                handled.Add(go);
                bool isWave = go.transform.localScale.x >= 0.54f && Mathf.Abs(go.transform.position.y - 180.38f) < 0.35f;
                AttachCompensated(go, isWave && spWave != null ? spWave : spOrb, !isWave);
                continue;
            }

            if (n == "Slash Arc")
            {
                handled.Add(go);
                AttachCompensated(go, spSlash, false);
                continue;
            }

            if (n == "Collectible" && lootSprites[0] != null)
            {
                Transform p = go.transform.Find("Pickup");
                SpriteRenderer sr = p != null ? p.GetComponent<SpriteRenderer>() : null;
                if (sr != null)
                {
                    handled.Add(go);
                    AttachCompensated(go, lootSprites[PickLootIndex(sr.color)], false);
                }
            }
        }
    }

    int PickLootIndex(Color c)
    {
        if (c.r > 0.9f && c.g > 0.7f && c.b < 0.5f) return 0; // золото
        if (c.b > 0.9f && c.g > 0.7f && c.r < 0.5f) return 1; // опыт
        if (c.r > 0.9f && c.g < 0.45f) return 2;              // репа
        return 3;                                              // реликвия
    }

    void HideAllSR(GameObject go)
    {
        foreach (SpriteRenderer sr in go.GetComponentsInChildren<SpriteRenderer>(true))
            sr.enabled = false;
    }

    void AttachCompensated(GameObject go, Sprite sprite, bool keepRotation)
    {
        if (sprite == null) return;
        HideAllSR(go);

        GameObject child = new GameObject("VfxSprite");
        child.transform.SetParent(go.transform, false);

        Vector3 ps = go.transform.localScale;
        child.transform.localScale = new Vector3(
            1f / Mathf.Max(0.02f, Mathf.Abs(ps.x)),
            1f / Mathf.Max(0.02f, Mathf.Abs(ps.y)),
            1f
        );

        if (!keepRotation)
            child.transform.rotation = Quaternion.identity;

        SpriteRenderer sr = child.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = Color.white;
        sr.sortingOrder = 78;
    }

    IEnumerator PlayExplosion(Vector3 pos)
    {
        GameObject fx = new GameObject("PixelExplosionFX");
        fx.transform.position = pos;
        SpriteRenderer sr = fx.AddComponent<SpriteRenderer>();
        sr.sprite = spExplosion;
        sr.sortingOrder = 95;

        float t = 0f;
        const float dur = 0.28f;
        while (t < dur && fx != null)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / dur);
            fx.transform.localScale = Vector3.one * Mathf.Lerp(0.45f, 1.35f, k);
            sr.color = new Color(1f, 1f, 1f, 1f - k * k);
            yield return null;
        }
        if (fx != null) Destroy(fx);
    }
}