using System;

namespace CraftAndRoll.Editor
{
    // Shared fixtures for the Edit Mode tests and the isolated playtest window.
    [Serializable] public sealed class Example { public Piece[] pieces; }
    [Serializable] public sealed class Solutions { public Example[] campaign,lab; }
}
