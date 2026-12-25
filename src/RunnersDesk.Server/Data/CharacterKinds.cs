namespace RunnersDesk.Server.Data;

/// <summary>Kinds of characters a club can require in passwords (A-112). Stored as a number, so the values never change.</summary>
[Flags]
public enum CharacterKinds
{
    /// <summary>Nothing is required.</summary>
    None = 0,

    /// <summary>A capital letter.</summary>
    Capital = 1,

    /// <summary>A small letter.</summary>
    Small = 2,

    /// <summary>A digit.</summary>
    Digit = 4,

    /// <summary>Anything that is neither a letter nor a digit, also a space, so that several words meet the rule.</summary>
    Special = 8,

    /// <summary>All of them.</summary>
    All = Capital | Small | Digit | Special,
}
