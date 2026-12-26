using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Водная зона с проверкой границ по мировому Rect (совместимо с самописной физикой OstrieGenerator).
/// Визуал: лёгкий вертикальный водный градиент и мягкая мерцающая поверхность без резких цветных прямоугольников.
/// </summary>
public class WaterZone : MonoBehaviour
{
    public static readonly List<WaterZone> ActiveZones = new List<WaterZone>();

    public Rect bounds = new Rect(0f, 0f, 10f, 8f);
    public bool zoneActive = true;

    SpriteRenderer surfaceSR;
    Color surfaceBaseColor;

    void OnEnable()
    {
        if (!ActiveZones.Contains(this))
            ActiveZones.Add(this);
    }

    void OnDisable()
    {
        ActiveZones.Remove(this);
    }

    void OnDestroy()
    {
        ActiveZones.Remove(this);
    }

    void Update()
    {
        if (surfaceSR != null && zoneActive)
        {
            float pulse = 0.78f + 0.22f * Mathf.Sin(Time.time * 2.8f);
            surfaceSR.color = new Color(surfaceBaseColor.r, surfaceBaseColor.g, surfaceBaseColor.b, surfaceBaseColor.a * pulse);
        }
    }

    public bool ContainsPoint(Vector2 point)
    {
        return zoneActive && gameObject.activeInHierarchy && bounds.Contains(point);
    }

    public static int CountContaining(Vector3 playerPos, out float surfaceY)
    {
        // Проверяем центр корпуса игрока (~0.75 выше ног), чтобы погружение и выныривание ощущались естественно
        Vector2 sample = new Vector2(playerPos.x, playerPos.y + 0.75f);
        int count = 0;
        surfaceY = float.NegativeInfinity;

        for (int i = ActiveZones.Count - 1; i >= 0; i--)
        {
            WaterZone wz = ActiveZones[i];
            if (wz == null)
            {
                ActiveZones.RemoveAt(i);
                continue;
            }

            if (wz.ContainsPoint(sample))
            {
                count++;
                if (wz.bounds.yMax > surfaceY)
                    surfaceY = wz.bounds.yMax;
            }
        }

        return count;
    }

    static Sprite CreateGradientWaterSprite(Color tint)
    {
        const int w = 4;
        const int h = 64;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < h; y++)
        {
            float t = (float)y / (h - 1); // 0 = дно, 1 = поверхность
            // Прозрачная глубина у дна (чтобы не было полос под платформами) и мягкая дымка к поверхности
            float alpha = Mathf.Lerp(tint.a * 0.14f, tint.a * 0.55f, Mathf.Pow(t, 1.8f));
            Color col = Color.Lerp(
                new Color(tint.r * 0.65f, tint.g * 0.85f, tint.b, alpha),
                new Color(Mathf.Min(1f, tint.r + 0.28f), Mathf.Min(1f, tint.g + 0.35f), Mathf.Min(1f, tint.b + 0.30f), alpha),
                t
            );

            // Мягкая светящаяся кромка поверхности в самом верху
            if (y >= h - 3)
            {
                float crest = (y - (h - 4)) / 3f;
                col = new Color(0.55f, 0.94f, 1f, Mathf.Clamp01(0.18f + crest * 0.28f));
            }

            for (int x = 0; x < w; x++)
                tex.SetPixel(x, y, col);
        }

        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 1f);
    }

    static Sprite CreateSurfaceShimmerSprite()
    {
        const int w = 32;
        const int h = 8;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Repeat;

        for (int y = 0; y < h; y++)
        {
            float vy = 1f - Mathf.Abs((y - (h * 0.5f)) / (h * 0.5f));
            for (int x = 0; x < w; x++)
            {
                float wave = 0.5f + 0.5f * Mathf.Sin((x / (float)w) * Mathf.PI * 4f);
                float a = vy * vy * (0.28f + 0.42f * wave);
                tex.SetPixel(x, y, new Color(0.72f, 0.97f, 1f, a));
            }
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 1f);
    }

    public static WaterZone Create(string name, Rect rect, Color tint, int sortingOrder = 38, Transform parent = null)
    {
        GameObject go = new GameObject(name);
        if (parent != null)
            go.transform.SetParent(parent, false);

        go.transform.position = new Vector3(rect.center.x, rect.center.y, 0f);

        WaterZone wz = go.AddComponent<WaterZone>();
        wz.bounds = rect;
        wz.zoneActive = true;

        if (tint.a > 0.001f)
        {
            // Плавный полупрозрачный градиент без резкого плоского прямоугольника
            GameObject grad = new GameObject("WaterGradient");
            grad.transform.SetParent(go.transform, false);
            grad.transform.localScale = new Vector3(rect.width / 4f, rect.height / 64f, 1f);
            SpriteRenderer gsr = grad.AddComponent<SpriteRenderer>();
            gsr.sprite = CreateGradientWaterSprite(tint);
            gsr.color = Color.white;
            gsr.sortingOrder = sortingOrder;

            // Мягкая мерцающая линия поверхности
            GameObject surface = new GameObject("WaterSurfaceShimmer");
            surface.transform.SetParent(go.transform, false);
            surface.transform.localPosition = new Vector3(0f, rect.height * 0.5f - 0.06f, 0f);
            surface.transform.localScale = new Vector3(rect.width / 32f, 0.045f, 1f);
            SpriteRenderer ssr = surface.AddComponent<SpriteRenderer>();
            ssr.sprite = CreateSurfaceShimmerSprite();
            ssr.color = new Color(0.70f, 0.96f, 1f, 0.55f);
            ssr.sortingOrder = sortingOrder + 1;

            wz.surfaceSR = ssr;
            wz.surfaceBaseColor = ssr.color;
        }

        return wz;
    }
}
