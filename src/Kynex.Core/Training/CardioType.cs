namespace Kynex.Core.Training;

/// <summary>The kind of cardio. The store keeps a stable text key for each kind. Do not change or reuse a value.</summary>
public enum CardioType
{
    /// <summary>Indoor cycling.</summary>
    IndoorCycling = 0,

    /// <summary>Running.</summary>
    Running = 1,

    /// <summary>Walking.</summary>
    Walking = 2,

    /// <summary>Cardio of another kind.</summary>
    GenericCardio = 3,
}
