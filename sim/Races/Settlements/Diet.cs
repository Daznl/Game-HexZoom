using System;
using System.Collections.Generic;

// The kinds of food people tell apart.
public enum FoodGroup { Crops, Fruit, Fish, Meat }

// People want more than a full stomach (docs/DECISIONS.md 274 on): with enough in store, a food a settlement seldom gets is worth
// more to it than its amount, so hands and land go to it that hunger alone would never send. In want it is only the amount
// that counts. A varied table keeps people a little healthier, a dull one less so.
public static class Diet
{
    public const int Groups = 4;
    // The share of a settlement's food from which a kind is no longer missed.
    public const float Enough = 0.15f;
    // How much more a food nobody there gets is worth than its amount.
    public const float Craving = 0.5f;
    // Everyday illness where all the food is of one kind, and where there is enough of every kind.
    public const float DullIllness = 1.1f, VariedIllness = 0.95f;

    // Fruit is all that is picked: orchards, nuts, berries and roots. Meat is the herds' (with their milk) and the hunt's.
    public static FoodGroup Of(Job job) => job.ResourceType switch
    {
        GameResource.MainFood => job.SiteTag is "orchard" or "forage" ? FoodGroup.Fruit : FoodGroup.Crops,
        GameResource.Fish => FoodGroup.Fish,
        _ => FoodGroup.Meat,
    };

    // What land of a kind would give (a camp's is mostly the hunt's).
    public static FoodGroup Of(LandWant want) => want.Kind switch
    {
        "field" => FoodGroup.Crops, "orchard" => FoodGroup.Fruit, "fishing" => FoodGroup.Fish, _ => FoodGroup.Meat,
    };

    // Each kind's share of what these jobs bring in; null when they bring in nothing.
    public static float[] Shares(IEnumerable<Job> jobs, Func<Job, float> gives)
    {
        var shares = new float[Groups];
        float all = 0f;
        foreach (Job job in jobs)
        {
            float amount = gives(job);
            shares[(int)Of(job)] += amount;
            all += amount;
        }
        if (all <= 0f) return null;
        for (int i = 0; i < Groups; i++) shares[i] /= all;
        return shares;
    }

    // How many times its amount a kind with this share is worth to people who have enough.
    public static float Worth(float share) => 1f + Craving * Math.Max(0f, 1f - share / Enough);

    // 1 for enough of every kind, 0 for one kind only.
    public static float Variety(float[] shares)
    {
        float kinds = 0f;
        foreach (float share in shares) kinds += Math.Min(1f, share / Enough);
        return Math.Clamp((kinds - 1f) / (Groups - 1), 0f, 1f);
    }

    public static float IllnessFactor(float variety) => DullIllness + (VariedIllness - DullIllness) * variety;

    public static string Name(float variety) => variety < 0.25f ? "dull" : variety < 0.6f ? "plain" : variety < 0.9f ? "varied" : "rich and varied";
}
