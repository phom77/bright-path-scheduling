namespace BrightPath.Domain;

/// <summary>Rule identifiers from docs/domain.md, plus NOT-ACTIVE for changes to a booking that is no longer active.</summary>
public static class RuleIds
{
    public const string Past = "R-PAST";
    public const string Open = "R-OPEN";
    public const string Load = "R-LOAD";
    public const string Pair = "R-PAIR";
    public const string Room = "R-ROOM";
    public const string Student = "R-STUDENT";
    public const string NotActive = "NOT-ACTIVE";
}
