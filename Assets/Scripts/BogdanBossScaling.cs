using UnityEngine;

/// <summary>
/// Единый честный автолевелинг всех боссов (Сир Вельвет, Мегалодон, Посейдон, 12 Апостолов, Бог, Барыга Ромчик).
/// Использует градацию архетипов урона (Hollow Knight / Dead Cells):
/// - Light (лёгкие снаряды / касание): 1 ХП (кап 2)
/// - Direct (прямые удары / рывки / трезубцы): 2 ХП (кап 3)
/// - Heavy (тяжёлые телеграфированные удары / укусы / слэмы / гейзеры): 3 ХП (кап 4)
/// - Beam (лазеры / небесный луч): 5 ХП (кап 6)
/// Плюс Dead Cells damage-cap на один удар игрока по боссу (не более 15% maxHP за удар).
/// </summary>
public static class BogdanBossScaling
{
    public const int BasePlayerMaxHP = 10;

    public const float MaxHpMultiplier = 3.0f;
    public const float MinCooldownMultiplier = 0.78f; // до +22% ускорения пауз
    public const float MinTelegraphSeconds = 0.42f;   // телеграфы НИКОГДА не короче 0.42 с
    public const int MaxBossDamage = 6;               // абсолютный потолок (для усиленного лазера)
    public const float MaxRewardMultiplier = 2.5f;

    public enum AttackTier
    {
        Light = 0,   // 1 ХП -> кап 2
        Direct = 1,  // 2 ХП -> кап 3
        Heavy = 2,   // 3 ХП -> кап 4
        Beam = 3     // 5 ХП -> кап 6
    }

    public struct BossScaleInfo
    {
        public float powerScore;
        public int tier;
        public float hpMult;
        public float cooldownMult;
        public int bossDamage;      // базовый прямой урон (совместимость)
        public int damageBonus;     // +1 к урону на высоких тирах (powerScore >= 18)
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

        float powerScore =
            (playerLevel - 1) * 1.0f +
            forgeLevels * 1.25f +
            shopStacks * 1.15f +
            defeatedBosses * 0.75f;

        float curve = 1f - Mathf.Exp(-powerScore / 18f);

        int tier = Mathf.Clamp(1 + Mathf.FloorToInt(powerScore / 3.0f), 1, 15);
        float hpMult = Mathf.Clamp(1.0f + (MaxHpMultiplier - 1.0f) * curve, 1.0f, MaxHpMultiplier);
        float cooldownMult = Mathf.Clamp(1.0f - (1.0f - MinCooldownMultiplier) * curve, MinCooldownMultiplier, 1.0f);
        int bonus = powerScore >= 18.0f ? 1 : 0;
        float rewardMult = Mathf.Clamp(1.0f + (MaxRewardMultiplier - 1.0f) * curve, 1.0f, MaxRewardMultiplier);

        return new BossScaleInfo
        {
            powerScore = powerScore,
            tier = tier,
            hpMult = hpMult,
            cooldownMult = cooldownMult,
            bossDamage = 2 + bonus,
            damageBonus = bonus,
            rewardMult = rewardMult
        };
    }

    public static int GetAttackDamage(AttackTier attackTier, BossScaleInfo info)
    {
        int bonus = info.damageBonus > 0 ? 1 : 0;
        switch (attackTier)
        {
            case AttackTier.Light:  return Mathf.Clamp(1 + bonus, 1, 2);
            case AttackTier.Direct: return Mathf.Clamp(2 + bonus, 2, 3);
            case AttackTier.Heavy:  return Mathf.Clamp(3 + bonus, 3, 4);
            case AttackTier.Beam:   return Mathf.Clamp(5 + bonus, 5, 6);
            default:                return 2;
        }
    }

    /// <summary>
    /// Dead Cells damage-cap: одиночный удар не сносит больше ~15% maxHP босса (минимум 2 ХП),
    /// чтобы перекачанный билд не ваншотил боссов за секунду, но всё равно стабильно доминировал.
    /// </summary>
    public static int ClampPlayerHitOnBoss(int rawDamage, int bossMaxHP)
    {
        rawDamage = Mathf.Max(1, rawDamage);
        if (bossMaxHP <= 12) return rawDamage;
        int cap = Mathf.Max(2, Mathf.CeilToInt(bossMaxHP * 0.15f));
        return Mathf.Min(rawDamage, cap);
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
