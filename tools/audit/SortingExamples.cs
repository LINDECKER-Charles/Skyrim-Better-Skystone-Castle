namespace CastleAudit;

/// <summary>What a player expects of the sorting chest: items of the game, by EditorID, and the container they belong to.
/// Add a line when something lands in the wrong place, then correct the rules.</summary>
static class SortingExamples
{
    public static readonly (string Item, string Bin)[] All =
    {
        ("IronSword", "OneHanded"), ("IronDagger", "OneHanded"), ("IronGreatsword", "TwoHanded"), ("IronBattleaxe", "TwoHanded"), ("IronWarhammer", "TwoHanded"),
        ("HuntingBow", "Bows"), ("IronArrow", "Ammo"), ("DaedricArrow", "Ammo"),
        ("ArmorIronCuirass", "HeavyArmor"), ("ArmorIronShield", "Shields"), ("ArmorLeatherCuirass", "LightArmor"),
        ("JewelryRingGold", "Jewelry"), ("ClothesFarmClothes01", "Clothing"),
        ("SpellTomeFireball", "TomesDestruction"), ("SpellTomeFastHealing", "TomesRestoration"), ("SpellTomeOakflesh", "TomesAlteration"),
        ("SpellTomeConjureFamiliar", "TomesConjuration"), ("SpellTomeClairvoyance", "TomesIllusion"),
        ("SoulGemPetty", "SoulGems"), ("SaltPile", "FoodRaw"), ("Wheat", "Ingredients"), ("FoodBread01A", "FoodMeals"), ("FoodBlackBriarMead", "Drinks"),
        ("RestoreHealth01", "PotionsHealth"), ("RestoreMagicka01", "PotionsMagicka"), ("RestoreStamina01", "PotionsStamina"),
        ("IngotIron", "Ingots"), ("OreIron", "Ores"), ("Leather01", "Leather"), ("GemRuby", "Gems"), ("Lockpick", "Tools"), ("Firewood01", "Building"),
    };
}
