using UnityEngine;
using System.Collections;

[DefaultExecutionOrder(100)]
public class BogdanAnimations : MonoBehaviour
{
    Transform player;
    Transform body;
    Transform spear;

    Transform leftFoot;
    Transform rightFoot;
    Transform leftLeg;
    Transform rightLeg;

    Transform hand;
    Transform sleeve;
    Transform cuff;

    Vector3 previousPosition;

    float walkTime;
    float movement;
    float tilt;
    float landing;

    bool wasAirborne;
    bool ready;

    // Автоматическое подключение
    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoStart()
    {
        if (FindFirstObjectByType<BogdanAnimations>() != null)
            return;

        GameObject obj = new GameObject("Bogdan Animations");
        obj.AddComponent<BogdanAnimations>();
    }

    IEnumerator Start()
    {
        GameObject target = null;

        while (target == null)
        {
            target = GameObject.Find("Uncle Bogdan");

            if (target == null)
                yield return null;
        }

        player = target.transform;
        body = player.Find("Bogdan sprite");

        if (body == null)
            yield break;

        spear = body.Find("Bogdan spear");

        hand = body.Find("Hand");
        sleeve = body.Find("Sleeve");
        cuff = body.Find("Rolled sleeve");

        foreach (Transform child in body)
        {
            if (child.name == "Boot")
            {
                if (leftFoot == null)
                    leftFoot = child;
                else
                    rightFoot = child;
            }
        }

        Transform pants = body.Find("Pants");
        Transform shadow = body.Find("Pants shadow");

        if (pants == null || leftFoot == null ||
            rightFoot == null || spear == null ||
            hand == null || sleeve == null || cuff == null)
        {
            Debug.LogWarning(
                "BogdanAnimations: Player parts not found.");

            yield break;
        }

        leftLeg = Instantiate(pants, body);
        leftLeg.name = "Animated Left Leg";

        rightLeg = Instantiate(pants, body);
        rightLeg.name = "Animated Right Leg";

        SetColor(leftLeg, "382A23");
        SetColor(rightLeg, "57402E");

        leftLeg.GetComponent<SpriteRenderer>().sortingOrder = 18;
        rightLeg.GetComponent<SpriteRenderer>().sortingOrder = 19;

        pants.gameObject.SetActive(false);

        if (shadow != null)
            shadow.gameObject.SetActive(false);

        previousPosition = player.position;
        ready = true;

        Debug.Log("BOGDAN: Animations enabled!");
    }

    void SetColor(Transform obj, string hex)
    {
        ColorUtility.TryParseHtmlString(
            "#" + hex, out Color color);

        obj.GetComponent<SpriteRenderer>().color = color;
    }

