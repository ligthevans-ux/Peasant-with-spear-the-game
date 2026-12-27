using UnityEngine;

/// <summary>
/// Единый честный автолевелинг всех боссов (Сир Вельвет, Мегалодон, Посейдон, 12 Апостолов, Бог).
/// Масштабирует ХП, темп атак, урон и награды в зависимости от суммарной силы игрока с жёсткими капами.
/// </summary>
public static class BogdanBossScaling
{
    public const float MaxHpMultiplier = 3.0f;
    public const float MinCooldownMultiplier = 0.78f; // до +22% ускорения пауз
    public const float MinTelegraphSeconds = 0.42f;   // телеграфы НИКОГДА не короче 0.42 с
    public const int MaxBossDamage = 2;               // потолок урона: 2 ХП (без ваншотов)
    public const float MaxRewardMultiplier = 2.5f;

    public struct BossScaleInfo
    {
        public float powerScore;
        public int tier;
        public float hpMult;
        public float cooldownMult;
        public int bossDamage;
        public float rewardMult;
    }

    public static BossScaleInfo GetBossScale()
    {
        int playerLevel = BogdanAdventure.Instance != null ? Mathf.Max(1, BogdanAdventure.Instance.Level) : 1;
        int forgeLevels = BogdanForge.Instance != null ? BogdanForge.Instance.TotalUpgradeLevels : 0;
        int shopStacks = BogdanShop.Instance != null ? BogdanShop.Instance.TotalCombatStacks : 0;

        int defeatedBosses = 0;
        if (OstrieGenerator.Instance != null && OstrieGenerator.Instance.KnightDead)
            defeatedBosses++;
        if (BogdanApocalypse.Instance != null)
        {
            int mask = BogdanApocalypse.Instance.Defeated;
            for (int i = 0; i < 13; i++)
            {
                if ((mask & (1 << i)) != 0) defeatedBosses++;
            }
        }
        if (BogdanAbyssBosses.Instance != null)
        {
            if (BogdanAbyssBosses.Instance.MegalodonDefeated) defeatedBosses++;
            if (BogdanAbyssBosses.Instance.PoseidonDefeated) defeatedBosses++;
        }

        // Формула силы игрока:
        // уровень + кузница Окуня + боевые покупки Лавки + поверженные боссы
        float powerScore =
            (playerLevel - 1) * 1.0f +
            forgeLevels * 1.25f +
            shopStacks * 1.15f +
            defeatedBosses * 0.75f;

        // Плавная насыщаемая кривая 0..1 (на старте = 0, на сильной прокачке плавно стремится к 1)
        float curve = 1f - Mathf.Exp(-powerScore / 18f);

        int tier = Mathf.Clamp(1 + Mathf.FloorToInt(powerScore / 3.0f), 1, 15);
        float hpMult = Mathf.Clamp(1.0f + (MaxHpMultiplier - 1.0f) * curve, 1.0f, MaxHpMultiplier);
        float cooldownMult = Mathf.Clamp(1.0f - (1.0f - MinCooldownMultiplier) * curve, MinCooldownMultiplier, 1.0f);
        int bossDamage = powerScore >= 15.0f ? MaxBossDamage : 1;
        float rewardMult = Mathf.Clamp(1.0f + (MaxRewardMultiplier - 1.0f) * curve, 1.0f, MaxRewardMultiplier);

        return new BossScaleInfo
        {
            powerScore = powerScore,
            tier = tier,
            hpMult = hpMult,
            cooldownMult = cooldownMult,
            bossDamage = bossDamage,
            rewardMult = rewardMult
        };
    }

    public static int ScaleHP(int baseHP, BossScaleInfo info)
    {
        return Mathf.Max(baseHP, Mathf.RoundToInt(baseHP * info.hpMult));
    }

    public static float ScaleTelegraph(float baseTelegraph, BossScaleInfo info)
    {
        float factor = Mathf.Lerp(1.0f, 0.90f, (1.0f - info.cooldownMult) / Mathf.Max(0.01f, 1.0f - MinCooldownMultiplier));
        return Mathf.Max(MinTelegraphSeconds, baseTelegraph * factor);
    }

    public static int ScaleReward(int baseReward, BossScaleInfo info)
    {
        return Mathf.Max(baseReward, Mathf.RoundToInt(baseReward * info.rewardMult));
    }

    public static string FormatBossName(string baseName, int tier)
    {
        return baseName + "  •  УР. " + Mathf.Max(1, tier);
    }
}
