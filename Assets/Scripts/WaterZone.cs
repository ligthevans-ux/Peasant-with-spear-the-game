using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Водная зона с проверкой границ по мировому Rect (совместимо с самописной физикой OstrieGenerator).
/// </summary>
public class WaterZone : MonoBehaviour
{
    public static readonly List<WaterZone> ActiveZones = new List<WaterZone>();

    public Rect bounds = new Rect(0f, 0f, 10f, 8f);
    public bool zoneActive = true;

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
            Texture2D tex = new Texture2D(1, 1);
            tex.SetPixel(0, 0, Color.white);
            tex.filterMode = FilterMode.Point;
            tex.Apply();
            Sprite px = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);

            GameObject fill = new GameObject("WaterFill");
            fill.transform.SetParent(go.transform, false);
            fill.transform.localScale = new Vector3(rect.width, rect.height, 1f);
            SpriteRenderer sr = fill.AddComponent<SpriteRenderer>();
            sr.sprite = px;
            sr.color = tint;
            sr.sortingOrder = sortingOrder;

            // Светлая полоса поверхности воды
            GameObject surface = new GameObject("WaterSurface");
            surface.transform.SetParent(go.transform, false);
            surface.transform.localPosition = new Vector3(0f, rect.height * 0.5f - 0.08f, 0f);
            surface.transform.localScale = new Vector3(rect.width, 0.16f, 1f);
            SpriteRenderer ssr = surface.AddComponent<SpriteRenderer>();
            ssr.sprite = px;
            ssr.color = new Color(0.58f, 0.94f, 1f, Mathf.Clamp01(tint.a * 2.4f));
            ssr.sortingOrder = sortingOrder + 1;
        }

        return wz;
    }
}
