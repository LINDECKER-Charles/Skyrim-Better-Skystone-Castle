namespace CastleScenery;

/// <summary>The glass cases of the game are doors, since their lid opens. They close no opening and lead nowhere: they are furniture.</summary>
static class DisplayCase
{
    public static bool Is(Piece piece) => piece.IsDoor && piece.Model.Contains(@"\displaycases\", StringComparison.OrdinalIgnoreCase);
}