    void LateUpdate()
    {
        if (!ready || player == null)
            return;

        float dt = Time.deltaTime;

        if (dt <= 0)
            return;

        Vector3 velocity =
            (player.position - previousPosition) / dt;

        previousPosition = player.position;

        if (velocity.magnitude > 50f)
            velocity = Vector3.zero;

        float facing = Mathf.Sign(body.localScale.x);

        bool airborne = Mathf.Abs(velocity.y) > 0.25f;

        float targetMovement = airborne
            ? 0
            : Mathf.Clamp01(Mathf.Abs(velocity.x) / 7f);

        movement = Mathf.MoveTowards(
            movement, targetMovement, dt * 10f);

        walkTime += Mathf.Abs(velocity.x) * dt * 2.6f;

        float step = Mathf.Sin(walkTime) * movement;

        float liftLeft = Mathf.Max(
            0, Mathf.Cos(walkTime)) * 0.23f * movement;

        float liftRight = Mathf.Max(
            0, -Mathf.Cos(walkTime)) * 0.23f * movement;

        float breathing =
            Mathf.Sin(Time.time * 3f) * 0.018f;

        float bounce =
            Mathf.Abs(Mathf.Sin(walkTime))
            * 0.075f * movement;

        // Определение атаки по положению копья
        float thrust = Mathf.Clamp01(
            (spear.localPosition.x - 0.18f) / 0.85f);

        // Приземление
        if (wasAirborne && !airborne)
            landing = 1f;

        wasAirborne = airborne;

        landing = Mathf.MoveTowards(
            landing, 0, dt * 7f);

        // Движение ног
        float leftX = -0.17f + step * 0.3f;
        float rightX = 0.17f - step * 0.3f;

        float leftY = 0.12f + liftLeft;
        float rightY = 0.12f + liftRight;

        if (airborne)
        {
            leftX = -0.34f;
            rightX = 0.34f;

            if (velocity.y > 0)
            {
                leftY = 0.36f;
                rightY = 0.19f;
            }
            else
            {
                leftY = 0.18f;
                rightY = 0.32f;
            }
        }

        if (!airborne)
        {
            leftX -= thrust * 0.12f;
            rightX += thrust * 0.15f;
        }

        leftFoot.localPosition =
            new Vector3(leftX, leftY, 0);

        rightFoot.localPosition =
            new Vector3(rightX, rightY, 0);

        leftFoot.localRotation =
            Quaternion.Euler(0, 0, step * 18f);

        rightFoot.localRotation =
            Quaternion.Euler(0, 0, -step * 18f);

        AnimateLeg(
            leftLeg,
            new Vector2(-0.17f, 0.59f),
            new Vector2(leftX, leftY));

        AnimateLeg(
            rightLeg,
            new Vector2(0.17f, 0.59f),
            new Vector2(rightX, rightY));

        // Наклон персонажа
        float targetTilt = -movement * 6f;

        if (airborne)
            targetTilt = velocity.y > 0 ? -7f : 4f;

        targetTilt -= thrust * 10f;

        tilt = Mathf.Lerp(
            tilt,
            targetTilt,
            1f - Mathf.Exp(-20f * dt));

        body.localRotation =
            Quaternion.Euler(0, 0, tilt * facing);

        // Дыхание и покачивание
        body.localPosition = new Vector3(
            facing * thrust * 0.12f,
            bounce + breathing * (1f - movement),
            0);

        // Сжатие при приземлении
        body.localScale = new Vector3(
            facing * (1f + landing * 0.06f),
            1f - landing * 0.1f,
            1);

        // Анимация копья
        float weaponAngle =
            8f + Mathf.Sin(Time.time * 2.5f) * 1.8f;

        weaponAngle +=
            Mathf.Sin(walkTime) * movement * 4f;

        if (airborne)
            weaponAngle = velocity.y > 0 ? 20f : -15f;

        if (thrust > 0.01f)
            weaponAngle = -tilt;

        spear.localRotation =
            Quaternion.Euler(0, 0, weaponAngle);

        // Анимация руки
        hand.localPosition = new Vector3(
            0.55f + thrust * 0.52f,
            1.04f + thrust * 0.08f,
            0);

        sleeve.localPosition = new Vector3(
            0.35f + thrust * 0.2f,
            1.06f,
            0);

        sleeve.localScale = new Vector3(
            0.43f + thrust * 0.46f,
            0.32f,
            1);

        cuff.localPosition = new Vector3(
            0.43f + thrust * 0.44f,
            1.01f + thrust * 0.06f,
            0);
    }

    void AnimateLeg(
        Transform leg,
        Vector2 hip,
        Vector2 foot)
    {
        Vector2 direction = hip - foot;

        leg.localPosition = (hip + foot) * 0.5f;

        leg.localScale = new Vector3(
            0.27f,
            direction.magnitude + 0.06f,
            1);

        float angle = Mathf.Atan2(
            direction.y,
            direction.x) * Mathf.Rad2Deg - 90f;

        leg.localRotation =
            Quaternion.Euler(0, 0, angle);
    }
}